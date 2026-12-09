# Dört ayaklıya kodla animasyon: ayaklar IK ile yere basar, döngüler sinüsle üretilir.
# blender -b -P hareket_kod.py -- <girdi.glb (Mesh2Motion iskeletli)> <cikti.glb> <tur: at|barghest> [onizleme_klasoru]
# Model -Y'ye bakar, Z yukarı. Kemik adları Mesh2Motion at ve tilki şablonu.
# Hareket listesi wikiden: tools/gorsel_pilot/DURUM.md "Animasyon kodla".
import bpy, sys, os, math
from mathutils import Matrix, Vector

arg = sys.argv[sys.argv.index("--") + 1:]
GIRDI, CIKTI, TUR = os.path.abspath(arg[0]), os.path.abspath(arg[1]), arg[2]
ONIZ = os.path.abspath(arg[3]) if len(arg) > 3 else None
FPS = 24
X, Z = Vector((1, 0, 0)), Vector((0, 0, 1))
# Yön kuralı (öne -Y bakan kemik): X ekseninde + dönüş başı ve ağzı aşağı indirir, kuyruğu kaldırır,
# yukarı bakan kulakta + dönüş kulağı öne, - dönüş arkaya yatırır.

bpy.ops.wm.read_factory_settings(use_empty=True)
bpy.ops.import_scene.gltf(filepath=GIRDI)
for o in list(bpy.data.objects):
    if o.name.startswith("Icosphere"):
        bpy.data.objects.remove(o)
arm = next(o for o in bpy.data.objects if o.type == "ARMATURE")
mesh = next(o for o in bpy.data.objects if o.type == "MESH")
for a in list(bpy.data.actions):
    bpy.data.actions.remove(a)
arm.animation_data_create()
sahne = bpy.context.scene
sahne.render.fps = FPS

# Şablona göre kemikler. bacak: (IK zinciri sonu, zincir boyu, ayak kemiği)
if TUR == "at":
    K = dict(boyun="spine_6", sirt=["spine_1", "spine_2"], kulak=["ear_1_l", "ear_1_r"], agiz="mouth",
             bacak={"on_sol": ("front_leg_ankle_l", 3, "front_leg_foot_l"),
                    "on_sag": ("front_leg_ankle_r", 3, "front_leg_foot_r"),
                    "arka_sol": ("back_leg_ankle_l", 3, "back_leg_foot_l"),
                    "arka_sag": ("back_leg_ankle_r", 3, "back_leg_foot_r")})
    AYAK_BUK = {"on": 24, "arka": 18}
else:  # tilki şablonu (Barghest)
    K = dict(boyun="spine_4", sirt=["spine_1", "spine_2"], kulak=["ear_1_l", "ear_1_r"], agiz="mouth",
             bacak={"on_sol": ("front_leg_lower_l", 2, "front_leg_ankle_l"),
                    "on_sag": ("front_leg_lower_r", 2, "front_leg_ankle_r"),
                    "arka_sol": ("back_leg_ankle_l", 3, "back_leg_foot_l"),
                    "arka_sag": ("back_leg_ankle_r", 3, "back_leg_foot_r")})
    AYAK_BUK = {"on": -50, "arka": 40}
KUYRUK = [f"tail_{i}" for i in range(1, 5)]


def bacak_x_duzelt():
    """Bacak kemiklerini gövdedeki gerçek bacak eksenine taşır (_l = +x). Mesh2Motion bunları ortaya kaydırıyor."""
    import numpy as np
    V = np.array([tuple(mesh.matrix_world @ v.co) for v in mesh.data.vertices])
    bpy.context.view_layer.objects.active = arm
    bpy.ops.object.mode_set(mode="EDIT")
    for b in arm.data.edit_bones:
        n = b.name
        if not (n.startswith(("front_leg_", "back_leg_", "front_humerus_")) and n[-2:] in ("_l", "_r")):
            continue
        if any(s in n for s in ("pelvis", "shoulder", "scapula")):
            continue
        isaret = 1 if n.endswith("_l") else -1
        for uc in ("head", "tail"):
            p = getattr(b, uc).copy()
            s = V[(np.abs(V[:, 2] - p.z) < 0.03) & (np.abs(V[:, 1] - p.y) < 0.08) & (V[:, 0] * isaret > 0.01)]
            if len(s) > 5:
                p.x = float(np.median(s[:, 0]))
                setattr(b, uc, p)
    bpy.ops.object.mode_set(mode="OBJECT")


