# Stillhouse ek 3B parçalar: Tılsım madalyonu, Termometre, Dullahan kırbacı, Kikimora iği ve Saha Robotu.
# Kullanım:
#   blender -b -P kodla_ek_parcalar.py -- ../modeller_kod ../modeller_kod/ek_parcalar.png
import bpy, bmesh, sys, os, math, subprocess, shutil
import numpy as np
from mathutils import Vector, Matrix, Euler

arg = sys.argv[sys.argv.index("--") + 1:]
CIKTI_DIR = os.path.abspath(arg[0])
VITRIN = os.path.abspath(arg[1]) if len(arg) > 1 else None
os.makedirs(CIKTI_DIR, exist_ok=True)


def temizle():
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
        bsdf.inputs["Alpha"].default_value = alfa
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


def tup(bm, pts, rads, seg=10, kapali=False, sabit_ref=None):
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
        bm.faces.new(list(reversed(halkalar[0])))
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


def kaydet(ad, parcalar):
    bpy.ops.object.select_all(action="DESELECT")
    for o in parcalar:
        o.select_set(True)
    bpy.context.view_layer.objects.active = parcalar[0]
    bpy.ops.object.join()
    obj = bpy.context.active_object
    obj.name = ad
    zs = [v.co.z for v in obj.data.vertices]
    xs = [v.co.x for v in obj.data.vertices]
    ys = [v.co.y for v in obj.data.vertices]
    obj.data.transform(Matrix.Translation(Vector((-(min(xs) + max(xs)) / 2, -(min(ys) + max(ys)) / 2, -min(zs)))))
    ucg = sum(len(p.vertices) - 2 for p in obj.data.polygons)
    yol = os.path.join(CIKTI_DIR, f"{ad}.glb")
    bpy.ops.export_scene.gltf(filepath=yol, use_selection=True)
    print(f"EK_ESYA {ad:12s} ucgen={ucg:5d} -> {yol}")
    return yol


# 1. TILSIM (robotta asılı pirinç-obsidyen okült madalyon + zincir)
def yap_tilsim():
    m_p = mat("Tilsim_Pirinc", (0.72, 0.56, 0.22), metal=0.92, puruz=0.25)
    m_g = mat("Tilsim_Gumus", (0.76, 0.78, 0.82), metal=0.92, puruz=0.22)
    m_tas = mat("Tilsim_Tas", (0.10, 0.14, 0.18), metal=0.1, puruz=0.18)
    m_par = mat("Tilsim_Goz", (0.35, 0.85, 0.78), puruz=0.2, isima=2.5)
    ps = []
    # Dış pirinç çember + üst asma halkası + 4 kısa zincir baklası
    bm = bmesh.new()
    h = [(0.115 * math.cos(a), 0.0, 0.13 + 0.115 * math.sin(a)) for a in [2 * math.pi * i / 36 for i in range(37)]]
    tup(bm, h, (0.016, 0.012), seg=10, kapali=True, sabit_ref=(0, 1, 0))
    # İç altıgen yıldız çizgileri (iki eşkenar üçgen)
    for faz in (0, math.pi / 3):
        ucg = [(0.095 * math.cos(faz + k * 2 * math.pi / 3), -0.008, 0.13 + 0.095 * math.sin(faz + k * 2 * math.pi / 3))
               for k in range(4)]
        tup(bm, ucg, 0.0055, seg=6, kapali=True, sabit_ref=(0, 1, 0))
    # Üst asma halkası ve zincir baklaları
    for k in range(5):
        zc = 0.265 + k * 0.036
        if k % 2 == 0:
            lk = [(0.016 * math.cos(a), 0, zc + 0.024 * math.sin(a)) for a in [2 * math.pi * i / 16 for i in range(17)]]
            tup(bm, lk, 0.0045, seg=6, kapali=True, sabit_ref=(0, 1, 0))
        else:
            lk = [(0, 0.016 * math.cos(a), zc + 0.024 * math.sin(a)) for a in [2 * math.pi * i / 16 for i in range(17)]]
            tup(bm, lk, 0.0045, seg=6, kapali=True, sabit_ref=(1, 0, 0))
    ps.append(parca("pirinc", bm, m_p))
    # Koyu obsidyen göbek plakası
    bm = bmesh.new()
    torna(bm, [(0.105, -0.008), (0.105, 0.008)], seg=32, konum=(0, 0, 0.13), rot=(math.pi / 2, 0, 0))
    ps.append(parca("tas", bm, m_tas))
    # Gümüş iç halka + ortada parlayan ruhsal göz taşı
    bm = bmesh.new()
    ih = [(0.044 * math.cos(a), -0.010, 0.13 + 0.044 * math.sin(a)) for a in [2 * math.pi * i / 24 for i in range(25)]]
    tup(bm, ih, 0.005, seg=6, kapali=True, sabit_ref=(0, 1, 0))
    ps.append(parca("gumus", bm, m_g))
    bm = bmesh.new()
    kure(bm, (0, -0.010, 0.13), (0.024, 0.010, 0.024), sub=2)
    ps.append(parca("goz", bm, m_par))
    return ps


