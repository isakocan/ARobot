"""Gerçek oda kaydı + metrik derinlik + 3B yaratık + Stillhouse shader & HUD oynanış demosu.

Unity'deki `StillhouseYapayKaranlik.shader` matematiğini birebir NumPy ile gerçek `oda_15fps`
kaydı ve `tools/sim_ortme/cikti/gercek/onbellek.npz` derinlik haritası üzerinde uygular;
Blender Workbench ile çizilen animasyonlu 3B yaratığı (`karakoncolos_kod.glb`) zemine gölgeyle
oturtur ve sadeleştirilmiş iki durumlu Stillhouse telefon HUD'u (+ 0.25x ağır çekim ALETLER
çemberi) ile `cikti/stillhouse_oynanis_demo.mp4` videosunu üretir.

Kullanım:
  taskpolicy -c background tools/gorsel_pilot/.venv/bin/python tools/yon_testi/oynanis_demo.py
"""
import json
import math
import os
import subprocess
import sys
import tempfile

import cv2
import numpy as np
from PIL import Image, ImageDraw, ImageFont

BURA = os.path.dirname(os.path.abspath(__file__))
KOK = os.path.abspath(os.path.join(BURA, "..", ".."))
sys.path.insert(0, os.path.join(BURA, "..", "hareketli_nesne"))
import hat  # noqa: E402
import yaratik  # noqa: E402

MODEL = os.path.join(KOK, "tools/gorsel_pilot/iskelet/insansi_cikti/karakoncolos_kod.glb")
DERINLIK_NPZ = os.path.join(KOK, "tools/sim_ortme/cikti/gercek/onbellek.npz")
ON_ISLE_NPZ = os.path.join(KOK, "tools/hareketli_nesne/cikti/on_isle.npz")
IKON_DIR = os.path.join(KOK, "unity/Assets/_Project/UI/Stillhouse/Ikonlar")
CIKTI_MP4 = os.path.join(BURA, "cikti", "stillhouse_oynanis_demo.mp4")
KARSILASTIRMA_PNG = os.environ.get("KARSILASTIRMA_PNG", "")

BLENDER = "/opt/homebrew/bin/blender"
BAS, SON = 175, 360
YARATIK_BOY = 0.27
GOLGE = (0.15, 0.09)
OUT_W, OUT_H = 1280, 760
FPS = 15

# Fontlar (macOS Türkçe destekli)
FONT_BOLD = "/System/Library/Fonts/Supplemental/Arial Bold.ttf"
FONT_REG = "/System/Library/Fonts/Supplemental/Arial.ttf"
FONT_MONO = "/System/Library/Fonts/SFNSMono.ttf"


def font_yukle(yol, boy):
    try:
        return ImageFont.truetype(yol, boy)
    except OSError:
        return ImageFont.load_default()


def blender_vec(v):
    return [float(v[0]), float(v[2]), float(v[1])]


def robottan_dunyaya(v, yaw_deg):
    th = math.radians(yaw_deg)
    c, s = math.cos(th), math.sin(th)
    return np.array([v[0] * c + v[2] * s, v[1], -v[0] * s + v[2] * c])


def golge_maskesi(h, w, px, pz, psi, boy, rx, rz, ryaw):
    o = boy / 0.25
    F = np.array([math.sin(psi), math.cos(psi)])
    S = np.array([F[1], -F[0]])
    t = np.linspace(0, 2 * math.pi, 40, endpoint=False)
    P = [
        (
            px + GOLGE[0] * o * math.cos(a) * F[0] + GOLGE[1] * o * math.sin(a) * S[0],
            0.0,
            pz + GOLGE[0] * o * math.cos(a) * F[1] + GOLGE[1] * o * math.sin(a) * S[1],
        )
        for a in t
    ]
    Pc = hat.dunya_kamera(P, rx, rz, ryaw)
    if not (Pc[:, 2] > 0.05).all():
        return np.zeros((h, w, 1), dtype=np.float32)
    uv = hat.kamera_piksel(Pc)
    m = np.zeros((h, w), np.uint8)
    cv2.fillPoly(m, [np.round(uv).astype(np.int32)], 255)
    return cv2.GaussianBlur(m, (0, 0), 5).astype(np.float32)[..., None] / 255.0 * 0.62


def anim_sec(v):
    return "Idle" if v < 0.07 else ("Walk" if v < 0.30 else "Run")


