"""TRELLIS'in bazı eşyaların altına ürettiği düz zemin plakasını keser.

Kullanım: .venv/bin/python zemin_kes.py <ad> [<ad> ...]   (modeller/<ad>.glb üzerine yazar)
Alttaki ince dilimde, gövdenin taban izinin (dışbükey çokgen, biraz büyütülmüş) dışına taşan yüzleri siler. Plakanın gövde altında
kalan kısmı taban kapağı olarak kalır.
"""
import os
import sys

import numpy as np
import trimesh
from matplotlib.path import Path
from scipy.spatial import ConvexHull

KLASOR = os.path.join(os.path.dirname(os.path.abspath(__file__)), "modeller")
DILIM = 0.06    # plakanın arandığı alt dilim, boya oranla
PAY = 1.1       # taban yarıçapına pay

for ad in sys.argv[1:]:
    yol = os.path.join(KLASOR, ad + ".glb")
    sahne = trimesh.load(yol, force="scene")
    for anahtar, m in sahne.geometry.items():
        v = m.vertices
        y = v[:, 1]; y0, h = y.min(), np.ptp(y)
        govde = v[(y > y0 + DILIM * h) & (y < y0 + 0.2 * h)]
        iz = govde[:, [0, 2]]
        merkez = iz.mean(axis=0)
        kose = iz[ConvexHull(iz).vertices]
        cokgen = Path(merkez + (kose - merkez) * PAY)
        orta = v[m.faces].mean(axis=1)
        uzak = ~cokgen.contains_points(orta[:, [0, 2]])
        r = np.linalg.norm(kose - merkez, axis=1).max()
        sil = (orta[:, 1] < y0 + DILIM * h) & uzak
        m.update_faces(~sil)
        m.remove_unreferenced_vertices()
        print(f"{ad}: {sil.sum()} yüz silindi, kalan {len(m.faces)}, taban yarıçapı {r:.3f}")
    sahne.export(yol)
