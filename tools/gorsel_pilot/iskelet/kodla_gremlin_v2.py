# Kodla organik yaratık denemesi v2 (Gremlin): bmesh kas hacimleri + Voxel Remesh + yontulmuş yüz +
# deri bileklik/peştamal + oyuk gölgeli prosedürel boyama.
# 3'lü karşılaştırma üretir: Sol = eski Skin+koni, Orta = yeni bmesh/remesh, Sağ = TRELLIS.
# Kullanım:
#   blender -b -P kodla_gremlin_v2.py -- <gremlin_iskelet.glb> <gremlin_trellis.glb> <cikti.glb> <karsilastirma_3lu.png>
import bpy, bmesh, sys, os, math
import numpy as np
from mathutils import Vector, Matrix, Euler

arg = sys.argv[sys.argv.index("--") + 1:]
ISKELET, TRELLIS, CIKTI, RESIM = (os.path.abspath(a) for a in arg[:4])

bpy.ops.wm.read_factory_settings(use_empty=True)
sahne = bpy.context.scene

# İskeletten tam oranları oku
bpy.ops.import_scene.gltf(filepath=ISKELET)
arm = next(o for o in bpy.data.objects if o.type == "ARMATURE")
B = {b.name: (b.head_local.copy(), b.tail_local.copy()) for b in arm.data.bones}
H = B["Head"][1].z
for o in list(bpy.data.objects):
    bpy.data.objects.remove(o)


def malzeme(ad, renk, metal=0.0, puruz=0.58, isima=0.0, img=None):
    m = bpy.data.materials.new(ad)
    m.diffuse_color = (*renk, 1.0)
    m.metallic = metal
    m.roughness = puruz
    m.use_nodes = True
    nt = m.node_tree
    bsdf = nt.nodes["Principled BSDF"]
    bsdf.inputs["Base Color"].default_value = (*renk, 1.0)
    bsdf.inputs["Metallic"].default_value = metal
    bsdf.inputs["Roughness"].default_value = puruz
    if img is not None:
        tex = nt.nodes.new("ShaderNodeTexImage")
        tex.image = img
        nt.links.new(tex.outputs["Color"], bsdf.inputs["Base Color"])
    if isima > 0:
        bsdf.inputs["Emission Color"].default_value = (*renk, 1.0)
        bsdf.inputs["Emission Strength"].default_value = isima
    return m


def kapsul(bm, p0, p1, r0, r1, seg=14, adim=8, olcek_xy=(1.0, 1.0)):
    """İki nokta arasına yumuşak yuvarlatılmış organik kas kapsülü ekler."""
    p0, p1 = Vector(p0), Vector(p1)
    v = p1 - p0
    L = v.length
    if L < 1e-5:
        return
    d = v / L
    ref = Vector((0, 0, 1)) if abs(d.z) < 0.9 else Vector((1, 0, 0))
    u = d.cross(ref).normalized()
    w = d.cross(u).normalized()
    halkalar = []
    # Alt yarım küre + gövde + üst yarım küre
    kesitler = []
    for k in range(3):
        a = (k + 1) / 4.0 * (math.pi / 2)
        kesitler.append((p0 - d * (r0 * math.cos(a)), r0 * math.sin(a)))
    for i in range(adim + 1):
        t = i / adim
        # orta kısımda hafif organik kas şişkinliği
        r = r0 + (r1 - r0) * t
        kesitler.append((p0.lerp(p1, t), r))
    for k in range(3):
        a = (k + 1) / 4.0 * (math.pi / 2)
        kesitler.append((p1 + d * (r1 * math.sin(a)), r1 * math.cos(a)))
    for c, r in kesitler:
        h = []
        for s in range(seg):
            ang = 2 * math.pi * s / seg
            pt = c + u * (r * olcek_xy[0] * math.cos(ang)) + w * (r * olcek_xy[1] * math.sin(ang))
            h.append(bm.verts.new(pt))
        halkalar.append(h)
    for k in range(len(halkalar) - 1):
        h0, h1 = halkalar[k], halkalar[k + 1]
        for s in range(seg):
            s2 = (s + 1) % seg
            bm.faces.new((h0[s], h0[s2], h1[s2], h1[s]))
    bm.faces.new(list(reversed(halkalar[0])))
    bm.faces.new(halkalar[-1])


def kure_ekle(bm, merkez, olcek, rot=(0, 0, 0), sub=2):
    m = Matrix.Translation(Vector(merkez)) @ Euler(rot, "XYZ").to_matrix().to_4x4() @ Matrix.Diagonal((*olcek, 1.0))
    bmesh.ops.create_icosphere(bm, subdivisions=sub, radius=1.0, matrix=m)


