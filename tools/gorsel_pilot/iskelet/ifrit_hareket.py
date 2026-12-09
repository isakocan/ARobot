# Ifrit v2: açık A-pozu kollu + kor çatlaklı katı alev kuyruklu Ifrit için otomatik iskelet + kodla animasyon.
# Kullanım:
#   blender -b -P ifrit_hareket.py -- ../modeller/ifrit_v2.glb insansi_cikti/ifrit_v2_kod.glb [onizleme_klasoru]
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


def dilim(z, t=0.015, maske=None):
    m = np.abs(V[:, 2] - z) < t * H
    if maske is not None:
        m &= maske
    return V[m]


def govde_merkez(z, x_lim=0.11):
    s = dilim(z, 0.02, np.abs(V[:, 0]) < x_lim * H)
    if len(s):
        return Vector((float(s[:, 0].mean()), float(s[:, 1].mean()), z))
    return Vector((0.0, 0.0, z))


# Kolları gövde şeklinden çıkar (insansi_iskelet.py yöntemi)
def kol_bul(isaret):
    yan = V[:, 0] * isaret > 0
    ust = V[(V[:, 2] > 0.30 * H) & (V[:, 2] < 0.85 * H) & yan]
    uc = ust[np.argmax(ust[:, 0] * isaret)]
    el = V[yan & (np.linalg.norm(V - uc, axis=1) < 0.055 * H)].mean(0)
    koltuk_z, bosluk_x = el[2], abs(el[0]) * 0.55
    for z in np.arange(el[2], 0.88 * H, 0.01 * H):
        s = dilim(z, 0.012, yan)
        if len(s) < 4:
            continue
        xs = np.sort(np.abs(s[:, 0]))
        araliklar = np.diff(xs)
        i = int(np.argmax(araliklar))
        if araliklar[i] > 0.025 * H and xs[i] > 0.03 * H:
            koltuk_z, bosluk_x = z, (xs[i] + xs[i + 1]) / 2
        elif z > el[2] + 0.05 * H:
            break
    omuz_z = min(koltuk_z + 0.06 * H, 0.78 * H)
    s = dilim(omuz_z, 0.025, yan & (np.abs(V[:, 0]) > bosluk_x * 0.75) & (np.abs(V[:, 0]) < bosluk_x * 1.45))
    omuz = np.array([isaret * max(bosluk_x, 0.13 * H), float(s[:, 1].mean()) if len(s) else 0.02 * H, omuz_z])
    bilek = omuz + (el - omuz) * 0.84
    orta = (omuz + bilek) / 2
    yakin = V[yan & (np.linalg.norm(V - orta, axis=1) < 0.06 * H)]
    dirsek = yakin.mean(0) if len(yakin) > 5 else orta
    dirsek[1] += 0.015 * H
    return Vector(omuz), Vector(dirsek), Vector(bilek), Vector(el + (el - bilek) * 0.55)


omuzL, dirsekL, bilekL, elucL = kol_bul(1)
omuzR, dirsekR, bilekR, elucR = kol_bul(-1)
omuz_z = (omuzL.z + omuzR.z) / 2
print("KOL L:", tuple(round(v, 3) for v in omuzL), "->", tuple(round(v, 3) for v in elucL))
print("KOL R:", tuple(round(v, 3) for v in omuzR), "->", tuple(round(v, 3) for v in elucR))

# Armatür kur: Omurga + Baş + İki açık kol + Eğri alev kuyruğu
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
p_hips = govde_merkez(0.35 * H)
p_spine = govde_merkez(0.46 * H)
p_chest = govde_merkez(0.59 * H)
p_uch = govde_merkez(0.71 * H)
p_neck = govde_merkez(0.81 * H, 0.07)
p_head = govde_merkez(0.87 * H, 0.07)
p_htop = Vector((0.0, p_head.y, H))

kemik("Hips", p_hips, p_spine, "Root", False)
kemik("Spine", p_spine, p_chest, "Hips", True)
kemik("Chest", p_chest, p_uch, "Spine", True)
kemik("UpperChest", p_uch, p_neck, "Chest", True)
kemik("Neck", p_neck, p_head, "UpperChest", True)
kemik("Head", p_head, p_htop, "Neck", True)

