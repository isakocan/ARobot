# Hazır bir dört ayaklı iskeletini aynı türden yeni bir gövdeye oturtur (Mesh2Motion'a nokta koymadan).
# blender -b -P iskelet_aktar.py -- <kaynak_iskeletli.glb> <hedef_govde.glb> <cikti.glb> [eklemler.json]
# Adımlar: hedef gövdeyi ana eksenine hizala (-Y ileri, Z yukarı, ayak z=0), kemikleri kutu oranıyla taşı,
# bacak eklemlerini bacak kesitlerinin merkezine, kuyruk kemiklerini kuyruğun çizgisine oturt.
# Ağırlıkları hareket_kod.py verir.
import bpy, sys, os, math, json
import numpy as np
from mathutils import Vector, Matrix

arg = sys.argv[sys.argv.index("--") + 1:]
KAYNAK, HEDEF, CIKTI = (os.path.abspath(a) for a in arg[:3])
EKLEM_JSON = os.path.abspath(arg[3]) if len(arg) > 3 else None

bpy.ops.wm.read_factory_settings(use_empty=True)
bpy.ops.import_scene.gltf(filepath=KAYNAK)
arm = next(o for o in bpy.data.objects if o.type == "ARMATURE")
eski = [o for o in bpy.data.objects if o.type == "MESH"]
kmesh = next(o for o in eski if not o.name.startswith("Ico"))
KV = np.array([tuple(kmesh.matrix_world @ v.co) for v in kmesh.data.vertices])
for o in eski:
    bpy.data.objects.remove(o)
for a in list(bpy.data.actions):
    bpy.data.actions.remove(a)
arm.animation_data_clear()

onceki = set(bpy.data.objects)
bpy.ops.import_scene.gltf(filepath=HEDEF)
yeni = [o for o in bpy.data.objects if o not in onceki]
hmesh = next(o for o in yeni if o.type == "MESH")
for o in yeni:  # boş ebeveynleri kaldır, dönüşümü örgüye uygula
    if o is not hmesh:
        mw = hmesh.matrix_world.copy()
        if hmesh.parent is o:
            hmesh.parent = None
            hmesh.matrix_world = mw
        bpy.data.objects.remove(o)
bpy.context.view_layer.objects.active = hmesh
hmesh.select_set(True)
bpy.ops.object.transform_apply(location=True, rotation=True, scale=True)


def hv():
    return np.array([tuple(v.co) for v in hmesh.data.vertices])


# 1) Hizalama: yatay ana eksen Y olsun, yüksekteki kütle (yele, omuz) önde (-Y) kalsın
V = hv()
c = V[:, :2].mean(0)
_, _, vt = np.linalg.svd(V[:, :2] - c, full_matrices=False)
aci = math.atan2(vt[0][0], vt[0][1])  # ana eksenin Y'den sapması
hmesh.data.transform(Matrix.Rotation(aci, 4, "Z"))
V = hv()
ust = V[V[:, 2] > 0.75 * V[:, 2].max()]  # yele ve omuz kütlesi önde olmalı
if ust[:, 1].mean() > V[:, 1].mean():
    hmesh.data.transform(Matrix.Rotation(math.pi, 4, "Z"))
    V = hv()
lo, hi = V.min(0), V.max(0)
hmesh.data.transform(Matrix.Translation(Vector((-(lo[0] + hi[0]) / 2, -(lo[1] + hi[1]) / 2, -lo[2]))))
V = hv()
print("HIZALAMA derece", round(math.degrees(aci), 1), "kutu", V.min(0).round(3), V.max(0).round(3))

# 2) Kemikleri kutu oranıyla taşı (x için gövde genişliği, kuyruk ve bacak sonra düzeltilir)
klo, khi = KV.min(0), KV.max(0)
govde = lambda P: P[(P[:, 2] > 0.45 * P[:, 2].max())]
kg, hg = govde(KV), govde(V)
kx = np.percentile(np.abs(kg[:, 0]), 90)
hx = np.percentile(np.abs(hg[:, 0]), 90)
olc = np.array([hx / kx, (hi[1] - lo[1]) / (khi[1] - klo[1]), (hi[2] - lo[2]) / (khi[2] - klo[2])])


def tasi(p):
    q = (np.array(p) - np.array([0, (klo[1] + khi[1]) / 2, klo[2]])) * olc
    return Vector((q[0], q[1], q[2]))