def egri_tup(bm, pts, rads, seg=12):
    """3B eğri boyunca organik tüp."""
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
        ref = Vector((0, 0, 1)) if abs(t.z) < 0.92 else Vector((1, 0, 0))
        u = t.cross(ref).normalized()
        w = t.cross(u).normalized()
        r = rads[i]
        rx, ry = r if isinstance(r, tuple) else (r, r)
        h = []
        for s in range(seg):
            a = 2 * math.pi * s / seg
            h.append(bm.verts.new(p + u * (rx * math.cos(a)) + w * (ry * math.sin(a))))
        halkalar.append(h)
    for i in range(n - 1):
        h0, h1 = halkalar[i], halkalar[i + 1]
        for s in range(seg):
            s2 = (s + 1) % seg
            bm.faces.new((h0[s], h0[s2], h1[s2], h1[s]))
    bm.faces.new(list(reversed(halkalar[0])))
    bm.faces.new(halkalar[-1])


# ==============================================================================
# 1. ANATOMİK GÖVDE + BAŞ BLOKAJI (Voxel Remesh ile tek parça kaslı gövde)
# ==============================================================================
bm = bmesh.new()

# Omurga ve gövde kas hacimleri
hips_h, hips_t = B["Hips"]
spine_h, spine_t = B["Spine"]
chest_h, chest_t = B["Chest"]
uch_h, uch_t = B["UpperChest"]
neck_h, neck_t = B["Neck"]
head_h, head_t = B["Head"]

# Kalça + ince bel + üçgen kaslı göğüs kafesi + kambur sırt (yumru yapmadan akıcı hacim)
kure_ekle(bm, hips_h.lerp(hips_t, 0.35), (0.084 * H, 0.066 * H, 0.064 * H))
kapsul(bm, hips_h, spine_t, 0.068 * H, 0.056 * H, olcek_xy=(1.15, 0.85))  # ince bel
kapsul(bm, spine_t, uch_t, 0.060 * H, 0.094 * H, olcek_xy=(1.22, 0.86))   # geniş göğüs kafesi
# Pürüzsüz göğüs ve trapez omuz geçişi
for sgn in (1, -1):
    kure_ekle(bm, chest_h.lerp(chest_t, 0.72) + Vector((sgn * 0.044 * H, -0.026 * H, 0.018 * H)),
              (0.056 * H, 0.042 * H, 0.042 * H))
    kure_ekle(bm, uch_h.lerp(uch_t, 0.55) + Vector((sgn * 0.046 * H, 0.028 * H, 0.018 * H)),
              (0.054 * H, 0.046 * H, 0.046 * H))
    # Kalça yan kasları (glute)
    kure_ekle(bm, hips_h + Vector((sgn * 0.048 * H, 0.030 * H, -0.012 * H)),
              (0.046 * H, 0.044 * H, 0.048 * H))

# Boyun (hafif öne kambur, kaslı)
kapsul(bm, uch_t + Vector((0, 0.01 * H, -0.02 * H)), neck_t + Vector((0, -0.01 * H, 0.01 * H)),
       0.046 * H, 0.038 * H, olcek_xy=(1.05, 0.95))

# Kollar + omuz deltoidi + pazı + önkol + 4 parmaklı pençe eller
for yan, sgn in (("Left", 1), ("Right", -1)):
    sh_h, sh_t = B[yan + "Shoulder"]
    ua_h, ua_t = B[yan + "UpperArm"]
    la_h, la_t = B[yan + "LowerArm"]
    ha_h, ha_t = B[yan + "Hand"]

    kapsul(bm, sh_h, ua_h, 0.050 * H, 0.048 * H)
    # Deltoid omuz kası
    kure_ekle(bm, ua_h + Vector((sgn * 0.010 * H, 0.0, 0.008 * H)), (0.046 * H, 0.044 * H, 0.046 * H))
    # Üst kol (pazı şişkinliği)
    kapsul(bm, ua_h, ua_t, 0.036 * H, 0.029 * H)
    kure_ekle(bm, ua_h.lerp(ua_t, 0.45), (0.034 * H, 0.038 * H, 0.042 * H))
    # Önkol (dirsekte kalın, bilekte ince)
    kapsul(bm, la_h, la_t, 0.032 * H, 0.021 * H)
    kure_ekle(bm, la_h.lerp(la_t, 0.30), (0.034 * H, 0.034 * H, 0.038 * H))

    # Avuç ve 4 kıvrık parmak
    d_el = (ha_t - ha_h).normalized()
    yanal = Vector((0, -1, 0))
    ic = d_el.cross(yanal).normalized() * sgn
    avuc = ha_h + d_el * (0.036 * H)
    kure_ekle(bm, avuc, (0.028 * H, 0.024 * H, 0.032 * H))
    # 3 uzun parmak + 1 başparmak (hafif içe kıvrık pençe duruşu)
    for fi, off_y, boy_f in ((0, -0.020, 0.056), (1, 0.0, 0.064), (2, 0.020, 0.052)):
        f0 = avuc + yanal * (off_y * H) + d_el * (0.018 * H)
        f1 = f0 + d_el * (boy_f * 0.52 * H) + ic * (-0.012 * H)
        f2 = f1 + d_el * (boy_f * 0.48 * H) + ic * (-0.026 * H)
        kapsul(bm, f0, f1, 0.0105 * H, 0.0085 * H, seg=8, adim=3)
        kapsul(bm, f1, f2, 0.0085 * H, 0.006 * H, seg=8, adim=3)
    # Başparmak
    bp0 = avuc + yanal * (-0.026 * H) + ic * (-0.012 * H)
    bp1 = bp0 + d_el * (0.025 * H) + yanal * (-0.018 * H) + ic * (-0.018 * H)
    kapsul(bm, bp0, bp1, 0.011 * H, 0.007 * H, seg=8, adim=3)

