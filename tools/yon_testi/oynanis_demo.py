"""Gerçek oda kaydı + kararlı derinlik reçetesi + 3B yaratık + Stillhouse shader & premium HUD demosu.

Diğer oturumdaki derinlik ve sabitlik hattını (`tools/sim_ortme/recete_onizleme.py` ve `docs/2-ar-sabitlik.md` §2.6)
doğrudan oynanış demosuna bağlar:
1. Bulanıklaştırılmış + zamanda EMA (0.25) ile yumuşatılmış MiDaS derinliği (titremesiz 3D far).
2. 4 cm kuşbakışı zemin haritası (`HR.Harita`) + bütün hâlde örtme (`AZ.Gorunurluk` + `OS.Butun`) +
   58 cm çarpışma freni kontrolü (`on_fren_kontrol`).
3. Çok katmanlı gürültü dokusuyla yumuşak hayalet çözülmesi (duman kenarlı belirme / erime).
4. Kenarlara kadar siyah yapay karanlık, far kapalıyken hafif görünürlük, far açıkken loş ışık.
5. Buzlu cam (frosted-glass) sade telefon HUD'u ve 0.25x ağır çekim ALETLER çemberi.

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
from PIL import Image, ImageDraw, ImageFilter, ImageFont

BURA = os.path.dirname(os.path.abspath(__file__))
KOK = os.path.abspath(os.path.join(BURA, "..", ".."))
sys.path.insert(0, os.path.join(BURA, "..", "hareketli_nesne"))
sys.path.insert(0, os.path.join(BURA, "..", "sim_ortme"))
import hat  # noqa: E402
import yaratik  # noqa: E402
import harita as HR  # noqa: E402
import acik_zemin as AZ  # noqa: E402
import ortme_sirali as OS  # noqa: E402
import recete_onizleme as RO  # noqa: E402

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

FONT_SF = "/System/Library/Fonts/SFNS.ttf"
FONT_BOLD = "/System/Library/Fonts/Supplemental/Arial Bold.ttf"
FONT_REG = "/System/Library/Fonts/Supplemental/Arial.ttf"


def font_yukle(yol, boy):
    for aday in (yol, FONT_SF, FONT_BOLD, FONT_REG):
        try:
            return ImageFont.truetype(aday, boy)
        except OSError:
            continue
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
        return np.zeros((h, w), dtype=np.float32)
    uv = hat.kamera_piksel(Pc)
    m = np.zeros((h, w), np.uint8)
    cv2.fillPoly(m, [np.round(uv).astype(np.int32)], 255)
    return cv2.GaussianBlur(m, (0, 0), 5).astype(np.float32) / 255.0 * 0.62


def anim_sec(v):
    return "Idle" if v < 0.07 else ("Walk" if v < 0.30 else "Run")


def smoothstep(e0, e1, x):
    if e1 == e0:
        return np.zeros_like(x, dtype=np.float32) if isinstance(x, np.ndarray) else 0.0
    t = np.clip((x - e0) / (e1 - e0), 0.0, 1.0)
    return t * t * (3.0 - 2.0 * t)


class KararliKaranlikMotoru:
    """recete_onizleme.py'deki EMA+bulanık MiDaS kararlılığını kenarlara kadar siyah loş farla birleştirir."""

    def __init__(self, ema=0.25, sigma=14.0):
        self.ema = ema
        self.sigma = sigma
        self.z_s = None

    def derinlik_yumusat(self, z_m):
        z = np.clip(np.where(np.isfinite(z_m), z_m, 3.8), 0.20, 4.5).astype(np.float32)
        zb = cv2.GaussianBlur(z, (0, 0), self.sigma)
        if self.z_s is None:
            self.z_s = zb
        else:
            self.z_s = (1.0 - self.ema) * self.z_s + self.ema * zb
        return self.z_s

    def uygula(
        self,
        bgr_u8,
        z_s,
        *,
        karanlik=0.94,
        ortam_isik=0.16,
        far_acik=1.0,
        far_siddet=1.04,
        far_menzil=3.2,
        far_ic_aci=18.0,
        far_dis_aci=44.0,
        far_merkez=(0.50, 0.51),
        derinlik_sis=0.58,
        vinyet=0.74,
        bugu=0.0,
        parazit=0.0,
        zaman=0.0,
    ):
        """Arka plana titremesiz 3D loş far + kenarlara kadar siyah karanlık uygular ve ışık haritasını döndürür."""
        h, w = bgr_u8.shape[:2]
        rgb = bgr_u8[:, :, ::-1].astype(np.float32) / 255.0
        d_s = z_s

        # 1) Far kapalıyken ortamı hafifçe seçtiren loş gece tabanı
        yumusak_baz = np.power(np.maximum(rgb, 1e-4), 1.14)
        luma = 0.299 * yumusak_baz[:, :, 0] + 0.587 * yumusak_baz[:, :, 1] + 0.114 * yumusak_baz[:, :, 2]
        gece_base = np.array([0.48, 0.58, 0.74], dtype=np.float32)
        soguk_ton = np.array([0.40, 0.56, 0.78], dtype=np.float32)
        gece_ton = gece_base * (1.0 - bugu * 0.45) + soguk_ton * (bugu * 0.45)
        gece_baz = (yumusak_baz * 0.52 + luma[..., None] * 0.48) * gece_ton
        uzak_kararma = np.exp(-0.24 * np.maximum(d_s - 0.5, 0.0))
        ortam_carpan = (ortam_isik * (0.42 + 0.58 * uzak_kararma))[..., None]
        karanlik_renk = gece_baz * ortam_carpan

        # 2) Titremesiz EMA derinlikli loş 3B far
        far_isik_rgb = np.zeros_like(rgb)
        far_katki = np.zeros_like(rgb)
        if far_acik > 0.001:
            u = np.linspace(0.0, 1.0, w, dtype=np.float32)[None, :]
            v = np.linspace(0.0, 1.0, h, dtype=np.float32)[:, None]
            yarim_x = math.tan(math.radians(95.0 * 0.5))
            yarim_y = yarim_x / (w / float(h))
            rx = (u - far_merkez[0]) * 2.0 * yarim_x
            ry = (v - far_merkez[1]) * 2.0 * yarim_y
            cos_aci = 1.0 / np.sqrt(rx * rx + ry * ry + 1.0)

            koni = smoothstep(math.cos(math.radians(far_dis_aci)), math.cos(math.radians(far_ic_aci)), cos_aci)
            sacilim = smoothstep(math.cos(math.radians(62.0)), math.cos(math.radians(20.0)), cos_aci) * 0.34
            mesafe_zayif = 1.0 / (1.0 + 0.46 * d_s * d_s)
            menzil_maske = 1.0 - smoothstep(far_menzil * 0.60, far_menzil * 1.30, d_s)

            toplam_isik = (koni + sacilim) * mesafe_zayif * menzil_maske * far_siddet * far_acik
            far_renk = np.array([1.0, 0.91, 0.76], dtype=np.float32)
            far_isik_rgb = far_renk * toplam_isik[..., None]
            far_katki = rgb * far_isik_rgb

        gece_sonuc = karanlik_renk + far_katki
        gece_sonuc = gece_sonuc / (1.0 + gece_sonuc * 0.42)

        # 3) Uzaklık derin siyahına karışma (MiDaS uzağını atmosferle kapatır)
        uzak_sis = smoothstep(1.8, 5.2, d_s) * derinlik_sis
        siyah_sis = np.array([0.008, 0.011, 0.016], dtype=np.float32)
        gece_sonuc = gece_sonuc * (1.0 - uzak_sis[..., None]) + siyah_sis * uzak_sis[..., None]

        # 4) Gündüz <-> yapay karanlık
        renk = rgb * (1.0 - karanlik) + gece_sonuc * karanlik

        # 5) Kenarlara kadar tam siyah vinyet
        nx = np.linspace(-1.0, 1.0, w, dtype=np.float32)[None, :] * 0.92
        ny = np.linspace(-1.0, 1.0, h, dtype=np.float32)[:, None] * 1.05
        r = np.sqrt(nx * nx + ny * ny)
        v_maske = smoothstep(0.42, 1.38, r)
        vinyet_carpan = (1.0 - v_maske * vinyet * karanlik)[..., None]
        renk *= vinyet_carpan

        if parazit > 0.01:
            rng = np.random.default_rng(int(zaman * 30) + 7)
            kum = (rng.random((h, w), dtype=np.float32) - 0.5) * 0.20 * parazit
            renk = renk + kum[..., None]

        # Yaratık aydınlatma haritası (ortam + far, filmik sıkıştırma + vinyet uyumlu)
        sahne_isik = (gece_ton * ortam_carpan + far_isik_rgb)
        sahne_isik = (sahne_isik / (1.0 + sahne_isik * 0.35)) * vinyet_carpan
        sahne_isik = np.ones_like(sahne_isik) * (1.0 - karanlik) + sahne_isik * karanlik

        out = np.clip(renk * 255.0, 0, 255).astype(np.uint8)
        return out[:, :, ::-1], sahne_isik[:, :, ::-1]  # BGR, BGR-isik


