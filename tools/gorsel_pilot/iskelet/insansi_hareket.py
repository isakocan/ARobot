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


def kol(yan, ileri=0.0, ac=0.0, dirsek=0.0, ic=0.0, dirsek_ic=0.0, bilek=0.0):
    """ileri: kolu öne kaldırma (derece), ac: yana açma, dirsek: dirseği bükme (öne), ic: kolu içe çevirme."""
    if ic:
        don_ver(yan + "UpperArm", Z, -ic if yan == "Left" else ic)
    don_ver(yan + "UpperArm", X, -ileri)
    don_ver(yan + "UpperArm", Y, -ac if yan == "Left" else ac)
    if dirsek_ic:
        don_ver(yan + "LowerArm", Z, -dirsek_ic if yan == "Left" else dirsek_ic)
    don_ver(yan + "LowerArm", X, -dirsek)
    if bilek:
        don_ver(yan + "Hand", X, -bilek)


def egil(derece, burk=0.0):  # gövdeyi öne eğ ve yana burk, omurgaya dağıt
    for k, pay in (("Spine", 0.4), ("Chest", 0.35), ("UpperChest", 0.25)):
        don_ver(k, X, derece * pay)
        don_ver(k, Z, burk * pay)


def kuyruk(yan, dik=0.0, faz=0.0):
    for i, k in enumerate(KUYRUK):
        don_ver(k, Z, yan * math.sin(faz - 0.7 * i))
        don_ver(k, X, dik)


# ---- Ortak hareketler ----
def yuruyus(sure, adim, kalk, egim, kol_salla, zipla, cokme=0.0, ac=0.0, x_ayir=0.0, y_salla=3.0):
    n = round(sure * FPS)
    for f in range(n + 1):
        t = (f % n) / n
        sifirla()
        for yan, faz in (("Left", 0.0), ("Right", 0.5)):
            u = (t - faz) % 1.0
            yer = 0.6 if kalk < 0.08 else 0.4
            sx = x_ayir if yan == "Left" else -x_ayir
            if u < yer:
                ayak(yan, -adim / 2 + adim * u / yer, 0.0, x=sx)
            else:
                s = (u - yer) / (1 - yer)
                ayak(yan, adim / 2 - adim * yumusak(s), kalk * math.sin(math.pi * s), -25 * math.sin(math.pi * s), x=sx)
        tek, iki = math.sin(2 * math.pi * t), math.cos(4 * math.pi * t)
        konum_ver("Hips", (0, 0, -cokme - zipla * (0.5 + 0.5 * iki)))
        don_ver("Hips", Z, 6 * tek)
        don_ver("Hips", Y, y_salla * tek)
        egil(egim, -8 * tek)
        don_ver("Head", X, -egim * 0.6)
        kol("Left", ileri=kol_salla * tek, ac=ac, dirsek=15 + 10 * max(0, tek))
        kol("Right", ileri=-kol_salla * tek, ac=ac, dirsek=15 + 10 * max(0, -tek))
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


# ---- Karakoncolos ----
def karakoncolos_bekle():  # iri, kambur, ağır nefes ve yavaş bakış
    n = 4 * FPS
    for f in range(n + 1):
        t = (f % n) / n
        w = 2 * math.pi * t
        nefes = math.sin(2 * w)
        sifirla()
        ayak("Left", 0.0, 0.0, x=0.025)
        ayak("Right", 0.0, 0.0, x=-0.025)
        konum_ver("Hips", (0.008 * math.sin(w), 0, -0.025 + 0.006 * nefes))
        egil(10 + 2.5 * nefes, burk=4 * math.sin(w))
        don_ver("Head", Z, 12 * math.sin(w))
        don_ver("Head", X, -6 + 3 * nefes)
        kol("Left", ileri=6 + 3 * nefes, ac=8, dirsek=20)
        kol("Right", ileri=6 + 3 * nefes, ac=8, dirsek=20)
        kare_yaz(f)
    return n


def karakoncolos_cirpin():  # ağır gövdeyle güçlü debelenme
    n = round(1.6 * FPS)
    for f in range(n + 1):
        w = 2 * math.pi * (f % n) / n
        sifirla()
        for i, yan in enumerate(("Left", "Right")):
            sx = 0.03 if yan == "Left" else -0.03
            ayak(yan, 0.04 * math.sin(3 * w + 2 * i), 0.045 * max(0, math.sin(3 * w + 2 * i)), x=sx)
        konum_ver("Hips", (0.025 * math.sin(2 * w), 0, -0.045))
        egil(14 + 8 * math.sin(2 * w), burk=22 * math.sin(3 * w))
        don_ver("Head", Z, 22 * math.sin(4 * w))
        kol("Left", ileri=50 + 35 * math.sin(4 * w), ac=28, dirsek=38 + 25 * math.sin(5 * w))
        kol("Right", ileri=50 + 35 * math.sin(4 * w + 2), ac=28, dirsek=38 + 25 * math.sin(5 * w + 1))
        kare_yaz(f)
    return n


