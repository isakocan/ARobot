# A-pozundaki insansı gövdeye iskeleti gövdenin şeklinden çıkarıp kurar ve ağırlıkları verir (nokta koymadan).
# blender -b -P insansi_iskelet.py -- <govde.glb> <cikti.glb> [eklemler.json]
# Varsayım: yüz -Y'ye bakar, Z yukarı, kollar gövdeden ayrı (A-pozu). Karakterin solu +X.
# Kemik adları Unity Humanoid'in otomatik tanıdığı adlar.
import bpy, bmesh, sys, os, json, math
import numpy as np
from mathutils import Vector

arg = sys.argv[sys.argv.index("--") + 1:]
GIRDI, CIKTI = os.path.abspath(arg[0]), os.path.abspath(arg[1])
EKLEM_JSON = os.path.abspath(arg[2]) if len(arg) > 2 else None

bpy.ops.wm.read_factory_settings(use_empty=True)
bpy.ops.import_scene.gltf(filepath=GIRDI)
mesh = next(o for o in bpy.data.objects if o.type == "MESH")
for o in list(bpy.data.objects):
    if o is not mesh:
        mw = mesh.matrix_world.copy()
        if mesh.parent is o:
            mesh.parent = None
            mesh.matrix_world = mw
        bpy.data.objects.remove(o)
bpy.context.view_layer.objects.active = mesh
mesh.select_set(True)
bpy.ops.object.transform_apply(location=True, rotation=True, scale=True)

# Dikişleri kaynaştır (ısı ağırlığı kopuk parçada çalışmaz), küçük kopuk kırıntıları at
bm = bmesh.new()
bm.from_mesh(mesh.data)
bmesh.ops.remove_doubles(bm, verts=bm.verts, dist=1e-4)
bm.to_mesh(mesh.data)
bm.free()

V = np.array([tuple(v.co) for v in mesh.data.vertices])
lo, hi = V.min(0), V.max(0)
from mathutils import Matrix
mesh.data.transform(Matrix.Translation(Vector((-(lo[0] + hi[0]) / 2, -V[:, 1].mean(), -lo[2]))))
V = np.array([tuple(v.co) for v in mesh.data.vertices])
H = V[:, 2].max()
print("BOY", round(H, 3), "kose", len(V))


def dilim(z, t=0.015, maske=None):
    m = np.abs(V[:, 2] - z) < t * H
    if maske is not None:
        m &= maske
    return V[m]


# --- Bacaklar: yerdeki ayaktan yukarı izle, iki bacağın birleştiği yer kasık ---
def bacak_izi(isaret):
    yan = V[:, 0] * isaret > 0.004 * H
    taban = V[yan & (V[:, 2] < 0.03 * H)]
    onceki = taban[:, :2].mean(0)
    iz = [(0.0, onceki)]
    for z in np.arange(0.03, 0.6, 0.02) * H:
        s = dilim(z, maske=yan)
        s = s[np.linalg.norm(s[:, :2] - onceki, axis=1) < 0.09 * H]
        if len(s) >= 3:
            onceki = s[:, :2].mean(0)
        iz.append((z, onceki))
    return iz, taban


def iz_xy(iz, z):
    zs = [a for a, _ in iz]
    return np.array([np.interp(z, zs, [b[0] for _, b in iz]), np.interp(z, zs, [b[1] for _, b in iz])])


izL, tabanL = bacak_izi(1)
izR, tabanR = bacak_izi(-1)

kasik = 0.45 * H  # orta çizgide (|x| küçük) köşe çıkan en alçak yükseklik, iki bacağın arasındaki boşluğun bittiği yer
for z in np.arange(0.12, 0.6, 0.01) * H:
    s = dilim(z, 0.008)
    s = s[s[:, 1] < np.median(V[:, 1]) + 0.03 * H]  # arkadaki kuyruğu sayma
    if len(s) and (np.abs(s[:, 0]) < 0.02 * H).sum() >= 2:
        kasik = z
        break
print("KASIK", round(kasik / H, 3))


