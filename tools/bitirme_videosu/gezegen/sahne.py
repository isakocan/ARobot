import bpy, sys, math, random
from mathutils import Vector, Matrix
a=sys.argv[sys.argv.index('--')+1:]; CIK=a[0]; PX=int(a[1]); SMP=int(a[2])
V='C:/Users/PC/Desktop/ARobot/.claude/worktrees/game-racing-pokemon-mode-037cd8/unity/Assets/HizliOyun/Varlik/'
bpy.ops.wm.read_factory_settings(use_empty=True); sc=bpy.context.scene; random.seed(4)
def lin(c): return [((v/255)/12.92 if v/255<=.04045 else ((v/255+.055)/1.055)**2.4) for v in c]+[1]
def mat(ad,c,r=.55,em=0):
    m=bpy.data.materials.new(ad); m.use_nodes=True; b=m.node_tree.nodes['Principled BSDF']; b.inputs['Base Color'].default_value=lin(c); b.inputs['Roughness'].default_value=r; b.inputs['Specular IOR Level'].default_value=.25
    if em: b.inputs['Emission Color'].default_value=lin(c); b.inputs['Emission Strength'].default_value=em
    return m
MAVI,MAVI2,BEYAZ,KIR,SARI,TUR,CAM,KAHVE,SIY,ALTIN=[mat(*x) for x in (('mavi',(36,74,222)),('mavi2',(50,92,236)),('beyaz',(245,245,245)),('kir',(235,62,34)),('sari',(255,196,30)),('tur',(255,128,30)),('cam',(60,214,255),.4,.5),('kahve',(120,72,40)),('siyah',(24,25,32)),('altin',(255,190,50),.3,.15))]
def ag(ad,vs,fs,ms,idx=None):
    me=bpy.data.meshes.new(ad); me.from_pydata([tuple(v) for v in vs],[],fs); o=bpy.data.objects.new(ad,me); sc.collection.objects.link(o)
    for m in ms: me.materials.append(m)
    if idx:
        for p,i in zip(me.polygons,idx): p.material_index=i
    return o
def yon(al,fi): s=math.sin(al); return Vector((s*math.sin(fi),s*math.cos(fi),math.cos(al)))
def cer(al,fi,bas=0.,h=0.,yan=0.):
    "gezegenin üstünde yer ve yön. fi saat yönünde 12'den, bas yön (0 saat yönü)"
    n=yon(al,fi); t=Vector((math.cos(fi),-math.sin(fi),0)); t=(t-n*t.dot(n)).normalized(); s=n.cross(t); f=t*math.cos(bas)+s*math.sin(bas); y=-f; x=y.cross(n); M=Matrix((x,y,n)).transposed().to_4x4(); M.translation=n*(1+h); return M
D=math.radians
ORTA=lambda f: D(52)+D(2.6)*math.sin(3*f+.6)+D(1.6)*math.sin(5*f); GEN=D(14); N=720
def serit(ad,y0,y1,h0,h1,ms,sec):
    vs=[];fs=[];ix=[]
    for i in range(N):
        f=2*math.pi*i/N; vs+= [yon(ORTA(f)+y0,f)*(1+h0),yon(ORTA(f)+y1,f)*(1+h1)]
    for i in range(N):
        k=sec(i)
        if k is None: continue
        j=(i+1)%N; fs.append((2*i,2*i+1,2*j+1,2*j)); ix.append(k)
    return ag(ad,vs,fs,ms,ix)