def karakoncolos_yol_kes():  # kolları iki yana açıp yolu keser
    n = round(2.5 * FPS)
    for f in range(n + 1):
        t = (f % n) / n
        w = 2 * math.pi * t
        s = math.sin(w)
        sifirla()
        ayak("Left", -0.02, 0.0, x=0.055)
        ayak("Right", 0.02, 0.0, x=-0.055)
        konum_ver("Hips", (0.04 * s, 0, -0.055 + 0.01 * math.cos(2 * w)))
        don_ver("Hips", Y, 5 * s)
        egil(12 + 3 * math.cos(2 * w), burk=16 * s)
        don_ver("Head", X, -12)
        don_ver("Head", Z, -10 * s)
        kol("Left", ileri=24 + 8 * math.cos(w), ac=46 + 10 * s, dirsek=38 + 10 * math.sin(2 * w))
        kol("Right", ileri=24 + 8 * math.cos(w), ac=46 - 10 * s, dirsek=38 + 10 * math.sin(2 * w))
        kare_yaz(f)
    return n


def karakoncolos_nefes():  # geriye nefes alıp öne eğilerek soğuk nefes üfler
    n = 3 * FPS
    for f in range(n + 1):
        t = (f % n) / n
        w = 2 * math.pi * t
        cek = tepe(t, 0.0, 0.30)
        ufle = yumusak((t - 0.25) / 0.14) * (1.0 - yumusak((t - 0.78) / 0.18))
        tit = math.sin(14 * w) * ufle
        sifirla()
        ayak("Left", -0.04, 0.0, x=0.04)
        ayak("Right", 0.04, 0.0, x=-0.04)
        konum_ver("Hips", (0, 0.03 * cek - 0.04 * ufle, -0.03 - 0.04 * ufle))
        egil(10 - 16 * cek + 24 * ufle + 1.5 * tit)
        don_ver("Neck", X, -20 * ufle)
        don_ver("Head", X, -10 * cek - 24 * ufle + 2.5 * tit)
        kol("Left", ileri=10 - 24 * cek - 26 * ufle, ac=16 + 16 * cek + 28 * ufle, dirsek=28 + 22 * cek - 8 * ufle)
        kol("Right", ileri=10 - 24 * cek - 26 * ufle, ac=16 + 16 * cek + 28 * ufle, dirsek=28 + 22 * cek - 8 * ufle)
        kare_yaz(f)
    return n


def karakoncolos_cek():  # iki koluyla öne uzanıp ağır bir şeyi kendine çeker
    n = round(2.4 * FPS)
    for f in range(n + 1):
        t = (f % n) / n
        w = 2 * math.pi * t
        uzan = tepe(t, 0.0, 0.42)
        cek = tepe(t, 0.36, 0.92)
        tit = math.sin(16 * w) * cek * 0.6
        sifirla()
        ayak("Left", -0.07, 0.0, x=0.04)
        ayak("Right", 0.07, 0.0, x=-0.04)
        konum_ver("Hips", (0, -0.04 * uzan + 0.06 * cek, -0.04 - 0.03 * cek))
        egil(10 + 18 * uzan - 18 * cek + tit)
        don_ver("Head", X, -14 * uzan + 4 * cek)
        kol("Left", ileri=12 + 62 * uzan - 38 * cek, ac=8 + 14 * cek, dirsek=22 - 10 * uzan + 54 * cek, ic=16 * uzan)
        kol("Right", ileri=12 + 62 * uzan - 38 * cek, ac=8 + 14 * cek, dirsek=22 - 10 * uzan + 54 * cek, ic=16 * uzan)
        kare_yaz(f)
    return n


# ---- Lampad ----
def lampad_mesale(faz=0.0, ekstra=0.0):  # sağ kol meşaleyi hep yukarıda ve önde tutar
    kol("Right", ileri=48 + ekstra + 3 * math.sin(faz), ac=4 + 2 * math.cos(faz),
        dirsek=64 + 3 * math.cos(faz), bilek=-18)


def lampad_bekle():  # dik, dingin, meşale sağ elde yukarıda
    n = 4 * FPS
    for f in range(n + 1):
        t = (f % n) / n
        w = 2 * math.pi * t
        nefes = math.sin(2 * w)
        sifirla()
        ayak("Left", 0.0, 0.0)
        ayak("Right", 0.0, 0.0)
        konum_ver("Hips", (0.006 * math.sin(w), 0, 0.004 * nefes))
        egil(2 + 1.5 * nefes, burk=4 * math.sin(w))
        don_ver("Head", Z, 10 * math.sin(w))
        don_ver("Head", X, -3 + 2 * nefes)
        lampad_mesale(2 * w)
        kol("Left", ileri=4 + 3 * nefes, ac=8, dirsek=18 + 3 * nefes)
        kare_yaz(f)
    return n