def smoothstep(e0, e1, x):
    if e1 == e0:
        return np.zeros_like(x, dtype=np.float32) if isinstance(x, np.ndarray) else 0.0
    t = np.clip((x - e0) / (e1 - e0), 0.0, 1.0)
    return t * t * (3.0 - 2.0 * t)


def yapay_karanlik_shader(
    bgr_u8,
    depth_m,
    *,
    karanlik=0.92,
    ortam_isik=0.085,
    far_acik=1.0,
    far_siddet=1.75,
    far_menzil=2.9,
    far_ic_aci=15.0,
    far_dis_aci=34.0,
    far_merkez=(0.50, 0.56),  # görüntü koordinatı (y aşağı): biraz aşağı bakar
    derinlik_sis=0.38,
    golge_siddet=0.55,
    vinyet=0.42,
    bugu=0.0,
    parazit=0.0,
    zaman=0.0,
):
    """StillhouseYapayKaranlik.shader'ın birebir NumPy karşılığı."""
    h, w = bgr_u8.shape[:2]
    rgb = bgr_u8[:, :, ::-1].astype(np.float32) / 255.0
    d = np.clip(depth_m.astype(np.float32), 0.15, 8.0)

    # Hafif derinlik yumuşatma (MiDaS pürüzünü giderir, kenarı korur)
    d_s = cv2.GaussianBlur(d, (5, 5), 1.0)

    # 1) Yapay karanlık tabanı (gündüz beyaz duvarları doğal gece gölgesine çeker)
    koyu_baz = np.power(np.maximum(rgb, 1e-4), 1.35)
    luma = 0.299 * koyu_baz[:, :, 0] + 0.587 * koyu_baz[:, :, 1] + 0.114 * koyu_baz[:, :, 2]
    gece_renk = np.array([0.09, 0.15, 0.27], dtype=np.float32)
    gece_baz = (koyu_baz * 0.60 + luma[..., None] * 0.40) * gece_renk * 1.65
    uzak_kararma = np.exp(-0.42 * np.maximum(d_s - 0.5, 0.0))
    karanlik_renk = gece_baz * (ortam_isik * (0.30 + 0.70 * uzak_kararma))[..., None]

    # 2) Derinlik farkında 3B robot farı
    far_katki = np.zeros_like(rgb)
    if far_acik > 0.001:
        u = np.linspace(0.0, 1.0, w, dtype=np.float32)[None, :]
        v = np.linspace(0.0, 1.0, h, dtype=np.float32)[:, None]
        yarim_x = math.tan(math.radians(95.0 * 0.5))
        yarim_y = yarim_x / (w / float(h))
        dx_uv = u - far_merkez[0]
        dy_uv = v - far_merkez[1]
        rx = dx_uv * 2.0 * yarim_x
        ry = dy_uv * 2.0 * yarim_y
        cos_aci = 1.0 / np.sqrt(rx * rx + ry * ry + 1.0)

        cos_ic = math.cos(math.radians(far_ic_aci))
        cos_dis = math.cos(math.radians(far_dis_aci))
        koni = smoothstep(cos_dis, cos_ic, cos_aci)
        sacilim = smoothstep(math.cos(math.radians(56.0)), math.cos(math.radians(18.0)), cos_aci) * 0.24

        mesafe_zayif = 1.0 / (1.0 + 0.58 * d_s * d_s)
        menzil_maske = 1.0 - smoothstep(far_menzil * 0.65, far_menzil * 1.25, d_s)

        # Ekran-uzayı 3 örnekli derinlik gölgesi (öndeki cisim arkaya gölge düşürür)
        golge = np.ones((h, w), dtype=np.float32)
        cx_px, cy_px = far_merkez[0] * (w - 1), far_merkez[1] * (h - 1)
        gx, gy = np.meshgrid(np.arange(w, dtype=np.float32), np.arange(h, dtype=np.float32))
        for k in (1, 2, 3):
            sx = np.clip(np.round(gx + (cx_px - gx) * (0.045 * k)).astype(np.int32), 0, w - 1)
            sy = np.clip(np.round(gy + (cy_px - gy) * (0.045 * k)).astype(np.int32), 0, h - 1)
            fark_d = d_s - d_s[sy, sx]
            golge *= 1.0 - smoothstep(0.14, 0.55, fark_d) * (0.32 * golge_siddet)

        # Yüzey eğimi (kameraya bakan yüzey biraz daha belirgin ışık alır)
        grad_x = np.roll(d_s, -2, axis=1) - d_s
        grad_y = np.roll(d_s, -2, axis=0) - d_s
        egim = 1.0 / (1.0 + 4.5 * (grad_x * grad_x + grad_y * grad_y))
        yuzey = 0.72 + 0.28 * egim

        toplam_isik = (koni + sacilim) * mesafe_zayif * menzil_maske * golge * yuzey * far_siddet * far_acik
        far_renk = np.array([1.0, 0.90, 0.72], dtype=np.float32)
        far_katki = rgb * far_renk * toplam_isik[..., None]

    gece_sonuc = karanlik_renk + far_katki

    # 3) Uzaklık sisi
    sis = smoothstep(1.6, 5.2, d_s) * derinlik_sis
    sis_renk = gece_renk * 0.09
    gece_sonuc = gece_sonuc * (1.0 - sis[..., None]) + sis_renk * sis[..., None]

    # 4) Gündüz <-> yapay karanlık
    renk = rgb * (1.0 - karanlik) + gece_sonuc * karanlik

    # 5) Lens vinyeti & soğuk buğu
    nx = np.linspace(-1.0, 1.0, w, dtype=np.float32)[None, :]
    ny = np.linspace(-1.0, 1.0, h, dtype=np.float32)[:, None]
    r2 = nx * nx + ny * ny
    renk *= (1.0 - np.clip(r2 * 0.45, 0.0, 1.0) * vinyet * karanlik)[..., None]

    if bugu > 0.01:
        kenar = smoothstep(0.42, 1.38, r2) * bugu
        buz = np.array([0.58, 0.78, 0.90], dtype=np.float32)
        renk = renk * (1.0 - kenar[..., None] * 0.42) + buz * (kenar[..., None] * 0.42)

    if parazit > 0.01:
        rng = np.random.default_rng(int(zaman * 30) + 7)
        kum = (rng.random((h, w), dtype=np.float32) - 0.5) * 0.24 * parazit
        renk = renk + kum[..., None]

    out = np.clip(renk * 255.0, 0, 255).astype(np.uint8)
    return out[:, :, ::-1]  # BGR


