# Stillhouse oyun eşyaları ve aletleri: 16 sert yüzeyli eşyayı kodla (bmesh) düşük poligonlu GLB olarak üretir.
# Kullanım:
#   blender -b -P kodla_esyalar.py -- <cikti_klasoru> [galeri_png]
# Çıktılar: <cikti_klasoru>/<ad>.glb (her biri z=0 zeminine oturur, Stil F antika karanlık fantastik PBR).
import bpy, bmesh, sys, os, math
from mathutils import Vector, Matrix, Euler

arg = sys.argv[sys.argv.index("--") + 1:]
CIKTI_DIR = os.path.abspath(arg[0])
GALERI = os.path.abspath(arg[1]) if len(arg) > 1 else None
os.makedirs(CIKTI_DIR, exist_ok=True)


def sahne_temizle():
    bpy.ops.wm.read_factory_settings(use_empty=True)


def mat(ad, renk, metal=0.0, puruz=0.5, isima=0.0, saydam=0.0):
    m = bpy.data.materials.new(ad)
    alfa = 1.0 - 0.55 * saydam
    m.diffuse_color = (*renk, alfa)
    m.metallic = metal
    m.roughness = puruz
    bsdf = m.node_tree.nodes["Principled BSDF"]
    bsdf.inputs["Base Color"].default_value = (*renk, 1.0)
    bsdf.inputs["Metallic"].default_value = metal
    bsdf.inputs["Roughness"].default_value = puruz
    if isima > 0:
        bsdf.inputs["Emission Color"].default_value = (*renk, 1.0)
        bsdf.inputs["Emission Strength"].default_value = isima
    if saydam > 0:
        if "Transmission Weight" in bsdf.inputs:
            bsdf.inputs["Transmission Weight"].default_value = saydam
        bsdf.inputs["Alpha"].default_value = 1.0 - 0.55 * saydam
        m.blend_method = "BLEND" if hasattr(m, "blend_method") else "HASHED"
    return m


def torna(bm, profil, seg=24, kapak_alt=True, kapak_ust=True, faz=0.0, konum=(0, 0, 0), rot=(0, 0, 0)):
    M = Matrix.Translation(Vector(konum)) @ Euler(rot, "XYZ").to_matrix().to_4x4()
    halkalar = []
    for r, z in profil:
        h = []
        for i in range(seg):
            a = 2 * math.pi * i / seg + faz
            h.append(bm.verts.new(M @ Vector((r * math.cos(a), r * math.sin(a), z))))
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


def tup(bm, pts, rads, seg=10, kapali=False, sabit_ref=None, kapak_alt=True, kapak_ust=True):
    n = len(pts)
    halkalar = []
    for i, p in enumerate(pts):
        p = Vector(p)
        if i == 0:
            t = (Vector(pts[1]) - p).normalized()
        elif i == n - 1:
            t = (p - Vector(pts[n - 2])).normalized()
        else:
            t = (Vector(pts[i + 1]) - Vector(pts[i - 1])).normalized()
        ref = Vector(sabit_ref) if sabit_ref is not None else (Vector((0, 0, 1)) if abs(t.z) < 0.92 else Vector((1, 0, 0)))
        u = t.cross(ref).normalized()
        v = t.cross(u).normalized()
        r = rads[i] if isinstance(rads, list) else rads
        rx, ry = r if isinstance(r, tuple) else (r, r)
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
        if kapak_alt:
            bm.faces.new(list(reversed(halkalar[0])))
        if kapak_ust:
            bm.faces.new(halkalar[-1])


def kutu(bm, merkez, boyut, rot=(0, 0, 0), pah=0.0):
    M = Matrix.Translation(Vector(merkez)) @ Euler(rot, "XYZ").to_matrix().to_4x4() @ Matrix.Diagonal((*boyut, 1.0))
    res = bmesh.ops.create_cube(bm, size=1.0, matrix=M)
    if pah > 0:
        verts = set(res["verts"])
        edges = [e for e in bm.edges if e.verts[0] in verts and e.verts[1] in verts]
        bmesh.ops.bevel(bm, geom=edges, offset=pah, segments=2, affect="EDGES", clamp_overlap=True)


def kure(bm, merkez, olcek, rot=(0, 0, 0), sub=2):
    M = Matrix.Translation(Vector(merkez)) @ Euler(rot, "XYZ").to_matrix().to_4x4() @ Matrix.Diagonal((*olcek, 1.0))
    bmesh.ops.create_icosphere(bm, subdivisions=sub, radius=1.0, matrix=M)


def parca(ad, bm, m, yumusak=True):
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
    me = bpy.data.meshes.new(ad)
    bm.to_mesh(me)
    bm.free()
    o = bpy.data.objects.new(ad, me)
    bpy.context.scene.collection.objects.link(o)
    o.data.materials.append(m)
    for p in me.polygons:
        p.use_smooth = yumusak
    return o


def birlestir_ve_kaydet(ad, parcalar):
    bpy.ops.object.select_all(action="DESELECT")
    for o in parcalar:
        o.select_set(True)
    bpy.context.view_layer.objects.active = parcalar[0]
    bpy.ops.object.join()
    obj = bpy.context.active_object
    obj.name = ad
    # Z=0 zeminine ve X/Y merkeze hizala
    zs = [v.co.z for v in obj.data.vertices]
    xs = [v.co.x for v in obj.data.vertices]
    ys = [v.co.y for v in obj.data.vertices]
    kay = Vector((-(min(xs) + max(xs)) / 2, -(min(ys) + max(ys)) / 2, -min(zs)))
    obj.data.transform(Matrix.Translation(kay))
    ucg = sum(len(p.vertices) - 2 for p in obj.data.polygons)
    yol = os.path.join(CIKTI_DIR, f"{ad}.glb")
    bpy.ops.export_scene.gltf(filepath=yol, use_selection=True)
    print(f"ESYA {ad:14s} ucgen={ucg:5d} -> {yol}")
    return yol


# ==============================================================================
# 16 EŞYA ÜRETİCİLERİ
# ==============================================================================

