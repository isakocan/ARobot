# İplik makarasını (yumak) kodla kurar: TRELLIS bu çizimde levha üretti.
# blender -b -P kodla_makara.py -- <cikti.glb> [onizleme.png]
# Boy 1 birim, Z yukarı, taban z=0'da. Renkler resimler/esya_v2/alfa/yumak.png çiziminden.
import bpy, bmesh, sys, os, math, random
from mathutils import Vector

arg = sys.argv[sys.argv.index("--") + 1:]
CIKTI = os.path.abspath(arg[0])
RESIM = os.path.abspath(arg[1]) if len(arg) > 1 else None
random.seed(3)

bpy.ops.wm.read_factory_settings(use_empty=True)
MALZ = {}


def malz(ad, renk, puruz=0.7):
    if ad not in MALZ:
        m = bpy.data.materials.new(ad)
        m.diffuse_color = (*renk, 1)
        m.use_nodes = True
        bsdf = m.node_tree.nodes["Principled BSDF"]
        bsdf.inputs["Base Color"].default_value = (*renk, 1)
        bsdf.inputs["Roughness"].default_value = puruz
        MALZ[ad] = m
    return MALZ[ad]


def ata(o, m):
    o.data.materials.clear()
    o.data.materials.append(m)


AHSAP = malz("ahsap", (0.50, 0.36, 0.20))
AHSAP_KOYU = malz("ahsap_koyu", (0.22, 0.14, 0.08))
IP = malz("ip", (0.55, 0.16, 0.14), 0.85)
IP_ACIK = malz("ip_acik", (0.72, 0.28, 0.24), 0.85)
parcalar = []

# Ahşap diskler: yuvarlatılmış kenar, ortada delik, kenarda birkaç çentik
R_DISK, KALIN, R_GOVDE = 0.40, 0.12, 0.30
for z in (KALIN / 2, 1 - KALIN / 2):
    bpy.ops.mesh.primitive_cylinder_add(vertices=48, radius=R_DISK, depth=KALIN, location=(0, 0, z))
    d = bpy.context.active_object
    for i, aci in enumerate(random.sample(range(0, 360, 30), 4)):  # çentikler
        a = math.radians(aci)
        bpy.ops.mesh.primitive_cube_add(size=0.06, location=(R_DISK * math.cos(a), R_DISK * math.sin(a), z))
        c = bpy.context.active_object
        c.rotation_euler = (0, 0, a + math.radians(45))
        m = d.modifiers.new(f"centik{i}", "BOOLEAN")
        m.object, m.operation, m.solver = c, "DIFFERENCE", "EXACT"
        bpy.context.view_layer.objects.active = d
        bpy.ops.object.modifier_apply(modifier=m.name)
        bpy.data.objects.remove(c)
    bpy.ops.mesh.primitive_cylinder_add(vertices=24, radius=0.065, depth=KALIN * 3, location=(0, 0, z))
    c = bpy.context.active_object
    m = d.modifiers.new("delik", "BOOLEAN")
    m.object, m.operation, m.solver = c, "DIFFERENCE", "EXACT"
    bpy.context.view_layer.objects.active = d
    bpy.ops.object.modifier_apply(modifier="delik")
    bpy.data.objects.remove(c)
    b = d.modifiers.new("pah", "BEVEL")
    b.width, b.segments, b.limit_method = 0.018, 3, "ANGLE"
    bpy.ops.object.modifier_apply(modifier="pah")
    ata(d, AHSAP)
    parcalar.append(d)
    # deliğin içi koyu
    bpy.ops.mesh.primitive_cylinder_add(vertices=24, radius=0.064, depth=KALIN * 0.9, location=(0, 0, z))
    ic = bpy.context.active_object
    ata(ic, AHSAP_KOYU)
    parcalar.append(ic)

# İp gövdesi: hafif şişkin silindir
bpy.ops.mesh.primitive_cylinder_add(vertices=48, radius=R_GOVDE, depth=1 - 2 * KALIN, location=(0, 0, 0.5))
g = bpy.context.active_object
for v in g.data.vertices:
    t = (v.co.z / (1 - 2 * KALIN)) * 2  # -1..1
    v.co.x *= 1 + 0.04 * (1 - t * t)
    v.co.y *= 1 + 0.04 * (1 - t * t)
