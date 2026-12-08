"""Tek resimdeki 5 açılık sayfayı (turnaround) ayrı açılara böler.

Kullanım: .venv/bin/python sayfa_bol.py <yaratik> [parça adları...]
  (parça adı verilmezse 5 açı: capraz_on on sag arka sol, verilirse o sayıda parça, örn. at binici bas)
  girdi : resimler/<yaratik>/sayfa/sayfa.png  (soldan sağa: 3/4 ön, ön, sağ, arka, sol)
  çıktı : resimler/<yaratik>/ham/<aci>.png   (kare, gri fon)
          resimler/<yaratik>/alfa/<aci>.png  (kare, saydam fon) + onizleme_<aci>.jpg
Arka planı BiRefNet (rembg birefnet-general, MIT) siler. Birbirine değmeyen parçaları
bulur, en büyük 5 parçayı açı sayar, küçük parçaları (kopuk kuyruk ucu vb.) en yakın açıya ekler.
"""
import os
import sys

import numpy as np
from PIL import Image
from rembg import new_session, remove
from scipy import ndimage

KOK = os.path.dirname(os.path.abspath(__file__))
ACILAR = ["capraz_on", "on", "sag", "arka", "sol"]
GRI = (128, 128, 128)
PAY = 0.08  # kenar boşluğu, uzun kenara oranla


def kare_yap(resim, kutu, fon):
    x0, y0, x1, y1 = kutu
    parca = resim.crop(kutu)
    kenar = int(max(x1 - x0, y1 - y0) * (1 + 2 * PAY))
    tuval = Image.new(resim.mode, (kenar, kenar), fon)
    tuval.paste(parca, ((kenar - (x1 - x0)) // 2, (kenar - (y1 - y0)) // 2))
    return tuval


def main():
    klasor = os.path.join(KOK, "resimler", sys.argv[1])
    acilar = sys.argv[2:] or ACILAR
    sayfa = Image.open(os.path.join(klasor, "sayfa", "sayfa.png")).convert("RGB")
    rgba = remove(sayfa, session=new_session("birefnet-general"), post_process_mask=True)
    maske = np.array(rgba)[..., 3] > 128

    etiket, n = ndimage.label(maske)
    boyut = ndimage.sum(maske, etiket, range(1, n + 1))
    merkez_x = [c[1] for c in ndimage.center_of_mass(maske, etiket, range(1, n + 1))]
    buyukler = sorted(np.argsort(boyut)[-len(acilar):], key=lambda i: merkez_x[i])
    if len(buyukler) < len(acilar):
        sys.exit("%d ayrı parça bulunamadı, parçalar birbirine değiyor olabilir" % len(acilar))

    for k in ("ham", "alfa"):
        os.makedirs(os.path.join(klasor, k), exist_ok=True)

    for sira, ana in enumerate(buyukler):
        uyeler = [i for i in range(n)
                  if min(buyukler, key=lambda b: abs(merkez_x[b] - merkez_x[i])) == ana]
        bolge = np.isin(etiket, [i + 1 for i in uyeler])
        ys, xs = np.nonzero(bolge)
        kutu = (xs.min(), ys.min(), xs.max() + 1, ys.max() + 1)

        alfa = np.array(rgba).copy()
        alfa[..., 3] = np.where(bolge, alfa[..., 3], 0)
        alfa_resim = kare_yap(Image.fromarray(alfa), kutu, (0, 0, 0, 0))
        ham_resim = Image.alpha_composite(Image.new("RGBA", alfa_resim.size, GRI + (255,)), alfa_resim)

        ad = acilar[sira]
        alfa_resim.save(os.path.join(klasor, "alfa", ad + ".png"))
        ham_resim.convert("RGB").save(os.path.join(klasor, "ham", ad + ".png"))
        onizleme = Image.alpha_composite(Image.new("RGBA", alfa_resim.size, (30, 120, 40, 255)), alfa_resim)
        onizleme.convert("RGB").save(os.path.join(klasor, "alfa", "onizleme_" + ad + ".jpg"))
        print(ad, alfa_resim.size)


if __name__ == "__main__":
    main()