def lampad_suzul(sure=3.0, yuksek=0.10, egim=9.0, kol_geri=-10.0):  # ayaklar yerden kalkar, süzülür
    n = round(sure * FPS)
    for f in range(n + 1):
        t = (f % n) / n
        w = 2 * math.pi * t
        dalga = math.sin(w)
        sifirla()
        z_govde = yuksek + 0.025 * dalga
        konum_ver("Hips", (0.012 * math.sin(w), 0, z_govde))
        don_ver("Hips", Y, 3 * math.sin(w))
        for yan, faz in (("Left", 0.0), ("Right", 1.2)):
            ayak(yan, 0.055 + 0.014 * math.sin(w + faz),
                 z_govde - 0.012 + 0.008 * math.sin(w - 0.6 + faz), buk=24)
        egil(egim + 2.5 * math.cos(w), burk=4 * math.sin(w))
        don_ver("Head", X, -egim * 0.7)
        don_ver("Head", Z, 6 * math.sin(w))
        lampad_mesale(w, ekstra=4 if egim > 12 else 0)
        kol("Left", ileri=kol_geri + 6 * math.sin(w), ac=16 + 4 * math.cos(w), dirsek=20 + 4 * math.sin(w))
        kare_yaz(f)
    return n


def lampad_cirpin():  # havada yakalanınca çırpınır, etek bükülmeden
    n = round(1.5 * FPS)
    for f in range(n + 1):
        w = 2 * math.pi * (f % n) / n
        sifirla()
        z0 = 0.08 + 0.015 * math.sin(3 * w)
        konum_ver("Hips", (0.02 * math.sin(3 * w), 0, z0))
        for i, yan in enumerate(("Left", "Right")):
            ayak(yan, 0.03 + 0.025 * math.sin(4 * w + 2 * i),
                 z0 - 0.01 + 0.02 * math.sin(4 * w + 2 * i), buk=22)
        egil(6 + 6 * math.sin(2 * w), burk=22 * math.sin(3 * w))
        don_ver("Head", Z, 24 * math.sin(5 * w))
        kol("Right", ileri=56 + 18 * math.sin(4 * w), ac=10 + 8 * math.cos(4 * w), dirsek=62 + 16 * math.sin(5 * w))
        kol("Left", ileri=48 + 38 * math.sin(5 * w), ac=24, dirsek=38 + 28 * math.sin(6 * w))
        kare_yaz(f)
    return n


def lampad_cagir():  # sol elle çağırır, sağ el meşaleyi yukarıda tutar
    n = round(2.6 * FPS)
    for f in range(n + 1):
        t = (f % n) / n
        w = 2 * math.pi * t
        cagir = 0.5 - 0.5 * math.cos(2 * w)
        sifirla()
        ayak("Left", 0.0, 0.0)
        ayak("Right", 0.0, 0.0)
        konum_ver("Hips", (0.014 * math.sin(w), 0, 0.004 * math.sin(w)))
        egil(6 + 2 * cagir, burk=-10 + 5 * cagir)
        don_ver("Head", Y, 10 * math.sin(w * 0.5))
        don_ver("Head", X, -6)
        lampad_mesale(w)
        kol("Left", ileri=68 + 10 * cagir, ac=18, dirsek=18 + 64 * cagir, bilek=32 * cagir)
        kare_yaz(f)
    return n


def lampad_sarki():  # baş hafif kalkık, gövde salınarak şarkı söyler
    n = round(3.5 * FPS)
    for f in range(n + 1):
        t = (f % n) / n
        w = 2 * math.pi * t
        sal = math.sin(w)
        nefes = math.sin(2 * w)
        sifirla()
        ayak("Left", 0.0, 0.0)
        ayak("Right", 0.0, 0.0)
        konum_ver("Hips", (0.018 * sal, 0, 0.005 * nefes))
        don_ver("Hips", Y, 4 * sal)
        egil(-4 + 3 * nefes, burk=10 * sal)
        don_ver("Neck", X, -8)
        don_ver("Head", X, -14 + 4 * nefes)
        don_ver("Head", Y, 9 * sal)
        don_ver("Head", Z, 8 * math.cos(w))
        lampad_mesale(w, ekstra=10 + 4 * nefes)
        kol("Left", ileri=38 + 10 * nefes, ac=30 + 8 * sal, dirsek=34 + 12 * nefes)
        kare_yaz(f)
    return n


# ---- Kikimora ----
def kikimora_bekle():  # ince, hafif kambur, huzursuz bakışlar
    n = round(3.5 * FPS)
    for f in range(n + 1):
        t = (f % n) / n
        w = 2 * math.pi * t
        nefes = math.sin(2 * w)
        sifirla()
        ayak("Left", 0.0, 0.0)
        ayak("Right", 0.0, 0.0)
        konum_ver("Hips", (0, 0, -0.02 + 0.004 * nefes))
        egil(12 + 2 * nefes, burk=5 * math.sin(w))
        don_ver("Head", X, -10)
        don_ver("Head", Z, 18 * math.sin(w))
        don_ver("Head", Y, 8 * math.sin(2 * w))
        kol("Left", ileri=18 + 4 * nefes, ac=6, dirsek=38, dirsek_ic=10)
        kol("Right", ileri=18 + 4 * nefes, ac=6, dirsek=38, dirsek_ic=10)
        kare_yaz(f)
    return n


