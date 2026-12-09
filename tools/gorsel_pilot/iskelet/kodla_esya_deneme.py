# Kodla sert yüzeyli oyun eşyaları denemesi: Lampad'ın oyma demir meşalesi ve Diyapazon (Stillhouse Stil F).
# Kullanım:
#   blender -b -P kodla_esya_deneme.py -- <cikti_klasoru> <onizleme_png>
import bpy, bmesh, sys, os, math
from mathutils import Vector, Matrix

arg = sys.argv[sys.argv.index("--") + 1:]
CIKTI_DIR = os.path.abspath(arg[0])
ONIZ_PNG = os.path.abspath(arg[1])
os.makedirs(CIKTI_DIR, exist_ok=True)

bpy.ops.wm.read_factory_settings(use_empty=True)
sahne = bpy.context.scene


def malzeme(ad, renk, metal=0.0, puruz=0.5, isima=0.0):
    m = bpy.data.materials.new(ad)
    m.diffuse_color = (*renk, 1.0)
    m.metallic = metal
    m.roughness = puruz
    m.use_nodes = True
    bsdf = m.node_tree.nodes["Principled BSDF"]
    bsdf.inputs["Base Color"].default_value = (*renk, 1.0)
    bsdf.inputs["Metallic"].default_value = metal
    bsdf.inputs["Roughness"].default_value = puruz
    if isima > 0:
        bsdf.inputs["Emission Color"].default_value = (*renk, 1.0)
        bsdf.inputs["Emission Strength"].default_value = isima
    return m


def torna(bm, profil, seg=24, kapak_alt=True, kapak_ust=True, faz=0.0):
    """(r, z) listesinden kapalı dönel yüzey üretir."""
    halkalar = []
    for r, z in profil:
        h = []
        for i in range(seg):
            a = 2 * math.pi * i / seg + faz
            h.append(bm.verts.new((r * math.cos(a), r * math.sin(a), z)))
        halkalar.append(h)
    for k in range(len(halkalar) - 1):
        h0, h1 = halkalar[k], halkalar[k + 1]
        for i in range(seg):
            j = (i + 1) % seg
            bm.faces.new((h0[i], h0[j], h1[j], h1[i]))
    if kapak_alt and profil[0][0] > 1e-4:
        bm.faces.new(list(reversed(halkalar[0])))
    if kapak_ust and profil[-1][0] > 1e-4:
        bm.faces.new(halkalar[-1])
    return halkalar


def tup_egri(bm, noktalar, yaricaplar, seg=10, kapali=False, sabit_ref=None):
    """3B eğri boyunca değişken yarıçaplı dairesel/çokgen tüp örer."""
    n = len(noktalar)
    halkalar = []
    for i, p in enumerate(noktalar):
        p = Vector(p)
        if i == 0:
            t = (Vector(noktalar[1]) - p).normalized()
        elif i == n - 1:
            t = (p - Vector(noktalar[n - 2])).normalized()
        else:
            t = (Vector(noktalar[i + 1]) - Vector(noktalar[i - 1])).normalized()
        if sabit_ref is not None:
            ref = Vector(sabit_ref)
        else:
            ref = Vector((0, 0, 1)) if abs(t.z) < 0.92 else Vector((1, 0, 0))
        u = t.cross(ref).normalized()
        v = t.cross(u).normalized()
        r = yaricaplar[i] if isinstance(yaricaplar, list) else yaricaplar
        rx, ry = (r[0], r[1]) if isinstance(r, tuple) else (r, r)
        h = []
        for s in range(seg):
            a = 2 * math.pi * s / seg
            h.append(bm.verts.new(p + u * (rx * math.cos(a)) + v * (ry * math.sin(a))))
        halkalar.append(h)
    for i in range(n - 1):
        h0, h1 = halkalar[i], halkalar[i + 1]
        for s in range(seg):
            s2 = (s + 1) % seg
            bm.faces.new((h0[s], h0[s2], h1[s2], h1[s]))
    if not kapali:
        bm.faces.new(list(reversed(halkalar[0])))
        bm.faces.new(halkalar[-1])


