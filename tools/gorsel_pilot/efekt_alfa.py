"""Siyah fonlu efekt resimlerini (Gemini) saydam PNG'ye çevirir.

Siyah = görünmez: alfa parlaklıktan çıkar, renk alfaya bölünür (ön-çarpımsız), kenar gürültüsü kesilir.
Kullanım: .venv/bin/python efekt_alfa.py  -> resimler/efekt/ham/*.png -> resimler/efekt/*.png (512 px)
"""
import glob
import os

import numpy as np
from PIL import Image

KOK = os.path.dirname(os.path.abspath(__file__))
GIRDI = os.path.join(KOK, "resimler", "efekt", "ham")
CIKTI = os.path.join(KOK, "resimler", "efekt")
ESIK = 0.04  # bunun altındaki parlaklık (JPEG gürültüsü) tamamen saydam


def main():
    for yol in sorted(glob.glob(os.path.join(GIRDI, "*.png"))):
        rgb = np.asarray(Image.open(yol).convert("RGB")).astype(np.float32) / 255
        a = rgb.max(axis=2)
        a = np.clip((a - ESIK) / (1 - ESIK), 0, 1)
        renk = np.where(a[..., None] > 1e-3, rgb / np.maximum(rgb.max(axis=2, keepdims=True), 1e-3), 0)
        out = np.dstack([renk, a])
        im = Image.fromarray((out * 255 + 0.5).astype(np.uint8), "RGBA").resize((512, 512), Image.LANCZOS)
        im.save(os.path.join(CIKTI, os.path.basename(yol)))
        print(os.path.basename(yol), "tamam")


if __name__ == "__main__":
    main()
