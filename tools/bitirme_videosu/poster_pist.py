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
MAVI,MAVI2,BEYAZ,KIR,SARI,TUR,CAM,KAHVE,SIY,ALTIN=[mat(*x) for x in (('mavi',(24,54,196)),('mavi2',(50,92,236)),('beyaz',(245,245,245)),('kir',(235,62,34)),('sari',(255,196,30)),('tur',(255,128,30)),('cam',(60,214,255),.4,.5),('kahve',(120,72,40)),('siyah',(24,25,32)),('altin',(255,190,50),.3,.15))]
def ag(ad,vs,fs,ms,idx=None):
    me=bpy.data.meshes.new(ad); me.from_pydata([tuple(v) for v in vs],[],fs); o=bpy.data.objects.new(ad,me); sc.collection.objects.link(o)
    for m in ms: me.materials.append(m)
    if idx:
        for p,i in zip(me.polygons,idx): p.material_index=i
    return o

D=math.radians; EL=D(52); SE,CE=math.sin(EL),math.cos(EL)
def yer(x,y,z=0.): "sayfa mm -> zemin. y aşağı"; return Vector((x-297,-(y-420.5)/SE,z))
# yolun sayfa üstündeki orta çizgisi: düz parçalar ve yarım daireler, zemin düzleminde
XS,XG,YS=-60,492,[196,372,548,712]; P=[]
def duz(a,b,n=60): P.extend([a.lerp(b,i/n) for i in range(n)])
def don(a,b,yon_,n=60):
    c=(a+b)/2; r=(a-b).length/2; [P.append(c+Vector((yon_*r*.62*math.sin(math.pi*i/n),r*math.cos(math.pi*i/n),0))) for i in range(n)]
L_,R_=112,482
duz(yer(XS,YS[0]),yer(R_,YS[0])); don(yer(R_,YS[0]),yer(R_,YS[1]),1); duz(yer(R_,YS[1]),yer(L_,YS[1])); don(yer(L_,YS[1]),yer(L_,YS[2]),-1); duz(yer(L_,YS[2]),yer(R_,YS[2])); don(yer(R_,YS[2]),yer(R_,YS[3]),1); duz(yer(R_,YS[3]),yer(XS,YS[3])); P.append(yer(XS,YS[3]))
u=[0.]
for i in range(1,len(P)): u.append(u[-1]+(P[i]-P[i-1]).length)
BOY=u[-1]
def nok(s_):
    import bisect
    i=min(max(bisect.bisect(u,s_)-1,0),len(P)-2); k=(s_-u[i])/max(u[i+1]-u[i],1e-6); p=P[i].lerp(P[i+1],k); a,b=P[max(i-2,0)],P[min(i+3,len(P)-1)]; return p,(b-a).normalized()
def cer(s_,yan=0.,bas=0.,h=0.):
    p,f=nok(s_); r=Vector((f.y,-f.x,0)); g=f*math.cos(bas)+r*math.sin(bas); y=-g; n=Vector((0,0,1)); x=y.cross(n); M=Matrix((x,y,n)).transposed().to_4x4(); M.translation=p+r*yan+n*h; return M
GEN=29.; N=900
def serit(y0,y1,h0,h1,ms,sec):
    vs=[];fs=[];ix=[]
    for i in range(N+1): M=cer(BOY*i/N); vs+=[(cer(BOY*i/N,y0,0,h0)).translation,(cer(BOY*i/N,y1,0,h1)).translation]
    for i in range(N):
        k=sec(i)
        if k is not None: fs.append((2*i,2*i+2,2*i+3,2*i+1)); ix.append(k)
    return ag('s',vs,fs,ms,ix)
