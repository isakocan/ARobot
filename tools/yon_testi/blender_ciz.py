"""yerlestir_3b.py'nin Blender yarısı: animasyonlu modeli her kare için RGBA çizer (gölge yakalayıcıyla).

blender -b -P blender_ciz.py -- <model.glb> <plan.json> <cikti_klasoru> <boy_m> [agir]
Varsayılan hafif çizim (Workbench, gölgesiz, Mac'i ısıtmaz). "agir": Cycles ve gölge yakalayıcı,
yalnız Kaggle gibi GPU makinesinde (MacBook Air'i 100°C'ye çıkardı).
"""
import json
import math
import os
import sys

import bpy
from mathutils import Matrix, Vector

arg = sys.argv[sys.argv.index("--") + 1:]
model, plan_yol, cikti, boy = arg[:4]
agir = len(arg) > 4 and arg[4] == "agir"
boy = float(boy)
P = json.load(open(plan_yol))

bpy.ops.wm.read_factory_settings(use_empty=True)
bpy.ops.import_scene.gltf(filepath=model)
for o in [o for o in bpy.data.objects if o.name.startswith("Icosphere")]:
    bpy.data.objects.remove(o)
arm = next(o for o in bpy.data.objects if o.type == "ARMATURE")
mesh = next(o for o in bpy.data.objects if o.type == "MESH")
sahne = bpy.context.scene

# dinlenme duruşunda boy ve taban
arm.animation_data_create()
arm.animation_data.action = None
bpy.context.view_layer.update()
koseler = [mesh.matrix_world @ Vector(c) for c in mesh.bound_box]
z0 = min(c.z for c in koseler)
olcek = boy / (max(c.z for c in koseler) - z0)

kok = bpy.data.objects.new("kok", None)
sahne.collection.objects.link(kok)
ust = arm.parent or arm
ust.parent = kok
ust.location.z -= z0
kok.scale = (olcek,) * 3

# kamera: robot kamerasıyla aynı iç değerler
kam = bpy.data.objects.new("kam", bpy.data.cameras.new("kam"))
sahne.collection.objects.link(kam)
sahne.camera = kam
kam.data.sensor_fit = "HORIZONTAL"
kam.data.angle = math.radians(P["fov"])
kam.data.clip_start = 0.01
sahne.render.resolution_x, sahne.render.resolution_y = P["gen"], P["yuk"]
sahne.render.film_transparent = True

if agir:
    # ışık ve gölge yakalayıcı
    gunes = bpy.data.objects.new("gunes", bpy.data.lights.new("gunes", "SUN"))
    sahne.collection.objects.link(gunes)
    gunes.data.energy = 3.0
    gunes.rotation_euler = (math.radians(25), math.radians(15), 0)
    dunya = bpy.data.worlds.new("dunya")
    sahne.world = dunya
    dunya.use_nodes = True
    dunya.node_tree.nodes["Background"].inputs[0].default_value = (0.5, 0.5, 0.5, 1)
    dunya.node_tree.nodes["Background"].inputs[1].default_value = 0.8
    bpy.ops.mesh.primitive_plane_add(size=6)
    zemin = bpy.context.active_object
    zemin.is_shadow_catcher = True

    sahne.render.engine = "CYCLES"
    sahne.cycles.samples = 24
    sahne.cycles.use_denoising = True
    tercih = bpy.context.preferences.addons["cycles"].preferences
    tercih.compute_device_type = "METAL"
    tercih.get_devices()
    for d in tercih.devices:
        d.use = True
    sahne.cycles.device = "GPU"
else:
    zemin = None
    sahne.render.engine = "BLENDER_WORKBENCH"
    sahne.display.shading.light = "STUDIO"
    sahne.display.shading.color_type = "TEXTURE"
    sahne.display.render_aa = "8"
sahne.view_settings.view_transform = "Standard"
sahne.render.image_settings.file_format = "PNG"
sahne.render.image_settings.color_mode = "RGBA"

eylemler = {a.name: a for a in bpy.data.actions}
for j, k in enumerate(P["kareler"]):
    sag, asagi, ileri = (Vector(k[a]) for a in ("kam_sag", "kam_asagi", "kam_ileri"))
    kam.matrix_world = Matrix((
        (sag.x, -asagi.x, -ileri.x, 0), (sag.y, -asagi.y, -ileri.y, 0),
        (sag.z, -asagi.z, -ileri.z, 0), (0, 0, 0, 1)))
    kam.location = k.get("kam_konum", (0, 0, 0))
    kok.location = k["konum"]
    kok.rotation_euler = (0, 0, k["donus"])
    if zemin:
        zemin.location = (k["konum"][0], k["konum"][1], k["konum"][2])
    eylem = eylemler.get(k["anim"]) or eylemler.get("Idle")
    arm.animation_data.action = eylem
    bas, son = eylem.frame_range
    f = bas + (k["anim_t"] * sahne.render.fps) % max(son - bas, 1)
    sahne.frame_set(int(f), subframe=f - int(f))
    # en alttaki nokta yere değsin (koşuda kalça yükselip model havada kalmasın)
    dg = bpy.context.evaluated_depsgraph_get()
    em = mesh.evaluated_get(dg)
    alt = min((em.matrix_world @ v.co).z for v in em.data.vertices)
    kok.location.z += k["konum"][2] - alt
    sahne.render.filepath = os.path.join(cikti, f"{j:04d}.png")
    bpy.ops.render.render(write_still=True)
print("bitti", len(P["kareler"]))
