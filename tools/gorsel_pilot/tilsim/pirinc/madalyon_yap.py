"""Stillhouse Tılsım madalyonu: şirket armalı (sinyal kulesi), koyu mineli eskimiş pirinç rozet.

Kullanım:  blender -b -P tools/gorsel_pilot/tilsim/pirinc/madalyon_yap.py
Çıktı:     unity/.../Esyalar/tilsim_madalyon.glb          (tek ağ, önden izdüşüm UV)
           unity/.../Esyalar/tilsim_madalyon_albedo.png   (stüdyo ışığında önden görünüş, alfa = siluet)
           unity/.../Esyalar/tilsim_madalyon_isima.png    (R: mercek, G: iç dalga, B: orta dalga, A: dış dalga ışığı)
Işıma dokusu her parçanın kendi ışığını ve metale düşen yansımasını taşır. Oyun bu dört kanalı ayrı ayrı açıp kısar.
"""
import math, os, sys
import bpy, bmesh
import numpy as np
from mathutils import Vector

KOK = os.path.abspath(os.path.join(os.path.dirname(__file__), "..", "..", "..", ".."))
CIKTI = os.path.join(KOK, "unity", "Assets", "_Project", "Art", "Modeller", "Esyalar", "tilsim_madalyon")
GECICI = os.environ.get("TILSIM_GECICI", os.path.join(os.path.dirname(__file__), "..", "cikti"))
BOY = 0.206                 # doku karesinin kapladığı alan (m)
MERKEZ_Y = 0.0185           # disk merkezinin üstündeki kadraj merkezi (halka ve zincir sığsın)
MERCEK = (0.0, 0.0020)
PX = 512

bpy.ops.wm.read_factory_settings(use_empty=True)
sahne = bpy.context.scene


def malzeme(ad, renk, metal, puruz, isima=None, pas=0.0):
    m = bpy.data.materials.new(ad)
    m.use_nodes = True
    n, l = m.node_tree.nodes, m.node_tree.links
    b = n["Principled BSDF"]
    b.inputs["Base Color"].default_value = (*renk, 1)
    b.inputs["Metallic"].default_value = metal
    b.inputs["Roughness"].default_value = puruz
    if pas > 0:
        # Oyuklarda koyu patina, kenarlarda parlatılmış metal, yüzeyde hafif leke
        ao = n.new("ShaderNodeAmbientOcclusion"); ao.inputs["Distance"].default_value = 0.006; ao.samples = 16
        rampa = n.new("ShaderNodeValToRGB"); rampa.color_ramp.elements[0].position = 0.45; rampa.color_ramp.elements[1].position = 0.98
        gur = n.new("ShaderNodeTexNoise"); gur.inputs["Scale"].default_value = 95; gur.inputs["Detail"].default_value = 6
        kor = n.new("ShaderNodeTexCoord")
        carp = n.new("ShaderNodeMath"); carp.operation = "MULTIPLY_ADD"; carp.inputs[1].default_value = 1.9; carp.inputs[2].default_value = -1.08
        top = n.new("ShaderNodeMath"); top.operation = "ADD"; top.use_clamp = True
        kar = n.new("ShaderNodeMix"); kar.data_type = "RGBA"
        kar.inputs[6].default_value = (0.070, 0.048, 0.026, 1); kar.inputs[7].default_value = (*renk, 1)
        l.new(kor.outputs["Object"], gur.inputs["Vector"])
        l.new(ao.outputs["AO"], rampa.inputs["Fac"])
        l.new(gur.outputs["Fac"], carp.inputs[0])
        l.new(rampa.outputs["Color"], top.inputs[0]); l.new(carp.outputs[0], top.inputs[1])
        l.new(top.outputs[0], kar.inputs[0]); l.new(kar.outputs[2], b.inputs["Base Color"])
        pr = n.new("ShaderNodeMath"); pr.operation = "MULTIPLY_ADD"; pr.inputs[1].default_value = -0.22; pr.inputs[2].default_value = puruz + 0.20
        l.new(top.outputs[0], pr.inputs[0]); l.new(pr.outputs[0], b.inputs["Roughness"])
    if isima:
        b.inputs["Emission Color"].default_value = (*isima, 1)
        b.inputs["Emission Strength"].default_value = 0
    return m


