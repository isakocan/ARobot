"""İngilizce poster (A1 dikey, PPTX). Önce poster_gorsel.py çalışır. QR için:  --link https://...   (yoksa yerine işaretli boş kutu konur)
  <ortam>/python tools/bitirme_videosu/poster.py <görsel klasörü> <çıktı.pptx> [--link URL]"""
import sys, io
from pptx import Presentation
from pptx.util import Mm, Pt
from pptx.dml.color import RGBColor
from pptx.enum.shapes import MSO_SHAPE, MSO_CONNECTOR
from pptx.enum.text import PP_ALIGN, MSO_ANCHOR
from pptx.oxml.ns import qn
G, CIK = sys.argv[1], sys.argv[2]; LINK = sys.argv[sys.argv.index('--link') + 1] if '--link' in sys.argv else ''
KOYU, ACIK, YAZI_, GRI, TUR, BEYAZ = [RGBColor(*c) for c in ((14, 15, 18), (246, 246, 244), (24, 25, 29), (104, 107, 116), (255, 138, 31), (255, 255, 255))]
KAL, NOR = 'Bahnschrift SemiBold Condensed', 'Bahnschrift SemiCondensed'
p = Presentation(); p.slide_width, p.slide_height = Mm(594), Mm(841); s = p.slides.add_slide(p.slide_layouts[6]); s.background.fill.solid(); s.background.fill.fore_color.rgb = ACIK
def kutu(x, y, w, h, r, sekil=MSO_SHAPE.RECTANGLE):
    k = s.shapes.add_shape(sekil, Mm(x), Mm(y), Mm(w), Mm(h)); k.fill.solid(); k.fill.fore_color.rgb = r; k.line.fill.background(); k.shadow.inherit = False; return k
def yaz(x, y, w, h, satirlar, hiza=PP_ALIGN.LEFT, ara=1., dikey=MSO_ANCHOR.TOP):
    "satirlar: [(metin, punto, renk, yazı tipi)] her biri ayrı satır"
    t = s.shapes.add_textbox(Mm(x), Mm(y), Mm(w), Mm(h)); f = t.text_frame; f.word_wrap = True; f.margin_left = f.margin_right = f.margin_top = f.margin_bottom = 0; f.vertical_anchor = dikey
    for i, (m, b, r, yt) in enumerate(satirlar):
        q = f.paragraphs[0] if i == 0 else f.add_paragraph(); q.alignment = hiza; q.line_spacing = ara; u = q.add_run(); u.text = m; u.font.size = Pt(b); u.font.color.rgb = r; u.font.name = yt; u._r.get_or_add_rPr().set('lang', 'en-US')
        for e in ('a:ea', 'a:cs'): n = u._r.get_or_add_rPr().makeelement(qn(e), {'typeface': yt}); u._r.get_or_add_rPr().append(n)
    return t
def resim(ad, x, y, w, h, alt): r = s.shapes.add_picture(f'{G}/{ad}', Mm(x), Mm(y), Mm(w), Mm(h)); r._element.nvPicPr.cNvPr.set('descr', alt); return r
def ok(x0, y0, x1, y1, r=TUR, kal=5., uc=True):
    c = s.shapes.add_connector(MSO_CONNECTOR.STRAIGHT, Mm(x0), Mm(y0), Mm(x1), Mm(y1)); st = c._element.find(qn('p:style')); c._element.remove(st) if st is not None else None; c.line.color.rgb = r; c.line.width = Pt(kal)
    if uc: ln = c.line._get_or_add_ln(); ln.append(ln.makeelement(qn('a:tailEnd'), {'type': 'triangle', 'w': 'med', 'len': 'med'}))
M = 30; IC = 594 - 2 * M
# başlık
kutu(0, 0, 594, 166, KOYU); resim('logo.png', M, 22, 32, 32, 'Yildiz Technical University')
yaz(M + 40, 25, 240, 30, [('Yıldız Technical University', 30, BEYAZ, KAL), ('Department of Computer Engineering', 25, RGBColor(170, 172, 180), NOR)])
yaz(300, 25, 264, 34, [('Bilal Efe Uysal 22011031    İsa Koçan 22011056', 27, BEYAZ, KAL), ('Advisor: Asst. Prof. Dr. Furkan Çakmak', 25, RGBColor(170, 172, 180), NOR)], PP_ALIGN.RIGHT)
yaz(M - 1, 66, IC + 10, 80, [('Augmented Reality-Supported', 112, BEYAZ, KAL), ('Mobile Robot Game', 112, TUR, KAL)], ara=.86)
yaz(364, 111, 200, 36, [('Drive a real robot.', 40, BEYAZ, NOR), ('Race in a virtual world.', 40, BEYAZ, NOR)], PP_ALIGN.RIGHT)
# büyük görsel
resim('kahraman.jpg', 0, 160, 594, 290, 'The same moment: the real room on the left, the game on the right')
# sorun, çözüm, etki
Y = 470; GEN = (IC - 2 * 21) / 3
for i, (b, m) in enumerate((('Problem', 'In most AR games, only the player moves in the real world. We wanted to drive a real robot. But the game must know where the robot is, and GPS does not work indoors.'),
                            ('Solution', 'One 360° camera and a few printed markers. The app finds the robot from its video and draws the game around it.'),
                            ('Expected impact', 'An ordinary room becomes a place to play, with low-cost hardware. The same method could also guide other small robots indoors.'))):
    yaz(M + i * (GEN + 21), Y, GEN, 90, [(b, 48, YAZI_, KAL)]); yaz(M + i * (GEN + 21), Y + 21, GEN, 70, [(m, 27, YAZI_, NOR)], ara=1.02)