# Bacaklar + uyluk kası + diz kapağı + baldır + 3 parmaklı geniş goblin ayağı
for yan, sgn in (("Left", 1), ("Right", -1)):
    ul_h, ul_t = B[yan + "UpperLeg"]
    ll_h, ll_t = B[yan + "LowerLeg"]
    ft_h, ft_t = B[yan + "Foot"]
    to_h, to_t = B[yan + "Toes"]

    # Kalça-uyluk bağlantısı + kuadriseps
    kapsul(bm, hips_h + Vector((sgn * 0.035 * H, 0, -0.02 * H)), ul_h, 0.052 * H, 0.050 * H)
    kapsul(bm, ul_h, ul_t, 0.052 * H, 0.035 * H, olcek_xy=(0.95, 1.12))
    kure_ekle(bm, ul_h.lerp(ul_t, 0.42) + Vector((0, -0.012 * H, 0)), (0.044 * H, 0.052 * H, 0.058 * H))
    # Diz kapağı
    kure_ekle(bm, ul_t + Vector((0, -0.015 * H, 0)), (0.028 * H, 0.026 * H, 0.028 * H))
    # Baldır
    kapsul(bm, ll_h, ll_t, 0.034 * H, 0.022 * H)
    kure_ekle(bm, ll_h.lerp(ll_t, 0.35) + Vector((0, 0.014 * H, 0)), (0.032 * H, 0.038 * H, 0.044 * H))
    # Topuk + taban + 3 açık ayak parmağı
    kapsul(bm, ll_t, Vector((ll_t.x, ll_t.y + 0.022 * H, 0.022 * H)), 0.022 * H, 0.020 * H)
    kapsul(bm, Vector((ll_t.x, ll_t.y + 0.012 * H, 0.022 * H)),
           Vector((ft_t.x, ft_t.y - 0.018 * H, 0.018 * H)), 0.024 * H, 0.026 * H, olcek_xy=(1.25, 0.72))
    for off_x, boy_p in ((-0.024, 0.046), (0.0, 0.055), (0.024, 0.044)):
        p0 = Vector((ft_t.x + off_x * H, ft_t.y - 0.010 * H, 0.016 * H))
        p1 = Vector((ft_t.x + off_x * 1.45 * H, ft_t.y - (0.010 + boy_p) * H, 0.012 * H))
        kapsul(bm, p0, p1, 0.011 * H, 0.007 * H, seg=8, adim=3)

# Kuyruk (kıvrımlı ve sivrilen)
kuyruk_kemik = sorted([k for k in B if k.startswith("Tail")], key=lambda s: int(s[4:]))
if kuyruk_kemik:
    k_pts = [B[kuyruk_kemik[0]][0]] + [B[k][1] for k in kuyruk_kemik]
    # Ara noktalarla pürüzsüzleştir
    ince_pts, ince_rad = [], []
    for i in range(len(k_pts) - 1):
        for j in range(4):
            t = (i + j / 4.0) / (len(k_pts) - 1)
            ince_pts.append(k_pts[i].lerp(k_pts[i + 1], j / 4.0))
            ince_rad.append((0.028 * (1 - 0.82 * t)) * H)
    ince_pts.append(k_pts[-1])
    ince_rad.append(0.005 * H)
    egri_tup(bm, ince_pts, ince_rad, seg=10)

# ---- YONTULMUŞ GREMLİN BAŞI ----
bas_m = head_h.lerp(head_t, 0.44) + Vector((0, -0.032 * H, -0.010 * H))
# Kafatası (iri, hafif yassı, omuzlara gömülü)
kure_ekle(bm, bas_m + Vector((0, 0.012 * H, 0.018 * H)), (0.096 * H, 0.105 * H, 0.092 * H), sub=3)
# Üst yüz / elmacık kemikleri
for sgn in (1, -1):
    # Çıkık elmacık
    kure_ekle(bm, bas_m + Vector((sgn * 0.062 * H, -0.056 * H, -0.014 * H)),
              (0.044 * H, 0.042 * H, 0.032 * H), rot=(0, 0, sgn * 0.35), sub=2)
    # Öfkeli V-biçimli kaş kemeri (göz çukurunun üstüne sarkar)
    kapsul(bm,
           bas_m + Vector((sgn * 0.010 * H, -0.088 * H, 0.016 * H)),
           bas_m + Vector((sgn * 0.072 * H, -0.062 * H, 0.038 * H)),
           0.018 * H, 0.022 * H, seg=10, adim=4)
    # Alt göz kapağı kabartısı
    kapsul(bm,
           bas_m + Vector((sgn * 0.022 * H, -0.082 * H, -0.016 * H)),
           bas_m + Vector((sgn * 0.065 * H, -0.062 * H, -0.004 * H)),
           0.011 * H, 0.012 * H, seg=8, adim=3)

