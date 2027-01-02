# Taslak spor araba: enine kesitlerden pürüzsüz gövde. blender -b -P spor_araba.py -- <klasor>
import bpy, bmesh, math, sys, os
from mathutils import Vector
CIK=os.path.abspath(sys.argv[sys.argv.index('--')+1]); bpy.ops.wm.read_factory_settings(use_empty=True)
def malz(ad,renk,met=0.,pur=.3,isik=0.):
    m=bpy.data.materials.new(ad); m.use_nodes=True; b=m.node_tree.nodes['Principled BSDF']; b.inputs['Base Color'].default_value=(*renk,1); b.inputs['Metallic'].default_value=met; b.inputs['Roughness'].default_value=pur
    if isik: b.inputs['Emission Color'].default_value=(*renk,1); b.inputs['Emission Strength'].default_value=isik
    return m
BOYA=malz('boya',(.75,.03,.02),.3,.18); CAM=malz('cam',(.01,.012,.016),0,.05); KOYU=malz('koyu',(.012,.012,.014),0,.5); STOP=malz('stop',(1,.03,.02),0,.3,4); FAR=malz('far',(.9,.97,1),0,.2,4); JANT=malz('jant',(.45,.47,.5),.9,.25)
def yumusak(o,sub=2):
    for p in o.data.polygons: p.use_smooth=True
    if sub: m=o.modifiers.new('s','SUBSURF'); m.levels=m.render_levels=sub
def loft(ad,ist,mat,sub=2,kapat=True):
    """ist: [(z, [(x,y)...])] yarım kesitler, x>=0. Ayna ile tam gövde. Blender ekseni: x sağ, y ileri(-), z yukarı -> burada y=ileri"""
    bm=bmesh.new(); H=[]
    for z,k in ist:
        s=[bm.verts.new((x,z,y)) for x,y in k]; d=[bm.verts.new((-x,z,y)) if x>1e-4 else s[i] for i,(x,y) in enumerate(k)]; H.append((s,d))
    for (a,b),(c,d) in zip(H,H[1:]):
        for i in range(len(a)-1):
            for p,q,t in ((a,c,0),(b,d,1)):
                f=[p[i],p[i+1],q[i+1],q[i]]
                if len(set(f))>=3:
                    try: bm.faces.new(f if t==0 else f[::-1])
                    except ValueError: pass
    if kapat:
        for (s,d) in (H[0],H[-1]):
            for i in range(len(s)-1):
                f=[]; [f.append(v) for v in (s[i],s[i+1],d[i+1],d[i]) if v not in f]
                if len(f)>=3:
                    try: bm.faces.new(f)
                    except ValueError: pass
    bmesh.ops.recalc_face_normals(bm,faces=bm.faces); me=bpy.data.meshes.new(ad); bm.to_mesh(me); o=bpy.data.objects.new(ad,me); bpy.context.collection.objects.link(o); me.materials.append(mat); yumusak(o,sub); return o
def kutu(ad,yer,boy,mat,pah=.02,don=(0,0,0)):
    bpy.ops.mesh.primitive_cube_add(size=1,location=(yer[0],yer[2],yer[1]),rotation=don); o=bpy.context.object; o.name=ad; o.scale=(boy[0],boy[2],boy[1]); bpy.ops.object.transform_apply(location=False,rotation=False)
    if pah: m=o.modifiers.new('b','BEVEL'); m.width=pah; m.segments=2
    o.data.materials.append(mat); yumusak(o,0); return o
def silindir(ad,yer,r,en,mat,n=36,pah=.02):
    bpy.ops.mesh.primitive_cylinder_add(vertices=n,radius=r,depth=en,location=(yer[0],yer[2],yer[1]),rotation=(0,math.pi/2,0)); o=bpy.context.object; o.name=ad
    if pah: m=o.modifiers.new('b','BEVEL'); m.width=pah; m.segments=2
    o.data.materials.append(mat); yumusak(o,0); return o