def ikonlari_yukle():
    adlar = {
        "mum": "alet_mum.png",
        "tuz": "alet_tuz.png",
        "diyapazon": "alet_diyapazon.png",
        "termos": "yakala_termos.png",
        "fanus": "yakala_fanus.png",
        "ayna": "yakala_ayna.png",
    }
    ikonlar = {}
    for k, dosya in adlar.items():
        yol = os.path.join(IKON_DIR, dosya)
        if os.path.exists(yol):
            ikonlar[k] = Image.open(yol).convert("RGBA")
    return ikonlar


def yuvarlak_kutu(draw, bbox, r, fill, outline=None, width=1):
    draw.rounded_rectangle(bbox, radius=r, fill=fill, outline=outline, width=width)


def metin_ortala(draw, cx, cy, metin, font, fill):
    bb = draw.textbbox((0, 0), metin, font=font)
    tw, th = bb[2] - bb[0], bb[3] - bb[1]
    draw.text((cx - tw / 2, cy - th / 2 - bb[1] * 0.35), metin, font=font, fill=fill)


def hud_ciz(
    bgr_u8,
    *,
    ikonlar,
    batarya=84,
    sicaklik=11.0,
    tilsim_parla=0.0,
    far_acik=False,
    cember_acik=0.0,
    secili_dilim=3,  # TERMOS
    termos_hazir=False,
    faz_etiket="",
    zaman=0.0,
    joy_dx=0.0,
    joy_dy=0.0,
):
    """Onaylı iki durumlu sade Stillhouse telefon HUD'u (1280x760)."""
    img = Image.fromarray(bgr_u8[:, :, ::-1]).convert("RGBA")
    katman = Image.new("RGBA", (OUT_W, OUT_H), (0, 0, 0, 0))
    d = ImageDraw.Draw(katman)

    f_stat = font_yukle(FONT_BOLD, 20)
    f_btn = font_yukle(FONT_BOLD, 17)
    f_kucuk = font_yukle(FONT_BOLD, 14)
    f_etiket = font_yukle(FONT_REG, 15)
    f_baslik = font_yukle(FONT_BOLD, 20)

    # --- 1) SOL ÜST: Tek şeffaf şerit (Pil | Sinyal | °C | Tılsım) ---
    yuvarlak_kutu(d, (24, 22, 412, 68), 23, fill=(14, 18, 24, 158), outline=(255, 255, 255, 42), width=1)
    # Pil ikonu
    d.rounded_rectangle((42, 37, 68, 53), radius=3, outline=(235, 238, 242, 230), width=2)
    d.rectangle((68, 41, 72, 49), fill=(235, 238, 242, 230))
    doluluk = int(20 * batarya / 100.0)
    pil_renk = (128, 212, 154, 240) if batarya > 30 else (238, 170, 74, 240)
    d.rectangle((45, 40, 45 + doluluk, 50), fill=pil_renk)
    d.text((80, 34), f"{batarya}%", font=f_stat, fill=(242, 244, 247, 245))

    # Ayırıcı
    d.line((142, 33, 142, 57), fill=(255, 255, 255, 55), width=1)

    # Sinyal çubukları (4/5)
    for b in range(5):
        bx = 158 + b * 8
        bh = 6 + b * 3
        renk = (232, 238, 245, 235) if b < 4 else (232, 238, 245, 70)
        d.rectangle((bx, 54 - bh, bx + 5, 54), fill=renk)

    d.line((212, 33, 212, 57), fill=(255, 255, 255, 55), width=1)

    # Sıcaklık (soğuyunca buz mavisi vurgulu)
    soguk = sicaklik <= 8.0
    sic_renk = (140, 218, 255, 250) if soguk else (242, 244, 247, 245)
    d.text((228, 34), f"{sicaklik:4.1f}°C", font=f_stat, fill=sic_renk)

    d.line((308, 33, 308, 57), fill=(255, 255, 255, 55), width=1)

    # Tılsım (yaklaşırken kehribar nefes alır)
    nabiz = 0.5 + 0.5 * math.sin(zaman * 5.2)
    parlama = tilsim_parla * (0.65 + 0.35 * nabiz)
    if parlama > 0.05:
        d.ellipse((322, 28, 356, 62), fill=(245, 178, 72, int(95 * parlama)))
    tc = (248, 198, 102, 250) if parlama > 0.1 else (195, 200, 208, 200)
    # Küçük tılsım madalyonu + yazı
    d.ellipse((330, 36, 348, 54), outline=tc, width=2)
    d.ellipse((336, 42, 342, 48), fill=tc)
    d.text((355, 36), "Tılsım", font=f_kucuk, fill=tc)

    # --- 2) SAĞ ÜST: DEFTER + MENÜ ---
    yuvarlak_kutu(d, (OUT_W - 222, 22, OUT_W - 94, 68), 23, fill=(14, 18, 24, 158), outline=(255, 255, 255, 42), width=1)
    metin_ortala(d, OUT_W - 158, 45, "DEFTER", f_btn, (240, 243, 247, 240))
    yuvarlak_kutu(d, (OUT_W - 82, 22, OUT_W - 24, 68), 23, fill=(14, 18, 24, 158), outline=(255, 255, 255, 42), width=1)
    for k in range(3):
        yy = 37 + k * 8
        d.line((OUT_W - 64, yy, OUT_W - 42, yy), fill=(235, 238, 242, 230), width=2)

    # Üst-orta demo durum şeridi (yalnızca geçiş anlarında nazikçe görünür)
    if faz_etiket:
        bb = d.textbbox((0, 0), faz_etiket, font=f_kucuk)
        tw = bb[2] - bb[0]
        cx = OUT_W // 2
        yuvarlak_kutu(d, (cx - tw / 2 - 20, 26, cx + tw / 2 + 20, 62), 18, fill=(12, 16, 22, 175), outline=(245, 190, 95, 120), width=1)
        metin_ortala(d, cx, 44, faz_etiket, f_kucuk, (248, 226, 178, 245))

    # --- 3) SOL ALT: Şeffaf Joystick + VİTES: NORMAL ---
    jcx, jcy, jr = 122, OUT_H - 130, 68
    d.ellipse((jcx - jr, jcy - jr, jcx + jr, jcy + jr), fill=(14, 18, 24, 115), outline=(255, 255, 255, 78), width=2)
    d.ellipse((jcx - 26 + joy_dx * 22, jcy - 26 + joy_dy * 22, jcx + 26 + joy_dx * 22, jcy + 26 + joy_dy * 22),
              fill=(235, 240, 246, 165), outline=(255, 255, 255, 225), width=2)
    yuvarlak_kutu(d, (46, OUT_H - 48, 198, OUT_H - 18), 15, fill=(14, 18, 24, 158), outline=(255, 255, 255, 42), width=1)
    metin_ortala(d, 122, OUT_H - 33, "VİTES: NORMAL", f_kucuk, (232, 236, 242, 235))

    # --- 4) SAĞ ALT: FAR + ALETLER ---
    # FAR butonu
    fx, fy, fr = OUT_W - 216, OUT_H - 104, 44
    if far_acik:
        d.ellipse((fx - fr - 8, fy - fr - 8, fx + fr + 8, fy + fr + 8), fill=(246, 178, 68, 52))
        d.ellipse((fx - fr, fy - fr, fx + fr, fy + fr), fill=(228, 154, 48, 205), outline=(255, 224, 156, 245), width=2)
        f_col = (24, 18, 10, 245)
    else:
        d.ellipse((fx - fr, fy - fr, fx + fr, fy + fr), fill=(16, 20, 28, 165), outline=(255, 255, 255, 75), width=2)
        f_col = (232, 236, 242, 235)
    # Basit fener ikonu + FAR yazısı
    d.polygon([(fx - 14, fy - 12), (fx + 4, fy - 18), (fx + 4, fy + 2), (fx - 14, fy - 4)], fill=f_col)
    if far_acik:
        d.line((fx + 9, fy - 14, fx + 17, fy - 19), fill=f_col, width=2)
        d.line((fx + 10, fy - 8, fx + 19, fy - 8), fill=f_col, width=2)
        d.line((fx + 9, fy - 2, fx + 17, fy + 3), fill=f_col, width=2)
    metin_ortala(d, fx, fy + 20, "FAR", f_kucuk, f_col)

    # ALETLER (basılı tut) ana butonu
    ax, ay, ar = OUT_W - 96, OUT_H - 114, 58
    aktif_c = cember_acik > 0.05
    if aktif_c:
        d.ellipse((ax - ar - 7, ay - ar - 7, ax + ar + 7, ay + ar + 7), fill=(246, 182, 76, 65))
        d.ellipse((ax - ar, ay - ar, ax + ar, ay + ar), fill=(232, 166, 56, 220), outline=(255, 232, 178, 250), width=3)
        a_col = (24, 18, 10, 250)
    else:
        d.ellipse((ax - ar, ay - ar, ax + ar, ay + ar), fill=(20, 26, 36, 182), outline=(245, 200, 118, 165), width=2)
        a_col = (246, 242, 232, 245)
    metin_ortala(d, ax, ay - 6, "ALETLER", f_btn, a_col)
    metin_ortala(d, ax, ay + 16, "BASILI TUT", font_yukle(FONT_REG, 12), a_col)

    if termos_hazir and cember_acik < 0.05:
        yuvarlak_kutu(d, (OUT_W - 268, OUT_H - 46, OUT_W - 34, OUT_H - 16), 15, fill=(44, 34, 16, 195), outline=(246, 188, 86, 210), width=1)
        metin_ortala(d, OUT_W - 151, OUT_H - 31, "SEÇİLİ: TERMOS (ISI)", f_kucuk, (252, 220, 152, 250))

    # --- 5) AĞIR ÇEKİM ALETLER ÇEMBERİ (0.25x) ---
    if cember_acik > 0.01:
        a_ov = int(138 * cember_acik)
        d.rectangle((0, 0, OUT_W, OUT_H), fill=(8, 12, 18, a_ov))

        # Üstte ağır çekim etiketi
        yuvarlak_kutu(d, (OUT_W // 2 - 140, 84, OUT_W // 2 + 140, 122), 19,
                      fill=(28, 22, 14, int(215 * cember_acik)), outline=(246, 188, 86, int(210 * cember_acik)), width=1)
        metin_ortala(d, OUT_W // 2, 103, "AĞIR ÇEKİM · 0.25x", f_btn, (252, 216, 138, int(250 * cember_acik)))

        cx, cy = OUT_W // 2, OUT_H // 2 + 16
        r_dis = int(208 * (0.86 + 0.14 * cember_acik))
        r_ic = int(76 * (0.86 + 0.14 * cember_acik))

        dilimler = [
            ("mum", "MUM", "Isı / Soğuk kanıtı"),
            ("tuz", "TUZ", "Madde izi"),
            ("diyapazon", "DİYAPAZON", "Ses tepkisi"),
            ("termos", "TERMOS", "Isı yakalama · Kapağı zamanında kapat"),
            ("fanus", "FANUS", "Madde yakalama · Yakın mesafe"),
            ("ayna", "AYNA", "Işık yakalama · Far gerekir"),
        ]

        # Dış halka
        d.ellipse((cx - r_dis, cy - r_dis, cx + r_dis, cy + r_dis),
                  fill=(16, 22, 30, int(215 * cember_acik)), outline=(255, 255, 255, int(68 * cember_acik)), width=2)

        # 6 dilim
        for idx, (ik_key, ad, aciklama) in enumerate(dilimler):
            ang0 = -90 + idx * 60 - 30
            ang1 = ang0 + 60
            mid = math.radians((ang0 + ang1) * 0.5)
            secili = idx == secili_dilim
            if secili:
                d.pieslice((cx - r_dis + 4, cy - r_dis + 4, cx + r_dis - 4, cy + r_dis - 4),
                           start=ang0, end=ang1,
                           fill=(228, 156, 48, int(195 * cember_acik)),
                           outline=(255, 226, 156, int(245 * cember_acik)), width=2)
            # Dilim ayırıcı çizgi
            rad0 = math.radians(ang0)
            d.line((cx + r_ic * math.cos(rad0), cy + r_ic * math.sin(rad0),
                    cx + r_dis * math.cos(rad0), cy + r_dis * math.sin(rad0)),
                   fill=(255, 255, 255, int(48 * cember_acik)), width=1)

            # İkon + etiket
            rm = (r_ic + r_dis) * 0.52
            ix = int(cx + rm * math.cos(mid))
            iy = int(cy + rm * math.sin(mid)) - 10
            if ik_key in ikonlar and cember_acik > 0.25:
                ik = ikonlar[ik_key].resize((54, 54), Image.LANCZOS)
                if cember_acik < 0.99:
                    alpha = ik.split()[3].point(lambda p: int(p * cember_acik))
                    ik.putalpha(alpha)
                katman.alpha_composite(ik, (ix - 27, iy - 27))
            txt_c = (24, 16, 8, int(250 * cember_acik)) if secili else (238, 242, 248, int(240 * cember_acik))
            metin_ortala(d, ix, iy + 36, ad, f_kucuk, txt_c)

        # Merkez iptal / seçili özet dairesi
        d.ellipse((cx - r_ic, cy - r_ic, cx + r_ic, cy + r_ic),
                  fill=(14, 18, 24, int(238 * cember_acik)), outline=(246, 188, 86, int(190 * cember_acik)), width=2)
        metin_ortala(d, cx, cy - 10, dilimler[secili_dilim][1], f_baslik, (252, 214, 128, int(250 * cember_acik)))
        metin_ortala(d, cx, cy + 16, "BIRAK = SEÇ", font_yukle(FONT_REG, 12), (205, 212, 222, int(225 * cember_acik)))

        # Altta tek satır açıklama
        acik = dilimler[secili_dilim][2]
        yuvarlak_kutu(d, (cx - 210, cy + r_dis + 20, cx + 210, cy + r_dis + 56), 18,
                      fill=(14, 18, 24, int(210 * cember_acik)), outline=(255, 255, 255, int(55 * cember_acik)), width=1)
        metin_ortala(d, cx, cy + r_dis + 38, acik, f_etiket, (242, 244, 248, int(245 * cember_acik)))

    birlesik = Image.alpha_composite(img, katman).convert("RGB")
    return np.array(birlesik)[:, :, ::-1]


def main():
    d = np.load(ON_ISLE_NPZ)
    poz = d["poz"]
    yol = yaratik.yol_tasarla(poz, d["midas_ham"], d["ab"])
    Z_all = np.load(DERINLIK_NPZ)["Z"]
    meta, _, _, kare = hat.kayit_oku()

    # 1) Blender Workbench ile Karakoncolos animasyon karelerini çiz
    plan, anim_t = [], 0.0
    R = hat.FRONT_CAM.R
    yaratik_dist = []
    for i in range(BAS, SON):
        rx, rz, ryaw = poz[i]
        v = float(yol["v"][i])
        anim = anim_sec(v)
        anim_t += (1.0 / yaratik.FPS) * (1.0 if anim == "Idle" else max(v, 0.1) / (0.22 if anim == "Walk" else 0.42))
        px, pz = yol["P"][i]
        pc = hat.dunya_kamera([(px, 0.14, pz)], rx, rz, ryaw)[0]
        yaratik_dist.append(float(max(pc[2], 0.2)))
        plan.append({
            "kam_konum": blender_vec((rx, hat.H_KAM, rz)),
            "kam_sag": blender_vec(robottan_dunyaya(R[:, 0], ryaw)),
            "kam_asagi": blender_vec(robottan_dunyaya(R[:, 1], ryaw)),
            "kam_ileri": blender_vec(robottan_dunyaya(R[:, 2], ryaw)),
            "konum": blender_vec((px, 0.0, pz)),
            "donus": math.pi - float(yol["psi"][i]),
            "anim": anim,
            "anim_t": anim_t,
        })

    gecici = tempfile.mkdtemp(prefix="stillhouse_demo_")
    plan_yol = os.path.join(gecici, "plan.json")
    json.dump({"kareler": plan, "gen": hat.PW, "yuk": hat.PH, "fov": 95.0}, open(plan_yol, "w"))
    render_dir = os.path.join(gecici, "karakoncolos")
    os.makedirs(render_dir)
    log_yol = os.path.join(gecici, "blender.log")

    print("Blender Workbench ile yaratık kareleri çiziliyor...", flush=True)
    with open(log_yol, "w") as log:
        r = subprocess.run(
            ["taskpolicy", "-c", "background", BLENDER, "-b", "-P",
             os.path.join(BURA, "blender_ciz.py"), "--",
             MODEL, plan_yol, render_dir, str(YARATIK_BOY)],
            stdout=log, stderr=subprocess.STDOUT,
        )
    if r.returncode != 0 or not os.path.exists(os.path.join(render_dir, f"{len(plan) - 1:04d}.png")):
        print(open(log_yol).read()[-3000:])
        raise SystemExit("Blender render hatası")
    print("Blender bitti:", len(plan), "kare", flush=True)

    # 2) Çıktı zaman çizelgesi (normal hız + 0.25x ağır çekim ALETLER bölümü)
    # Kaynak indeksleri j = 0..(SON-BAS-1)
    # j=0..135 normal (9.0s), j=136..147 ağır çekim 4x tekrar (48 kare = 3.2s), j=148..184 normal (2.5s) -> toplam ~14.7s
    zaman_cizelgesi = []
    for j in range(0, 136):
        zaman_cizelgesi.append((j, 0.0))  # (kaynak_j, cember_acik_0_1)
    slow_len = 12 * 4  # 48 kare
    for k in range(slow_len):
        j = 136 + k // 4
        # Yumuşak açılma (6 kare) + açık kalma + kapanma (6 kare)
        acik = min(k / 6.0, (slow_len - 1 - k) / 6.0, 1.0)
        zaman_cizelgesi.append((j, acik))
    for j in range(148, len(plan)):
        zaman_cizelgesi.append((j, 0.0))

    ikonlar = ikonlari_yukle()
    os.makedirs(os.path.dirname(CIKTI_MP4), exist_ok=True)
    ff = subprocess.Popen(
        [
            "taskpolicy", "-c", "background", "ffmpeg", "-y", "-loglevel", "error",
            "-f", "rawvideo", "-pix_fmt", "bgr24", "-s", f"{OUT_W}x{OUT_H}", "-r", str(FPS),
            "-i", "-", "-c:v", "libx264", "-pix_fmt", "yuv420p", "-crf", "18", CIKTI_MP4,
        ],
        stdin=subprocess.PIPE,
    )

    karsilastirma_paneller = None

    for out_idx, (j, cember_acik) in enumerate(zaman_cizelgesi):
        src_i = BAS + j
        t = out_idx / float(FPS)

        arka = hat.FRONT_CAM.goruntu(kare(src_i))
        z_bg = Z_all[src_i].astype(np.float32)
        rx, rz, ryaw = poz[src_i]

        ust = cv2.imread(os.path.join(render_dir, f"{j:04d}.png"), cv2.IMREAD_UNCHANGED)
        alpha = ust[:, :, 3:4].astype(np.float32) / 255.0
        g_mask = golge_maskesi(hat.PH, hat.PW, *yol["P"][src_i], yol["psi"][src_i], YARATIK_BOY, rx, rz, ryaw)
        zemin = (arka.astype(np.float32) * (1.0 - g_mask)).astype(np.float32)

        # Yaratığı gündüz sahnesine bindir + derinlik haritasına yaratık mesafesini yaz
        dist_c = yaratik_dist[j]
        # Basit derinlik örtmesi: yaratık gerçek duvarın/eşyanın arkasındaysa hafifçe gizle
        ortme = np.where((z_bg + 0.14) < dist_c, 0.0, 1.0).astype(np.float32)[..., None]
        eff_a = alpha * ortme
        birlesik_gunduz = np.clip(ust[:, :, :3].astype(np.float32) * eff_a + zemin * (1.0 - eff_a), 0, 255).astype(np.uint8)
        z_birlesik = np.where(eff_a[:, :, 0] > 0.35, np.minimum(z_bg, dist_c), z_bg)

        # Hikaye parametreleri (zaman akışına göre)
        # 0.0..0.8s gündüz, 0.8..2.2s karanlığa geçiş, 2.2..3.6s far kapalı, 3.6s+ far açık
        karanlik = float(smoothstep(0.8, 2.2, t))
        far_acik = float(smoothstep(3.55, 3.85, t))
        far_buton = t >= 3.60

        # Sıcaklık ve tılsım yaratığa göre canlı tepki verir
        sicaklik = float(np.clip(17.5 - 12.5 * smoothstep(0.8, 6.8, t) - (1.8 if dist_c < 1.0 else 0.4), 2.4, 18.0))
        tilsim_parla = float(smoothstep(1.8, 4.5, t))
        bugu = float(smoothstep(8.5, 2.5, sicaklik)) * 0.48
        parazit = 0.08 if (3.55 < t < 3.90) else 0.0

        faz_etiket = ""
        if t < 0.85:
            faz_etiket = "GERÇEK ODA KAYDI · GÜNDÜZ"
        elif t < 2.3:
            faz_etiket = "YAPAY KARANLIK SHADER · GECEYE GEÇİŞ"
        elif t < 3.55:
            faz_etiket = "YAPAY KARANLIK · FAR KAPALI"
        elif t < 5.8:
            faz_etiket = "DERİNLİK FARI AÇIK · KARAKONCOLOS"

        # Shader uygula
        gece_bgr = yapay_karanlik_shader(
            birlesik_gunduz,
            z_birlesik,
            karanlik=karanlik * 0.93,
            far_acik=far_acik,
            bugu=bugu,
            parazit=parazit,
            zaman=t,
        )

        # Karşılaştırma şeridi için j=72 (~4.8s, yaratık net kadrajdayken) yakala
        if j == 72 and karsilastirma_paneller is None:
            p_gunduz = birlesik_gunduz.copy()
            p_far_kapali = yapay_karanlik_shader(birlesik_gunduz, z_birlesik, karanlik=0.93, far_acik=0.0, bugu=0.2, zaman=t)
            p_far_acik = gece_bgr.copy()
            karsilastirma_paneller = (p_gunduz, p_far_kapali, p_far_acik)

        # 2x pürüzsüz büyütme + keskin HUD bindirme
        buyuk = cv2.resize(gece_bgr, (OUT_W, OUT_H), interpolation=cv2.INTER_CUBIC)
        joy_dx = math.sin(t * 1.1) * 0.35 if cember_acik < 0.2 else 0.0
        joy_dy = -0.45 if (t > 1.5 and cember_acik < 0.2) else 0.0
        # Çember açılınca önce MUM (0) -> TERMOS (3) seçimine kayar
        secili_dilim = 3 if t >= 9.7 else 0
        termos_hazir = t >= 12.1

        son_kare = hud_ciz(
            buyuk,
            ikonlar=ikonlar,
            batarya=84 - int(t * 0.3),
            sicaklik=sicaklik,
            tilsim_parla=tilsim_parla,
            far_acik=far_buton,
            cember_acik=cember_acik,
            secili_dilim=secili_dilim,
            termos_hazir=termos_hazir,
            faz_etiket=faz_etiket,
            zaman=t,
            joy_dx=joy_dx,
            joy_dy=joy_dy,
        )
        ff.stdin.write(son_kare.tobytes())

    ff.stdin.close()
    ff.wait()

    if KARSILASTIRMA_PNG and karsilastirma_paneller is not None:
        # 3'lü karşılaştırma görseli (gündüz | far kapalı | far açık)
        paneller = []
        for bgr, baslik in zip(
            karsilastirma_paneller,
            ["1) Gercek Gunduz + 3B Yaratik", "2) Yapay Karanlik (Far Kapali)", "3) Derinlik Fari Acik"],
        ):
            p = bgr.copy()
            cv2.rectangle(p, (0, 0), (hat.PW, 30), (14, 18, 24), -1)
            cv2.putText(p, baslik, (10, 21), cv2.FONT_HERSHEY_SIMPLEX, 0.58, (245, 226, 178), 1, cv2.LINE_AA)
            paneller.append(p)
        os.makedirs(os.path.dirname(KARSILASTIRMA_PNG), exist_ok=True)
        cv2.imwrite(KARSILASTIRMA_PNG, np.hstack(paneller))
        print("karşılaştırma yazıldı:", KARSILASTIRMA_PNG)

    subprocess.run(["rm", "-rf", gecici])
    print("video yazıldı:", CIKTI_MP4, len(zaman_cizelgesi), "kare")


if __name__ == "__main__":
    main()
