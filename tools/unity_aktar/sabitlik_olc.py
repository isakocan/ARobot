"""Unity kayıt testinin sabitlik ölçümünü (KayitSahnesiDuzeni ARAKI_OLCUM CSV'si) özetler.

    python tools/unity_aktar/sabitlik_olc.py olcum.csv [olcum2.csv ...]

Ölçülenler, yalnız yaratık ekrandayken ve 1,6 m içindeyken:
  - titreme: ekrandaki taban noktasının, kendi ±3 çizim karelik ortalamasından sapması (piksel, 1280 genişlik).
    Robot hareketi düzgün yörüngede kalır, kareden kareye sıçrama titreme sayılır.
  - sıçrama: tek çizim karesinde 8 pikselden büyük ani yer değişimi.
  - kırpışma: görünürlüğün 0,5'in altına inip 1 sn içinde geri çıkması (eşya arkasına gir-çık).
"""
import csv
import sys
from collections import defaultdict

import numpy as np


def ozet(yol):
    s = defaultdict(list)
    for r in csv.DictReader(open(yol, encoding="utf-8")):
        s[r["ad"]].append(r)
    titreme, sicrama, kirp, gorunur_kare, toplam = [], 0, 0, 0, 0
    for ad, rs in s.items():
        sx = np.array([float(r["sx"]) for r in rs]); sy = np.array([float(r["sy"]) for r in rs])
        ok = np.array([r["onde"] == "1" and -100 < float(r["sx"]) < 1380 and float(r["mesafe"]) < 1.6 for r in rs])
        al = np.array([float(r["alfa"]) for r in rs])
        for i in range(3, len(rs) - 3):
            if ok[i - 3:i + 4].all():
                mx = sx[i - 3:i + 4].mean(); my = sy[i - 3:i + 4].mean()
                titreme.append(np.hypot(sx[i] - mx, sy[i] - my))
                if np.hypot(sx[i] - sx[i - 1], sy[i] - sy[i - 1]) > 8 + np.hypot(sx[i - 1] - sx[i - 2], sy[i - 1] - sy[i - 2]):
                    sicrama += 1
        # kırpışma: görünürken (ok) alfa>0.5 -> <0.5 -> >0.5, 30 çizim karesi içinde
        gor = (al > 0.5) & ok
        toplam += int(ok.sum()); gorunur_kare += int(gor.sum())
        i = 1
        while i < len(rs):
            if ok[i] and al[i - 1] > 0.5 and al[i] <= 0.5:
                j = i
                while j < len(rs) and j < i + 30 and al[j] <= 0.5:
                    j += 1
                if j < len(rs) and j < i + 30 and al[j] > 0.5:
                    kirp += 1
                i = j
            i += 1
    t = np.array(titreme)
    sure = toplam / 30.0
    print(f"{yol}\n  titreme px: ortanca {np.median(t):.2f}  %95 {np.percentile(t, 95):.2f}  en çok {t.max():.1f}  ({len(t)} ölçüm)")
    print(f"  ani sıçrama: {sicrama}   eşya arkası kırpışma: {kirp} ({kirp / max(sure, 1e-3) * 60:.1f}/dk)   "
          f"görünür oran: {gorunur_kare / max(toplam, 1):.0%} ({sure:.0f} sn yakın+ekranda)")


for y in sys.argv[1:]:
    ozet(y)
