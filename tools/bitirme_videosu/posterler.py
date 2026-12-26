"""Posterin birbirinden farklı üç düzeni (A1 dikey, PPTX): gezegen, pist, katman.
  <ortam>/python tools/bitirme_videosu/posterler.py <gezegen|pist|katman> <çalışma klasörü> <çıktı.pptx> <video linki>"""
import sys, io, math, segno
from pptx import Presentation
from pptx.util import Mm, Pt
from pptx.dml.color import RGBColor
from pptx.enum.shapes import MSO_SHAPE, MSO_CONNECTOR
from pptx.enum.text import PP_ALIGN, MSO_ANCHOR
from pptx.oxml.ns import qn
TUR_, S, CIK, LINK = sys.argv[1:5]
R = lambda *c: RGBColor(*c)
KOYU, ACIK, GRI, AGRI, TUR, BEYAZ = R(14, 15, 18), R(246, 246, 244), R(98, 101, 110), R(172, 175, 184), R(255, 138, 31), R(255, 255, 255)
KAL, NOR = 'Bahnschrift SemiBold Condensed', 'Bahnschrift SemiCondensed'; SAG, ORT, SOL = PP_ALIGN.RIGHT, PP_ALIGN.CENTER, PP_ALIGN.LEFT
p = Presentation(); p.slide_width, p.slide_height = Mm(594), Mm(841); s = p.slides.add_slide(p.slide_layouts[6]); s.background.fill.solid()
def zemin(r): s.background.fill.fore_color.rgb = r
def kutu(x, y, w, h, r): k = s.shapes.add_shape(MSO_SHAPE.RECTANGLE, Mm(x), Mm(y), Mm(w), Mm(h)); k.fill.solid(); k.fill.fore_color.rgb = r; k.line.fill.background(); k.shadow.inherit = False; return k
def yaz(x, y, w, h, L, hiza=SOL, ara=1., dikey=MSO_ANCHOR.TOP):
    t = s.shapes.add_textbox(Mm(x), Mm(y), Mm(w), Mm(h)); f = t.text_frame; f.word_wrap = True; f.margin_left = f.margin_right = f.margin_top = f.margin_bottom = 0; f.vertical_anchor = dikey
    for i, (m, b, r, yt) in enumerate(L):
        q = f.paragraphs[0] if i == 0 else f.add_paragraph(); q.alignment = hiza; q.line_spacing = ara; u = q.add_run(); u.text = m; u.font.size = Pt(b); u.font.color.rgb = r; u.font.name = yt; u._r.get_or_add_rPr().set('lang', 'en-US')
    return t
def resim(yol, x, y, w, alt, h=None, ust=0., altk=0.):
    r = s.shapes.add_picture(yol, Mm(x), Mm(y), Mm(w)); r._element.nvPicPr.cNvPr.set('descr', alt); r.crop_top, r.crop_bottom = ust, altk
    r.height = Mm(h) if h else int(r.height * (1 - ust - altk)); return r
def cizgi(x0, y0, x1, y1, r, k=2.):
    c = s.shapes.add_connector(MSO_CONNECTOR.STRAIGHT, Mm(x0), Mm(y0), Mm(x1), Mm(y1)); st = c._element.find(qn('p:style')); c._element.remove(st) if st is not None else None; c.line.color.rgb = r; c.line.width = Pt(k)
def halka(cx, cy, r, renk, k=2.): e = s.shapes.add_shape(MSO_SHAPE.OVAL, Mm(cx - r), Mm(cy - r), Mm(2 * r), Mm(2 * r)); e.fill.background(); e.line.color.rgb = renk; e.line.width = Pt(k); e.shadow.inherit = False
def yay(cx, cy, r, a0, a1, renk, k=2.):
    N = [(cx + r * math.sin(math.radians(a0 + (a1 - a0) * i / 90)), cy + r * math.cos(math.radians(a0 + (a1 - a0) * i / 90))) for i in range(91)]; b = s.shapes.build_freeform(Mm(N[0][0]), Mm(N[0][1])); b.add_line_segments([(Mm(x), Mm(y)) for x, y in N[1:]], close=False); f = b.convert_to_shape(); f.fill.background(); f.line.color.rgb = renk; f.line.width = Pt(k); f.shadow.inherit = False
