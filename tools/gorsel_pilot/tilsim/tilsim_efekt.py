"""Tılsımın kenar alevi efekti için veriler: siluet çevresindeki noktalar, arka hale ve ısı haritası.

Alevler madalyonun yüzeyini boyamaz; dış hattından dışarı doğru çıkar. Bu dosya
oyunun (Unity) ve tarayıcı önizlemesinin ortak kullandığı verileri üretir:
    kenar.json  -> {"noktalar": [[x, y, nx, ny], ...], "hale_kutu": [x0, y0, x1, y1]}  (model metresi)
    hale.png    -> madalyonun arkasındaki yumuşak ışık (gri = yoğunluk)
    isi.png     -> ateş shader'ının ısı haritası (gri; yukarı uzun, aşağı kısa)
"""
from __future__ import annotations

import json
from pathlib import Path

import cv2
import numpy as np
import trimesh


def uv_model_donusumu(mesh: trimesh.Trimesh) -> tuple[tuple[float, float], tuple[float, float]]:
    """UV ile model XY arasındaki doğrusal bağ: x = ax·u + bx, y = ay·v + by."""
    uv, xy = mesh.visual.uv, mesh.vertices[:, :2]
    sonuc = []
    for e in (0, 1):
        A = np.column_stack([uv[:, e], np.ones(len(uv))])
        (a, b), *_ = np.linalg.lstsq(A, xy[:, e], rcond=None)
        sonuc.append((float(a), float(b)))
    return sonuc[0], sonuc[1]


def _piksel_model(px: np.ndarray, py: np.ndarray, boyut: tuple[int, int], don) -> np.ndarray:
    (ax, bx), (ay, by) = don
    h, w = boyut
    u, v = (px + 0.5) / w, 1 - (py + 0.5) / h
    return np.column_stack([u * ax + bx, v * ay + by])


def kenar_noktalari(maske: np.ndarray, mesh: trimesh.Trimesh, adet: int = 96,
                    zarf_px: float = 22) -> np.ndarray:
    """Siluetin dış hattında eşit aralıklı `adet` nokta: her satır (x, y, nx, ny), n dışa bakar."""
    # Alev dilleri arasındaki çentikler kapatılır: alevler dış zarftan çıkar, çentiğe dalmaz
    # Bulanık siluetin alçak eşiği: sivri uçları yuvarlayan, çentikleri dolduran yumuşak zarf
    zarf = (cv2.GaussianBlur(maske.astype(np.float32), (0, 0), zarf_px) > 0.30).astype(np.uint8)
    konturlar, _ = cv2.findContours(zarf, cv2.RETR_EXTERNAL, cv2.CHAIN_APPROX_NONE)
    k = max(konturlar, key=cv2.contourArea)[:, 0, :].astype(np.float64)
    # Kontur yumuşatılır ki normaller piksel merdiveninden ve sivri uçlardan etkilenmesin
    pencere = 15
    dolgu = np.vstack([k[-pencere:], k, k[:pencere]])
    cekirdek = np.ones(2 * pencere + 1) / (2 * pencere + 1)
    yumusak = np.column_stack([np.convolve(dolgu[:, e], cekirdek, "same") for e in (0, 1)])[pencere:-pencere]

    # Yay uzunluğuna göre eşit aralıklı örnekleme
    kapali = np.vstack([yumusak, yumusak[:1]])
    s = np.concatenate([[0], np.cumsum(np.linalg.norm(np.diff(kapali, axis=0), axis=1))])
    hedef = np.linspace(0, s[-1], adet, endpoint=False)
    p = np.column_stack([np.interp(hedef, s, kapali[:, e]) for e in (0, 1)])

    # Teğet -> normal; dış yön konturun dönüş yönünden
    teget = np.roll(p, -1, axis=0) - np.roll(p, 1, axis=0)
    teget /= np.linalg.norm(teget, axis=1, keepdims=True) + 1e-12
    normal = np.column_stack([teget[:, 1], -teget[:, 0]])
    alan = 0.5 * np.sum(kapali[:-1, 0] * kapali[1:, 1] - kapali[1:, 0] * kapali[:-1, 1])
    if alan < 0:
        normal = -normal
    # Görüntüde y aşağı, modelde yukarı: noktayı ve normali çevir
    don = uv_model_donusumu(mesh)
    xy = _piksel_model(p[:, 0], p[:, 1], maske.shape, don)
    (ax, _), (ay, _) = don
    n_model = np.column_stack([normal[:, 0] * np.sign(ax), -normal[:, 1] * np.sign(ay)])
    # Dış yön kontrolü: çoğunluk içe bakıyorsa hepsini çevir
    disari = p + normal * 4
    h, w = maske.shape
    ii = np.clip(np.round(disari[:, 1]).astype(int), 0, h - 1)
    jj = np.clip(np.round(disari[:, 0]).astype(int), 0, w - 1)
    if zarf[ii, jj].mean() > 0.5:
        n_model = -n_model
    n_model /= np.linalg.norm(n_model, axis=1, keepdims=True)
    return np.column_stack([xy, n_model])