PIRINC = malzeme("Pirinc", (0.56, 0.335, 0.115), 1.0, 0.34, pas=1)
MINE = malzeme("Mine", (0.006, 0.011, 0.014), 0.0, 0.42)
CAM = {a: malzeme(a, (0.30, 0.13, 0.03), 0.0, 0.12, isima=(1, 1, 1)) for a in ("Mercek", "Dalga1", "Dalga2", "Dalga3")}


def nesne(ad, bm, mat, yumusak=True):
    me = bpy.data.meshes.new(ad)
    bm.normal_update(); bm.to_mesh(me); bm.free()
    o = bpy.data.objects.new(ad, me)
    sahne.collection.objects.link(o)
    me.materials.append(mat)
    for p in me.polygons: p.use_smooth = yumusak
    return o


def torna(ad, profil, mat, n=72, merkez=(0, 0)):
    bm = bmesh.new()
    hal = []
    for r, z in profil:
        hal.append([bm.verts.new((merkez[0] + r * math.cos(a), merkez[1] + r * math.sin(a), z)) for a in (2 * math.pi * i / n for i in range(n))] if r > 1e-6 else [bm.verts.new((*merkez, z))])
    for a, b in zip(hal, hal[1:]):
        for i in range(n):
            j = (i + 1) % n
            if len(a) == 1: bm.faces.new((a[0], b[i], b[j]))
            elif len(b) == 1: bm.faces.new((a[i], a[j], b[0]))
            else: bm.faces.new((a[i], a[j], b[j], b[i]))
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
    return nesne(ad, bm, mat)


def prizma(ad, nokta, z0, z1, mat, pah=0.0007):
    bm = bmesh.new()
    alt = [bm.verts.new((x, y, z0)) for x, y in nokta]; ust = [bm.verts.new((x, y, z1)) for x, y in nokta]
    bm.faces.new(ust)
    for i in range(len(nokta)):
        j = (i + 1) % len(nokta); bm.faces.new((alt[i], alt[j], ust[j], ust[i]))
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
    o = nesne(ad, bm, mat, False)
    b = o.modifiers.new("pah", "BEVEL"); b.width = pah; b.segments = 2; b.limit_method = "ANGLE"
    return o


def cubuk(ad, a, b, en, z0, z1, mat):
    a, b = Vector(a), Vector(b); d = (b - a).normalized(); s = Vector((-d.y, d.x)) * en / 2
    return prizma(ad, [a - s, b - s, b + s, a + s], z0, z1, mat)


def yay(ad, merkez, r, a0, a1, kal, z, mat, n=20):
    """Yuvarlak kesitli, iki ucu kapalı yay (cam dalga)."""
    k = 10; bm = bmesh.new(); hal = []
    for i in range(n + 1):
        t = i / n; a = math.radians(a0 + (a1 - a0) * t)
        uc = min(1.0, math.sqrt(max(0.0, 1 - (1 - min(t, 1 - t) / 0.06) ** 2)) if min(t, 1 - t) < 0.06 else 1.0)
        kk = kal * max(uc, 0.12)
        hal.append([bm.verts.new((merkez[0] + (r + kk * math.cos(f)) * math.cos(a), merkez[1] + (r + kk * math.cos(f)) * math.sin(a), z + kk * 0.75 * math.sin(f))) for f in (2 * math.pi * j / k for j in range(k))])
    for a, b in zip(hal, hal[1:]):
        for j in range(k): bm.faces.new((a[j], a[(j + 1) % k], b[(j + 1) % k], b[j]))
    bm.faces.new(hal[0]); bm.faces.new(hal[-1])
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
    return nesne(ad, bm, mat)