# 2. TERMOMETRE (antika ahşap-pirinç plaka, cam tüp, kırmızı cıva haznesi ve derece çizgileri)
def yap_termometre():
    m_c = mat("Term_Ceviz", (0.22, 0.12, 0.06), puruz=0.55)
    m_p = mat("Term_Pirinc", (0.72, 0.56, 0.24), metal=0.90, puruz=0.28)
    m_kad = mat("Term_Skala", (0.90, 0.86, 0.76), puruz=0.45)
    m_cam = mat("Term_Cam", (0.86, 0.94, 0.96), puruz=0.05, saydam=0.80)
    m_civa = mat("Term_Civa", (0.82, 0.10, 0.08), puruz=0.18, isima=0.6)
    m_ciz = mat("Term_Cizgi", (0.08, 0.08, 0.09), puruz=0.4)
    ps = []
    # Ahşap arka gövde + üst/alt yuvarlatılmış başlık
    bm = bmesh.new()
    kutu(bm, (0, 0.012, 0.24), (0.115, 0.022, 0.44), pah=0.006)
    ps.append(parca("govde", bm, m_c, yumusak=False))
    # Krem skala plakası
    bm = bmesh.new()
    kutu(bm, (0, -0.001, 0.25), (0.088, 0.006, 0.36), pah=0.002)
    ps.append(parca("skala", bm, m_kad, yumusak=False))
    # Derece çizgileri (sağ-sol)
    bm = bmesh.new()
    for i in range(11):
        z = 0.11 + i * 0.028
        w = 0.020 if i % 2 == 0 else 0.012
        for sgn in (1, -1):
            kutu(bm, (sgn * (0.022 + w / 2), -0.005, z), (w, 0.003, 0.004))
    ps.append(parca("cizgiler", bm, m_ciz, yumusak=False))
    # Pirinç kelepçeler, üst asma halkası ve alt hazne koruyucusu
    bm = bmesh.new()
    for zk in (0.13, 0.26, 0.38):
        kutu(bm, (0, -0.008, zk), (0.044, 0.012, 0.012), pah=0.002)
    h = [(0.022 * math.cos(a), 0.012, 0.475 + 0.022 * math.sin(a)) for a in [2 * math.pi * i / 20 for i in range(21)]]
    tup(bm, h, 0.005, seg=6, kapali=True, sabit_ref=(0, 1, 0))
    ps.append(parca("pirinc", bm, m_p))
    # Cam kılcal tüp
    bm = bmesh.new()
    torna(bm, [(0.012, 0.085), (0.012, 0.415), (0.006, 0.422)], seg=16, konum=(0, -0.015, 0))
    ps.append(parca("cam", bm, m_cam))
    # Kırmızı cıva haznesi ve cıva sütunu
    bm = bmesh.new()
    kure(bm, (0, -0.015, 0.072), (0.026, 0.022, 0.026), sub=2)
    torna(bm, [(0.006, 0.075), (0.006, 0.295)], seg=12, konum=(0, -0.015, 0))
    ps.append(parca("civa", bm, m_civa))
    return ps


# 3. KIRBAÇ (Dullahan'ın deri saplı, demir topuzlu kıvrık kırbacı)
def yap_kirbac():
    m_sap = mat("Kirbac_Sap", (0.20, 0.10, 0.06), puruz=0.68)
    m_ip = mat("Kirbac_Ip", (0.08, 0.07, 0.07), puruz=0.58)
    m_d = mat("Kirbac_Demir", (0.22, 0.22, 0.25), metal=0.88, puruz=0.35)
    m_p = mat("Kirbac_Pirinc", (0.64, 0.48, 0.20), metal=0.90, puruz=0.30)
    ps = []
    # Sap + sarmal deri tutamak
    bm = bmesh.new()
    torna(bm, [(0.016, 0.03), (0.019, 0.14), (0.016, 0.28), (0.013, 0.34)], seg=14)
    sar = [((0.0185 - 0.002 * i / 48) * math.cos(i / 48 * 10 * math.pi),
            (0.0185 - 0.002 * i / 48) * math.sin(i / 48 * 10 * math.pi), 0.05 + 0.22 * i / 48) for i in range(49)]
    tup(bm, sar, 0.0035, seg=6)
    ps.append(parca("sap", bm, m_sap))
    # Alt demir topuz + üst pirinç bilezik
    bm = bmesh.new()
    torna(bm, [(0.003, 0.0), (0.022, 0.018), (0.020, 0.035)], seg=14)
    ps.append(parca("topuz", bm, m_d))
    bm = bmesh.new()
    torna(bm, [(0.015, 0.325), (0.019, 0.335), (0.016, 0.355)], seg=14)
    ps.append(parca("bilezik", bm, m_p))
    # Kıvrımlı uzun siyah deri kırbaç kamçısı (S eğrisi)
    bm = bmesh.new()
    pts, rads = [], []
    for i in range(36):
        t = i / 35.0
        x = 0.22 * math.sin(t * math.pi * 1.45) * (t ** 0.7)
        y = -0.38 * (t ** 1.15) - 0.08 * math.sin(t * math.pi * 2)
        z = 0.35 + 0.34 * math.sin(t * math.pi * 0.65) - 0.18 * (t ** 2)
        pts.append((x, y, z))
        rads.append(0.012 * (1 - 0.85 * t) + 0.002)
    tup(bm, pts, rads, seg=8)
    ps.append(parca("kamci", bm, m_ip))
    return ps