def yaratik_cozulme_bindir(arka_bgr, ust_bgra, g_mask, gorunurluk_a, sahne_isik_bgr, dist_c):
    """recete_onizleme.py tarzı çok katmanlı gürültülü hayalet çözülmesi + temas gölgesi + loş ışık."""
    out = arka_bgr.astype(np.float32)
    a_obj = float(np.clip(gorunurluk_a, 0.0, 1.0))
    if a_obj <= 0.005:
        return arka_bgr

    # 1) Temas gölgesi (görünürlükle orantılı solar)
    if g_mask is not None:
        out *= (1.0 - np.clip(g_mask * a_obj, 0.0, 0.68))[..., None]

    # 2) Yaratık pikselleri + yumuşak hayalet erimesi (NOISE dokusu)
    raw_a = ust_bgra[:, :, 3].astype(np.float32) / 255.0
    m = raw_a > 0.02
    if not m.any():
        return np.clip(out, 0, 255).astype(np.uint8)

    if a_obj >= 0.99:
        erime = raw_a
        parilti = np.zeros_like(raw_a)
    else:
        esik = 1.0 - a_obj
        noise_mask = smoothstep(esik - 0.16, esik + 0.16, RO.NOISE)
        erime = raw_a * noise_mask * min(1.0, a_obj * 1.25)
        parilti = np.where(m, np.exp(-((RO.NOISE - esik) / 0.10) ** 2) * (1.0 - abs(2.0 * a_obj - 1.0)) * raw_a, 0.0)

    # 3) Yaratığı sahnenin loş ortam + far ışığıyla doğal aydınlat
    # Far kapalıyken karanlıkta çok hafif siluet kalsın (0.20), far açıkken doğal aydınlansın
    kendi = 0.22
    obj_isik = np.clip(kendi + (1.0 - kendi) * sahne_isik_bgr * 1.35, 0.16, 1.08)
    lit = ust_bgra[:, :, :3].astype(np.float32) * obj_isik

    # 1.55 m sonrası uzaklık sisi uyumu
    uzak_sis = float(smoothstep(1.55, 2.35, dist_c)) * 0.48
    if uzak_sis > 0.01:
        lit = lit * (1.0 - uzak_sis) + np.array([18.0, 14.0, 12.0], np.float32) * uzak_sis

    # Çözülme kenarında hafif soğuk hayalet dumanı parıltısı
    duman_bgr = np.array([218.0, 198.0, 162.0], np.float32)
    lit = lit * (1.0 - 0.62 * parilti[..., None]) + duman_bgr * (0.62 * parilti[..., None])

    out = out * (1.0 - erime[..., None]) + lit * erime[..., None]
    return np.clip(out, 0, 255).astype(np.uint8)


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


