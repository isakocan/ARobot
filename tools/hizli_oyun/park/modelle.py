# Serbest suruş parkinin modelleri: blender -b -P tools/hizli_oyun/park/modelle.py -- <cikti klasoru> [onizleme.png]
# Hepsi tek palet dokusuna (park.png) UV ile boyanir, boylar gercek metre. Oyunda Toon golgelendirici ve kontur kullanir.
import bpy, bmesh, math, random, sys, os
from mathutils import Vector, Matrix
arg = sys.argv[sys.argv.index('--') + 1:]
CIK = os.path.abspath(arg[0]); ON = os.path.abspath(arg[1]) if len(arg) > 1 else None
PALET = ['3FA63C', '6CCB3F', '2B7F3A', 'FF6FA3', 'FFC933', 'FFFFFF', 'E8412F', '8A5A36',      # yesil, acik, koyu, pembe, sari, beyaz, kirmizi, kahve
         'F3DCB2', '29B6F6', '8E5BEF', 'FF8A2A', '1F49D6', 'D9DEE8', '4A4F63', 'FF4B7A']      # krem, mavi, mor, turuncu, pist mavisi, gri, koyu gri, fusya
YES, ACIK, KOYU, PEMBE, SARI, BEYAZ, KIR, KAHVE, KREM, MAVI, MOR, TUR, PIST, GRI, KGRI, FUS = range(16)
random.seed(4)