def kikimora_sinsi():  # çömelip parmak ucunda sinsi yaklaşma
    n = round(1.8 * FPS)
    for f in range(n + 1):
        t = (f % n) / n
        w = 2 * math.pi * t
        sifirla()
        adim, kalk = 0.22, 0.085
        for yan, faz in (("Left", 0.0), ("Right", 0.5)):
            u = (t - faz) % 1.0
            yer = 0.62
            if u < yer:
                # parmak ucunda: bilek hafif yukarıda, ayak öne eğik
                ayak(yan, -adim / 2 + adim * u / yer, 0.022, buk=16)
            else:
                s = (u - yer) / (1 - yer)
                ayak(yan, adim / 2 - adim * yumusak(s), 0.022 + kalk * math.sin(math.pi * s),
                     buk=16 - 30 * math.sin(math.pi * s))
        tek, iki = math.sin(w), math.cos(2 * w)
        konum_ver("Hips", (0.012 * tek, 0, -0.095 - 0.015 * (0.5 + 0.5 * iki)))
        don_ver("Hips", Z, 8 * tek)
        egil(28, burk=-10 * tek)
        don_ver("Neck", X, -8)
        don_ver("Head", X, -16)
        don_ver("Head", Z, 8 * tek)
        kol("Left", ileri=36 + 8 * tek, ac=10, dirsek=68, dirsek_ic=14)
        kol("Right", ileri=36 - 8 * tek, ac=10, dirsek=68, dirsek_ic=14)
        kare_yaz(f)
    return n


def kikimora_don():  # hareket keskin durur, yalnız baş çok az titrer
    n = round(2.5 * FPS)
    for f in range(n + 1):
        t = (f % n) / n
        # 0..0.15 arası hızlı hareket, 0.15..0.88 tam donma, 0.88..1.0 başa dönüş
        if t < 0.15:
            p = yumusak(t / 0.15)
        elif t < 0.88:
            p = 1.0
        else:
            p = 1.0 - yumusak((t - 0.88) / 0.12)
        donuk = 1.0 if 0.15 <= t <= 0.88 else 0.0
        tit_z = 2.5 * math.sin(2 * math.pi * 16 * t) * donuk
        tit_x = 1.5 * math.sin(2 * math.pi * 21 * t) * donuk
        sifirla()
        ayak("Left", -0.06 * p, 0.02 * p, buk=12 * p)
        ayak("Right", 0.05 * p, 0.0)
        konum_ver("Hips", (0, -0.02 * p, -0.04 - 0.055 * p))
        egil(16 + 14 * p, burk=14 * p)
        don_ver("Neck", X, -8 * p)
        don_ver("Head", X, -14 - 8 * p + tit_x)
        don_ver("Head", Z, -16 * p + tit_z)
        kol("Left", ileri=22 + 30 * p, ac=8 + 6 * p, dirsek=45 + 28 * p, dirsek_ic=12)
        kol("Right", ileri=18 + 38 * p, ac=8 + 10 * p, dirsek=42 + 24 * p, dirsek_ic=10)
        kare_yaz(f)
    return n


def kikimora_tikir():  # parmaklarla bir yüzeye hızlı küçük vuruşlar
    n = 2 * FPS
    for f in range(n + 1):
        t = (f % n) / n
        w = 2 * math.pi * t
        # iki hızlı seri (tık-tık-tık, kısa ara, tık-tık-tık)
        seri = (1.0 if (0.05 < t < 0.42 or 0.55 < t < 0.90) else 0.0)
        vur = max(0.0, math.sin(2 * math.pi * 8 * t)) * seri
        sifirla()
        ayak("Left", -0.02, 0.0)
        ayak("Right", 0.02, 0.0)
        konum_ver("Hips", (0, 0, -0.055))
        egil(24, burk=6 + 2 * math.sin(w))
        don_ver("Head", X, -12)
        don_ver("Head", Y, 14)
        don_ver("Head", Z, -8 + 4 * math.sin(w))
        kol("Left", ileri=26, ac=4, dirsek=62, dirsek_ic=12)
        kol("Right", ileri=58 - 6 * vur, ac=4, dirsek=52 - 26 * vur, ic=8, dirsek_ic=10, bilek=-16 + 42 * vur)
        kare_yaz(f)
    return n


def kikimora_egir():  # iki elle önde dönen iğe ip sarar gibi dairesel hareket
    n = 2 * FPS
    for f in range(n + 1):
        t = (f % n) / n
        w = 2 * math.pi * t
        w2 = 2 * w
        sifirla()
        ayak("Left", -0.02, 0.0)
        ayak("Right", 0.02, 0.0)
        konum_ver("Hips", (0.008 * math.sin(w), 0, -0.035))
        egil(16 + 2 * math.sin(w2), burk=4 * math.sin(w))
        don_ver("Head", X, 4)
        don_ver("Head", Y, 6 * math.sin(w))
        # sol el iği/ipi önde tutar, hafif yukarı-aşağı besler
        kol("Left", ileri=52 + 6 * math.sin(w2), ac=4, dirsek=58 + 8 * math.cos(w2), ic=14, dirsek_ic=24)
        # sağ el önde dairesel sarma hareketi yapar
        kol("Right", ileri=48 + 18 * math.cos(w2), ac=6 + 12 * math.sin(w2),
            dirsek=56 + 22 * math.sin(w2), ic=14, dirsek_ic=30 + 12 * math.cos(w2), bilek=18 * math.sin(w2))
        kare_yaz(f)
    return n


