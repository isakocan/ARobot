# Garajdaki arabaların gövdeleri: enine kesitlerden pürüzsüz model, tekerler ayrı nesne (oyunda döner).
#   blender -b -P tools/hizli_oyun/araba/arabalar.py -- <çıktı klasörü> [spor buggy formula klasik]
# Malzeme adları (boya, ikinci, cam, jant, stop, far, deri, koyu) ve koltuk/egzoz yerleri Kod/Gorsel/Arac.cs ile aynı olmalı. Oyundaki eni 1,72 birim, buradaki ölçü yaklaşık 2,1.
import bpy, bmesh, math, sys, os
from mathutils import Vector
ARG=sys.argv[sys.argv.index('--')+1:]; CIK=os.path.abspath(ARG[0]); SEC=ARG[1:] or ['spor','buggy','formula','klasik']
def malz(ad,renk,met=0.,pur=.3,isik=0.):
    m=bpy.data.materials.new(ad); m.use_nodes=True; b=m.node_tree.nodes['Principled BSDF']; b.inputs['Base Color'].default_value=(*renk,1); b.inputs['Metallic'].default_value=met; b.inputs['Roughness'].default_value=pur
    if isik: b.inputs['Emission Color'].default_value=(*renk,1); b.inputs['Emission Strength'].default_value=isik
    return m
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
def kure(ad,yer,boy,mat,n=20):
    bpy.ops.mesh.primitive_uv_sphere_add(segments=n,ring_count=n//2,radius=.5,location=(yer[0],yer[2],yer[1])); o=bpy.context.object; o.name=ad; o.scale=(boy[0],boy[2],boy[1]); bpy.ops.object.transform_apply(location=False,rotation=False); o.data.materials.append(mat); yumusak(o,0); return o
def boru(ad,nokta,r,mat,n=2):
    c=bpy.data.curves.new(ad,'CURVE'); c.dimensions='3D'; c.bevel_depth=r; c.bevel_resolution=n; c.resolution_u=5; c.use_fill_caps=True; s=c.splines.new('BEZIER'); s.bezier_points.add(len(nokta)-1)
    for p,(x,y,z) in zip(s.bezier_points,nokta): p.co=(x,z,y); p.handle_left_type=p.handle_right_type='AUTO'
    o=bpy.data.objects.new(ad,c); bpy.context.collection.objects.link(o); bpy.context.view_layer.objects.active=o; o.select_set(True); bpy.ops.object.convert(target='MESH'); o=bpy.context.object; o.select_set(False); o.data.materials.clear(); o.data.materials.append(mat); yumusak(o,0); return o
def disk(ad,yer,r,en,mat,n=20):      # yüzü öne arkaya bakan yuvarlak (far, stop, egzoz ağzı)
    bpy.ops.mesh.primitive_cylinder_add(vertices=n,radius=r,depth=en,location=(yer[0],yer[2],yer[1]),rotation=(math.pi/2,0,0)); o=bpy.context.object; o.name=ad; m=o.modifiers.new('b','BEVEL'); m.width=min(.015,en*.3); m.segments=2; o.data.materials.append(mat); yumusak(o,0); return o
def teker(x,z,r,en,dis=1.005,tur='spor'):
    """x: -1 sol, 1 sağ. Bütün parçaları tek nesnede birleşir, oyunda kendi ortasından döner."""
    P=[]; e=lambda o:P.append(o); m=dis+.0; ad=f"wheel-{'front' if z>0 else 'back'}-{'left' if x<0 else 'right'}"
    e(silindir('t',(x*(m-.015-en/2+.03),r,z),r,en+.03,KOYU,32,.05 if tur!='arazi' else .08))
    if tur=='arazi':
        for i in range(14): a=i*math.pi/7; e(kutu('dis',(x*(m-.015-en/2+.03),r+math.cos(a)*r*.985,z+math.sin(a)*r*.985),(en*.96,.07,.10),KOYU,.0,(-a,0,0)))
    if tur=='klasik':
        e(silindir('beyaz',(x*(m+.018),r,z),r*.82,.02,IKINCI,28,0)); e(silindir('kapak',(x*(m+.024),r,z),r*.60,.02,KOYU,28,0)); e(kure('gobek',(x*(m+.026),r,z),(.10,r*1.0,r*1.0),JANT,16)); e(kure('gobek2',(x*(m+.066),r,z),(.05,r*.36,r*.36),STOPSUZ,10))
    else:
        e(silindir('c',(x*(m+.026),r,z),r*(.80 if tur!='arazi' else .62),.02,JANT,28,.0)); e(silindir('i',(x*(m+.032),r,z),r*(.72 if tur!='arazi' else .54),.02,KOYU,28,.0)); k=r*(.36 if tur!='arazi' else .28); n=5 if tur!='arazi' else 6
        for i in range(n): a=i*2*math.pi/n; e(kutu('kol',(x*(m+.036),r+math.cos(a)*k,z+math.sin(a)*k),(.02,k*2.05,.055 if tur=='spor' else .09),JANT,.0,(-a,0,0)))
        e(silindir('g',(x*(m+.044),r,z),r*.17,.02,JANT if tur!='formula' else STOPSUZ,12,.0))
    birlestir(P,ad)
def birlestir(l,ad):
    for o in l:
        bpy.context.view_layer.objects.active=o; o.select_set(True)
        for m in list(o.modifiers): bpy.ops.object.modifier_apply(modifier=m.name)
        o.select_set(False)
    for o in l: o.select_set(True)
    bpy.context.view_layer.objects.active=l[0]; bpy.ops.object.join(); o=bpy.context.object; o.name=ad; bpy.ops.object.transform_apply(location=True,rotation=True,scale=True); o.select_set(False); return o
def koltuk_cukuru(zb,zs,w,yu,alt=.45,mat=None):      # sürücünün oturduğu koyu çukur: içi kapalı görünür, kenarı yumuşak
    loft('cukur',[(zb,[(0,alt),(w*.86,alt),(w,yu-.02),(w*.8,yu),(0,yu)]),((zb+zs)/2,[(0,alt),(w*.9,alt),(w*1.05,yu-.02),(w*.8,yu),(0,yu)]),(zs,[(0,alt),(w*.8,alt),(w*.92,yu-.02),(w*.7,yu),(0,yu)])],mat or KOYU,1)
def direksiyon(yer,r=.17):
    bpy.ops.mesh.primitive_torus_add(major_radius=r,minor_radius=.022,major_segments=20,minor_segments=6,location=(yer[0],yer[2],yer[1]),rotation=(math.radians(68),0,0)); o=bpy.context.object; o.data.materials.append(KOYU); yumusak(o,0); boru('mil',[(yer[0],yer[1],yer[2]),(yer[0],yer[1]-.10,yer[2]+.30)],.02,JANT)
# z ileri +. Kesit: alt orta, alt kenar, eşik, kapı, omuz, üst kenar, üst orta
def K(w,yb,yo,yu,orta,omuz=.90,ust=.62): return [(0,yb),(w*.80,yb),(w*.97,yb+.05),(w,(yb+yo)/2),(w*omuz,yo),(w*ust,yu),(0,orta)]
def spor():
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
        for z,r,en in ((1.27,.345,.27),(-1.24,.385,.36)): silindir('kemer',(x*(1.00-en/2+.03),r+.01,z),r+.05,en,KOYU,28,.01); teker(x,z,r,en)
    kutu('difuzor',(0,.27,-1.96),(1.42,.17,.20),KOYU,.02); [kutu(f'yuzgec{i}',(-.45+.225*i,.235,-2.04),(.02,.14,.16),KOYU,.0) for i in range(5)]
    kutu('dudak',(0,.165,1.90),(1.50,.03,.34),KOYU,.01); kutu('stopalt',(0,.655,-2.03),(1.58,.17,.05),KOYU,.02); kutu('stop',(0,.715,-2.052),(1.50,.028,.05),STOP,.0); [kutu('stopyan',(x*.60,.625,-2.052),(.30,.022,.05),STOP,.0) for x in (-1,1)]; kutu('kanat',(0,1.10,-1.86),(1.72,.035,.34),BOYA,.012,(.10,0,0)); [kutu('kanatyan',(x*.86,1.09,-1.86),(.025,.13,.38),KOYU,.01) for x in (-1,1)]
    for x in (-1,1): kutu('boru',(x*.20,.128,-.85),(.075,.05,2.10),JANT,.02); kutu('susturucu',(x*.42,.140,-1.55),(.26,.07,.34),JANT,.03)
def buggy():
    # yüksek, kısa, büyük dişli teker, arkada koruma demiri ve yedek teker
    loft('govde',[(-1.62,K(.50,.62,.92,.98,.98)),(-1.45,K(.70,.52,1.00,1.06,1.05,.92,.7)),(-.95,K(.80,.44,.98,1.02,1.02,.95,.8)),(-.30,K(.80,.42,.86,.90,.90,.98,.84)),(.45,K(.79,.42,.90,.95,.97,.96,.8)),(1.05,K(.70,.46,.92,.99,1.02,.92,.7)),(1.50,K(.56,.52,.84,.90,.92,.90,.66)),(1.72,K(.42,.58,.74,.78,.80,.9,.7))],BOYA,2)
    koltuk_cukuru(-.92,.36,.60,.935,.6,DERI); direksiyon((0,1.10,.30))
    loft('oncam',[(.46,[(0,.93),(.60,.92),(.56,1.16),(0,1.22)]),(.52,[(0,.93),(.61,.92),(.57,1.14),(0,1.20)])],CAM,0); boru('camcerceve',[(-.63,.94,.48),(-.58,1.18,.47),(0,1.245,.46),(.58,1.18,.47),(.63,.94,.48)],.028,KOYU)
    for x in (-1,1):
        boru('demir',[(x*.66,.90,-.98),(x*.60,1.30,-1.00),(x*.50,1.42,-1.00),(0,1.45,-1.00)],.045,IKINCI); boru('payanda',[(x*.56,1.34,-1.00),(x*.58,1.05,-1.45)],.038,IKINCI)
        kure('lamba',(x*.30,1.53,-.98),(.20,.20,.14),KOYU,12); disk('far2',(x*.30,1.53,-.92),.075,.05,FAR,14)
        kure('farkap',(x*.50,.84,1.50),(.34,.34,.26),BOYA,16); disk('far',(x*.50,.84,1.625),.125,.05,FAR); disk('farcember',(x*.50,.84,1.605),.15,.05,JANT)
        for z in (1.08,-1.12):      # çamurluk: tekerin üstünde yay
            p=[(x*.88,.52+.60*math.sin(a),z+.62*math.cos(a)) for a in (math.radians(20),math.radians(55),math.radians(90),math.radians(125),math.radians(160))]
            bm=bmesh.new(); H=[]
            for i in range(13):
                a=math.radians(14+152*i/12); H.append([bm.verts.new((x*w,z+(.63+e)*math.cos(a),.50+(.63+e)*math.sin(a))) for w,e in ((.62,0),(.62,.05),(1.02,.05),(1.06,.02),(1.05,-.03),(1.0,0))])
            for a_,b_ in zip(H,H[1:]): [bm.faces.new((a_[i],a_[(i+1)%6],b_[(i+1)%6],b_[i])) for i in range(6)]
            bm.faces.new(H[0]); bm.faces.new(H[-1]); bmesh.ops.recalc_face_normals(bm,faces=bm.faces); me=bpy.data.meshes.new('camurluk'); bm.to_mesh(me); o=bpy.data.objects.new('camurluk',me); bpy.context.collection.objects.link(o); me.materials.append(BOYA); yumusak(o,0)
            boru('aks',[(x*.45,.55,z),(x*.80,.50,z)],.06,KOYU); teker(x,z,.50,.40,1.0,'arazi')
        boru('basamak',[(x*.74,.44,-.52),(x*.90,.36,-.44),(x*.90,.36,.38),(x*.74,.44,.46)],.045,KOYU); kutu('stop',(x*.52,.88,-1.545),(.16,.12,.06),STOP,.02); boru('egzoz',[(x*.293,.45,-1.30),(x*.293,.537,-1.60),(x*.293,.537,-1.76)],.062,JANT)
    boru('ontampon',[(-.62,.52,1.60),(-.50,.54,1.88),(.50,.54,1.88),(.62,.52,1.60)],.055,IKINCI); boru('ontampon2',[(-.26,.54,1.88),(-.22,.76,1.86),(.22,.76,1.86),(.26,.54,1.88)],.038,IKINCI); boru('arkatampon',[(-.60,.56,-1.50),(-.50,.56,-1.72),(.50,.56,-1.72),(.60,.56,-1.50)],.05,IKINCI)
    kutu('izgara',(0,.70,1.715),(.44,.14,.05),KOYU,.02); kutu('serit',(0,1.006,1.08),(.24,.03,.70),IKINCI,.01,(.06,0,0)); kutu('altplaka',(0,.44,1.40),(.80,.04,.60),JANT,.02,(-.22,0,0))
    # yedek teker sırtta
    bpy.ops.mesh.primitive_torus_add(major_radius=.27,minor_radius=.11,major_segments=24,minor_segments=8,location=(0,-1.66,.90),rotation=(math.pi/2,0,0)); o=bpy.context.object; o.data.materials.append(KOYU); yumusak(o,0); disk('yedekjant',(0,.90,-1.68),.18,.10,JANT); disk('yedekgobek',(0,.90,-1.74),.06,.05,KOYU,12)
def formula():
    # iğne burun, açık tekerler, ön ve arka kanat
    loft('govde',[(-2.02,K(.16,.36,.52,.56,.57)),(-1.70,K(.26,.26,.62,.70,.72)),(-1.10,K(.40,.20,.66,.80,.86,.92,.55)),(-.62,K(.50,.18,.66,.78,.84,.94,.72)),(-.10,K(.50,.18,.64,.74,.76,.94,.78)),(.40,K(.44,.18,.60,.70,.74,.92,.74)),(.90,K(.32,.20,.52,.60,.64,.90,.66)),(1.55,K(.20,.22,.40,.46,.48,.90,.64)),(2.05,K(.13,.22,.31,.34,.35,.9,.6)),(2.16,K(.08,.23,.28,.30,.30,.9,.6))],BOYA,2)
    koltuk_cukuru(-.74,.30,.385,.80,.45); direksiyon((0,.86,.24),.14)
    loft('ruzgarlik',[(.26,[(0,.74),(.36,.70),(.30,.86),(0,.92)]),(.62,[(0,.70),(.30,.66),(.24,.69),(0,.715)])],CAM,1)
    loft('kaput',[(-1.62,[(0,.66),(.05,.66),(.05,.74),(0,.76)]),(-1.10,[(0,.70),(.16,.70),(.14,.92),(0,.97)]),(-.80,[(0,.70),(.24,.70),(.20,.98),(0,1.04)])],BOYA,2); disk('hava',(0,.92,-.775),.095,.03,KOYU)
    for x in (-1,1):
        loft_=[(-1.28,.10,.10),(-.95,.26,.21),(-.40,.31,.25),(.10,.30,.24),(.34,.27,.21)]; bm=bmesh.new(); H=[]
        for z,w,h in loft_: H.append([bm.verts.new((x*(.52+w*.5*(1+math.cos(t))-.10),z,.20+h*(1+math.sin(t))*.82)) for t in [2*math.pi*i/14 for i in range(14)]])
        for p,q in zip(H,H[1:]): [bm.faces.new((p[i],p[(i+1)%14],q[(i+1)%14],q[i])) for i in range(14)]
        bm.faces.new(H[0]); bm.faces.new(H[-1]); bmesh.ops.recalc_face_normals(bm,faces=bm.faces); me=bpy.data.meshes.new('yan'); bm.to_mesh(me); o=bpy.data.objects.new('yan',me); bpy.context.collection.objects.link(o); me.materials.append(BOYA); yumusak(o,1)
        kutu('yangiris',(x*.60,.42,.345),(.26,.24,.03),KOYU,.03); kutu('yanserit',(x*.60,.62,-.30),(.08,.02,.90),IKINCI,.008)
        for z,r,en in ((1.28,.37,.30),(-1.26,.44,.44)):
            teker(x,z,r,en,1.0,'formula')
            for dz,dy in ((.16,-.05),(-.16,-.05),(.0,.10)): boru('kol',[(x*.20,.40+dy,z+dz),(x*(.97-en),r+dy*.6,z+dz*.3)],.022,KOYU,1)
        kutu('kanatayak',(x*.24,.76,-1.92),(.03,.42,.20),KOYU,.0); kutu('kanatyan',(x*.80,.92,-1.93),(.03,.34,.46),BOYA,.01); kutu('onkanatyan',(x*.92,.25,1.98),(.03,.20,.44),BOYA,.01); boru('egzoz',[(x*.122,.50,-1.60),(x*.122,.512,-2.05)],.055,JANT)
        kutu('ayna',(x*.50,.86,.34),(.16,.08,.05),KOYU,.02); boru('aynakol',[(x*.38,.72,.32),(x*.46,.84,.34)],.014,KOYU,1)
    kutu('kanat',(0,1.00,-1.98),(1.60,.035,.30),BOYA,.012,(.16,0,0)); kutu('kanat2',(0,.86,-1.88),(1.60,.03,.20),IKINCI,.01,(.10,0,0)); kutu('stop',(0,.60,-2.06),(.16,.10,.04),STOP,.015); kutu('stopserit',(0,1.035,-2.125),(1.10,.022,.02),STOP,0)
    kutu('onkanat',(0,.19,2.02),(1.84,.03,.34),IKINCI,.01,(-.06,0,0)); [kutu('onkanat2',(x*.58,.265,1.93),(.64,.025,.18),BOYA,.01,(-.22,0,0)) for x in (-1,1)]; kutu('taban',(0,.165,-.35),(1.20,.035,2.10),KOYU,.01); kutu('difuzor',(0,.24,-1.72),(.86,.14,.30),KOYU,.02)
    loft('serit',[(.66,[(0,.695),(.07,.688),(.07,.60),(0,.60)]),(1.20,[(0,.592),(.06,.585),(.06,.5),(0,.5)]),(1.90,[(0,.405),(.05,.398),(.05,.3),(0,.3)])],IKINCI,0)
def klasik():
    # 50'ler kabriyosu: yuvarlak hatlar, arka yüzgeçler, krom tampon, beyaz yanaklı teker
    loft('govde',[(-2.10,K(.74,.34,.74,.80,.80,.95,.8)),(-1.98,K(.88,.28,.84,.90,.90,.96,.8)),(-1.55,K(.96,.22,.88,.96,.98,.95,.76)),(-1.00,K(.98,.20,.86,.92,.94,.96,.8)),(-.35,K(.97,.20,.80,.85,.86,.97,.84)),(.45,K(.97,.20,.82,.88,.92,.96,.8)),(1.05,K(.97,.21,.86,.92,1.00,.94,.68)),(1.62,K(.94,.24,.82,.89,.95,.93,.66)),(1.98,K(.86,.28,.72,.78,.82,.94,.7)),(2.10,K(.74,.34,.62,.66,.68,.95,.75))],BOYA,2)
    koltuk_cukuru(-.96,.34,.74,.90,.6,DERI); direksiyon((0,1.04,.24))
    loft('koltuksirt',[(-1.06,[(0,.80),(.66,.80),(.68,1.02),(.55,1.08),(0,1.08)]),(-.88,[(0,.80),(.66,.80),(.68,1.00),(.55,1.06),(0,1.06)])],DERI,1)
    loft('oncam',[(.40,[(0,.90),(.74,.86),(.68,1.14),(0,1.21)]),(.47,[(0,.90),(.76,.86),(.70,1.12),(0,1.19)])],CAM,0); boru('camcerceve',[(-.77,.88,.45),(-.71,1.15,.42),(0,1.235,.40),(.71,1.15,.42),(.77,.88,.45)],.024,JANT)
    # katlanmış tente
    loft('tente',[(-1.42,[(0,.92),(.70,.90),(.72,.98),(.60,1.02),(0,1.03)]),(-1.24,[(0,.92),(.74,.90),(.77,1.04),(.62,1.10),(0,1.11)]),(-1.06,[(0,.92),(.72,.90),(.74,1.02),(.60,1.07),(0,1.08)])],IKINCI,1)
    for x in (-1,1):
        loft_=[(-.70,.90,.02),(-1.30,1.00,.045),(-1.80,1.13,.055),(-2.14,1.24,.05),(-2.20,1.10,.045)]; bm=bmesh.new(); H=[]      # yüzgeç
        for z,y,w in loft_: H.append([bm.verts.new((x*(.86+a*w),z,b)) for a,b in ((-1,.66),(-1,y-.04),(-.3,y),(.6,y-.02),(1.4,y-.12),(1.6,.66))])
        for p,q in zip(H,H[1:]): [bm.faces.new((p[i],p[i+1],q[i+1],q[i])) for i in range(5)]
        bm.faces.new(H[-1]); bm.faces.new(H[0]); bmesh.ops.recalc_face_normals(bm,faces=bm.faces); me=bpy.data.meshes.new('yuzgec'); bm.to_mesh(me); o=bpy.data.objects.new('yuzgec',me); bpy.context.collection.objects.link(o); me.materials.append(BOYA); yumusak(o,1)
        disk('stop',(x*.87,.90,-2.19),.085,.08,STOP); disk('stopcember',(x*.87,.90,-2.17),.105,.08,JANT); kutu('yanserit',(x*.972,.66,-.25),(.03,.13,2.30),IKINCI,.012); kutu('yankrom',(x*.982,.735,-.25),(.02,.022,2.34),JANT,0); kutu('yankrom2',(x*.982,.585,-.25),(.02,.022,2.34),JANT,0)
        kure('farkap',(x*.68,.76,1.92),(.40,.38,.50),BOYA,16); disk('farcember',(x*.68,.76,2.145),.155,.06,JANT); disk('far',(x*.68,.76,2.165),.128,.06,FAR)
        for z in (1.24,-1.26): silindir('kemer',(x*.86,.40,z),.44,.25,KOYU,28,.01); teker(x,z,.385,.24,.985,'klasik')
        boru('egzoz',[(x*.512,.22,-1.50),(x*.512,.256,-2.08)],.05,JANT); boru('ayna',[(x*.80,.90,.62),(x*.90,1.02,.60)],.014,JANT,1); kure('aynabas',(x*.93,1.04,.60),(.14,.11,.05),JANT,12)
    for z,k in ((2.18,1),(-2.18,-1)): boru('tampon',[(-.93,.40,z-k*.30),(-.80,.40,z-k*.04),(0,.40,z+k*.03),(.80,.40,z-k*.04),(.93,.40,z-k*.30)],.062,JANT); [kure('tamponbas',(x*.36,.42,z+k*.02),(.13,.20,.16),JANT,12) for x in (-1,1)]
    kutu('izgara',(0,.58,2.10),(.92,.17,.05),KOYU,.03); [kutu('izgarakrom',(-.36+.12*i,.58,2.13),(.03,.15,.03),JANT,0) for i in range(7)]; kutu('plaka',(0,.60,-2.12),(.42,.15,.04),IKINCI,.01); boru('kaputkrom',[(0,1.005,.90),(0,.985,1.50),(0,.86,1.98)],.018,JANT)
def disari(ad):
    l=[o for o in bpy.context.scene.objects if o.type=='MESH' and not o.name.startswith('wheel-')]
    birlestir(l,'body')
    b=bpy.data.objects['body']; b.data.materials.append(KOYU); s=len(b.data.materials)-1      # takla atarken görünen alt yüz koyu
    for p in b.data.polygons:
        if b.data.materials[p.material_index]==BOYA and p.normal.z<-.5 and p.center.z<(.62 if ad=='buggy' else .42): p.material_index=s
    bpy.ops.object.select_all(action='SELECT'); T=[o for o in bpy.context.scene.objects if o.type=='MESH']
    print('UCGEN',ad,sum(len(p.vertices)-2 for o in T for p in o.data.polygons),'EN',round(max(v.co.x for o in T for v in o.data.vertices)*2,2),[o.name for o in T])
    bpy.ops.export_scene.fbx(filepath=os.path.join(CIK,ad+'.fbx'),use_selection=True,apply_scale_options='FBX_SCALE_ALL',axis_forward='Z',axis_up='Y',object_types={'MESH'},bake_space_transform=True)
def onizle(ad):
    sc=bpy.context.scene; w=bpy.data.worlds.new('w'); sc.world=w; w.use_nodes=True; w.node_tree.nodes['Background'].inputs[0].default_value=(.55,.60,.68,1); w.node_tree.nodes['Background'].inputs[1].default_value=.7
    def hedef(q,yer,he): q.location=yer; q.rotation_euler=(Vector(he)-Vector(yer)).to_track_quat('-Z','Y').to_euler(); bpy.context.collection.objects.link(q)
    for yer,g,b in (((3,-4,6),900,3),((-5,3,5),500,4),((0,0,7),500,5)): l=bpy.data.lights.new('l','AREA'); l.energy=g; l.size=b; hedef(bpy.data.objects.new('l',l),yer,(0,0,.4))
    bpy.ops.mesh.primitive_plane_add(size=30); bpy.context.object.data.materials.append(malz('zemin',(.30,.31,.33),0,.5))
    sc.render.engine='BLENDER_EEVEE' if 'BLENDER_EEVEE' in [e.identifier for e in bpy.types.RenderSettings.bl_rna.properties['engine'].enum_items] else 'BLENDER_EEVEE_NEXT'; sc.render.resolution_x=640; sc.render.resolution_y=400
    for i,yer in enumerate(((0,-6.6,2.9),(4.4,-5.0,2.0),(-4.2,5.0,1.9))):
        c=bpy.data.cameras.new('c'); c.lens=50; q=bpy.data.objects.new('c',c); hedef(q,yer,(0,0,.55)); sc.camera=q; sc.render.filepath=os.path.join(CIK,f'{ad}{i}.png'); bpy.ops.render.render(write_still=True)
for ad in SEC:
    bpy.ops.wm.read_factory_settings(use_empty=True)
    BOYA=malz('boya',{'spor':(.75,.03,.02),'buggy':(.05,.42,.06),'formula':(.17,.04,.75),'klasik':(.95,.42,.01)}[ad],.3,.18); IKINCI=malz('ikinci',(.86,.86,.82),0,.3); CAM=malz('cam',(.01,.012,.016),0,.05); KOYU=malz('koyu',(.012,.012,.014),0,.5); STOP=malz('stop',(1,.03,.02),0,.3,4); FAR=malz('far',(.9,.97,1),0,.2,4); JANT=malz('jant',(.45,.47,.5),.9,.25); DERI=malz('deri',(.16,.03,.008),0,.5); STOPSUZ=BOYA
    globals()[ad](); disari(ad); onizle(ad)