# z ileri +. Kesit: alt orta, alt kenar, eşik, kapı, omuz, üst kenar, üst orta
def K(w,yb,yo,yu,orta,omuz=.90,ust=.62): return [(0,yb),(w*.80,yb),(w*.97,yb+.05),(w,(yb+yo)/2),(w*omuz,yo),(w*ust,yu),(0,orta)]
govde=[(-2.02,K(.82,.40,.78,.84,.84)),(-1.97,K(.93,.28,.84,.90,.88)),(-1.72,K(1.03,.20,.90,.96,.90,.88,.60)),(-1.24,K(1.07,.17,.96,1.00,.92,.84,.58)),(-.78,K(1.00,.15,.82,.88,.90,.90,.66)),(-.10,K(.92,.14,.60,.74,.84,.97,.76)),(.45,K(.92,.14,.60,.71,.76,.96,.72)),(.88,K(.98,.15,.76,.78,.66,.84,.60)),(1.27,K(1.02,.16,.80,.80,.56,.80,.56)),(1.62,K(.98,.17,.60,.62,.46,.82,.58)),(1.93,K(.88,.18,.38,.42,.36,.88,.62)),(2.06,K(.74,.20,.29,.31,.29,.9,.66))]
loft('govde',govde,BOYA,2)
# cam kabin: arkaya doğru uzayan tek parça
def C(w,y0,yt,ust=.60): return [(0,y0),(w,y0),(w*.94,y0+(yt-y0)*.45),(w*ust+.02,yt-.03),(0,yt)]
# üstü açık: alçak ön cam, koyu kokpit çukuru, koltuk arkası iki kambur, direksiyon
loft('oncam',[(.30,[(0,.70),(.70,.68),(.66,.86),(.50,.955),(0,.985)]),(.36,[(0,.70),(.71,.67),(.67,.85),(.51,.945),(0,.975)]),(.86,[(0,.66),(.62,.64),(.60,.655),(.45,.675),(0,.685)])],CAM,1)
loft('kokpit',[(-.86,[(0,.80),(.50,.80),(.56,.885),(.30,.90),(0,.90)]),(-.70,[(0,.70),(.60,.70),(.66,.86),(.40,.875),(0,.875)]),(-.10,[(0,.66),(.62,.66),(.67,.80),(.40,.812),(0,.812)]),(.32,[(0,.66),(.62,.66),(.665,.765),(.40,.78),(0,.785)])],KOYU,1)
for x in (-1,1):
    loft_z=[(-1.62,.93,.03),(-1.30,.955,.10),(-1.00,.965,.17),(-.84,.96,.19),(-.78,.94,.17)]
    bm=bmesh.new(); H=[]
    for z,y,r in loft_z: H.append([bm.verts.new((x*.34+math.cos(t)*r*1.15,z,y-.06+max(0,math.sin(t))*r)) for t in [math.pi*i/10 for i in range(11)]])
    for p,q in zip(H,H[1:]): [bm.faces.new((p[i],p[i+1],q[i+1],q[i])) for i in range(10)]
    bm.faces.new(H[-1]); bmesh.ops.recalc_face_normals(bm,faces=bm.faces); me=bpy.data.meshes.new('kambur'); bm.to_mesh(me); o=bpy.data.objects.new('kambur',me); bpy.context.collection.objects.link(o); me.materials.append(BOYA); yumusak(o,1)
# tavan şeridi ve motor kapağı ızgaraları
for i in range(4): kutu(f'izgara{i}',(0,.935-.012*i,-1.04-.17*i),(.34,.018,.09),KOYU,.004)
# yan hava girişi, eşik, arka difüzör, ön dudak
for x in (-1,1):
    kutu('giris',(x*.955,.50,-.62),(.07,.24,.42),KOYU,.03,(0,0,x*.10)); kutu('esik',(x*.93,.155,0.02),(.10,.06,1.75),KOYU,.02); kutu('ongiris',(x*.56,.275,1.93),(.42,.13,.20),KOYU,.03,(0,0,-x*.22))
    kutu('far',(x*.70,.545,1.70),(.30,.03,.20),FAR,.01,(-.30,0,-x*.45)); kutu('egzoz',(x*.20,.40,-2.02),(.17,.11,.10),JANT,.03); kutu('ayak',(x*.55,.98,-1.80),(.035,.22,.20),KOYU,.01,(0,0,0))
    for z,r,en in ((1.27,.345,.27),(-1.24,.385,.36)):
        silindir('kemer',(x*(1.00-en/2+.03),r+.01,z),r+.05,en,KOYU,40,.01); silindir('wheel',(x*(.99-en/2+.03),r,z),r,en+.03,KOYU,40,.05); silindir('jantcember',(x*(1.005+.026),r,z),r*.80,.02,JANT,36,.0); silindir('jantic',(x*(1.005+.032),r,z),r*.72,.02,KOYU,36,.0)
        for i in range(5): kutu('kol',(x*(1.005+.036),r+math.cos(i*1.2566)*r*.36,z+math.sin(i*1.2566)*r*.36),(.02,r*.74,.055),JANT,.0,(-i*1.2566,0,0))
        silindir('gobek2',(x*(1.005+.044),r,z),r*.16,.02,JANT,16,.0)
