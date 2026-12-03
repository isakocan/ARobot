"""Sunum görselleri için ortak araçlar: video yazıcı, 360 açılım, kişi bulanıklaştırma, yazı."""
import math
import os

import cv2
import imageio_ffmpeg
import numpy as np
from PIL import Image, ImageDraw, ImageFont

import hat as _hat  # noqa: F401  (yol ayarı)
import teta_geometri as teta

CIKTI = os.path.join(os.path.dirname(os.path.abspath(__file__)), "cikti")
os.makedirs(CIKTI, exist_ok=True)

_FONT_YOLLARI = [r"C:\Windows\Fonts\segoeui.ttf", r"C:\Windows\Fonts\arial.ttf"]
_FONT_KALIN = [r"C:\Windows\Fonts\segoeuib.ttf", r"C:\Windows\Fonts\arialbd.ttf"]
_font_onbellek = {}


def font(boy, kalin=False):
    anahtar = (boy, kalin)
    if anahtar not in _font_onbellek:
        for yol in (_FONT_KALIN if kalin else _FONT_YOLLARI):
            if os.path.exists(yol):
                _font_onbellek[anahtar] = ImageFont.truetype(yol, boy)
                break
        else:
            _font_onbellek[anahtar] = ImageFont.load_default()
    return _font_onbellek[anahtar]


def yazi(img, metinler):
    """metinler: [(x, y, metin, boy, renk_bgr, kalin, zemin_bgr|None)] -> Türkçe karakterli yazı (PIL)."""
    pil = Image.fromarray(img[..., ::-1])
    d = ImageDraw.Draw(pil, "RGBA")
    for x, y, m, boy, renk, kalin, zemin in metinler:
        f = font(boy, kalin)
        if zemin is not None:
            x0, y0, x1, y1 = d.textbbox((x, y), m, font=f)
            d.rounded_rectangle((x0 - 7, y0 - 5, x1 + 7, y1 + 5), radius=6,
                                fill=(zemin[2], zemin[1], zemin[0], zemin[3] if len(zemin) > 3 else 215))
        d.text((x, y), m, font=f, fill=(renk[2], renk[1], renk[0]))
    img[:] = np.asarray(pil)[..., ::-1]
    return img


class Video:
    def __init__(self, ad, gen, yuk, fps=15, crf=27):
        self.yol = os.path.join(CIKTI, ad)
        self.gen, self.yuk = gen, yuk
        self.g = imageio_ffmpeg.write_frames(
            self.yol, (gen, yuk), fps=fps, codec="libx264", quality=None, pix_fmt_in="rgb24",
            output_params=["-crf", str(crf), "-preset", "slow", "-movflags", "+faststart"],
            macro_block_size=16)
        self.g.send(None)

    def yaz(self, bgr):
        assert bgr.shape[1] == self.gen and bgr.shape[0] == self.yuk, (bgr.shape, self.gen, self.yuk)
        self.g.send(np.ascontiguousarray(bgr[..., ::-1]))

    def kapat(self):
        self.g.close()


def esdik_lut(gen, yuk, lat_ust=60.0, lat_alt=-60.0):
    """Eşdikdörtgen (360) açılım: ortası robotun önü, sağa doğru saat yönü."""
    v, u = np.mgrid[0:yuk, 0:gen]
    lon = ((u + 0.5) / gen - 0.5) * 2.0 * math.pi
    lat = math.radians(lat_ust) - (v + 0.5) / yuk * math.radians(lat_ust - lat_alt)
    d = np.stack([np.cos(lat) * np.sin(lon), np.sin(lat), np.cos(lat) * np.cos(lon)], -1).reshape(-1, 3)
    uv = teta.yon_pikseller(d).reshape(yuk, gen, 2)
    return cv2.convertMaps(np.ascontiguousarray(uv[..., 0]), np.ascontiguousarray(uv[..., 1]), cv2.CV_16SC2)


def yon_esdik(ray, gen, yuk, lat_ust=60.0, lat_alt=-60.0):
    """Robot koordinatındaki yön (N,3) -> eşdikdörtgen piksel (N,2)."""
    ray = np.asarray(ray, np.float64).reshape(-1, 3)
    lon = np.arctan2(ray[:, 0], ray[:, 2])
    lat = np.degrees(np.arcsin(np.clip(ray[:, 1] / np.linalg.norm(ray, axis=1), -1, 1)))
    u = (lon / (2 * math.pi) + 0.5) * gen
    v = (lat_ust - lat) / (lat_ust - lat_alt) * yuk
    return np.stack([u, v], -1)


