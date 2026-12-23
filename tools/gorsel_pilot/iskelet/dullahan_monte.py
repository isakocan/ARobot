# Dullahan'ı atına bindirir, kesik başını iki eliyle kucağında tutturur ve birlikte canlandırır.
# Kullanım:
#   blender -b -P dullahan_monte.py -- <cikti.glb> [onizleme_klasoru]
# At: m2m_cikti/dullahan_at_kod.glb, Binici: insansi_cikti/binici_iskelet.glb, Baş: ../modeller/dullahan_bas.glb
import bpy, sys, os, math
from mathutils import Matrix, Vector

arg = sys.argv[sys.argv.index("--") + 1:]
CIKTI = os.path.abspath(arg[0])
ONIZ = os.path.abspath(arg[1]) if len(arg) > 1 else None
ONLY_CHECK = len(arg) > 2 and arg[2] == "check"

KOK = os.path.dirname(os.path.abspath(__file__))
AT_GLB = os.path.join(KOK, "m2m_cikti", "dullahan_at_kod.glb")
BINICI_GLB = os.path.join(KOK, "insansi_cikti", "binici_iskelet.glb")
BAS_GLB = os.path.normpath(os.path.join(KOK, "..", "modeller", "dullahan_bas.glb"))

FPS = 24
X, Y, Z = Vector((1, 0, 0)), Vector((0, 1, 0)), Vector((0, 0, 1))

bpy.ops.wm.read_factory_settings(use_empty=True)
sahne = bpy.context.scene
sahne.render.fps = FPS


def iceri_al(yol):
    onceki = set(bpy.data.objects)
    onceki_act = set(bpy.data.actions)
    bpy.ops.import_scene.gltf(filepath=yol)
    yeni = [o for o in bpy.data.objects if o not in onceki]
    # glTF içe aktarımının eklediği kullanılmayan Icosphere kemik görsellerini temizle
    for o in list(yeni):
        if o.type == "MESH" and o.name.startswith("Icosphere"):
            bpy.data.objects.remove(o)
            yeni.remove(o)
    yeni_act = [a for a in bpy.data.actions if a not in onceki_act]
    return yeni, yeni_act


# 1. At (animasyonlu)
at_obj, at_act = iceri_al(AT_GLB)
at_arm = next(o for o in at_obj if o.type == "ARMATURE")
at_arm.name = "At_Armature"
at_eylemler = {}
for a in at_act:
    a.use_fake_user = True
    at_eylemler[a.name] = a

# 2. Binici (iskeletli)
binici_obj, binici_act = iceri_al(BINICI_GLB)
for a in binici_act:
    bpy.data.actions.remove(a)
b_arm = next(o for o in binici_obj if o.type == "ARMATURE")
b_arm.name = "Binici_Armature"
b_arm.animation_data_create()
H = b_arm.data.bones["Head"].tail_local.z

# Binici ölçeği ve eyer konumu (at boyu = 1.0)
BINICI_OLCEK = 0.84
b_arm.scale = (BINICI_OLCEK, BINICI_OLCEK, BINICI_OLCEK)

# Biniciye bacak IK kur
bpy.context.view_layer.objects.active = b_arm
bpy.ops.object.mode_set(mode="EDIT")
eb = b_arm.data.edit_bones
for yan in ("Left", "Right"):
    b = eb.new("ik_" + yan)
    b.head = eb[yan + "LowerLeg"].tail.copy()
    b.tail = b.head + Vector((0, 0, 0.05 * H))
    b.parent = eb["Root"]
    b.use_deform = False
bpy.ops.object.mode_set(mode="POSE")
PB = b_arm.pose.bones
for yan in ("Left", "Right"):
    c = PB[yan + "LowerLeg"].constraints.new("IK")
    c.target, c.subtarget, c.chain_count = b_arm, "ik_" + yan, 2
bpy.ops.object.mode_set(mode="OBJECT")

# Biniciyi eyer üstüne yerleştir (at boyu = 1.0, eyer y≈+0.04, z≈0.74)
at_arm.animation_data.action = at_eylemler["Idle"]
sahne.frame_set(0)
bpy.context.view_layer.update()

EYER_BONE = "spine_2"
eyer_baslangic = (at_arm.matrix_world @ at_arm.pose.bones[EYER_BONE].head).copy()
BINICI_KONUM = Vector((0.0, 0.045, 0.395))
b_arm.location = BINICI_KONUM.copy()
bpy.context.view_layer.update()

