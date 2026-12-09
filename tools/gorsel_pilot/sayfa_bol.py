"""Tek resimdeki parçaları (5 açılık sayfa ya da ızgaradaki nesneler) ayrı resimlere böler.

Kullanım: .venv/bin/python sayfa_bol.py <yaratik> [parça adları...] [--delik-doldur]
  (parça adı verilmezse 5 açı: capraz_on on sag arka sol, verilirse o sayıda parça, örn. at binici bas)
  girdi : resimler/<yaratik>/sayfa/sayfa.png  (okuma sırası: satır satır, soldan sağa)
  çıktı : resimler/<yaratik>/ham/<aci>.png   (kare, gri fon)
          resimler/<yaratik>/alfa/<aci>.png  (kare, saydam fon) + onizleme_<aci>.jpg
Girdi saydamsa (Nano Banana 3 saydam PNG verebiliyor) kendi alfası kullanılır, değilse arka planı
BiRefNet (rembg birefnet-general, MIT) siler. Birbirine değmeyen parçaları bulur, en büyük N parçayı
asıl parça sayar, küçük parçaları (kopuk kuyruk ucu vb.) en yakın asıl parçaya ekler.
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


def fon_rengiyle_tamamla(rgb, rgba, doldur=False):
    """Fon düz tek renkse, fondan belirgin farklı her pikseli de nesne say (BiRefNet bazen bütün bir
    nesneyi kaçırıyor, ör. gri fonda beyaz tuz). Kenarların rengi fon rengi kabul edilir."""
    r = np.asarray(rgb, dtype=np.int16)
    kenar = np.concatenate([r[0], r[-1], r[:, 0], r[:, -1]])
    if kenar.std(axis=0).max() > 12:  # fon düz değil, dokunma
        return rgba
    fark = np.abs(r - np.median(kenar, axis=0)).max(axis=2) > 24
    fark = ndimage.binary_opening(fark, iterations=2)
    if doldur:  # düz dokular (tuz izi gibi) için iç boşlukları doldur. Nesnelerde kulp içi gibi delikler fon kalır.
        fark = ndimage.binary_fill_holes(fark)
    a = np.array(rgba)
    a[..., :3] = r
    a[..., 3] = np.where(fark & (a[..., 3] < 128), 255, a[..., 3])
    return Image.fromarray(a.astype(np.uint8))


def main():
    klasor = os.path.join(KOK, "resimler", sys.argv[1])
    doldur = "--delik-doldur" in sys.argv
    acilar = [a for a in sys.argv[2:] if a != "--delik-doldur"] or ACILAR
    sayfa = Image.open(os.path.join(klasor, "sayfa", "sayfa.png"))
    alfa0 = np.array(sayfa.convert("RGBA"))[..., 3]
    if (alfa0 < 128).mean() > 0.05:  # gerçekten saydam fonlu
        rgba = sayfa.convert("RGBA")
    else:
        rgba = remove(sayfa.convert("RGB"), session=new_session("birefnet-general"), post_process_mask=True)
        rgba = fon_rengiyle_tamamla(sayfa.convert("RGB"), rgba, doldur)
    maske = np.array(rgba)[..., 3] > 128

    etiket, n = ndimage.label(maske)
    boyut = ndimage.sum(maske, etiket, range(1, n + 1))
    merkez = np.array(ndimage.center_of_mass(maske, etiket, range(1, n + 1)))  # (y, x)
    buyukler = list(np.argsort(boyut)[-len(acilar):])
    if len(buyukler) < len(acilar):
        sys.exit("%d ayrı parça bulunamadı, parçalar birbirine değiyor olabilir" % len(acilar))
    # Okuma sırası: merkezleri y'ye göre satırlara ayır (aradaki boşluk parça boyunun yarısından büyükse
    # yeni satır), her satırı x'e göre sırala. Tek satırlı sayfada soldan sağa sıra olur.
    yukseklik = np.median([np.ptp(np.nonzero(etiket == i + 1)[0]) for i in buyukler])
    buyukler.sort(key=lambda i: merkez[i, 0])
    satirlar, satir = [], [buyukler[0]]
    for i in buyukler[1:]:
        if merkez[i, 0] - merkez[satir[-1], 0] > 0.5 * yukseklik:
            satirlar.append(satir)
            satir = []
        satir.append(i)
    satirlar.append(satir)
    buyukler = [i for s in satirlar for i in sorted(s, key=lambda i: merkez[i, 1])]

    for k in ("ham", "alfa"):
        os.makedirs(os.path.join(klasor, k), exist_ok=True)

    for sira, ana in enumerate(buyukler):
        uyeler = [i for i in range(n)
                  if min(buyukler, key=lambda b: np.hypot(*(merkez[b] - merkez[i]))) == ana]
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