def yap_mesale():
    m_demir = mat("Demir", (0.14, 0.14, 0.16), metal=0.88, puruz=0.38)
    m_ahsap = mat("Ahsap", (0.18, 0.11, 0.07), puruz=0.72)
    m_deri = mat("Deri", (0.28, 0.14, 0.08), puruz=0.65)
    m_pirinc = mat("Pirinc", (0.58, 0.43, 0.18), metal=0.90, puruz=0.32)
    m_komur = mat("Komur", (0.08, 0.06, 0.06), puruz=0.90)
    m_kor = mat("Kor", (1.0, 0.42, 0.06), puruz=0.35, isima=4.0)
    ps = []
    bm = bmesh.new()
    torna(bm, [(0.018, 0.06), (0.023, 0.09), (0.021, 0.24), (0.025, 0.42), (0.030, 0.56), (0.026, 0.60)], seg=10)
    ps.append(parca("sap", bm, m_ahsap))
    bm = bmesh.new()
    tup(bm, [((0.0225 + 0.003 * i / 64) * math.cos(i / 64 * 11 * math.pi),
              (0.0225 + 0.003 * i / 64) * math.sin(i / 64 * 11 * math.pi), 0.13 + 0.27 * i / 64) for i in range(65)],
        (0.0045, 0.0028), seg=6)
    ps.append(parca("deri", bm, m_deri))
    bm = bmesh.new()
    torna(bm, [(0.002, 0.0), (0.012, 0.03), (0.028, 0.055), (0.031, 0.072), (0.025, 0.09), (0.025, 0.115), (0.022, 0.12)], seg=16)
    torna(bm, [(0.028, 0.56), (0.036, 0.58), (0.032, 0.60), (0.052, 0.63), (0.082, 0.67), (0.095, 0.70),
               (0.088, 0.715), (0.074, 0.69), (0.038, 0.64)], seg=20)
    for k in range(6):
        ang = 2 * math.pi * k / 6.0
        pts, rads = [], []
        for i in range(18):
            t = i / 17.0
            r = 0.086 + 0.044 * math.sin(math.pi * t * 0.85) + 0.018 * t * t
            z = 0.69 + 0.25 * t
            b = 0.18 * math.sin(math.pi * t)
            pts.append((r * math.cos(ang + b), r * math.sin(ang + b), z))
            rads.append((0.0085 - 0.003 * t, 0.0055 - 0.002 * t))
        tup(bm, pts, rads, seg=6)
        bmesh.ops.create_cone(bm, cap_ends=True, segments=6, radius1=0.010, radius2=0.001, depth=0.042,
                              matrix=Matrix.Translation(Vector(pts[-1]) + Vector((0, 0, 0.02))))
    for z_h, r_h in ((0.79, 0.125), (0.90, 0.118)):
        tup(bm, [(r_h * math.cos(2 * math.pi * i / 32), r_h * math.sin(2 * math.pi * i / 32), z_h) for i in range(33)],
            (0.006, 0.009), seg=6, kapali=True)
    ps.append(parca("demir", bm, m_demir))
    bm = bmesh.new()
    for z_b, r_b in ((0.125, 0.025), (0.405, 0.0285), (0.575, 0.036)):
        torna(bm, [(r_b - 0.002, z_b - 0.01), (r_b + 0.002, z_b - 0.004), (r_b + 0.002, z_b + 0.004), (r_b - 0.002, z_b + 0.01)], seg=16)
    for k in range(6):
        ang = 2 * math.pi * k / 6.0
        for z_h, r_h in ((0.79, 0.131), (0.90, 0.124)):
            kure(bm, (r_h * math.cos(ang), r_h * math.sin(ang), z_h), (0.007, 0.007, 0.007), sub=1)
    ps.append(parca("pirinc", bm, m_pirinc))
    bm = bmesh.new()
    for i in range(10):
        a = 2 * math.pi * i / 10.0 + 0.3 * (i % 3)
        rr, zz = 0.048 + 0.022 * (i % 2), 0.705 + 0.022 * (i % 3)
        kure(bm, (rr * math.cos(a), rr * math.sin(a), zz), (0.026, 0.024, 0.022), rot=(0, 0, i * 0.7), sub=1)
    ps.append(parca("komur", bm, m_komur))
    bm = bmesh.new()
    for x, y, z, r, sz in ((0, 0, 0.80, 0.056, 1.55), (0.024, -0.018, 0.77, 0.036, 1.3),
                           (-0.026, 0.016, 0.78, 0.038, 1.35), (0.006, 0.014, 0.86, 0.030, 1.8)):
        kure(bm, (x, y, z), (r, r, r * sz), sub=2)
    ps.append(parca("kor", bm, m_kor))
    return ps


def yap_diyapazon():
    m_p = mat("Pirinc", (0.72, 0.56, 0.24), metal=0.92, puruz=0.25)
    m_kp = mat("KoyuPirinc", (0.38, 0.29, 0.14), metal=0.85, puruz=0.45)
    m_c = mat("Ceviz", (0.20, 0.11, 0.06), puruz=0.58)
    m_k = mat("Kece", (0.28, 0.07, 0.07), puruz=0.92)
    ps = []
    bm = bmesh.new()
    torna(bm, [(0.115, 0.0), (0.118, 0.015), (0.105, 0.025), (0.100, 0.055), (0.088, 0.068), (0.084, 0.075)], seg=8, faz=math.pi / 8)
    ps.append(parca("kaide", bm, m_c))
    bm = bmesh.new()
    torna(bm, [(0.062, 0.074), (0.062, 0.079)], seg=24)
    ps.append(parca("kece", bm, m_k))
    bm = bmesh.new()
    torna(bm, [(0.044, 0.078), (0.044, 0.090), (0.022, 0.105), (0.014, 0.118), (0.018, 0.132),
               (0.014, 0.145), (0.016, 0.185), (0.022, 0.215), (0.020, 0.235)], seg=20)
    for sgn in (1, -1):
        pts, rads = [], []
        for i in range(11):
            a = i / 10.0 * (math.pi / 2)
            pts.append((sgn * 0.062 * math.sin(a), 0.0, 0.232 + 0.068 * (1 - math.cos(a))))
            rads.append((0.0115 - 0.001 * i / 10, 0.0075))
        for i in range(1, 14):
            t = i / 13.0
            pts.append((sgn * (0.062 + 0.002 * t), 0.0, 0.300 + 0.340 * t))
            rads.append((0.0105 - 0.0012 * t, 0.0075 - 0.001 * t))
        tup(bm, pts, rads, seg=8, sabit_ref=(0, 1, 0))
    ps.append(parca("catal", bm, m_p))
    bm = bmesh.new()
    for k in range(4):
        a = k * math.pi / 2 + math.pi / 4
        kure(bm, (0.092 * math.cos(a), 0.092 * math.sin(a), 0.006), (0.012, 0.012, 0.008), sub=1)
    torna(bm, [(0.020, 0.155), (0.021, 0.172)], seg=20)
    ps.append(parca("detay", bm, m_kp))
    return ps


