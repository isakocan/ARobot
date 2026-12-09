# Ifrit: bacak yerine süzülen alev kuyruklu ve göğsünde bağlı kollu ateş ruhu için iskelet + kodla animasyon.
# Kullanım:
#   blender -b -P ifrit_hareket.py -- ../modeller/ifrit.glb insansi_cikti/ifrit_kod.glb [onizleme_klasoru]
import bpy, bmesh, sys, os, math
import numpy as np
from mathutils import Matrix, Vector

arg = sys.argv[sys.argv.index("--") + 1:]
GIRDI, CIKTI = os.path.abspath(arg[0]), os.path.abspath(arg[1])
ONIZ = os.path.abspath(arg[2]) if len(arg) > 2 else None
FPS = 24
X, Y, Z = Vector((1, 0, 0)), Vector((0, 1, 0)), Vector((0, 0, 1))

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

bm = bmesh.new()
bm.from_mesh(mesh.data)
bmesh.ops.remove_doubles(bm, verts=bm.verts, dist=1e-4)
bm.to_mesh(mesh.data)
bm.free()

V = np.array([tuple(v.co) for v in mesh.data.vertices])
lo, hi = V.min(0), V.max(0)
mesh.data.transform(Matrix.Translation(Vector((-(lo[0] + hi[0]) / 2, -V[:, 1].mean(), -lo[2]))))
V = np.array([tuple(v.co) for v in mesh.data.vertices])
H = float(V[:, 2].max())

# Süzülen alev kuyruğu + gururlu üst gövde + boynuzlu baş iskeleti
arm = bpy.data.objects.new("Armature", bpy.data.armatures.new("Armature"))
bpy.context.scene.collection.objects.link(arm)
bpy.context.view_layer.objects.active = arm
bpy.ops.object.mode_set(mode="EDIT")
eb = arm.data.edit_bones


def kemik(ad, z0, z1, ebeveyn=None, bagli=False, deform=True):
    b = eb.new(ad)
    b.head = Vector((0.0, 0.0, z0 * H))
    b.tail = Vector((0.0, 0.0, z1 * H))
    if ebeveyn:
        b.parent = eb[ebeveyn]
        b.use_connect = bagli
    b.use_deform = deform
    return b


b_root = eb.new("Root")
b_root.head, b_root.tail = Vector((0, 0, 0)), Vector((0, 0.1 * H, 0))
b_root.use_deform = False

# Hips gövdenin belinde; kuyruk aşağı doğru, gövde yukarı doğru dallanır
kemik("Hips", 0.42, 0.52, "Root", False)
kemik("Spine", 0.52, 0.64, "Hips", True)
kemik("Chest", 0.64, 0.78, "Spine", True)
kemik("Neck", 0.78, 0.85, "Chest", True)
kemik("Head", 0.85, 1.00, "Neck", True)
# Aşağı sarkan alev kuyruğu kemikleri
kemik("Flame1", 0.42, 0.28, "Hips", False)
kemik("Flame2", 0.28, 0.14, "Flame1", True)
kemik("Flame3", 0.14, 0.00, "Flame2", True)

bpy.ops.object.mode_set(mode="OBJECT")
bpy.ops.object.select_all(action="DESELECT")
mesh.select_set(True)
arm.select_set(True)
bpy.context.view_layer.objects.active = arm
bpy.ops.object.parent_set(type="ARMATURE_AUTO")

arm.animation_data_create()
sahne = bpy.context.scene
sahne.render.fps = FPS
PB = arm.pose.bones


def R(ad):
    return PB[ad].bone.matrix_local.to_3x3()


def konum_ver(ad, delta):
    PB[ad].location = R(ad).inverted() @ (Vector(delta) * H)


def don_ver(ad, eksen, derece):
    r = R(ad)
    q = (r.inverted() @ Matrix.Rotation(math.radians(derece), 3, eksen) @ r).to_quaternion()
    PB[ad].rotation_quaternion = PB[ad].rotation_quaternion @ q