def obj_yap(ad, bm, mat):
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
    me = bpy.data.meshes.new(ad)
    bm.to_mesh(me)
    bm.free()
    o = bpy.data.objects.new(ad, me)
    sahne.collection.objects.link(o)
    o.data.materials.append(mat)
    for p in me.polygons:
        p.use_smooth = True
    return o


# ==============================================================================
# 1. LAMPAD'IN OYMA DEMİR MEŞALESİ
# ==============================================================================
def mesale_uret():
    m_demir = malzeme("Demir", (0.14, 0.14, 0.16), metal=0.88, puruz=0.38)
    m_ahsap = malzeme("Ahsap", (0.18, 0.11, 0.07), metal=0.0, puruz=0.72)
    m_deri = malzeme("Deri", (0.28, 0.14, 0.08), metal=0.0, puruz=0.65)
    m_pirinc = malzeme("Pirinc_Halka", (0.58, 0.43, 0.18), metal=0.90, puruz=0.32)
    m_komur = malzeme("Komur", (0.08, 0.06, 0.06), metal=0.05, puruz=0.90)
    m_kor = malzeme("Kor", (1.0, 0.42, 0.06), metal=0.0, puruz=0.35, isima=4.0)

    parcalar = []

    # Ahşap sap (sekizgen hafif konik gövde)
    bm = bmesh.new()
    torna(bm, [
        (0.018, 0.06), (0.023, 0.09), (0.021, 0.24),
        (0.025, 0.42), (0.030, 0.56), (0.026, 0.60),
    ], seg=10)
    parcalar.append(obj_yap("M_Sap", bm, m_ahsap))

    # Sarmal deri kabza bandı
    bm = bmesh.new()
    sarim = []
    for i in range(65):
        t = i / 64.0
        a = t * 5.5 * 2 * math.pi
        z = 0.13 + 0.27 * t
        r = 0.0225 + 0.003 * t
        sarim.append((r * math.cos(a), r * math.sin(a), z))
    tup_egri(bm, sarim, (0.0045, 0.0028), seg=6)
    parcalar.append(obj_yap("M_Deri", bm, m_deri))

    # Alt demir topuz + sivri uç + bilezikler
    bm = bmesh.new()
    torna(bm, [
        (0.002, 0.00), (0.012, 0.03), (0.028, 0.055), (0.031, 0.072),
        (0.025, 0.090), (0.025, 0.115), (0.022, 0.120),
    ], seg=16)
    # Üst çanak (mangal kaidesi)
    torna(bm, [
        (0.028, 0.56), (0.036, 0.58), (0.032, 0.60), (0.052, 0.63),
        (0.082, 0.67), (0.095, 0.70), (0.088, 0.715), (0.074, 0.69), (0.038, 0.64),
    ], seg=20)
    # 6 kıvrımlı ferforje kafes çubuğu (S eğrili gotik kafes)
    for k in range(6):
        ang = 2 * math.pi * k / 6.0
        pts = []
        rads = []
        for i in range(18):
            t = i / 17.0
            # dışa kavis -> içeri bel -> dışa taç ucu
            r = 0.086 + 0.044 * math.sin(math.pi * t * 0.85) + 0.018 * (t ** 2)
            z = 0.69 + 0.25 * t
            burgu = 0.18 * math.sin(math.pi * t)
            pts.append((r * math.cos(ang + burgu), r * math.sin(ang + burgu), z))
            rads.append((0.0085 - 0.003 * t, 0.0055 - 0.002 * t))
        tup_egri(bm, pts, rads, seg=6)
        # Uçlarda gotik mızrak başı
        p_uc = Vector(pts[-1])
        m_uc = bmesh.ops.create_cone(bm, cap_ends=True, segments=6, radius1=0.010, radius2=0.001, depth=0.042,
                                     matrix=Matrix.Translation(p_uc + Vector((0, 0, 0.02))))
    # Üst ve orta demir kafes çemberleri
    for z_h, r_h in ((0.79, 0.125), (0.90, 0.118)):
        pts = [(r_h * math.cos(2 * math.pi * i / 32), r_h * math.sin(2 * math.pi * i / 32), z_h) for i in range(33)]
        tup_egri(bm, pts, (0.006, 0.009), seg=6, kapali=True)
    parcalar.append(obj_yap("M_Demir", bm, m_demir))

    # Pirinç perçinler ve süs bilezikleri
    bm = bmesh.new()
    for z_b, r_b in ((0.125, 0.025), (0.405, 0.0285), (0.575, 0.036)):
        torna(bm, [(r_b - 0.002, z_b - 0.010), (r_b + 0.002, z_b - 0.004),
                   (r_b + 0.002, z_b + 0.004), (r_b - 0.002, z_b + 0.010)], seg=16)
    for k in range(6):
        ang = 2 * math.pi * k / 6.0
        for z_h, r_h in ((0.79, 0.131), (0.90, 0.124)):
            bmesh.ops.create_icosphere(bm, subdivisions=1, radius=0.007,
                                       matrix=Matrix.Translation((r_h * math.cos(ang), r_h * math.sin(ang), z_h)))
    parcalar.append(obj_yap("M_Pirinc", bm, m_pirinc))

    # Kömür yatak (çanağın dibinde) ve üstünden yükselen kor çekirdeği
    bm_k = bmesh.new()
    for i in range(10):
        a = 2 * math.pi * i / 10.0 + 0.3 * (i % 3)
        rr = 0.048 + 0.022 * (i % 2)
        zz = 0.705 + 0.022 * (i % 3)
        mat_t = Matrix.Translation((rr * math.cos(a), rr * math.sin(a), zz)) @ Matrix.Rotation(i * 0.7, 4, "Z")
        res = bmesh.ops.create_icosphere(bm_k, subdivisions=1, radius=0.025 + 0.005 * (i % 2), matrix=mat_t)
        for v in res["verts"]:
            v.co.z = zz + (v.co.z - zz) * 0.85
    parcalar.append(obj_yap("M_Komur", bm_k, m_komur))

    bm_c = bmesh.new()
    for x, y, z, r, sz in ((0, 0, 0.80, 0.056, 1.55), (0.024, -0.018, 0.77, 0.036, 1.3),
                           (-0.026, 0.016, 0.78, 0.038, 1.35), (0.006, 0.014, 0.86, 0.030, 1.8)):
        res = bmesh.ops.create_icosphere(bm_c, subdivisions=2, radius=r, matrix=Matrix.Translation((x, y, z)))
        for v in res["verts"]:
            v.co.z = z + (v.co.z - z) * sz
            v.co.x += 0.006 * math.sin(v.co.z * 40 + v.co.y * 30)
    parcalar.append(obj_yap("M_Kor", bm_c, m_kor))

    bpy.ops.object.select_all(action="DESELECT")
    for o in parcalar:
        o.select_set(True)
    bpy.context.view_layer.objects.active = parcalar[0]
    bpy.ops.object.join()
    obj = bpy.context.active_object
    obj.name = "Lampad_Mesale_Kod"
    return obj


