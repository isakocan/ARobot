"""TRELLIS'in bazı eşyaların altına ürettiği düz zemin plakasını keser.

Kullanım: .venv/bin/python zemin_kes.py <ad> [<ad> ...]   (modeller/<ad>.glb üzerine yazar)
Alttaki ince dilimde, gövdenin taban yarıçapından dışarı taşan yüzleri siler. Plakanın gövde altında
kalan kısmı taban kapağı olarak kalır.
"""
import os
import sys

import numpy as np
import trimesh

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
        merkez = govde[:, [0, 2]].mean(axis=0)
        r = np.linalg.norm(govde[:, [0, 2]] - merkez, axis=1).max() * PAY
        orta = v[m.faces].mean(axis=1)
        uzak = np.linalg.norm(orta[:, [0, 2]] - merkez, axis=1) > r
        sil = (orta[:, 1] < y0 + DILIM * h) & uzak
        m.update_faces(~sil)
        m.remove_unreferenced_vertices()
        print(f"{ad}: {sil.sum()} yüz silindi, kalan {len(m.faces)}, taban yarıçapı {r:.3f}")
    sahne.export(yol)