def simit(ad, merkez, R, r, mat, yon="z", uzat=0.0, n=28, k=10):
    bm = bmesh.new(); hal = []
    for i in range(n):
        a = 2 * math.pi * i / n; h = []
        for j in range(k):
            f = 2 * math.pi * j / k; q = R + r * math.cos(f)
            x, y, z = q * math.cos(a), q * math.sin(a), r * math.sin(f)
            y += uzat if math.sin(a) > 0 else -uzat
            if yon == "x": x, z = z, x
            h.append(bm.verts.new((merkez[0] + x, merkez[1] + y, merkez[2] + z)))
        hal.append(h)
    for i in range(n):
        a, b = hal[i], hal[(i + 1) % n]
        for j in range(k): bm.faces.new((a[j], a[(j + 1) % k], b[(j + 1) % k], b[j]))
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
    return nesne(ad, bm, mat)


# --- gövde: kalın kenarlı pirinç disk, çukurunda koyu mine
torna("Disk", [(0, 0.0005), (0.074, 0.0005), (0.0775, 0.003), (0.0790, 0.0060), (0.0782, 0.0098), (0.0755, 0.0120), (0.0715, 0.0124),
               (0.0690, 0.0112), (0.0683, 0.0096), (0.0668, 0.0094), (0.0662, 0.0102), (0.0640, 0.0102), (0.0632, 0.0090), (0.0630, 0.0060)], PIRINC, 96)
torna("MineYuzey", [(0, 0.0078), (0.03, 0.0076), (0.05, 0.0071), (0.0634, 0.0064)], MINE, 64)

# --- arma (şirket posterindeki sinyal kulesi): ayaklar, anten ve ortada dikey gözbebekli cam mercek
z0, z1 = 0.0055, 0.0114
mx, my = MERCEK
for y in (-1, 1):
    cubuk(f"Bacak{y}", (y * 0.0265, my - 0.0600), (y * 0.0075, my - 0.0125), 0.0056, z0, z1, PIRINC)
    cubuk(f"Capraz{y}", (y * 0.0215, my - 0.0475), (-y * 0.0125, my - 0.0260), 0.0026, z0, z1 - 0.0016, PIRINC)
cubuk("KirisUst", (-0.0120, my - 0.0245), (0.0120, my - 0.0245), 0.0036, z0, z1 - 0.0008, PIRINC)
cubuk("KirisAlt", (-0.0215, my - 0.0480), (0.0215, my - 0.0480), 0.0036, z0, z1 - 0.0008, PIRINC)
cubuk("Direk", (0, my + 0.012), (0, my + 0.0560), 0.0036, z0, z1, PIRINC)
for i, en in enumerate((0.0165, 0.0125, 0.0085)):
    cubuk(f"Anten{i}", (-en / 2, my + 0.0300 + i * 0.0080), (en / 2, my + 0.0300 + i * 0.0080), 0.0026, z0, z1 - 0.0006, PIRINC)
torna("Yuva", [(0.0182, 0.0055), (0.0182, 0.0120), (0.0170, 0.0138), (0.0150, 0.0142), (0.0132, 0.0128), (0.0130, 0.0085)], PIRINC, 64, MERCEK)
torna("Mercek", [(0.0132, 0.0090), (0.0122, 0.0122), (0.0094, 0.0148), (0.0052, 0.0162), (0, 0.0166)], CAM["Mercek"], 48, MERCEK)
prizma("Gozbebegi", [(mx + 0.0024 * math.cos(t) * abs(math.cos(t)) ** 0.4, my + 0.0100 * math.sin(t)) for t in (2 * math.pi * i / 28 for i in range(28))], 0.0140, 0.0170, MINE, 0.0003)
# --- kırık cam halkalar: içten dışa üç düzey, kule ayakları ve antenle bölünür
for i, (r, kal) in enumerate(((0.0255, 0.0027), (0.0365, 0.0028), (0.0475, 0.0029)), 1):
    for ad, a0, a1 in (("ust", 6 + i, 66 - 2 * i), ("alt", -42 - 2 * i, -6 - i)):
        yay(f"Dalga{i}_{ad}_sag", MERCEK, r, a0, a1, kal, 0.0080, CAM[f"Dalga{i}"])
        yay(f"Dalga{i}_{ad}_sol", MERCEK, r, 180 - a1, 180 - a0, kal, 0.0080, CAM[f"Dalga{i}"])