# 4. İĞ (Kikimora'nın ahşap yün eğirme iği / drop spindle)
def yap_ig():
    m_a = mat("Ig_Ahsap", (0.28, 0.16, 0.08), puruz=0.58)
    m_y = mat("Ig_Yun", (0.50, 0.17, 0.16), puruz=0.90)
    m_p = mat("Ig_Kanca", (0.64, 0.48, 0.22), metal=0.90, puruz=0.30)
    ps = []
    # Tornalanmış sivri ahşap mil + ağırşak diski
    bm = bmesh.new()
    torna(bm, [
        (0.002, 0.0), (0.009, 0.05), (0.012, 0.14), (0.012, 0.16),
        (0.068, 0.175), (0.072, 0.195), (0.062, 0.212), (0.012, 0.222),
        (0.011, 0.42), (0.005, 0.48), (0.002, 0.50),
    ], seg=22)
    ps.append(parca("ahsap", bm, m_a))
    # Üst küçük pirinç ip kancası
    bm = bmesh.new()
    kanca = [(0, 0, 0.495), (0, 0, 0.525), (0.014, 0, 0.538), (0.022, 0, 0.525), (0.016, 0, 0.512)]
    tup(bm, kanca, 0.0032, seg=6, sabit_ref=(0, 1, 0))
    ps.append(parca("kanca", bm, m_p))
    # Gövdeye konik sarılmış yün yumağı
    bm = bmesh.new()
    torna(bm, [
        (0.014, 0.222), (0.042, 0.245), (0.048, 0.295), (0.036, 0.355), (0.014, 0.395),
    ], seg=20)
    sar = [((0.018 + 0.032 * math.sin(math.pi * i / 64)) * math.cos(i / 64 * 14 * math.pi),
            (0.018 + 0.032 * math.sin(math.pi * i / 64)) * math.sin(i / 64 * 14 * math.pi),
            0.225 + 0.168 * i / 64) for i in range(65)]
    tup(bm, sar, 0.0055, seg=6)
    ps.append(parca("yun", bm, m_y))
    return ps