# 3. Kesik baş (dullahan_bas.glb)
bas_obj, _ = iceri_al(BAS_GLB)
bas_mesh = next(o for o in bas_obj if o.type == "MESH")
bas_mesh.name = "Dullahan_Bas"
# Köksüz nesneleri temizle, başı doğrudan sahnede tut
for o in list(bas_obj):
    if o is not bas_mesh:
        mw = bas_mesh.matrix_world.copy()
        if bas_mesh.parent is o:
            bas_mesh.parent = None
            bas_mesh.matrix_world = mw
        bpy.data.objects.remove(o)

BAS_OLCEK = 0.175
bas_mesh.scale = (BAS_OLCEK, BAS_OLCEK, BAS_OLCEK)


# ---- Binici poz yardımcıları ----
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


def egil(derece, burk=0.0):
    for k, pay in (("Spine", 0.4), ("Chest", 0.35), ("UpperChest", 0.25)):
        don_ver(k, X, derece * pay)
        don_ver(k, Z, burk * pay)


def kol(yan, ileri=0.0, ac=0.0, dirsek=0.0, ic=0.0, dirsek_ic=0.0, bilek=0.0):
    if ic:
        don_ver(yan + "UpperArm", Z, -ic if yan == "Left" else ic)
    don_ver(yan + "UpperArm", X, -ileri)
    don_ver(yan + "UpperArm", Y, -ac if yan == "Left" else ac)
    if dirsek_ic:
        don_ver(yan + "LowerArm", Z, -dirsek_ic if yan == "Left" else dirsek_ic)
    don_ver(yan + "LowerArm", X, -dirsek)
    if bilek:
        don_ver(yan + "Hand", X, -bilek)


def yonelt(ad, hedef):
    """Kemiği, ucu dünya konumundaki hedefe bakacak şekilde çevirir."""
    bpy.context.view_layer.update()
    M = b_arm.matrix_world @ PB[ad].matrix
    bas = M.translation
    fark = (M.to_3x3().normalized() @ Y).rotation_difference((Vector(hedef) - bas).normalized())
    L = M.to_3x3().normalized()
    PB[ad].rotation_quaternion = PB[ad].rotation_quaternion @ (L.inverted() @ fark.to_matrix() @ L).to_quaternion()


# Baş kucakta (kullanıcı kararı, 9 Ara): sol dirsek gövde yanında aşağıda, ön kol başın dışından öne uzanır,
# el çenenin altından destekler. Hedefler göğüs kemiğine bağlı, binici sallanınca kol ve baş birlikte kalır.
KUCAK_DIRSEK = Vector((0.155, 0.045, 0.885))
KUCAK_BILEK = Vector((0.158, -0.085, 0.835))
KUCAK_EL = Vector((0.062, -0.150, 0.790))
KUCAK_BAS = Vector((0.095, -0.112, 0.880))
GOGUS0 = None


def kucakla():
    global GOGUS0
    bpy.context.view_layer.update()
    g = b_arm.matrix_world @ PB["UpperChest"].matrix
    if GOGUS0 is None:
        GOGUS0 = g.copy()
    d = g @ GOGUS0.inverted()
    for ad, hedef in (("LeftUpperArm", KUCAK_DIRSEK), ("LeftLowerArm", KUCAK_BILEK), ("LeftHand", KUCAK_EL)):
        yonelt(ad, d @ hedef)


def binici_pozu(bob=0.0, egim_ek=0.0, burk=0.0, salla=0.0):
    """Biniciyi atın gövdesini saracak açıklıkta oturtur, iki elini kucakta başı kavrayacak konuma getirir."""
    sifirla()
    konum_ver("Hips", (0.0, 0.0, bob))
    don_ver("Hips", Y, salla)
    # Bacaklar atın gövdesini dışarıdan sarar, çizmeler üzengi hizasında
    for yan, sgn in (("Left", 1), ("Right", -1)):
        don_ver(yan + "UpperLeg", Z, 38 * sgn)
        don_ver(yan + "UpperLeg", X, -58)
        don_ver(yan + "LowerLeg", X, 66)
        konum_ver("ik_" + yan, (0.115 * sgn, -0.04, 0.095 + bob * 0.3))
        don_ver(yan + "Foot", X, -14)
    egil(8 + egim_ek, burk=burk)
    # Sağ el önde dizginleri tutar, sol kol kesik başı kucakta kavrar
    kol("Right", ileri=24 + 0.3 * egim_ek, ac=-10, dirsek=46, ic=10, dirsek_ic=20, bilek=6)
    kucakla()