def sifirla():
    for pb in PB:
        pb.location = (0, 0, 0)
        pb.rotation_mode = "QUATERNION"
        pb.rotation_quaternion = (1, 0, 0, 0)
        pb.scale = (1, 1, 1)


def kare_yaz(f):
    for pb in PB:
        pb.keyframe_insert("location", frame=f)
        pb.keyframe_insert("rotation_quaternion", frame=f)
        pb.keyframe_insert("scale", frame=f)


def yumusak(t):
    t = min(max(t, 0.0), 1.0)
    return t * t * (3 - 2 * t)


def tepe(t, a, b):
    return math.sin(math.pi * min(max((t - a) / (b - a), 0.0), 1.0))


def alev_kuyruk(faz, yan=10.0, geri=6.0):
    for i, k in enumerate(("Flame1", "Flame2", "Flame3")):
        don_ver(k, Y, yan * math.sin(faz - 0.9 * i))
        don_ver(k, X, geri + 5 * math.cos(faz - 0.7 * i))


def bekle():  # gururlu süzülme
    n = round(3.5 * FPS)
    for f in range(n + 1):
        t = (f % n) / n
        w = 2 * math.pi * t
        sifirla()
        konum_ver("Hips", (0.012 * math.sin(w), 0, 0.09 + 0.025 * math.sin(w)))
        don_ver("Hips", Y, 3 * math.sin(w))
        don_ver("Chest", X, -3 + 2 * math.sin(2 * w))
        don_ver("Head", Z, 12 * math.sin(w))
        don_ver("Head", X, 4)
        alev_kuyruk(2 * w, yan=9, geri=4)
        kare_yaz(f)
    return n


def suzul():  # öne eğilerek ateş gibi süzülme
    n = round(2.0 * FPS)
    for f in range(n + 1):
        t = (f % n) / n
        w = 2 * math.pi * t
        sifirla()
        konum_ver("Hips", (0.015 * math.sin(w), 0, 0.11 + 0.028 * math.sin(w)))
        don_ver("Spine", X, 8)
        don_ver("Chest", X, 8 + 2 * math.cos(w))
        don_ver("Head", X, -12)
        alev_kuyruk(2 * w, yan=12, geri=20)
        kare_yaz(f)
    return n


def parla():  # öfkeyle büyüyüp parlama (Flare)
    n = round(2.6 * FPS)
    for f in range(n + 1):
        t = (f % n) / n
        w = 2 * math.pi * t
        kab = tepe(t, 0.12, 0.88)
        tit = math.sin(14 * w) * kab
        sifirla()
        konum_ver("Hips", (0, 0, 0.09 + 0.09 * kab))
        sc = 1.0 + 0.22 * kab
        PB["Hips"].scale = (sc, sc, 1.0 + 0.14 * kab)
        don_ver("Spine", X, -8 * kab)
        don_ver("Chest", X, -14 * kab + 2 * tit)
        don_ver("Head", X, -22 * kab + 3 * tit)
        don_ver("Head", Z, 6 * tit)
        alev_kuyruk(4 * w, yan=18 * (0.5 + kab), geri=-8 * kab)
        kare_yaz(f)
    return n


def itme():  # itme saldırısı (Push)
    n = round(1.8 * FPS)
    for f in range(n + 1):
        t = (f % n) / n
        w = 2 * math.pi * t
        if t < 0.34:
            p = yumusak(t / 0.34)
            hy, hz, eg, sc = 0.09 * p, 0.10 + 0.04 * p, -16 * p, 1.0 + 0.08 * p
        elif t < 0.56:
            p = yumusak((t - 0.34) / 0.22)
            hy, hz, eg, sc = 0.09 - 0.25 * p, 0.14 - 0.03 * p, -16 + 44 * p, 1.08 + 0.08 * p
        else:
            p = yumusak((t - 0.56) / 0.44)
            hy, hz, eg, sc = -0.16 * (1 - p), 0.11 - 0.01 * p, 28 * (1 - p), 1.16 - 0.16 * p
        sifirla()
        konum_ver("Hips", (0, hy, hz))
        PB["Chest"].scale = (sc, sc, sc)
        don_ver("Spine", X, eg * 0.5)
        don_ver("Chest", X, eg * 0.5)
        don_ver("Head", X, -eg * 0.45)
        alev_kuyruk(3 * w, yan=12, geri=22 * max(0.0, -hy / 0.16))
        kare_yaz(f)
    return n