# Yassı, hafif kalkık goblin burnu ve burun kanatları
kapsul(bm, bas_m + Vector((0, -0.082 * H, 0.010 * H)), bas_m + Vector((0, -0.108 * H, -0.008 * H)),
       0.018 * H, 0.022 * H, olcek_xy=(1.25, 0.8))
for sgn in (1, -1):
    kure_ekle(bm, bas_m + Vector((sgn * 0.018 * H, -0.098 * H, -0.014 * H)),
              (0.015 * H, 0.014 * H, 0.013 * H))

# Sırıtan geniş üst dudak / ağız kemeri + açık alt çene (ağız boşluğu arada açık!)
for sgn in (1, -1):
    kapsul(bm,
           bas_m + Vector((0, -0.098 * H, -0.032 * H)),
           bas_m + Vector((sgn * 0.064 * H, -0.054 * H, -0.028 * H)),
           0.017 * H, 0.016 * H, seg=10, adim=4)
    # Alt çene kemeri (aşağı açık hırlayan ağız)
    kapsul(bm,
           bas_m + Vector((0, -0.088 * H, -0.080 * H)),
           bas_m + Vector((sgn * 0.056 * H, -0.032 * H, -0.048 * H)),
           0.019 * H, 0.018 * H, seg=10, adim=4)
kure_ekle(bm, bas_m + Vector((0, -0.086 * H, -0.084 * H)), (0.034 * H, 0.028 * H, 0.022 * H))  # çene ucu

# Yontulmuş dolu kepçe yarasa/goblin kulakları (kapalı arka zar + kalın dış kenar)
for sgn in (1, -1):
    ust_yay, alt_yay, orta_yay, orta2_yay = [], [], [], []
    for i in range(12):
        t = i / 11.0
        x = sgn * (0.078 + 0.165 * t) * H
        y = (0.004 + 0.032 * math.sin(math.pi * t * 0.75) + 0.020 * t) * H
        z_mer = (0.010 + 0.105 * (t ** 1.12)) * H
        gen = (0.058 * math.sin(math.pi * (t * 0.85 + 0.12))) * H * (1.0 - 0.28 * t)
        ust_yay.append(bas_m + Vector((x, y - 0.006 * H, z_mer + gen * 0.72)))
        alt_yay.append(bas_m + Vector((x, y + 0.008 * H, z_mer - gen * 0.65)))
        orta_yay.append(bas_m + Vector((x, y + 0.016 * H * math.sin(math.pi * t), z_mer + gen * 0.22)))
        orta2_yay.append(bas_m + Vector((x, y + 0.016 * H * math.sin(math.pi * t), z_mer - gen * 0.22)))
    egri_tup(bm, ust_yay, [(0.016 - 0.010 * i / 11) * H for i in range(12)], seg=8)
    egri_tup(bm, alt_yay, [(0.015 - 0.009 * i / 11) * H for i in range(12)], seg=8)
    egri_tup(bm, orta_yay, [(0.022 * math.sin(math.pi * (i / 11 * 0.85 + 0.12)) + 0.008) * H for i in range(12)], seg=8)
    egri_tup(bm, orta2_yay, [(0.022 * math.sin(math.pi * (i / 11 * 0.85 + 0.12)) + 0.008) * H for i in range(12)], seg=8)

bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
me_govde = bpy.data.meshes.new("Govde_Ham")
bm.to_mesh(me_govde)
bm.free()
govde = bpy.data.objects.new("Govde", me_govde)
sahne.collection.objects.link(govde)
bpy.context.view_layer.objects.active = govde

# Voxel Remesh ile tüm kas hacimlerini tek parça organik heykele kaynaştır + yumuşat + optimize et
rem = govde.modifiers.new("remesh", "REMESH")
rem.mode = "VOXEL"
rem.voxel_size = 0.0052 * H
rem.adaptivity = 0.002 * H
rem.use_smooth_shade = True

sm = govde.modifiers.new("smooth", "SMOOTH")
sm.factor = 0.70
sm.iterations = 6

dec = govde.modifiers.new("decimate", "DECIMATE")
dec.ratio = 0.14

bpy.ops.object.modifier_apply(modifier="remesh")
bpy.ops.object.modifier_apply(modifier="smooth")
bpy.ops.object.modifier_apply(modifier="decimate")
bpy.ops.object.shade_smooth()

# Göz çukurlarını hafifçe oy (gerçek orbital derinlik!)
for v in govde.data.vertices:
    p = v.co
    for sgn in (1, -1):
        goz_c = bas_m + Vector((sgn * 0.042 * H, -0.086 * H, 0.004 * H))
        d = (p - goz_c).length / (0.034 * H)
        if d < 1.0:
            v.co += Vector((0, 0.018 * H * ((1 - d * d) ** 2), 0))
    # Ağız içini hafifçe geriye oy
    agiz_c = bas_m + Vector((0, -0.088 * H, -0.055 * H))
    dm = Vector(((p.x - agiz_c.x) / (0.058 * H), (p.y - agiz_c.y) / (0.040 * H), (p.z - agiz_c.z) / (0.028 * H))).length
    if dm < 1.0:
        v.co += Vector((0, 0.034 * H * ((1 - dm * dm) ** 2), 0))

