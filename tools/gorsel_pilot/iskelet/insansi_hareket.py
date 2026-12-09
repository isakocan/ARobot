# İnsansıya kodla animasyon: ayaklar IK ile yere basar, gövde, kollar ve baş döngülerle hareket eder.
# blender -b -P insansi_hareket.py -- <insansi_iskelet çıktısı.glb> <cikti.glb> <tur: gremlin|...> [onizleme_klasoru]
# Yüz -Y'ye bakar, Z yukarı. Hareket listesi wikiden: tools/gorsel_pilot/DURUM.md "Animasyon kodla".
# Yön kuralı (armatür uzayı): X ekseninde + dönüş gövdeyi ve başı öne eğer, aşağı sarkan kolu geriye atar.
import bpy, sys, os, math
from mathutils import Matrix, Vector

arg = sys.argv[sys.argv.index("--") + 1:]
GIRDI, CIKTI, TUR = os.path.abspath(arg[0]), os.path.abspath(arg[1]), arg[2]
ONIZ = os.path.abspath(arg[3]) if len(arg) > 3 else None
FPS = 24
X, Y, Z = Vector((1, 0, 0)), Vector((0, 1, 0)), Vector((0, 0, 1))

bpy.ops.wm.read_factory_settings(use_empty=True)
bpy.ops.import_scene.gltf(filepath=GIRDI)
arm = next(o for o in bpy.data.objects if o.type == "ARMATURE")
for a in list(bpy.data.actions):
    bpy.data.actions.remove(a)
arm.animation_data_create()
sahne = bpy.context.scene
sahne.render.fps = FPS
H = arm.data.bones["Head"].tail_local.z  # boy

# IK: ayak bileğine hedef kemik
bpy.context.view_layer.objects.active = arm
bpy.ops.object.mode_set(mode="EDIT")
eb = arm.data.edit_bones
for yan in ("Left", "Right"):
    b = eb.new("ik_" + yan)
    b.head = eb[yan + "LowerLeg"].tail.copy()
    b.tail = b.head + Vector((0, 0, 0.05 * H))
    b.parent = eb["Root"]
    b.use_deform = False
bpy.ops.object.mode_set(mode="POSE")
for yan in ("Left", "Right"):
    c = arm.pose.bones[yan + "LowerLeg"].constraints.new("IK")
    c.target, c.subtarget, c.chain_count = arm, "ik_" + yan, 2
bpy.ops.object.mode_set(mode="OBJECT")
PB = arm.pose.bones
KUYRUK = [b.name for b in PB if b.name.startswith("Tail")]


def R(ad):
    return PB[ad].bone.matrix_local.to_3x3()


def konum_ver(ad, delta):
    PB[ad].location = R(ad).inverted() @ (Vector(delta) * H)


def don_ver(ad, eksen, derece):
    if ad not in PB:
        return
    r = R(ad)
    q = (r.inverted() @ Matrix.Rotation(math.radians(derece), 3, eksen) @ r).to_quaternion()
    PB[ad].rotation_quaternion = PB[ad].rotation_quaternion @ q


def sifirla():
    for pb in PB:
        pb.location = (0, 0, 0)
        pb.rotation_mode = "QUATERNION"
        pb.rotation_quaternion = (1, 0, 0, 0)


def kare_yaz(f):
    for pb in PB:
        pb.keyframe_insert("location", frame=f)
        pb.keyframe_insert("rotation_quaternion", frame=f)


def yumusak(t):
    t = min(max(t, 0.0), 1.0)
    return t * t * (3 - 2 * t)


def tepe(t, a, b):  # a-b arasında 0->1->0 yay
    return math.sin(math.pi * min(max((t - a) / (b - a), 0.0), 1.0))


def ayak(yan, y, z, buk=0.0, x=0.0):  # boya oranla; y öne (-), z yukarı
    konum_ver("ik_" + yan, (x, y, z))
    don_ver(yan + "Foot", X, buk)


def kol(yan, ileri=0.0, ac=0.0, dirsek=0.0):
    """ileri: kolu öne kaldırma (derece), ac: yana açma, dirsek: dirseği bükme (öne)."""
    don_ver(yan + "UpperArm", X, -ileri)
    don_ver(yan + "UpperArm", Y, -ac if yan == "Left" else ac)
    don_ver(yan + "LowerArm", X, -dirsek)


def egil(derece, burk=0.0):  # gövdeyi öne eğ ve yana burk, omurgaya dağıt
    for k, pay in (("Spine", 0.4), ("Chest", 0.35), ("UpperChest", 0.25)):
        don_ver(k, X, derece * pay)
        don_ver(k, Z, burk * pay)


