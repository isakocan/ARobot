# Taslak kokpit: direksiyon + eldivenler (döner) ve konsol (sabit). Araba biriminde: x sağ, y yukarı, z ileri, göz (0,1.36,-.42).
# blender -b -P kokpit.py -- <klasor>
import bpy, bmesh, math, sys, os
from mathutils import Vector, Matrix
CIK=os.path.abspath(sys.argv[sys.argv.index('--')+1]); bpy.ops.wm.read_factory_settings(use_empty=True)
def malz(ad,renk,met=0.,pur=.4,isik=0.):
    m=bpy.data.materials.new(ad); m.use_nodes=True; b=m.node_tree.nodes['Principled BSDF']; b.inputs['Base Color'].default_value=(*renk,1); b.inputs['Metallic'].default_value=met; b.inputs['Roughness'].default_value=pur
    if isik: b.inputs['Emission Color'].default_value=(*renk,1); b.inputs['Emission Strength'].default_value=isik
    return m
BOYA=malz('boya',(.75,.03,.02),.2,.25); DERI=malz('deri',(.022,.022,.026),0,.55); METAL=malz('jant',(.45,.47,.5),.9,.28); ELDIVEN=malz('eldiven',(.86,.87,.90),0,.6); CIZGI=malz('cizgi',(1,.72,.05),0,.4); KONSOL=malz('koyu',(.015,.016,.02),0,.5)
col=bpy.context.collection
def nesne(ad,bm,mat,yum=True):
    bmesh.ops.recalc_face_normals(bm,faces=bm.faces); me=bpy.data.meshes.new(ad); bm.to_mesh(me); bm.free(); o=bpy.data.objects.new(ad,me); col.objects.link(o); me.materials.append(mat)
    for p in me.polygons: p.use_smooth=yum
    return o
def uygula(o):
    bpy.context.view_layer.objects.active=o; o.select_set(True)
    for m in list(o.modifiers): bpy.ops.object.modifier_apply(modifier=m.name)
    o.select_set(False)
def birlestir(L,ad):
    bpy.ops.object.select_all(action='DESELECT')
    for o in L: uygula(o); o.select_set(True)
    bpy.context.view_layer.objects.active=L[0]
    for o in L: o.select_set(True)
    bpy.ops.object.join(); o=bpy.context.object; o.name=ad; bpy.ops.object.select_all(action='DESELECT'); return o
# ---- direksiyon: kendi düzleminde (XY), +Z sürücüye bakar. Çember R, kalınlık r, altı hafif düz
R,r=.182,.0175
def cember(a0,a1,mat,rr=r,n=96,m=14,ad='cember'):
    bm=bmesh.new(); H=[]
    tam=abs(a1-a0)>6.28
    for i in range(n if tam else n+1):
        a=a0+(a1-a0)*i/n; c,s=math.sin(a),math.cos(a); RR=(R**-16+(.150/max(-s,1e-3))**-16)**(-1/16)
        H.append([bm.verts.new((c*(RR+math.cos(b)*rr*1.05),s*(RR+math.cos(b)*rr*1.05),math.sin(b)*rr*.92)) for b in [2*math.pi*j/m for j in range(m)]])
    for i in range(len(H) if tam else len(H)-1):
        p,q=H[i],H[(i+1)%len(H)]
        for j in range(m): bm.faces.new((p[j],p[(j+1)%m],q[(j+1)%m],q[j]))
    return nesne(ad,bm,mat)
def levha(ad,nokta,z0,z1,mat,pah=.004):
    bm=bmesh.new(); a=[bm.verts.new((x,y,z0)) for x,y in nokta]; b=[bm.verts.new((x,y,z1)) for x,y in nokta]; bm.faces.new(a); bm.faces.new(b)
    for i in range(len(a)): bm.faces.new((a[i],a[(i+1)%len(a)],b[(i+1)%len(a)],b[i]))
    o=nesne(ad,bm,mat,True); m=o.modifiers.new('b','BEVEL'); m.width=pah; m.segments=3; m.limit_method='ANGLE'; return o
P=[cember(0,2*math.pi,DERI), cember(-.085,.085,CIZGI,r*1.10,8,14,'isaret')]
for aci,g0,g1 in ((90,.030,.020),(-90,.030,.020),(180,.034,.026)):
    t=math.radians(aci); u=Vector((math.sin(t),math.cos(t))); v=Vector((u.y,-u.x)); ic,dis=.040,R-.004
    n=[u*ic+v*g0,u*(ic+.05)+v*g1*.8,u*dis+v*g1,u*dis-v*g1,u*(ic+.05)-v*g1*.8,u*ic-v*g0]; P.append(levha('kol',[tuple(q) for q in n],-.006,.004,METAL,.003))