bpy.context.view_layer.objects.active = arm
arm.select_set(True)
bpy.ops.object.mode_set(mode="EDIT")
eb = arm.data.edit_bones
for b in eb:
    b.head, b.tail = tasi(b.head), tasi(b.tail)


# 3) Bacaklar: yerdeki ayak kümesinden başlayıp yukarı doğru bacağın orta çizgisini izle,
#    eklemleri kendi yüksekliklerinde bu çizginin üstüne koy
Y_ORTA = V[:, 1].mean()


def bacak_cizgisi(on, isaret):
    ceyrek = ((V[:, 1] < Y_ORTA) if on else (V[:, 1] > Y_ORTA)) & (V[:, 0] * isaret > 0.0)
    taban = V[ceyrek & (V[:, 2] < 0.04)]
    if len(taban) < 4:
        return None
    onceki = taban[:, :2].mean(0)
    zs, xy = [0.0], [onceki]
    for z in np.arange(0.03, 0.56, 0.025):
        s = V[ceyrek & (np.abs(V[:, 2] - z) < 0.015)]
        s = s[np.linalg.norm(s[:, :2] - onceki, axis=1) < 0.07]
        if len(s) >= 3:
            onceki = s[:, :2].mean(0)
        zs.append(z)
        xy.append(onceki)
    xy = np.array(xy)
    return lambda z: np.array([np.interp(z, zs, xy[:, 0]), np.interp(z, zs, xy[:, 1])])


CIZGI = {(on, i): bacak_cizgisi(on, i) for on in (True, False) for i in (1, -1)}
for b in eb:
    n = b.name
    if not (n.startswith(("front_leg_", "back_leg_")) and n[-2:] in ("_l", "_r")):
        continue
    if any(k in n for k in ("pelvis", "shoulder")):
        continue
    f = CIZGI[(n.startswith("front"), 1 if n.endswith("_l") else -1)]
    if f is None:
        continue
    for uc in ("head", "tail"):
        p = getattr(b, uc).copy()
        if p.z < 0.5:
            m = f(max(p.z, 0.0))
            p.x, p.y = float(m[0]), float(m[1])
            setattr(b, uc, p)

# 4) Kuyruk: arka bacakların gerisindeki, gövdeden yüksekteki noktalar boyunca dilim merkezleri
kuyruk = sorted([b for b in eb if b.name.startswith("tail_")], key=lambda b: b.head.y)
if kuyruk:
    y0 = kuyruk[0].head.y
    arka_bacak_y = max(b.tail.y for b in eb if b.name.startswith("back_leg_") and b.tail.z < 0.3)
    T = V[(V[:, 1] > max(y0, arka_bacak_y + 0.03)) & (V[:, 2] > 0.25)]
    ys = np.linspace(T[:, 1].min(), T[:, 1].max(), 12)
    cizgi = [kuyruk[0].head.copy()]
    for a, b2 in zip(ys[:-1], ys[1:]):
        s = T[(T[:, 1] >= a) & (T[:, 1] < b2)]
        if len(s) >= 3:
            cizgi.append(Vector(s.mean(0)))
    cizgi.append(Vector(T[np.argmax(T[:, 1])]))
    # çizgiyi eşit uzunluklu parçalara böl
    L = [0.0]
    for i in range(1, len(cizgi)):
        L.append(L[-1] + (cizgi[i] - cizgi[i - 1]).length)

    def nokta(d):
        for i in range(1, len(cizgi)):
            if L[i] >= d:
                t = (d - L[i - 1]) / max(L[i] - L[i - 1], 1e-6)
                return cizgi[i - 1].lerp(cizgi[i], t)
        return cizgi[-1].copy()

    n = len(kuyruk)
    for i, b in enumerate(kuyruk):
        b.use_connect = False
        b.head = nokta(L[-1] * i / n)
        b.tail = nokta(L[-1] * (i + 1) / n)
    print("KUYRUK", len(T), "nokta, boy", round(L[-1], 3))

eklemler = {b.name: [list(b.head), list(b.tail)] for b in eb}
bpy.ops.object.mode_set(mode="OBJECT")
if EKLEM_JSON:
    json.dump({"eklem": eklemler, "nokta": V[::3].round(4).tolist()}, open(EKLEM_JSON, "w"))

bpy.ops.object.select_all(action="SELECT")
bpy.ops.export_scene.gltf(filepath=CIKTI, use_selection=False)
print("YAZILDI", CIKTI)