# --- Kollar: en dıştaki el, kol ile gövde arasındaki boşluğun bittiği yer koltuk altı ---
def kol(isaret):
    yan = V[:, 0] * isaret > 0
    govde_ust = V[(V[:, 2] > kasik) & yan]
    uc = govde_ust[np.argmax(govde_ust[:, 0] * isaret)]
    el = V[yan & (np.linalg.norm(V - uc, axis=1) < 0.06 * H)].mean(0)
    # koltuk altı: el yüksekliğinden yukarı, dilimde x boyunca 0.03H'den büyük boşluk kalmayana kadar
    koltuk_z, bosluk_x = el[2], abs(el[0]) * 0.6
    for z in np.arange(el[2], 0.95 * H, 0.01 * H):
        s = dilim(z, 0.01, yan)
        if len(s) < 4:
            continue
        xs = np.sort(np.abs(s[:, 0]))
        araliklar = np.diff(xs)
        i = np.argmax(araliklar)
        if araliklar[i] > 0.03 * H and xs[i] > 0.02 * H:
            koltuk_z, bosluk_x = z, (xs[i] + xs[i + 1]) / 2
        elif z > el[2] + 0.05 * H:
            break
    omuz_z = koltuk_z + 0.05 * H
    s = dilim(omuz_z, 0.02, yan & (np.abs(V[:, 0]) > bosluk_x * 0.8) & (np.abs(V[:, 0]) < bosluk_x * 1.4))
    omuz = np.array([isaret * bosluk_x, s[:, 1].mean() if len(s) else 0.0, omuz_z])
    bilek = omuz + (el - omuz) * 0.88
    orta = (omuz + bilek) / 2
    yakin = V[yan & (np.linalg.norm(V - orta, axis=1) < 0.05 * H)]
    dirsek = yakin.mean(0) if len(yakin) > 5 else orta
    return omuz, dirsek, bilek, el + (el - bilek) * 0.6, koltuk_z


omuzL, dirsekL, bilekL, elucL, koltukL = kol(1)
omuzR, dirsekR, bilekR, elucR, koltukR = kol(-1)
omuz_z = (omuzL[2] + omuzR[2]) / 2
print("KOLTUK", round(koltukL / H, 3), round(koltukR / H, 3))


# --- Omurga: gövde dilimlerinin y merkezi (kamburu yakalar), x = 0 ---
def govde_y(z):
    s = dilim(z, 0.02, np.abs(V[:, 0]) < 0.08 * H)
    return float(s[:, 1].mean()) if len(s) else 0.0


kalca_z = kasik + 0.05 * H
boyun_z = omuz_z + 0.04 * H
bas_z = boyun_z + 0.06 * H
omurga_z = np.linspace(kalca_z, boyun_z, 5)  # Hips, Spine, Chest, UpperChest, Neck başları
P = {}
for ad, z in zip(["Hips", "Spine", "Chest", "UpperChest", "Neck"], omurga_z):
    P[ad] = Vector((0.0, govde_y(z), z))
P["Head"] = Vector((0.0, govde_y(bas_z), bas_z))
P["HeadTop"] = Vector((0.0, govde_y(bas_z), H))


def ayak(iz, taban, isaret):
    kalca = iz_xy(iz, kasik)
    bilek_z = 0.06 * H
    diz_z = (kasik + bilek_z) / 2
    on = taban[:, 1].min()
    return (Vector((kalca[0], kalca[1], kasik)), Vector((*iz_xy(iz, diz_z), diz_z)),
            Vector((*iz_xy(iz, bilek_z), bilek_z)), Vector((iz_xy(iz, 0.02 * H)[0], on + 0.04 * H, 0.02 * H)),
            Vector((iz_xy(iz, 0.02 * H)[0], on, 0.015 * H)))


bacakL, bacakR = ayak(izL, tabanL, 1), ayak(izR, tabanR, -1)
for b_ in (bacakL, bacakR):  # dizi hafif öne kır: IK hangi yöne büküleceğini buradan bilir
    b_[1].y -= 0.02 * H
dirsekL[1] += 0.015 * H  # dirsek hafif geriye
dirsekR[1] += 0.015 * H