def yeniden_bagla():
    import bmesh
    mesh.vertex_groups.clear()
    bm = bmesh.new()
    bm.from_mesh(mesh.data)
    once = len(bm.verts)
    bmesh.ops.remove_doubles(bm, verts=bm.verts, dist=1e-4)  # glTF dikişte böler, ısı ağırlığı kopuk parçada çalışmaz
    bm.to_mesh(mesh.data)
    bm.free()
    print("KAYNAK", once, "->", len(mesh.data.vertices))
    for m in list(mesh.modifiers):
        if m.type == "ARMATURE":
            mesh.modifiers.remove(m)
    mw = mesh.matrix_world.copy()
    mesh.parent = None
    mesh.matrix_world = mw
    bpy.ops.object.select_all(action="DESELECT")
    mesh.select_set(True)
    arm.select_set(True)
    bpy.context.view_layer.objects.active = arm
    bpy.ops.object.parent_set(type="ARMATURE_AUTO")
    print("AGIRLIKSIZ", sum(1 for v in mesh.data.vertices if not v.groups), "/", len(mesh.data.vertices))


def ik_kur():
    bpy.context.view_layer.objects.active = arm
    bpy.ops.object.mode_set(mode="EDIT")
    eb = arm.data.edit_bones
    for ad, (son, _, _) in K["bacak"].items():
        b = eb.new("ik_" + ad)
        b.head = eb[son].tail.copy()
        b.tail = b.head + Vector((0, 0, 0.05))
        b.parent = eb["root"]
        b.use_deform = False
    bpy.ops.object.mode_set(mode="POSE")
    for ad, (son, n, _) in K["bacak"].items():
        c = arm.pose.bones[son].constraints.new("IK")
        c.target, c.subtarget, c.chain_count = arm, "ik_" + ad, n
    bpy.ops.object.mode_set(mode="OBJECT")


bacak_x_duzelt()
yeniden_bagla()
ik_kur()
PB = arm.pose.bones


def R(ad):
    return PB[ad].bone.matrix_local.to_3x3()


def konum_ver(ad, delta):  # armatür uzayında öteleme
    PB[ad].location = R(ad).inverted() @ Vector(delta)


def don_ver(ad, eksen, aci):  # armatür uzayı ekseni etrafında dönüş (üstüne ekler)
    if ad not in PB:
        return
    r = R(ad)
    q = (r.inverted() @ Matrix.Rotation(aci, 3, eksen) @ r).to_quaternion()
    PB[ad].rotation_quaternion = PB[ad].rotation_quaternion @ q


def yumusak(t):
    t = min(max(t, 0.0), 1.0)
    return t * t * (3 - 2 * t)


def sifirla():
    for pb in PB:
        pb.location = (0, 0, 0)
        pb.rotation_mode = "QUATERNION"
        pb.rotation_quaternion = (1, 0, 0, 0)


def kare_yaz(f):
    for pb in PB:
        pb.keyframe_insert("location", frame=f)
        pb.keyframe_insert("rotation_quaternion", frame=f)


