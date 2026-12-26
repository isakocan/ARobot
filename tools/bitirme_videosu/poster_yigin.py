import bpy,sys,math
from mathutils import Vector,Matrix
a=sys.argv[sys.argv.index('--')+1:]; K,CIK,PX=a[0],a[1],int(a[2])
bpy.ops.wm.read_factory_settings(use_empty=True); sc=bpy.context.scene
W,H=3.84,2.16; ARA=1.42
def levha(dosya,z,cam):
    me=bpy.data.meshes.new('l'); me.from_pydata([(-W/2,-H/2,0),(W/2,-H/2,0),(W/2,H/2,0),(-W/2,H/2,0)],[],[(0,1,2,3)]); uv=me.uv_layers.new(); [setattr(uv.data[i],'uv',c) for i,c in enumerate(((0,0),(1,0),(1,1),(0,1)))]
    o=bpy.data.objects.new('l',me); sc.collection.objects.link(o); o.location.z=z; m=bpy.data.materials.new('m'); m.use_nodes=True; n=m.node_tree; n.nodes.clear(); L=n.links.new; t=n.nodes.new('ShaderNodeTexImage'); t.image=bpy.data.images.load(dosya); t.extension='EXTEND'
    e=n.nodes.new('ShaderNodeEmission'); L(t.outputs['Color'],e.inputs['Color']); s=n.nodes.new('ShaderNodeBsdfTransparent'); x=n.nodes.new('ShaderNodeMixShader'); u=n.nodes.new('ShaderNodeOutputMaterial'); L(x.outputs[0],u.inputs[0])
    if cam:   # cam gibi hafif beyaz levha, üstünde katmanın kendisi
        c=n.nodes.new('ShaderNodeEmission'); c.inputs['Color'].default_value=(.62,.66,.72,1); y=n.nodes.new('ShaderNodeMixShader'); y.inputs[0].default_value=.26; L(s.outputs[0],y.inputs[1]); L(c.outputs[0],y.inputs[2]); L(t.outputs['Alpha'],x.inputs[0]); L(y.outputs[0],x.inputs[1]); L(e.outputs[0],x.inputs[2])
    else: x.inputs[0].default_value=1; L(s.outputs[0],x.inputs[1]); L(e.outputs[0],x.inputs[2])
    me.materials.append(m)
    cu=bpy.data.curves.new('k','CURVE'); cu.dimensions='3D'; sp=cu.splines.new('POLY'); sp.points.add(3); [setattr(sp.points[i],'co',(*v.co,1)) for i,v in enumerate(me.vertices)]; sp.use_cyclic_u=True; cu.bevel_depth=.010; k=bpy.data.objects.new('k',cu); sc.collection.objects.link(k); k.location.z=z; q=bpy.data.materials.new('b'); q.use_nodes=True; q.node_tree.nodes.clear(); e=q.node_tree.nodes.new('ShaderNodeEmission'); e.inputs[0].default_value=(.009,.0095,.012,1); u=q.node_tree.nodes.new('ShaderNodeOutputMaterial'); q.node_tree.links.new(e.outputs[0],u.inputs[0]); cu.materials.append(q)
for i in range(5): levha(f'{K}/k{i+1}.png',i*ARA,i>0)
c=bpy.data.cameras.new('c'); c.type='ORTHO'; o=bpy.data.objects.new('c',c); sc.collection.objects.link(o); sc.camera=o; el,az=math.radians(27),math.radians(-24); hedef=Vector((0,0,2*ARA)); y=Vector((math.sin(az)*math.cos(el),-math.cos(az)*math.cos(el),math.sin(el))); o.location=hedef+y*20; o.rotation_euler=(-y).to_track_quat('-Z','Y').to_euler(); c.ortho_scale=8.0
sc.render.engine='CYCLES'; p=bpy.context.preferences.addons['cycles'].preferences; p.compute_device_type='OPTIX'; p.get_devices(); [setattr(d,'use',True) for d in p.devices]; sc.cycles.device='GPU'; sc.cycles.samples=24; sc.cycles.transparent_max_bounces=32; sc.cycles.use_denoising=False
sc.render.film_transparent=True; sc.view_settings.view_transform='Standard'; sc.render.resolution_x=int(PX*.62); sc.render.resolution_y=PX; sc.render.image_settings.color_mode='RGBA'; sc.render.filepath=CIK; bpy.ops.render.render(write_still=True)
from bpy_extras.object_utils import world_to_camera_view as wc
for i in range(5): print('KOSE',i,[tuple(round(v,3) for v in wc(sc,o,Vector((sx*W/2,sy*H/2,i*ARA)))[:2]) for sx,sy in ((-1,-1),(1,-1),(1,1),(-1,1))])
