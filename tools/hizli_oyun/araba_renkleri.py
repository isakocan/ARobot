"""Yeni araba renkleri: Kenney colormap.png üzerindeki kasa renk şeridini değiştirip colormap-<ad>.png yazar.
Çalıştır: python tools/hizli_oyun/araba_renkleri.py"""
import os
import numpy as np
from PIL import Image

D = os.path.join(os.path.dirname(__file__), '..', '..', 'unity', 'Assets', 'HizliOyun', 'Varlik', 'Araclar', 'Textures')
A = np.array(Image.open(os.path.join(D, 'colormap.png')).convert('RGB')).astype(float)
KIRMIZI, SARI, MOR, YESIL = (10, 8), (6, 8), (0, 4), (0, 12)      # şeridin sol üst hücresi: 2 x 4 hücre, her hücre 32 piksel
KROM, TAHTA, KOYU = (8, 12), (12, 12), (2, 12)


def h(x): return np.array([x >> 16 & 255, x >> 8 & 255, x & 255], float)


def yaz(ad, *serit):
    r = A.copy()
    for (sx, sy), ust, alt in serit:
        t = np.linspace(0, 1, 128)[:, None, None]
        r[sy * 32:sy * 32 + 128, sx * 32:sx * 32 + 64] = h(ust) * (1 - t) + h(alt) * t
    Image.fromarray(r.astype('uint8')).save(os.path.join(D, f'colormap-{ad}.png'))


yaz('pembe', (SARI, 0xFF9CCB, 0xF0569B))
yaz('buz', (KIRMIZI, 0xD8F6FF, 0x74C6EE), (TAHTA, 0xFFFFFF, 0xBFD9EA))
yaz('gece', (MOR, 0x3A4060, 0x1B1E33), (KROM, 0x59E6FF, 0x1C93C9))
yaz('altin', (SARI, 0xFFDF6B, 0xE79A12), (KROM, 0xFFF0B4, 0xD9A028))
yaz('gecemotoru', (YESIL, 0xFF5470, 0xB3143C), (KROM, 0x5A6078, 0x2A2E42))