def ham_yonleri():
    """Ham 1280x720 karedeki her piksel için robot koordinatında yön (720,1280,3) ve geçerlilik."""
    v, u = np.mgrid[0:teta.YUK, 0:teta.GEN].astype(np.float64)
    out = np.zeros((teta.YUK, teta.GEN, 3))
    gecerli = np.zeros((teta.YUK, teta.GEN), bool)
    for lens, sol in ((teta.LENS1, True), (teta.LENS2, False)):
        m = (u < 640) if sol else (u >= 640)
        du = u - lens[0]
        dv = -(v - lens[1])
        r = np.hypot(du, dv)
        th = r / lens[2]
        ok = m & (th < math.radians(97.0))
        n = np.maximum(r, 1e-9)
        k = np.stack([du / n * np.sin(th), dv / n * np.sin(th), np.cos(th)], -1)
        if sol:
            c = k
        else:
            c2 = k @ teta.LENS2_DON
            c = np.stack([-c2[..., 0], c2[..., 1], -c2[..., 2]], -1)
        d = np.stack([c[..., 1], -c[..., 0], c[..., 2]], -1) @ teta.EGIM
        out[ok] = d[ok]
        gecerli |= ok
    return out, gecerli


class Anonim:
    """Kişileri 360 açılımda bulur (Mask R-CNN), ham karede bulanıklaştırır."""
    EG, EY = 1024, 512

    def __init__(self, cihaz, model=True):
        if model:
            import torch
            from torchvision.models.detection import maskrcnn_resnet50_fpn_v2, MaskRCNN_ResNet50_FPN_V2_Weights
            self.torch = torch
            self.cihaz = cihaz
            self.model = maskrcnn_resnet50_fpn_v2(weights=MaskRCNN_ResNet50_FPN_V2_Weights.DEFAULT).to(cihaz).eval()
        self.m1, self.m2 = esdik_lut(self.EG, self.EY, 90.0, -90.0)
        yon, gec = ham_yonleri()
        uv = yon_esdik(yon.reshape(-1, 3), self.EG, self.EY, 90.0, -90.0).reshape(teta.YUK, teta.GEN, 2)
        uv[~gec] = -10
        self.hx = np.ascontiguousarray(uv[..., 0], np.float32)
        self.hy = np.ascontiguousarray(uv[..., 1], np.float32)
        # doğrulama: ham -> yön -> ham
        ornek = np.array([[300, 300], [200, 420], [900, 300], [1050, 200]])
        geri = teta.yon_pikseller(yon[ornek[:, 1], ornek[:, 0]])
        assert np.abs(geri - ornek).max() < 1.0, geri

    def maske_esdik(self, bgr):
        e = cv2.remap(bgr, self.m1, self.m2, cv2.INTER_LINEAR)
        x = self.torch.from_numpy(e[..., ::-1].copy()).to(self.cihaz).permute(2, 0, 1).float() / 255.0
        with self.torch.no_grad():
            o = self.model([x])[0]
        m = np.zeros((self.EY, self.EG), np.uint8)
        for lab, sk, mk in zip(o["labels"].cpu().numpy(), o["scores"].cpu().numpy(), o["masks"].cpu().numpy()):
            if lab == 1 and sk > 0.45:
                m |= (mk[0] > 0.4).astype(np.uint8)
        if m.any():
            m = cv2.dilate(m, cv2.getStructuringElement(cv2.MORPH_ELLIPSE, (17, 17)))
        return m

    def uygula(self, bgr, m_esdik):
        if not m_esdik.any():
            return bgr
        mh = cv2.remap(m_esdik * 255, self.hx, self.hy, cv2.INTER_NEAREST, borderMode=cv2.BORDER_CONSTANT, borderValue=0)
        mh = cv2.GaussianBlur(mh, (0, 0), 3).astype(np.float32)[..., None] / 255.0
        bul = cv2.GaussianBlur(cv2.resize(bgr, (320, 180), interpolation=cv2.INTER_AREA), (0, 0), 3)
        bul = cv2.resize(bul, (bgr.shape[1], bgr.shape[0]), interpolation=cv2.INTER_LINEAR)
        return (bgr * (1 - mh) + bul * mh).astype(np.uint8)
