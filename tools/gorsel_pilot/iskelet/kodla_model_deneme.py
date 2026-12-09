# Deneme: yaratık modelini TRELLIS yerine tamamen kodla kurmak (Gremlin). Karşılaştırma için.
# blender -b -P kodla_model_deneme.py -- <iskelet.glb (insansi_iskelet çıktısı)> <trellis_model.glb> <cikti.glb> <karsilastirma.png>
# Gövde: iskeletin eklemlerinden çizgi örgü + Skin + Subdivision. Kulak, göz, pençe ayrı ilkel parçalar.
import bpy, sys, os, math
from mathutils import Vector, Matrix

arg = sys.argv[sys.argv.index("--") + 1:]
ISKELET, TRELLIS, CIKTI, RESIM = (os.path.abspath(a) for a in arg[:4])

bpy.ops.wm.read_factory_settings(use_empty=True)
bpy.ops.import_scene.gltf(filepath=ISKELET)
arm = next(o for o in bpy.data.objects if o.type == "ARMATURE")
for o in [o for o in bpy.data.objects if o.type == "MESH"]:
    bpy.data.objects.remove(o)
B = {b.name: (b.head_local.copy(), b.tail_local.copy()) for b in arm.data.bones}
H = B["Head"][1].z

# Kemik başına kalınlık (boya oranla): baş, son
KALIN = {"Hips": (0.075, 0.065), "Spine": (0.065, 0.07), "Chest": (0.07, 0.08), "UpperChest": (0.08, 0.05),
         "Neck": (0.045, 0.05), "UpperArm": (0.03, 0.022), "LowerArm": (0.022, 0.018), "Hand": (0.024, 0.012),
         "UpperLeg": (0.045, 0.028), "LowerLeg": (0.026, 0.02), "Foot": (0.022, 0.018), "Toes": (0.016, 0.008),
         "Shoulder": (0.05, 0.032), "Tail": (0.018, 0.004)}


def kalinlik(ad):
    taban = ad.replace("Left", "").replace("Right", "")
    return KALIN.get(taban) or (KALIN["Tail"] if taban.startswith("Tail") else (0.02, 0.02))


noktalar, kenarlar, yaricap = [], [], []
anahtar = {}


def nokta(p, r):
    k = tuple(round(c, 4) for c in p)
    if k in anahtar:
        i = anahtar[k]
        yaricap[i] = max(yaricap[i], r)
        return i
    anahtar[k] = len(noktalar)
    noktalar.append(Vector(p))
    yaricap.append(r)
    return anahtar[k]


kemik_nokta = {}
for ad, (h, t) in B.items():
    if ad in ("Root", "Head") or ad.startswith("ik_"):
        continue
    r0, r1 = kalinlik(ad)
    adim = 3
    onceki = nokta(h, r0 * H)
    kemik_nokta[ad] = [onceki]
    for i in range(1, adim + 1):
        s = i / adim
        j = nokta(h.lerp(t, s), (r0 + (r1 - r0) * s) * H)
        kenarlar.append((onceki, j))
        kemik_nokta[ad].append(j)
        onceki = j
# Bağlı olmayan kemiği (bacak, omuz, kuyruk) ebeveyninin en yakın noktasına bağla, yoksa ayrı ada olur
for b in arm.data.bones:
    if b.name in kemik_nokta and b.parent and b.parent.name in kemik_nokta and not b.use_connect:
        i = kemik_nokta[b.name][0]
        j = min(kemik_nokta[b.parent.name], key=lambda k: (noktalar[k] - noktalar[i]).length)
        if i != j:
            kenarlar.append((j, i))

me = bpy.data.meshes.new("govde")
me.from_pydata([tuple(p) for p in noktalar], kenarlar, [])
govde = bpy.data.objects.new("Govde", me)
bpy.context.scene.collection.objects.link(govde)
bpy.context.view_layer.objects.active = govde
skin = govde.modifiers.new("skin", "SKIN")
for i, r in enumerate(yaricap):
    sv = me.skin_vertices[0].data[i]
    sv.radius = (r, r * 0.9)
me.skin_vertices[0].data[anahtar[tuple(round(c, 4) for c in B["Hips"][0])]].use_root = True
govde.modifiers.new("yumusat", "SUBSURF").levels = 2
bpy.ops.object.modifier_apply(modifier="skin")
bpy.ops.object.modifier_apply(modifier="yumusat")
bpy.ops.object.shade_smooth()

# Baş: yassı küre + çene + kulaklar + gözler + burun
bh, bt = B["Head"]
merkez = bh.lerp(bt, 0.45) + Vector((0, -0.02 * H, 0))
parcalar = [govde]


MALZ = {}


def boya(o, renk):
    if renk not in MALZ:
        m = bpy.data.materials.new(f"renk{len(MALZ)}")
        m.diffuse_color = renk
        m.use_nodes = True
        m.node_tree.nodes["Principled BSDF"].inputs["Base Color"].default_value = renk
        m.node_tree.nodes["Principled BSDF"].inputs["Roughness"].default_value = 0.6
        MALZ[renk] = m
    o.data.materials.clear()
    o.data.materials.append(MALZ[renk])


