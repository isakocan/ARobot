"""Gri fonlu resimlerin arka planını BiRefNet ile siler (rembg, birefnet-general, MIT).

Kullanım: .venv/bin/python arka_plan_sil.py               -> resimler/ham/*.png  ->  resimler/alfa/*.png (Barghest)
          .venv/bin/python arka_plan_sil.py <yaratik>    -> resimler/<yaratik>/ham  ->  resimler/<yaratik>/alfa
Not: rembg'nin varsayılan modeli ticari-dışı, bu yüzden model adı açıkça verilir.
"""
import glob
import os
import sys

from PIL import Image
from rembg import new_session, remove

KOK = os.path.dirname(os.path.abspath(__file__))
KLASOR = os.path.join(KOK, "resimler", *sys.argv[1:2])
GIRDI = os.path.join(KLASOR, "ham")
CIKTI = os.path.join(KLASOR, "alfa")


def main():
    os.makedirs(CIKTI, exist_ok=True)
    oturum = new_session("birefnet-general")
    for yol in sorted(glob.glob(os.path.join(GIRDI, "*.png"))):
        ad = os.path.basename(yol)
        resim = Image.open(yol).convert("RGB")
        sonuc = remove(resim, session=oturum, post_process_mask=True)
        sonuc.save(os.path.join(CIKTI, ad))
        # Kontrol için koyu fon üstüne birleştirilmiş önizleme
        fon = Image.new("RGBA", sonuc.size, (30, 120, 40, 255))
        Image.alpha_composite(fon, sonuc).convert("RGB").save(os.path.join(CIKTI, "onizleme_" + ad.replace(".png", ".jpg")))
        print(ad, "tamam")


if __name__ == "__main__":
    main()