# ---- PROSEDÜREL KOYU FANTASTİK DERİ BOYAMA (UV + 1024x1024 boyalı doku!) ----
# Her köşeye oyuk koyulaşması + anatomik renk bölgeleri hesapla, sonra UV dokusuna yaz (Workbench TEXTURE ve glTF'te tam görünür)
bpy.context.view_layer.objects.active = govde
govde.select_set(True)
bpy.ops.object.mode_set(mode="EDIT")
bpy.ops.mesh.select_all(action="SELECT")
bpy.ops.uv.smart_project(angle_limit=math.radians(66), island_margin=0.015)
bpy.ops.object.mode_set(mode="OBJECT")

# Köşe başına komşu ortalamasından yerel tümseklik/oyukluk (curvature AO) hesapla
n_v = len(govde.data.vertices)
V_pos = np.array([tuple(v.co) for v in govde.data.vertices], dtype=np.float32)
V_nrm = np.array([tuple(v.normal) for v in govde.data.vertices], dtype=np.float32)
komsu_top = np.zeros_like(V_pos)
komsu_say = np.zeros(n_v, dtype=np.float32)
for e in govde.data.edges:
    a, b = e.vertices[0], e.vertices[1]
    komsu_top[a] += V_pos[b]
    komsu_top[b] += V_pos[a]
    komsu_say[a] += 1
    komsu_say[b] += 1
ort_komsu = komsu_top / np.maximum(komsu_say[:, None], 1.0)
# pozitif = tümsek/çıkıntı, negatif = oyuk/kıvrım
curv = np.sum((V_pos - ort_komsu) * V_nrm, axis=1) / (0.008 * H)
curv = np.clip(curv, -1.0, 1.0)

# Anatomik renk haritası (sRGB/linear uyumlu koyu zeytin-gri deri, çıkıntılarda açık yeşil-gri, iç kulakta pembe-kahve)
baz = np.array([0.26, 0.29, 0.24], dtype=np.float32)
acik = np.array([0.44, 0.47, 0.40], dtype=np.float32)
oyuk = np.array([0.09, 0.10, 0.09], dtype=np.float32)
kulak_ic = np.array([0.52, 0.28, 0.27], dtype=np.float32)
agiz_ic = np.array([0.24, 0.07, 0.07], dtype=np.float32)

V_col = np.zeros((n_v, 3), dtype=np.float32)
for i in range(n_v):
    p = V_pos[i]
    c = curv[i]
    # Temel deri + tümsek/oyuk gölgesi + yükseklik gradyanı (ayaklara doğru koyulaşır)
    if c >= 0:
        col = baz * (1 - 0.65 * c) + acik * (0.65 * c)
    else:
        col = baz * (1 + 0.78 * c) + oyuk * (-0.78 * c)
    # Ön göğüs/karın hafif daha açık, sırt ve alt bacaklar daha koyu
    on_pay = np.clip((-p[1] / (0.12 * H)) * 0.5 + 0.5, 0.0, 1.0)
    z_pay = np.clip(p[2] / H, 0.0, 1.0)
    col = col * (0.76 + 0.24 * z_pay + 0.16 * on_pay)
    # İç kulak pembe-kahve tonu (kulakların ön yüzeyi, y < bas_m.y + 0.035H ve |x| > 0.085H)
    if abs(p[0]) > 0.082 * H and p[2] > bas_m.z - 0.02 * H and V_nrm[i][1] < -0.25:
        w_k = np.clip((abs(p[0]) - 0.082 * H) / (0.04 * H), 0.0, 1.0) * np.clip(-V_nrm[i][1], 0.0, 1.0)
        col = col * (1 - 0.72 * w_k) + kulak_ic * (0.72 * w_k)
    # Göz çukuru etrafı koyu gölge
    for sgn in (1, -1):
        d_g = np.linalg.norm(p - np.array([sgn * 0.042 * H, bas_m.y - 0.082 * H, bas_m.z + 0.004 * H])) / (0.042 * H)
        if d_g < 1.0:
            col *= (0.45 + 0.55 * d_g)
    # Ağız içi koyu kırmızı
    d_m = np.linalg.norm((p - np.array([0.0, bas_m.y - 0.072 * H, bas_m.z - 0.055 * H])) / np.array([0.055 * H, 0.045 * H, 0.028 * H]))
    if d_m < 1.0:
        w_m = (1 - d_m) ** 1.5
        col = col * (1 - 0.85 * w_m) + agiz_ic * (0.85 * w_m)
    V_col[i] = np.clip(col, 0.02, 0.95)

# UV üzerine 512x512 boyalı doku rasterize et (hızlı numpy tarama + kenar doldurma)
TEX = 512
img_rgb = np.zeros((TEX, TEX, 3), dtype=np.float32)
img_mask = np.zeros((TEX, TEX), dtype=bool)
uv_layer = govde.data.uv_layers.active.data
govde.data.calc_loop_triangles()