def kuyruk(yan, dik=0.0, faz=0.0):
    for i, k in enumerate(KUYRUK):
        don_ver(k, Z, yan * math.sin(faz - 0.7 * i))
        don_ver(k, X, dik)


# ---- Ortak hareketler ----
def yuruyus(sure, adim, kalk, egim, kol_salla, zipla, cokme=0.0):
    n = round(sure * FPS)
    for f in range(n + 1):
        t = (f % n) / n
        sifirla()
        for yan, faz in (("Left", 0.0), ("Right", 0.5)):
            u = (t - faz) % 1.0
            yer = 0.6 if kalk < 0.08 else 0.4
            if u < yer:
                ayak(yan, -adim / 2 + adim * u / yer, 0.0)
            else:
                s = (u - yer) / (1 - yer)
                ayak(yan, adim / 2 - adim * yumusak(s), kalk * math.sin(math.pi * s), -25 * math.sin(math.pi * s))
        tek, iki = math.sin(2 * math.pi * t), math.cos(4 * math.pi * t)
        konum_ver("Hips", (0, 0, -cokme - zipla * (0.5 + 0.5 * iki)))
        don_ver("Hips", Z, 6 * tek)
        don_ver("Hips", Y, 3 * tek)
        egil(egim, -8 * tek)
        don_ver("Head", X, -egim * 0.6)
        kol("Left", ileri=kol_salla * tek, dirsek=15 + 10 * max(0, tek))
        kol("Right", ileri=-kol_salla * tek, dirsek=15 + 10 * max(0, -tek))
        kuyruk(12, dik=-10, faz=2 * math.pi * t)
        kare_yaz(f)
    return n


def bekle():
    n = 4 * FPS
    for f in range(n + 1):
        t = (f % n) / n
        sifirla()
        nefes = math.sin(2 * math.pi * 2 * t)
        ayak("Left", 0, 0)
        ayak("Right", 0, 0)
        konum_ver("Hips", (0, 0, -0.01 + 0.004 * nefes))
        egil(4 + 1.5 * nefes)
        don_ver("Head", Z, 15 * math.sin(2 * math.pi * t))
        don_ver("Head", X, 4 * math.sin(2 * math.pi * 2 * t + 1))
        kol("Left", ileri=3 * nefes, dirsek=12)
        kol("Right", ileri=3 * nefes, dirsek=12)
        kuyruk(10, dik=-8, faz=2 * math.pi * 2 * t)
        kare_yaz(f)
    return n


def cirpin():  # yakalanınca: kıvranır, kollar savrulur, ayaklar debelenir
    n = round(1.5 * FPS)
    for f in range(n + 1):
        w = 2 * math.pi * (f % n) / n
        sifirla()
        for i, yan in enumerate(("Left", "Right")):
            ayak(yan, 0.04 * math.sin(4 * w + 2 * i), 0.04 * max(0, math.sin(4 * w + 2 * i)))
        konum_ver("Hips", (0.02 * math.sin(3 * w), 0, -0.04))
        egil(10 + 8 * math.sin(2 * w), burk=25 * math.sin(3 * w))
        don_ver("Head", Z, 30 * math.sin(5 * w))
        kol("Left", ileri=60 + 40 * math.sin(5 * w), ac=30, dirsek=40 + 30 * math.sin(6 * w))
        kol("Right", ileri=60 + 40 * math.sin(5 * w + 2), ac=30, dirsek=40 + 30 * math.sin(6 * w + 1))
        kuyruk(30, faz=6 * w)
        kare_yaz(f)
    return n


# ---- Gremlin ----
def kokla():  # makineyi koklar: öne eğilip uzanır, burnu kıpırdar, eller merakla önde
    n = 3 * FPS
    for f in range(n + 1):
        t = (f % n) / n
        sifirla()
        ayak("Left", 0.03, 0)
        ayak("Right", -0.05, 0)
        konum_ver("Hips", (0, 0, -0.07))
        egil(28, burk=8 * math.sin(2 * math.pi * t))
        don_ver("Neck", X, -10)
        don_ver("Head", X, -10 + 6 * math.sin(2 * math.pi * 6 * t) * (math.sin(2 * math.pi * t) > 0))
        don_ver("Head", Z, 20 * math.sin(2 * math.pi * t))
        kol("Left", ileri=45, dirsek=70)
        kol("Right", ileri=40 + 10 * math.sin(2 * math.pi * 2 * t), dirsek=75)
        kuyruk(15, faz=2 * math.pi * 1.5 * t)
        kare_yaz(f)
    return n


