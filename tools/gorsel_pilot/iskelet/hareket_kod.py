# Dört ayaklıya kodla animasyon: toynaklar IK ile yere basar, yürüyüş döngüleri sinüsle üretilir.
# blender -b -P hareket_kod.py -- <girdi.glb (m2m_duzelt çıktısı)> <cikti.glb> [onizleme_klasoru]
# Model -Y'ye bakar, Z yukarı. Kemik adları Mesh2Motion at/tilki şablonu.
import bpy, sys, os, math
from mathutils import Matrix, Vector, Quaternion

arg = sys.argv[sys.argv.index("--") + 1:]
GIRDI, CIKTI = os.path.abspath(arg[0]), os.path.abspath(arg[1])
ONIZ = os.path.abspath(arg[2]) if len(arg) > 2 else None
FPS = 24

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

BACAK = {  # ad: (IK zinciri sonu, zincir boyu, toynak kemiği)
    "on_sol": ("front_leg_ankle_l", 3, "front_leg_foot_l"),
    "on_sag": ("front_leg_ankle_r", 3, "front_leg_foot_r"),
    "arka_sol": ("back_leg_ankle_l", 3, "back_leg_foot_l"),
    "arka_sag": ("back_leg_ankle_r", 3, "back_leg_foot_r"),
}


def bacak_x_duzelt():
    """Arka bacak kemiklerini gövdedeki gerçek bacak eksenine taşır (_l = +x, ön bacaklarla aynı)."""
    import numpy as np
    V = np.array([tuple(mesh.matrix_world @ v.co) for v in mesh.data.vertices])
    bpy.context.view_layer.objects.active = arm
    bpy.ops.object.mode_set(mode="EDIT")
    eb = arm.data.edit_bones
    for yan, isaret in (("l", 1), ("r", -1)):
        zincir = [f"back_leg_{p}_{yan}" for p in ("upper", "lower", "ankle", "foot", "toe", "leaf")]
        for ad in zincir:
            b = eb[ad]
            for uc in ("head", "tail"):
                p = getattr(b, uc)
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
    bos = sum(1 for v in mesh.data.vertices if not v.groups)
    print("AGIRLIKSIZ", bos, "/", len(mesh.data.vertices))


def ik_kur():
    bpy.context.view_layer.objects.active = arm
    bpy.ops.object.mode_set(mode="EDIT")
    eb = arm.data.edit_bones
    for ad, (son, _, _) in BACAK.items():
        b = eb.new("ik_" + ad)
        b.head = eb[son].tail.copy()
        b.tail = b.head + Vector((0, 0, 0.05))
        b.parent = eb["root"]
        b.use_deform = False
    bpy.ops.object.mode_set(mode="POSE")
    for ad, (son, n, _) in BACAK.items():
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


def don_ver(ad, eksen, aci):  # armatür uzayı ekseni etrafında dönüş
    r = R(ad)
    q = (r.inverted() @ Matrix.Rotation(aci, 3, eksen) @ r).to_quaternion()
    PB[ad].rotation_mode = "QUATERNION"
    PB[ad].rotation_quaternion = q


def yumusak(t):
    return t * t * (3 - 2 * t)


# Yürüyüşler: faz (bacak başına döngüdeki başlangıç), yerde kalma oranı, adım boyu, kaldırma, süre (s)
YURUYUS = {
    "Walk": dict(faz={"arka_sol": 0.0, "on_sol": 0.25, "arka_sag": 0.5, "on_sag": 0.75}, yer=0.66,
                 adim=0.26, kalk=0.07, sure=1.0, zipla=0.008, egim=1.5, bas=4.0, kuyruk=6.0),
    "Trot": dict(faz={"arka_sol": 0.0, "on_sag": 0.0, "arka_sag": 0.5, "on_sol": 0.5}, yer=0.45,
                 adim=0.36, kalk=0.10, sure=0.62, zipla=0.018, egim=2.0, bas=3.0, kuyruk=8.0),
    "Run": dict(faz={"arka_sol": 0.0, "arka_sag": 0.1, "on_sol": 0.45, "on_sag": 0.55}, yer=0.34,
                adim=0.55, kalk=0.13, sure=0.46, zipla=0.035, egim=6.0, bas=8.0, kuyruk=14.0),
}


def kare_yaz(f):
    for pb in PB:
        if pb.name.startswith("ik_"):
            pb.keyframe_insert("location", frame=f)
        else:
            pb.keyframe_insert("location", frame=f)
            pb.keyframe_insert("rotation_quaternion", frame=f)


def sifirla():
    for pb in PB:
        pb.location = (0, 0, 0)
        pb.rotation_mode = "QUATERNION"
        pb.rotation_quaternion = (1, 0, 0, 0)