for tri in govde.data.loop_triangles:
    l0, l1, l2 = tri.loops
    v0, v1, v2 = tri.vertices
    u0, u1, u2 = uv_layer[l0].uv, uv_layer[l1].uv, uv_layer[l2].uv
    x0, y0 = u0.x * (TEX - 1), u0.y * (TEX - 1)
    x1, y1 = u1.x * (TEX - 1), u1.y * (TEX - 1)
    x2, y2 = u2.x * (TEX - 1), u2.y * (TEX - 1)
    minx = max(0, int(math.floor(min(x0, x1, x2))))
    maxx = min(TEX - 1, int(math.ceil(max(x0, x1, x2))))
    miny = max(0, int(math.floor(min(y0, y1, y2))))
    maxy = min(TEX - 1, int(math.ceil(max(y0, y1, y2))))
    if maxx < minx or maxy < miny:
        continue
    denom = (y1 - y2) * (x0 - x2) + (x2 - x1) * (y0 - y2)
    if abs(denom) < 1e-6:
        continue
    xs = np.arange(minx, maxx + 1, dtype=np.float32)[None, :]
    ys = np.arange(miny, maxy + 1, dtype=np.float32)[:, None]
    w0 = ((y1 - y2) * (xs - x2) + (x2 - x1) * (ys - y2)) / denom
    w1 = ((y2 - y0) * (xs - x2) + (x0 - x2) * (ys - y2)) / denom
    w2 = 1.0 - w0 - w1
    inside = (w0 >= -0.02) & (w1 >= -0.02) & (w2 >= -0.02)
    if not inside.any():
        continue
    c0, c1, c2 = V_col[v0], V_col[v1], V_col[v2]
    col_patch = (w0[..., None] * c0 + w1[..., None] * c1 + w2[..., None] * c2)
    sub_rgb = img_rgb[miny:maxy + 1, minx:maxx + 1]
    sub_m = img_mask[miny:maxy + 1, minx:maxx + 1]
    sub_rgb[inside] = col_patch[inside]
    sub_m[inside] = True

# UV ada sınırlarında siyah dikiş kalmaması için 3 piksel kenar yayma (dilation)
for _ in range(3):
    bos = ~img_mask
    for dy, dx in ((-1, 0), (1, 0), (0, -1), (0, 1)):
        kay_m = np.roll(np.roll(img_mask, dy, axis=0), dx, axis=1)
        kay_c = np.roll(np.roll(img_rgb, dy, axis=0), dx, axis=1)
        doldur = bos & kay_m
        img_rgb[doldur] = kay_c[doldur]
        img_mask[doldur] = True
        bos = ~img_mask
img_rgb[~img_mask] = baz

b_img = bpy.data.images.new("Gremlin_Deri_Tex", width=TEX, height=TEX, alpha=False)
rgba = np.ones((TEX, TEX, 4), dtype=np.float32)
rgba[..., :3] = np.clip(img_rgb, 0.0, 1.0)
b_img.pixels.foreach_set(rgba.ravel())
b_img.pack()

m_deri = malzeme("Gremlin_Deri", (0.16, 0.18, 0.15), puruz=0.62, img=b_img)
govde.data.materials.append(m_deri)

# ==============================================================================
# 2. AYRI KRİSTAL NETLİKTE DETAY PARÇALARI (göz, diş, pençe, deri bileklik, peştamal)
# ==============================================================================
parcalar = [govde]


def parca_ekle(ad, bm_p, mat):
    bmesh.ops.recalc_face_normals(bm_p, faces=bm_p.faces)
    me = bpy.data.meshes.new(ad)
    bm_p.to_mesh(me)
    bm_p.free()
    o = bpy.data.objects.new(ad, me)
    sahne.collection.objects.link(o)
    o.data.materials.append(mat)
    for p in me.polygons:
        p.use_smooth = True
    parcalar.append(o)
    return o


m_goz = malzeme("Goz_Kehribar", (0.95, 0.72, 0.14), puruz=0.18, isima=1.6)
m_gozbebek = malzeme("Goz_Bebegi", (0.04, 0.03, 0.02), puruz=0.12)
m_dis = malzeme("Dis_Pence", (0.76, 0.70, 0.56), puruz=0.38)
m_dil = malzeme("Dil", (0.34, 0.10, 0.11), puruz=0.45)
m_sargi = malzeme("Deri_Sargi", (0.28, 0.12, 0.07), puruz=0.72)
m_bez = malzeme("Pestamal", (0.16, 0.12, 0.09), puruz=0.82)

# Parlak kehribar gözler + dikey yırtıcı göz bebeği
bm_g, bm_gb = bmesh.new(), bmesh.new()
for sgn in (1, -1):
    gc = bas_m + Vector((sgn * 0.040 * H, -0.075 * H, 0.005 * H))
    kure_ekle(bm_g, gc, (0.019 * H, 0.018 * H, 0.018 * H), sub=2)
    kure_ekle(bm_gb, gc + Vector((sgn * 0.002 * H, -0.015 * H, 0.0)), (0.0045 * H, 0.006 * H, 0.013 * H), sub=1)