# --- çerçevede beş perçin: beş enerji
for i in range(5):
    t = math.radians(90 + 72 * i + 36)
    torna(f"Percin{i}", [(0.0030, 0.0100), (0.0028, 0.0134), (0.0016, 0.0144), (0, 0.0147)], PIRINC, 16, (0.0735 * math.cos(t), 0.0735 * math.sin(t)))
# --- askı kulağı, halka ve zincir
prizma("Kulak", [(-0.010, 0.0745), (0.010, 0.0745), (0.0062, 0.0880), (-0.0062, 0.0880)], 0.0025, 0.0095, PIRINC, 0.0016)
simit("Halka", (0, 0.0925, 0.006), 0.0088, 0.0022, PIRINC)
simit("Zincir1", (0, 0.1075, 0.006), 0.0046, 0.0017, PIRINC, "x", 0.0030)
simit("Zincir2", (0, 0.1205, 0.006), 0.0046, 0.0017, PIRINC, "z", 0.0030)

# --- önden görünüş: ışık ve kamera
bpy.context.view_layer.update()
kam = bpy.data.objects.new("Kam", bpy.data.cameras.new("Kam")); sahne.collection.objects.link(kam)
kam.data.type = "ORTHO"; kam.data.ortho_scale = BOY; kam.location = (0, MERKEZ_Y, 0.5); sahne.camera = kam
isiklar = []
for yer, boy, guc, renk in (((-0.35, 0.40, 0.45), 0.35, 5.5, (1, 0.93, 0.82)), ((0.45, 0.10, 0.30), 0.18, 1.3, (0.75, 0.88, 1)), ((0.0, -0.45, 0.25), 0.40, 1.1, (1, 0.85, 0.65)), ((0.02, 0.30, 0.85), 0.35, 1.2, (1, 0.97, 0.92))):
    d = bpy.data.lights.new("alan", "AREA"); d.size = boy; d.energy = guc; d.color = renk
    o = bpy.data.objects.new("alan", d); sahne.collection.objects.link(o); o.location = yer
    o.rotation_euler = (Vector((0, 0, 0)) - Vector(yer)).to_track_quat("-Z", "Y").to_euler(); isiklar.append(o)
w = bpy.data.worlds.new("w"); sahne.world = w; w.use_nodes = True
w.node_tree.nodes["Background"].inputs[0].default_value = (0.10, 0.11, 0.12, 1)
r = sahne.render; r.engine = "CYCLES"; r.resolution_x = r.resolution_y = PX; r.film_transparent = True
r.image_settings.file_format = "OPEN_EXR"; r.image_settings.color_mode = "RGBA"; r.image_settings.color_depth = "32"
sahne.cycles.samples = 160; sahne.cycles.use_denoising = True
try:
    pr = bpy.context.preferences.addons["cycles"].preferences
    pr.compute_device_type = "OPTIX"; pr.get_devices()
    for d in pr.devices: d.use = True
    sahne.cycles.device = "GPU"
except Exception as e: print("GPU yok", e)


def cek(ad):
    r.filepath = os.path.join(GECICI, ad + ".exr"); bpy.ops.render.render(write_still=True)
    im = bpy.data.images.load(r.filepath, check_existing=False); im.colorspace_settings.name = "Non-Color"
    a = np.array(im.pixels[:], np.float32).reshape(PX, PX, 4); bpy.data.images.remove(im); os.remove(r.filepath)
    return a