def yap_mum():  # Antika pirinç şamdan + damlalı balmumu mum + fitil/alev
    m_p = mat("Samdan_Pirinc", (0.64, 0.48, 0.20), metal=0.90, puruz=0.32)
    m_bal = mat("Balmumu", (0.86, 0.80, 0.66), puruz=0.48)
    m_fitil = mat("Fitil", (0.06, 0.05, 0.05), puruz=0.95)
    m_alev = mat("Alev", (1.0, 0.62, 0.12), puruz=0.2, isima=5.0)
    ps = []
    # Pirinç tabaklı şamdan + parmak halkası
    bm = bmesh.new()
    torna(bm, [
        (0.16, 0.0), (0.17, 0.012), (0.19, 0.032), (0.195, 0.044), (0.182, 0.046),
        (0.15, 0.020), (0.078, 0.018), (0.072, 0.058), (0.084, 0.068), (0.080, 0.074), (0.064, 0.066),
    ], seg=28)
    # Yan parmak halkası
    halka = [(0.195 + 0.048 * math.cos(a), 0.0, 0.065 + 0.042 * math.sin(a))
             for a in [math.radians(d) for d in range(-120, 155, 18)]]
    tup(bm, halka, (0.008, 0.006), seg=8, sabit_ref=(0, 1, 0))
    ps.append(parca("samdan", bm, m_p))
    # Balmumu gövde + eriyen 5 damla şeridi
    bm = bmesh.new()
    torna(bm, [
        (0.062, 0.045), (0.064, 0.14), (0.061, 0.26), (0.063, 0.35),
        (0.056, 0.375), (0.038, 0.362), (0.018, 0.355),
    ], seg=22)
    for k, (ang, boy) in enumerate(((0.4, 0.14), (1.7, 0.09), (2.9, 0.18), (4.2, 0.11), (5.3, 0.16))):
        pts = [(0.064 * math.cos(ang), 0.064 * math.sin(ang), 0.365 - boy * t) for t in [i / 8 for i in range(9)]]
        rads = [0.008 + 0.005 * (t ** 2) for t in [i / 8 for i in range(9)]]
        tup(bm, pts, rads, seg=8)
    ps.append(parca("balmumu", bm, m_bal))
    # Fitil ve damla alev
    bm = bmesh.new()
    tup(bm, [(0, 0, 0.35), (0.003, 0, 0.39), (0.006, 0.002, 0.415)], 0.004, seg=6)
    ps.append(parca("fitil", bm, m_fitil))
    bm = bmesh.new()
    torna(bm, [(0.004, 0.405), (0.018, 0.425), (0.022, 0.455), (0.014, 0.495), (0.002, 0.535)], seg=14)
    ps.append(parca("alev", bm, m_alev))
    return ps


def yap_tuz():  # Cam tuz kavanozu + ceviz/pirinç delikli kapak + kristal tuz
    m_cam = mat("Tuz_Cam", (0.82, 0.88, 0.90), puruz=0.08, saydam=0.75)
    m_tuz = mat("Tuz_Ic", (0.94, 0.94, 0.92), puruz=0.78)
    m_p = mat("Tuz_Pirinc", (0.62, 0.47, 0.21), metal=0.88, puruz=0.32)
    m_a = mat("Tuz_Ahsap", (0.22, 0.13, 0.07), puruz=0.62)
    ps = []
    # Sekizgen cam gövde
    bm = bmesh.new()
    torna(bm, [(0.095, 0.0), (0.115, 0.02), (0.122, 0.16), (0.115, 0.24), (0.082, 0.28), (0.080, 0.31)], seg=8, faz=math.pi / 8)
    ps.append(parca("cam", bm, m_cam, yumusak=False))
    # İç tuz yığını
    bm = bmesh.new()
    torna(bm, [(0.088, 0.015), (0.104, 0.03), (0.106, 0.16), (0.095, 0.21), (0.020, 0.225)], seg=8, faz=math.pi / 8)
    ps.append(parca("tuz_ic", bm, m_tuz))
    # Pirinç boyun + kubbeli delikli süzgeç kapak
    bm = bmesh.new()
    torna(bm, [(0.088, 0.295), (0.094, 0.315), (0.094, 0.345), (0.085, 0.365), (0.062, 0.382), (0.025, 0.390)], seg=20)
    ps.append(parca("kapak", bm, m_p))
    # Alt ahşap koruyucu bilezik
    bm = bmesh.new()
    torna(bm, [(0.112, 0.0), (0.120, 0.015), (0.118, 0.032), (0.108, 0.035)], seg=8, faz=math.pi / 8)
    ps.append(parca("taban", bm, m_a, yumusak=False))
    return ps