def metin_ortala(draw, cx, cy, metin, font, fill):
    bb = draw.textbbox((0, 0), metin, font=font)
    tw, th = bb[2] - bb[0], bb[3] - bb[1]
    draw.text((cx - tw / 2, cy - th / 2 - bb[1] * 0.42), metin, font=font, fill=fill)


def buzlu_kapsul(taban_rgba, bulanik_rgba, bbox, r, tint=(12, 16, 22, 148),
                 kenar=(255, 255, 255, 48), ust_parlama=(255, 255, 255, 55), golge=True):
    x0, y0, x1, y1 = [int(round(v)) for v in bbox]
    pad = 14
    rx0, ry0 = max(0, x0 - pad), max(0, y0 - pad)
    rx1, ry1 = min(taban_rgba.width, x1 + pad), min(taban_rgba.height, y1 + pad)
    w, h = rx1 - rx0, ry1 - ry0
    lx0, ly0, lx1, ly1 = x0 - rx0, y0 - ry0, x1 - rx0, y1 - ry0

    if golge:
        sh = Image.new("RGBA", (w, h), (0, 0, 0, 0))
        sd = ImageDraw.Draw(sh)
        sd.rounded_rectangle((lx0, ly0 + 4, lx1, ly1 + 6), radius=r, fill=(0, 0, 0, 95))
        sh = sh.filter(ImageFilter.GaussianBlur(7))
        taban_rgba.alpha_composite(sh, (rx0, ry0))

    maske = Image.new("L", (w, h), 0)
    ImageDraw.Draw(maske).rounded_rectangle((lx0, ly0, lx1, ly1), radius=r, fill=255)

    cam = bulanik_rgba.crop((rx0, ry0, rx1, ry1)).copy()
    cam = Image.alpha_composite(cam, Image.new("RGBA", (w, h), tint))

    parlama = Image.new("RGBA", (w, h), (0, 0, 0, 0))
    pd = ImageDraw.Draw(parlama)
    pd.rounded_rectangle((lx0 + 1, ly0 + 1, lx1 - 1, ly0 + max(6, (ly1 - ly0) // 2)),
                         radius=max(r - 1, 2), fill=(255, 255, 255, 16))
    pd.line((lx0 + r, ly0 + 1, lx1 - r, ly0 + 1), fill=ust_parlama, width=1)
    cam = Image.alpha_composite(cam, parlama)

    cerceve = Image.new("RGBA", (w, h), (0, 0, 0, 0))
    ImageDraw.Draw(cerceve).rounded_rectangle((lx0, ly0, lx1 - 1, ly1 - 1), radius=r, outline=kenar, width=1)
    cam = Image.alpha_composite(cam, cerceve)

    cam.putalpha(maske)
    taban_rgba.alpha_composite(cam, (rx0, ry0))


def buzlu_daire(taban_rgba, bulanik_rgba, cx, cy, r, tint=(14, 18, 25, 156),
                kenar=(255, 255, 255, 58), dis_halka=None, parlama_renk=None, golge=True):
    pad = 24
    x0, y0 = int(cx - r - pad), int(cy - r - pad)
    x1, y1 = int(cx + r + pad), int(cy + r + pad)
    rx0, ry0 = max(0, x0), max(0, y0)
    rx1, ry1 = min(taban_rgba.width, x1), min(taban_rgba.height, y1)
    w, h = rx1 - rx0, ry1 - ry0
    lcx, lcy = cx - rx0, cy - ry0

    if parlama_renk is not None:
        gl = Image.new("RGBA", (w, h), (0, 0, 0, 0))
        ImageDraw.Draw(gl).ellipse((lcx - r - 6, lcy - r - 6, lcx + r + 6, lcy + r + 6), fill=parlama_renk)
        gl = gl.filter(ImageFilter.GaussianBlur(11))
        taban_rgba.alpha_composite(gl, (rx0, ry0))

    if golge:
        sh = Image.new("RGBA", (w, h), (0, 0, 0, 0))
        ImageDraw.Draw(sh).ellipse((lcx - r, lcy - r + 4, lcx + r, lcy + r + 6), fill=(0, 0, 0, 110))
        sh = sh.filter(ImageFilter.GaussianBlur(8))
        taban_rgba.alpha_composite(sh, (rx0, ry0))

    maske = Image.new("L", (w, h), 0)
    ImageDraw.Draw(maske).ellipse((lcx - r, lcy - r, lcx + r, lcy + r), fill=255)

    cam = bulanik_rgba.crop((rx0, ry0, rx1, ry1)).copy()
    cam = Image.alpha_composite(cam, Image.new("RGBA", (w, h), tint))

    ust = Image.new("RGBA", (w, h), (0, 0, 0, 0))
    ImageDraw.Draw(ust).ellipse((lcx - r * 0.78, lcy - r * 0.96, lcx + r * 0.78, lcy + r * 0.12), fill=(255, 255, 255, 22))
    ust = ust.filter(ImageFilter.GaussianBlur(4))
    cam = Image.alpha_composite(cam, ust)

    cerceve = Image.new("RGBA", (w, h), (0, 0, 0, 0))
    cd = ImageDraw.Draw(cerceve)
    cd.ellipse((lcx - r, lcy - r, lcx + r - 1, lcy + r - 1), outline=kenar, width=2)
    if dis_halka is not None:
        cd.ellipse((lcx - r + 4, lcy - r + 4, lcx + r - 5, lcy + r - 5), outline=dis_halka, width=1)
    cam = Image.alpha_composite(cam, cerceve)

    cam.putalpha(maske)
    taban_rgba.alpha_composite(cam, (rx0, ry0))


def hud_ciz(
    bgr_u8,
    *,
    ikonlar,
    batarya=84,
    sicaklik=11.0,
    tilsim_parla=0.0,
    far_acik=False,
    cember_acik=0.0,
    secili_dilim=3,
    termos_hazir=False,
    fren_mesafe=None,
    faz_etiket="",
    zaman=0.0,
    joy_dx=0.0,
    joy_dy=0.0,
):
    """Premium buzlu cam (frosted-glass) Stillhouse telefon HUD'u (1280x760)."""
    rgb_u8 = bgr_u8[:, :, ::-1]
    img = Image.fromarray(rgb_u8).convert("RGBA")
    bulanik_bgr = cv2.GaussianBlur(rgb_u8, (0, 0), 11.0)
    bulanik = Image.fromarray(bulanik_bgr).convert("RGBA")

    f_stat = font_yukle(FONT_BOLD, 18)
    f_btn = font_yukle(FONT_BOLD, 15)
    f_kucuk = font_yukle(FONT_BOLD, 12)
    f_alt = font_yukle(FONT_SF, 11)
    f_etiket = font_yukle(FONT_SF, 14)
    f_baslik = font_yukle(FONT_BOLD, 19)

    # --- 1) SOL ÜST: Buzlu cam telemetri kapsülü ---
    buzlu_kapsul(img, bulanik, (24, 20, 418, 66), 23,
                 tint=(10, 14, 20, 150), kenar=(255, 255, 255, 42), ust_parlama=(255, 255, 255, 68))
    d = ImageDraw.Draw(img, "RGBA")

    d.rounded_rectangle((42, 35, 69, 51), radius=4, outline=(228, 234, 242, 215), width=2)
    d.rounded_rectangle((69, 39, 73, 47), radius=1, fill=(228, 234, 242, 205))
    doluluk = int(21 * batarya / 100.0)
    pil_renk = (108, 216, 158, 245) if batarya > 30 else (244, 174, 72, 245)
    d.rounded_rectangle((45, 38, 45 + doluluk, 48), radius=2, fill=pil_renk)
    d.text((81, 32), f"{batarya}%", font=f_stat, fill=(242, 245, 250, 242))

    d.line((139, 31, 139, 55), fill=(255, 255, 255, 36), width=1)

    for b in range(5):
        bx = 154 + b * 7
        bh = 5 + b * 3
        renk = (232, 238, 246, 230) if b < 4 else (232, 238, 246, 55)
        d.rounded_rectangle((bx, 52 - bh, bx + 4, 52), radius=2, fill=renk)

    d.line((202, 31, 202, 55), fill=(255, 255, 255, 36), width=1)

    soguk = sicaklik <= 8.0
    sic_renk = (128, 216, 255, 250) if soguk else (242, 245, 250, 242)
    d.rounded_rectangle((216, 33, 221, 47), radius=2, outline=sic_renk, width=1)
    d.ellipse((214, 45, 223, 53), fill=sic_renk)
    d.text((230, 32), f"{sicaklik:4.1f}°C", font=f_stat, fill=sic_renk)

    d.line((304, 31, 304, 55), fill=(255, 255, 255, 36), width=1)

    nabiz = 0.5 + 0.5 * math.sin(zaman * 4.8)
    parlama = tilsim_parla * (0.62 + 0.38 * nabiz)
    if parlama > 0.05:
        gl = Image.new("RGBA", (60, 60), (0, 0, 0, 0))
        ImageDraw.Draw(gl).ellipse((12, 12, 48, 48), fill=(246, 182, 74, int(115 * parlama)))
        gl = gl.filter(ImageFilter.GaussianBlur(7))
        img.alpha_composite(gl, (303, 13))
        d = ImageDraw.Draw(img, "RGBA")
    tc = (250, 202, 108, 252) if parlama > 0.1 else (196, 204, 214, 200)
    d.ellipse((322, 32, 344, 54), outline=tc, width=2)
    d.polygon([(333, 35), (340, 43), (333, 51), (326, 43)], outline=tc, width=1)
    d.ellipse((331, 41, 335, 45), fill=tc)
    d.text((352, 35), "Tılsım", font=f_btn, fill=tc)

    # --- 2) SAĞ ÜST: DEFTER + MENÜ ---
    buzlu_kapsul(img, bulanik, (OUT_W - 226, 20, OUT_W - 86, 66), 23,
                 tint=(10, 14, 20, 150), kenar=(255, 255, 255, 42), ust_parlama=(255, 255, 255, 68))
    d = ImageDraw.Draw(img, "RGBA")
    bx0 = OUT_W - 206
    d.rounded_rectangle((bx0, 34, bx0 + 15, 52), radius=2, outline=(232, 236, 244, 220), width=1)
    d.line((bx0 + 4, 34, bx0 + 4, 52), fill=(232, 236, 244, 180), width=1)
    d.text((bx0 + 24, 35), "DEFTER", font=f_btn, fill=(240, 244, 248, 242))

    buzlu_daire(img, bulanik, OUT_W - 49, 43, 23,
                tint=(10, 14, 20, 150), kenar=(255, 255, 255, 42))
    d = ImageDraw.Draw(img, "RGBA")
    for k in range(3):
        yy = 36 + k * 7
        d.line((OUT_W - 58, yy, OUT_W - 40, yy), fill=(236, 240, 246, 225), width=2)

    if fren_mesafe is not None:
        cx = OUT_W // 2
        buzlu_kapsul(img, bulanik, (cx - 110, 25, cx + 110, 59), 17,
                     tint=(54, 16, 16, 185), kenar=(244, 102, 102, 165))
        d = ImageDraw.Draw(img, "RGBA")
        metin_ortala(d, cx, 42, f"FREN · ENGEL {int(fren_mesafe * 100)} CM", f_kucuk, (255, 212, 212, 250))
    elif faz_etiket:
        bb = d.textbbox((0, 0), faz_etiket, font=f_kucuk)
        tw = bb[2] - bb[0]
        cx = OUT_W // 2
        buzlu_kapsul(img, bulanik, (cx - tw / 2 - 22, 25, cx + tw / 2 + 22, 59), 17,
                     tint=(14, 16, 22, 160), kenar=(244, 194, 102, 105), ust_parlama=(255, 226, 168, 70))
        d = ImageDraw.Draw(img, "RGBA")
        metin_ortala(d, cx, 42, faz_etiket, f_kucuk, (248, 228, 184, 245))

    # --- 3) SOL ALT: Joystick + 3 noktalı VİTES ---
    jcx, jcy, jr = 116, OUT_H - 134, 66
    buzlu_daire(img, bulanik, jcx, jcy, jr,
                tint=(10, 14, 20, 118), kenar=(255, 255, 255, 58), dis_halka=(255, 255, 255, 22))
    d = ImageDraw.Draw(img, "RGBA")
    for ang in (0, 90, 180, 270):
        rad = math.radians(ang)
        d.line((jcx + (jr - 11) * math.cos(rad), jcy + (jr - 11) * math.sin(rad),
                jcx + (jr - 4) * math.cos(rad), jcy + (jr - 4) * math.sin(rad)),
               fill=(255, 255, 255, 72), width=2)
    kx, ky = jcx + joy_dx * 22, jcy + joy_dy * 22
    buzlu_daire(img, bulanik, kx, ky, 25,
                tint=(215, 224, 236, 138), kenar=(255, 255, 255, 210), golge=True)
    d = ImageDraw.Draw(img, "RGBA")
    d.ellipse((kx - 10, ky - 14, kx + 4, ky - 4), fill=(255, 255, 255, 95))

    buzlu_kapsul(img, bulanik, (44, OUT_H - 52, 188, OUT_H - 20), 16,
                 tint=(10, 14, 20, 152), kenar=(255, 255, 255, 40), ust_parlama=(255, 255, 255, 58))
    d = ImageDraw.Draw(img, "RGBA")
    for gi in range(3):
        gx = 63 + gi * 10
        gc = (246, 194, 96, 240) if gi < 2 else (255, 255, 255, 55)
        d.ellipse((gx - 3, OUT_H - 39, gx + 3, OUT_H - 33), fill=gc)
    d.text((98, OUT_H - 43), "NORMAL", font=f_kucuk, fill=(236, 240, 246, 235))

    # --- 4) SAĞ ALT: FAR + ALETLER ---
    fx, fy, fr = OUT_W - 216, OUT_H - 104, 42
    if far_acik:
        buzlu_daire(
            img, bulanik, fx, fy, fr,
            tint=(224, 152, 46, 198),
            kenar=(255, 228, 164, 245),
            dis_halka=(255, 242, 206, 110),
            parlama_renk=(246, 178, 66, 92),
        )
        f_col = (26, 18, 8, 248)
    else:
        buzlu_daire(
            img, bulanik, fx, fy, fr,
            tint=(12, 16, 22, 158),
            kenar=(255, 255, 255, 62),
            dis_halka=(255, 255, 255, 22),
        )
        f_col = (232, 238, 246, 235)
    d = ImageDraw.Draw(img, "RGBA")
    d.rounded_rectangle((fx - 16, fy - 13, fx - 2, fy - 3), radius=2, fill=f_col)
    d.polygon([(fx - 3, fy - 14), (fx + 4, fy - 18), (fx + 4, fy + 2), (fx - 3, fy - 2)], fill=f_col)
    if far_acik:
        d.line((fx + 9, fy - 14, fx + 17, fy - 19), fill=f_col, width=2)
        d.line((fx + 10, fy - 8, fx + 19, fy - 8), fill=f_col, width=2)
        d.line((fx + 9, fy - 2, fx + 17, fy + 3), fill=f_col, width=2)
    metin_ortala(d, fx, fy + 18, "FAR", f_kucuk, f_col)

    ax, ay, ar = OUT_W - 94, OUT_H - 114, 56
    aktif_c = cember_acik > 0.05
    if aktif_c:
        buzlu_daire(
            img, bulanik, ax, ay, ar,
            tint=(230, 162, 54, 212),
            kenar=(255, 236, 184, 250),
            dis_halka=(255, 244, 212, 130),
            parlama_renk=(248, 184, 72, 105),
        )
        a_col = (26, 18, 8, 250)
    else:
        buzlu_daire(
            img, bulanik, ax, ay, ar,
            tint=(14, 18, 26, 168),
            kenar=(244, 198, 114, 170),
            dis_halka=(255, 255, 255, 32),
        )
        a_col = (246, 242, 234, 245)
    d = ImageDraw.Draw(img, "RGBA")
    d.ellipse((ax - 9, ay - 35, ax + 9, ay - 17), outline=a_col, width=1)
    for k in range(3):
        rad = math.radians(k * 60)
        d.line((ax - 8 * math.cos(rad), ay - 26 - 8 * math.sin(rad),
                ax + 8 * math.cos(rad), ay - 26 + 8 * math.sin(rad)), fill=a_col, width=1)
    metin_ortala(d, ax, ay - 2, "ALETLER", f_btn, a_col)
    metin_ortala(d, ax, ay + 19, "BASILI TUT", f_alt, (a_col[0], a_col[1], a_col[2], 195))

    if termos_hazir and cember_acik < 0.05:
        buzlu_kapsul(img, bulanik, (OUT_W - 266, OUT_H - 48, OUT_W - 32, OUT_H - 18), 15,
                     tint=(38, 28, 12, 185), kenar=(246, 190, 90, 195), ust_parlama=(255, 228, 168, 95))
        d = ImageDraw.Draw(img, "RGBA")
        metin_ortala(d, OUT_W - 149, OUT_H - 33, "SEÇİLİ: TERMOS · ISI", f_kucuk, (254, 224, 158, 250))

    # --- 5) AĞIR ÇEKİM ALETLER ÇEMBERİ (0.25x) ---
    if cember_acik > 0.01:
        karart = Image.new("RGBA", (OUT_W, OUT_H), (6, 8, 13, int(132 * cember_acik)))
        img = Image.alpha_composite(img, karart)

        if cember_acik > 0.15:
            buzlu_kapsul(img, bulanik, (OUT_W // 2 - 134, 82, OUT_W // 2 + 134, 118), 18,
                         tint=(24, 19, 12, int(195 * cember_acik)),
                         kenar=(246, 190, 92, int(180 * cember_acik)),
                         ust_parlama=(255, 232, 178, int(90 * cember_acik)))
            d = ImageDraw.Draw(img, "RGBA")
            metin_ortala(d, OUT_W // 2, 100, "AĞIR ÇEKİM · 0.25x", f_btn, (254, 220, 146, int(250 * cember_acik)))

        cx, cy = OUT_W // 2, OUT_H // 2 + 18
        olcek = 0.88 + 0.12 * cember_acik
        r_dis = int(206 * olcek)
        r_ic = int(76 * olcek)

        dilimler = [
            ("mum", "MUM", "Isı / Soğuk kanıtı"),
            ("tuz", "TUZ", "Madde izi"),
            ("diyapazon", "DİYAPAZON", "Ses tepkisi"),
            ("termos", "TERMOS", "Isı yakalama · Kapağı zamanında kapat"),
            ("fanus", "FANUS", "Madde yakalama · Yakın mesafe"),
            ("ayna", "AYNA", "Işık yakalama · Far gerekir"),
        ]

        buzlu_daire(img, bulanik, cx, cy, r_dis,
                    tint=(12, 16, 24, int(188 * cember_acik)),
                    kenar=(255, 255, 255, int(72 * cember_acik)),
                    dis_halka=(246, 194, 98, int(44 * cember_acik)))

        katman = Image.new("RGBA", (OUT_W, OUT_H), (0, 0, 0, 0))
        kd = ImageDraw.Draw(katman)
        for idx, (ik_key, ad, _) in enumerate(dilimler):
            ang0 = -90 + idx * 60 - 30
            ang1 = ang0 + 60
            mid = math.radians((ang0 + ang1) * 0.5)
            secili = idx == secili_dilim
            if secili:
                kd.pieslice((cx - r_dis + 4, cy - r_dis + 4, cx + r_dis - 4, cy + r_dis - 4),
                            start=ang0, end=ang1,
                            fill=(228, 158, 50, int(205 * cember_acik)),
                            outline=(255, 232, 174, int(245 * cember_acik)), width=2)
            rad0 = math.radians(ang0)
            kd.line((cx + r_ic * math.cos(rad0), cy + r_ic * math.sin(rad0),
                     cx + r_dis * math.cos(rad0), cy + r_dis * math.sin(rad0)),
                    fill=(255, 255, 255, int(42 * cember_acik)), width=1)

            rm = (r_ic + r_dis) * 0.52
            ix = int(cx + rm * math.cos(mid))
            iy = int(cy + rm * math.sin(mid)) - 10
            if ik_key in ikonlar and cember_acik > 0.25:
                ik = ikonlar[ik_key].resize((54, 54), Image.LANCZOS)
                if cember_acik < 0.99:
                    alpha = ik.split()[3].point(lambda p: int(p * cember_acik))
                    ik.putalpha(alpha)
                katman.alpha_composite(ik, (ix - 27, iy - 27))
            txt_c = (24, 16, 8, int(252 * cember_acik)) if secili else (238, 242, 248, int(240 * cember_acik))
            metin_ortala(kd, ix, iy + 36, ad, f_kucuk, txt_c)

        img = Image.alpha_composite(img, katman)

        buzlu_daire(img, bulanik, cx, cy, r_ic,
                    tint=(10, 14, 20, int(228 * cember_acik)),
                    kenar=(248, 196, 98, int(205 * cember_acik)),
                    dis_halka=(255, 255, 255, int(35 * cember_acik)))
        d = ImageDraw.Draw(img, "RGBA")
        metin_ortala(d, cx, cy - 10, dilimler[secili_dilim][1], f_baslik, (254, 218, 136, int(252 * cember_acik)))
        metin_ortala(d, cx, cy + 16, "BIRAK = SEÇ", f_alt, (206, 214, 224, int(225 * cember_acik)))

        if cember_acik > 0.15:
            acik = dilimler[secili_dilim][2]
            buzlu_kapsul(img, bulanik, (cx - 208, cy + r_dis + 18, cx + 208, cy + r_dis + 54), 18,
                         tint=(10, 14, 20, int(195 * cember_acik)),
                         kenar=(255, 255, 255, int(52 * cember_acik)))
            d = ImageDraw.Draw(img, "RGBA")
            metin_ortala(d, cx, cy + r_dis + 36, acik, f_etiket, (242, 245, 250, int(245 * cember_acik)))

    return np.array(img.convert("RGB"))[:, :, ::-1]


def main():
    d = np.load(ON_ISLE_NPZ)
    poz = d["poz"]
    yol = yaratik.yol_tasarla(poz, d["midas_ham"], d["ab"])
    Z_all = np.load(DERINLIK_NPZ)["Z"]
    meta, _, _, kare = hat.kayit_oku()

    # 1) Diğer oturumdaki 4 cm zemin haritasını 0..BAS arasında ısıt + EMA derinliğini hazırla
    hr = HR.Harita(**AZ.HARITA_AYAR)
    gz = AZ.Gorunurluk(hr)
    butun = OS.Butun()
    motor = KararliKaranlikMotoru(ema=0.25, sigma=14.0)
    for pre_i in range(0, BAS):
        kam_pre = RO._kamera_gercek(tuple(poz[pre_i]))
        z_pre = Z_all[pre_i].astype(np.float32)
        hr.isle(z_pre, kam=kam_pre)
        if pre_i >= BAS - 12:
            motor.derinlik_yumusat(z_pre)

    # 2) Blender Workbench ile Karakoncolos animasyon karelerini çiz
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

    # 3) Her kaynak kare için 4 cm harita, bütün hâlde örtme görünürlüğü ve EMA derinliğini önceden hesapla
    z_yumusak_list = []
    harita_alfa_list = []
    fren_list = []
    fren_say = 0
    for j, i in enumerate(range(BAS, SON)):
        kam = RO._kamera_gercek(tuple(poz[i]))
        z = Z_all[i].astype(np.float32)
        hr.isle(z, kam=kam)
        zd = HR.ayak_duzelt(z, ayak_carpan=1.0, sadece_uzat=True, menzil=4.0, yay=True)
        z_yumusak_list.append(motor.derinlik_yumusat(z).copy())

        # Bütün hâlde örtme: harita görünürlüğü + canlı ayak derinlik sıralaması
        ust_a = cv2.imread(os.path.join(render_dir, f"{j:04d}.png"), cv2.IMREAD_UNCHANGED)[:, :, 3] > 32
        dist_c = yaratik_dist[j]
        if ust_a.sum() > 40:
            sanal_z = np.where(ust_a, dist_c, np.inf).astype(np.float32)
            gp = float((OS.gor_sirali(zd, sanal_z)[ust_a] < 0.5).mean())
        else:
            gp = None
        ab_ = butun.guncelle(gp)
        ah, bilgi = gz.adim(1, *yol["P"][i], kam[1])
        harita_alfa_list.append(float(gz.son_alfa(min(ah, ab_), bilgi)))

        fren_ham, d_eng, _ = RO.on_fren_kontrol(hr, kam)
        fren_say = min(fren_say + 1, 5) if fren_ham else max(fren_say - 1, 0)
        fren_list.append(d_eng if fren_say >= 2 else None)

    zaman_cizelgesi = []
    for j in range(0, 136):
        zaman_cizelgesi.append((j, 0.0))
    slow_len = 12 * 4
    for k in range(slow_len):
        j = 136 + k // 4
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
        z_s = z_yumusak_list[j]
        rx, rz, ryaw = poz[src_i]
        ust = cv2.imread(os.path.join(render_dir, f"{j:04d}.png"), cv2.IMREAD_UNCHANGED)
        g_mask = golge_maskesi(hat.PH, hat.PW, *yol["P"][src_i], yol["psi"][src_i], YARATIK_BOY, rx, rz, ryaw)
        dist_c = yaratik_dist[j]

        # Hikâye akışı:
        # 0.0..0.7s temiz gündüz -> 0.7..2.1s yapay karanlık -> 2.0..3.3s hayalet çözülmesiyle belirme
        # -> 3.6s loş EMA derinlik farı -> 9.05..12.1s 0.25x ağır çekim -> 13.4..14.6s sis gibi eriyiş
        karanlik = float(smoothstep(0.70, 2.10, t))
        far_acik = float(smoothstep(3.55, 3.85, t))
        far_buton = t >= 3.60

        belirme = float(smoothstep(1.95, 3.25, t))
        erime_son = float(1.0 - smoothstep(13.45, 14.55, t))
        gorunurluk_a = harita_alfa_list[j] * belirme * erime_son

        sicaklik = float(np.clip(17.5 - 12.5 * smoothstep(0.8, 6.8, t) - (1.8 if dist_c < 1.0 else 0.4), 2.4, 18.0))
        tilsim_parla = float(smoothstep(1.8, 4.5, t)) * erime_son
        bugu = float(smoothstep(8.5, 2.5, sicaklik)) * 0.45
        parazit = 0.06 if (3.55 < t < 3.88) else 0.0

        faz_etiket = ""
        if t < 0.75:
            faz_etiket = "GERÇEK ODA KAYDI · GÜNDÜZ"
        elif t < 2.05:
            faz_etiket = "YAPAY KARANLIK · GECEYE GEÇİŞ"
        elif t < 3.55:
            faz_etiket = "YAPAY KARANLIK · HAYALET BELİRMESİ"
        elif t < 5.8:
            faz_etiket = "EMA DERİNLİK FARI · KARAKONCOLOS"
        elif t > 13.3:
            faz_etiket = "YUMUŞAK ÇÖZÜLME · SİSE ERİYİŞ"

        gece_bgr, sahne_isik = motor.uygula(
            arka, z_s,
            karanlik=karanlik * 0.94,
            far_acik=far_acik,
            bugu=bugu,
            parazit=parazit,
            zaman=t,
        )
        sahne_bgr = yaratik_cozulme_bindir(gece_bgr, ust, g_mask, gorunurluk_a, sahne_isik, dist_c)

        # 3'lü karşılaştırma görseli (j=72, yaratık net kadrajda)
        if j == 72 and karsilastirma_paneller is None:
            p_gunduz = yaratik_cozulme_bindir(arka, ust, g_mask, 1.0, np.ones_like(sahne_isik), dist_c)
            g_kapali, isik_k = motor.uygula(arka, z_s, karanlik=0.94, far_acik=0.0, bugu=0.25, zaman=t)
            p_far_kapali = yaratik_cozulme_bindir(g_kapali, ust, g_mask, 0.55, isik_k, dist_c)
            p_far_acik = sahne_bgr.copy()
            karsilastirma_paneller = (p_gunduz, p_far_kapali, p_far_acik)

        buyuk = cv2.resize(sahne_bgr, (OUT_W, OUT_H), interpolation=cv2.INTER_CUBIC)
        joy_dx = math.sin(t * 1.1) * 0.35 if cember_acik < 0.2 else 0.0
        joy_dy = -0.45 if (t > 1.5 and cember_acik < 0.2) else 0.0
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
            fren_mesafe=fren_list[j],
            faz_etiket=faz_etiket,
            zaman=t,
            joy_dx=joy_dx,
            joy_dy=joy_dy,
        )
        ff.stdin.write(son_kare.tobytes())

    ff.stdin.close()
    ff.wait()

    if KARSILASTIRMA_PNG and karsilastirma_paneller is not None:
        paneller = []
        for bgr, baslik in zip(
            karsilastirma_paneller,
            [
                "1) Gercek Gunduz + 3B Yaratik",
                "2) Far Kapali + Hayalet Cozulme (a=0.55)",
                "3) EMA Derinlik Fari + Acik Zemin",
            ],
        ):
            p = bgr.copy()
            cv2.rectangle(p, (0, 0), (hat.PW, 30), (10, 13, 18), -1)
            cv2.putText(p, baslik, (10, 21), cv2.FONT_HERSHEY_SIMPLEX, 0.52, (245, 226, 178), 1, cv2.LINE_AA)
            paneller.append(p)
        os.makedirs(os.path.dirname(KARSILASTIRMA_PNG), exist_ok=True)
        cv2.imwrite(KARSILASTIRMA_PNG, np.hstack(paneller))
        print("karşılaştırma yazıldı:", KARSILASTIRMA_PNG)

    subprocess.run(["rm", "-rf", gecici])
    print("video yazıldı:", CIKTI_MP4, len(zaman_cizelgesi), "kare")


if __name__ == "__main__":
    main()
