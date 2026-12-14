"""Theta S çift balık gözü geometrisi (Jetson Nano 5W & PC; Python 3.6, numpy + OpenCV).

Yalnızca ölçülmüş lens kalibrasyonu (LENS1/LENS2/LENS2_DON), kamera eğimi (EGIM) ve sanal düz
kamera projeksiyonu (CV_16SC2 sabit noktalı hızlı remap) içerir. Eski ağır pusula/takip kodları yok.

Robot koordinatı: x sağ, y yukarı, z ileri (metre). Unity ile aynı sol-el koordinat sistemi.
"""

import json
import math
import os

import cv2
import numpy as np

GEN, YUK = 1280, 720

# Ölçülmüş lens modeli: merkez x, y (px), ölçek (px/rad), eğrilik; 2. lens dönmesi.
# r = ölçek * th * (1 + eğrilik * (th^2 - 1)), native/araki_konum ile aynı (14 Ara 2026)
LENS1 = (318.20, 316.51, 189.07, -0.0280)
LENS2 = (960.28, 317.94, 190.24, -0.0256)


def _don(rx, ry, rz):
    cx, sx = math.cos(math.radians(rx)), math.sin(math.radians(rx))
    cy, sy = math.cos(math.radians(ry)), math.sin(math.radians(ry))
    cz, sz = math.cos(math.radians(rz)), math.sin(math.radians(rz))
    Rx = np.array([[1.0, 0.0, 0.0], [0.0, cx, -sx], [0.0, sx, cx]])
    Ry = np.array([[cy, 0.0, sy], [0.0, 1.0, 0.0], [-sy, 0.0, cy]])
    Rz = np.array([[cz, -sz, 0.0], [sz, cz, 0.0], [0.0, 0.0, 1.0]])
    return Rz @ Ry @ Rx


LENS2_DON = _don(0.949, -0.578, 0.639)

EGIM_DOSYASI = os.path.expanduser("~/.config/robot/kamera_egimi.json")


def egim_oku():
    try:
        with open(EGIM_DOSYASI) as f:
            e = json.load(f)
        return float(e.get("ileri", 0.0)), float(e.get("yan", 0.0))
    except (OSError, ValueError, TypeError):
        return -0.36, 2.12


EGIM_ILERI, EGIM_YAN = egim_oku()


def egim_matrisi(ileri, yan):
    """Gerçek (düz) robot yönü -> kameranın gördüğü yön."""
    return _don(-ileri, 0.0, 0.0) if yan == 0 else _don(0.0, 0.0, yan) @ _don(-ileri, 0.0, 0.0)


EGIM = egim_matrisi(EGIM_ILERI, EGIM_YAN)


def yon_pikseller(d):
    """Robot koordinatındaki birim ışınlar (N,3) -> ham 1280x720 karedeki (u, v) piksel (N,2) float32."""
    d = np.asarray(d, dtype=np.float64) @ EGIM.T
    c = np.stack([-d[:, 1], d[:, 0], d[:, 2]], -1)
    on = c[:, 2] >= 0
    c2 = np.stack([-c[:, 0], c[:, 1], -c[:, 2]], -1) @ LENS2_DON.T
    k = np.where(on[:, None], c, c2)
    L = np.where(on[:, None], np.array(LENS1)[None], np.array(LENS2)[None])
    th = np.arccos(np.clip(k[:, 2], -1.0, 1.0))
    n = np.maximum(np.hypot(k[:, 0], k[:, 1]), 1e-12)
    r = th * (1.0 + L[:, 3] * (th * th - 1.0)) * L[:, 2]
    u = L[:, 0] + k[:, 0] / n * r
    v = L[:, 1] - k[:, 1] / n * r
    return np.stack([u, v], -1).astype(np.float32)


class SanalKamera:
    """Theta S çift balık gözü görüntüsünden tek bir düz (iğne deliği) sanal kamera kesiti üretir."""

    def __init__(self, yaw_deg, fov_deg, gen, yuk, egim_deg=0.0):
        self.yaw = float(yaw_deg)
        self.fov = float(fov_deg)
        self.gen = int(gen)
        self.yuk = int(yuk)
        self.egim = float(egim_deg)
        self.f = (self.gen * 0.5) / math.tan(math.radians(self.fov * 0.5))
        self.cx = self.gen * 0.5
        self.cy = self.yuk * 0.5

        # Kamera eksenleri (sağ, aşağı, ileri) -> robot koordinatı (x sağ, y yukarı, z ileri)
        yr = math.radians(self.yaw)
        pr = math.radians(self.egim)
        sy, cy = math.sin(yr), math.cos(yr)
        sp, cp = math.sin(pr), math.cos(pr)
        ileri = np.array([sy * cp, sp, cy * cp], dtype=np.float64)
        sag = np.array([cy, 0.0, -sy], dtype=np.float64)
        asagi = np.cross(ileri, sag)
        if asagi[1] > 0:
            asagi = -asagi
        asagi /= np.linalg.norm(asagi)
        self.R = np.column_stack([sag, asagi, ileri])

        v, u = np.mgrid[0:self.yuk, 0:self.gen]
        a = (u + 0.5 - self.cx) / self.f
        b = (v + 0.5 - self.cy) / self.f
        isin = np.stack([a, b, np.ones_like(a)], axis=-1).reshape(-1, 3) @ self.R.T
        isin /= np.linalg.norm(isin, axis=1, keepdims=True)
        uv = yon_pikseller(isin).reshape(self.yuk, self.gen, 2)
        self.mx = np.ascontiguousarray(uv[:, :, 0], dtype=np.float32)
        self.my = np.ascontiguousarray(uv[:, :, 1], dtype=np.float32)
        # Sabit noktalı remap haritası: Jetson Nano ARM CPU'da belirgin hızlanma sağlar
        self._m1, self._m2 = cv2.convertMaps(self.mx, self.my, cv2.CV_16SC2)

    def goruntu(self, ham_gri):
        return cv2.remap(ham_gri, self._m1, self._m2, cv2.INTER_LINEAR, borderMode=cv2.BORDER_CONSTANT, borderValue=0)