def ekle(op, renk, **kw):
    op(**kw)
    o = bpy.context.active_object
    boya(o, renk)
    parcalar.append(o)
    return o


DERI = (0.16, 0.19, 0.15, 1)
bas = ekle(bpy.ops.mesh.primitive_uv_sphere_add, DERI, radius=0.11 * H, location=merkez, segments=32, ring_count=16)
bas.scale = (1.0, 0.95, 0.85)
cene = ekle(bpy.ops.mesh.primitive_uv_sphere_add, DERI, radius=0.07 * H,
            location=merkez + Vector((0, -0.06 * H, -0.06 * H)))
cene.scale = (1.1, 0.9, 0.6)
for isaret in (1, -1):
    kulak = ekle(bpy.ops.mesh.primitive_cone_add, (0.30, 0.16, 0.16, 1), radius1=0.05 * H, depth=0.22 * H,
                 vertices=16, location=merkez + Vector((isaret * 0.15 * H, 0.01 * H, 0.06 * H)))
    kulak.rotation_euler = (math.radians(-10), isaret * math.radians(-70), 0)
    kulak.scale = (1.0, 0.35, 1.0)
    goz = ekle(bpy.ops.mesh.primitive_uv_sphere_add, (0.95, 0.75, 0.15, 1), radius=0.022 * H,
               location=merkez + Vector((isaret * 0.045 * H, -0.095 * H, 0.01 * H)))
burun = ekle(bpy.ops.mesh.primitive_cone_add, DERI, radius1=0.022 * H, depth=0.06 * H, vertices=12,
             location=merkez + Vector((0, -0.12 * H, -0.01 * H)))
burun.rotation_euler = (math.radians(100), 0, 0)
for yan in ("Left", "Right"):  # el ve ayakta üçer pençe
    for kemik_ad, boy in ((yan + "Hand", 0.05), (yan + "Toes", 0.03)):
        h, t = B[kemik_ad]
        d = (t - h).normalized()
        for k in (-1, 0, 1):
            yanal = d.cross(Vector((0, 0, 1))).normalized() * k * 0.012 * H
            p = ekle(bpy.ops.mesh.primitive_cone_add, (0.75, 0.7, 0.6, 1), radius1=0.006 * H, depth=boy * H,
                     vertices=8, location=t + yanal + d * boy * H / 2)
            p.rotation_euler = d.to_track_quat("Z", "Y").to_euler()
boya(govde, DERI)

bpy.ops.object.select_all(action="DESELECT")
for o in parcalar:
    o.select_set(True)
bpy.context.view_layer.objects.active = govde
bpy.ops.object.join()
model = bpy.context.active_object
model.name = "Gremlin_kod"
print("UCGEN", sum(len(p.vertices) - 2 for p in model.data.polygons))
bpy.ops.export_scene.gltf(filepath=CIKTI, use_selection=True)

# Karşılaştırma: solda kodla, sağda TRELLIS (aynı açı, Workbench)
onceki = set(bpy.data.objects)
bpy.ops.import_scene.gltf(filepath=TRELLIS)
tr = [o for o in bpy.data.objects if o not in onceki and o.type == "MESH"][0]
for o in [o for o in bpy.data.objects if o not in onceki and o is not tr]:
    bpy.data.objects.remove(o)
import numpy as np
V = np.array([tuple(tr.matrix_world @ v.co) for v in tr.data.vertices])
olc = H / (V[:, 2].max() - V[:, 2].min())
tr.scale = tr.scale * olc
bpy.context.view_layer.update()
V = np.array([tuple(tr.matrix_world @ v.co) for v in tr.data.vertices])
tr.location += Vector((0.7 * H - (V[:, 0].min() + V[:, 0].max()) / 2, -V[:, 1].mean(), -V[:, 2].min()))
sahne = bpy.context.scene
kam = bpy.data.objects.new("kam", bpy.data.cameras.new("kam"))
sahne.collection.objects.link(kam)
kam.data.type = "ORTHO"
kam.data.ortho_scale = 1.9 * H
a = math.radians(30)
kam.location = (0.35 * H + 3 * math.sin(a), -3 * math.cos(a), 0.5 * H + 0.3)
kam.rotation_euler = (math.radians(84), 0, a)
sahne.camera = kam
d = bpy.data.worlds.new("fon")
d.color = (0.55, 0.55, 0.58)
sahne.world = d
sahne.render.engine = "BLENDER_WORKBENCH"
sahne.display.shading.light = "STUDIO"
sahne.render.resolution_x, sahne.render.resolution_y = 900, 600
sahne.render.filepath = RESIM
sahne.display.shading.color_type = "TEXTURE"
bpy.ops.render.render(write_still=True)
print("RESIM", RESIM)