# ==============================================================================
# 2. ANTİKA PİRİNÇ DİYAPAZON (Ses enerjisi aleti)
# ==============================================================================
def diyapazon_uret():
    m_pirinc = malzeme("Diyapazon_Pirinc", (0.72, 0.56, 0.24), metal=0.92, puruz=0.25)
    m_koyu_pirinc = malzeme("Diyapazon_Koyu", (0.38, 0.29, 0.14), metal=0.85, puruz=0.45)
    m_ceviz = malzeme("Ceviz_Kaide", (0.20, 0.11, 0.06), metal=0.0, puruz=0.58)
    m_kece = malzeme("Kece", (0.28, 0.07, 0.07), metal=0.0, puruz=0.92)

    parcalar = []

    # Sekizgen basamaklı ahşap rezonans kaidesi
    bm = bmesh.new()
    torna(bm, [
        (0.115, 0.00), (0.118, 0.015), (0.105, 0.025), (0.100, 0.055),
        (0.088, 0.068), (0.084, 0.075),
    ], seg=8, faz=math.pi / 8)
    parcalar.append(obj_yap("D_Kaide", bm, m_ceviz))

    # Üst kadife yuva
    bm = bmesh.new()
    torna(bm, [(0.062, 0.074), (0.062, 0.079)], seg=24)
    parcalar.append(obj_yap("D_Kece", bm, m_kece))

    # Pirinç kaide plakası + çatal sapı + tırtıklı boyun
    bm = bmesh.new()
    torna(bm, [
        (0.044, 0.078), (0.044, 0.090), (0.022, 0.105),
        (0.014, 0.118), (0.018, 0.132), (0.014, 0.145),
        (0.016, 0.185), (0.022, 0.215), (0.020, 0.235),
    ], seg=20)
    # U biçimli iki pirinç çatal kolu (dikdörtgen kesitli, yumuşak kavisli)
    for sgn in (1, -1):
        pts = []
        rads = []
        # Alt kavis (0..10) + düz uzun çatal (11..22)
        for i in range(11):
            a = i / 10.0 * (math.pi / 2)
            x = sgn * (0.062 * math.sin(a))
            z = 0.232 + 0.068 * (1.0 - math.cos(a))
            pts.append((x, 0.0, z))
            rads.append((0.0115 - 0.001 * i / 10, 0.0075))
        for i in range(1, 14):
            t = i / 13.0
            x = sgn * (0.062 + 0.002 * t)
            z = 0.300 + 0.340 * t
            pts.append((x, 0.0, z))
            rads.append((0.0105 - 0.0012 * t, 0.0075 - 0.001 * t))
        tup_egri(bm, pts, rads, seg=8, sabit_ref=(0, 1, 0))
    parcalar.append(obj_yap("D_Pirinc", bm, m_pirinc))

    # Kaide çevresinde 4 küçük pirinç ayak ve orta halka
    bm = bmesh.new()
    for k in range(4):
        a = k * math.pi / 2 + math.pi / 4
        bmesh.ops.create_icosphere(bm, subdivisions=1, radius=0.012,
                                   matrix=Matrix.Translation((0.092 * math.cos(a), 0.092 * math.sin(a), 0.006)))
    torna(bm, [(0.020, 0.155), (0.021, 0.172)], seg=20)
    parcalar.append(obj_yap("D_Koyu", bm, m_koyu_pirinc))

    bpy.ops.object.select_all(action="DESELECT")
    for o in parcalar:
        o.select_set(True)
    bpy.context.view_layer.objects.active = parcalar[0]
    bpy.ops.object.join()
    obj = bpy.context.active_object
    obj.name = "Diyapazon_Kod"
    return obj