def qr(x, y, q): kutu(x, y, q, q, BEYAZ); b = io.BytesIO(); segno.make(LINK, error='m').save(b, kind='png', scale=20, border=2); b.seek(0); s.shapes.add_picture(b, Mm(x), Mm(y), Mm(q), Mm(q)).name = 'QR'
def logolar(x, y, w, renk, koyu_kutu=False):
    T = (('unity', 'Unity', 24), ('csharp', 'C#', 11), ('cplusplus', 'C++', 16), ('python', 'Python', 28), ('opencv', 'OpenCV', 32)); a = (w - sum(17 + g for *_, g in T)) / 4
    for g, b, e in T: resim(f'{S}/poster/simge/{g}{"_k" if koyu_kutu else ""}.png', x, y, 13, b); yaz(x + 17, y, e + 14, 13, [(b, 25, renk, NOR)], dikey=MSO_ANCHOR.MIDDLE); x += 17 + e + a
M = 30; IC = 534
SORUN = 'In most AR games, only the player moves in the real world. We wanted to drive a real robot, but the game must know where it is, and GPS does not work indoors.'
COZUM = 'One 360° camera and a few printed markers. The app finds the robot from its video and draws the game around it.'
ETKI = 'An ordinary room becomes a place to play, with low-cost hardware. The same method could also guide other small robots indoors.'
ADIM = (('robot', 'Robot', 'sends live 360° video'), ('isaret', 'Markers', 'show where the robot is'), ('odo', 'Visual odometry', 'follows every movement'), ('derin', 'Depth', 'finds the open floor'), ('oyun', 'Game', 'is drawn on the real floor'))
def kimlik(y, a, b): resim(S + '/poster/logo.png', M, y, 26, 'Yildiz Technical University'); yaz(M + 33, y + 2, 230, 26, [('Yıldız Technical University', 27, a, KAL), ('Department of Computer Engineering', 23, b, NOR)]); yaz(300, y + 2, 264, 26, [('Bilal Efe Uysal 22011031    İsa Koçan 22011056', 27, a, KAL), ('Advisor: Asst. Prof. Dr. Furkan Çakmak', 23, b, NOR)], SAG)
def uclu(y, a, b, bas=40, met=24, bosl=17):
    g = (IC - 2 * 22) / 3
    for i, (t, m) in enumerate((('Problem', SORUN), ('Solution', COZUM), ('Expected impact', ETKI))): yaz(M + i * (g + 22), y, g, 18, [(t, bas, a, KAL)]); yaz(M + i * (g + 22), y + bosl, g, 60, [(m, met, b, NOR)])
if TUR_ == 'gezegen':
    zemin(KOYU); kimlik(22, BEYAZ, AGRI); cx, cy, B_ = 297, 372, 165.
    yaz(M - 1, 54, IC + 2, 90, [('Augmented Reality-Supported', 88, BEYAZ, KAL), ('Mobile Robot Game', 88, TUR, KAL)], ORT, .86)
    yr = 302; yay(cx, cy, yr, -49, 49, R(96, 100, 110), 3); e = 3240 / 1000 * B_; resim(S + '/poster/gezegen.png', cx - e / 2, cy - e / 2, e, 'The real room and the real robot, with the virtual race around them')
    for i, (g, t, m) in enumerate(ADIM):
        a = math.radians(-49 + 24.5 * i); x, y, r = cx + yr * math.sin(a), cy + yr * math.cos(a), 37; resim(f'{S}/poster/m_{g}.png', x - r, y - r, 2 * r, t); halka(x, y, r, BEYAZ, 4); yaz(x - 50, y + r + 4, 100, 24, [(f'{i + 1}  {t}', 27, BEYAZ, KAL), (m, 21, AGRI, NOR)], ORT, .95)
    for x, hz, L in ((M, SOL, ('4.6 cm', 'position error', '(median)')), (464, SAG, ('0.8°', 'direction error', '(median)'))): yaz(x, 136, 100, 60, [(L[0], 66, BEYAZ, KAL), (L[1], 25, AGRI, NOR), (L[2], 25, AGRI, NOR)], hz, .95)
    qr(M, 762, 58); yaz(M + 64, 762, 60, 58, [('Watch', 34, BEYAZ, KAL), ('the video', 34, BEYAZ, KAL)], dikey=MSO_ANCHOR.MIDDLE, ara=.95)
    g = 122
    for i, (t, m) in enumerate((('Problem', 'The game must know where the robot is, and GPS does not work indoors.'), ('Solution', 'One 360° camera and a few printed markers. No extra position sensor.'), ('Expected impact', 'An ordinary room becomes a place to play, with low-cost hardware.'))): yaz(166 + i * (g + 16), 764, g, 60, [(t, 34, TUR, KAL), (m, 23, BEYAZ, NOR)])