def meydan_oku():  # far yakılınca yükselip üstten bakarak meydan okuma (Challenge)
    n = round(3.0 * FPS)
    for f in range(n + 1):
        t = (f % n) / n
        w = 2 * math.pi * t
        yuk = tepe(t, 0.05, 0.92)
        sifirla()
        konum_ver("Hips", (0, 0.02 * yuk, 0.10 + 0.10 * yuk + 0.015 * math.sin(2 * w)))
        sc = 1.0 + 0.10 * yuk
        PB["Chest"].scale = (sc, sc, sc)
        don_ver("Spine", X, -8 * yuk)
        don_ver("Chest", X, -8 * yuk)
        don_ver("Chest", Z, 12 * math.sin(w))
        don_ver("Head", X, 18 * yuk)  # çene hafif aşağı, üstten sert bakış
        don_ver("Head", Z, -8 * math.sin(w))
        alev_kuyruk(2 * w, yan=14, geri=6)
        kare_yaz(f)
    return n


def cirpin():  # Termos'a çekilirken şiddetli kıvranma
    n = round(1.5 * FPS)
    for f in range(n + 1):
        w = 2 * math.pi * (f % n) / n
        sifirla()
        konum_ver("Hips", (0.03 * math.sin(3 * w), 0, 0.08 + 0.025 * math.sin(4 * w)))
        don_ver("Hips", Z, 26 * math.sin(3 * w))
        don_ver("Spine", X, 10 + 12 * math.sin(2 * w))
        don_ver("Chest", Z, -22 * math.sin(4 * w))
        don_ver("Head", Z, 28 * math.sin(5 * w))
        alev_kuyruk(5 * w, yan=28, geri=14)
        kare_yaz(f)
    return n


HAREKET = {
    "Idle": bekle,
    "Glide": suzul,
    "Flare": parla,
    "Push": itme,
    "Challenge": meydan_oku,
    "Struggle": cirpin,
}
for ad, fn in HAREKET.items():
    act = bpy.data.actions.new(ad)
    act.use_fake_user = True
    arm.animation_data.action = act
    n = fn()
    print("EYLEM", ad, n, "kare")

bpy.ops.export_scene.gltf(filepath=CIKTI, export_animations=True, export_animation_mode="ACTIONS")
print("YAZILDI", CIKTI)

if ONIZ:
    os.makedirs(ONIZ, exist_ok=True)
    kam = bpy.data.objects.new("kam", bpy.data.cameras.new("kam"))
    sahne.collection.objects.link(kam)
    kam.data.type = "ORTHO"
    kam.data.ortho_scale = 1.75 * H
    a = math.radians(48)
    kam.location = (3.0 * math.sin(a), -3.0 * math.cos(a), 0.72 * H + 0.4)
    kam.rotation_euler = (math.radians(82), 0, a)
    sahne.camera = kam
    bpy.ops.mesh.primitive_plane_add(size=6, location=(0, 0, 0))
    dunya = bpy.data.worlds.new("fon")
    dunya.color = (0.55, 0.55, 0.58)
    sahne.world = dunya
    sahne.render.engine = "BLENDER_WORKBENCH"
    sahne.display.shading.light = "STUDIO"
    sahne.display.shading.color_type = "TEXTURE"
    sahne.render.resolution_x, sahne.render.resolution_y = 360, 400
    for act in [a for a in bpy.data.actions if a.use_fake_user]:
        arm.animation_data.action = act
        bas, son = (int(x) for x in act.frame_range)
        tekrar = max(1, round(96 / max(son - bas, 1)))
        j = 0
        for _ in range(tekrar):
            for f in range(bas, son):
                sahne.frame_set(f)
                sahne.render.filepath = os.path.join(ONIZ, f"{act.name}_{j:04d}.png")
                bpy.ops.render.render(write_still=True)
                j += 1
