"""Teknoloji simgelerini (Simple Icons, CC0, svg) beyaz saydam png yapar.  <ortam>/python tools/bitirme_videosu/simge.py <klasör>"""
import sys, glob
import numpy as np
from svgelements import SVG, Path, Matrix
from PIL import Image, ImageDraw, ImageChops
B = 1600
for f in glob.glob(sys.argv[1] + '/*.svg'):
    m = Image.new('1', (B, B), 0)
    for p in SVG.parse(f).elements():
        if not isinstance(p, Path): continue
        for a in p.as_subpaths():
            a = Path(a); n = max(400, 60 * len(a)); q = Image.new('1', (B, B), 0); ImageDraw.Draw(q).polygon([(z.x, z.y) for z in (a.point(t) * Matrix(f'scale({B / 24})') for t in np.linspace(0, 1, n))], fill=1); m = ImageChops.logical_xor(m, q)
    a = m.convert('L').resize((400, 400), Image.LANCZOS); i = Image.new('RGBA', (400, 400), (255, 255, 255, 0)); i.putalpha(a); i.save(f[:-3] + 'png')
# logosu olmayan yöntemler için aynı sadelikte üç simge
def yazdir(ad, a): i = Image.new('RGBA', (400, 400), (255, 255, 255, 0)); i.putalpha(a.resize((400, 400), Image.LANCZOS)); i.save(f'{sys.argv[1]}/{ad}.png')
def bos(): a = Image.new('L', (800, 800), 0); return a, ImageDraw.Draw(a)
a, d = bos()                       # gerçek işaret deseni (4x4, 1 numara)
for y, r in enumerate([[1, 1, 1, 1, 1, 1], [1, 1, 1, 1, 1, 1], [1, 0, 0, 0, 0, 1], [1, 0, 1, 1, 0, 1], [1, 0, 1, 0, 1, 1], [1, 1, 1, 1, 1, 1]]):
    for x, k in enumerate(r):
        if k: d.rectangle((70 + x * 110, 70 + y * 110, 70 + x * 110 + 109, 70 + y * 110 + 109), fill=255)
yazdir('aruco', a); a, d = bos()    # kayan noktalar
for y, x0, x1 in ((170, 110, 540), (400, 230, 660), (630, 110, 540)): d.ellipse((x0 - 60, y - 60, x0 + 60, y + 60), fill=255); d.rectangle((x0, y - 20, x1 - 40, y + 20), fill=255); d.polygon([(x1 + 70, y), (x1 - 60, y - 90), (x1 - 60, y + 90)], fill=255)
yazdir('odometri', a); a, d = bos() # yakına geldikçe parlayan kuşaklar
for i, g in enumerate((70, 115, 170, 255)): d.rectangle((240 - i * 60, 90 + i * 165, 560 + i * 60, 90 + i * 165 + 125), fill=g)
yazdir('midas', a)