def ayak(bacak, y, z, buk, yy=0.0):
    """IK hedefini koy. y: öne (-) arkaya (+), z: yerden yükseklik, buk: 0-1 ayak bükümü."""
    konum_ver("ik_" + bacak, (yy, y, z))
    on = "on" if bacak.startswith("on") else "arka"
    if TUR == "at" and on == "on" and z > 0.002:
        # Atın ön dizi (karpus) öne (-Y) kırılır, alt kemik ve toynak geriye (+Y) katlanır
        yan = "_l" if bacak.endswith("_sol") else "_r"
        p = min(z / 0.12, 1.0)
        don_ver("front_leg_upper" + yan, X, math.radians(-28) * p)
        don_ver("front_leg_lower" + yan, X, math.radians(-18) * p)
        don_ver("front_leg_ankle" + yan, X, math.radians(62) * p)
    don_ver(K["bacak"][bacak][2], X, math.radians(AYAK_BUK[on]) * buk)


def kuyruk(aci_yan, aci_dik=0.0, faz=0.0, gecikme=0.6):
    for i, k in enumerate(KUYRUK):
        don_ver(k, Z, aci_yan * math.sin(faz - gecikme * i))
        don_ver(k, X, aci_dik)


# Yürüyüşler: faz (bacağın döngüde kalktığı an), yer (yerde kalma oranı), adım boyu, kaldırma, süre (s)
YURUYUS = {
    "Walk": dict(faz={"arka_sol": 0.0, "on_sol": 0.25, "arka_sag": 0.5, "on_sag": 0.75}, yer=0.66,
                 adim=0.25, kalk=0.06, sure=1.0, zipla=0.008, egim=1.5, bas=4.0, kuyruk=6.0, omurga=0.0),
    "Trot": dict(faz={"arka_sol": 0.0, "on_sag": 0.0, "arka_sag": 0.5, "on_sol": 0.5}, yer=0.48,
                 adim=0.33, kalk=0.085, sure=0.62, zipla=0.016, egim=2.0, bas=3.0, kuyruk=8.0, omurga=0.0),
    "Run": dict(faz={"arka_sol": 0.0, "arka_sag": 0.1, "on_sol": 0.45, "on_sag": 0.55}, yer=0.38,
                adim=0.46, kalk=0.105, sure=0.46, zipla=0.030, egim=5.5, bas=7.0, kuyruk=14.0, omurga=0.0),
}
if TUR == "barghest":  # köpek: daha kısa döngü, dörtnalda omurga esner
    YURUYUS["Walk"].update(sure=0.9, adim=0.24)
    YURUYUS["Trot"].update(sure=0.5, adim=0.32)
    YURUYUS["Run"] = dict(faz={"arka_sol": 0.0, "arka_sag": 0.08, "on_sol": 0.5, "on_sag": 0.58}, yer=0.32,
                          adim=0.6, kalk=0.14, sure=0.40, zipla=0.04, egim=5.0, bas=6.0, kuyruk=6.0, omurga=9.0)


def yuruyus(ad, p):
    n = round(p["sure"] * FPS)
    for f in range(n + 1):
        t = (f % n) / n
        sifirla()
        for bacak, faz in p["faz"].items():
            u = (t - faz) % 1.0
            if u < p["yer"]:  # yerde: gövdeye göre geriye (+Y) kayar
                ayak(bacak, -p["adim"] / 2 + p["adim"] * (u / p["yer"]), 0.0, 0.0)
            else:  # havada: öne döner, yay çizer
                s = (u - p["yer"]) / (1 - p["yer"])
                ayak(bacak, p["adim"] / 2 - p["adim"] * yumusak(s), p["kalk"] * math.sin(math.pi * s),
                     math.sin(math.pi * s))
        iki, tek = math.sin(4 * math.pi * t), math.sin(2 * math.pi * t)
        gov = tek if ad == "Run" else iki
        konum_ver("hips", (0, 0, p["zipla"] * gov))
        don_ver("hips", X, math.radians(p["egim"]) * (tek if ad == "Run" else 0.3 * iki))
        for s_ad in K["sirt"]:  # dörtnalda sırt bükülüp açılır
            don_ver(s_ad, X, math.radians(p["omurga"]) * tek)
        don_ver(K["boyun"], X, math.radians(p["bas"]) * -gov)
        don_ver("head", X, math.radians(p["bas"] * 0.5) * -gov)
        kuyruk(math.radians(p["kuyruk"]), faz=2 * math.pi * t)
        kare_yaz(f)
    return n