parca_ekle("Gozler", bm_g, m_goz)
parca_ekle("GozBebek", bm_gb, m_gozbebek)

# Sırıtan keskin üst ve alt dişler + dil
bm_d = bmesh.new()
for sgn in (1, -1):
    # Üst keskin köpek dişi + 2 yan kesici
    for tx, ty, tz, r, boy in ((0.030, -0.082, -0.036, 0.0055, 0.022),
                               (0.014, -0.090, -0.035, 0.0045, 0.014),
                               (0.044, -0.068, -0.034, 0.0045, 0.015)):
        bmesh.ops.create_cone(
            bm_d, cap_ends=True, segments=8, radius1=r * H, radius2=0.0008 * H, depth=boy * H,
            matrix=Matrix.Translation(bas_m + Vector((sgn * tx * H, ty * H, tz * H - boy * H * 0.35)))
            @ Matrix.Rotation(math.pi, 4, "X")
        )
    # Alt keskin dişler
    for tx, ty, tz, r, boy in ((0.024, -0.078, -0.072, 0.0050, 0.019),
                               (0.010, -0.084, -0.073, 0.0042, 0.013)):
        bmesh.ops.create_cone(
            bm_d, cap_ends=True, segments=8, radius1=r * H, radius2=0.0008 * H, depth=boy * H,
            matrix=Matrix.Translation(bas_m + Vector((sgn * tx * H, ty * H, tz * H + boy * H * 0.35)))
        )

# El ve ayak pençeleri
for yan, sgn in (("Left", 1), ("Right", -1)):
    ha_h, ha_t = B[yan + "Hand"]
    d_el = (ha_t - ha_h).normalized()
    yanal = Vector((0, -1, 0))
    ic = d_el.cross(yanal).normalized() * sgn
    avuc = ha_h + d_el * (0.036 * H)
    for off_y, boy_f in ((-0.020, 0.056), (0.0, 0.064), (0.020, 0.052)):
        f2 = avuc + yanal * (off_y * H) + d_el * ((0.018 + boy_f) * H) + ic * (-0.038 * H)
        dir_p = (d_el * 0.7 - ic * 0.7).normalized()
        bmesh.ops.create_cone(
            bm_d, cap_ends=True, segments=7, radius1=0.0055 * H, radius2=0.0008 * H, depth=0.028 * H,
            matrix=Matrix.Translation(f2 + dir_p * 0.012 * H) @ dir_p.to_track_quat("Z", "Y").to_matrix().to_4x4()
        )
    ft_h, ft_t = B[yan + "Foot"]
    for off_x, boy_p in ((-0.024, 0.046), (0.0, 0.055), (0.024, 0.044)):
        p1 = Vector((ft_t.x + off_x * 1.45 * H, ft_t.y - (0.010 + boy_p) * H, 0.012 * H))
        dir_p = Vector((off_x * 0.4, -1.0, -0.25)).normalized()
        bmesh.ops.create_cone(
            bm_d, cap_ends=True, segments=7, radius1=0.006 * H, radius2=0.001 * H, depth=0.024 * H,
            matrix=Matrix.Translation(p1 + dir_p * 0.010 * H) @ dir_p.to_track_quat("Z", "Y").to_matrix().to_4x4()
        )
parca_ekle("Dis_Pence", bm_d, m_dis)

# Dil
bm_dl = bmesh.new()
kure_ekle(bm_dl, bas_m + Vector((0, -0.066 * H, -0.064 * H)), (0.026 * H, 0.028 * H, 0.012 * H), sub=2)
parca_ekle("Dil", bm_dl, m_dil)

# İki önkolda sıkı sarmal deri bileklikler (önkola yapışık yassı şerit)
bm_s = bmesh.new()
for yan in ("Left", "Right"):
    la_h, la_t = B[yan + "LowerArm"]
    v_k = la_t - la_h
    d_k = v_k.normalized()
    ref = Vector((0, 0, 1)) if abs(d_k.z) < 0.9 else Vector((1, 0, 0))
    u = d_k.cross(ref).normalized()
    w = d_k.cross(u).normalized()
    pts = []
    for i in range(72):
        t = i / 71.0
        pos = la_h.lerp(la_t, 0.30 + 0.62 * t)
        a = t * 5.5 * 2 * math.pi
        r = (0.029 - 0.008 * t) * H
        pts.append(pos + u * (r * math.cos(a)) + w * (r * math.sin(a)))
    egri_tup(bm_s, pts, [(0.0085 * H, 0.0038 * H)] * len(pts), seg=6)
parca_ekle("Deri_Bileklik", bm_s, m_sargi)

# Bel kuşağı ve tek parça yırtık üçgen peştamal (gerçek kıvrımlı kumaş levha!)
bm_b = bmesh.new()
kemer_pts = []
for i in range(25):
    a = 2 * math.pi * i / 24.0
    kemer_pts.append(hips_t + Vector((0.082 * H * math.cos(a), 0.064 * H * math.sin(a), -0.024 * H)))