# 5. STILLHOUSE SAHA ROBOTU (ofiste robot_standi üstünde duran 4 tekerlekli keşif robotu)
def yap_robot():
    m_gov = mat("Robot_Govde", (0.20, 0.24, 0.22), metal=0.62, puruz=0.40)
    m_koyu = mat("Robot_Sasi", (0.10, 0.11, 0.12), metal=0.75, puruz=0.48)
    m_last = mat("Robot_Lastik", (0.06, 0.06, 0.07), puruz=0.88)
    m_p = mat("Robot_Pirinc", (0.68, 0.52, 0.22), metal=0.90, puruz=0.28)
    m_lens = mat("Robot_Lens", (0.06, 0.14, 0.20), metal=0.2, puruz=0.06)
    m_far = mat("Robot_Far", (1.0, 0.88, 0.55), puruz=0.15, isima=3.5)
    m_led = mat("Robot_Led", (0.25, 0.90, 0.65), puruz=0.2, isima=2.5)
    ps = []

    # 4 sağlam tekerlek + jantlar + akslar
    bm_l, bm_j = bmesh.new(), bmesh.new()
    for sx in (1, -1):
        for sy in (-0.145, 0.145):
            # Tekerlek (X ekseninde yatık)
            torna(bm_l, [(0.088, -0.036), (0.095, -0.028), (0.095, 0.028), (0.088, 0.036)],
                  seg=24, konum=(sx * 0.215, sy, 0.095), rot=(0, math.pi / 2, 0))
            torna(bm_j, [(0.052, -0.039), (0.052, 0.039)],
                  seg=16, konum=(sx * 0.215, sy, 0.095), rot=(0, math.pi / 2, 0))
    ps.append(parca("lastik", bm_l, m_last))

    # Alt şasi + tamponlar + 3 eşya yuvası rayı
    bm_s = bmesh.new()
    kutu(bm_s, (0, 0, 0.115), (0.36, 0.42, 0.055), pah=0.008)
    kutu(bm_s, (0, -0.225, 0.105), (0.38, 0.035, 0.042), pah=0.006)  # ön tampon
    kutu(bm_s, (0, 0.225, 0.105), (0.36, 0.030, 0.042), pah=0.006)   # arka tampon
    # Akslar
    for sy in (-0.145, 0.145):
        torna(bm_s, [(0.016, -0.21), (0.016, 0.21)], seg=12, konum=(0, sy, 0.095), rot=(0, math.pi / 2, 0))
    ps.append(parca("sasi", bm_s, m_koyu, yumusak=False))

    # Ana zırhlı gövde + kamera başlığı
    bm_g = bmesh.new()
    kutu(bm_g, (0, 0.01, 0.205), (0.32, 0.36, 0.125), pah=0.016)
    # Üst kamera kulesi (öne bakan -Y)
    kutu(bm_g, (0, -0.075, 0.325), (0.16, 0.13, 0.095), pah=0.012)
    # Arka 3 eşya yuvası bölmesi
    for ox in (-0.09, 0.0, 0.09):
        kutu(bm_g, (ox, 0.115, 0.285), (0.072, 0.105, 0.042), pah=0.004)
    ps.append(parca("govde", bm_g, m_gov, yumusak=False))

    # Pirinç detaylar: kamera çerçevesi, far yuvaları, telsiz anteni, yan kulplar, ön tılsım askısı
    torna(bm_j, [(0.044, 0.0), (0.048, 0.032), (0.040, 0.036)],
          seg=24, konum=(0, -0.142, 0.325), rot=(math.pi / 2, 0, 0))
    for sx in (1, -1):
        torna(bm_j, [(0.026, 0.0), (0.030, 0.026)],
              seg=18, konum=(sx * 0.115, -0.178, 0.215), rot=(math.pi / 2, 0, 0))
    # Telsiz anteni (sağ arkada yükselir)
    torna(bm_j, [(0.016, 0.265), (0.008, 0.295), (0.005, 0.51), (0.012, 0.525)],
          seg=12, konum=(-0.12, 0.14, 0))
    # Ön tamponda asılı küçük Tılsım madalyonu!
    torna(bm_j, [(0.026, -0.005), (0.026, 0.005)],
          seg=18, konum=(0, -0.246, 0.082), rot=(math.pi / 2, 0, 0))
    ps.append(parca("pirinc", bm_j, m_p))

    # Kamera cam lensi
    bm_c = bmesh.new()
    torna(bm_c, [(0.036, 0.0), (0.034, 0.012)], seg=24, konum=(0, -0.168, 0.325), rot=(math.pi / 2, 0, 0))
    ps.append(parca("lens", bm_c, m_lens))

    # Çift ön far camı
    bm_f = bmesh.new()
    for sx in (1, -1):
        torna(bm_f, [(0.023, 0.0), (0.022, 0.008)],
              seg=18, konum=(sx * 0.115, -0.200, 0.215), rot=(math.pi / 2, 0, 0))
    ps.append(parca("far", bm_f, m_far))

    # Üst durum LED şeridi
    bm_e = bmesh.new()
    kutu(bm_e, (0, -0.140, 0.365), (0.06, 0.008, 0.012))
    ps.append(parca("led", bm_e, m_led, yumusak=False))
    return ps


ISLER = [
    ("tilsim", yap_tilsim),
    ("termometre", yap_termometre),
    ("kirbac", yap_kirbac),
    ("ig", yap_ig),
    ("robot", yap_robot),
]
yollar = []
for ad, fn in ISLER:
    temizle()
    yollar.append((ad, kaydet(ad, fn())))

if VITRIN:
    temizle()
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

    tmp = os.path.join(os.path.dirname(VITRIN), "_ek_tmp")
    os.makedirs(tmp, exist_ok=True)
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
        kp = os.path.join(tmp, f"{ad}.png")
        sahne.render.filepath = kp
        bpy.ops.render.render(write_still=True)
        kareler.append(kp)

    cmd = ["ffmpeg", "-y"] + sum([["-i", k] for k in kareler], []) + [
        "-filter_complex", f"hstack=inputs={len(kareler)}", "-frames:v", "1", VITRIN
    ]
    subprocess.run(cmd, check=True, stdout=subprocess.DEVNULL, stderr=subprocess.DEVNULL)
    shutil.rmtree(tmp, ignore_errors=True)
    print("VITRIN", VITRIN)