def yuruyus(ad, p):
    n = round(p["sure"] * FPS)
    for f in range(n + 1):
        t = (f % n) / n
        sifirla()
        for bacak, faz in p["faz"].items():
            u = (t - faz) % 1.0
            if u < p["yer"]:  # yerde: gövdeye göre geriye (+Y) kayar
                y = -p["adim"] / 2 + p["adim"] * (u / p["yer"])
                z = 0.0
                buk = 0.0
            else:  # havada: öne döner, yay çizer
                s = (u - p["yer"]) / (1 - p["yer"])
                y = p["adim"] / 2 - p["adim"] * yumusak(s)
                z = p["kalk"] * math.sin(math.pi * s)
                buk = math.sin(math.pi * s)
            konum_ver("ik_" + bacak, (0, y, z))
            ayak = BACAK[bacak][2]
            don_ver(ayak, Vector((1, 0, 0)), math.radians(-55 if bacak.startswith("on") else 35) * buk)
        iki = math.sin(4 * math.pi * t)  # adım başına bir iniş çıkış
        tek = math.sin(2 * math.pi * t)
        gov = iki if ad != "Run" else tek
        konum_ver("hips", (0, 0, p["zipla"] * gov))
        don_ver("hips", Vector((1, 0, 0)), math.radians(p["egim"]) * (tek if ad == "Run" else 0.3 * iki))
        don_ver("spine_6", Vector((1, 0, 0)), math.radians(p["bas"]) * -gov)
        don_ver("head", Vector((1, 0, 0)), math.radians(p["bas"] * 0.5) * -gov)
        for i, k in enumerate(["tail_1", "tail_2", "tail_3", "tail_4"]):
            don_ver(k, Vector((0, 0, 1)), math.radians(p["kuyruk"]) * math.sin(2 * math.pi * t - 0.6 * i))
        kare_yaz(f)
    return n


def bekle(ad):
    n = 4 * FPS
    for f in range(n + 1):
        t = (f % n) / n
        sifirla()
        nefes = math.sin(2 * math.pi * 2 * t)
        konum_ver("hips", (0, 0, 0.003 * nefes))
        don_ver("spine_2", Vector((1, 0, 0)), math.radians(0.8) * nefes)
        don_ver("spine_6", Vector((1, 0, 0)), math.radians(3) * math.sin(2 * math.pi * t))
        don_ver("head", Vector((0, 0, 1)), math.radians(6) * math.sin(2 * math.pi * t + 1))
        for i, k in enumerate(["tail_1", "tail_2", "tail_3", "tail_4"]):
            don_ver(k, Vector((0, 0, 1)), math.radians(5) * math.sin(2 * math.pi * 2 * t - 0.7 * i))
        seg = max(0.0, math.sin(2 * math.pi * (t * 2))) ** 8  # ara ara kulak oynatma
        for k in ("ear_1_l", "ear_1_r"):
            don_ver(k, Vector((1, 0, 0)), math.radians(-18) * seg)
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
pisir("Idle", lambda: bekle("Idle"))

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
    eg = getattr(a, "fcurves", None)
    if eg is None:  # Blender 5 katmanlı eylem
        eg = [fc for l in a.layers for s in l.strips for cb in s.channelbags for fc in cb.fcurves]
        sil = [fc for fc in eg if '"ik_' in fc.data_path]
        for l in a.layers:
            for s in l.strips:
                for cb in s.channelbags:
                    for fc in [fc for fc in cb.fcurves if '"ik_' in fc.data_path]:
                        cb.fcurves.remove(fc)
    else:
        for fc in [fc for fc in eg if '"ik_' in fc.data_path]:
            eg.remove(fc)

bpy.ops.export_scene.gltf(filepath=CIKTI, export_animations=True, export_animation_mode="ACTIONS")
print("YAZILDI", CIKTI)

if ONIZ:  # yandan hafif önizleme kareleri (Workbench)
    os.makedirs(ONIZ, exist_ok=True)
    kam = bpy.data.objects.new("kam", bpy.data.cameras.new("kam"))
    sahne.collection.objects.link(kam)
    kam.data.type = "ORTHO"
    kam.data.ortho_scale = 2.2
    kam.location = (3.0, -0.4, 0.5)
    kam.rotation_euler = (math.radians(90), 0, math.radians(90))
    sahne.camera = kam
    bpy.ops.mesh.primitive_plane_add(size=6, location=(0, 0, 0))
    sahne.render.engine = "BLENDER_WORKBENCH"
    sahne.display.shading.light = "STUDIO"
    sahne.display.shading.color_type = "TEXTURE"
    sahne.render.resolution_x, sahne.render.resolution_y = 480, 300
    for ad in ["Idle", "Walk", "Trot", "Run"]:
        a = bpy.data.actions[ad]
        arm.animation_data.action = a
        bas, son = (int(x) for x in a.frame_range)
        tekrar = 1 if ad == "Idle" else max(2, round(48 / (son - bas)))
        j = 0
        for _ in range(tekrar):
            for f in range(bas, son):
                sahne.frame_set(f)
                sahne.render.filepath = os.path.join(ONIZ, f"{ad}_{j:04d}.png")
                bpy.ops.render.render(write_still=True)
                j += 1