# akış
Y = 561; yaz(M, Y, 300, 20, [('How it works', 48, YAZI_, KAL)]); A = [('a_robot.jpg', '1  Robot', 'sends live 360° video'), ('a_isaret.jpg', '2  Markers', 'show where the robot is'), ('a_odo.jpg', '3  Visual odometry', 'follows every movement'), ('a_derin.jpg', '4  Depth', 'finds the open floor'), ('a_oyun.jpg', '5  Game', 'is drawn on the real floor')]
bos = 13; w = (IC - 4 * bos) / 5; h = w * .75; y = Y + 23
for i, (g, b, m) in enumerate(A):
    x = M + i * (w + bos); resim(g, x, y, w, h, b[3:]); yaz(x, y + h + 4, w + 6, 26, [(b, 31, YAZI_, KAL), (m, 24, GRI, NOR)])
    if i < 4: ok(x + w + 1.5, y + h / 2, x + w + bos - 1.5, y + h / 2)
yy = y + h + 41; xa, xb = M + w / 2, M + 4 * (w + bos) + w / 2; ok(xb, yy - 7, xb, yy, uc=False); ok(xb, yy, xa, yy, uc=False); ok(xa, yy, xa, yy - 7); k = kutu(297 - 71, yy - 6, 142, 12, ACIK); yaz(297 - 71, yy - 6, 142, 12, [('Driving commands go back to the robot', 24, YAZI_, KAL)], PP_ALIGN.CENTER, dikey=MSO_ANCHOR.MIDDLE)
# sonuçlar + QR
kutu(0, 736, 594, 105, KOYU); acik = RGBColor(170, 172, 180)
for i, (a, b, c) in enumerate((('4.6 cm', 'position error (median),', 'accurate enough for a real race'), ('0.8°', 'direction error (median),', 'so the game stays on the floor'), ('1 camera', 'finds the robot,', 'no extra position sensor'))):
    yaz(M + (0, 146, 286)[i], 744, 150, 60, [(a, 84, BEYAZ, KAL), (b, 26, BEYAZ, NOR), (c, 26, acik, NOR)])
# kullanılan teknolojiler: başlıksız, sayılarla QR arasını eşit aralıkla dolduran logolar
tek = (('unity', 'Unity', 24), ('csharp', 'C#', 11), ('cplusplus', 'C++', 16), ('python', 'Python', 28), ('opencv', 'OpenCV', 32), ('nvidia', 'NVIDIA Jetson', 58)); ara = (594 - 2 * M - 72 - 26 - sum(18 + w for *_, w in tek)) / (len(tek) - 1); gx = M
for g, b, w in tek: resim(f'simge/{g}.png', gx, 815, 14, 14, b); yaz(gx + 18, 815, w + 14, 14, [(b, 26, acik, NOR)], dikey=MSO_ANCHOR.MIDDLE); gx += 18 + w + ara
q = 72; x, y = 594 - M - q, 748; kutu(x, y, q, q, BEYAZ)
if LINK:
    import segno; b = io.BytesIO(); segno.make(LINK, error='m').save(b, kind='png', scale=20, border=2); b.seek(0); r = s.shapes.add_picture(b, Mm(x), Mm(y), Mm(q), Mm(q)); r.name = 'QR'
else: yaz(x, y, q, q, [('QR', 60, GRI, KAL), ('video link goes here', 22, GRI, NOR)], PP_ALIGN.CENTER, dikey=MSO_ANCHOR.MIDDLE)
yaz(x - 10, 821, q + 10, 12, [('Watch the video', 26, BEYAZ, KAL)], PP_ALIGN.RIGHT); p.core_properties.title = 'Augmented Reality-Supported Mobile Robot Game'; p.core_properties.author = 'Bilal Efe Uysal, İsa Koçan'; p.save(CIK); print(CIK)
