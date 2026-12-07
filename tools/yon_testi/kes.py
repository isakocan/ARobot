"""Gemini'nin 5 açılı yaratık sayfasını ayrı şeffaf PNG'lere böler.

Kullanım: python kes.py resimler/barghest_sayfa.webp barghest
Çıktı: resimler/<ad>_0.png ... <ad>_4.png (soldan sağa: ön, ön çapraz, yan, arka çapraz, arka)
Hepsi aynı yükseklikte kesilir, ayak çizgisi alt kenardır.
"""
import os
import sys

import cv2
import numpy as np

yol, ad = sys.argv[1], sys.argv[2]
img = cv2.imread(yol, cv2.IMREAD_COLOR)
b, g, r = [img[:, :, i].astype(np.int16) for i in range(3)]

# Yeşil arka plan: G, R ve B'den belirgin büyük
yesil = (g - np.maximum(r, b)) > 35
on = ~yesil
on = cv2.morphologyEx(on.astype(np.uint8), cv2.MORPH_OPEN, np.ones((3, 3), np.uint8)).astype(bool)

# Bağlı piksel kümeleri: en büyük 5 küme 5 görünüş, küçük parçalar en yakın görünüşe eklenir
n, etiket, ist, merkez = cv2.connectedComponentsWithStats(on.astype(np.uint8), 8)
sira = sorted(range(1, n), key=lambda j: -ist[j, cv2.CC_STAT_AREA])
ana = sorted(sira[:5], key=lambda j: merkez[j][0])
if len(ana) != 5 or ist[ana[-1], cv2.CC_STAT_AREA] < 5000:
    sys.exit("5 büyük görünüş bulunamadı")
ait = np.zeros(n, int) - 1
for i, j in enumerate(ana):
    ait[j] = i
for j in sira[5:]:
    # en yakın ana kümenin herhangi bir pikseline uzaklık (kaba: kutu merkezleri)
    d = [np.hypot(merkez[j][0] - np.clip(merkez[j][0], ist[a_, 0], ist[a_, 0] + ist[a_, 2]),
                  merkez[j][1] - np.clip(merkez[j][1], ist[a_, 1], ist[a_, 1] + ist[a_, 3])) for a_ in ana]
    if min(d) < 25:
        ait[j] = int(np.argmin(d))
gorunus = ait[etiket]
gorunus[etiket == 0] = -1

satir = on.sum(1) > 2
y0, y1 = int(np.argmax(satir)), int(len(satir) - np.argmax(satir[::-1]))

# Yeşil taşmasını temizle (kenarlarda G'yi R,B'nin üstüne çıkarma)
temiz = img.copy()
gm = np.maximum(r, b)
temiz[:, :, 1] = np.minimum(g, gm + 10).clip(0, 255).astype(np.uint8)

klasor = os.path.dirname(yol)
for i in range(5):
    m = gorunus == i
    yy, xx = np.nonzero(m)
    p = 4
    xa, xb = max(0, xx.min() - p), min(img.shape[1], xx.max() + 1 + p)
    yb = int(yy.max()) + 1
    al = cv2.GaussianBlur(m.astype(np.float32), (3, 3), 0)
    rgba = np.dstack([temiz[y0:yb, xa:xb], (al[y0:yb, xa:xb] * 255).astype(np.uint8)])
    cv2.imwrite(os.path.join(klasor, f"{ad}_{i}.png"), rgba)
    print(i, (xa, xb), rgba.shape)
