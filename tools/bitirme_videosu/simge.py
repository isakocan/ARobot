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