N=40; P.append(levha('gobek',[(math.sin(2*math.pi*i/N)*.062,math.cos(2*math.pi*i/N)*.058) for i in range(N)],-.02,.018,DERI,.010)); P.append(levha('kapak',[(math.sin(2*math.pi*i/N)*.030,math.cos(2*math.pi*i/N)*.030) for i in range(N)],.010,.022,BOYA,.005))
for x in (-1,1): P.append(levha('dugme',[(x*.085+math.sin(2*math.pi*i/20)*.0095,.012+math.cos(2*math.pi*i/20)*.0095) for i in range(20)],.0,.010,CIZGI if x>0 else BOYA,.003))
# ---- eldivenler: küre ve kapsüllerden tek yumuşak gövde
def kapsul(bm,a,b,ra,rb,n=12):
    a,b=Vector(a),Vector(b); k=max(2,int((b-a).length/(min(ra,rb)*.35)))
    for i in range(k+1):
        t=i/k; bmesh.ops.create_uvsphere(bm,u_segments=n,v_segments=8,radius=ra+(rb-ra)*t,matrix=Matrix.Translation(a+(b-a)*t))
def el(yan):
    """Çemberin tepesine (0,R,0) göre kurulur, sonra yerine döndürülür. X teğet (içe/başparmak yönü +), Y dışa, Z sürücüye."""
    bm=bmesh.new(); L0=[]
    bmesh.ops.create_uvsphere(bm,u_segments=24,v_segments=16,radius=1,matrix=Matrix.Translation((-.004,.010,.030))@Matrix.Diagonal((.054,.040,.030,1)))   # elin sırtı
    bmesh.ops.create_uvsphere(bm,u_segments=20,v_segments=12,radius=1,matrix=Matrix.Translation((-.010,-.018,.036))@Matrix.Diagonal((.046,.036,.027,1)))
    for i in range(4):
        x=.034-.0255*i; ek=(.002,.006,.004,-.004)[i]
        kapsul(bm,(x,.026+ek,.028),(x*1.04,.043+ek,.004),.0155,.0150); kapsul(bm,(x*1.04,.043+ek,.004),(x*1.02,.034+ek,-.022),.0150,.0135); kapsul(bm,(x*1.02,.034+ek,-.022),(x,.006,-.030),.0135,.0120)
    kapsul(bm,(.020,-.020,.036),(.050,-.018,.031),.0175,.0165); kapsul(bm,(.050,-.018,.031),(.078,-.006,.024),.0165,.0135)   # başparmak çember boyunca
    o=nesne('el',bm,ELDIVEN); m=o.modifiers.new('r','REMESH'); m.mode='VOXEL'; m.voxel_size=.0032; m.use_smooth_shade=True; s=o.modifiers.new('s','SMOOTH'); s.factor=.5; s.iterations=5; d=o.modifiers.new('d','DECIMATE'); d.ratio=.10; uygula(o)
    cz=bmesh.new(); bmesh.ops.create_uvsphere(cz,u_segments=20,v_segments=12,radius=1,matrix=Matrix.Translation((-.006,-.002,.0535))@Matrix.Diagonal((.029,.021,.0125,1))); L0.append(nesne('koruma',cz,BOYA))   # sırtta araba renginde koruma
    L=[o]+L0
    for q in L:
        q.data.transform(Matrix.Diagonal((yan*1.08,1.08,1.08,1)))
        if yan<0: q.data.flip_normals()
        q.data.transform(Matrix.Translation((0,R,0)))
    return L
def kol():
    L=[]
    for hal,mat in ((((.0,.0),(.0,.026),(.010,.0355),(.020,.0385),(.040,.0405),(.047,.0390),(.048,.0335)),BOYA),(((.030,.034),(.110,.0400),(.300,.054),(.620,.066)),DERI)):
        bm=bmesh.new(); H=[[bm.verts.new((math.cos(b)*max(q,1e-5),math.sin(b)*max(q,1e-5),t)) for b in [2*math.pi*j/28 for j in range(28)]] for t,q in hal]
        for p,q in zip(H,H[1:]):
            for j in range(28): bm.faces.new((p[j],p[(j+1)%28],q[(j+1)%28],q[j]))
        L.append(nesne('kol',bm,mat))
    return birlestir(L,'kol')
for yan in (1,-1):
    A=math.radians(56)
    for q in el(-yan): q.data.transform(Matrix.Rotation(-yan*A,4,'Z')); P.append(q)