# ---- Binici (Dullahan, tüm hareketler eyerde oturur hâlde) ----
def binici_otur_temel(bob=0.0, hx=0.0, hy=0.0, ayak_oyna=0.0):
    konum_ver("Hips", (hx, hy, bob))
    # uyluklar öne ve yana açık, dizler bükülü (IK hedefleri yukarıda ve geniş)
    for yan, sgn in (("Left", 1), ("Right", -1)):
        don_ver(yan + "UpperLeg", Z, 32 * sgn)
        don_ver(yan + "UpperLeg", X, -65)
        don_ver(yan + "LowerLeg", X, 75)
        ayak(yan, -0.04 + ayak_oyna * sgn, 0.14 + bob * 0.4, buk=-10, x=0.08 * sgn)


def binici_bekle():  # eyerde oturur hâlde bekleme
    n = round(3.5 * FPS)
    for f in range(n + 1):
        t = (f % n) / n
        w = 2 * math.pi * t
        nefes = math.sin(2 * w)
        sifirla()
        binici_otur_temel(bob=0.006 * nefes)
        egil(4 + 2 * nefes, burk=4 * math.sin(w))
        kol("Left", ileri=34 + 3 * nefes, ac=-8, dirsek=54, dirsek_ic=24)
        kol("Right", ileri=18 + 2 * nefes, ac=-12, dirsek=38, dirsek_ic=14)
        kare_yaz(f)
    return n


def binici_otur():  # eyerde at yürüyüşüne uyumlu oturma döngüsü
    n = round(1.2 * FPS)
    for f in range(n + 1):
        t = (f % n) / n
        w = 2 * math.pi * t
        iki = math.cos(2 * w)
        sifirla()
        binici_otur_temel(bob=-0.016 * (0.5 + 0.5 * iki), hx=0.01 * math.sin(w), ayak_oyna=0.008 * math.sin(w))
        don_ver("Hips", Y, 3 * math.sin(w))
        egil(8 + 4 * math.sin(2 * w), burk=-4 * math.sin(w))
        kol("Left", ileri=38 + 4 * math.sin(2 * w), ac=-8, dirsek=56, dirsek_ic=24)
        kol("Right", ileri=34 + 4 * math.sin(2 * w), ac=-10, dirsek=54, dirsek_ic=24)
        kare_yaz(f)
    return n


def binici_bas_kucakta():  # iki el kucakta önde başı tutar gibi
    n = 3 * FPS
    for f in range(n + 1):
        t = (f % n) / n
        w = 2 * math.pi * t
        nefes = math.sin(2 * w)
        sifirla()
        binici_otur_temel(bob=0.006 * nefes)
        egil(10 + 2 * nefes, burk=3 * math.sin(w))
        kol("Left", ileri=26 + 2 * nefes, ac=-16, dirsek=64, ic=22, dirsek_ic=50, bilek=14)
        kol("Right", ileri=26 + 2 * nefes, ac=-16, dirsek=64, ic=22, dirsek_ic=50, bilek=14)
        kare_yaz(f)
    return n


def binici_kirbac():  # sağ kolla kırbaç şaklatma
    n = 2 * FPS
    for f in range(n + 1):
        t = (f % n) / n
        # 0..0.40 gerilme, 0.40..0.58 sert şaklatma, 0.58..1.0 toparlanma
        if t < 0.40:
            p = yumusak(t / 0.40)
            ileri_r = 20 + 95 * p
            ac_r = -10 + 24 * p
            dir_r = 44 - 12 * p
            ic_r = 0.0
            bil_r = -22 * p
            burk = -22 * p
            egim = 5 - 9 * p
        elif t < 0.58:
            p = yumusak((t - 0.40) / 0.18)
            ileri_r = 115 - 102 * p
            ac_r = 14 - 22 * p
            dir_r = 32 - 20 * p
            ic_r = 24 * p
            bil_r = -22 + 58 * p
            burk = -22 + 44 * p
            egim = -4 + 20 * p
        else:
            p = yumusak((t - 0.58) / 0.42)
            ileri_r = 13 + 7 * p
            ac_r = -8 - 2 * p
            dir_r = 12 + 32 * p
            ic_r = 24 * (1 - p)
            bil_r = 36 * (1 - p)
            burk = 22 * (1 - p)
            egim = 16 - 11 * p
        sifirla()
        binici_otur_temel(bob=-0.01 * tepe(t, 0.38, 0.64))
        egil(egim, burk=burk)
        kol("Left", ileri=36, ac=-8, dirsek=56, dirsek_ic=24)
        kol("Right", ileri=ileri_r, ac=ac_r, dirsek=dir_r, ic=ic_r, bilek=bil_r)
        kare_yaz(f)
    return n