# İki açık kol
for yan, (omuz, dirsek, bilek, eluc) in (("Left", (omuzL, dirsekL, bilekL, elucL)),
                                         ("Right", (omuzR, dirsekR, bilekR, elucR))):
    kok = Vector((omuz.x * 0.35, p_uch.y, omuz.z))
    kemik(yan + "Shoulder", kok, omuz, "UpperChest", False)
    kemik(yan + "UpperArm", omuz, dirsek, yan + "Shoulder", True)
    kemik(yan + "LowerArm", dirsek, bilek, yan + "UpperArm", True)
    kemik(yan + "Hand", bilek, eluc, yan + "LowerArm", True)

# Alev kuyruğu (karın kırılması olmaması için belin altından başlar, uca doğru esner)
k_z = [0.35, 0.25, 0.16, 0.08, 0.015]
k_pts = [govde_merkez(z * H, 0.18) for z in k_z]
ust = "Hips"
for i in range(4):
    kemik(f"Flame{i + 1}", k_pts[i], k_pts[i + 1], ust, False if i == 0 else True)
    ust = f"Flame{i + 1}"

bpy.ops.object.mode_set(mode="OBJECT")
bpy.ops.object.select_all(action="DESELECT")
mesh.select_set(True)
arm.select_set(True)
bpy.context.view_layer.objects.active = arm
bpy.ops.object.parent_set(type="ARMATURE_AUTO")

# Ağırlık temizliği: ARMATURE_AUTO'nun Flame4'ü karına ve kolları bele bulaştırmasını engelle
vg_by_name = {g.name: g for g in mesh.vertex_groups}
vg_name = {g.index: g.name for g in mesh.vertex_groups}
kol_kemikler = {f"{y}{p}" for y in ("Left", "Right") for p in ("UpperArm", "LowerArm", "Hand")}
kuyruk_lim = {"Flame1": 0.44 * H, "Flame2": 0.34 * H, "Flame3": 0.24 * H, "Flame4": 0.15 * H}
kuyruk_merkez = [("Hips", 0.40 * H), ("Flame1", 0.30 * H), ("Flame2", 0.21 * H), ("Flame3", 0.12 * H), ("Flame4", 0.04 * H)]

for v in mesh.data.vertices:
    x, y, z = v.co.x, v.co.y, v.co.z
    # Alt kuyruk (z < 0.38H ve kollar hariç): yumuşak Gauss yükseklik ağırlığı ver -> sıfır kırılma, tek parça akış
    if z < 0.38 * H and abs(x) < 0.17 * H:
        for g in list(v.groups):
            vg_by_name[vg_name[g.group]].remove([v.index])
        w_raw = [(nm, math.exp(-((z - zm) / (0.095 * H)) ** 2)) for nm, zm in kuyruk_merkez]
        top_w = sum(w for _, w in w_raw)
        for nm, w in w_raw:
            if w / top_w > 0.01:
                vg_by_name[nm].add([v.index], w / top_w, "REPLACE")
        continue

    # Üst gövde ve bel: kuyruk kemiklerinin yukarı sızmasını ve kolların gövde/bele bulaşmasını kes
    sil = []
    for g in v.groups:
        nm = vg_name[g.group]
        if nm in kuyruk_lim and z > kuyruk_lim[nm]:
            sil.append(nm)
        elif nm in kol_kemikler and abs(x) < 0.145 * H and z < 0.68 * H:
            sil.append(nm)
    for nm in sil:
        vg_by_name[nm].remove([v.index])
    # Kalan ağırlıkları normalize et
    kalan = [(vg_name[g.group], g.weight) for g in v.groups]
    if not kalan:
        # Çok nadir boş kalan köşeyi yüksekliğe göre omurgaya bağla
        hedef = "Hips" if z < 0.46 * H else ("Spine" if z < 0.59 * H else ("Chest" if z < 0.72 * H else "UpperChest"))
        vg_by_name[hedef].add([v.index], 1.0, "REPLACE")
    else:
        s = sum(w for _, w in kalan)
        if s > 1e-6:
            for nm, w in kalan:
                vg_by_name[nm].add([v.index], w / s, "REPLACE")

# Sınır geçişlerini hafifçe yumuşat (2 geçiş yeterli, bulaşma yapmaz)
bpy.ops.object.select_all(action="DESELECT")
mesh.select_set(True)
bpy.context.view_layer.objects.active = mesh
bpy.ops.object.mode_set(mode="WEIGHT_PAINT")
bpy.ops.object.vertex_group_smooth(group_select_mode="ALL", factor=0.45, repeat=2)
bpy.ops.object.mode_set(mode="OBJECT")
bos = sum(1 for v in mesh.data.vertices if not v.groups)
print("AGIRLIKSIZ", bos, "/", len(mesh.data.vertices))