def yap_prizma():  # Pirinç ayaklı üçgen optik cam prizma
    m_cam = mat("Prizma_Cam", (0.86, 0.94, 0.98), puruz=0.04, saydam=0.82)
    m_p = mat("Prizma_Pirinc", (0.68, 0.52, 0.22), metal=0.90, puruz=0.28)
    m_k = mat("Prizma_Ceviz", (0.20, 0.11, 0.06), puruz=0.60)
    ps = []
    # Ahşap alt taban + pirinç taşıyıcı sütun ve kelepçe
    bm = bmesh.new()
    torna(bm, [(0.135, 0.0), (0.140, 0.016), (0.125, 0.032), (0.115, 0.042)], seg=24)
    ps.append(parca("taban", bm, m_k))
    bm = bmesh.new()
    torna(bm, [(0.042, 0.040), (0.022, 0.062), (0.018, 0.13), (0.032, 0.148), (0.028, 0.16)], seg=18)
    # Üçgen prizmanın iki ucunda pirinç üçgen çerçeve kapakları
    for y_uc in (-0.125, 0.125):
        ucgen = [
            Vector((0.0, y_uc, 0.335)),
            Vector((-0.105, y_uc, 0.155)),
            Vector((0.105, y_uc, 0.155)),
            Vector((0.0, y_uc, 0.335)),
        ]
        tup(bm, ucgen, 0.010, seg=6, kapali=True)
    # Alt yatay taşıyıcı çubuk
    tup(bm, [(0, -0.125, 0.155), (0, 0.125, 0.155)], 0.012, seg=8)
    ps.append(parca("cerceve", bm, m_p))
    # Üçgen optik cam gövde
    bm = bmesh.new()
    v_on = [bm.verts.new((0, -0.12, 0.33)), bm.verts.new((-0.10, -0.12, 0.158)), bm.verts.new((0.10, -0.12, 0.158))]
    v_ar = [bm.verts.new((0, 0.12, 0.33)), bm.verts.new((-0.10, 0.12, 0.158)), bm.verts.new((0.10, 0.12, 0.158))]
    bm.faces.new(v_on)
    bm.faces.new(list(reversed(v_ar)))
    for i in range(3):
        j = (i + 1) % 3
        bm.faces.new((v_on[i], v_on[j], v_ar[j], v_ar[i]))
    bmesh.ops.bevel(bm, geom=bm.edges[:], offset=0.005, segments=2, affect="EDGES", clamp_overlap=True)
    ps.append(parca("cam", bm, m_cam, yumusak=False))
    return ps


def yap_ampul():  # Eski Edison cam ampul + vidalı pirinç duy + iç filaman
    m_cam = mat("Ampul_Cam", (0.94, 0.88, 0.72), puruz=0.06, saydam=0.78)
    m_p = mat("Ampul_Duy", (0.68, 0.52, 0.22), metal=0.92, puruz=0.30)
    m_k = mat("Ampul_Alt", (0.12, 0.12, 0.13), metal=0.5, puruz=0.6)
    m_fil = mat("Filaman", (1.0, 0.58, 0.14), puruz=0.2, isima=6.0)
    ps = []
    # Vidalı pirinç duy
    bm = bmesh.new()
    prof = [(0.036, 0.018), (0.048, 0.028)]
    for i in range(5):
        z0 = 0.030 + i * 0.018
        prof += [(0.052, z0), (0.056, z0 + 0.008), (0.050, z0 + 0.016)]
    prof += [(0.054, 0.125), (0.050, 0.132)]
    torna(bm, prof, seg=24)
    ps.append(parca("duy", bm, m_p))
    # Alt siyah izolatör kontak
    bm = bmesh.new()
    torna(bm, [(0.012, 0.0), (0.024, 0.008), (0.038, 0.022)], seg=16)
    ps.append(parca("kontak", bm, m_k))
    # Armut biçimli cam balon
    bm = bmesh.new()
    torna(bm, [
        (0.048, 0.125), (0.054, 0.175), (0.078, 0.235), (0.106, 0.295),
        (0.114, 0.345), (0.102, 0.395), (0.072, 0.435), (0.030, 0.455), (0.004, 0.460),
    ], seg=28)
    ps.append(parca("cam", bm, m_cam))
    # İç cam sütun + parlak filaman telleri
    bm = bmesh.new()
    torna(bm, [(0.016, 0.13), (0.010, 0.24), (0.014, 0.26)], seg=12)
    for ang in (0, math.pi / 2, math.pi, 3 * math.pi / 2):
        pts = [(0.012 * math.cos(ang), 0.012 * math.sin(ang), 0.24),
               (0.042 * math.cos(ang), 0.042 * math.sin(ang), 0.35),
               (0.018 * math.cos(ang + 0.6), 0.018 * math.sin(ang + 0.6), 0.39),
               (0.010 * math.cos(ang + 0.8), 0.010 * math.sin(ang + 0.8), 0.25)]
        tup(bm, pts, 0.0032, seg=6)
    ps.append(parca("filaman", bm, m_fil))
    return ps


def yap_fanus():  # Ceviz tabanlı kubbeli Cam Fanus + üst pirinç tutacak
    m_c = mat("Fanus_Ceviz", (0.20, 0.11, 0.06), puruz=0.55)
    m_p = mat("Fanus_Pirinc", (0.66, 0.50, 0.22), metal=0.90, puruz=0.28)
    m_cam = mat("Fanus_Cam", (0.85, 0.91, 0.94), puruz=0.06, saydam=0.80)
    ps = []
    # Kalın tornalanmış ahşap taban
    bm = bmesh.new()
    torna(bm, [(0.195, 0.0), (0.205, 0.018), (0.192, 0.036), (0.188, 0.056), (0.172, 0.064)], seg=32)
    ps.append(parca("taban", bm, m_c))
    # Pirinç kilit çemberi + üst kubbe tutacağı
    bm = bmesh.new()
    torna(bm, [(0.174, 0.058), (0.180, 0.066), (0.178, 0.082), (0.168, 0.086)], seg=32)
    torna(bm, [(0.036, 0.478), (0.042, 0.490), (0.018, 0.505), (0.026, 0.525), (0.022, 0.542), (0.004, 0.552)], seg=20)
    # 4 ince pirinç dikey kafes şeridi (oyun içi görünürlük için)
    for k in range(4):
        ang = k * math.pi / 2
        pts = [(0.171 * math.cos(ang), 0.171 * math.sin(ang), 0.08 + 0.24 * i / 8) for i in range(9)]
        for i in range(1, 9):
            a = i / 8 * (math.pi / 2)
            r = 0.171 * math.cos(a)
            pts.append((r * math.cos(ang), r * math.sin(ang), 0.32 + 0.165 * math.sin(a)))
        tup(bm, pts, 0.006, seg=6)
    ps.append(parca("pirinc", bm, m_p))
    # Kubbeli cam fanus
    bm = bmesh.new()
    prof = [(0.166, 0.065), (0.166, 0.32)]
    for i in range(1, 11):
        a = i / 10 * (math.pi / 2)
        prof.append((max(0.004, 0.166 * math.cos(a)), 0.32 + 0.162 * math.sin(a)))
    torna(bm, prof, seg=32)
    ps.append(parca("cam", bm, m_cam))
    return ps