def atla():  # robotun üstüne atlar: çömel, öne ve yukarı sıçra, kon, geri dön (yerinde)
    n = round(1.4 * FPS)
    for f in range(n + 1):
        t = f / n
        cok = 0.12 * yumusak(t / 0.3) * (1 - yumusak((t - 0.3) / 0.08))
        ucus = tepe(t, 0.33, 0.72)
        ileri = -0.30 * yumusak((t - 0.33) / 0.39) * (1 - yumusak((t - 0.8) / 0.2))
        sifirla()
        konum_ver("Hips", (0, ileri, 0.30 * ucus - cok))
        for yan in ("Left", "Right"):
            ayak(yan, ileri + 0.06 * ucus, 0.22 * ucus, -20 * ucus)
        egil(25 * (cok / 0.12) + 10 * ucus)
        don_ver("Head", X, -15 * ucus)
        kol("Left", ileri=-30 * (cok / 0.12) + 110 * ucus, ac=10, dirsek=20)
        kol("Right", ileri=-30 * (cok / 0.12) + 110 * ucus, ac=10, dirsek=20)
        kuyruk(0, dik=25 * ucus)
        kare_yaz(f)
    return n


def kurcala():  # çömelip pençeleriyle sırayla kurcalar, başı yana yatar
    n = 2 * FPS
    for f in range(n + 1):
        t = (f % n) / n
        w = 2 * math.pi * t
        sifirla()
        ayak("Left", -0.02, 0, x=0.03)
        ayak("Right", 0.02, 0, x=-0.03)
        konum_ver("Hips", (0, 0, -0.14))
        egil(35)
        don_ver("Head", Y, 15 * math.sin(w))
        don_ver("Head", X, -15)
        kol("Left", ileri=55 + 20 * max(0, math.sin(4 * w)), dirsek=50 - 30 * max(0, math.sin(4 * w)))
        kol("Right", ileri=55 + 20 * max(0, -math.sin(4 * w)), dirsek=50 - 30 * max(0, -math.sin(4 * w)))
        kuyruk(20, faz=2 * w)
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


HAREKET = {"Idle": bekle, "Struggle": cirpin}
if TUR == "gremlin":  # sinsi, kambur, hızlı
    HAREKET.update({
        "Walk": lambda: yuruyus(0.8, 0.20, 0.06, 14, 22, 0.012, cokme=0.02),
        "Run": lambda: yuruyus(0.5, 0.36, 0.12, 25, 45, 0.03, cokme=0.04),
        "Sniff": kokla, "Jump": atla, "Tinker": kurcala})
else:
    HAREKET.update({"Walk": lambda: yuruyus(1.0, 0.22, 0.06, 4, 20, 0.012),
                    "Run": lambda: yuruyus(0.6, 0.38, 0.12, 12, 40, 0.03)})
for ad, fn in HAREKET.items():
    pisir(ad, fn)

# IK yardımcılarını kaldır
bpy.ops.object.mode_set(mode="POSE")
for pb in PB:
    for c in list(pb.constraints):
        pb.constraints.remove(c)
bpy.ops.object.mode_set(mode="EDIT")
for b in [b for b in arm.data.edit_bones if b.name.startswith("ik_")]:
    arm.data.edit_bones.remove(b)
bpy.ops.object.mode_set(mode="OBJECT")
for a in bpy.data.actions:
    if hasattr(a, "layers"):
        for l in a.layers:
            for s in l.strips:
                for cb in s.channelbags:
                    for fc in [fc for fc in cb.fcurves if '"ik_' in fc.data_path]:
                        cb.fcurves.remove(fc)
bpy.ops.export_scene.gltf(filepath=CIKTI, export_animations=True, export_animation_mode="ACTIONS")
print("YAZILDI", CIKTI)

if ONIZ:  # 3/4 önden hafif önizleme (Workbench)
    os.makedirs(ONIZ, exist_ok=True)
    kam = bpy.data.objects.new("kam", bpy.data.cameras.new("kam"))
    sahne.collection.objects.link(kam)
    kam.data.type = "ORTHO"
    kam.data.ortho_scale = 1.6 * H
    a = math.radians(50)
    kam.location = (3.0 * math.sin(a), -3.0 * math.cos(a), 0.75 * H + 0.4)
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
    for a in [a for a in bpy.data.actions if a.use_fake_user]:
        arm.animation_data.action = a
        bas, son = (int(x) for x in a.frame_range)
        tekrar = max(1, round(96 / max(son - bas, 1)))
        j = 0
        for _ in range(tekrar):
            for f in range(bas, son):
                sahne.frame_set(f)
                sahne.render.filepath = os.path.join(ONIZ, f"{a.name}_{j:04d}.png")
                bpy.ops.render.render(write_still=True)
                j += 1
