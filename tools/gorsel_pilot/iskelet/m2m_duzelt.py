"""Mesh2Motion GLB'sinde eklem derinliğini düzeltir ve yüzeyi Blender otomatik ağırlıklarıyla yeniden bağlar.
blender -b -P m2m_duzelt.py -- <girdi.glb> <cikti.glb> [onizleme_klasoru]
Orta çizgi kemikleri (adında _l/_r olmayan) x=0'a, sağ-sol çiftleri ortalama |x| ile simetriğe alınır.
Animasyonlar yerel dönüş olduğu için korunur.
"""
import bpy, sys, os, math

a = sys.argv[sys.argv.index("--") + 1:]
girdi, cikti = a[0], a[1]
onizleme = a[2] if len(a) > 2 else None
bpy.ops.wm.read_factory_settings(use_empty=True)
bpy.ops.import_scene.gltf(filepath=girdi)
for o in [o for o in bpy.data.objects if o.name.startswith("Icosphere")]:
    bpy.data.objects.remove(o)
arm = next(o for o in bpy.data.objects if o.type == "ARMATURE")
mesh = next(o for o in bpy.data.objects if o.type == "MESH")
sahne = bpy.context.scene


def onizle(ad):
    if not onizleme:
        return
    os.makedirs(onizleme, exist_ok=True)
    if "kam" not in bpy.data.objects:
        kam = bpy.data.objects.new("kam", bpy.data.cameras.new("kam"))
        sahne.collection.objects.link(kam)
        kam.location = (2.2, 0.0, 0.45); kam.rotation_euler = (math.radians(90), 0, math.radians(90))
        kam.data.type = "ORTHO"; kam.data.ortho_scale = 1.5
        sahne.camera = kam
        sahne.render.engine = "BLENDER_WORKBENCH"
        sahne.display.shading.color_type = "TEXTURE"
        sahne.render.resolution_x = sahne.render.resolution_y = 360
    for eylem, kare in [("Walk", 6), ("Run", 4), ("Run", 10)]:
        arm.animation_data.action = bpy.data.actions[eylem]
        sahne.frame_set(kare)
        sahne.render.filepath = os.path.join(onizleme, f"{ad}_{eylem}{kare}.png")
        bpy.ops.render.render(write_still=True)


eylemler = list(bpy.data.actions)
onizle("once")
dinlenme = arm.animation_data.action
arm.animation_data.action = None
for pb in arm.pose.bones:
    pb.matrix_basis.identity()

# 1) eklem derinliği
bpy.context.view_layer.objects.active = arm
bpy.ops.object.mode_set(mode="EDIT")
eb = arm.data.edit_bones
for b in eb:
    if not (b.name.endswith("_l") or b.name.endswith("_r")) and b.name != "root":
        d = b.tail.x - b.head.x
        b.head.x = 0.0; b.tail.x = 0.0
for b in eb:
    if b.name.endswith("_l") and b.name[:-2] + "_r" in eb:
        r = eb[b.name[:-2] + "_r"]
        for uc in ("head", "tail"):
            l_, r_ = getattr(b, uc), getattr(r, uc)
            x = (abs(l_.x) + abs(r_.x)) / 2
            y = (l_.y + r_.y) / 2; z = (l_.z + r_.z) / 2
            setattr(b, uc, (math.copysign(x, l_.x or 1), y, z))
            setattr(r, uc, (-math.copysign(x, l_.x or 1), y, z))
bpy.ops.object.mode_set(mode="OBJECT")

# 2) yeniden bağla (bone heat)
mesh.vertex_groups.clear()
import bmesh
bm = bmesh.new(); bm.from_mesh(mesh.data)
once = len(bm.verts)
bmesh.ops.remove_doubles(bm, verts=bm.verts, dist=1e-4)  # dikiş kopukluğu, UV döngüde kalır
bm.to_mesh(mesh.data); bm.free()
print("KAYNAK", once, "->", len(mesh.data.vertices))
for m in [m for m in mesh.modifiers if m.type == "ARMATURE"]:
    mesh.modifiers.remove(m)
mw = mesh.matrix_world.copy()
mesh.parent = None; mesh.matrix_world = mw
bpy.ops.object.select_all(action="DESELECT")
mesh.select_set(True); arm.select_set(True)
bpy.context.view_layer.objects.active = arm
bpy.ops.object.parent_set(type="ARMATURE_AUTO")
bos = sum(1 for v in mesh.data.vertices if not v.groups)
print("AGIRLIKSIZ tepe:", bos, "/", len(mesh.data.vertices))

arm.animation_data.action = dinlenme
onizle("sonra")
bpy.ops.export_scene.gltf(filepath=cikti, export_animations=True, export_animation_mode="ACTIONS")
print("GLB", cikti)