def duran_ayaklar(cok=0.0, geri=0.0):
    """Dört ayak yerde. cok: gövdenin çökmesi (m), geri: gövdenin arkaya kayması (m)."""
    for b in K["bacak"]:
        ayak(b, 0.0, 0.0, 0.0)
    konum_ver("hips", (0, geri, -cok))


def bekle():
    n = 4 * FPS
    for f in range(n + 1):
        t = (f % n) / n
        sifirla()
        nefes = math.sin(2 * math.pi * 2 * t)
        duran_ayaklar(cok=-0.003 * nefes)
        don_ver(K["sirt"][1], X, math.radians(0.8) * nefes)
        don_ver(K["boyun"], X, math.radians(3) * math.sin(2 * math.pi * t))
        don_ver("head", Z, math.radians(6) * math.sin(2 * math.pi * t + 1))
        kuyruk(math.radians(5), faz=2 * math.pi * 2 * t, gecikme=0.7)
        seg = max(0.0, math.sin(2 * math.pi * t * 2)) ** 8  # ara ara kulak oynatma
        for k in K["kulak"]:
            don_ver(k, X, math.radians(-18) * seg)
        kare_yaz(f)
    return n


def hirla():  # Barghest: çöküp geri çekilir, baş alçak, ağız açık titrer, kulaklar geride
    n = 2 * FPS
    for f in range(n + 1):
        t = (f % n) / n
        sifirla()
        titre = math.sin(2 * math.pi * 12 * t)
        duran_ayaklar(cok=0.05 + 0.004 * titre, geri=0.04)
        don_ver(K["boyun"], X, math.radians(14))
        don_ver("head", X, math.radians(-8 + 1.5 * titre))
        don_ver(K["agiz"], X, math.radians(18 + 4 * abs(titre)))
        for k in K["kulak"]:
            don_ver(k, X, math.radians(-30))
        kuyruk(math.radians(2), aci_dik=math.radians(-12), faz=2 * math.pi * 6 * t)
        kare_yaz(f)
    return n


def kokla():  # baş yerde, burun sağa sola tarar, kuyruk yavaş sallanır
    n = 3 * FPS
    for f in range(n + 1):
        t = (f % n) / n
        sifirla()
        duran_ayaklar(cok=0.05)
        don_ver(K["sirt"][1], X, math.radians(6))
        don_ver(K["boyun"], X, math.radians(24))
        don_ver("head", X, math.radians(4))
        don_ver("head", Z, math.radians(16) * math.sin(2 * math.pi * t))
        don_ver("nose", X, math.radians(-5) * max(0.0, math.sin(2 * math.pi * 9 * t)))
        kuyruk(math.radians(10), faz=2 * math.pi * 1.5 * t)
        kare_yaz(f)
    return n


def atil():  # tek seferlik: çömel, öne sıçra, kon, geri dön (yerinde)
    n = round(1.3 * FPS)
    for f in range(n + 1):
        t = f / n
        sifirla()
        cok = 0.07 * yumusak(t / 0.3) * (1 - yumusak((t - 0.3) / 0.1))  # 0-0.3 çömel
        ucus = yumusak((t - 0.35) / 0.25) * (1 - yumusak((t - 0.75) / 0.25))  # 0.35-1.0 sıçra ve dön
        yuks = 0.14 * math.sin(math.pi * min(max((t - 0.35) / 0.3, 0), 1))
        ileri = -0.35 * ucus
        konum_ver("hips", (0, ileri + 0.03 * cok / 0.07, yuks - cok))
        don_ver("hips", X, math.radians(-12) * math.sin(math.pi * min(max((t - 0.35) / 0.3, 0), 1)))
        for b in K["bacak"]:
            on = b.startswith("on")
            havada = math.sin(math.pi * min(max((t - (0.36 if on else 0.42)) / 0.28, 0), 1))
            ayak(b, ileri + (-0.28 if on else 0.08) * havada, (0.22 if on else 0.08) * havada,
                 (0.3 if on else 1.0) * havada)  # ön ayaklar öne uzanır, arka ayaklar iter
        don_ver(K["agiz"], X, math.radians(25) * ucus)
        don_ver(K["boyun"], X, math.radians(10) * (cok / 0.07) - math.radians(8) * ucus)
        for k in K["kulak"]:
            don_ver(k, X, math.radians(-25) * max(cok / 0.07, ucus))
        kuyruk(0.0, aci_dik=math.radians(15) * ucus)
        kare_yaz(f)
    return n