# İlk pozu uygula ve başı kucağa yerleştir
binici_pozu()
bpy.context.view_layer.update()

# Baş kucakta, yüzü öne ve biraz yukarı bakar
bas_mesh.location = KUCAK_BAS
bas_mesh.rotation_euler = (math.radians(-8), math.radians(-3), math.radians(10))
bpy.context.view_layer.update()
bas_mw0 = bas_mesh.matrix_world.copy()
bas_mesh.parent = b_arm
bas_mesh.parent_type = "BONE"
bas_mesh.parent_bone = "LeftLowerArm"
bas_mesh.matrix_parent_inverse = (b_arm.matrix_world @ PB["LeftLowerArm"].matrix).inverted()
bas_mesh.matrix_world = bas_mw0
bpy.context.view_layer.update()


def kamera_hazirla(res=(480, 480)):
    kam = bpy.data.objects.new("kam", bpy.data.cameras.new("kam"))
    sahne.collection.objects.link(kam)
    kam.data.type = "ORTHO"
    kam.data.ortho_scale = 1.45
    sahne.camera = kam
    bpy.ops.mesh.primitive_plane_add(size=8, location=(0, 0, 0))
    d = bpy.data.worlds.new("fon")
    d.color = (0.55, 0.55, 0.58)
    sahne.world = d
    sahne.render.engine = "BLENDER_WORKBENCH"
    sahne.display.shading.light = "STUDIO"
    sahne.display.shading.color_type = "TEXTURE"
    sahne.render.resolution_x, sahne.render.resolution_y = res
    return kam


def aci_koy(kam, derece, yukseklik=0.68, olcek=1.45):
    a = math.radians(derece)
    kam.data.ortho_scale = olcek
    kam.location = (3.5 * math.sin(a), -3.5 * math.cos(a), yukseklik + 0.35)
    kam.rotation_euler = (math.radians(84), 0, a)


if ONLY_CHECK:
    os.makedirs(ONIZ, exist_ok=True)
    kam = kamera_hazirla((420, 420))
    for ad, aci, sc in (("capraz_on", 45, 1.42), ("on", 8, 1.38), ("yan", 90, 1.42), ("capraz_arka", 135, 1.42),
                        ("yakin_kucak", 35, 0.65)):
        aci_koy(kam, aci, yukseklik=0.78 if ad == "yakin_kucak" else 0.65, olcek=sc)
        sahne.render.filepath = os.path.join(ONIZ, f"check_{ad}.png")
        bpy.ops.render.render(write_still=True)
    sys.exit(0)


# ---- Animasyonlu sürüş döngülerini pişir (Idle, Walk, Trot, Run) ----
# Binici eylemlerini atın eylemleriyle eşzamanlı olarak hazırla
BINICI_PARAM = {
    "Idle": (0.005, 2.0, 2.5, 0.8),
    "Walk": (0.012, 4.0, 3.0, 2.0),
    "Trot": (0.020, 6.0, 2.5, 2.5),
    "Run": (0.028, 10.0, 2.0, 2.0),
    "Rear": (0.012, 10.0, 2.0, 1.0),
}