arm.animation_data_create()
sahne = bpy.context.scene
sahne.render.fps = FPS
PB = arm.pose.bones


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


def egil(derece, burk=0.0):
    for k, pay in (("Spine", 0.35), ("Chest", 0.40), ("UpperChest", 0.25)):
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


def alev_kuyruk(faz, yan=10.0, geri=6.0):
    # Üstte çok hafif, uca doğru artan akıcı salınım (karında kırılma yaratmaz)
    paylar = (0.18, 0.42, 0.72, 1.0)
    for i, (k, pay) in enumerate(zip(("Flame1", "Flame2", "Flame3", "Flame4"), paylar)):
        don_ver(k, Y, yan * pay * math.sin(faz - 0.85 * i))
        don_ver(k, X, geri * pay + 3.5 * pay * math.cos(faz - 0.7 * i))


def bekle():  # gururlu süzülme, kollar güçlü ve rahat açık
    n = round(3.5 * FPS)
    for f in range(n + 1):
        t = (f % n) / n
        w = 2 * math.pi * t
        nefes = math.sin(2 * w)
        sifirla()
        konum_ver("Hips", (0.012 * math.sin(w), 0, 0.10 + 0.024 * math.sin(w)))
        don_ver("Hips", Y, 3 * math.sin(w))
        egil(-2 + 2.5 * nefes, burk=4 * math.sin(w))
        don_ver("Head", Z, 12 * math.sin(w))
        don_ver("Head", X, 4)
        kol("Left", ileri=10 + 4 * nefes, ac=8 + 3 * nefes, dirsek=28 + 4 * nefes)
        kol("Right", ileri=10 + 4 * nefes, ac=8 + 3 * nefes, dirsek=28 + 4 * nefes)
        alev_kuyruk(2 * w, yan=9, geri=4)
        kare_yaz(f)
    return n


def suzul():  # öne eğilerek ateş gibi süzülme, kollar geriye/yana açık
    n = round(2.0 * FPS)
    for f in range(n + 1):
        t = (f % n) / n
        w = 2 * math.pi * t
        sifirla()
        konum_ver("Hips", (0.015 * math.sin(w), 0, 0.12 + 0.028 * math.sin(w)))
        don_ver("Hips", X, 8)
        egil(8 + 2.5 * math.cos(w), burk=4 * math.sin(w))
        don_ver("Head", X, -14)
        kol("Left", ileri=-20 + 6 * math.sin(w), ac=20 + 4 * math.cos(w), dirsek=24)
        kol("Right", ileri=-20 - 6 * math.sin(w), ac=20 + 4 * math.cos(w), dirsek=24)
        alev_kuyruk(2 * w, yan=10, geri=14)
        kare_yaz(f)
    return n


def parla():  # öfkeyle büyüyüp parlama (Flare): tüm gövde bütün olarak büyür, kollar göğe açılır
    n = round(2.6 * FPS)
    for f in range(n + 1):
        t = (f % n) / n
        w = 2 * math.pi * t
        kab = tepe(t, 0.10, 0.90)
        tit = math.sin(14 * w) * kab
        sifirla()
        konum_ver("Hips", (0, 0, 0.10 + 0.09 * kab))
        sc = 1.0 + 0.14 * kab
        PB["Hips"].scale = (sc, sc, sc)
        don_ver("Hips", X, -8 * kab)
        egil(-14 * kab + 2 * tit)
        don_ver("Neck", X, -8 * kab)
        don_ver("Head", X, -18 * kab + 3 * tit)
        kol("Left", ileri=10 + 42 * kab, ac=10 + 60 * kab, dirsek=28 + 16 * kab + 4 * tit)
        kol("Right", ileri=10 + 42 * kab, ac=10 + 60 * kab, dirsek=28 + 16 * kab - 4 * tit)
        alev_kuyruk(4 * w, yan=14 * (0.4 + kab), geri=-4 * kab)
        kare_yaz(f)
    return n