bpy.ops.wm.read_factory_settings(use_empty=True)
def hexrgb(h): return [int(h[i:i + 2], 16) / 255 for i in (0, 2, 4)]
im = bpy.data.images.new('park', 64, 64)
px = [0.0] * (64 * 64 * 4)
for y in range(64):
    for x in range(64):
        c = hexrgb(PALET[(y // 16) * 4 + x // 16]); i = (y * 64 + x) * 4; px[i:i + 4] = c + [1.0]
im.pixels = px; im.filepath_raw = os.path.join(CIK, 'park.png'); im.file_format = 'PNG'; im.save()
mat = bpy.data.materials.new('park'); mat.use_nodes = True
tn = mat.node_tree.nodes.new('ShaderNodeTexImage'); tn.image = im; tn.interpolation = 'Closest'
mat.node_tree.links.new(tn.outputs[0], mat.node_tree.nodes['Principled BSDF'].inputs['Base Color'])

class Model:
    def __init__(s, ad): s.ad = ad; s.bm = bmesh.new(); s.uv = s.bm.loops.layers.uv.new('UVMap')
    def boya(s, yuzler, renk):
        u, v = (renk % 4 + .5) / 4, (renk // 4 + .5) / 4
        for f in yuzler:
            f.smooth = True
            for l in f.loops: l[s.uv].uv = (u, v)
    def ekle(s, fn, renk, m=Matrix(), pah=0.0, **k):
        g = bmesh.new(); fn(g, **k)
        if pah: bmesh.ops.bevel(g, geom=g.edges[:], offset=pah, segments=2, affect='EDGES', profile=0.6)
        me = bpy.data.meshes.new('g'); g.transform(m); g.to_mesh(me); g.free()
        n = len(s.bm.faces); s.bm.from_mesh(me); bpy.data.meshes.remove(me); s.bm.faces.ensure_lookup_table(); s.boya(s.bm.faces[n:], renk)
    def kutu(s, renk, yer, boy, pah=.004, don=Matrix()): s.ekle(bmesh.ops.create_cube, renk, Matrix.Translation(yer) @ don @ Matrix.Diagonal((*boy, 1)), size=1) if not pah else s._pahli(renk, yer, boy, pah, don)
    def _pahli(s, renk, yer, boy, pah, don):
        def f(g): bmesh.ops.create_cube(g, size=1, matrix=Matrix.Diagonal((*boy, 1)))
        s.ekle(f, renk, Matrix.Translation(yer) @ don, pah)
    def top(s, renk, yer, r, olcek=(1, 1, 1), seg=14): s.ekle(bmesh.ops.create_uvsphere, renk, Matrix.Translation(yer) @ Matrix.Diagonal((*olcek, 1)), u_segments=seg, v_segments=seg // 2 + 1, radius=r)
    def koni(s, renk, yer, r1, r2, h, seg=12, don=Matrix()): s.ekle(bmesh.ops.create_cone, renk, Matrix.Translation(yer) @ don @ Matrix.Translation((0, 0, h / 2)), cap_ends=True, segments=seg, radius1=r1, radius2=r2, depth=h)
    def don(s, renk, prof, seg=18):      # (yaricap, yukseklik) cizgisini dondurur
        def f(g):
            sira = []
            for r, z in prof: sira.append([g.verts.new((0, 0, z))] if r < 1e-5 else [g.verts.new((r * math.cos(2 * math.pi * i / seg), r * math.sin(2 * math.pi * i / seg), z)) for i in range(seg)])
            for a, b in zip(sira, sira[1:]):
                for i in range(seg):
                    q = [a[i % len(a)], a[(i + 1) % len(a)], b[(i + 1) % len(b)], b[i % len(b)]]; t = []
                    for v in q:
                        if v not in t: t.append(v)
                    if len(t) > 2: g.faces.new(t)
        s.ekle(f, renk)
    def bitir(s):
        bmesh.ops.recalc_face_normals(s.bm, faces=s.bm.faces[:])
        me = bpy.data.meshes.new(s.ad); s.bm.to_mesh(me); s.bm.free(); me.materials.append(mat)
        o = bpy.data.objects.new(s.ad, me); bpy.context.collection.objects.link(o)
        me.set_sharp_from_angle(angle=math.radians(50))
        bpy.ops.object.select_all(action='DESELECT'); o.select_set(True); bpy.context.view_layer.objects.active = o
        bpy.ops.export_scene.fbx(filepath=os.path.join(CIK, s.ad + '.fbx'), use_selection=True, apply_scale_options='FBX_SCALE_ALL', bake_space_transform=True, axis_forward='-Z', axis_up='Y', mesh_smooth_type='FACE', add_leaf_bones=False, bake_anim=False)
        print('MODEL', s.ad, len(me.polygons), 'yuz', [round(x, 3) for x in o.dimensions]); return o

def yaprak(m, renk, aci, boy, en, yat, taban=.006):      # ucu kivrik ot yapragi
    def f(g):
        yon = Vector((math.cos(aci), math.sin(aci), 0)); yan = Vector((-yon.y, yon.x, 0)); sira = []
        for i in range(4):
            t = i / 3; p = yon * (taban + yat * t * t) + Vector((0, 0, boy * (t - .18 * t * t))); w = en * (1 - t) ** .7
            sira.append([g.verts.new(p + yan * w), g.verts.new(p + yon * en * .55 * (1 - t)), g.verts.new(p - yan * w), g.verts.new(p - yon * en * .35 * (1 - t))] if i < 3 else [g.verts.new(p)])
        for a, b in zip(sira, sira[1:]):
            for i in range(4): g.faces.new([a[i], a[(i + 1) % 4], b[(i + 1) % 4], b[i]] if len(b) == 4 else [a[i], a[(i + 1) % 4], b[0]])
    m.ekle(f, renk)

O = []
for ad, yap, orta, n, h in [('cicek1', PEMBE, SARI, 5, .075), ('cicek2', BEYAZ, SARI, 7, .058), ('cicek3', MOR, TUR, 5, .09), ('cicek4', KIR, SARI, 6, .068)]:
    m = Model(ad); m.koni(KOYU, (0, 0, 0), .0034, .0026, h, 6)
    for a in (.6, 3.6): yaprak(m, ACIK, a, .030, .006, .022, .002)
    egim = Matrix.Translation((0, 0, h)) @ Matrix.Rotation(math.radians(-28), 4, 'X')      # yuzu biraz one bakar: alcak kameradan gorunur
    for i in range(n):
        a = i * 2 * math.pi / n; m.ekle(bmesh.ops.create_uvsphere, yap, egim @ Matrix.Rotation(a, 4, 'Z') @ Matrix.Translation((.0135, 0, .001)) @ Matrix.Diagonal((1.15, .78, .34, 1)), u_segments=10, v_segments=6, radius=.0115)
    m.ekle(bmesh.ops.create_uvsphere, orta, egim @ Matrix.Translation((0, 0, .003)) @ Matrix.Diagonal((1, 1, .7, 1)), u_segments=10, v_segments=6, radius=.0085); O.append(m.bitir())
m = Model('mantar'); m.don(KREM, [(0, 0), (.013, 0), (.010, .018), (.011, .036), (0, .038)]); m.don(KIR, [(0, .032), (.031, .034), (.034, .041), (.028, .056), (.015, .066), (0, .069)])
for a, z, r in ((.4, .055, .029), (2.2, .058, .025), (3.7, .053, .030), (5.2, .060, .022)): m.top(BEYAZ, (r * math.cos(a) * .95, r * math.sin(a) * .95, z), .0062, seg=8)
O.append(m.bitir())
m = Model('cali')
for x, y, z, r, c in ((0, 0, .042, .046, YES), (.042, .008, .030, .034, ACIK), (-.040, -.006, .031, .035, KOYU), (.006, .034, .030, .032, ACIK), (-.004, -.036, .028, .031, YES)): m.top(c, (x, y, z), r)
for a, z in ((.2, .07), (1.4, .062), (2.7, .068), (4.2, .058), (5.3, .066)): m.top(FUS, (.044 * math.cos(a), .044 * math.sin(a), z), .0075, seg=8)
O.append(m.bitir())
m = Model('agac1'); m.don(KAHVE, [(0, 0), (.021, 0), (.014, .03), (.012, .12), (0, .12)], 10)
for x, y, z, r, c in ((0, 0, .175, .074, YES), (.045, .01, .150, .048, KOYU), (-.044, .012, .158, .046, ACIK), (.004, -.03, .222, .046, ACIK)): m.top(c, (x, y, z), r, seg=16)
for a, z in ((.3, .17), (1.9, .20), (3.5, .165), (4.6, .19), (5.5, .15)): m.top(KIR, (.071 * math.cos(a), .071 * math.sin(a), z), .0105, seg=8)
O.append(m.bitir())
m = Model('agac2'); m.don(KAHVE, [(0, 0), (.018, 0), (.012, .05), (0, .05)], 10)
for z, r, h, c in ((.045, .075, .095, KOYU), (.105, .060, .085, YES), (.160, .043, .080, ACIK)): m.don(c, [(0, z), (r, z), (r * .97, z + .008), (0, z + h)], 14)
m.top(SARI, (0, 0, .243), .011, seg=10); O.append(m.bitir())
# rampa: araba -y yonunden gelir (Unity'de +z ileri)
m = Model('rampa')
def rampa(g, en, boy, h, taban=.004, n=7):
    P = [(-boy / 2 + boy * i / n, taban + (h - taban) * (i / n) ** 1.6) for i in range(n + 1)]
    s = [[g.verts.new((x, y, z)) for y, z in P] + [g.verts.new((x, y, 0)) for y, z in reversed(P)] for x in (-en / 2, en / 2)]
    k = len(s[0])
    for i in range(k): g.faces.new([s[0][i], s[0][(i + 1) % k], s[1][(i + 1) % k], s[1][i]])
    for i in range(n):
        for q in s: g.faces.new([q[i], q[i + 1], q[k - 2 - i], q[k - 1 - i]])
m.ekle(rampa, PIST, en=.25, boy=.30, h=.075)
for x in (-.131, .131): m.ekle(rampa, KIR, Matrix.Translation((x, 0, 0)), en=.018, boy=.305, h=.086)
for i, y in enumerate((-.085, -.01, .065)):      # yukari bakan oklar
    t = (y + .15) / .30; z = .004 + .071 * t ** 1.6; e = math.atan(.071 / .30 * 1.6 * t ** .6)
    for s in (-1, 1): m.kutu(SARI, (s * .030, y, z + .003), (.078, .020, .006), .0015, Matrix.Rotation(e, 4, 'X') @ Matrix.Rotation(-s * .62, 4, 'Z'))
O.append(m.bitir())
m = Model('labut'); m.don(BEYAZ, [(0, 0), (.0135, 0), (.0165, .006), (.0215, .034), (.0205, .050), (.0135, .074), (.0115, .083)]); m.don(KIR, [(.0117, .083), (.0109, .092)]); m.don(BEYAZ, [(.0109, .092), (.0135, .101), (.0145, .110), (.0115, .119), (0, .123)]); m.don(KIR, [(.0138, .0735), (.0146, .0705), (.0128, .0770)]); O.append(m.bitir())
m = Model('kale'); E, H, D = .56, .27, .17
for x in (-E / 2, E / 2):
    m.koni(BEYAZ, (x, 0, 0), .0115, .0115, H, 12); m.top(BEYAZ, (x, 0, H), .0115, seg=12)
    m.koni(GRI, (x, D, 0), .006, .006, .10, 8); m.koni(GRI, (x, D, .10), .006, .006, math.hypot(D, H - .10), 8, Matrix.Rotation(math.atan2(D, H - .10), 4, 'X')); m.koni(GRI, (x, 0, .006), .006, .006, D, 8, Matrix.Rotation(-math.pi / 2, 4, 'X'))
m.koni(BEYAZ, (-E / 2, 0, H), .0115, .0115, E, 12, Matrix.Rotation(math.pi / 2, 4, 'Y')); m.koni(GRI, (-E / 2, D, .006), .006, .006, E, 8, Matrix.Rotation(math.pi / 2, 4, 'Y')); m.koni(GRI, (-E / 2, D, .10), .006, .006, E, 8, Matrix.Rotation(math.pi / 2, 4, 'Y'))
for i in range(1, 12): x = -E / 2 + E * i / 12; m.koni(GRI, (x, D, 0), .0016, .0016, .10, 4); m.koni(GRI, (x, D, .10), .0016, .0016, math.hypot(D, H - .10), 4, Matrix.Rotation(math.atan2(D, H - .10), 4, 'X'))
for i in range(1, 6): t = i / 6; z = .10 * t * 2 if t < .5 else .10 + (H - .10) * (t - .5) * 2; y = D if t < .5 else D * (1 - (t - .5) * 2); m.koni(GRI, (-E / 2, y, z), .0016, .0016, E, 4, Matrix.Rotation(math.pi / 2, 4, 'Y'))
O.append(m.bitir())
for ad, c in (('balon1', KIR), ('balon2', MAVI), ('balon3', SARI), ('balon4', FUS)):      # kokeni dugumde, ipi oyunda
    m = Model(ad); m.don(c, [(0, .003), (.012, .012), (.034, .040), (.046, .072), (.044, .098), (.028, .118), (0, .126)], 18); m.koni(c, (0, 0, -.006), .009, .002, .011, 10); m.top(BEYAZ, (-.020, -.033, .094), .008, (1, .5, 1.5), 8); O.append(m.bitir())
m = Model('kelebek')
for s in (1,):
    m.top(FUS, (s * .013, .004, 0), .013, (1, .85, .10), 12); m.top(SARI, (s * .010, -.009, 0), .009, (1, .9, .12), 10); m.top(BEYAZ, (s * .016, .005, .0012), .0045, (1, 1, .2), 8)
O.append(m.bitir())

if ON:
    for i, o in enumerate(O): o.location = ((i % 7) * .30 if o.name not in ('kale',) else (i % 7) * .30 + .1, -(i // 7) * .42, 0)
    sc = bpy.context.scene; w = bpy.data.worlds.new('w'); sc.world = w; w.use_nodes = True; w.node_tree.nodes['Background'].inputs[0].default_value = (.55, .62, .75, 1)
    bpy.ops.object.light_add(type='SUN', rotation=(.7, .3, .4)); bpy.context.object.data.energy = 3
    bpy.ops.object.camera_add(location=(.9, -2.6, 1.15), rotation=(math.radians(66), 0, 0)); sc.camera = bpy.context.object; sc.camera.data.lens = 42
    sc.render.engine = 'CYCLES'; sc.cycles.samples = 16; sc.cycles.device = 'CPU'; sc.view_settings.view_transform = 'Standard'
    sc.render.resolution_x, sc.render.resolution_y = 1500, 850; sc.render.filepath = ON; bpy.ops.render.render(write_still=True)