kutu('difuzor',(0,.27,-1.96),(1.42,.17,.20),KOYU,.02); [kutu(f'yuzgec{i}',(-.45+.225*i,.235,-2.04),(.02,.14,.16),KOYU,.0) for i in range(5)]
kutu('dudak',(0,.165,1.90),(1.50,.03,.34),KOYU,.01); kutu('stopalt',(0,.655,-2.03),(1.58,.17,.05),KOYU,.02); kutu('stop',(0,.715,-2.052),(1.50,.028,.05),STOP,.0); [kutu('stopyan',(x*.60,.625,-2.052),(.30,.022,.05),STOP,.0) for x in (-1,1)]; kutu('kanat',(0,1.10,-1.86),(1.72,.035,.34),BOYA,.012,(.10,0,0)); [kutu('kanatyan',(x*.86,1.09,-1.86),(.025,.13,.38),KOYU,.01) for x in (-1,1)]
for x in (-1,1): kutu('boru',(x*.20,.128,-.85),(.075,.05,2.10),JANT,.02); kutu('susturucu',(x*.42,.140,-1.55),(.26,.07,.34),JANT,.03)
for o in list(bpy.context.scene.objects):
    bpy.context.view_layer.objects.active=o; o.select_set(True)
    for m in list(o.modifiers): bpy.ops.object.modifier_apply(modifier=m.name)
    o.select_set(False)
# takla atarken görünen alt yüz: koyu taban, iki egzoz borusu
g=bpy.data.objects['govde']; g.data.materials.append(KOYU)
for p in g.data.polygons:
    if p.normal.z<-.5 and p.center.z<.42: p.material_index=1
bpy.ops.object.select_all(action='SELECT'); bpy.context.view_layer.objects.active=bpy.data.objects['govde']; bpy.ops.object.join(); o=bpy.context.object; o.name='spor'
print('UCGEN',sum(len(p.vertices)-2 for p in o.data.polygons),'BOY',[round(v,2) for v in o.dimensions])
bpy.ops.export_scene.fbx(filepath=os.path.join(CIK,'spor.fbx'),use_selection=True,apply_scale_options='FBX_SCALE_ALL',axis_forward='Z',axis_up='Y',object_types={'MESH'},bake_space_transform=True)
# önizleme
sc=bpy.context.scene; w=bpy.data.worlds.new('w'); sc.world=w; w.use_nodes=True; w.node_tree.nodes['Background'].inputs[0].default_value=(.55,.60,.68,1); w.node_tree.nodes['Background'].inputs[1].default_value=.7
for yer,g,b in (((3,-4,6),900,3),((-5,3,5),500,4),((0,0,7),500,5)):
    l=bpy.data.lights.new('l','AREA'); l.energy=g; l.size=b; q=bpy.data.objects.new('l',l); q.location=yer; q.rotation_euler=(Vector((0,0,.4))-Vector(yer)).to_track_quat('-Z','Y').to_euler(); bpy.context.collection.objects.link(q)
bpy.ops.mesh.primitive_plane_add(size=30); bpy.context.object.data.materials.append(malz('zemin',(.09,.09,.10),0,.22))
sc.render.engine='BLENDER_EEVEE' if 'BLENDER_EEVEE' in [e.identifier for e in bpy.types.RenderSettings.bl_rna.properties['engine'].enum_items] else 'BLENDER_EEVEE_NEXT'; sc.render.resolution_x=960; sc.render.resolution_y=540
for i,(yer,he,mm) in enumerate((((0,-7.2,2.9),(0,0,.45),50),((4.6,-5.2,2.0),(0,0,.45),50),((-4.4,5.2,1.9),(0,0,.45),50))):
    c=bpy.data.cameras.new('c'); c.lens=mm; q=bpy.data.objects.new('c',c); q.location=yer; q.rotation_euler=(Vector(he)-Vector(yer)).to_track_quat('-Z','Y').to_euler(); bpy.context.collection.objects.link(q); sc.camera=q; sc.render.filepath=os.path.join(CIK,f'on{i}.png'); bpy.ops.render.render(write_still=True)