egri_tup(bm_b, kemer_pts, [(0.009 * H, 0.012 * H)] * len(kemer_pts), seg=6)
for y_isaret in (-1, 1):
    # 7 sütunlu kıvrımlı, alt kenarı sivri yırtık peştamal örtüsü (ön ve arka)
    satir_say, sutun_say = 6, 7
    izgara = []
    yirtik = [0.62, 0.82, 0.72, 1.00, 0.78, 0.90, 0.60]
    for r in range(satir_say):
        tr = r / (satir_say - 1)
        satir = []
        for c in range(sutun_say):
            tc = (c / (sutun_say - 1)) * 2.0 - 1.0  # -1..+1
            ang = tc * 0.72
            uz = 0.165 * H * yirtik[c]
            rad_x = (0.080 - 0.014 * tr) * H
            rad_y = (0.068 + 0.022 * tr) * H
            x = rad_x * math.sin(ang)
            y = y_isaret * (rad_y * math.cos(ang) + 0.006 * H * math.sin(tc * math.pi * 2) * tr)
            z = hips_t.z - 0.024 * H - uz * tr
            satir.append(bm_b.verts.new((x, y, z)))
        izgara.append(satir)
    for r in range(satir_say - 1):
        for c in range(sutun_say - 1):
            bm_b.faces.new((izgara[r][c], izgara[r][c + 1], izgara[r + 1][c + 1], izgara[r + 1][c]))
bmesh.ops.solidify(bm_b, geom=bm_b.faces[:], thickness=0.006 * H)
parca_ekle("Pestamal", bm_b, m_bez)

# Hepsini tek objede birleştir ve GLB kaydet
bpy.ops.object.select_all(action="DESELECT")
for o in parcalar:
    o.select_set(True)
bpy.context.view_layer.objects.active = govde
bpy.ops.object.join()
model_v2 = bpy.context.active_object
model_v2.name = "Gremlin_Kod_v2"
ucg = sum(len(p.vertices) - 2 for p in model_v2.data.polygons)
print("GREMLIN_V2 UCGEN:", ucg)
bpy.ops.export_scene.gltf(filepath=CIKTI, use_selection=True)
print("YAZILDI", CIKTI)

# ==============================================================================
# 3'LÜ KARŞILAŞTIRMA RENDER: Sol = Eski Claude Skin+Koni, Orta = Yeni bmesh v2, Sağ = TRELLIS
# ==============================================================================
eski_glb = "/Users/isakocan/.gemini/antigravity/brain/dab6ddf5-047c-4d3e-8cd1-c735c40cde4e/scratch/gremlin_claude_eski.glb"


def iceri_hizala(yol, x_hedef):
    onceki = set(bpy.data.objects)
    bpy.ops.import_scene.gltf(filepath=yol)
    m = [o for o in bpy.data.objects if o not in onceki and o.type == "MESH"][0]
    for o in [o for o in bpy.data.objects if o not in onceki and o is not m]:
        mw = m.matrix_world.copy()
        if m.parent is o:
            m.parent = None
            m.matrix_world = mw
        bpy.data.objects.remove(o)
    bpy.context.view_layer.update()
    V = np.array([tuple(m.matrix_world @ v.co) for v in m.data.vertices])
    olc = H / max(V[:, 2].max() - V[:, 2].min(), 1e-4)
    m.scale = m.scale * olc
    bpy.context.view_layer.update()
    V = np.array([tuple(m.matrix_world @ v.co) for v in m.data.vertices])
    m.location += Vector((x_hedef - (V[:, 0].min() + V[:, 0].max()) / 2, -V[:, 1].mean(), -V[:, 2].min()))
    return m


# Ortaya bizim v2
V2 = np.array([tuple(model_v2.matrix_world @ v.co) for v in model_v2.data.vertices])
model_v2.location += Vector((-(V2[:, 0].min() + V2[:, 0].max()) / 2, -V2[:, 1].mean(), -V2[:, 2].min()))
# Sağa TRELLIS
iceri_hizala(TRELLIS, 0.88 * H)
# Sola Claude'un eski Skin+koni modeli (varsa)
if os.path.exists(eski_glb):
    iceri_hizala(eski_glb, -0.88 * H)

kam = bpy.data.objects.new("kam", bpy.data.cameras.new("kam"))
sahne.collection.objects.link(kam)
kam.data.type = "ORTHO"
kam.data.ortho_scale = 3.05 * H
a = math.radians(24)
kam.location = (3.6 * math.sin(a), -3.6 * math.cos(a), 0.56 * H + 0.34)
kam.rotation_euler = (math.radians(84), 0, a)
sahne.camera = kam
bpy.ops.mesh.primitive_plane_add(size=8, location=(0, 0, 0))
d = bpy.data.worlds.new("fon")
d.color = (0.55, 0.55, 0.58)
sahne.world = d
sahne.render.engine = "BLENDER_WORKBENCH"
sahne.display.shading.light = "STUDIO"
sahne.display.shading.color_type = "TEXTURE"
sahne.render.resolution_x, sahne.render.resolution_y = 1350, 620
sahne.render.filepath = RESIM
bpy.ops.render.render(write_still=True)
print("KARSILASTIRMA_3LU", RESIM)