def cirpin():  # yakalanınca: gövde kıvranır, bacaklar debelenir, baş sallanır
    n = round(1.5 * FPS)
    for f in range(n + 1):
        t = (f % n) / n
        w = 2 * math.pi * t
        sifirla()
        konum_ver("hips", (0.02 * math.sin(3 * w), 0, -0.03 + 0.02 * math.sin(4 * w)))
        don_ver("hips", Z, math.radians(14) * math.sin(3 * w))
        don_ver("hips", Vector((0, 1, 0)), math.radians(8) * math.sin(2 * w + 1))
        for i, b in enumerate(K["bacak"]):
            s = math.sin(4 * w + i * 1.7)
            ayak(b, 0.06 * s, 0.05 * max(0.0, math.sin(4 * w + i * 1.7 + 1.5)), max(0.0, s))
        don_ver(K["boyun"], Z, math.radians(18) * math.sin(5 * w))
        don_ver("head", X, math.radians(8) * math.sin(6 * w))
        don_ver(K["agiz"], X, math.radians(12) * (1 + math.sin(7 * w)))
        kuyruk(math.radians(20), faz=6 * w, gecikme=0.9)
        kare_yaz(f)
    return n


def saha_kalk():  # Dullahan atı: arka ayaklar yerde sabit, ön gövde şaha kalkar, ön toynaklar havada eşinir
    n = round(2.2 * FPS)
    for f in range(n + 1):
        t = f / n
        w = 2 * math.pi * t
        # 0..0.18 hafif çökme, 0.14..0.82 şaha kalkış + havada tutuş, 0.82..1.0 yere iniş
        cok = 0.045 * yumusak(t / 0.16) * (1.0 - yumusak((t - 0.16) / 0.10))
        kalk = yumusak((t - 0.12) / 0.22) * (1.0 - yumusak((t - 0.68) / 0.24))
        kon = 0.03 * yumusak((t - 0.86) / 0.07) * (1.0 - yumusak((t - 0.93) / 0.07))
        sifirla()
        konum_ver("hips", (0, 0.08 * kalk + 0.03 * (cok / 0.045), -0.055 * kalk - cok - kon))
        don_ver("hips", X, math.radians(-42) * kalk)
        for s_ad in K["sirt"]:
            don_ver(s_ad, X, math.radians(-6) * kalk)
        # Arka ayaklar yere sağlam basar
        for b in ("arka_sol", "arka_sag"):
            ayak(b, 0.015 * kalk, 0.0, 0.0)
        # Ön ayaklar havaya kalkar, toynaklar doğal geriye bükülü şekilde havayı eşeler
        for b, faz in (("on_sol", 0.0), ("on_sag", math.pi)):
            es = math.sin(4 * w + faz) * kalk
            ayak(b, 0.14 * kalk - 0.06 * es, 0.36 * kalk + 0.05 * es, 0.85 * kalk)
        don_ver(K["boyun"], X, math.radians(16) * kalk)
        don_ver("head", X, math.radians(12) * kalk)
        don_ver(K["agiz"], X, math.radians(16) * kalk)
        for k in K["kulak"]:
            don_ver(k, X, math.radians(-22) * kalk)
        kuyruk(math.radians(8), aci_dik=math.radians(-10) * kalk, faz=2 * w)
        kare_yaz(f)
    return n