def binici_don():  # gövdeyi yana çevirip sese dönme
    n = round(3.2 * FPS)
    for f in range(n + 1):
        t = (f % n) / n
        w = 2 * math.pi * t
        # sağa dön -> dinle -> sola kısa bakış -> ortaya dön
        if t < 0.24:
            burk = -52 * yumusak(t / 0.24)
        elif t < 0.52:
            burk = -52 + 2 * math.sin(2 * w)
        elif t < 0.74:
            burk = -52 + 86 * yumusak((t - 0.52) / 0.22)
        elif t < 0.84:
            burk = 34
        else:
            burk = 34 * (1 - yumusak((t - 0.84) / 0.16))
        sifirla()
        binici_otur_temel(bob=0.005 * math.sin(2 * w))
        egil(7 + 3 * abs(burk) / 52, burk=burk)
        kol("Left", ileri=36, ac=-8, dirsek=54, dirsek_ic=24)
        kol("Right", ileri=24 + 14 * abs(burk) / 52, ac=-8, dirsek=48 + 12 * abs(burk) / 52, dirsek_ic=16)
        kare_yaz(f)
    return n


def binici_cirpin():  # oturur hâlde çırpınma
    n = round(1.5 * FPS)
    for f in range(n + 1):
        w = 2 * math.pi * (f % n) / n
        sifirla()
        binici_otur_temel(bob=0.01 * math.sin(4 * w), hx=0.018 * math.sin(3 * w), ayak_oyna=0.02 * math.sin(5 * w))
        egil(8 + 10 * math.sin(2 * w), burk=26 * math.sin(3 * w))
        kol("Left", ileri=48 + 30 * math.sin(5 * w), ac=12, dirsek=44 + 26 * math.sin(6 * w))
        kol("Right", ileri=48 + 30 * math.sin(5 * w + 2), ac=12, dirsek=44 + 26 * math.sin(6 * w + 1))
        kare_yaz(f)
    return n


# ---- Kobold ----
def kobold_bekle():  # küçük, çömelik, huzursuz ve meraklı bekleme
    n = round(3.5 * FPS)
    for f in range(n + 1):
        t = (f % n) / n
        w = 2 * math.pi * t
        nefes = math.sin(2 * w)
        sifirla()
        ayak("Left", 0.0, 0.0, x=0.015)
        ayak("Right", 0.0, 0.0, x=-0.015)
        konum_ver("Hips", (0.01 * math.sin(w), 0, -0.02 + 0.005 * nefes))
        egil(14 + 2 * nefes, burk=6 * math.sin(w))
        don_ver("Head", X, -10)
        don_ver("Head", Z, 22 * math.sin(w))
        don_ver("Head", Y, 8 * math.sin(2 * w))
        kol("Left", ileri=16 + 4 * nefes, ac=8, dirsek=38)
        kol("Right", ileri=16 + 4 * nefes, ac=8, dirsek=38)
        kare_yaz(f)
    return n


def kobold_tuz_esele():  # çömelip dökülen tuzu iki elle heyecanla eşeler
    n = 2 * FPS
    for f in range(n + 1):
        t = (f % n) / n
        w = 2 * math.pi * t
        es = math.sin(4 * w)
        sifirla()
        ayak("Left", -0.03, 0.0, x=0.03)
        ayak("Right", 0.03, 0.0, x=-0.03)
        konum_ver("Hips", (0.012 * math.sin(2 * w), -0.02, -0.095 + 0.008 * math.cos(4 * w)))
        egil(36 + 4 * math.cos(4 * w), burk=10 * es)
        don_ver("Neck", X, -8)
        don_ver("Head", X, -10 + 4 * math.sin(4 * w))
        don_ver("Head", Z, 12 * math.sin(2 * w))
        kol("Left", ileri=58 + 20 * es, ac=10 - 6 * es, dirsek=32 - 14 * es, ic=14)
        kol("Right", ileri=58 - 20 * es, ac=10 + 6 * es, dirsek=32 + 14 * es, ic=14)
        kare_yaz(f)
    return n


def kobold_kikirda():  # omuzları ve gövdesi sarsılarak kıkırdar, dikkati dağınık
    n = 2 * FPS
    for f in range(n + 1):
        t = (f % n) / n
        w = 2 * math.pi * t
        kik = math.sin(6 * w)
        sifirla()
        ayak("Left", 0.0, 0.0, x=0.02)
        ayak("Right", 0.0, 0.0, x=-0.02)
        konum_ver("Hips", (0.015 * math.sin(w), 0, -0.035 + 0.012 * kik))
        egil(16 + 7 * kik, burk=12 * math.sin(w))
        don_ver("Head", X, -14 + 8 * kik)
        don_ver("Head", Y, 14 * math.sin(w))
        don_ver("Head", Z, 16 * math.sin(w))
        kol("Left", ileri=48 + 8 * kik, ac=6, dirsek=78 + 10 * kik, ic=14, dirsek_ic=24)
        kol("Right", ileri=48 - 8 * kik, ac=6, dirsek=78 - 10 * kik, ic=14, dirsek_ic=24)
        kare_yaz(f)
    return n