def yap_termos():  # Antika pirinç-çelik vakum Termos + şeritler + tıpa + yan kulp
    m_g = mat("Termos_Govde", (0.20, 0.26, 0.24), metal=0.65, puruz=0.38)
    m_p = mat("Termos_Pirinc", (0.66, 0.50, 0.22), metal=0.90, puruz=0.28)
    m_d = mat("Termos_Deri", (0.28, 0.14, 0.08), puruz=0.68)
    ps = []
    # Ana silindir gövde
    bm = bmesh.new()
    torna(bm, [(0.105, 0.015), (0.115, 0.03), (0.115, 0.34), (0.092, 0.39), (0.072, 0.42)], seg=28)
    ps.append(parca("govde", bm, m_g))
    # Pirinç taban, bilezikler ve vidalı kupa-kapak
    bm = bmesh.new()
    torna(bm, [(0.110, 0.0), (0.118, 0.008), (0.118, 0.032), (0.112, 0.036)], seg=28)
    for zb in (0.14, 0.29):
        torna(bm, [(0.114, zb), (0.120, zb + 0.008), (0.120, zb + 0.022), (0.114, zb + 0.028)], seg=28)
    torna(bm, [(0.078, 0.405), (0.084, 0.42), (0.082, 0.505), (0.074, 0.52), (0.020, 0.525)], seg=24)
    # Yan metal/deri kulp bağlantısı
    tup(bm, [(0.115, 0, 0.31), (0.165, 0, 0.295), (0.172, 0, 0.21), (0.165, 0, 0.125), (0.115, 0, 0.11)],
        (0.010, 0.014), seg=8, sabit_ref=(0, 1, 0))
    ps.append(parca("pirinc", bm, m_p))
    # Orta kavrama deri sargı
    bm = bmesh.new()
    torna(bm, [(0.117, 0.168), (0.118, 0.290)], seg=28, kapak_alt=False, kapak_ust=False)
    ps.append(parca("deri", bm, m_d))
    return ps


def yap_ayna():  # Oymalı antika pirinç çerçeveli ayakta duran el/masa aynası
    m_p = mat("Ayna_Pirinc", (0.64, 0.48, 0.20), metal=0.90, puruz=0.30)
    m_cam = mat("Ayna_Cam", (0.82, 0.88, 0.92), metal=0.96, puruz=0.04)
    m_a = mat("Ayna_Arka", (0.18, 0.10, 0.06), puruz=0.65)
    ps = []
    # Oval oymalı pirinç çerçeve + ayaklar + üst taç süsü
    bm = bmesh.new()
    cer = [(0.165 * math.cos(a), 0.0, 0.29 + 0.225 * math.sin(a)) for a in [2 * math.pi * i / 36 for i in range(37)]]
    tup(bm, cer, (0.018, 0.016), seg=10, kapali=True, sabit_ref=(0, 1, 0))
    # İki yan destek ayağı + taban barı
    for sgn in (1, -1):
        tup(bm, [(sgn * 0.175, 0.0, 0.29), (sgn * 0.195, 0.0, 0.14), (sgn * 0.155, -0.06, 0.012)], 0.012, seg=8)
        tup(bm, [(sgn * 0.195, 0.0, 0.14), (sgn * 0.155, 0.08, 0.012)], 0.010, seg=8)
    tup(bm, [(-0.155, -0.06, 0.012), (0.155, -0.06, 0.012)], 0.010, seg=8)
    # Üst taç kabartması
    kure(bm, (0, 0, 0.535), (0.042, 0.016, 0.028), sub=2)
    kure(bm, (0, 0, 0.568), (0.016, 0.014, 0.018), sub=1)
    ps.append(parca("cerceve", bm, m_p))
    # Yansıtıcı oval ayna camı (-Y öne bakar)
    bm = bmesh.new()
    torna(bm, [(0.155, 0.002), (0.155, 0.012)], seg=32, konum=(0, 0, 0.29), rot=(math.pi / 2, 0, 0))
    for v in bm.verts:
        v.co.z = 0.29 + (v.co.z - 0.29) * (0.215 / 0.155)
    ps.append(parca("cam", bm, m_cam))
    # Ahşap arka kapak (+Y arkada)
    bm = bmesh.new()
    torna(bm, [(0.156, -0.014), (0.156, 0.002)], seg=32, konum=(0, 0, 0.29), rot=(math.pi / 2, 0, 0))
    for v in bm.verts:
        v.co.z = 0.29 + (v.co.z - 0.29) * (0.215 / 0.156)
    ps.append(parca("arka", bm, m_a))
    return ps


def yap_leyden():  # Leyden Şişesi: cam kavanoz + bakır folyo + ahşap tıpa + pirinç elektrot küresi
    m_cam = mat("Leyden_Cam", (0.78, 0.90, 0.88), puruz=0.06, saydam=0.78)
    m_bakir = mat("Leyden_Bakir", (0.74, 0.40, 0.22), metal=0.92, puruz=0.28)
    m_p = mat("Leyden_Pirinc", (0.72, 0.56, 0.24), metal=0.92, puruz=0.22)
    m_a = mat("Leyden_Tipa", (0.24, 0.14, 0.08), puruz=0.68)
    ps = []
    # Bakır folyo alt gövde sargısı
    bm = bmesh.new()
    torna(bm, [(0.118, 0.0), (0.126, 0.015), (0.126, 0.235), (0.122, 0.242)], seg=28)
    ps.append(parca("bakir", bm, m_bakir))
    # Üst şeffaf cam kavanoz omuzu ve boynu
    bm = bmesh.new()
    torna(bm, [(0.122, 0.008), (0.123, 0.245), (0.120, 0.31), (0.095, 0.35), (0.062, 0.38), (0.068, 0.405), (0.058, 0.41)], seg=28)
    ps.append(parca("cam", bm, m_cam))
    # Ahşap yalıtkan tıpa
    bm = bmesh.new()
    torna(bm, [(0.052, 0.38), (0.062, 0.425), (0.058, 0.445)], seg=20)
    ps.append(parca("tipa", bm, m_a))
    # Pirinç elektrot çubuğu, üst küre ve iki yan bakır kelepçe
    bm = bmesh.new()
    torna(bm, [(0.012, 0.04), (0.012, 0.555)], seg=14)
    kure(bm, (0, 0, 0.585), (0.046, 0.046, 0.046), sub=3)
    torna(bm, [(0.026, 0.442), (0.030, 0.456), (0.020, 0.468)], seg=18)
    ps.append(parca("elektrot", bm, m_p))
    return ps