def itme():  # itme saldırısı (Push): iki el göğüste toplanır, sonra öne patlayıcı itiş!
    n = round(1.8 * FPS)
    for f in range(n + 1):
        t = (f % n) / n
        w = 2 * math.pi * t
        if t < 0.34:
            p = yumusak(t / 0.34)
            hy, hz, eg = 0.08 * p, 0.10 + 0.04 * p, -12 * p
            ki, ka, kd, kic, kdic = 12 + 34 * p, 8 + 14 * p, 28 + 64 * p, 14 * p, 22 * p
        elif t < 0.56:
            p = yumusak((t - 0.34) / 0.22)
            hy, hz, eg = 0.08 - 0.24 * p, 0.14 - 0.03 * p, -12 + 36 * p
            ki, ka, kd, kic, kdic = 46 + 48 * p, 22 - 14 * p, 92 - 80 * p, 14 - 8 * p, 22 * (1 - p)
        else:
            p = yumusak((t - 0.56) / 0.44)
            hy, hz, eg = -0.16 * (1 - p), 0.11 - 0.01 * p, 24 * (1 - p)
            ki, ka, kd, kic, kdic = 94 - 82 * p, 8, 12 + 16 * p, 6 * (1 - p), 0.0
        sifirla()
        konum_ver("Hips", (0, hy, hz))
        don_ver("Hips", X, eg * 0.35)
        egil(eg * 0.65)
        don_ver("Head", X, -eg * 0.5)
        kol("Left", ileri=ki, ac=ka, dirsek=kd, ic=kic, dirsek_ic=kdic, bilek=-35 * max(0.0, -hy / 0.16))
        kol("Right", ileri=ki, ac=ka, dirsek=kd, ic=kic, dirsek_ic=kdic, bilek=-35 * max(0.0, -hy / 0.16))
        alev_kuyruk(3 * w, yan=10, geri=16 * max(0.0, -hy / 0.16))
        kare_yaz(f)
    return n


def meydan_oku():  # far yakılınca yükselip kolları kibirle açarak üstten bakar (Challenge)
    n = round(3.0 * FPS)
    for f in range(n + 1):
        t = (f % n) / n
        w = 2 * math.pi * t
        yuk = tepe(t, 0.05, 0.92)
        sifirla()
        konum_ver("Hips", (0, 0.02 * yuk, 0.10 + 0.11 * yuk + 0.014 * math.sin(2 * w)))
        sc = 1.0 + 0.06 * yuk
        PB["Hips"].scale = (sc, sc, sc)
        don_ver("Hips", X, -5 * yuk)
        egil(-9 * yuk, burk=10 * math.sin(w))
        don_ver("Head", X, 18 * yuk)
        don_ver("Head", Z, -8 * math.sin(w))
        kol("Left", ileri=10 + 14 * yuk, ac=10 + 36 * yuk, dirsek=28 + 26 * yuk)
        kol("Right", ileri=10 + 14 * yuk, ac=10 + 36 * yuk, dirsek=28 + 26 * yuk)
        alev_kuyruk(2 * w, yan=12, geri=4)
        kare_yaz(f)
    return n


def cirpin():  # Termos'a çekilirken şiddetli kıvranma ve kol savurma
    n = round(1.5 * FPS)
    for f in range(n + 1):
        w = 2 * math.pi * (f % n) / n
        sifirla()
        konum_ver("Hips", (0.03 * math.sin(3 * w), 0, 0.09 + 0.025 * math.sin(4 * w)))
        don_ver("Hips", Z, 18 * math.sin(3 * w))
        egil(8 + 8 * math.sin(2 * w), burk=-16 * math.sin(4 * w))
        don_ver("Head", Z, 24 * math.sin(5 * w))
        kol("Left", ileri=58 + 40 * math.sin(5 * w), ac=26, dirsek=38 + 26 * math.sin(6 * w))
        kol("Right", ileri=58 + 40 * math.sin(5 * w + 2), ac=26, dirsek=38 + 26 * math.sin(6 * w + 1))
        alev_kuyruk(5 * w, yan=22, geri=10)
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
    kam.data.ortho_scale = 1.85 * H
    a = math.radians(46)
    kam.location = (3.0 * math.sin(a), -3.0 * math.cos(a), 0.72 * H + 0.4)
    kam.rotation_euler = (math.radians(82), 0, a)
    sahne.camera = kam
    bpy.ops.mesh.primitive_plane_add(size=6, location=(0, 0, 0))
    dunya = bpy.data.worlds.new("fon")
    dunya.color = (0.52, 0.52, 0.56)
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