def pisir(ad, uretici):
    kaynak = bpy.data.actions.new(ad + "_kaynak")
    arm.animation_data.action = kaynak
    n = uretici()
    bpy.context.view_layer.objects.active = arm
    bpy.ops.object.mode_set(mode="POSE")
    bpy.ops.pose.select_all(action="SELECT")
    bpy.ops.nla.bake(frame_start=0, frame_end=n, only_selected=False, visual_keying=True,
                     clear_constraints=False, use_current_action=False, bake_types={"POSE"})
    bpy.ops.object.mode_set(mode="OBJECT")
    yeni = arm.animation_data.action
    yeni.name = ad
    yeni.use_fake_user = True
    bpy.data.actions.remove(kaynak)
    print("EYLEM", ad, n, "kare")


for ad, p in YURUYUS.items():
    pisir(ad, lambda ad=ad, p=p: yuruyus(ad, p))
pisir("Idle", bekle)
if TUR == "at":
    pisir("Rear", saha_kalk)
if TUR == "barghest":
    pisir("Growl", hirla)
    pisir("Sniff", kokla)
    pisir("Pounce", atil)
    pisir("Struggle", cirpin)

# IK artık gerekmiyor: kısıtları ve yardımcı kemikleri sil, eylemlerden eğrilerini at
bpy.ops.object.mode_set(mode="POSE")
for pb in PB:
    for c in list(pb.constraints):
        pb.constraints.remove(c)
bpy.ops.object.mode_set(mode="EDIT")
for b in [b for b in arm.data.edit_bones if b.name.startswith("ik_")]:
    arm.data.edit_bones.remove(b)
bpy.ops.object.mode_set(mode="OBJECT")
for a in bpy.data.actions:
    if hasattr(a, "layers"):  # Blender 5 katmanlı eylem
        for l in a.layers:
            for s in l.strips:
                for cb in s.channelbags:
                    for fc in [fc for fc in cb.fcurves if '"ik_' in fc.data_path]:
                        cb.fcurves.remove(fc)

bpy.ops.export_scene.gltf(filepath=CIKTI, export_animations=True, export_animation_mode="ACTIONS")
print("YAZILDI", CIKTI)

if ONIZ:  # yandan hafif önizleme kareleri (Workbench)
    os.makedirs(ONIZ, exist_ok=True)
    kam = bpy.data.objects.new("kam", bpy.data.cameras.new("kam"))
    sahne.collection.objects.link(kam)
    kam.data.type = "ORTHO"
    kam.data.ortho_scale = 2.2
    kam.location = (3.0, -0.4, 0.95)
    kam.rotation_euler = (math.radians(81), 0, math.radians(90))
    dunya = bpy.data.worlds.new("fon")
    dunya.color = (0.55, 0.55, 0.58)
    sahne.world = dunya
    sahne.render.film_transparent = False
    sahne.camera = kam
    bpy.ops.mesh.primitive_plane_add(size=6, location=(0, 0, 0))
    sahne.render.engine = "BLENDER_WORKBENCH"
    sahne.display.shading.light = "STUDIO"
    sahne.display.shading.color_type = "TEXTURE"
    sahne.render.resolution_x, sahne.render.resolution_y = 480, 300
    for a in [a for a in bpy.data.actions if a.use_fake_user]:
        arm.animation_data.action = a
        bas, son = (int(x) for x in a.frame_range)
        uzun = son - bas
        tekrar = max(1, round(96 / max(uzun, 1)))  # her eylem ~4 s
        j = 0
        for _ in range(tekrar):
            for f in range(bas, son):
                sahne.frame_set(f)
                sahne.render.filepath = os.path.join(ONIZ, f"{a.name}_{j:04d}.png")
                bpy.ops.render.render(write_still=True)
                j += 1