def yap_gramofon():  # Antika ahşap kasalı + geniş çiçeksi pirinç borulu Gramofon + vinil plak
    m_c = mat("Gram_Ceviz", (0.22, 0.11, 0.06), puruz=0.52)
    m_p = mat("Gram_Pirinc", (0.74, 0.56, 0.22), metal=0.90, puruz=0.26)
    m_plak = mat("Gram_Plak", (0.05, 0.05, 0.06), puruz=0.24)
    m_etiket = mat("Gram_Etiket", (0.58, 0.14, 0.10), puruz=0.55)
    ps = []
    # Basamaklı ahşap kasa
    bm = bmesh.new()
    kutu(bm, (0, 0, 0.02), (0.36, 0.36, 0.04), pah=0.008)
    kutu(bm, (0, 0, 0.10), (0.31, 0.31, 0.13), pah=0.008)
    kutu(bm, (0, 0, 0.175), (0.34, 0.34, 0.025), pah=0.006)
    ps.append(parca("kasa", bm, m_c, yumusak=False))
    # Vinil plak ve orta etiket
    bm = bmesh.new()
    torna(bm, [(0.145, 0.195), (0.145, 0.205)], seg=32)
    ps.append(parca("plak", bm, m_plak))
    bm = bmesh.new()
    torna(bm, [(0.048, 0.205), (0.048, 0.209)], seg=24)
    ps.append(parca("etiket", bm, m_etiket))
    # Pirinç boru (genişleyen kavisli huni!) + pikap kolu + yan kurma kolu
    bm = bmesh.new()
    torna(bm, [(0.008, 0.205), (0.006, 0.225)], seg=12)  # orta mil
    # Boru eğrisi (içi oyuk açık ağızlı klasik gramofon hunisi!)
    bm_h = bmesh.new()
    pts, rads = [], []
    for i in range(18):
        t = i / 17.0
        y = 0.13 - 0.18 * (t ** 1.1)
        z = 0.20 + 0.29 * math.sin(t * math.pi * 0.56) + 0.04 * t
        r = 0.018 + 0.165 * (t ** 2.3)
        pts.append((0.0, y, z))
        rads.append(r)
    tup(bm_h, pts, rads, seg=16, sabit_ref=(1, 0, 0), kapak_ust=False)
    bmesh.ops.solidify(bm_h, geom=bm_h.faces[:], thickness=0.007)
    ps.append(parca("huni", bm_h, m_p))
    # Pikap iğne kolu
    tup(bm, [(0.02, 0.12, 0.22), (0.10, 0.05, 0.235), (0.08, -0.04, 0.215)], 0.009, seg=8)
    # Yan kurma kolu
    tup(bm, [(0.155, 0, 0.10), (0.215, 0, 0.10), (0.215, 0, 0.165), (0.245, 0, 0.165)], 0.008, seg=8)
    ps.append(parca("boru", bm, m_p))
    return ps


def yap_kupa():  # Stillhouse ofis seramik kahve kupası + kulp + içinde kahve
    m_ser = mat("Kupa_Seramik", (0.76, 0.72, 0.64), puruz=0.22)
    m_serit = mat("Kupa_Serit", (0.18, 0.24, 0.22), puruz=0.28)
    m_kahve = mat("Kahve", (0.10, 0.05, 0.03), puruz=0.12)
    ps = []
    # İçi boş kupa gövdesi + kalın kulp
    bm = bmesh.new()
    torna(bm, [
        (0.088, 0.0), (0.095, 0.012), (0.098, 0.21), (0.102, 0.235),
        (0.095, 0.245), (0.086, 0.238), (0.084, 0.035), (0.010, 0.032),
    ], seg=28)
    kulp = [(0.096 + 0.058 * math.cos(a), 0.0, 0.125 + 0.068 * math.sin(a))
            for a in [math.radians(d) for d in range(-105, 110, 15)]]
    tup(bm, kulp, (0.011, 0.016), seg=10, sabit_ref=(0, 1, 0))
    ps.append(parca("kupa", bm, m_ser))
    # Üst dekoratif Stillhouse koyu şerit
    bm = bmesh.new()
    torna(bm, [(0.099, 0.18), (0.100, 0.205)], seg=28, kapak_alt=False, kapak_ust=False)
    ps.append(parca("serit", bm, m_serit))
    # İç kahve yüzeyi
    bm = bmesh.new()
    torna(bm, [(0.085, 0.195), (0.085, 0.200)], seg=24)
    ps.append(parca("kahve", bm, m_kahve))
    return ps