def kobold_merak():  # far yanıp sönünce başı sağa sola yatarak merakla bakar
    n = 3 * FPS
    for f in range(n + 1):
        t = (f % n) / n
        w = 2 * math.pi * t
        # sola eğil -> tut -> sağa eğil -> tut
        yat = 26 * math.sin(w)
        sifirla()
        ayak("Left", -0.02, 0.0, x=0.02)
        ayak("Right", 0.02, 0.0, x=-0.02)
        konum_ver("Hips", (0.015 * math.sin(w), -0.02, -0.04))
        egil(22, burk=8 * math.sin(w))
        don_ver("Neck", X, -10)
        don_ver("Head", X, -14)
        don_ver("Head", Y, yat)
        don_ver("Head", Z, 10 * math.sin(w))
        kol("Left", ileri=34 + 6 * math.sin(w), ac=8, dirsek=58, dirsek_ic=12)
        kol("Right", ileri=34 - 6 * math.sin(w), ac=8, dirsek=58, dirsek_ic=12)
        kare_yaz(f)
    return n


def kobold_kamas():  # sürekli far ışığından gözü kamaşır, kollarla yüzünü kapatıp geri çekilir
    n = round(2.2 * FPS)
    for f in range(n + 1):
        t = (f % n) / n
        k = tepe(t, 0.05, 0.90)
        sifirla()
        ayak("Left", 0.04 * k, 0.0, x=0.03)
        ayak("Right", 0.07 * k, 0.0, x=-0.03)
        konum_ver("Hips", (0.02 * k, 0.065 * k, -0.035 - 0.025 * k))
        egil(12 - 20 * k, burk=-22 * k)
        don_ver("Head", X, -16 * k)
        don_ver("Head", Z, -24 * k)
        kol("Left", ileri=20 + 78 * k, ac=10 + 12 * k, dirsek=36 + 56 * k, ic=22 * k, dirsek_ic=34 * k)
        kol("Right", ileri=20 + 72 * k, ac=10 + 14 * k, dirsek=36 + 52 * k, ic=20 * k, dirsek_ic=30 * k)
        kare_yaz(f)
    return n


# ---- Changeling ----
def changeling_bekle():  # ürkütücü durgunluk, doğal olmayan yavaş baş eğmesi
    n = 4 * FPS
    for f in range(n + 1):
        t = (f % n) / n
        w = 2 * math.pi * t
        nefes = math.sin(2 * w)
        sifirla()
        ayak("Left", 0.0, 0.0)
        ayak("Right", 0.0, 0.0)
        konum_ver("Hips", (0.005 * math.sin(w), 0, -0.01 + 0.003 * nefes))
        egil(5 + 1.5 * nefes)
        don_ver("Head", Y, 16 * math.sin(w))
        don_ver("Head", Z, 8 * math.sin(w))
        don_ver("Head", X, -4 + 2 * nefes)
        kol("Left", ileri=6 + 2 * nefes, ac=4, dirsek=16)
        kol("Right", ileri=6 + 2 * nefes, ac=4, dirsek=16)
        kare_yaz(f)
    return n


def changeling_sinsi():  # düşük ve sessiz arkadan yaklaşma yürüyüşü
    n = round(1.5 * FPS)
    for f in range(n + 1):
        t = (f % n) / n
        w = 2 * math.pi * t
        adim, kalk = 0.22, 0.065
        sifirla()
        for yan, faz in (("Left", 0.0), ("Right", 0.5)):
            u = (t - faz) % 1.0
            yer = 0.62
            if u < yer:
                ayak(yan, -adim / 2 + adim * u / yer, 0.0)
            else:
                s = (u - yer) / (1 - yer)
                ayak(yan, adim / 2 - adim * yumusak(s), kalk * math.sin(math.pi * s), -18 * math.sin(math.pi * s))
        tek, iki = math.sin(w), math.cos(2 * w)
        konum_ver("Hips", (0.01 * tek, 0, -0.075 - 0.012 * (0.5 + 0.5 * iki)))
        don_ver("Hips", Z, 6 * tek)
        egil(24, burk=-8 * tek)
        don_ver("Head", X, -18)
        kol("Left", ileri=24 + 10 * tek, ac=6, dirsek=48)
        kol("Right", ileri=24 - 10 * tek, ac=6, dirsek=48)
        kare_yaz(f)
    return n


def changeling_saldir():  # arkadan ani atılım ve iki pençeyle savurma
    n = round(1.6 * FPS)
    for f in range(n + 1):
        t = (f % n) / n
        if t < 0.28:
            p = yumusak(t / 0.28)
            ileri_h, cok, eg, bk = 0.05 * p, 0.07 * p, 14 + 12 * p, -20 * p
            kol_i, kol_a, dir_b, ic_a = 15 - 30 * p, 12 + 16 * p, 45 + 25 * p, 0.0
        elif t < 0.52:
            p = yumusak((t - 0.28) / 0.24)
            ileri_h, cok, eg, bk = 0.05 - 0.15 * p, 0.07 - 0.02 * p, 26 + 10 * p, -20 + 48 * p
            kol_i, kol_a, dir_b, ic_a = -15 + 110 * p, 28 - 18 * p, 70 - 52 * p, 26 * p
        else:
            p = yumusak((t - 0.52) / 0.48)
            ileri_h, cok, eg, bk = -0.10 * (1 - p), 0.05 * (1 - p), 36 - 22 * p, 28 * (1 - p)
            kol_i, kol_a, dir_b, ic_a = 95 - 80 * p, 10 + 2 * p, 18 + 27 * p, 26 * (1 - p)
        sifirla()
        ayak("Left", -0.06, 0.0, x=0.02)
        ayak("Right", 0.06, 0.0, x=-0.02)
        konum_ver("Hips", (0, ileri_h, -0.02 - cok))
        egil(eg, burk=bk)
        don_ver("Head", X, -eg * 0.6)
        kol("Left", ileri=kol_i, ac=kol_a, dirsek=dir_b, ic=ic_a)
        kol("Right", ileri=kol_i * 0.9, ac=kol_a, dirsek=dir_b, ic=ic_a)
        kare_yaz(f)
    return n


