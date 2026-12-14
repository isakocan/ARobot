"""Tılsım konseptinden (4 aşamalı tek görsel) madalyonun siluetini ve haritalarını çıkarır.

Konsept: resimler/tilsim/konsept_4asama.jpg, 2000x2000, 4 çeyrek:
    0 sol üst  sönük (sade metal)   1 sağ üst  soluk mavi
    2 sol alt  yoğun mavi/mor       3 sağ alt  kızıl alev
Her çeyreğin altında etiket yazısı var; kırpma kutusu onu dışarıda bırakır.
"""
from __future__ import annotations

from pathlib import Path

import cv2
import numpy as np

KONSEPT = Path(__file__).resolve().parent.parent / "resimler" / "tilsim" / "konsept_4asama.jpg"

# Çeyrek içinde madalyonu ortalayan kare (y0, y1, x0, x1). Sönük çeyrekte ölçüldü:
# madalyon x 265-795, y 185-795; etiket yazısı y > 920.
KUTU = (150, 830, 190, 870)


def ceyrek(img: np.ndarray, i: int) -> np.ndarray:
    """i. çeyreği (0-3) etiketsiz, madalyonu ortalayan kare BGR olarak döndürür."""
    h, w = img.shape[:2]
    qy, qx = (i // 2) * (h // 2), (i % 2) * (w // 2)
    y0, y1, x0, x1 = KUTU
    return img[qy + y0:qy + y1, qx + x0:qx + x1].copy()


# Madalyonun kırpılmış karedeki merkezi ve yarıçapları (y, x, ry, rx)
ELIPS = (328, 332, 300, 245)
# Alt yarının dış hattı (x, y), elle çizildi: gölgedeki koyu alt alevler granitle aynı tonda,
# otomatik ayırma onları kaçırıyor. Üst kenar y=400 çizgisi.
ALT_CEVRE = np.array([
    (100, 400), (105, 440), (120, 470), (135, 500), (160, 525), (180, 540), (188, 565),
    (225, 552), (260, 560), (285, 575), (300, 610), (325, 645), (340, 605), (360, 562),
    (380, 555), (405, 548), (430, 535), (460, 520), (510, 500), (530, 480), (542, 460),
    (547, 420), (542, 400),
], np.int32)


def siluet(rgb: np.ndarray) -> np.ndarray:
    """Madalyonun (daire + alev çerçeve) maskesi; granit arka plan ve örgü ip dışarıda.

    Üst yarı ve yanlar: tohumlu GrabCut (parlak az doygun gümüş kesin ön plan, elips dışı
    kesin arka plan). Alt yarı: ALT_CEVRE çokgeni ile birleşim.
    """
    h, w = rgb.shape[:2]
    gri = cv2.cvtColor(rgb, cv2.COLOR_BGR2GRAY)
    doy = cv2.cvtColor(rgb, cv2.COLOR_BGR2HSV)[..., 1]
    yy, xx = np.mgrid[:h, :w]
    cy, cx, ry, rx = ELIPS
    elips = ((yy - cy) / ry) ** 2 + ((xx - cx) / rx) ** 2
    maske = np.full((h, w), cv2.GC_PR_BGD, np.uint8)
    maske[elips > 1.0] = cv2.GC_BGD
    maske[(elips <= 1.0) & (gri > 165) & (doy < 45)] = cv2.GC_FGD
    maske[elips < 0.35] = cv2.GC_FGD
    # Örgü ip ve boncuklar: üst bantta yalnız tepe alevinin sütunu kalabilir
    ust = maske[:110, :]
    tepe = np.zeros_like(ust, bool)
    tepe[:, 270:360] = True
    maske[:110, :] = np.where((ust == cv2.GC_FGD) & tepe, cv2.GC_FGD, cv2.GC_BGD)
    bg, fg = np.zeros((1, 65), np.float64), np.zeros((1, 65), np.float64)
    cv2.grabCut(rgb, maske, None, bg, fg, 8, cv2.GC_INIT_WITH_MASK)
    m = ((maske == cv2.GC_FGD) | (maske == cv2.GC_PR_FGD)).astype(np.uint8)
    m = cv2.morphologyEx(m, cv2.MORPH_CLOSE, cv2.getStructuringElement(cv2.MORPH_ELLIPSE, (9, 9)))
    cv2.fillPoly(m, [ALT_CEVRE], 1)
    sayi, etiket, istat, _ = cv2.connectedComponentsWithStats(m, 8)
    if sayi > 1:
        en_buyuk = 1 + int(np.argmax(istat[1:, cv2.CC_STAT_AREA]))
        m = (etiket == en_buyuk).astype(np.uint8)
    # Delikleri doldur (dış kontur içi)
    konturlar, _ = cv2.findContours(m, cv2.RETR_EXTERNAL, cv2.CHAIN_APPROX_NONE)
    dolu = np.zeros_like(m)
    cv2.drawContours(dolu, konturlar, -1, 1, -1)
    dolu[0, :] = dolu[-1, :] = dolu[:, 0] = dolu[:, -1] = 0
    return dolu.astype(bool)


# --- Sadeleştirme: küçük ekranda okunsun diye yan hayaletler kalkar, canavar ortalanıp büyür ---
IC_ELIPS = ((328, 352), (192, 162))           # alev çerçevesinin iç boşluğu: merkez, yarı eksenler (px)
CANAVAR_MERKEZ = (330, 312)                   # ortadaki büyük canavarın gövde merkezi
YAKINLASTIRMA = 1.3
HAYALETLER = [                                # (merkez, yarı boyut) — kafa + gövde başı
    ((200, 287), (21, 25)),                   # sol
    ((421, 250), (22, 32)),                   # sağ üst
    ((208, 412), (25, 29)),                   # sol alt
    ((428, 415), (23, 29)),                   # sağ alt
]
DUMAN_ACISI = 90.0                            # yama kaynağı: canavarın altındaki duman (merkezin altı)


def _yama(rgb: np.ndarray, merkez: tuple, yari: tuple) -> np.ndarray:
    """Bir hayaleti, iç boşluğun merkezi etrafında döndürülmüş duman parçasıyla örter.
    Duman kıvrımları çember boyunca aktığı için döndürme akış yönünü korur; Poisson
    harmanlama ışığı/gölgeyi çevreye uydurur."""
    (cx, cy), _ = IC_ELIPS
    x, y = merkez
    aci = np.degrees(np.arctan2(y - cy, x - cx))      # görüntüde y aşağı
    M = cv2.getRotationMatrix2D((float(cx), float(cy)), DUMAN_ACISI - aci, 1.0)
    donmus = cv2.warpAffine(rgb, M, (rgb.shape[1], rgb.shape[0]), flags=cv2.INTER_CUBIC,
                            borderMode=cv2.BORDER_REFLECT)
    maske = np.zeros(rgb.shape[:2], np.uint8)
    ax, ay = int(yari[0] * 1.35), int(yari[1] * 1.3)  # kafanın çevresindeki hale de kalksın
    cv2.ellipse(maske, (x, y), (ax, ay), 0, 0, 360, 255, -1)
    return cv2.seamlessClone(donmus, rgb, maske, (x, y), cv2.NORMAL_CLONE)


def sadelestir(rgb: np.ndarray) -> np.ndarray:
    """Yan hayaletleri siler, iç boşluğu canavar ortada olacak şekilde YAKINLASTIRMA kat büyütür.
    Dış alev çerçevesine dokunmaz (iç elipsin dışı aynen kalır)."""
    temiz = rgb.copy()
    for merkez, yari in HAYALETLER:
        temiz = _yama(temiz, merkez, yari)
    (cx, cy), (a, b) = IC_ELIPS
    mx, my = CANAVAR_MERKEZ
    s = YAKINLASTIRMA
    # hedef p -> kaynak CANAVAR + (p - IC_MERKEZ) / s
    M = np.array([[s, 0, cx - s * mx], [0, s, cy - s * my]], np.float32)
    buyuk = cv2.warpAffine(temiz, M, (rgb.shape[1], rgb.shape[0]), flags=cv2.INTER_CUBIC,
                           borderMode=cv2.BORDER_REFLECT)
    yy, xx = np.mgrid[:rgb.shape[0], :rgb.shape[1]]
    rho = np.sqrt(((xx - cx) / a) ** 2 + ((yy - cy) / b) ** 2)
    w = np.clip((1.0 - rho) / 0.12, 0, 1)[..., None]   # kenara doğru yumuşak geçiş, dışı 0
    return (buyuk * w + rgb * (1 - w)).round().astype(np.uint8)


DOKU = 512          # Unity'ye giden dokuların kenarı (px)
KENAR_DUSUS = 8     # siluet kenarında yüksekliğin sıfıra indiği genişlik (kırpılmış karede px)
IP_ASAMALARI = {1: "soluk_mavi", 2: "mavi_mor", 3: "kizil"}


def yukseklik(rgb: np.ndarray, maske: np.ndarray, boyut: int) -> np.ndarray:
    """Kabartma yüksekliği (0-1, boyut x boyut). Üstten ışıklı gümüşte açık ton = çıkık.
    Maske dışı 0; siluet kenarında yumuşakça sıfıra iner."""
    gri = cv2.cvtColor(rgb, cv2.COLOR_BGR2GRAY).astype(np.float32) / 255.0
    gri = cv2.GaussianBlur(gri, (0, 0), 2.0)
    ic = gri[maske]
    alt, ust = np.percentile(ic, 2), np.percentile(ic, 98)
    norm = np.clip((gri - alt) / max(ust - alt, 1e-6), 0.0, 1.0)
    uzak = cv2.distanceTransform(maske.astype(np.uint8), cv2.DIST_L2, 5)
    dusus = np.clip(uzak / KENAR_DUSUS, 0.0, 1.0)
    y = (norm * dusus).astype(np.float32)
    y = cv2.resize(y, (boyut, boyut), interpolation=cv2.INTER_AREA)
    mk = cv2.resize(maske.astype(np.uint8), (boyut, boyut), interpolation=cv2.INTER_NEAREST).astype(bool)
    y[~mk] = 0.0
    return np.clip(y, 0.0, 1.0)


def normal_haritasi(yuk: np.ndarray, guc: float) -> np.ndarray:
    """Yükseklikten tanjant uzayı normal haritası (RGB uint8, OpenGL: yeşil = yukarı)."""
    dx = cv2.Sobel(yuk, cv2.CV_32F, 1, 0, ksize=3)
    dy = cv2.Sobel(yuk, cv2.CV_32F, 0, 1, ksize=3)
    n = np.dstack([-dx * guc, dy * guc, np.ones_like(yuk)])
    n /= np.linalg.norm(n, axis=2, keepdims=True)
    return ((n + 1.0) * 0.5 * 255.0).round().astype(np.uint8)


def isima(sonuk: np.ndarray, parlak: np.ndarray, maske: np.ndarray) -> np.ndarray:
    """Işığın çıktığı yerler (0-1): parlak aşamanın sönükten doygunluk ve parlaklık farkı."""
    hs = cv2.cvtColor(sonuk, cv2.COLOR_BGR2HSV).astype(np.float32) / 255.0
    hp = cv2.cvtColor(parlak, cv2.COLOR_BGR2HSV).astype(np.float32) / 255.0
    fark = 0.65 * np.clip(hp[..., 1] - hs[..., 1], 0, 1) + 0.35 * np.clip(hp[..., 2] - hs[..., 2], 0, 1)
    fark = cv2.GaussianBlur(fark, (0, 0), 3.0)
    fark[~maske] = 0.0
    tavan = np.percentile(fark[maske], 99)
    return np.clip(fark / max(tavan, 1e-6), 0.0, 1.0).astype(np.float32)


def renk_duraklari(ceyrekler: list, maske: np.ndarray) -> dict:
    """Her parlak aşamada en çok ışıyan %10'luk bölgenin medyan rengi (RGB 0-1, en parlak kanal 1)."""
    sonuc = {}
    for i, ad in IP_ASAMALARI.items():
        g = isima(ceyrekler[0], ceyrekler[i], maske)
        sec = maske & (g >= np.percentile(g[maske], 90))
        bgr = np.median(ceyrekler[i][sec].astype(np.float32), axis=0) / 255.0
        rgb = bgr[::-1]
        sonuc[ad] = [round(float(v), 3) for v in rgb / max(float(rgb.max()), 1e-6)]
    return sonuc


def hazirla(cikti: Path) -> None:
    """Unity ve önizleme için dokuları yazar: albedo (RGBA), normal, ışıma, maske, yükseklik, renkler."""
    import json
    cikti = Path(cikti)
    cikti.mkdir(parents=True, exist_ok=True)
    img = cv2.imread(str(KONSEPT))
    c = [ceyrek(img, i) for i in range(4)]
    m = siluet(c[0])                    # dış hat sadeleştirmeden önce: çerçeve aynı kalır
    c = [sadelestir(x) for x in c]      # yan hayaletler kalkar, canavar ortalanıp büyür
    boyut = (DOKU, DOKU)
    mk = cv2.resize(m.astype(np.uint8), boyut, interpolation=cv2.INTER_NEAREST).astype(bool)
    # Albedo: sönük metal, doygunluk kısılır (alevler arasından giren granit pembesi kaybolur)
    alb = cv2.resize(c[0], boyut, interpolation=cv2.INTER_AREA)
    hsv = cv2.cvtColor(alb, cv2.COLOR_BGR2HSV)
    hsv[..., 1] = (hsv[..., 1].astype(np.float32) * 0.15).astype(np.uint8)
    alb = cv2.cvtColor(hsv, cv2.COLOR_HSV2BGR)
    rgba = np.dstack([alb, np.where(mk, 255, 0).astype(np.uint8)])
    rgba[~mk, :3] = 0
    cv2.imwrite(str(cikti / "albedo.png"), rgba)
    y = yukseklik(c[0], m, DOKU)
    np.save(cikti / "yukseklik.npy", y)
    cv2.imwrite(str(cikti / "normal.png"), cv2.cvtColor(normal_haritasi(y, 3.0), cv2.COLOR_RGB2BGR))
    isi = cv2.resize(isima(c[0], c[2], m), boyut, interpolation=cv2.INTER_AREA)
    # Işık konseptteki gibi figürde ve çıkıntılarda toplansın, oyuklar koyu kalsın
    parlaklik = cv2.cvtColor(alb, cv2.COLOR_BGR2GRAY).astype(np.float32) / 255.0
    isi = np.clip(isi, 0, 1) ** 2.0 * (0.25 + 0.75 * parlaklik)
    isi /= max(float(np.percentile(isi[mk], 99.5)), 1e-6)
    isi = np.clip(isi, 0, 1)
    isi[~mk] = 0
    cv2.imwrite(str(cikti / "isima.png"), (isi * 255).round().astype(np.uint8))
    cv2.imwrite(str(cikti / "maske.png"), np.where(mk, 255, 0).astype(np.uint8))
    (cikti / "renkler.json").write_text(json.dumps(renk_duraklari(c, m), indent=2), encoding="utf-8")


if __name__ == "__main__":
    cikti = Path(__file__).resolve().parent / "cikti"
    cikti.mkdir(exist_ok=True)
    img = cv2.imread(str(KONSEPT))
    c0 = ceyrek(img, 0)
    m = siluet(c0)
    cv2.imwrite(str(cikti / "ceyrek0.png"), c0)
    goster = c0.copy()
    goster[~m] = (goster[~m] * 0.25).astype(np.uint8)
    cv2.imwrite(str(cikti / "siluet.png"), goster)
    print("maske oranı", round(float(m.mean()), 3))