mesale = mesale_uret()
diyapazon = diyapazon_uret()

# Ayrı ayrı GLB olarak kaydet
for o, ad in ((mesale, "mesale_kod.glb"), (diyapazon, "diyapazon_kod.glb")):
    bpy.ops.object.select_all(action="DESELECT")
    o.select_set(True)
    bpy.context.view_layer.objects.active = o
    ucg = sum(len(p.vertices) - 2 for p in o.data.polygons)
    yol = os.path.join(CIKTI_DIR, ad)
    bpy.ops.export_scene.gltf(filepath=yol, use_selection=True)
    print(ad, "UCGEN:", ucg, "YAZILDI:", yol)

# Yan yana Workbench vitrin görüntüsü (sol: meşale, sağ: diyapazon, baştan ayağa tam kadraj)
mesale.location = (-0.28, 0, 0)
diyapazon.location = (0.28, 0, 0.02)
diyapazon.scale = (1.18, 1.18, 1.18)

bpy.ops.mesh.primitive_plane_add(size=8, location=(0, 0, 0))
kam = bpy.data.objects.new("kam", bpy.data.cameras.new("kam"))
sahne.collection.objects.link(kam)
kam.data.type = "ORTHO"
kam.data.ortho_scale = 1.42
a = math.radians(26)
kam.location = (3.0 * math.sin(a), -3.0 * math.cos(a), 0.48 + 0.45)
kam.rotation_euler = (math.radians(81), 0, a)
sahne.camera = kam
d = bpy.data.worlds.new("fon")
d.color = (0.50, 0.50, 0.54)
sahne.world = d
sahne.render.engine = "BLENDER_WORKBENCH"
sahne.display.shading.light = "STUDIO"
sahne.display.shading.color_type = "MATERIAL"
sahne.render.resolution_x, sahne.render.resolution_y = 960, 640
sahne.render.filepath = ONIZ_PNG
bpy.ops.render.render(write_still=True)
print("VITRIN", ONIZ_PNG)