# Binici için her at eylemine karşılık gelen kucakta baş sürüş eylemini pişir
for ad in ("Idle", "Walk", "Trot", "Run", "Rear"):
    if ad not in at_eylemler:
        continue
    at_a = at_eylemler[ad]
    bas_k, son_k = (int(x) for x in at_a.frame_range)
    n = max(son_k - bas_k, 1)
    bob_amp, egim_amp, burk_amp, sal_amp = BINICI_PARAM[ad]
    kaynak = bpy.data.actions.new(f"Binici_{ad}_kaynak")
    b_arm.animation_data.action = kaynak
    at_arm.animation_data.action = at_a
    for f in range(bas_k, son_k + 1):
        sahne.frame_set(f)
        bpy.context.view_layer.update()
        eyer_simdi = at_arm.matrix_world @ at_arm.pose.bones[EYER_BONE].head
        eyer_fark = eyer_simdi - eyer_baslangic
        t = ((f - bas_k) % n) / n
        w = 2 * math.pi * t
        binici_pozu(
            bob=-bob_amp * (0.5 + 0.5 * math.cos(2 * w)),
            egim_ek=(egim_amp * math.sin(math.pi * t) if ad == "Rear" else egim_amp * (0.5 + 0.5 * math.sin(2 * w))),
            burk=burk_amp * math.sin(w),
            salla=sal_amp * math.sin(w),
        )
        # Atın eyer hareketini binicinin Root kemiğine doğrudan ekle (temiz, dönüş kaymasız)
        PB["Root"].location = R("Root").inverted() @ (eyer_fark / BINICI_OLCEK)
        for pb in PB:
            pb.keyframe_insert("location", frame=f)
            pb.keyframe_insert("rotation_quaternion", frame=f)
    bpy.context.view_layer.objects.active = b_arm
    bpy.ops.object.mode_set(mode="POSE")
    bpy.ops.pose.select_all(action="SELECT")
    bpy.ops.nla.bake(frame_start=bas_k, frame_end=son_k, only_selected=False, visual_keying=True,
                     clear_constraints=False, use_current_action=False, bake_types={"POSE"})
    bpy.ops.object.mode_set(mode="OBJECT")
    yeni = b_arm.animation_data.action
    yeni.name = f"Binici_{ad}"
    yeni.use_fake_user = True
    bpy.data.actions.remove(kaynak)
    print("BINICI_EYLEM", yeni.name, bas_k, son_k)

# IK yardımcılarını kaldır
bpy.context.view_layer.objects.active = b_arm
bpy.ops.object.mode_set(mode="POSE")
for pb in PB:
    for c in list(pb.constraints):
        pb.constraints.remove(c)
bpy.ops.object.mode_set(mode="EDIT")
for b in [b for b in b_arm.data.edit_bones if b.name.startswith("ik_")]:
    b_arm.data.edit_bones.remove(b)
bpy.ops.object.mode_set(mode="OBJECT")
for a in bpy.data.actions:
    if hasattr(a, "layers"):
        for l in a.layers:
            for s in l.strips:
                for cb in s.channelbags:
                    for fc in [fc for fc in cb.fcurves if '"ik_' in fc.data_path]:
                        cb.fcurves.remove(fc)

# Her iki armatürde aynı adlı NLA şeritleri kur -> glTF NLA_TRACKS modunda At+Binici tek klipte birleşir!
at_arm.animation_data.action = None
b_arm.animation_data.action = None
for ad in ("Idle", "Walk", "Trot", "Run", "Rear"):
    if ad not in at_eylemler or f"Binici_{ad}" not in bpy.data.actions:
        continue
    at_a = at_eylemler[ad]
    bi_a = bpy.data.actions[f"Binici_{ad}"]
    tr_a = at_arm.animation_data.nla_tracks.new()
    tr_a.name = ad
    tr_a.strips.new(ad, int(at_a.frame_range[0]), at_a)
    tr_a.mute = (ad != "Idle")
    tr_b = b_arm.animation_data.nla_tracks.new()
    tr_b.name = ad
    tr_b.strips.new(ad, int(bi_a.frame_range[0]), bi_a)
    tr_b.mute = (ad != "Idle")

sahne.frame_set(0)
bpy.context.view_layer.update()

# glTF çıktısı: 5 birleşik klip (Idle, Walk, Trot, Run, Rear) - her klipte at ve binici birlikte oynar!
os.makedirs(os.path.dirname(CIKTI), exist_ok=True)
bpy.ops.export_scene.gltf(filepath=CIKTI, export_animations=True, export_animation_mode="NLA_TRACKS")
print("YAZILDI", CIKTI)

if ONIZ:
    os.makedirs(ONIZ, exist_ok=True)
    kam = kamera_hazirla((480, 480))
    for ad in ("Idle", "Walk", "Trot", "Run", "Rear"):
        if ad not in at_eylemler:
            continue
        at_a = at_eylemler[ad]
        at_arm.animation_data.action = at_a
        b_arm.animation_data.action = bpy.data.actions[f"Binici_{ad}"]
        bas_k, son_k = (int(x) for x in at_a.frame_range)
        n = max(son_k - bas_k, 1)
        tekrar = max(1, round(96 / n))
        aci_koy(kam, 52, yukseklik=0.65, olcek=1.42)
        j = 0
        for _ in range(tekrar):
            for f in range(bas_k, son_k):
                sahne.frame_set(f)
                sahne.render.filepath = os.path.join(ONIZ, f"{ad}_{j:04d}.png")
                bpy.ops.render.render(write_still=True)
                j += 1