def yap_saat():  # Antika çift çanlı masa saati + kadran + akrep/yelkovan
    m_g = mat("Saat_Govde", (0.18, 0.22, 0.20), metal=0.72, puruz=0.35)
    m_p = mat("Saat_Pirinc", (0.72, 0.56, 0.24), metal=0.90, puruz=0.25)
    m_kad = mat("Saat_Kadran", (0.90, 0.86, 0.76), puruz=0.45)
    m_ib = mat("Saat_Ibre", (0.06, 0.06, 0.07), metal=0.6, puruz=0.3)
    ps = []
    # Ana dairesel saat kasası (Y eksenine dönük, yüzü -Y'ye bakar!)
    bm = bmesh.new()
    torna(bm, [(0.145, -0.055), (0.155, -0.045), (0.155, 0.045), (0.140, 0.058)],
          seg=32, konum=(0, 0, 0.185), rot=(math.pi / 2, 0, 0))
    ps.append(parca("kasa", bm, m_g))
    # Kadran (-Y ön yüzde, kasanın hemen önünde z-çakışmasız)
    bm = bmesh.new()
    torna(bm, [(0.132, 0.056), (0.132, 0.060)], seg=32, konum=(0, 0, 0.185), rot=(math.pi / 2, 0, 0))
    ps.append(parca("kadran", bm, m_kad))
    # Pirinç çerçeve, iki üst çan, ayaklar ve tokmak
    bm = bmesh.new()
    cer = [(0.142 * math.cos(a), -0.055, 0.185 + 0.142 * math.sin(a)) for a in [2 * math.pi * i / 36 for i in range(37)]]
    tup(bm, cer, 0.012, seg=8, kapali=True, sabit_ref=(0, 1, 0))
    for sgn in (1, -1):
        # Alt ayaklar
        tup(bm, [(sgn * 0.095, 0, 0.055), (sgn * 0.115, 0, 0.010)], (0.014, 0.014), seg=10)
        kure(bm, (sgn * 0.115, 0, 0.014), (0.018, 0.018, 0.014), sub=1)
        # Üst çift çan
        torna(bm, [(0.055, 0.0), (0.052, 0.025), (0.036, 0.048), (0.008, 0.058)],
              seg=18, konum=(sgn * 0.115, 0, 0.315), rot=(0, sgn * 0.55, 0))
        tup(bm, [(sgn * 0.088, 0, 0.29), (sgn * 0.115, 0, 0.32)], 0.008, seg=6)
    # Üst çekiç ve tutma halkası
    tup(bm, [(0, 0, 0.335), (0, 0, 0.385)], 0.007, seg=6)
    kure(bm, (0, 0, 0.390), (0.014, 0.014, 0.014), sub=1)
    ps.append(parca("pirinc", bm, m_p))
    # Akrep, yelkovan ve 12 saat çizgisi
    bm = bmesh.new()
    kutu(bm, (0.030, -0.064, 0.205), (0.065, 0.005, 0.012), rot=(0, -0.45, 0))
    kutu(bm, (-0.012, -0.066, 0.232), (0.008, 0.005, 0.095), rot=(0, 0.25, 0))
    for i in range(12):
        a = 2 * math.pi * i / 12
        kutu(bm, (0.112 * math.cos(a), -0.061, 0.185 + 0.112 * math.sin(a)),
             (0.016 if i % 3 == 0 else 0.010, 0.004, 0.006), rot=(0, -a, 0))
    ps.append(parca("ibre", bm, m_ib, yumusak=False))
    return ps


def yap_posta_kutusu():  # Retro metal ofis posta/kontrat kutusu + kapak + mektup yarığı
    m_k = mat("Posta_Govde", (0.20, 0.25, 0.28), metal=0.70, puruz=0.40)
    m_p = mat("Posta_Pirinc", (0.68, 0.52, 0.22), metal=0.90, puruz=0.28)
    m_kagit = mat("Posta_Zarf", (0.88, 0.84, 0.74), puruz=0.70)
    ps = []
    # Ana kutu gövdesi + eğimli üst yağmurluk kapak
    bm = bmesh.new()
    kutu(bm, (0, 0, 0.18), (0.26, 0.12, 0.36), pah=0.010)
    kutu(bm, (0, -0.008, 0.372), (0.285, 0.155, 0.032), rot=(0.14, 0, 0), pah=0.008)
    ps.append(parca("kutu", bm, m_k, yumusak=False))
    # Ön pirinç mektup yarığı çerçevesi, isim plakası ve kilit
    bm = bmesh.new()
    kutu(bm, (0, -0.064, 0.285), (0.19, 0.014, 0.036), pah=0.003)
    kutu(bm, (0, -0.063, 0.185), (0.14, 0.010, 0.052), pah=0.003)
    torna(bm, [(0.016, -0.068), (0.016, -0.058)], seg=16, konum=(0, 0, 0.085), rot=(math.pi / 2, 0, 0))
    ps.append(parca("pirinc", bm, m_p, yumusak=False))
    # Yarıktan taşan Stillhouse kontrat zarfı
    bm = bmesh.new()
    kutu(bm, (0.01, -0.092, 0.292), (0.14, 0.075, 0.008), rot=(0.25, 0.05, 0.08))
    ps.append(parca("zarf", bm, m_kagit, yumusak=False))
    return ps


def yap_bitki():  # Pişmiş toprak saksı + koyu toprak + 9 kavisli ofis bitkisi yaprağı
    m_sak = mat("Saksi", (0.56, 0.26, 0.16), puruz=0.72)
    m_top = mat("Toprak", (0.14, 0.09, 0.06), puruz=0.95)
    m_yap = mat("Yaprak", (0.16, 0.34, 0.18), puruz=0.42)
    ps = []
    # Pişmiş toprak saksı
    bm = bmesh.new()
    torna(bm, [(0.095, 0.0), (0.125, 0.16), (0.138, 0.172), (0.138, 0.205), (0.122, 0.208), (0.118, 0.185)], seg=24)
    ps.append(parca("saksi", bm, m_sak))
    # Toprak yüzeyi
    bm = bmesh.new()
    torna(bm, [(0.118, 0.175), (0.112, 0.192), (0.02, 0.198)], seg=20)
    ps.append(parca("toprak", bm, m_top))
    # 9 kavisli geniş yaprak (iç ve dış katman)
    bm = bmesh.new()
    for i in range(9):
        kat = 0 if i < 4 else 1
        ang = (2 * math.pi * (i if kat == 0 else i - 4) / (4 if kat == 0 else 5)) + (0.4 if kat else 0.0)
        boy = 0.24 if kat == 0 else 0.29
        eg = 0.42 if kat == 0 else 0.78
        # 6 kesitli sivri kavisli yaprak şeridi
        kesit = []
        for s in range(7):
            t = s / 6.0
            gen = 0.044 * math.sin(math.pi * (t ** 0.75))
            r_dis = (0.02 + boy * t * eg)
            z = 0.188 + boy * (t * (1.15 - 0.35 * eg) - 0.35 * t * t * eg)
            c_pt = Vector((r_dis * math.cos(ang), r_dis * math.sin(ang), z))
            yan = Vector((-math.sin(ang), math.cos(ang), 0))
            v_l = bm.verts.new(c_pt - yan * gen + Vector((0, 0, 0.008 * gen / 0.044)))
            v_m = bm.verts.new(c_pt)
            v_r = bm.verts.new(c_pt + yan * gen + Vector((0, 0, 0.008 * gen / 0.044)))
            kesit.append((v_l, v_m, v_r))
        for s in range(6):
            bm.faces.new((kesit[s][0], kesit[s][1], kesit[s + 1][1], kesit[s + 1][0]))
            bm.faces.new((kesit[s][1], kesit[s][2], kesit[s + 1][2], kesit[s + 1][1]))
    bmesh.ops.solidify(bm, geom=bm.faces[:], thickness=0.004)
    ps.append(parca("yaprak", bm, m_yap))
    return ps