[serit('yol',-GEN+2*GEN*j/10,-GEN+2*GEN*(j+1)/10,.012,.012,[MAVI,MAVI2],lambda i:0) for j in range(10)]
serit('c1',-GEN+D(1.1),-GEN+D(1.9),.0135,.0135,[BEYAZ],lambda i:0); serit('c2',GEN-D(1.9),GEN-D(1.1),.0135,.0135,[BEYAZ],lambda i:0); serit('orta',-D(.4),D(.4),.0135,.0135,[BEYAZ],lambda i:0 if i%30<14 else None)
for s,g in ((-1,1),(1,1)):
    e=s*GEN; k=s*D(2.3); T=lambda i:(i//15)%2
    serit('k',e,e,.0,.034,[KIR,BEYAZ],T); serit('k',e,e+k,.034,.034,[KIR,BEYAZ],T); serit('k',e+k,e+k*1.1,.034,.0,[KIR,BEYAZ],T)
def yukle(yol,boy,doku=None,olcu='en'):
    on=set(bpy.data.objects)
    if yol.endswith('glb'): bpy.ops.import_scene.gltf(filepath=V+yol)
    else: bpy.ops.wm.fbx_import(filepath=V+yol)
    yeni=[o for o in bpy.data.objects if o not in on]; bpy.context.view_layer.update(); dg=bpy.context.evaluated_depsgraph_get(); P=[]; me_=[]
    for o in yeni:
        if o.type=='MESH':
            e=o.evaluated_get(dg); m=bpy.data.meshes.new_from_object(e); m.transform(o.matrix_world); q=bpy.data.objects.new('p',m); me_.append(q); P+=[v.co.copy() for v in m.vertices]
    for o in yeni: bpy.data.objects.remove(o,do_unlink=True)
    lo=Vector([min(p[i] for p in P) for i in range(3)]); hi=Vector([max(p[i] for p in P) for i in range(3)]); b=hi-lo; print('MODEL',yol,[round(x,2) for x in b]); k=boy/(max(b.x,b.y) if olcu=='en' else b.z); T=Matrix.Scale(k,4)@Matrix.Translation(-Vector(((lo.x+hi.x)/2,(lo.y+hi.y)/2,lo.z)))
    if doku:
        im=bpy.data.images.load(V+doku); mt=bpy.data.materials.new(doku); mt.use_nodes=True; nt=mt.node_tree; t=nt.nodes.new('ShaderNodeTexImage'); t.image=im; bs=nt.nodes['Principled BSDF']; hs=nt.nodes.new('ShaderNodeHueSaturation'); hs.inputs['Value'].default_value=1.7; hs.inputs['Saturation'].default_value=1.12; nt.links.new(t.outputs['Color'],hs.inputs['Color']); nt.links.new(hs.outputs['Color'],bs.inputs['Base Color']); bs.inputs['Roughness'].default_value=.6; bs.inputs['Specular IOR Level'].default_value=.2
    for q in me_:
        q.data.transform(T)
        if doku: q.data.materials.clear(); q.data.materials.append(mt)
    return [q.data for q in me_]
KASA={}
def koy(ms,M):
    for m in ms: o=bpy.data.objects.new('o',m); sc.collection.objects.link(o); o.matrix_world=M
AR=.46; YR=lambda ad,b:yukle(f'Yaratiklar/{ad}.fbx',b,f'Yaratiklar/{ad}_Texture.png','boy')
ARA={r:yukle(f'Araclar/vehicle-truck-{r}.glb',AR) for r in ('red','yellow','green','purple')}
def oyuncu(renk,yar,fi,yan=0.,bas=0.,boy=.27):
    M=cer(ORTA(fi)+D(yan),fi,bas,.013); koy(ARA[renk],M); C=cer(ORTA(fi)+D(yan),fi,bas-.55,.013); C.translation=(M@Matrix.Translation((0,AR*.22,AR*.27))).translation; koy(YR(yar,boy),C)
F=lambda saat: 2*math.pi*saat/12
oyuncu('red','Cactus',F(.15),-3,D(4),.33); oyuncu('yellow','Mushroom',F(2.05),4,D(-6)); oyuncu('green','Panda',F(9.9),3.5,D(5)); oyuncu('purple','GreenDemon',F(7.4),-3)
# kapı
def silindir(r,h,m,M,r2=None,n=20):
    bpy.ops.mesh.primitive_cone_add(vertices=n,radius1=r,radius2=r if r2 is None else r2,depth=h); o=bpy.context.object; o.data.transform(Matrix.Translation((0,0,h/2))); o.data.materials.append(m); o.matrix_world=M; return o
def kure(r,m,M,s=24):
    bpy.ops.mesh.primitive_uv_sphere_add(radius=r,segments=s,ring_count=s//2); o=bpy.context.object; [o.data.materials.append(x) for x in m]; bpy.ops.object.shade_smooth(); o.matrix_world=M; return o
def kutu(x,y,z,m,M): bpy.ops.mesh.primitive_cube_add(size=1); o=bpy.context.object; o.data.transform(Matrix.Diagonal((x,y,z,1))); o.data.materials.append(m); o.matrix_world=M; return o
fk=F(3.75); w=GEN+D(3.6); A_,B_=[yon(ORTA(fk)+s*w,fk) for s in (-1,1)]; n=yon(ORTA(fk),fk); y_=(B_-A_).normalized(); H=.13
def cerc(p): x=y_.cross(n); return Matrix((x,y_,n)).transposed().to_4x4(), p
R0=cerc(0)[0]
for p in (A_,B_): M=R0.copy(); M.translation=p; silindir(.02,H,KIR,M); M2=R0.copy(); M2.translation=p+n*(H+.02); kure(.034,[SARI],M2)
for i in range(16):
    for j in range(3):
        y0=-GEN+D(2.2)+(2*GEN-D(4.4))*i/16; y1=y0+(2*GEN-D(4.4))/16; f0=fk+(j-1.5)*.034; ag('cz',[yon(ORTA(a_)+q_,a_)*1.0142 for a_ in (f0,f0+.034) for q_ in (y0,y1)],[(0,1,3,2)],[SIY if (i+j)%2 else BEYAZ])
# bayraklar, altınlar, koniler, hız plakası
for i in range(26):
    fi=2*math.pi*(i+.3)/26; s=-1 if i%2 else 1
    if abs((fi-fk+math.pi)%(2*math.pi)-math.pi)<.15: continue
    M=cer(ORTA(fi)+s*(GEN+D(4.2)),fi,0); silindir(.0045,.13,BEYAZ,M,n=8); q=ag('b',[M@Vector(v) for v in ((0,0,.13),(0,0,.075),(0,.075,.1025))],[(0,1,2)],[(KIR,SARI,BEYAZ)[i%3]])
for a0,yan in ((.95,4.),(5.2,-3.5),(8.5,4.)):
    for k in range(5):
        fi=F(a0)+k*.075; M=cer(ORTA(fi)+D(yan),fi,D(20),.045)@Matrix.Translation((0,0,.0))@Matrix.Rotation(math.pi/2,4,'X'); silindir(.032,.010,ALTIN,M,n=28)
for sa,yan in ((4.6,-5),(11.2,-6),(6.3,6)):
    M=cer(ORTA(F(sa))+D(yan),F(sa),0,.013); kutu(.06,.06,.008,TUR,M); silindir(.024,.075,TUR,M,.004); M=M@Matrix.Translation((0,0,.028)); silindir(.0172,.018,BEYAZ,M,.0128)
for sa in (1.05,6.75):
    f0=F(sa)
    for k in range(3):
        vs=[]
        for yy,df in ((-7,0),(0,.05),(7,0)): 
            for ek in (0,.032): fi=f0+k*.062+df+ek; vs.append(yon(ORTA(fi)+D(yy),fi)*1.0145)
        ag('hiz',vs,[(0,1,3,2),(2,3,5,4)],[CAM])
# seyirci yaratıklar pistin dışında ve içinde, balonlar
for ad,sa,al,b in (('Penguin',1.15,78,.21),('Yeti',11.05,77,.24),('Chicken',4.9,77,.2),('Pig',8.6,77,.2),('Bee',2.95,78,.2)): koy(YR(ad,b),cer(D(al),F(sa),D(-90),0))
for sa,r,yuk,c1 in ((1.45,.105,.52,SARI),(10.75,.12,.46,KIR),(7.9,.10,.42,CAM)):
    M=cer(D(82),F(sa),0,yuk); b=kure(r,[c1,BEYAZ],M,32); 
    for p in b.data.polygons: p.material_index=1 if abs(p.center.z)<r*.30 else 0
    silindir(r*.34,r*.62,c1,M@Matrix.Translation((0,0,-r*1.22)),r*.80,32); kutu(r*.5,r*.5,r*.42,KAHVE,M@Matrix.Translation((0,0,-r*1.75)))
# zemin yalnız gölgeyi tutar, çizimin kendisi görünmez
kz=kure(.999,[BEYAZ],Matrix(),160); kz.is_shadow_catcher=True
g=bpy.data.lights.new('g','SUN'); g.energy=3.1; g.angle=.12; o=bpy.data.objects.new('g',g); sc.collection.objects.link(o); o.rotation_euler=(D(-32),D(-26),0)
w=bpy.data.worlds.new('w'); sc.world=w; w.use_nodes=True; w.node_tree.nodes['Background'].inputs[0].default_value=(1,1,1,1); w.node_tree.nodes['Background'].inputs[1].default_value=.75
c=bpy.data.cameras.new('c'); c.type='ORTHO'; c.ortho_scale=3.6; o=bpy.data.objects.new('c',c); sc.collection.objects.link(o); o.location=(0,0,6); sc.camera=o
sc.render.engine='CYCLES'; p=bpy.context.preferences.addons['cycles'].preferences; p.compute_device_type='OPTIX'; p.get_devices(); [setattr(d,'use',True) for d in p.devices]; sc.cycles.device='GPU'; sc.cycles.samples=SMP; sc.cycles.use_denoising=True
sc.render.film_transparent=True; sc.view_settings.view_transform='Standard'; sc.render.resolution_x=sc.render.resolution_y=PX; sc.render.image_settings.file_format='PNG'; sc.render.image_settings.color_mode='RGBA'; sc.render.filepath=CIK
bpy.ops.render.render(write_still=True)