# --- Kuyruk (varsa): gövdenin gerisinde, kalçadan aşağıdaki noktalar ---
arka = V[:, 1] > np.percentile(V[(V[:, 2] > kasik) & (V[:, 2] < omuz_z)][:, 1], 97) + 0.03 * H
kuyruk_noktalari = V[arka & (V[:, 2] < kalca_z + 0.05 * H)]
kuyruk = None
if len(kuyruk_noktalari) > 80:  # binicinin pelerini (42) kuyruk sayılmasın
    bas = Vector((0.0, govde_y(kasik) + 0.03 * H, kasik + 0.02 * H))
    d = np.linalg.norm(kuyruk_noktalari - np.array(bas), axis=1)
    sira = kuyruk_noktalari[np.argsort(d)]
    parcalar = np.array_split(sira, 5)
    kuyruk = [bas] + [Vector(p.mean(0)) for p in parcalar[1:]] + [Vector(sira[-1])]
    print("KUYRUK", len(kuyruk_noktalari), "nokta")

# --- Armatür ---
arm = bpy.data.objects.new("Armature", bpy.data.armatures.new("Armature"))
bpy.context.scene.collection.objects.link(arm)
bpy.context.view_layer.objects.active = arm
bpy.ops.object.mode_set(mode="EDIT")
eb = arm.data.edit_bones


def kemik(ad, bas, son, ebeveyn=None, bagli=False, deform=True):
    b = eb.new(ad)
    b.head, b.tail = Vector(bas), Vector(son)
    if (b.tail - b.head).length < 1e-4:
        b.tail = b.head + Vector((0, 0, 0.02 * H))
    if ebeveyn:
        b.parent = eb[ebeveyn]
        b.use_connect = bagli
    b.use_deform = deform
    return b


kemik("Root", (0, 0, 0), (0, 0.1 * H, 0), deform=False)
kemik("Hips", P["Hips"], P["Spine"], "Root")
kemik("Spine", P["Spine"], P["Chest"], "Hips", True)
kemik("Chest", P["Chest"], P["UpperChest"], "Spine", True)
kemik("UpperChest", P["UpperChest"], P["Neck"], "Chest", True)
kemik("Neck", P["Neck"], P["Head"], "UpperChest", True)
kemik("Head", P["Head"], P["HeadTop"], "Neck", True)
for yan, (omuz, dirsek, bilek, eluc) in (("Left", (omuzL, dirsekL, bilekL, elucL)),
                                         ("Right", (omuzR, dirsekR, bilekR, elucR))):
    kok = Vector((omuz[0] * 0.3, P["UpperChest"].y, omuz[2]))
    kemik(yan + "Shoulder", kok, omuz, "UpperChest")
    kemik(yan + "UpperArm", omuz, dirsek, yan + "Shoulder", True)
    kemik(yan + "LowerArm", dirsek, bilek, yan + "UpperArm", True)
    kemik(yan + "Hand", bilek, eluc, yan + "LowerArm", True)
for yan, (kalca, diz, bilek, top, uc) in (("Left", bacakL), ("Right", bacakR)):
    kemik(yan + "UpperLeg", kalca, diz, "Hips")
    kemik(yan + "LowerLeg", diz, bilek, yan + "UpperLeg", True)
    kemik(yan + "Foot", bilek, top, yan + "LowerLeg", True)
    kemik(yan + "Toes", top, uc, yan + "Foot", True)
if kuyruk:
    ust = "Hips"
    for i in range(len(kuyruk) - 1):
        kemik(f"Tail{i + 1}", kuyruk[i], kuyruk[i + 1], ust, i > 0)
        ust = f"Tail{i + 1}"
eklemler = {b.name: [list(b.head), list(b.tail)] for b in eb}
bpy.ops.object.mode_set(mode="OBJECT")

# --- Ağırlıklar ---
bpy.ops.object.select_all(action="DESELECT")
mesh.select_set(True)
arm.select_set(True)
bpy.context.view_layer.objects.active = arm
bpy.ops.object.parent_set(type="ARMATURE_AUTO")
bos = sum(1 for v in mesh.data.vertices if not v.groups)
print("AGIRLIKSIZ", bos, "/", len(mesh.data.vertices))

if EKLEM_JSON:
    json.dump({"eklem": eklemler, "nokta": V[::2].round(4).tolist()}, open(EKLEM_JSON, "w"))
bpy.ops.export_scene.gltf(filepath=CIKTI)
print("YAZILDI", CIKTI)