dir=birlestir(P,'direksiyon')
# ---- konsol: ön camın altından sürücüye uzanan alçak, saran panel. Işık şeridi oyunda çizilir
def loft(ad,ist,mat,sub=1):
    bm=bmesh.new(); H=[[bm.verts.new((x,y,z)) for x,y,z in k] for k in ist]
    for p,q in zip(H,H[1:]):
        for i in range(len(p)-1): bm.faces.new((p[i],p[i+1],q[i+1],q[i]))
    o=nesne(ad,bm,mat)
    if sub: m=o.modifiers.new('s','SUBSURF'); m.levels=m.render_levels=sub
    return o
xs=[-1+2*i/16 for i in range(17)]
def sira(en,y,z,egri,sar,kabar): return [(en*t,y-egri*t*t+kabar*math.exp(-(t/.30)**2),z-sar*t*t) for t in xs]
KN=[loft('ust',[sira(.72,.800,.46,.05,.10,.0),sira(.72,.868,.36,.05,.16,.030),sira(.73,.880,.26,.05,.22,.040),sira(.74,.868,.20,.05,.26,.036),sira(.74,.835,.185,.05,.27,.028),sira(.74,.62,.17,.02,.27,.0)],KONSOL)]
bm=bmesh.new()
kon=birlestir(KN,'konsol'); kl=kol()
# mil
for o in (dir,kon,kl): print(o.name,'UCGEN',sum(len(p.vertices)-2 for p in o.data.polygons),[m.name for m in o.data.materials])
# Blender'a uygun eksen: (x,y,z)->(x,z,y) spor_araba ile aynı
D=Matrix(((1,0,0,0),(0,0,1,0),(0,1,0,0),(0,0,0,1)))
dir.data.transform(Matrix.Diagonal((-1,1,-1,1)))
for o in (dir,kon,kl):
    o.data.transform(D); o.data.flip_normals()
bpy.ops.object.select_all(action='SELECT')
bpy.ops.export_scene.fbx(filepath=os.path.join(CIK,'kokpit.fbx'),use_selection=True,apply_scale_options='FBX_SCALE_ALL',axis_forward='Z',axis_up='Y',object_types={'MESH'},bake_space_transform=True)
# ---- önizleme: gözden bakış. Direksiyon oyundaki yerine konur
EGIM=math.radians(30); yer=Vector((0,.915,.20))
# direksiyon düzlemi: yerelde (x,z=yukarı,y=sürücüye) -> göze döndür
def yerlestir(o,don):
    Y=Matrix.Rotation(don,4,'Y'); X=Matrix.Rotation(-EGIM,4,'X'); T=Matrix.Translation((yer.x,yer.z,yer.y)); o.matrix_world=T@X@Y
yerlestir(dir,math.radians(0))
sc=bpy.context.scene; w=bpy.data.worlds.new('w'); sc.world=w; w.use_nodes=True; w.node_tree.nodes['Background'].inputs[0].default_value=(.55,.60,.68,1); w.node_tree.nodes['Background'].inputs[1].default_value=.8
for yr,g,b in (((1.5,-1.5,3),60,1.5),((-2,1,2.5),50,2)):
    l=bpy.data.lights.new('l','AREA'); l.energy=g; l.size=b; q=bpy.data.objects.new('l',l); q.location=yr; q.rotation_euler=(Vector((0,.2,.9))-Vector(yr)).to_track_quat('-Z','Y').to_euler(); col.objects.link(q)
sc.render.engine='BLENDER_EEVEE' if 'BLENDER_EEVEE' in [e.identifier for e in bpy.types.RenderSettings.bl_rna.properties['engine'].enum_items] else 'BLENDER_EEVEE_NEXT'; sc.render.resolution_x=960; sc.render.resolution_y=495
c=bpy.data.cameras.new('c'); c.angle=math.radians(95); c.clip_start=.01; q=bpy.data.objects.new('c',c); q.location=(0,-.42,1.36); q.rotation_euler=(math.radians(90-4),0,0); col.objects.link(q); sc.camera=q
kl2=kl.copy(); col.objects.link(kl2)
def kollar():
    for o,yan in ((kl,1),(kl2,-1)):
        A=yan*math.radians(56); w=dir.matrix_world@Vector((math.sin(A)*(R-.028),-.042,math.cos(A)*(R-.028))); d=Vector((yan*.42,-.62,.52)); o.matrix_world=Matrix.Translation(w)@(d-w).to_track_quat('Y','Z').to_matrix().to_4x4()
for i,dn in enumerate((0,45,-70)):
    yerlestir(dir,math.radians(dn)); bpy.context.view_layer.update(); kollar(); sc.render.filepath=os.path.join(CIK,f'on{i}.png'); bpy.ops.render.render(write_still=True)
