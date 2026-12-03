"""Basit, yumuşak ışıklı bir hayalet çizimi (RGBA). Dış dosya yok, kodla çizilir."""
import math

import numpy as np
from PIL import Image, ImageDraw, ImageFilter


def hayalet_rgba(gen=360, yuk=440):
    S = 3  # kenar yumuşatma için büyük çiz, küçült
    W, H = gen * S, yuk * S
    govde = Image.new("L", (W, H), 0)
    d = ImageDraw.Draw(govde)
    pay = int(W * 0.14)
    bas_r = (W - 2 * pay) // 2
    cx = W // 2
    ust = int(H * 0.08)
    d.ellipse((cx - bas_r, ust, cx + bas_r, ust + 2 * bas_r), fill=255)
    alt = int(H * 0.84)
    d.rectangle((cx - bas_r, ust + bas_r, cx + bas_r, alt), fill=255)
    # dalgalı etek: alt kenara yarım daireler
    n = 4
    gw = 2 * bas_r / n
    for j in range(n):
        x0 = cx - bas_r + j * gw
        d.ellipse((x0, alt - gw * 0.5, x0 + gw, alt + gw * 0.5), fill=255)

    g = np.asarray(govde, np.float32) / 255.0
    yy, xx = np.mgrid[0:H, 0:W].astype(np.float32)
    # gölgelendirme: sol üstten ışık
    isik = 1.0 - 0.22 * np.clip(((xx - cx * 0.75) ** 2 + (yy - H * 0.25) ** 2) ** 0.5 / (W * 0.8), 0, 1)
    renk = np.stack([238 * isik, 244 * isik, 255 * np.ones_like(isik)], -1)
    # alt kısım saydamlaşır
    saydam = np.clip(1.0 - (yy - H * 0.55) / (H * 0.45) * 0.45, 0.5, 1.0)
    alfa = g * 0.9 * saydam

    img = np.dstack([renk, alfa * 255]).clip(0, 255).astype(np.uint8)
    im = Image.fromarray(img, "RGBA")
    yuz = ImageDraw.Draw(im)
    gz_y = ust + bas_r * 0.95
    for sx in (-1, 1):
        ex = cx + sx * bas_r * 0.36
        yuz.ellipse((ex - bas_r * 0.13, gz_y - bas_r * 0.2, ex + bas_r * 0.13, gz_y + bas_r * 0.2), fill=(28, 32, 52, 255))
        yuz.ellipse((ex - bas_r * 0.05 + sx * 2, gz_y - bas_r * 0.13, ex + bas_r * 0.02 + sx * 2, gz_y - bas_r * 0.05), fill=(255, 255, 255, 230))
    ay = gz_y + bas_r * 0.42
    yuz.ellipse((cx - bas_r * 0.11, ay - bas_r * 0.08, cx + bas_r * 0.11, ay + bas_r * 0.14), fill=(28, 32, 52, 235))
    for sx in (-1, 1):
        ex = cx + sx * bas_r * 0.6
        yuz.ellipse((ex - bas_r * 0.12, gz_y + bas_r * 0.22, ex + bas_r * 0.12, gz_y + bas_r * 0.34), fill=(255, 170, 190, 90))

    # dış parıltı
    parilti = govde.filter(ImageFilter.GaussianBlur(W * 0.045))
    p = np.asarray(parilti, np.float32) / 255.0 * 0.55
    glow = np.dstack([np.full_like(p, 170), np.full_like(p, 215), np.full_like(p, 255), p * 255]).astype(np.uint8)
    taban = Image.fromarray(glow, "RGBA")
    taban.alpha_composite(im)
    return np.asarray(taban.resize((gen, yuk), Image.LANCZOS))


if __name__ == "__main__":
    import os
    import sys
    a = hayalet_rgba()
    Image.fromarray(a, "RGBA").save(sys.argv[1] if len(sys.argv) > 1 else os.path.join(os.path.dirname(__file__), "cikti", "hayalet.png"))