ata(g, IP)
parcalar.append(g)


def egri(noktalar, kalinlik, m, ad="ip"):
    cu = bpy.data.curves.new(ad, "CURVE")
    cu.dimensions = "3D"
    cu.bevel_depth, cu.bevel_resolution = kalinlik, 2
    sp = cu.splines.new("POLY")
    sp.points.add(len(noktalar) - 1)
    for p, n in zip(sp.points, noktalar):
        p.co = (*n, 1)
    o = bpy.data.objects.new(ad, cu)
    bpy.context.scene.collection.objects.link(o)
    bpy.context.view_layer.objects.active = o
    bpy.ops.object.select_all(action="DESELECT")
    o.select_set(True)
    bpy.ops.object.convert(target="MESH")
    o = bpy.context.active_object
    ata(o, m)
    parcalar.append(o)
    return o


# Sarım izleri: gövdenin üstünde çapraz giden birkaç sarmal tel
alt, ust = KALIN + 0.02, 1 - KALIN - 0.02
for k in range(9):
    tur = random.uniform(0.6, 1.4)
    yon = random.choice((1, -1))
    a0 = random.uniform(0, 2 * math.pi)
    n = 80
    pts = []
    for i in range(n + 1):
        s = i / n
        z = alt + (ust - alt) * s
        t = (z - 0.5) / (0.5 - KALIN) * 1
        r = R_GOVDE * (1 + 0.04 * (1 - t * t)) + 0.006
        a = a0 + yon * 2 * math.pi * tur * s
        pts.append((r * math.cos(a), r * math.sin(a), z))
    egri(pts, 0.006, IP_ACIK if k % 2 else IP, f"sarim{k}")

# Sarkan uç: gövdenin altından yere iner, yerde kıvrılır
a = math.radians(-30)
bas = Vector((R_GOVDE * math.cos(a), R_GOVDE * math.sin(a), 0.32))
pts = []
for i in range(41):
    s = i / 40
    yayil = 0.05 + 0.42 * s
    z = max(0.01, 0.32 * (1 - s) ** 1.6)
    aa = a - 0.6 * s
    pts.append(((R_GOVDE + yayil) * math.cos(aa), (R_GOVDE + yayil) * math.sin(aa) - 0.05 * math.sin(3 * s), z))
egri(pts, 0.012, IP_ACIK, "uc")

bpy.ops.object.select_all(action="DESELECT")
for o in parcalar:
    o.select_set(True)
bpy.context.view_layer.objects.active = parcalar[0]
bpy.ops.object.join()
model = bpy.context.active_object
model.name = "Makara"
bpy.ops.object.shade_auto_smooth()
print("UCGEN", sum(len(p.vertices) - 2 for p in model.data.polygons))
bpy.ops.export_scene.gltf(filepath=CIKTI, use_selection=True)
print("YAZILDI", CIKTI)

if RESIM:  # Workbench, çizimdeki gibi 3/4 yukarıdan
    sahne = bpy.context.scene
    kam = bpy.data.objects.new("kam", bpy.data.cameras.new("kam"))
    sahne.collection.objects.link(kam)
    kam.data.type, kam.data.ortho_scale = "ORTHO", 1.6
    kam.location = (2.2, -2.2, 2.0)
    kam.rotation_euler = (math.radians(62), 0, math.radians(45))
    sahne.camera = kam
    d = bpy.data.worlds.new("fon")
    d.color = (0.55, 0.55, 0.58)
    sahne.world = d
    sahne.render.engine = "BLENDER_WORKBENCH"
    sahne.display.shading.light = "STUDIO"
    sahne.display.shading.color_type = "MATERIAL"
    sahne.render.resolution_x = sahne.render.resolution_y = 500
    sahne.render.filepath = RESIM
    bpy.ops.render.render(write_still=True)