serit(-GEN,GEN,1.,1.,[MAVI],lambda i:0); serit(-GEN+3,-GEN+4.6,1.2,1.2,[BEYAZ],lambda i:0); serit(GEN-4.6,GEN-3,1.2,1.2,[BEYAZ],lambda i:0); serit(-.9,.9,1.2,1.2,[BEYAZ],lambda i:0 if i%14<7 else None)
for s_ in (-1,1):
    T=lambda i:(i//7)%2; e=s_*GEN; k=s_*4.6; serit(e,e,0,3.6,[KIR,BEYAZ],T); serit(e,e+k,3.6,3.6,[KIR,BEYAZ],T); serit(e+k,e+k,3.6,0,[KIR,BEYAZ],T)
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

def koy(ms,M):
    for m in ms: o=bpy.data.objects.new('o',m); sc.collection.objects.link(o); o.matrix_world=M
AR=62.; YR=lambda ad,b:yukle(f'Yaratiklar/{ad}.fbx',b,f'Yaratiklar/{ad}_Texture.png','boy'); ARA={r:yukle(f'Araclar/vehicle-truck-{r}.glb',AR) for r in ('red','yellow','green','purple')}
def bul(x,sira):
    "o sıradaki yolda sayfa x'ine denk gelen uzunluk"
    return min((s_ for s_ in [BOY*i/4000 for i in range(4001)] if abs(nok(s_)[0].y-yer(0,YS[sira]).y)<1.),key=lambda s_:abs(nok(s_)[0].x-(x-297)))
def oyuncu(renk,yar,x,sira,yan,bas,boy):
    s_=bul(x,sira); M=cer(s_,yan,bas,1.2); koy(ARA[renk],M); C=M.copy(); t=(M@Matrix.Translation((0,AR*.22,AR*.27))).translation; f=nok(s_)[1]; a=math.atan2(-1,f.x*1.1); C=Matrix.Rotation(a+math.pi/2,4,'Z'); C.translation=t; koy(YR(yar,boy),C)
oyuncu('red','Cactus',236,3,-2,D(-4),48); oyuncu('yellow','Mushroom',400,0,4,D(-4),36); oyuncu('green','Panda',330,1,-6,D(4),37); oyuncu('purple','GreenDemon',250,2,5,D(-5),38)
def silindir(r,h,m,M,r2=None,n=20):
    bpy.ops.mesh.primitive_cone_add(vertices=n,radius1=r,radius2=r if r2 is None else r2,depth=h); o=bpy.context.object; o.data.transform(Matrix.Translation((0,0,h/2))); o.data.materials.append(m); o.matrix_world=M; return o
def kure(r,m,M,s=24):
    bpy.ops.mesh.primitive_uv_sphere_add(radius=r,segments=s,ring_count=s//2); o=bpy.context.object; [o.data.materials.append(x) for x in m]; bpy.ops.object.shade_smooth(); o.matrix_world=M; return o
def kutu(x,y,z,m,M): bpy.ops.mesh.primitive_cube_add(size=1); o=bpy.context.object; o.data.transform(Matrix.Diagonal((x,y,z,1))); o.data.materials.append(m); o.matrix_world=M; return o

s0=bul(150,3)
for i in range(12):
    for j in range(3): x0=-GEN+5+(2*GEN-10)*i/12; x1=x0+(2*GEN-10)/12; ag('cz',[cer(s0+(j+a_)*5.2,q_,0,1.3).translation for a_ in (0,1) for q_ in (x0,x1)],[(0,1,3,2)],[SIY if (i+j)%2 else BEYAZ])
n=0
for s_ in [BOY*(i+.5)/22 for i in range(22)]:
    y=1 if n%2 else -1; n+=1; M=Matrix.Identity(4); M.translation=cer(s_,y*(GEN+9)).translation; silindir(.8,24,BEYAZ,M,n=8); ag('b',[M@Vector(v) for v in ((0,0,24),(0,0,13),(14,0,18.5))],[(0,1,2)],[(KIR,SARI,BEYAZ)[n%3]])
for x0,sira,yan in ((40,0,-9),(190,1,10),(360,2,-10),(400,3,8)):
    for k in range(5): M=cer(bul(x0+k*17,sira),yan,D(35),9)@Matrix.Rotation(math.pi/2,4,'X'); silindir(5.6,1.8,ALTIN,M,n=28)
for x,sira,yan in ((120,0,14),(440,1,-13),(130,2,-12),(300,3,-14)):
    M=cer(bul(x,sira),yan,0,1.2); kutu(11,11,1.6,TUR,M); silindir(4.4,14,TUR,M,.8); silindir(3.2,3.4,BEYAZ,M@Matrix.Translation((0,0,5.2)),2.36)
for x,sira in ((300,0),(210,1),(400,2)):
    for k in range(3):
        b0=bul(x,sira)+k*9; ag('hiz',[cer(b0+df+ek,yy,0,1.35).translation for yy,df in ((-14,0),(0,8),(14,0)) for ek in (0,4.6)],[(0,1,3,2),(2,3,5,4)],[CAM])
def dik(ad,x,y,b): C=Matrix.Identity(4); C.translation=yer(x,y); koy(YR(ad,b),C)
dik('Yeti',561,408,36); dik('Penguin',36,352,32); dik('Pig',564,530,31); dik('Chicken',34,578,27)
bpy.ops.mesh.primitive_plane_add(size=6000); bpy.context.object.is_shadow_catcher=True; bpy.context.object.data.materials.append(BEYAZ)
g=bpy.data.lights.new('g','SUN'); g.energy=3.1; g.angle=.10; o=bpy.data.objects.new('g',g); sc.collection.objects.link(o); o.rotation_euler=(D(-30),D(-30),0)
w=bpy.data.worlds.new('w'); sc.world=w; w.use_nodes=True; w.node_tree.nodes['Background'].inputs[0].default_value=(1,1,1,1); w.node_tree.nodes['Background'].inputs[1].default_value=.75
c=bpy.data.cameras.new('c'); c.type='ORTHO'; c.ortho_scale=841; c.clip_end=9000; o=bpy.data.objects.new('c',c); sc.collection.objects.link(o); o.location=(0,-2500*CE,2500*SE); o.rotation_euler=(math.pi/2-EL,0,0); sc.camera=o
sc.render.engine='CYCLES'; p=bpy.context.preferences.addons['cycles'].preferences; p.compute_device_type='OPTIX'; p.get_devices(); [setattr(d,'use',True) for d in p.devices]; sc.cycles.device='GPU'; sc.cycles.samples=SMP; sc.cycles.use_denoising=True
sc.render.film_transparent=True; sc.view_settings.view_transform='Standard'; sc.render.resolution_y=PX; sc.render.resolution_x=int(PX*594/841); sc.render.image_settings.file_format='PNG'; sc.render.image_settings.color_mode='RGBA'; sc.render.filepath=CIK
bpy.ops.render.render(write_still=True)