def _kare(maske: np.ndarray, mesh: trimesh.Trimesh, boyut: int, pay: float):
    """Siluet merkezli, kenarı (1 + 2·pay)·en olan kare. Döner: (maskeden kareye afin M,
    piksel ölçeği, yayılma pikseli (maske), model XY kutusu)."""
    ys, xs = np.nonzero(maske)
    merkez = np.array([(xs.min() + xs.max()) / 2, (ys.min() + ys.max()) / 2])
    en = max(xs.max() - xs.min(), ys.max() - ys.min())
    kenar = en * (1 + 2 * pay)
    olcek = boyut / kenar
    M = np.array([[olcek, 0, boyut / 2 - merkez[0] * olcek],
                  [0, olcek, boyut / 2 - merkez[1] * olcek]], np.float32)
    don = uv_model_donusumu(mesh)
    koseler = _piksel_model(np.array([merkez[0] - kenar / 2, merkez[0] + kenar / 2]) - 0.5,
                            np.array([merkez[1] + kenar / 2, merkez[1] - kenar / 2]) - 0.5,
                            maske.shape, don)
    x0, x1 = sorted(koseler[:, 0])
    y0, y1 = sorted(koseler[:, 1])
    return M, olcek, pay * en, (float(x0), float(y0), float(x1), float(y1))


def hale_dokusu(maske: np.ndarray, mesh: trimesh.Trimesh, boyut: int = 256,
                pay: float = 0.35) -> tuple[np.ndarray, tuple[float, float, float, float]]:
    """Madalyonun arkasında, siluetten dışa doğru sönen ışık. Döner: (gri doku, model XY kutusu)."""
    M, _, yayilma, kutu = _kare(maske, mesh, boyut, pay)
    uzak = cv2.distanceTransform((~maske.astype(bool)).astype(np.uint8), cv2.DIST_L2, 5)
    deger = np.clip(1 - uzak / (yayilma * 0.55), 0, 1) ** 2.5
    doku = cv2.warpAffine(deger.astype(np.float32), M, (boyut, boyut), flags=cv2.INTER_AREA,
                          borderMode=cv2.BORDER_CONSTANT, borderValue=0)
    doku = cv2.GaussianBlur(doku, (0, 0), boyut / 128)
    return np.clip(doku * 255, 0, 255).astype(np.uint8), kutu


def isi_alani(maske: np.ndarray, mesh: trimesh.Trimesh, boyut: int = 256,
              pay: float = 0.35) -> tuple[np.ndarray, tuple[float, float, float, float]]:
    """Ateş shader'ının ısı haritası: siluette 1, dışarı doğru söner; yukarı uzun
    (alev yükselir), yanlara kısa, aşağı çok kısa. Hale ile aynı kare/kutu."""
    M, olcek, yayilma, kutu = _kare(maske, mesh, boyut, pay)
    kare = cv2.warpAffine(maske.astype(np.float32), M, (boyut, boyut), flags=cv2.INTER_AREA,
                          borderMode=cv2.BORDER_CONSTANT, borderValue=0)
    kare = cv2.GaussianBlur(kare, (0, 0), 1.5)
    marj = yayilma * olcek                      # kare kenarına kalan boşluk (piksel)
    # Yanlara/aşağı: kısa, yumuşak sönüm
    uzak = cv2.distanceTransform((kare < 0.5).astype(np.uint8), cv2.DIST_L2, 5)
    yan = np.clip(1 - uzak / (0.32 * marj), 0, 1) ** 1.5
    # Yukarı: silueti yukarı doğru kaydırarak sürükle, uzadıkça zayıflasın
    yukari = np.zeros_like(kare)
    K = int(0.9 * marj)
    for k in range(1, K + 1):
        kay = np.zeros_like(kare)
        kay[:-k] = kare[k:]                     # y satırındaki değer, y+k (altındaki) siluetten gelir
        yukari = np.maximum(yukari, kay * (1 - k / K) ** 1.1)
    isi = np.maximum(np.maximum(kare, yan), yukari)
    isi = cv2.GaussianBlur(isi, (0, 0), boyut / 160)
    return np.clip(isi * 255, 0, 255).astype(np.uint8), kutu


def efekt_yaz(maske: np.ndarray, mesh: trimesh.Trimesh, cikti: Path, adet: int = 96) -> None:
    """kenar.json, hale.png ve isi.png dosyalarını `cikti` klasörüne yazar."""
    cikti = Path(cikti)
    cikti.mkdir(parents=True, exist_ok=True)
    noktalar = kenar_noktalari(maske, mesh, adet)
    hale, kutu = hale_dokusu(maske, mesh)
    isi, _ = isi_alani(maske, mesh)
    (cikti / "kenar.json").write_text(json.dumps({
        "noktalar": np.round(noktalar, 5).tolist(),
        "noktalar_duz": np.round(noktalar, 5).reshape(-1).tolist(),   # Unity JsonUtility için
        "hale_kutu": [round(v, 5) for v in kutu]}))
    cv2.imwrite(str(cikti / "hale.png"), hale)
    cv2.imwrite(str(cikti / "isi.png"), isi)