def yap_yumak():  # Kikimora ip yumağı + çapraz iki ahşap örgü şişi
    m_ip = mat("Yumak_Ip", (0.48, 0.16, 0.16), puruz=0.88)
    m_ip2 = mat("Yumak_Ip2", (0.36, 0.11, 0.12), puruz=0.90)
    m_sis = mat("Orgu_Sis", (0.34, 0.21, 0.11), puruz=0.52)
    m_topuz = mat("Sis_Topuz", (0.64, 0.48, 0.22), metal=0.82, puruz=0.30)
    ps = []
    # Çekirdek yumak + üst üste sarmal kalın iplik katmanları
    bm = bmesh.new()
    kure(bm, (0, 0, 0.125), (0.122, 0.118, 0.116), sub=3)
    for k in range(7):
        e = Euler((0.45 * k, 0.72 * k, 0.55 * k), "XYZ").to_matrix()
        pts = [Vector((0, 0, 0.125)) + e @ Vector((0.126 * math.cos(a), 0.126 * math.sin(a), 0.015 * math.sin(3 * a)))
               for a in [2 * math.pi * i / 36 for i in range(37)]]
        tup(bm, pts, 0.011, seg=6, kapali=True)
    ps.append(parca("yumak", bm, m_ip))
    # Sarkan serbest ip ucu
    bm = bmesh.new()
    tup(bm, [(0.11, -0.04, 0.06), (0.16, -0.09, 0.025), (0.21, -0.06, 0.012), (0.25, -0.12, 0.010)], 0.008, seg=6)
    ps.append(parca("ip_ucu", bm, m_ip2))
    # İki çapraz ahşap örgü şişi
    bm = bmesh.new()
    bm_t = bmesh.new()
    for rot_y, rot_z in ((0.65, 0.35), (-0.58, -0.45)):
        M = Matrix.Translation((0, 0, 0.14)) @ Euler((0.15, rot_y, rot_z), "XYZ").to_matrix().to_4x4()
        p0, p1 = M @ Vector((0, 0, -0.17)), M @ Vector((0, 0, 0.24))
        tup(bm, [p0, p0.lerp(p1, 0.85), p1], [0.002, 0.007, 0.0075], seg=8)
        kure(bm_t, p1, (0.015, 0.015, 0.015), sub=2)
    ps.append(parca("sisler", bm, m_sis))
    ps.append(parca("topuzlar", bm_t, m_topuz))
    return ps


ESYALAR = [
    ("mesale", yap_mesale),
    ("diyapazon", yap_diyapazon),
    ("mum", yap_mum),
    ("tuz", yap_tuz),
    ("prizma", yap_prizma),
    ("ampul", yap_ampul),
    ("fanus", yap_fanus),
    ("termos", yap_termos),
    ("ayna", yap_ayna),
    ("leyden", yap_leyden),
    ("gramofon", yap_gramofon),
    ("kupa", yap_kupa),
    ("saat", yap_saat),
    ("posta_kutusu", yap_posta_kutusu),
    ("bitki", yap_bitki),
    ("yumak", yap_yumak),
]

yollar = []
for ad, fn in ESYALAR:
    sahne_temizle()
    ps = fn()
    yollar.append((ad, birlestir_ve_kaydet(ad, ps)))

# 4x4 vitrin galerisi (Workbench, 3/4 açı)
if GALERI:
    sahne_temizle()
    sahne = bpy.context.scene
    bpy.ops.mesh.primitive_plane_add(size=12, location=(0, 0, 0))
    kam = bpy.data.objects.new("kam", bpy.data.cameras.new("kam"))
    sahne.collection.objects.link(kam)
    kam.data.type = "ORTHO"
    sahne.camera = kam
    d = bpy.data.worlds.new("fon")
    d.color = (0.50, 0.50, 0.54)
    sahne.world = d
    sahne.render.engine = "BLENDER_WORKBENCH"
    sahne.display.shading.light = "STUDIO"
    sahne.display.shading.color_type = "MATERIAL"
    sahne.render.resolution_x, sahne.render.resolution_y = 320, 320

    kare_dir = os.path.join(os.path.dirname(GALERI), "_galeri_tmp")
    os.makedirs(kare_dir, exist_ok=True)
    import numpy as np, subprocess
    kareler = []
    for ad, yol in yollar:
        for o in list(bpy.data.objects):
            if o.type == "MESH" and o.name != "Plane":
                bpy.data.objects.remove(o)
        bpy.ops.import_scene.gltf(filepath=yol)
        m = next(o for o in bpy.data.objects if o.type == "MESH" and o.name != "Plane")
        V = np.array([tuple(m.matrix_world @ v.co) for v in m.data.vertices])
        boy = max(V[:, 2].max() - V[:, 2].min(), V[:, 0].max() - V[:, 0].min(), V[:, 1].max() - V[:, 1].min(), 0.1)
        mer_z = (V[:, 2].min() + V[:, 2].max()) / 2
        kam.data.ortho_scale = boy * 1.48
        a = math.radians(32)
        kam.location = (3.0 * math.sin(a), -3.0 * math.cos(a), mer_z + 0.85)
        kam.rotation_euler = (math.radians(74), 0, a)
        kp = os.path.join(kare_dir, f"{ad}.png")
        sahne.render.filepath = kp
        bpy.ops.render.render(write_still=True)
        kareler.append(kp)

    # 4x4 ızgara birleştir
    cmd = ["ffmpeg", "-y"]
    for kp in kareler:
        cmd += ["-i", kp]
    fc = (
        "[0:v][1:v][2:v][3:v]hstack=inputs=4[r0];"
        "[4:v][5:v][6:v][7:v]hstack=inputs=4[r1];"
        "[8:v][9:v][10:v][11:v]hstack=inputs=4[r2];"
        "[12:v][13:v][14:v][15:v]hstack=inputs=4[r3];"
        "[r0][r1][r2][r3]vstack=inputs=4[v]"
    )
    cmd += ["-filter_complex", fc, "-map", "[v]", "-frames:v", "1", GALERI]
    subprocess.run(cmd, check=True, stdout=subprocess.DEVNULL, stderr=subprocess.DEVNULL)
    import shutil
    shutil.rmtree(kare_dir, ignore_errors=True)
    print("GALERI", GALERI)
