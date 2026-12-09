"""Dullahan'ın ayrı üretilen parçalarını (at, binici, baş) tek sahnede birleştirir, önizleme içindir.

Her parça TRELLIS'ten birim kutuya ölçekli çıkıyor, gerçek oranlar elle verilir.
Binici ayakta üretildi, oturuş iskeletle gelecek. Burada kalçası eyere oturtulur, bacakları atın gövdesinde kalır.
Kullanım: .venv/bin/python dullahan_birlestir.py  -> modeller/dullahan_birlesik.glb
"""
import os

import numpy as np
import trimesh

K = os.path.join(os.path.dirname(os.path.abspath(__file__)), "modeller")
AT_BOY, BINICI_BOY, BAS_BOY = 2.3, 1.55, 0.30  # metre: başı kalkık at, başsız binici, baş
KALCA = 0.47  # binicinin kalçası, boyunun alttan oranı


def yukle(ad):
    return trimesh.load(os.path.join(K, ad + ".glb"), force="scene")


def tasi(sahne, olcek, yer):
    """Sahneyi ölçekler, alt-orta noktasını yer'e taşır (glTF: Y yukarı)."""
    sahne = sahne.copy()
    sahne.apply_scale(olcek)
    b = sahne.bounds
    alt_orta = np.array([(b[0, 0] + b[1, 0]) / 2, b[0, 1], (b[0, 2] + b[1, 2]) / 2])
    sahne.apply_translation(np.asarray(yer) - alt_orta)
    return sahne


at, binici, bas = yukle("dullahan_at"), yukle("dullahan_binici"), yukle("dullahan_bas")
m = AT_BOY / at.extents[1]  # metre başına birim, atın boyundan
at = tasi(at, 1.0, [0, 0, 0])

# Eyer: atın orta bölümündeki (boyunun ortası) en yüksek nokta.
v = at.to_mesh().vertices
orta = np.abs(v[:, 2] - np.median(v[:, 2])) < 0.06 * at.extents[2]
eyer_y = v[orta, 1].max()
eyer_z = np.median(v[:, 2])

binici_olcek = (BINICI_BOY / m) / binici.extents[1]
binici = tasi(binici, binici_olcek, [0, eyer_y - KALCA * BINICI_BOY / m, eyer_z])

bas_olcek = (BAS_BOY / m) / bas.extents[1]
bb = binici.bounds
bas = tasi(bas, bas_olcek, [bb[1, 0] + 0.02, bb[0, 1] + 0.5 * (bb[1, 1] - bb[0, 1]), eyer_z])

birlesik = trimesh.Scene()
for s in (at, binici, bas):
    birlesik.add_geometry(s.dump())
cikti = os.path.join(K, "dullahan_birlesik.glb")
birlesik.export(cikti)
print(cikti, "eyer_y", round(eyer_y, 3))