if TUR_ == 'pist':
    zemin(ACIK); resim(S + '/uc/pist_z.jpg', 0, 0, 594, 'A race track that leads through the poster', h=841); kimlik(24, KOYU, GRI)
    yaz(M - 1, 64, IC + 10, 90, [('Augmented Reality-Supported', 104, KOYU, KAL), ('Mobile Robot Game', 104, TUR, KAL)], ara=.86)
    for x, t, m in ((M, 'Problem', SORUN), (M + 224, 'Solution', COZUM)): yaz(x + (46 if x == M else 40), 240, 196 if x == M else 176, 80, [(t, 46, KOYU, KAL), (m, 28, KOYU, NOR)])
    w, b = 79, 9.5
    for i, (g, t, m) in enumerate(ADIM): x = 104 + i * (w + b); resim(f'{S}/poster/a_{g}.jpg', x, 416, w, t); yaz(x, 416 + w * .75 + 3, w + 6, 26, [(f'{i + 1}  {t}', 26, KOYU, KAL), (m, 20, GRI, NOR)], ara=.95)
    yaz(76, 592, 206, 84, [('Expected impact', 46, KOYU, KAL), (ETKI, 28, KOYU, NOR)])
    for x, a, c in ((306, '4.6 cm', 'position error (median)'), (402, '0.8°', 'direction error (median)')): yaz(x, 592, 92, 70, [(a, 74, KOYU, KAL), (c, 24, GRI, NOR)], ara=.95)
    qr(M, 764, 58); yaz(M + 66, 764, 120, 58, [('Watch', 34, KOYU, KAL), ('the video', 34, KOYU, KAL)], dikey=MSO_ANCHOR.MIDDLE, ara=.95); logolar(212, 786, 352, KOYU, True)
if TUR_ == 'katman':
    zemin(ACIK); kimlik(22, KOYU, GRI); yaz(M - 1, 60, 560, 90, [('Augmented Reality-Supported', 104, KOYU, KAL), ('Mobile Robot Game', 104, TUR, KAL)], ara=.86)
    e = 322.; h = e / .62; x0, y0 = 11.3, 94; resim(S + '/uc/yigin.png', x0, y0, e, 'Five layers that make one frame of the game'); kose = (.172, .33, .488, .646, .805)
    AD = (('Real room', 'live 360° video from the robot'), ('Markers', 'show where the robot is'), ('Visual odometry', 'follows every movement'), ('Open floor', 'found by a depth model'), ('Virtual race', 'drawn on the real floor'))
    for i, (t, m) in enumerate(AD): y = y0 + h * (1 - kose[i]); x = x0 + e * .942; cizgi(x + 3, y, 352, y, KOYU, 2.5); yaz(359, y - 12, 205, 34, [(f'{i + 1}  {t}', 44, KOYU, KAL), (m, 28, GRI, NOR)], ara=.95)
    resim(S + '/uc/son.jpg', 0, 664, 594, 'All layers together: what the player sees', h=177, ust=.40, altk=1 - .40 - 177 / 594 * 16 / 9)
    uclu(592, KOYU, KOYU, 38, 24, 16)
    kutu(M, 684, 128, 18, KOYU); yaz(M, 684, 128, 18, [('Together: one live game', 30, BEYAZ, KAL)], ORT, dikey=MSO_ANCHOR.MIDDLE)
    kutu(M, 764, 176, 58, KOYU)
    for x, a, c in ((M + 10, '4.6 cm', 'position error (median)'), (M + 98, '0.8°', 'direction error (median)')): yaz(x, 772, 80, 46, [(a, 56, BEYAZ, KAL), (c, 21, AGRI, NOR)], ara=.95)
    kutu(400, 764, 164, 58, KOYU); yaz(410, 764, 92, 58, [('Watch', 34, BEYAZ, KAL), ('the video', 34, BEYAZ, KAL)], dikey=MSO_ANCHOR.MIDDLE, ara=.95); qr(506, 764, 58)
p.core_properties.title = 'Augmented Reality-Supported Mobile Robot Game'; p.core_properties.author = 'Bilal Efe Uysal, İsa Koçan'; p.save(CIK); print(CIK)
