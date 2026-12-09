"""Mesh2Motion GLB'sini Unity için FBX'e çevirir (tüm animasyonlar, doku gömülü).
blender -b -P m2m_fbx.py -- <girdi.glb> <cikti.fbx> <kuyruk_derece> [onizleme_klasoru]
kuyruk_derece 0 dışında kuyruk kemiklerini her animasyonda yukarı döndürür. Barghest'te kuyruk
arka bacaklara yapışık olduğu için bacakları da sürüklüyor, orada 0 kullanıldı.
"""
import bpy, sys, math, os
from mathutils import Quaternion, Vector

a = sys.argv[sys.argv.index("--") + 1:]
girdi, cikti, derece = a[0], a[1], float(a[2])
onizleme = a[3] if len(a) > 3 else None
KEMIKLER = ["tail_1", "tail_2", "tail_3", "tail_4"]

bpy.ops.wm.read_factory_settings(use_empty=True)
bpy.ops.import_scene.gltf(filepath=girdi)
for o in [o for o in bpy.data.objects if o.name.startswith("Icosphere")]:
    bpy.data.objects.remove(o)  # Mesh2Motion dışa aktarımında kalan yardımcı küre
arm = next(o for o in bpy.data.objects if o.type == "ARMATURE")
sahne = bpy.context.scene


def onizle(ad):
    if not onizleme:
        return
    os.makedirs(onizleme, exist_ok=True)
    if "kam" not in bpy.data.objects:
        kam = bpy.data.objects.new("kam", bpy.data.cameras.new("kam"))
        sahne.collection.objects.link(kam)
        kam.location = (2.2, 0.0, 0.45)
        kam.rotation_euler = (math.radians(90), 0, math.radians(90))
        kam.data.type = "ORTHO"; kam.data.ortho_scale = 1.4
        sahne.camera = kam
        sahne.render.engine = "BLENDER_WORKBENCH"
        sahne.display.shading.color_type = "TEXTURE"
        sahne.display.shading.light = "STUDIO"
        sahne.render.resolution_x = sahne.render.resolution_y = 400
    for eylem, kare in [("Idle", 1), ("Walk", 6), ("Run", 4)]:
        arm.animation_data.action = bpy.data.actions[eylem]
        sahne.frame_set(kare)
        sahne.render.filepath = os.path.join(onizleme, f"{ad}_{eylem}.png")
        bpy.ops.render.render(write_still=True)


if arm.animation_data is None:
    arm.animation_data_create()
onizle("once")

ofset = Quaternion(Vector((1, 0, 0)), math.radians(derece))  # armatür uzayında yan eksen
for eylem in bpy.data.actions:
    arm.animation_data.action = eylem
    bas, son = (int(x) for x in eylem.frame_range)
    yeni = {}
    for k in range(bas, son + 1):
        sahne.frame_set(k)
        for ad in KEMIKLER:
            pb = arm.pose.bones[ad]
            pb.rotation_mode = "QUATERNION"
            dinlen = arm.data.bones[ad].matrix_local.to_quaternion()
            yerel = dinlen.inverted() @ ofset @ dinlen
            yeni[(k, ad)] = yerel @ pb.rotation_quaternion.copy()
    for (k, ad), q in yeni.items():
        pb = arm.pose.bones[ad]
        pb.rotation_quaternion = q
        pb.keyframe_insert("rotation_quaternion", frame=k)
    print("tamam", eylem.name, bas, son)

onizle("sonra")
bpy.ops.export_scene.fbx(filepath=cikti, use_selection=False, bake_anim=True,
                         bake_anim_use_all_actions=True, bake_anim_use_nla_strips=False,
                         add_leaf_bones=False, path_mode="COPY", embed_textures=True)
print("FBX", cikti)