def changeling_ayna_don():  # aynada gerçek yüzünü görünce irkilip donar
    n = round(2.6 * FPS)
    for f in range(n + 1):
        t = (f % n) / n
        if t < 0.18:
            p = yumusak(t / 0.18)
        elif t < 0.86:
            p = 1.0
        else:
            p = 1.0 - yumusak((t - 0.86) / 0.14)
        donuk = 1.0 if 0.18 <= t <= 0.86 else 0.0
        tit = 2.0 * math.sin(2 * math.pi * 18 * t) * donuk
        sifirla()
        ayak("Left", 0.02 * p, 0.0)
        ayak("Right", -0.03 * p, 0.0)
        konum_ver("Hips", (0, 0.045 * p, -0.03 * p))
        egil(6 - 14 * p, burk=8 * p)
        don_ver("Head", X, -10 * p + tit * 0.6)
        don_ver("Head", Y, 12 * p)
        don_ver("Head", Z, tit)
        kol("Left", ileri=12 + 52 * p, ac=10 + 10 * p, dirsek=24 + 54 * p, dirsek_ic=16 * p)
        kol("Right", ileri=12 + 56 * p, ac=10 + 8 * p, dirsek=24 + 50 * p, dirsek_ic=14 * p)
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
elif TUR == "karakoncolos":  # iri, ağır, kambur
    HAREKET = {
        "Idle": karakoncolos_bekle,
        "Walk": lambda: yuruyus(1.4, 0.22, 0.045, 18, 18, 0.018, cokme=0.04, ac=8, x_ayir=0.025, y_salla=5.0),
        "Run": lambda: yuruyus(0.85, 0.34, 0.09, 28, 36, 0.025, cokme=0.06, ac=10, x_ayir=0.025, y_salla=5.0),
        "Struggle": karakoncolos_cirpin,
        "Block": karakoncolos_yol_kes,
        "Breath": karakoncolos_nefes,
        "Pull": karakoncolos_cek,
    }
elif TUR == "lampad":  # uzun etekli, süzülür, sağ elde meşale
    HAREKET = {
        "Idle": lampad_bekle,
        "Glide": lambda: lampad_suzul(3.0, yuksek=0.10, egim=8.0, kol_geri=-8.0),
        "Run": lambda: lampad_suzul(1.8, yuksek=0.13, egim=20.0, kol_geri=-22.0),
        "Struggle": lampad_cirpin,
        "Beckon": lampad_cagir,
        "Sing": lampad_sarki,
    }
elif TUR == "kikimora":  # sinsi, ince
    HAREKET = {
        "Idle": kikimora_bekle,
        "Walk": lambda: yuruyus(0.9, 0.20, 0.055, 14, 20, 0.012, cokme=0.025, ac=4),
        "Run": lambda: yuruyus(0.52, 0.34, 0.11, 28, 42, 0.025, cokme=0.05, ac=6),
        "Struggle": cirpin,
        "Sneak": kikimora_sinsi,
        "Freeze": kikimora_don,
        "Tap": kikimora_tikir,
        "Spin": kikimora_egir,
    }
elif TUR == "binici":  # Dullahan başsız atlı, tüm hareketler eyerde oturur hâlde
    HAREKET = {
        "Idle": binici_bekle,
        "Sit": binici_otur,
        "HeadInLap": binici_bas_kucakta,
        "Whip": binici_kirbac,
        "Turn": binici_don,
        "Struggle": binici_cirpin,
    }
elif TUR == "kobold":  # küçük, çok hızlı, yaramaz
    HAREKET = {
        "Idle": kobold_bekle,
        "Walk": lambda: yuruyus(0.78, 0.18, 0.055, 16, 24, 0.015, cokme=0.025, ac=6),
        "Run": lambda: yuruyus(0.42, 0.30, 0.10, 28, 46, 0.028, cokme=0.04, ac=8),
        "Struggle": cirpin,
        "DigSalt": kobold_tuz_esele,
        "Giggle": kobold_kikirda,
        "Curious": kobold_merak,
        "Dazzled": kobold_kamas,
    }
elif TUR == "changeling":  # sinsi, ince, taklitçi
    HAREKET = {
        "Idle": changeling_bekle,
        "Walk": lambda: yuruyus(1.1, 0.20, 0.05, 6, 14, 0.008, ac=4),
        "Run": lambda: yuruyus(0.55, 0.36, 0.11, 20, 40, 0.022, cokme=0.03, ac=6),
        "Struggle": cirpin,
        "Sneak": changeling_sinsi,
        "Backstab": changeling_saldir,
        "MirrorFreeze": changeling_ayna_don,
    }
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