os.makedirs(GECICI, exist_ok=True)
studyo = cek("studyo")
for o in isiklar: o.hide_render = True
w.node_tree.nodes["Background"].inputs[1].default_value = 0
kanal = []
for ad in ("Mercek", "Dalga1", "Dalga2", "Dalga3"):
    for k, m in CAM.items(): m.node_tree.nodes["Principled BSDF"].inputs["Emission Strength"].default_value = 1.0 if k == ad else 0.0
    a = cek(ad); kanal.append(a[..., :3].max(-1))

srgb = lambda x: np.where(x <= 0.0031308, 12.92 * x, 1.055 * np.clip(x, 1e-6, None) ** (1 / 2.4) - 0.055)


def yaz(yol, a):
    im = bpy.data.images.new("y", PX, PX, alpha=True, float_buffer=False); im.alpha_mode = "CHANNEL_PACKED"
    im.colorspace_settings.name = "Non-Color"
    im.pixels.foreach_set(np.clip(a, 0, 1).astype(np.float32).ravel()); im.filepath_raw = yol; im.file_format = "PNG"; im.save(); bpy.data.images.remove(im)


renk = studyo[..., :3] / np.maximum(studyo[..., 3:], 1e-3)
renk = renk / (1 + 0.18 * renk) * 1.05                       # parlak yansımaları yumuşat
# Kenarın dışını komşu renkle doldur: küçültülünce siyah çerçeve oluşmasın
dolu = studyo[..., 3] > 0.6
renk[~dolu] = 0
for _ in range(14):
    top, say = np.zeros_like(renk), np.zeros(dolu.shape, np.float32)
    for dy, dx in ((0, 1), (0, -1), (1, 0), (-1, 0)):
        k = np.roll(dolu, (dy, dx), (0, 1)); top += np.roll(renk, (dy, dx), (0, 1)) * k[..., None]; say += k
    yeni = ~dolu & (say > 0); renk[yeni] = top[yeni] / say[yeni][:, None]; dolu |= yeni
yaz(CIKTI + "_albedo.png", np.dstack([srgb(renk), studyo[..., 3]]))
# Karekök ile saklanır: metale düşen zayıf yansımalar 8 bitte kaybolmaz (shader karesini alır)
yaz(CIKTI + "_isima.png", np.sqrt(np.clip(np.dstack(kanal), 0, 1)))

# --- GLB: tek ağ, önden izdüşüm UV, ön yüz +Z
for o in list(isiklar) + [kam]: bpy.data.objects.remove(o)
parcalar = [o for o in sahne.objects if o.type == "MESH"]
bpy.ops.object.select_all(action="DESELECT")
for o in parcalar: o.select_set(True)
bpy.context.view_layer.objects.active = parcalar[0]
bpy.ops.object.convert(target="MESH"); bpy.ops.object.join()
o = bpy.context.active_object; o.name = o.data.name = "Tilsim_Madalyon"
o.data.materials.clear(); m = bpy.data.materials.new("Tilsim_Madalyon"); o.data.materials.append(m)
for p in o.data.polygons: p.material_index = 0
uv = o.data.uv_layers.new(name="UVMap") if not o.data.uv_layers else o.data.uv_layers[0]
for l in o.data.loops:
    v = o.data.vertices[l.vertex_index].co
    uv.data[l.index].uv = (v.x / BOY + 0.5, (v.y - MERKEZ_Y) / BOY + 0.5)
print("UCGEN", sum(len(p.vertices) - 2 for p in o.data.polygons))
bpy.ops.export_scene.gltf(filepath=CIKTI + ".glb", export_format="GLB", use_selection=True, export_yup=False, export_materials="EXPORT", export_animations=False)
print("BITTI")
