"""ARobot — Canlı Harita, Derinlik, Sürüş, Keşif Önerisi & Otonom Haritalama Sunucusu (Mac MPS).

Özellikler:
  - Tüm ağır AI modelleri (Depth Anything V2 Small 252x252 + XFeat 4x256x256) bu Mac'in MPS GPU'sunda çalışır.
  - Jetson'dan canlı 360° görüntü + sıkıştırılmamış ham ArUco + bulanıklık kapısı alır.
  - ArUco + zemin-sıfırlama kalibrasyonuyla yerdeki 2.5-4 cm ince profilleri/engelleri net yakalar.
  - UDP 8081 üzerinden düşük gecikmeli manuel sürüş (WASD / ok tuşları) + 300 ms güvenlik zaman aşımı.
  - Ekranda canlı keşif yönlendirmesi (uzak/bulanık keşfedilmemiş yöne doğru ok + yön önerisi).
  - İsteğe bağlı Otonom Haritalama (Frontier Explorer) modu — varsayılan KAPALI, Space/WASD anında devralır.
"""

import base64
import json
import math
import os
import socket
import struct
import subprocess
import sys
import threading
import time
import urllib.request
from collections import deque
from http.server import BaseHTTPRequestHandler, HTTPServer
from socketserver import ThreadingMixIn
from urllib.parse import urlsplit

import cv2
import numpy as np
import torch
import torch.nn.functional as F
from transformers import AutoModelForDepthEstimation

HERE = os.path.dirname(os.path.abspath(__file__))
REPO_ROOT = os.path.abspath(os.path.join(HERE, "..", ".."))
sys.path.insert(0, os.path.join(REPO_ROOT, "robot", "jetson", "surus_koprusu"))
import teta_geometri as teta

ROBOT_HOST = os.environ.get("ROBOT_HOST", "172.30.16.202")
ROBOT_PORT = int(os.environ.get("ROBOT_PORT", "8080"))
ROBOT_UDP_PORT = 8081
ROBOT_URL = f"http://{ROBOT_HOST}:{ROBOT_PORT}"
PORT = int(os.environ.get("CANLI_PORT", "8790"))

DEVICE = "mps" if torch.backends.mps.is_available() else "cpu"
CW, CH, FGORUS, FEGIM = 256, 256, 90.0, -7.0
VIEWS = (-90, 0, 90, 180)
LABELS = {-90: "SOL -90", 0: "ON 0", 90: "SAG +90", 180: "ARKA 180"}
KAMS = {y: teta.SanalKamera(float(y), FGORUS, CW, CH, FEGIM) for y in VIEWS}

BEV_R = 1.15
BEV_N = 230
PX_M = BEV_N / (2.0 * BEV_R)

MAP_N, MAP_HC = 200, 0.05
HALF = MAP_N // 2
DIRS8 = [(-1, 0), (-1, 1), (0, 1), (1, 1), (1, 0), (1, -1), (0, -1), (-1, -1)]


def _view_geom(kam):
    v, u = np.mgrid[0:CH, 0:CW]
    a = (u + 0.5 - kam.cx) / kam.f
    b = (v + 0.5 - kam.cy) / kam.f
    return (np.stack([a, b, np.ones_like(a)], -1).reshape(-1, 3) @ kam.R.T).reshape(CH, CW, 3).astype(np.float32)


ISIN_V = {y: _view_geom(KAMS[y]) for y in VIEWS}


def aci_fark_deg(a, b):
    return (a - b + 180.0) % 360.0 - 180.0


def _dondur(x, z, aci):
    c, s = math.cos(aci), math.sin(aci)
    return x * c + z * s, -x * s + z * c


class Poz2:
    def __init__(self, x, z, aci):
        self.x, self.z, self.aci = float(x), float(z), float(aci)

    def uygula(self, lx, lz):
        dx, dz = _dondur(lx, lz, self.aci)
        return self.x + dx, self.z + dz

    def ters(self):
        c, s = math.cos(self.aci), math.sin(self.aci)
        return Poz2(-(self.x * c - self.z * s), -(self.x * s + self.z * c), -self.aci)

    def sonra(self, b):
        x, z = self.uygula(b.x, b.z)
        return Poz2(x, z, self.aci + b.aci)


def bev_lut_kur(h_kam=0.180):
    v, u = np.mgrid[0:BEV_N, 0:BEV_N]
    x = (u + 0.5) / BEV_N * 2.0 * BEV_R - BEV_R
    z = BEV_R - (v + 0.5) / BEV_N * 2.0 * BEV_R
    pts = np.stack([x, -np.full_like(x, h_kam), z], axis=-1).reshape(-1, 3)
    d = pts / np.maximum(np.linalg.norm(pts, axis=1, keepdims=True), 1e-8)
    uv = teta.yon_pikseller(d).reshape(BEV_N, BEV_N, 2)
    m1, m2 = cv2.convertMaps(np.ascontiguousarray(uv[:, :, 0], np.float32),
                             np.ascontiguousarray(uv[:, :, 1], np.float32), cv2.CV_16SC2)
    rad = np.hypot(x, z)
    halka = ((rad >= 0.32) & (rad <= 1.05)).astype(np.uint8) * 255
    l_vi = np.full(BEV_N * BEV_N, -1, np.int32)
    l_u = np.zeros_like(l_vi)
    l_v = np.zeros_like(l_vi)
    for vi, yv in enumerate(VIEWS):
        kam = KAMS[yv]
        cp = pts @ kam.R
        uu = np.round(kam.cx + kam.f * cp[:, 0] / np.maximum(cp[:, 2], 1e-5)).astype(np.int32)
        vv = np.round(kam.cy + kam.f * cp[:, 1] / np.maximum(cp[:, 2], 1e-5)).astype(np.int32)
        ok = (cp[:, 2] > 0.05) & (uu >= 0) & (uu < CW) & (vv >= 0) & (vv < CH) & (l_vi == -1)
        l_vi[ok] = vi
        l_u[ok] = uu[ok]
        l_v[ok] = vv[ok]
    return m1, m2, halka, l_vi.reshape(BEV_N, BEV_N), l_u.reshape(BEV_N, BEV_N), l_v.reshape(BEV_N, BEV_N)


def equirect_lut_kur(gen=640, yuk=280):
    v, u = np.mgrid[0:yuk, 0:gen]
    lon = ((u + 0.5) / gen - 0.5) * 2.0 * math.pi
    lat = math.radians(55.0) - (v + 0.5) / yuk * math.radians(110.0)
    d = np.stack([np.cos(lat) * np.sin(lon), np.sin(lat), np.cos(lat) * np.cos(lon)], -1).reshape(-1, 3)
    uv = teta.yon_pikseller(d).reshape(yuk, gen, 2)
    return cv2.convertMaps(np.ascontiguousarray(uv[:, :, 0], np.float32),
                           np.ascontiguousarray(uv[:, :, 1], np.float32), cv2.CV_16SC2)


PAN_M1, PAN_M2 = equirect_lut_kur()


EGO_MASK_DOSYA = os.path.join(HERE, "ego_mask.npy")
ISIN_BIRIM = {y: (ISIN_V[y] / np.linalg.norm(ISIN_V[y], axis=-1, keepdims=True)).astype(np.float32) for y in VIEWS}


class SafDonusGovdeMaskesi:
    """Saf dönüş sıfır-akış gövde/anten maskesi (Derinlik-SONRASI, tek seferde öğrenir ve diske kilitler).

    Fiziksel ilke: |Δθ_XFeat| >= 8° saf dönüşte 15 cm yakındaki duvar bile >=28 px kayarken
    yalnızca kameraya rijit bağlı şasi, antenler (üst kenara kadar) ve turuncu kablo 0.0 px sabit kalır.
    360° dairesel bağlantılı-bileşen filtresiyle alt şasiye bağlı tüm antenler korunur, tavan/duvar asla giremez.
    """

    def __init__(self):
        self.maske = np.zeros((4, CH, CW), dtype=bool)
        self.maske[:, int(CH * 0.89):, :] = True
        self.oylar = np.zeros((4, CH, CW), dtype=np.uint8)
        self.n_donus = 0
        self.kilitli = False
        self._diskten_yukle()

    def _diskten_yukle(self):
        if os.path.exists(EGO_MASK_DOSYA):
            try:
                arr = np.load(EGO_MASK_DOSYA)
                if arr.shape == (4, CH, CW):
                    self.maske = arr.astype(bool)
                    self.kilitli = True
                    self.n_donus = 6
                    print(f"Kilitli gövde/anten maskesi diskten yüklendi: {EGO_MASK_DOSYA}", flush=True)
            except Exception:
                pass

    def sifirla(self, disk_sil=False):
        if disk_sil:
            self.oylar[:] = 0
            self.n_donus = 0
            self.kilitli = False
            self.maske[:] = False
            self.maske[:, int(CH * 0.89):, :] = True
            try:
                if os.path.exists(EGO_MASK_DOSYA):
                    os.remove(EGO_MASK_DOSYA)
            except OSError:
                pass

    def _maske_insa(self, min_oy):
        """4 yüzü 360° dairesel birleştirip yalnız alt şasiye bağlı gövde/anten bileşenlerini korur."""
        serit_raw = np.hstack([(self.oylar[vi] >= min_oy).astype(np.uint8) for vi in range(4)])
        serit_raw[int(CH * 0.89):, :] = 1
        # Alt şasi içi koyu delikleri (ör. ARKA 180 antenler arası pil kapağı) yatay taramayla tamamen kapat!
        for r in range(int(CH * 0.72), CH):
            xs_r = np.nonzero(serit_raw[r])[0]
            if len(xs_r) >= 2:
                # Her yüz içinde (256 px) sol ve sağ maske pikselleri arasındaki şasi boşluğunu doldur
                for vi in range(4):
                    x0, x1 = vi * CW, (vi + 1) * CW
                    in_v = xs_r[(xs_r >= x0) & (xs_r < x1)]
                    if len(in_v) >= 2 and (in_v[-1] - in_v[0]) > 40:
                        serit_raw[r, in_v[0]:in_v[-1] + 1] = 1
        serit_raw = cv2.morphologyEx(serit_raw, cv2.MORPH_CLOSE, np.ones((7, 7), np.uint8))

        # 360° dairesel wraparound: ARKA 180 ile SOL -90 sınırından taşan anten ucu kopmasın!
        pad = 64
        genis = np.hstack([serit_raw[:, -pad:], serit_raw, serit_raw[:, :pad]])
        _, lbl = cv2.connectedComponents(genis)
        alt_idler = set(np.unique(lbl[int(CH * 0.80):, :])) - {0}
        tut = np.isin(lbl, list(alt_idler)).astype(np.uint8)
        tut = tut[:, pad:pad + 4 * CW]
        tut = cv2.dilate(tut, np.ones((7, 7), np.uint8))
        for vi in range(4):
            m = tut[:, vi * CW:(vi + 1) * CW] > 0
            m[int(CH * 0.89):, :] = True
            self.maske[vi] = m

    def saf_donus_oyla(self, prev_gri, cur_gri, dtheta_deg, eslesme, bev_adim):
        """Yalnız görsel olarak doğrulanmış saf dönüşte (PWM'e SIFIR güven!) oy toplar."""
        if self.kilitli:
            return False
        if abs(dtheta_deg) < 7.5 or abs(dtheta_deg) > 45.0 or eslesme < 40 or bev_adim > 0.05:
            return False
        c, s = math.cos(math.radians(dtheta_deg)), math.sin(math.radians(dtheta_deg))
        for vi, yv in enumerate(VIEWS):
            p0 = cv2.remap(prev_gri, KAMS[yv]._m1, KAMS[yv]._m2, cv2.INTER_LINEAR, borderMode=cv2.BORDER_CONSTANT, borderValue=0).astype(np.float32)
            p1 = cv2.remap(cur_gri, KAMS[yv]._m1, KAMS[yv]._m2, cv2.INTER_LINEAR, borderMode=cv2.BORDER_CONSTANT, borderValue=0).astype(np.float32)
            rn = ISIN_BIRIM[yv]
            rx = rn[..., 0] * c + rn[..., 2] * s
            ry = rn[..., 1]
            rz = -rn[..., 0] * s + rn[..., 2] * c
            uv = teta.yon_pikseller(np.stack([rx, ry, rz], -1).reshape(-1, 3)).reshape(CH, CW, 2)
            wp = cv2.remap(prev_gri, uv[..., 0], uv[..., 1], cv2.INTER_LINEAR, borderMode=cv2.BORDER_CONSTANT, borderValue=0).astype(np.float32)
            e_st = cv2.GaussianBlur(np.abs(p1 - p0), (5, 5), 0)
            e_wd = cv2.GaussianBlur(np.abs(p1 - wp), (5, 5), 0)
            is_body = (e_st < 14.0) & (e_wd > 2.0 * e_st + 8.0)
            self.oylar[vi] += is_body.astype(np.uint8)
        self.n_donus += 1
        if self.n_donus >= 3:
            self._maske_insa(max(2, self.n_donus - 1))
        if self.n_donus >= 5:
            self._maske_insa(4)
            self.kilitli = True
            try:
                np.save(EGO_MASK_DOSYA, self.maske)
                print(f"Gövde/anten maskesi KİLİTLENDİ ({self.n_donus} saf dönüş) -> {EGO_MASK_DOSYA}", flush=True)
            except OSError:
                pass
        return True


def zemin_kalibre(d_pred, isin, govde, h_kam, ar_obs=None):
    """Zemin düzleminden metrik derinlik + 5x5 Sobel uçan-piksel filtresi + Çift Katman (A: duvar, B: 2-8 cm yer profili)."""
    uz_yatay = np.hypot(isin[..., 0], isin[..., 2])
    asagi = -isin[..., 1]
    z_floor = np.where(asagi > 0.02, h_kam / np.maximum(asagi, 0.02), np.inf)
    inv_z = np.where(asagi > 0.02, asagi / h_kam, 0.0)
    sasi = (z_floor * uz_yatay) < 0.22
    aday = (~govde) & (~sasi) & (z_floor >= 0.25) & (z_floor <= 2.2)
    ys, xs = np.nonzero(aday)
    if len(ys) < 60:
        b0 = np.zeros((CH, CW), bool)
        return np.full((CH, CW), 2.0, np.float32), b0, b0, b0, b0, b0, b0

    step = max(1, len(ys) // 500)
    X = inv_z[ys[::step], xs[::step]]
    Y = d_pred[ys[::step], xs[::step]]
    A = np.stack([X, np.ones_like(X)], axis=1)
    sol, _, _, _ = np.linalg.lstsq(A, Y, rcond=None)
    a, b = float(sol[0]), float(sol[1])
    inl = np.ones(len(X), dtype=bool)
    for pct in (75, 62):
        res = np.abs(Y - (a * X + b))
        inl = res <= np.percentile(res, pct)
        if inl.sum() >= 25:
            sol, _, _, _ = np.linalg.lstsq(A[inl], Y[inl], rcond=None)
            if sol[0] > 0:
                a, b = float(sol[0]), float(sol[1])

    # Görüş açısında temiz ArUco varsa metrik ölçeği kilitle!
    if ar_obs and a > 0:
        Xi, Yi = X[inl], Y[inl]
        xs_a, ys_a, ws_a = [Xi], [Yi], [np.ones_like(Xi)]
        for d_ar, z_ar in ar_obs:
            xs_a.append(np.array([1.0 / z_ar], np.float32))
            ys_a.append(np.array([d_ar], np.float32))
            ws_a.append(np.array([28.0], np.float32))
        Xw = np.concatenate(xs_a)
        Yw = np.concatenate(ys_a)
        Ww = np.sqrt(np.concatenate(ws_a))
        Aw = np.stack([Xw, np.ones_like(Xw)], axis=1) * Ww[:, None]
        solw, _, _, _ = np.linalg.lstsq(Aw, Yw * Ww, rcond=None)
        if solw[0] > 0:
            a, b = float(solw[0]), float(solw[1])

    Z = np.clip(a / np.maximum(d_pred - b, a / 6.0), 0.15, 6.0)
    h_m = h_kam + Z * isin[..., 1]

    # Zemin sıfır-ofseti düzeltmesi: kamera 1-2° eğildiyse düz zeminin ortancasını tam 0.00 cm'ye çek!
    ys_i, xs_i = ys[::step][inl], xs[::step][inl]
    if len(ys_i) >= 20:
        h_ofset = float(np.median(h_m[ys_i, xs_i]))
        if abs(h_ofset) < 0.05:
            h_m = h_m - h_ofset

    # 5x5 Sobel uçan-piksel (flying-pixel) kenar filtresi (derinlik sıçramalarındaki hayalet çizgileri siler!)
    gx = cv2.Sobel(Z, cv2.CV_32F, 1, 0, ksize=5)
    gy = cv2.Sobel(Z, cv2.CV_32F, 0, 1, ksize=5)
    mag = np.hypot(gx, gy)
    gec_ham = (~govde) & (~sasi)
    p95 = float(np.percentile(mag[gec_ham], 95)) if gec_ham.any() else 1e9
    ucan = cv2.dilate((mag > max(p95, 0.35)).astype(np.uint8), np.ones((5, 5), np.uint8)) > 0

    gec = gec_ham & (~ucan)
    acik = gec & (h_m >= -0.045) & (h_m <= 0.028) & (Z <= 2.6)
    engel_B = gec & (h_m > 0.030) & (h_m <= 0.085) & (Z <= 1.15)   # Katman B: 3-8.5 cm gerçek yer profilleri (düz zemin gürültüsü yok!)
    engel_A = gec & (h_m > 0.085) & (h_m <= 0.350) & (Z <= 2.50)   # Katman A: duvar/masa/yürüyen ayak
    engel = engel_A | engel_B
    ust = gec & (h_m > 0.350) & (Z <= 2.4)
    return Z, acik, engel, engel_A, engel_B, ust, ucan


def sutun_mesafeleri(Z, acik, engel):
    """Vektörize 64-sütun 2B mesafe çıkarımı (~2 ms — önceki Python döngüsünden ~8x hızlı!)."""
    PW = 64
    step = CW // PW
    d = np.full(PW, np.nan, np.float32)
    sat = np.full(PW, -1, np.int32)
    Z_blk = Z.reshape(CH, PW, step)
    e_blk = engel.reshape(CH, PW, step)
    a_blk = acik.reshape(CH, PW, step)
    e_cnt = e_blk.sum(axis=(0, 2))
    a_cnt = a_blk.sum(axis=(0, 2))
    for k in range(PW):
        if e_cnt[k] >= 8:
            ek = e_blk[:, k, :]
            d[k] = float(np.percentile(Z_blk[:, k, :][ek], 25))
            sat[k] = int(np.percentile(np.nonzero(ek)[0], 85))
        elif a_cnt[k] >= 6:
            ys_a = np.nonzero(a_blk[:, k, :])[0]
            y_top = int(np.percentile(ys_a, 10))
            d[k] = float(min(2.6, np.median(Z_blk[y_top, k, :])))
            sat[k] = y_top
    return d, sat


GARANTI_MENZIL = 1.50  # m: CSM ve yüksek güvenli duvar sınırı


def harita_guncelle_cift(grid_A, grid_B, px, pz, yaw_deg, Z, acik, engel_A, engel_B, d_A, offset_deg=0.0):
    """Çift Katmanlı 2B Harita (Deep Research §2):
    - Katman A (8-35 cm): Gauss ağırlıklı tam serbest-uzay raycast -> yürüyen ayaklar 2-3 sn'de silinir!
    - Katman B (1.8-8 cm, <=1.30 m): Üst duvar ışınlarıyla ASLA oyulmaz -> yalnız düz zemin gözlemiyle silinir!
    """
    # 1) Katman A: 32 sütun ışın taraması, Gauss mesafe ağırlığı w(r) = exp(-0.5 * (max(0, r - 1.2) / 0.65)^2)
    kolon_yon = np.linspace(-45.0, 45.0, len(d_A))
    for j in range(0, len(d_A), 2):
        dist = float(d_A[j])
        if not math.isfinite(dist) or dist < 0.24:
            continue
        w = math.exp(-0.5 * ((max(0.0, dist - 1.20) / 0.65) ** 2))
        if w < 0.04:
            continue
        ang = math.radians(yaw_deg + offset_deg + float(kolon_yon[j]))
        sx, sz = math.sin(ang), math.cos(ang)
        bos_son = min(dist - 0.12, 2.20)
        if bos_son > 0.26:
            ts = np.arange(0.24, bos_son, MAP_HC)
            gxs = np.round((px + sx * ts) / MAP_HC).astype(np.int32) + HALF
            gzs = np.round((pz + sz * ts) / MAP_HC).astype(np.int32) + HALF
            ok = (gxs >= 0) & (gxs < MAP_N) & (gzs >= 0) & (gzs < MAP_N)
            mev = grid_A[gzs[ok], gxs[ok]]
            azalt = np.where((mev > 0.0) & (mev < 2.2), 0.58 * w, 0.42 * w)
            grid_A[gzs[ok], gxs[ok]] = np.maximum(-2.8, mev - azalt)
        if dist <= 2.30:
            gx = int(round((px + sx * dist) / MAP_HC)) + HALF
            gz = int(round((pz + sz * dist) / MAP_HC)) + HALF
            if 0 <= gx < MAP_N and 0 <= gz < MAP_N:
                grid_A[gz, gx] = min(3.8, grid_A[gz, gx] + 0.85 * w)

    # 2) Katman B (3-8.5 cm yer profilleri, r <= 1.15 m): yüksek güven + düz zeminle temizleme
    isin = ISIN_V[int(offset_deg)]
    cy, sy = math.cos(math.radians(yaw_deg)), math.sin(math.radians(yaw_deg))
    ys_b, xs_b = np.nonzero(engel_B[::2, ::2])
    if len(ys_b) >= 6:
        ys_b *= 2; xs_b *= 2
        zb = Z[ys_b, xs_b]
        ok_r = (zb >= 0.30) & (zb <= 1.15)
        if ok_r.any():
            pr = isin[ys_b[ok_r], xs_b[ok_r]] * zb[ok_r, None]
            wx = px + pr[:, 0] * cy + pr[:, 2] * sy
            wz = pz - pr[:, 0] * sy + pr[:, 2] * cy
            gxs = np.round(wx / MAP_HC).astype(np.int32) + HALF
            gzs = np.round(wz / MAP_HC).astype(np.int32) + HALF
            ok = (gxs >= 0) & (gxs < MAP_N) & (gzs >= 0) & (gzs < MAP_N)
            if ok.any():
                hucre = np.unique(gzs[ok] * MAP_N + gxs[ok])
                hz, hx = hucre // MAP_N, hucre % MAP_N
                grid_B[hz, hx] = np.minimum(3.8, grid_B[hz, hx] + 0.55)

    ys_g, xs_g = np.nonzero(acik[::2, ::2])
    if len(ys_g) >= 6:
        ys_g *= 2; xs_g *= 2
        zg = Z[ys_g, xs_g]
        ok_r = (zg >= 0.28) & (zg <= 1.30)
        if ok_r.any():
            pr = isin[ys_g[ok_r], xs_g[ok_r]] * zg[ok_r, None]
            wx = px + pr[:, 0] * cy + pr[:, 2] * sy
            wz = pz - pr[:, 0] * sy + pr[:, 2] * cy
            gxs = np.round(wx / MAP_HC).astype(np.int32) + HALF
            gzs = np.round(wz / MAP_HC).astype(np.int32) + HALF
            ok = (gxs >= 0) & (gxs < MAP_N) & (gzs >= 0) & (gzs < MAP_N)
            if ok.any():
                hucre = np.unique(gzs[ok] * MAP_N + gxs[ok])
                hz, hx = hucre // MAP_N, hucre % MAP_N
                grid_B[hz, hx] = np.maximum(-1.5, grid_B[hz, hx] - 0.55)


def csm_duzelt(grid_A, px, pz, yaw_deg, radar_360):
    """Öncül-Sınırlı 2D Sanal-LiDAR CSM (r <= 1.50 m, maks düzeltme ±4 cm / ±2°, <2 ms)."""
    if not radar_360 or len(radar_360) < 12:
        return px, pz, yaw_deg, False
    occ_bin = (grid_A > 1.35).astype(np.float32)
    if occ_bin.sum() < 25:
        return px, pz, yaw_deg, False

    pts = []
    for rel_deg, dist in radar_360:
        if 0.28 <= dist <= 1.50:
            r = math.radians(float(rel_deg))
            pts.append((math.sin(r) * dist, math.cos(r) * dist))
    if len(pts) < 12:
        return px, pz, yaw_deg, False
    pts_arr = np.array(pts, dtype=np.float32)

    lik = cv2.GaussianBlur(occ_bin, (7, 7), 1.35)
    dxs = np.array([-0.06, -0.04, -0.02, 0.0, 0.02, 0.04, 0.06], dtype=np.float32)
    dzs = np.array([-0.06, -0.04, -0.02, 0.0, 0.02, 0.04, 0.06], dtype=np.float32)
    dths = np.array([-2.0, -1.0, 0.0, 1.0, 2.0], dtype=np.float32)

    best_s = -1e9
    best_pose = (px, pz, yaw_deg)
    prior_s = -1e9
    best_raw = 0.0

    for dth in dths:
        th = math.radians(yaw_deg + float(dth))
        c, s = math.cos(th), math.sin(th)
        rx_p = pts_arr[:, 0] * c + pts_arr[:, 1] * s
        rz_p = -pts_arr[:, 0] * s + pts_arr[:, 1] * c
        gx = np.round((px + dxs[:, None, None] + rx_p[None, None, :]) / MAP_HC).astype(np.int32) + HALF
        gz = np.round((pz + dzs[None, :, None] + rz_p[None, None, :]) / MAP_HC).astype(np.int32) + HALF
        ok = (gx >= 0) & (gx < MAP_N) & (gz >= 0) & (gz < MAP_N)
        vals = np.where(ok, lik[np.clip(gz, 0, MAP_N - 1), np.clip(gx, 0, MAP_N - 1)], 0.0)
        mean_hit = vals.mean(axis=2)
        pen = 0.05 * ((dxs[:, None] / 0.04) ** 2 + (dzs[None, :] / 0.04) ** 2) + 0.02 * ((float(dth) / 2.0) ** 2)
        sc = mean_hit - pen
        if dth == 0.0:
            prior_s = float(sc[3, 3])
        idx = int(np.argmax(sc))
        ix, iz = divmod(idx, 7)
        if float(sc[ix, iz]) > best_s:
            best_s = float(sc[ix, iz])
            best_raw = float(mean_hit[ix, iz])
            best_pose = (px + float(dxs[ix]), pz + float(dzs[iz]), ((yaw_deg + float(dth) + 180.0) % 360.0) - 180.0)

    if best_raw > 0.25 and best_s > prior_s + 0.025:
        # Adım başına düzeltme kesinlikle ±4 cm / ±2° ile sınırlı (BEV+XFeat ölçeğini asla bozmaz!)
        dx_c = max(-0.04, min(0.04, 0.55 * (best_pose[0] - px)))
        dz_c = max(-0.04, min(0.04, 0.55 * (best_pose[1] - pz)))
        dy_c = max(-2.0, min(2.0, 0.55 * aci_fark_deg(best_pose[2], yaw_deg)))
        return px + dx_c, pz + dz_c, ((yaw_deg + dy_c + 180.0) % 360.0) - 180.0, True
    return px, pz, yaw_deg, False


def harita_temizle_cift(grid_A, grid_B):
    """Katman A (duvarlar) ve Katman B (yer profilleri) ayrı temizlenir, planlama için birleşimi alınır."""
    ker3 = np.ones((3, 3), np.uint8)
    free_m = (grid_A < -0.75).astype(np.uint8)
    free_m = cv2.morphologyEx(free_m, cv2.MORPH_CLOSE, ker3)

    occ_A_raw = (grid_A > 1.35).astype(np.uint8)
    komsu_A = cv2.filter2D(occ_A_raw, -1, np.array([[1, 1, 1], [1, 0, 1], [1, 1, 1]], np.uint8))
    occ_A = ((occ_A_raw > 0) & ((komsu_A >= 1) | (grid_A > 2.5))).astype(np.uint8)
    occ_A = cv2.morphologyEx(occ_A, cv2.MORPH_CLOSE, ker3)

    occ_B_raw = (grid_B > 2.25).astype(np.uint8)
    komsu_B = cv2.filter2D(occ_B_raw, -1, np.array([[1, 1, 1], [1, 0, 1], [1, 1, 1]], np.uint8))
    occ_B = ((occ_B_raw > 0) & (komsu_B >= 2)).astype(np.uint8)
    occ_B[occ_A > 0] = 0

    occ_bir = (occ_A > 0) | (occ_B > 0)
    free_m[occ_bir] = 0
    return free_m > 0, occ_A > 0, occ_B > 0


def frontier_ve_rota_bul(grid_A, grid_B, px, pz, yaw_deg, iz=None, mevcut_hedef=None, yasak_hedefler=None):
    """Çift katmanlı costmap + Düşük Güvenli (>1.5 m) NBV + Histerezisli BFS güvenli rota planlayıcı."""
    free, occ_A, occ_B = harita_temizle_cift(grid_A, grid_B)
    occ = occ_A | occ_B
    unk = (~free) & (~occ)
    bilgi_aday = unk

    # 18 cm güvenli gövde şişirmesi (dar kapı/koridorları kapatmaz!)
    ker = cv2.getStructuringElement(cv2.MORPH_ELLIPSE, (7, 7))
    sis = cv2.dilate(occ.astype(np.uint8), ker) > 0
    trav = free & (~sis)

    rx = int(round(px / MAP_HC)) + HALF
    rz = int(round(pz / MAP_HC)) + HALF
    if not (0 <= rx < MAP_N and 0 <= rz < MAP_N):
        return None
    y0_b, y1_b = max(0, rz - 4), min(MAP_N, rz + 5)
    x0_b, x1_b = max(0, rx - 4), min(MAP_N, rx + 5)
    trav_bfs = trav.copy()
    trav_bfs[y0_b:y1_b, x0_b:x1_b] |= (~occ[y0_b:y1_b, x0_b:x1_b])

    dist_g = np.full((MAP_N, MAP_N), -1, np.int32)
    par_z = np.full((MAP_N, MAP_N), -1, np.int16)
    par_x = np.full((MAP_N, MAP_N), -1, np.int16)
    q = deque([(rz, rx)])
    dist_g[rz, rx] = 0
    while q:
        cy, cx = q.popleft()
        cd = dist_g[cy, cx] + 1
        if cd > 110:
            continue
        for dy, dx in ((-1, 0), (1, 0), (0, -1), (0, 1)):
            ny, nx = cy + dy, cx + dx
            if 0 <= ny < MAP_N and 0 <= nx < MAP_N and dist_g[ny, nx] == -1 and trav_bfs[ny, nx]:
                dist_g[ny, nx] = cd
                par_z[ny, nx] = cy
                par_x[ny, nx] = cx
                q.append((ny, nx))

    def yol_cikar(tz, tx):
        pts = []
        cy, cx = int(tz), int(tx)
        say = 0
        while (cy >= 0 and cx >= 0) and say < 200:
            pts.append((round((cx - HALF) * MAP_HC, 2), round((cy - HALF) * MAP_HC, 2)))
            if cy == rz and cx == rx:
                break
            py_, px_ = int(par_z[cy, cx]), int(par_x[cy, cx])
            cy, cx = py_, px_
            say += 1
        pts.reverse()
        return pts

    def hedef_paketi(tz, tx):
        rota = yol_cikar(tz, tx)
        if len(rota) < 2:
            return None
        wp = rota[-1]
        for wx, wz in rota:
            if math.hypot(wx - px, wz - pz) >= 0.65:
                wp = (wx, wz)
                break
        fx, fz = rota[-1]
        yol_m = round(len(rota) * MAP_HC, 2)
        ang = math.degrees(math.atan2(wp[0] - px, wp[1] - pz))
        return {
            "x": fx, "z": fz,
            "wp_x": wp[0], "wp_z": wp[1],
            "dist": yol_m,
            "yon": round(float(aci_fark_deg(ang, yaw_deg)), 1),
            "rota": rota[::2] + ([rota[-1]] if len(rota) % 2 == 0 else []),
        }

    adj = np.zeros_like(trav)
    adj[1:, :] |= bilgi_aday[:-1, :]
    adj[:-1, :] |= bilgi_aday[1:, :]
    adj[:, 1:] |= bilgi_aday[:, :-1]
    adj[:, :-1] |= bilgi_aday[:, 1:]
    fmask = trav & adj & (dist_g >= 8)  # en az 40 cm uzakta açılmamış sınırlar

    # Histerezis: aktif kilitli hedef hâlâ ulaşılabilir, henüz yakınına gidilmemiş ve bilinmeyen alan taşıyorsa koru!
    yasak = yasak_hedefler or []
    iz_ornek = (iz or [])[::3]
    if mevcut_hedef is not None:
        mx, mz_ = mevcut_hedef
        if (math.hypot(mx - px, mz_ - pz) > 0.55) and (not any(math.hypot(mx - yx, mz_ - yz) < 0.55 for yx, yz in yasak)):
            mgx = int(round(mx / MAP_HC)) + HALF
            mgz = int(round(mz_ / MAP_HC)) + HALF
            if 2 <= mgx < MAP_N - 2 and 2 <= mgz < MAP_N - 2 and dist_g[mgz, mgx] >= 6:
                yeni_al = int(unk[max(0, mgz - 10):mgz + 11, max(0, mgx - 10):mgx + 11].sum())
                if yeni_al >= 28:
                    paket = hedef_paketi(mgz, mgx)
                    if paket is not None:
                        return paket

    ys, xs = np.nonzero(fmask)
    if len(ys) < 4:
        return None
    vis = np.zeros_like(fmask)
    best = None
    best_fallback = None
    for y0, x0 in zip(ys, xs):
        if vis[y0, x0]:
            continue
        cq = deque([(int(y0), int(x0))])
        vis[y0, x0] = True
        cl = []
        while cq:
            cy, cx = cq.popleft()
            cl.append((cy, cx))
            for dy, dx in DIRS8:
                ny, nx = cy + dy, cx + dx
                if 0 <= ny < MAP_N and 0 <= nx < MAP_N and fmask[ny, nx] and not vis[ny, nx]:
                    vis[ny, nx] = True
                    cq.append((ny, nx))
        if len(cl) < 5:
            continue
        arr = np.array(cl, np.float32)
        mz_c, mx_c = arr.mean(axis=0)
        en_yak_i = int(np.argmin((arr[:, 0] - mz_c) ** 2 + (arr[:, 1] - mx_c) ** 2))
        tz, tx = int(cl[en_yak_i][0]), int(cl[en_yak_i][1])
        fx, fz = (tx - HALF) * MAP_HC, (tz - HALF) * MAP_HC
        if any(math.hypot(fx - yx, fz - yz) < 0.70 for yx, yz in yasak):
            continue
        # 1m x 1m çevresinde gerçek açılmamış (bilinmeyen) alan miktarını ölç!
        yeni_alan = int(unk[max(0, tz - 10):tz + 11, max(0, tx - 10):tx + 11].sum())
        if yeni_alan < 25:
            continue
        yol_m = float(dist_g[tz, tx]) * MAP_HC
        min_iz = min((math.hypot(fx - ix_, fz - iz_) for ix_, iz_ in iz_ornek), default=3.0)
        ang = math.degrees(math.atan2(fx - px, fz - pz))
        # Gezilen yerlerden uzak, geniş açılmamış bölgeleri güçlü biçimde öne çıkar!
        score = (yeni_alan ** 1.05) * (0.25 + min(min_iz, 3.0)) / ((yol_m ** 0.45) + 0.30 * math.radians(abs(aci_fark_deg(ang, yaw_deg))) + 0.5)
        if min_iz >= 0.85:
            if best is None or score > best[0]:
                best = (score, tz, tx)
        else:
            if best_fallback is None or score > best_fallback[0]:
                best_fallback = (score, tz, tx)
    sec = best if best is not None else best_fallback
    if sec is None:
        return None
    return hedef_paketi(sec[1], sec[2])


def bev_ceviri(bev_a, bev_b, mask_a, dyaw_deg):
    pts = cv2.goodFeaturesToTrack(bev_a, 280, 0.008, 5, mask=mask_a)
    if pts is None or len(pts) < 12:
        return None
    q, st, err = cv2.calcOpticalFlowPyrLK(bev_a, bev_b, pts, None, winSize=(21, 21), maxLevel=3)
    ok = (st.ravel() == 1) & (err.ravel() < 18.0)
    if ok.sum() < 10:
        return None
    p_back, st_b, _ = cv2.calcOpticalFlowPyrLK(bev_b, bev_a, q[ok], None, winSize=(21, 21), maxLevel=3)
    fb_err = np.linalg.norm(pts[ok].reshape(-1, 2) - p_back.reshape(-1, 2), axis=1)
    good = (st_b.ravel() == 1) & (fb_err < 1.0)
    if good.sum() < 10:
        return None
    p0 = pts[ok][good].reshape(-1, 2)
    p1 = q[ok][good].reshape(-1, 2)
    c_xy = np.array([BEV_N * 0.5 - 0.5, BEV_N * 0.5 - 0.5], dtype=np.float32)
    u0, v0 = p0[:, 0] - c_xy[0], p0[:, 1] - c_xy[1]
    th = math.radians(dyaw_deg)
    ct, st_ = math.cos(th), math.sin(th)
    du = (p1[:, 0] - c_xy[0]) - (u0 * ct + v0 * st_)
    dv = (p1[:, 1] - c_xy[1]) - (-u0 * st_ + v0 * ct)
    if abs(dyaw_deg) > 1.5:
        non_body = np.hypot(p1[:, 0] - p0[:, 0], p1[:, 1] - p0[:, 1]) > 0.6
        if non_body.sum() >= 10:
            du, dv = du[non_body], dv[non_body]
    med_u, med_v = float(np.median(du)), float(np.median(dv))
    inl = np.hypot(du - med_u, dv - med_v) < 1.8
    if inl.sum() < 8:
        return None
    return -float(np.median(du[inl])) / PX_M, float(np.median(dv[inl])) / PX_M, int(inl.sum()), p0, p1


class UdpSurucu:
    """Jetson UDP 8081 üzerinden düşük gecikmeli sürüş + otonom haritalama yöneticisi."""

    def __init__(self, motor_ref):
        self.motor = motor_ref
        self.kilit = threading.Lock()
        self.soket = socket.socket(socket.AF_INET, socket.SOCK_DGRAM)
        self.hedef = (ROBOT_HOST, ROBOT_UDP_PORT)
        self.seq = 0
        self.t0 = time.monotonic()

        self.manuel_sol = 0
        self.manuel_sag = 0
        self.son_manuel_t = 0.0
        self.otonom = False
        self.otonom_durum = "kapali"
        self._mod = "sur"            # "sur" | "don" | "geri"
        self._geri_neden = ""        # "engel" | "takilma"
        self._don_yon = 0            # ±180° hedef kilidi: sağ-sol çırpınmayı engeller
        self._don_hedef_yaw = None   # özel kaçış yönü (None ise aktif frontier'a döner)
        self._faz_x0 = 0.0           # Kameradan ölçülen görsel başlangıç konumu (sıfır zamanlayıcı!)
        self._faz_z0 = 0.0
        self._son_vfh_yon = 0.0      # VFH+ yumuşaklık hafızası
        self._son_log_durum = ""
        self._kalibre_aktif = False  # 1-tık 6-adımlı saf-dönüş gövde maskesi kalibrasyonu
        self._kalibre_t0 = 0.0
        self._son_komut_aktif = False
        self._son_gonder_aktif = False
        self._son_kalp_t = 0.0
        self._ws_soket = None
        self._ws_kilit = threading.Lock()

        threading.Thread(target=self._ws_yonetici, daemon=True).start()
        threading.Thread(target=self._dongu, daemon=True).start()

    def manuel_ayarla(self, sol, sag):
        sol = max(-255, min(255, int(sol)))
        sag = max(-255, min(255, int(sag)))
        with self.kilit:
            # Kullanıcı herhangi bir manuel komut verirse otonom anında kapanır!
            if sol != 0 or sag != 0:
                self.otonom = False
                self._kalibre_aktif = False
                self.otonom_durum = "manuel_devraldi"
            self.manuel_sol = sol
            self.manuel_sag = sag
            self.son_manuel_t = time.monotonic()

    def acil_dur(self):
        with self.kilit:
            self.otonom = False
            self._kalibre_aktif = False
            self.otonom_durum = "durdu"
            self.manuel_sol = 0
            self.manuel_sag = 0
            self.son_manuel_t = time.monotonic()
        self._udp_yolla(0, 0)

    def maske_kalibre_baslat(self):
        """6 adımlı sakin saf-dönüşle (~4 sn) şasi+anten maskesini öğrenip diske kilitler (Space anında durdurur)."""
        with self.kilit:
            self.otonom = False
            self.manuel_sol = self.manuel_sag = 0
            self.motor.din_mask.sifirla(disk_sil=True)
            self._kalibre_aktif = True
            self._kalibre_t0 = time.monotonic()
            self.otonom_durum = "maske_kalibre (0/5)"

    def otonom_ayarla(self, acik):
        with self.kilit:
            self.otonom = bool(acik)
            self.manuel_sol = self.manuel_sag = 0
            if self.otonom:
                self.otonom_durum = "basliyor"
                self._mod = "sur"
                self._don_yon = 0
                self._don_hedef_yaw = None
                self._son_vfh_yon = 0.0
                self.motor.stall_sayac = 0
                self.motor.hedef_durgun_kare = 0
            else:
                self.otonom_durum = "kapali"
                self._mod = "sur"
                self._don_yon = 0
                self._don_hedef_yaw = None
        if not acik:
            self._udp_yolla(0, 0)

    def _ws_yonetici(self):
        """TCP WebSocket (/kontrol, port 8080): EDUROAM alt ağlar arası UDP 8081'i kesse bile motorlar kusursuz çalışır!"""
        while True:
            s = None
            try:
                s = socket.create_connection((ROBOT_HOST, ROBOT_PORT), timeout=4.0)
                s.setsockopt(socket.IPPROTO_TCP, socket.TCP_NODELAY, 1)
                key = base64.b64encode(os.urandom(16)).decode()
                req = (
                    f"GET /kontrol HTTP/1.1\r\n"
                    f"Host: {ROBOT_HOST}:{ROBOT_PORT}\r\n"
                    f"Upgrade: websocket\r\n"
                    f"Connection: Upgrade\r\n"
                    f"Sec-WebSocket-Key: {key}\r\n"
                    f"Sec-WebSocket-Version: 13\r\n\r\n"
                ).encode()
                s.sendall(req)
                resp = b""
                while b"\r\n\r\n" not in resp and len(resp) < 4096:
                    ch = s.recv(512)
                    if not ch:
                        raise OSError("ws handshake kapandi")
                    resp += ch
                if b"101 " not in resp.split(b"\r\n", 1)[0]:
                    raise OSError("ws 101 yok")
                s.settimeout(5.0)
                with self._ws_kilit:
                    self._ws_soket = s
                print(f"Motor kontrol WebSocket bağlı: ws://{ROBOT_HOST}:{ROBOT_PORT}/kontrol", flush=True)
                # Geri vites bip sesini varsayılan olarak sessize al
                self._ws_metin_yolla(json.dumps({"t": "geri_bip", "acik": False}))
                # Sunucunun 10 Hz durum mesajlarını boşalt (TCP tamponu dolmasın)
                while True:
                    try:
                        buf = s.recv(4096)
                        if not buf:
                            break
                    except socket.timeout:
                        continue
            except Exception:
                pass
            finally:
                with self._ws_kilit:
                    if self._ws_soket is s:
                        self._ws_soket = None
                if s is not None:
                    try:
                        s.close()
                    except OSError:
                        pass
            time.sleep(1.5)

    def _ws_metin_yolla(self, metin):
        veri = metin.encode("utf-8")
        maske = os.urandom(4)
        n = len(veri)
        if n < 126:
            bas = struct.pack("!BB", 0x81, 0x80 | n)
        elif n < 65536:
            bas = struct.pack("!BBH", 0x81, 0x80 | 126, n)
        else:
            bas = struct.pack("!BBQ", 0x81, 0x80 | 127, n)
        govde = bytes(b ^ maske[i & 3] for i, b in enumerate(veri))
        cerceve = bas + maske + govde
        with self._ws_kilit:
            s = self._ws_soket
            if s is None:
                return False
            try:
                s.sendall(cerceve)
                return True
            except OSError:
                self._ws_soket = None
                return False

    def _udp_yolla(self, sol, sag):
        self.seq += 1
        z_ms = round((time.monotonic() - self.t0) * 1000.0, 1)
        # Öncelik: TCP WebSocket /kontrol (EDUROAM alt ağlar arası %100 çalışır); yedek: UDP 8081
        if self._ws_metin_yolla(json.dumps({"t": "surus", "sol": int(sol), "sag": int(sag), "z": z_ms})):
            return
        pkt = json.dumps({"t": "d", "n": self.seq, "z": z_ms, "sol": int(sol), "sag": int(sag)}).encode()
        try:
            self.soket.sendto(pkt, self.hedef)
        except OSError:
            pass

    def _en_acik_yon(self, radar_360, tercih_rel=0.0):
        """360° radarı 12 sektöre (30°) bölüp engel dışı en açık yönü seçer (frontier yönünü hafifçe tercih eder)."""
        sektor = {k: [] for k in range(-180, 180, 30)}
        for rel_deg, dist in (radar_360 or []):
            r = ((float(rel_deg) + 180.0) % 360.0) - 180.0
            k = int(math.floor(r / 30.0) * 30)
            k = max(-180, min(150, k))
            sektor[k].append(float(dist))
        en_iyi = (-1e9, 90.0)
        for k, vals in sektor.items():
            merkez = float(k + 15)
            d_min = float(np.percentile(vals, 25)) if len(vals) >= 2 else 1.1
            # Ön dar engel (±35°) hariç en açık ve hedefe yakın yönü seç
            puan = d_min - (0.65 if abs(merkez) < 35.0 else 0.0) - 0.0025 * abs(aci_fark_deg(merkez, tercih_rel))
            if puan > en_iyi[0]:
                en_iyi = (puan, merkez)
        return en_iyi[1]

    def _vfh_sec(self, radar_360, hedef_rel_deg):
        """Ön yarımküre (-75°..+75°) 72-sektör VFH+: tek piksel gürültüsüne dayanıklı 2. en küçük mesafeyle açık vadi seçer."""
        if not radar_360:
            return max(-75.0, min(75.0, float(hedef_rel_deg)))
        N = 72
        h = np.full(N, 2.2, dtype=np.float32)
        for rel_deg, dist in radar_360:
            idx = int(round(((float(rel_deg) + 180.0) % 360.0) / 5.0)) % N
            if dist < h[idx]:
                h[idx] = float(dist)
        # ±2 sektör (±10°) pencerede 2. en küçük değer: tek gürültülü ışın 45° koridoru öldürmez!
        h_guv = np.empty(N, dtype=np.float32)
        for i in range(N):
            penc = sorted(float(h[(i + k) % N]) for k in range(-2, 3))
            h_guv[i] = penc[1]
        for esik in (0.72, 0.58, 0.48):
            adaylar = []
            for i in range(N):
                aci = (i * 5.0) - 180.0
                if abs(aci) > 75.0:
                    continue
                if h_guv[i] >= esik:
                    ic_guv = (h_guv[(i - 2) % N] >= esik) and (h_guv[(i + 2) % N] >= esik)
                    maliyet = (4.0 * abs(aci_fark_deg(aci, hedef_rel_deg))
                               + 0.9 * abs(aci)
                               + 1.4 * abs(aci_fark_deg(aci, self._son_vfh_yon))
                               - (14.0 if ic_guv else 0.0)
                               - 8.0 * min(float(h_guv[i]), 1.8))
                    adaylar.append((maliyet, aci))
            if adaylar:
                adaylar.sort(key=lambda x: x[0])
                sec = adaylar[0][1]
                self._son_vfh_yon = sec
                return sec
        return None

    def _arka_aciklik(self, radar_360):
        """360° radardan arka ±35° güvenlik mesafesini ölçer (geri çıkma öncesi kontrol)."""
        vals = [float(d) for r, d in (radar_360 or []) if abs(aci_fark_deg(float(r), 180.0)) <= 35.0]
        return float(np.percentile(vals, 25)) if len(vals) >= 2 else 0.0

    def _oransal_don(self, err_deg, son_dy_deg=0.0):
        """Kamera gecikmesine uyumlu, aşmasız (overshoot'suz) ve bulanıklıksız pürüzsüz dönüş."""
        sgn = self._don_yon if (self._don_yon != 0 and abs(err_deg) > 85.0) else (1 if err_deg > 0 else -1)
        a = abs(err_deg)
        # Öngörülü görsel frenleme: zaten hedefe doğru hızla dönüyorsa hedefi geçmeden yumuşakça dur!
        if (err_deg * son_dy_deg > 0.0) and (a < 14.0 + 0.70 * abs(son_dy_deg)):
            return 0, 0
        pwm = 108 if a > 55.0 else (98 if a > 28.0 else 88)
        # XFeat kilidini ve kamera netliğini korumak için çok hızlı dönüşte hızı yumuşat
        if abs(son_dy_deg) > 13.0:
            pwm = min(pwm, 90)
        return pwm * sgn, -pwm * sgn

    def _geri_baslat(self, m, neden, tercih_rel=0.0):
        """Yalnız gerçek ön tampon engeli (<38 cm) veya gerçek görsel takılmada kısa geri çekilme + temiz dönüş."""
        self._faz_x0, self._faz_z0 = m.x, m.z
        self._geri_neden = neden
        m.stall_sayac = 0
        rel = self._en_acik_yon(m.son_radar_360, tercih_rel)
        self._don_hedef_yaw = ((m.yaw + rel + 180.0) % 360.0) - 180.0
        self._don_yon = 1 if rel >= 0 else -1
        if self._arka_aciklik(m.son_radar_360) > 0.35:
            self._mod = "geri"
            self.otonom_durum = f"{neden}_geri"
        else:
            self._mod = "don"
            self.otonom_durum = f"{neden}_don ({rel:+.0f}°)"

    def _otonom_hesapla(self):
        m = self.motor
        # Bağlantı/kamera koptuysa güvenlik için otonomu kapat (tekrar bağlanınca habersiz sürmesin!)
        if not m.bagli or (time.time() - m.son_kare_t > 3.0) or (m.robot_durum.get("kamera") == "yok"):
            self.otonom = False
            self.otonom_durum = "baglanti_koptu_durdu"
            return 0, 0

        on_dar = m.son_en_yakin_dar   # ±16° tam ön tampon koridoru
        on_genis = m.son_en_yakin     # ±30° genel ön farkındalık
        son_dy = m.son_dy_deg
        front = m.son_frontier
        oneri = m.son_oneri

        # 0) Yalnız kamera o an gerçekten bulanıksa dur, netleştiği karede devam et (sıfır zamanlayıcı!)
        if m.son_bulanik:
            self.otonom_durum = "netlesiyor"
            return 0, 0

        # 1) Hedef yönü belirle: öncelik her zaman BFS çarpışmasız Frontier rotası!
        hedef_yon = None
        hedef_dist = 0.0
        if front is not None and front.get("yon") is not None:
            hedef_yon = float(front["yon"])
            hedef_dist = float(front.get("dist", 0.0))
        elif oneri is not None and oneri.get("yon") is not None:
            hedef_yon = float(oneri["yon"])
            hedef_dist = float(oneri.get("dist", 0.0))

        # 2) Gerçek görsel takılma (tüm 360° kare durmuş + BEV durmuş + yaw durmuş >= 6 aktif kare)
        if m.stall_sayac >= 6 and self._mod != "geri":
            if m.kilitli_hedef is not None:
                m.yasak_hedefler.append((m.kilitli_hedef[0], m.kilitli_hedef[1], m.ai_kare_no + 180))
                m.kilitli_hedef = None
            self._geri_baslat(m, "takilma", hedef_yon if hedef_yon is not None else 0.0)
            return 0, 0

        # 3) KISA GERİ ÇEKİLME (yalnız on_dar < 38 cm veya gerçek takılma tetikler — asla kör ileri fazı yok!)
        if self._mod == "geri":
            geri_m = math.hypot(m.x - self._faz_x0, m.z - self._faz_z0)
            devam = (geri_m < 0.18) and (self._geri_neden == "takilma" or on_dar < 0.50)
            if devam and m.stall_sayac < 5 and self._arka_aciklik(m.son_radar_360) > 0.30:
                self.otonom_durum = f"geri ({geri_m*100:.0f}/18cm)"
                return -100, -100
            m.stall_sayac = 0
            self._mod = "don"
            return 0, 0

        # Keşfedilecek hedef kalmadıysa temizce bitir
        if hedef_yon is None:
            self.otonom = False
            self.otonom_durum = "tamamlandi"
            return 0, 0

        # 4) YERİNDE DÖNÜŞ MODU (20° histerezis + ±180° yön kilidi — asla geri gitmez, salınım yapmaz!)
        if self._mod == "don":
            if self._don_hedef_yaw is not None:
                err = aci_fark_deg(self._don_hedef_yaw, m.yaw)
            else:
                err = hedef_yon
            if abs(err) < 15.0:
                if on_dar >= 0.50:
                    self._mod = "sur"
                    self._don_yon = 0
                    self._don_hedef_yaw = None
                    self.otonom_durum = f"kesif ({hedef_dist:.1f}m)"
                    return 0, 0
                if on_dar < 0.36:
                    self._geri_baslat(m, "engel", hedef_yon)
                    return 0, 0
                rel = self._en_acik_yon(m.son_radar_360, hedef_yon)
                self._don_hedef_yaw = ((m.yaw + rel + 180.0) % 360.0) - 180.0
                self._don_yon = 1 if rel >= 0 else -1
                err = rel
            if abs(err) < 85.0:
                self._don_yon = 0
            elif self._don_yon == 0:
                self._don_yon = 1 if err >= 0 else -1
            self.otonom_durum = f"donuyor ({err:+.0f}°)"
            return self._oransal_don(err, son_dy)

        # 5) ÖN TAMPON GÜVENLİĞİ (sürüş sırasında)
        # < 38 cm: gerçekten burnunun dibinde engel -> kısa geri çekil
        if on_dar < 0.38:
            self._geri_baslat(m, "engel", hedef_yon)
            return 0, 0
        # 38–48 cm veya hedef > 35° yanda/arkada: GERİ GİTME, doğrudan yerinde hedefe/açığa dön!
        if on_dar < 0.48 or abs(hedef_yon) > 35.0:
            self._mod = "don"
            if on_dar < 0.48 and abs(hedef_yon) <= 35.0:
                rel = self._en_acik_yon(m.son_radar_360, hedef_yon)
                self._don_hedef_yaw = ((m.yaw + rel + 180.0) % 360.0) - 180.0
                self._don_yon = 1 if rel >= 0 else -1
                self.otonom_durum = f"aciga_don ({rel:+.0f}°)"
                return self._oransal_don(rel, son_dy)
            self._don_hedef_yaw = None
            self._don_yon = (1 if hedef_yon >= 0 else -1) if abs(hedef_yon) > 125.0 else 0
            self.otonom_durum = f"hedefe_don ({hedef_yon:+.0f}°)"
            return self._oransal_don(hedef_yon, son_dy)

        # 6) PÜRÜZSÜZ İLERİ SÜRÜŞ + ÖN YARIMKÜRE VFH+ ENGEL KAÇINMA
        vfh_yon = self._vfh_sec(m.son_radar_360, hedef_yon)
        if vfh_yon is None or abs(vfh_yon) > 38.0:
            self._mod = "don"
            rel = vfh_yon if vfh_yon is not None else self._en_acik_yon(m.son_radar_360, hedef_yon)
            self._don_hedef_yaw = ((m.yaw + rel + 180.0) % 360.0) - 180.0
            self._don_yon = 1 if rel >= 0 else -1
            self.otonom_durum = f"engel_don ({rel:+.0f}°)"
            return self._oransal_don(rel, son_dy)

        baz = 114 if (on_dar > 1.20 and on_genis > 0.85) else (100 if on_dar > 0.78 else 90)
        duzelt = int(max(-24, min(24, vfh_yon * 0.85)))
        self.otonom_durum = f"kesif ({hedef_dist:.1f}m, {vfh_yon:+.0f}°)"
        return baz + duzelt, baz - duzelt

    def _kalibre_hesapla(self):
        """1-tık 6-adımlı saf-dönüş gövde/anten maskesi kalibrasyonu (~4 sn)."""
        m = self.motor
        simdi = time.monotonic()
        if m.din_mask.kilitli or (simdi - self._kalibre_t0 > 14.0):
            self._kalibre_aktif = False
            self.otonom_durum = "maske_kilitli" if m.din_mask.kilitli else "maske_zaman_asimi"
            return 0, 0
        # 0.26 sn ~15° saf dönüş darbesi + 0.44 sn net duraksama
        faz = (simdi - self._kalibre_t0) % 0.70
        self.otonom_durum = f"maske_kalibre ({m.din_mask.n_donus}/5)"
        if faz < 0.26:
            return 98, -98
        return 0, 0

    def _dongu(self):
        while True:
            time.sleep(0.05)  # 20 Hz
            simdi = time.monotonic()
            with self.kilit:
                oto = self.otonom
                kal = self._kalibre_aktif
                msol, msag = self.manuel_sol, self.manuel_sag
                taze = (simdi - self.son_manuel_t) < 0.35

            if kal:
                sol, sag = self._kalibre_hesapla()
                self._udp_yolla(sol, sag)
                self._son_komut_aktif = (sol != 0 or sag != 0)
                self._son_gonder_aktif = True
                self._son_kalp_t = simdi
            elif oto:
                sol, sag = self._otonom_hesapla()
                if self.otonom_durum != self._son_log_durum:
                    self._son_log_durum = self.otonom_durum
                    m = self.motor
                    print(f"[OTONOM] {self.otonom_durum} | on_dar={m.son_en_yakin_dar:.2f}m on={m.son_en_yakin:.2f}m yaw={m.yaw:.0f}° cmd=({sol},{sag})", flush=True)
                self._udp_yolla(sol, sag)
                self._son_komut_aktif = (sol != 0 or sag != 0)
                self._son_gonder_aktif = True
                self._son_kalp_t = simdi
            elif taze and (msol != 0 or msag != 0):
                self._udp_yolla(msol, msag)
                self._son_komut_aktif = True
                self._son_gonder_aktif = True
                self._son_kalp_t = simdi
            elif self._son_gonder_aktif:
                self._udp_yolla(0, 0)
                self._son_komut_aktif = False
                self._son_gonder_aktif = False
                self._son_kalp_t = simdi
            elif (simdi - self.motor.son_tarayici_t) < 3.5 and (simdi - self._son_kalp_t) >= 0.25:
                self._udp_yolla(0, 0)
                self._son_komut_aktif = False
                self._son_kalp_t = simdi


class CanliMotor:
    def __init__(self):
        self.kilit = threading.Lock()
        self.durum_json = {}
        self.robot_durum = {}
        self.kayit_durum = {}
        self.goruntuler = {}
        self.mesh_bytes = b""
        self.mesh_ver = 0
        self.mesh_tris = []
        self.mesh_poses = []
        self.bagli = False
        self.son_kare_t = 0.0
        self.son_tarayici_t = 0.0
        self.son_rs_istek_t = 0.0
        self.rs_jpeg = b""
        self._son_ham_jpeg = None
        self._son_ham_no = 0
        self._son_ham_motor = (0, 0)
        self._kare_kosul = threading.Condition()

        self.son_en_yakin = 2.5
        self.son_en_yakin_dar = 2.5
        self.son_sol_acik = 2.0
        self.son_sag_acik = 2.0
        self.son_dy_deg = 0.0
        self.son_frontier = None
        self.son_oneri = None
        self.son_radar_360 = []
        self.son_bulanik = False
        self.son_kare_no = 0
        self.ai_kare_no = 0
        self.stall_sayac = 0
        self.hedef_min_dist = 999.0
        self.hedef_durgun_kare = 0
        self.drift_yol = 0.0
        self.drift_aci = 0.0

        print(f"Modeller yükleniyor ({DEVICE})...", flush=True)
        self.d_model = AutoModelForDepthEstimation.from_pretrained("depth-anything/Depth-Anything-V2-Small-hf").to(DEVICE).eval()
        self.im_mean = torch.tensor([0.485, 0.456, 0.406], device=DEVICE).view(1, 3, 1, 1)
        self.im_std = torch.tensor([0.229, 0.224, 0.225], device=DEVICE).view(1, 3, 1, 1)
        self.xf_model = torch.hub.load("verlab/accelerated_features", "XFeat", pretrained=True, top_k=240, trust_repo=True, verbose=False)
        self.xf_model.dev = torch.device(DEVICE)
        self.xf_model.net = self.xf_model.net.to(DEVICE).eval()
        print("Modeller hazır!", flush=True)

        self.h_kam = 0.180
        self.h_kalibre_ornek = deque(maxlen=15)
        self.bev_m1, self.bev_m2, self.halka_base, self.l_vi, self.l_u, self.l_v = bev_lut_kur(self.h_kam)
        self.din_mask = SafDonusGovdeMaskesi()
        self.harita_sifirla()
        self.surucu = UdpSurucu(self)

        threading.Thread(target=self._durum_poller, daemon=True).start()
        threading.Thread(target=self._mjpeg_okuyucu, daemon=True).start()
        threading.Thread(target=self._isleme_dongusu, daemon=True).start()
        threading.Thread(target=self._realsense_poller, daemon=True).start()

    def harita_sifirla(self):
        with self.kilit:
            self.x, self.z, self.yaw = 0.0, 0.0, 0.0
            self.iz = []
            self.grid_A = np.zeros((MAP_N, MAP_N), np.float32)
            self.grid_B = np.zeros((MAP_N, MAP_N), np.float32)
            self.din_mask.sifirla(disk_sil=False)
            self.bev_statik = np.zeros((BEV_N, BEV_N), np.float32)
            self.n_har = 0
            self.bev_kilitli = False
            self.stall_sayac = 0
            self.drift_yol = 0.0
            self.drift_aci = 0.0
            self.prev_feat = None
            self.prev_bev = None
            self.ev_map = {}
            self.ar_aday = {}
            self.hafiza = []
            self.kilitli_hedef = None
            self.hedef_min_dist = 999.0
            self.hedef_durgun_kare = 0
            self.yasak_hedefler = []
            self.mesh_tris = []
            self.mesh_poses = []
            self.mesh_bytes = b""
            self.mesh_ver += 1

    def _realsense_poller(self):
        """Yalnız RealSense D435 sekmesi açıkken Jetson :8082'den anlık RGB + gerçek mm derinlik çeker (%0 boşta yük)."""
        while True:
            if (time.monotonic() - self.son_rs_istek_t) > 4.0:
                time.sleep(0.30)
                continue
            try:
                raw = None
                for url in ("http://127.0.0.1:8082/api/rs/paket", f"http://{ROBOT_HOST}:8082/api/rs/paket"):
                    try:
                        with urllib.request.urlopen(url, timeout=3.0) as r:
                            raw = r.read().decode("utf-8")
                            break
                    except Exception:
                        continue
                if raw is None:
                    raw = subprocess.check_output(
                        ["ssh", "-o", "ConnectTimeout=4", "jetson",
                         "python3 -c 'import urllib.request; print(urllib.request.urlopen(\"http://127.0.0.1:8082/api/rs/paket\", timeout=6).read().decode())'"],
                        stderr=subprocess.DEVNULL, timeout=10.0
                    ).decode("utf-8")
                d = json.loads(raw)
                dep_mm = cv2.imdecode(np.frombuffer(base64.b64decode(d["depth_png_b64"]), np.uint8), cv2.IMREAD_UNCHANGED)
                rgb = cv2.imdecode(np.frombuffer(base64.b64decode(d["rgb_jpg_b64"]), np.uint8), cv2.IMREAD_COLOR) if d.get("rgb_jpg_b64") else None
                if dep_mm is not None:
                    # D435 robotta 180° ters montajlı — otomatik dikleştir!
                    dep_mm = cv2.rotate(dep_mm, cv2.ROTATE_180)
                    h, w = dep_mm.shape
                    p_mid = dep_mm[h // 2 - 12:h // 2 + 12, w // 2 - 12:w // 2 + 12]
                    vm = p_mid[(p_mid > 180) & (p_mid < 6000)]
                    merkez_str = f"{float(np.median(vm))/1000.0:.2f} m" if len(vm) >= 5 else "--"
                    z_m = np.where(dep_mm > 150, dep_mm.astype(np.float32) / 1000.0, 4.5)
                    inv = np.clip((1.0 / np.clip(z_m, 0.25, 4.5) - 1.0 / 4.5) / (1.0 / 0.25 - 1.0 / 4.5), 0.0, 1.0)
                    dcol = cv2.applyColorMap((np.power(inv, 0.55) * 255.0).astype(np.uint8), cv2.COLORMAP_INFERNO)
                    dcol[dep_mm <= 150] = (18, 22, 28)
                    dcol = cv2.resize(dcol, (320, 240))
                    cv2.drawMarker(dcol, (160, 120), (80, 255, 160), cv2.MARKER_CROSS, 16, 1)
                    if rgb is not None:
                        rgb_s = cv2.resize(cv2.rotate(rgb, cv2.ROTATE_180), (320, 240))
                    else:
                        rgb_s = np.zeros((240, 320, 3), np.uint8)
                    for im, lbl in ((rgb_s, "RealSense D435 RGB"), (dcol, f"Gercek mm | Merkez: {merkez_str}")):
                        cv2.rectangle(im, (6, 6), (255, 26), (10, 14, 20), -1)
                        cv2.putText(im, lbl, (10, 21), cv2.FONT_HERSHEY_SIMPLEX, 0.46, (255, 225, 100), 1, cv2.LINE_AA)
                    bir = np.hstack([rgb_s, dcol])
                    ok, enc = cv2.imencode(".jpg", bir, [int(cv2.IMWRITE_JPEG_QUALITY), 82])
                    if ok:
                        with self.kilit:
                            self.rs_jpeg = enc.tobytes()
            except Exception:
                pass
            time.sleep(0.15)

    def _durum_poller(self):
        say = 0
        while True:
            try:
                with urllib.request.urlopen(f"{ROBOT_URL}/api/durum", timeout=1.2) as r:
                    rd = json.loads(r.read().decode())
                with self.kilit:
                    self.robot_durum = rd
                if say % 8 == 0:
                    with urllib.request.urlopen(f"{ROBOT_URL}/api/kayit/durum", timeout=1.2) as r:
                        kd = json.loads(r.read().decode())
                    with self.kilit:
                        self.kayit_durum = kd
                say += 1
            except Exception:
                pass
            # Otonom veya hareketliyken 70 ms (bulanıklık bayrağı bayatlamasın!), durgunken 280 ms
            time.sleep(0.07 if (self.surucu.otonom or self.surucu._son_komut_aktif) else 0.28)

    def _mjpeg_okuyucu(self):
        while True:
            try:
                if self.robot_durum.get("kamera") == "yok":
                    self.bagli = False
                    time.sleep(1.5)
                    continue
                req = urllib.request.Request(f"{ROBOT_URL}/goruntu.mjpg?fps=15")
                with urllib.request.urlopen(req, timeout=6.0) as resp:
                    buf = b""
                    while True:
                        chunk = resp.read(32768)
                        if not chunk:
                            break
                        buf += chunk
                        while True:
                            s = buf.find(b"\xff\xd8")
                            if s == -1:
                                if len(buf) > 100000:
                                    buf = b""
                                break
                            e = buf.find(b"\xff\xd9", s + 2)
                            if e == -1:
                                break
                            jpg = buf[s:e + 2]
                            hdr = buf[:s].decode("latin1", "ignore")
                            buf = buf[e + 2:]
                            kno, mot = 0, (0, 0)
                            for line in hdr.splitlines():
                                if line.startswith("X-Kare:"):
                                    try:
                                        kno = int(line.split(":")[1].strip())
                                    except ValueError:
                                        pass
                                elif line.startswith("X-Motor:"):
                                    try:
                                        a, b_ = line.split(":")[1].strip().split(",")
                                        mot = (int(a), int(b_))
                                    except ValueError:
                                        pass
                            self.bagli = True
                            self.son_kare_t = time.time()
                            with self._kare_kosul:
                                self._son_ham_jpeg = jpg
                                self._son_ham_no = kno
                                self._son_ham_motor = mot
                                self._kare_kosul.notify()
            except Exception:
                self.bagli = False
                time.sleep(1.5)

    @torch.no_grad()
    def _dav2_ve_gem(self, pens):
        arr = np.stack([cv2.cvtColor(cv2.resize(im, (252, 252), interpolation=cv2.INTER_AREA), cv2.COLOR_BGR2RGB) for im in pens], axis=0)
        x = (torch.from_numpy(arr).to(DEVICE, dtype=torch.float32).permute(0, 3, 1, 2) / 255.0 - self.im_mean) / self.im_std
        out = self.d_model(pixel_values=x, output_hidden_states=True)
        dep = F.interpolate(out.predicted_depth.unsqueeze(1), size=(CH, CW), mode="bicubic", align_corners=False).squeeze(1)
        hs = out.hidden_states[-1][:, 1:, :]
        gf = F.normalize((F.relu(hs).pow(3).mean(dim=1) + 1e-6).pow(1.0 / 3.0), dim=-1)
        g360 = F.normalize(gf.mean(dim=0), dim=-1)
        return dep.cpu().numpy().astype(np.float32), g360.cpu().numpy().astype(np.float32)

    @torch.no_grad()
    def _xfeat(self, pens, maskeler):
        arr = np.stack([cv2.cvtColor(im, cv2.COLOR_BGR2RGB) for im in pens], axis=0)
        t = torch.from_numpy(arr).to(DEVICE, dtype=torch.float32).permute(0, 3, 1, 2) / 255.0
        outs = self.xf_model.detectAndCompute(t, top_k=220)
        rays, descs, kps_vis = [], [], []
        for vi, (yv, o) in enumerate(zip(VIEWS, outs)):
            xy = o["keypoints"].cpu().numpy()
            desc = o["descriptors"].cpu().numpy().astype(np.float32)
            kam = KAMS[yv]
            gm = maskeler[vi]
            pts_f = []
            for ki in range(len(xy)):
                u, v = float(xy[ki, 0]), float(xy[ki, 1])
                ui, vpx = int(round(u)), int(round(v))
                if not (2 <= ui < CW - 2 and 2 <= vpx < CH - 2) or gm[vpx, ui]:
                    continue
                a = (u + 0.5 - kam.cx) / kam.f
                b = (v + 0.5 - kam.cy) / kam.f
                ray = kam.R @ np.array([a, b, 1.0], np.float64)
                ray /= np.linalg.norm(ray)
                if math.degrees(math.asin(max(-1.0, min(1.0, float(ray[1]))))) < -8.0:
                    continue
                rays.append(ray.astype(np.float32))
                descs.append(desc[ki])
                pts_f.append((ui, vpx))
            kps_vis.append(pts_f)
        if not rays:
            return {"rays": np.zeros((0, 3), np.float32), "desc": np.zeros((0, 64), np.float32), "kps": kps_vis}
        return {"rays": np.array(rays, np.float32), "desc": np.array(descs, np.float32), "kps": kps_vis}

    def _mesh_ekle(self, Z_views, pens, maskeler, x, z, yaw_deg):
        c_y, s_y = math.cos(math.radians(yaw_deg)), math.sin(math.radians(yaw_deg))
        step = 6
        vs = np.arange(10, CH - 18, step)
        us = np.arange(6, CW - 6, step)
        verts = []
        for vi, yv in enumerate(VIEWS):
            Zv = Z_views[vi][np.ix_(vs, us)]
            gm = maskeler[vi][np.ix_(vs, us)]
            isin = ISIN_V[yv][np.ix_(vs, us)]
            rgb = pens[vi][np.ix_(vs, us)][..., ::-1].astype(np.float32) / 255.0
            pr = Zv[..., None] * isin
            wx = x + pr[..., 0] * c_y + pr[..., 2] * s_y
            wy = self.h_kam + pr[..., 1]
            wz = z - pr[..., 0] * s_y + pr[..., 2] * c_y
            ok = (~gm) & (Zv >= 0.35) & (Zv <= 2.9) & (wy >= -0.05) & (wy <= 1.45)
            ok_q = ok[:-1, :-1] & ok[:-1, 1:] & ok[1:, :-1] & ok[1:, 1:]
            z00, z01, z10, z11 = Zv[:-1, :-1], Zv[:-1, 1:], Zv[1:, :-1], Zv[1:, 1:]
            z_rng = np.maximum(np.maximum(z00, z01), np.maximum(z10, z11)) - np.minimum(np.minimum(z00, z01), np.minimum(z10, z11))
            ok_q &= (z_rng < 0.35)
            qy, qx = np.nonzero(ok_q)
            if len(qy) == 0:
                continue

            def _v(dy, dx):
                iy, ix = qy + dy, qx + dx
                return np.stack([wx[iy, ix], wy[iy, ix], wz[iy, ix], rgb[iy, ix, 0], rgb[iy, ix, 1], rgb[iy, ix, 2]], axis=-1)

            v00, v01, v10, v11 = _v(0, 0), _v(0, 1), _v(1, 0), _v(1, 1)
            verts.append(np.stack([v00, v10, v01, v01, v10, v11], axis=1).reshape(-1, 6).astype(np.float32))
        if verts:
            self.mesh_tris.append(np.vstack(verts))
            if len(self.mesh_tris) > 16:
                self.mesh_tris = self.mesh_tris[-16:]
            self.mesh_poses.append((x, z, yaw_deg))
            arr = np.vstack(self.mesh_tris).astype(np.float32)
            with self.kilit:
                self.mesh_bytes = arr.tobytes()
                self.mesh_ver += 1

    def _oneri_hesapla(self, front, radar_360, en_yakin, sol_acik, sag_acik):
        """Ekranda 'şuraya sür' önerisi: yakın engel varsa kaçış, yoksa Frontier veya uzak netleşmemiş açık yön!"""
        if en_yakin < 0.55:
            yon_k = 65.0 if sag_acik >= sol_acik else -65.0
            return {"tur": "engel", "yon": yon_k, "dist": round(en_yakin, 2),
                    "metin": f"⛔ YAKIN ENGEL ({en_yakin:.2f}m) — {'SAĞA' if yon_k > 0 else 'SOLA'} DÖN"}
        if front is not None:
            y = float(front["yon"])
            if abs(y) <= 18:
                ok = "↑ DÜZ İLERİ SÜR"
            elif y > 0:
                ok = f"↗ SAĞA DÖN (+{y:.0f}°)"
            else:
                ok = f"↖ SOLA DÖN ({y:.0f}°)"
            return {"tur": "frontier", "yon": y, "dist": front["dist"], "x": front["x"], "z": front["z"],
                    "metin": f"{ok} · {front['dist']:.1f}m keşfedilmemiş alan"}
        # Harita başında henüz frontier yoksa: 360° radarda en uzak/açık koridora (DAv2'nin uzağı net göremediği yere!) yönlendir
        if radar_360:
            en_uzak = max(radar_360, key=lambda r: r[1])
            y, d = float(en_uzak[0]), float(en_uzak[1])
            if d >= 1.6:
                ok = "↑ İLERİ SÜR" if abs(y) <= 20 else (f"↗ SAĞA ({y:+.0f}°)" if y > 0 else f"↖ SOLA ({y:+.0f}°)")
                return {"tur": "uzak", "yon": y, "dist": round(d, 2),
                        "metin": f"{ok} · {d:.1f}m uzak alan (yaklaş, netleştir)"}
        return None

    def _isleme_dongusu(self):
        fps_say, fps_t, islem_fps = 0, time.time(), 0.0
        kare_say = 0
        son_ai_t = 0.0
        prev_sm = None
        prev_gri = None
        while True:
            # Tarayıcı kapalıysa GPU'yu %0'a çek (Mac ısınmaz!)
            simdi_m = time.monotonic()
            if kare_say >= 1 and (simdi_m - self.son_tarayici_t) > 5.0 and (not self.surucu.otonom) and (not self.surucu._kalibre_aktif):
                time.sleep(0.35)
                continue

            with self._kare_kosul:
                while self._son_ham_jpeg is None:
                    self._kare_kosul.wait(0.5)
                jpg = self._son_ham_jpeg
                kno = self._son_ham_no
                self._son_ham_jpeg = None

            bgr = cv2.imdecode(np.frombuffer(jpg, np.uint8), cv2.IMREAD_COLOR)
            if bgr is None:
                continue
            gri = cv2.cvtColor(bgr, cv2.COLOR_BGR2GRAY)

            # Saf görsel hareket (motor PWM'i KULLANILMAZ!) + Mac GPU serin/smooth hız sınırı
            cur_sm = cv2.resize(gri, (64, 36), interpolation=cv2.INTER_AREA).astype(np.float32)
            vis_sad = float(np.mean(np.abs(cur_sm - prev_sm))) if prev_sm is not None else 5.0
            vis_har = (vis_sad >= 1.35)
            simdi_m = time.monotonic()
            # Otonom/hareketliyken tam hız (~10-12 FPS, minimum gecikme!); durgunken 1 FPS serin mod
            hedef_aralik = 0.0 if (self.surucu.otonom or self.surucu._kalibre_aktif) else (0.04 if vis_har else 0.90)
            if kare_say >= 1 and hedef_aralik > 0.0 and (simdi_m - son_ai_t) < hedef_aralik:
                time.sleep(0.02)
                continue
            son_ai_t = simdi_m
            prev_sm = cur_sm

            t0 = time.perf_counter()
            pens = [cv2.remap(bgr, KAMS[y]._m1, KAMS[y]._m2, cv2.INTER_LINEAR, borderMode=cv2.BORDER_CONSTANT, borderValue=0) for y in VIEWS]
            cur_bev = cv2.remap(gri, self.bev_m1, self.bev_m2, cv2.INTER_LINEAR, borderMode=cv2.BORDER_CONSTANT, borderValue=0)

            alg = self.robot_durum.get("algilama") or {}
            bulanik = bool(alg.get("bulanik", False))
            self.son_bulanik = bulanik
            durgun_net = (not vis_har) and (not bulanik)
            blur_sebep = alg.get("sebep", "")
            ar_list = alg.get("aruco") or []

            # 1) DAv2 HAM (maskesiz!) + DINOv2-GeM -> Derinlik SONRASI kilitli gövde maskesi + 5x5 Sobel uçan-piksel filtresi!
            dps, gem_vec = self._dav2_ve_gem(pens)
            Z_views, acik_v, engel_v, engel_Av, engel_Bv, ust_v, ucan_v = [], [], [], [], [], [], []
            for vi, yv in enumerate(VIEWS):
                ar_obs = []
                for a in ar_list:
                    if a.get("belirsiz") or a["mesafe"] > 2.0 or a["mesafe"] < 0.25 or a.get("kenar_px", 0) < 22:
                        continue
                    vec = np.array([a["x"], a["y"], a["z"]], np.float64)
                    cp = KAMS[yv].R.T @ vec
                    if cp[2] > 0.25:
                        u = int(round(KAMS[yv].cx + KAMS[yv].f * cp[0] / cp[2]))
                        vpx = int(round(KAMS[yv].cy + KAMS[yv].f * cp[1] / cp[2]))
                        if 8 <= u < CW - 8 and 8 <= vpx < CH - 8:
                            ar_obs.append((float(np.median(dps[vi][vpx - 3:vpx + 4, u - 3:u + 4])), float(cp[2])))
                Zv, av, ev, eAv, eBv, uv, ucv = zemin_kalibre(dps[vi], ISIN_V[yv], self.din_mask.maske[vi], self.h_kam, ar_obs=ar_obs)
                Z_views.append(Zv)
                acik_v.append(av)
                engel_v.append(ev)
                engel_Av.append(eAv)
                engel_Bv.append(eBv)
                ust_v.append(uv)
                ucan_v.append(ucv)

            # 2) XFeat 360° Yaw (saf görsel, motor PWM yok!)
            feat = self._xfeat(pens, self.din_mask.maske)
            dy_deg = 0.0
            eslesme = 0
            if self.prev_feat is not None and len(self.prev_feat["desc"]) >= 10 and len(feat["desc"]) >= 10:
                s_m = self.prev_feat["desc"] @ feat["desc"].T
                i1 = s_m.argmax(axis=1)
                i2 = s_m.argmax(axis=0)
                ok = (i2[i1] == np.arange(len(i1))) & (s_m[np.arange(len(i1)), i1] > 0.80)
                ia = np.nonzero(ok)[0]
                eslesme = len(ia)
                if eslesme >= 10:
                    r0, r1 = self.prev_feat["rays"][ia], feat["rays"][i1[ia]]
                    okl = (np.abs(r0[:, 1]) < 0.75) & (np.abs(r1[:, 1]) < 0.75)
                    if okl.sum() >= 8:
                        d_a = (np.arctan2(r0[okl, 0], r0[okl, 2]) - np.arctan2(r1[okl, 0], r1[okl, 2]) + math.pi) % (2 * math.pi) - math.pi
                        dy_deg = math.degrees(float(np.median(d_a)))
                        if abs(dy_deg) < 60.0 and (vis_har or abs(dy_deg) > 0.85):
                            self.yaw = (self.yaw + dy_deg + 180.0) % 360.0 - 180.0
                            self.drift_aci += abs(dy_deg)
                        elif not vis_har:
                            dy_deg = 0.0

            # 3) BEV + DAv2 Düz-Zemin Maskeli Metrik Çeviri (saf görsel, motor PWM yok!)
            mask_bev = self.halka_base.copy()
            if self.n_har >= 8:
                mask_bev[self.bev_statik > 0.78] = 0
            acik_stack = np.stack(acik_v, axis=0)
            ok_lut = self.l_vi >= 0
            fl = np.zeros((BEV_N, BEV_N), bool)
            fl[ok_lut] = acik_stack[self.l_vi[ok_lut], self.l_v[ok_lut], self.l_u[ok_lut]]
            if (mask_bev & (fl.astype(np.uint8) * 255)).sum() > 1800 * 255:
                mask_bev[~fl] = 0

            bev_inl = 0
            bev_pts = None
            bev_adim = 0.0
            kaynak = "xfeat+bev"
            if self.prev_bev is not None:
                res_b = bev_ceviri(self.prev_bev, cur_bev, mask_bev, dy_deg)
                if res_b is not None:
                    dx_l, dz_l, bev_inl, bp0, bp1 = res_b
                    bev_pts = (bp0, bp1)
                    adim = math.hypot(dx_l, dz_l)
                    if vis_har and 0.006 < adim < 0.42:
                        bev_adim = adim
                        ym = math.radians(self.yaw - 0.5 * dy_deg)
                        self.x += dx_l * math.cos(ym) + dz_l * math.sin(ym)
                        self.z += -dx_l * math.sin(ym) + dz_l * math.cos(ym)
                        self.drift_yol += adim
                        if (not self.bev_kilitli) and (0.025 < adim < 0.30) and (abs(dy_deg) < 3.5):
                            self.n_har += 1
                            al = 1.0 / self.n_har
                            self.bev_statik = (1.0 - al) * self.bev_statik + al * (np.abs(cur_bev.astype(np.float32) - self.prev_bev.astype(np.float32)) < 2.5).astype(np.float32)
                            if self.n_har >= 14:
                                self.bev_kilitli = True

            # Saf dönüş sıfır-akış gövde/anten maskesi oylaması (15 cm duvar bile >=28 px kayarken şasi/anten 0.0 px kalır!)
            if prev_gri is not None and (not bulanik):
                self.din_mask.saf_donus_oyla(prev_gri, gri, dy_deg, eslesme, bev_adim)
            prev_gri = gri

            # Gerçek görsel takılma dedektörü: yalnız 360° görüntü + BEV + açı BİRLİKTE tamamen durmuşsa sayar!
            self.son_kare_no = kno
            self.ai_kare_no += 1
            self.son_dy_deg = float(dy_deg)
            if self.surucu.otonom and self.surucu._son_komut_aktif and (not bulanik):
                if vis_sad < 1.25 and bev_adim < 0.012 and abs(dy_deg) < 1.8:
                    self.stall_sayac += 1
                else:
                    self.stall_sayac = 0
            else:
                self.stall_sayac = 0

            # 4) Ham ArUco otomatik çapa (6 tutarlı teyit + Jetson err<=1.2px)
            gorulen = []
            simdi_ar = time.time()
            for a in ar_list:
                iid = int(a["id"])
                if a.get("belirsiz") or a["mesafe"] > 2.2 or a["mesafe"] < 0.25 or a.get("kenar_px", 0) < 22:
                    continue
                gorulen.append([iid, round(a["mesafe"], 2), round(a["yon"], 1)])
                if a["mesafe"] <= 1.90 and not bulanik:
                    m_rob = Poz2(a["x"], a["z"], a["aci"])
                    w_m = Poz2(self.x, self.z, math.radians(self.yaw)).sonra(m_rob)
                    if iid not in self.ev_map:
                        aday = self.ar_aday.get(iid)
                        if aday and (simdi_ar - aday["t"] < 5.0) and math.hypot(w_m.x - aday["x"], w_m.z - aday["z"]) < 0.22:
                            aday["n"] += 1
                            aday["t"] = simdi_ar
                            aday["xs"].append(w_m.x)
                            aday["zs"].append(w_m.z)
                            aday["as"].append(w_m.aci)
                            if aday["n"] >= 6:
                                self.ev_map[iid] = Poz2(float(np.median(aday["xs"])), float(np.median(aday["zs"])), float(np.median(aday["as"])))
                        else:
                            self.ar_aday[iid] = {"n": 1, "t": simdi_ar, "x": w_m.x, "z": w_m.z, "xs": [w_m.x], "zs": [w_m.z], "as": [w_m.aci]}
                    else:
                        r_ev = self.ev_map[iid].sonra(m_rob.ters())
                        d_err = math.hypot(r_ev.x - self.x, r_ev.z - self.z)
                        y_ev = (math.degrees(r_ev.aci) + 180.0) % 360.0 - 180.0
                        a_err = abs(aci_fark_deg(y_ev, self.yaw))
                        if d_err > 0.02 or a_err > 1.2:
                            w_a = 0.14 if a["mesafe"] <= 1.4 else 0.06
                            self.x = (1.0 - w_a) * self.x + w_a * r_ev.x
                            self.z = (1.0 - w_a) * self.z + w_a * r_ev.z
                            self.yaw = (self.yaw + w_a * aci_fark_deg(y_ev, self.yaw) + 180.0) % 360.0 - 180.0
                        self.drift_yol = 0.0
                        self.drift_aci = 0.0
                        kaynak = f"hibrit(M{iid})"

            self.prev_feat = feat
            self.prev_bev = cur_bev

            # DINOv2-GeM görsel hafıza düğümleri (konumlu: 2D haritada görünür!)
            dino_sim = 0.0
            hafiza_eslesme = -1
            if len(self.hafiza) >= 1:
                adaylar = self.hafiza[:-2] if len(self.hafiza) >= 5 else self.hafiza
                en_iyi = max(adaylar, key=lambda n: float(np.dot(gem_vec, n["gem"])))
                sim_val = float(np.dot(gem_vec, en_iyi["gem"]))
                dino_sim = round(sim_val * 100.0, 1)
                if sim_val >= 0.72:
                    hafiza_eslesme = int(en_iyi["id"])
                if sim_val >= 0.84 and len(self.hafiza) >= 6:
                    self.drift_yol *= 0.4
                    self.drift_aci *= 0.4
            if (not bulanik) and (abs(dy_deg) < 4.5):
                yeni_ekle = (len(self.hafiza) == 0) or all(
                    (math.hypot(self.x - n["x"], self.z - n["z"]) >= 0.35) or
                    (math.hypot(self.x - n["x"], self.z - n["z"]) >= 0.18 and abs(aci_fark_deg(self.yaw, n["yaw"])) >= 45.0)
                    for n in self.hafiza
                )
                if yeni_ekle:
                    self.hafiza.append({
                        "id": len(self.hafiza) + 1,
                        "x": float(self.x),
                        "z": float(self.z),
                        "yaw": float(self.yaw),
                        "gem": gem_vec,
                    })
                    if len(self.hafiza) > 160:
                        self.hafiza = self.hafiza[-160:]

            # 5) 360° Radar (Katman A + B) + CSM + Çift Katmanlı 2B Harita + Saf-Görsel Frontier Planlayıcı
            harita_izin = (not bulanik) and (abs(dy_deg) < 4.0)
            dy_A_hepsi = []
            d_bir_v = []
            sat_on = np.full(64, -1, np.int32)
            radar_360 = []
            radar_A = []
            for vi, yv in enumerate(VIEWS):
                d_bir, sat_v = sutun_mesafeleri(Z_views[vi], acik_v[vi], engel_v[vi])
                d_katA, _ = sutun_mesafeleri(Z_views[vi], acik_v[vi], engel_Av[vi])
                d_bir_v.append(d_bir)
                if vi == 1:
                    sat_on = sat_v
                dy_A_hepsi.append((vi, yv, d_katA))
                kol_y = np.linspace(-45.0, 45.0, len(d_bir))
                for jj in range(0, len(d_bir), 2):
                    db = float(d_bir[jj])
                    if math.isfinite(db) and 0.25 <= db <= 2.4:
                        radar_360.append([round(float(yv + kol_y[jj]), 1), round(db, 2)])
                    da = float(d_katA[jj])
                    if math.isfinite(da) and 0.28 <= da <= 1.55:
                        radar_A.append([round(float(yv + kol_y[jj]), 1), round(da, 2)])

            d_on = d_bir_v[1]
            acilar_on = np.linspace(-45.0, 45.0, 64)
            dar_d = d_on[np.abs(acilar_on) <= 16.0]
            dar_d = dar_d[np.isfinite(dar_d)]
            en_yakin_dar = float(min(3.5, np.percentile(dar_d, 20))) if len(dar_d) >= 3 else 2.5

            orta_d = d_on[np.abs(acilar_on) <= 30.0]
            orta_d = orta_d[np.isfinite(orta_d)]
            en_yakin = float(min(3.5, np.percentile(orta_d, 20))) if len(orta_d) >= 4 else 2.5

            s_ok = d_bir_v[0][np.isfinite(d_bir_v[0])]
            r_ok = d_bir_v[2][np.isfinite(d_bir_v[2])]
            sol_acik = float(np.median(s_ok)) if len(s_ok) >= 4 else 1.5
            sag_acik = float(np.median(r_ok)) if len(r_ok) >= 4 else 1.5
            # Öncül-Sınırlı 2D CSM (±4 cm / ±2°, yalnız Katman A <=1.50 m!)
            if harita_izin and vis_har:
                self.x, self.z, self.yaw, csm_ok = csm_duzelt(self.grid_A, self.x, self.z, self.yaw, radar_A)
                if csm_ok:
                    kaynak = kaynak + "+csm"
            if harita_izin:
                for vi, yv, d_katA in dy_A_hepsi:
                    harita_guncelle_cift(self.grid_A, self.grid_B, self.x, self.z, self.yaw,
                                         Z_views[vi], acik_v[vi], engel_Av[vi], engel_Bv[vi], d_katA, offset_deg=float(yv))
            # Saf görsel ilerleme takibi (sıfır zamanlayıcı!): hedefe 50 aktif karede >=12 cm yaklaşılamazsa sıradakine geç
            self.yasak_hedefler = [(yx, yz, bk) for yx, yz, bk in self.yasak_hedefler if bk > self.ai_kare_no]
            if self.kilitli_hedef is not None and self.surucu.otonom:
                d_hedef = math.hypot(self.kilitli_hedef[0] - self.x, self.kilitli_hedef[1] - self.z)
                if d_hedef < self.hedef_min_dist - 0.12:
                    self.hedef_min_dist = d_hedef
                    self.hedef_durgun_kare = 0
                else:
                    self.hedef_durgun_kare += 1
                    if self.hedef_durgun_kare >= 50:
                        self.yasak_hedefler.append((self.kilitli_hedef[0], self.kilitli_hedef[1], self.ai_kare_no + 160))
                        self.kilitli_hedef = None
                        self.hedef_durgun_kare = 0
            yasak_xy = [(yx, yz) for yx, yz, _ in self.yasak_hedefler]
            front = frontier_ve_rota_bul(self.grid_A, self.grid_B, self.x, self.z, self.yaw, iz=self.iz,
                                         mevcut_hedef=self.kilitli_hedef, yasak_hedefler=yasak_xy)
            if front is None and self.yasak_hedefler:
                # Tüm hedefler yasaklandıysa yasakları sıfırlayıp gerçek açılmamış bölgeleri yeniden tara!
                self.yasak_hedefler.clear()
                front = frontier_ve_rota_bul(self.grid_A, self.grid_B, self.x, self.z, self.yaw, iz=self.iz,
                                             mevcut_hedef=None, yasak_hedefler=[])
            if front is not None:
                yeni_h = (front["x"], front["z"])
                if self.kilitli_hedef is None or math.hypot(yeni_h[0] - self.kilitli_hedef[0], yeni_h[1] - self.kilitli_hedef[1]) > 0.35:
                    self.kilitli_hedef = yeni_h
                    self.hedef_min_dist = math.hypot(yeni_h[0] - self.x, yeni_h[1] - self.z)
                    self.hedef_durgun_kare = 0
            else:
                self.kilitli_hedef = None
            oneri = self._oneri_hesapla(front, radar_360, en_yakin_dar, sol_acik, sag_acik)

            self.son_en_yakin_dar = en_yakin_dar
            self.son_en_yakin = en_yakin
            self.son_sol_acik = sol_acik
            self.son_sag_acik = sag_acik
            self.son_frontier = front
            self.son_oneri = oneri
            self.son_radar_360 = radar_360

            # 3B oda mesh'i de uçan-piksel maskeli (tertemiz kenarlar!)
            mesh_maskeler = [self.din_mask.maske[vi] | ucan_v[vi] for vi in range(4)]
            if (not bulanik) and (len(self.mesh_poses) == 0 or all(math.hypot(self.x - mx, self.z - mz) > 0.35 for mx, mz, _ in self.mesh_poses)):
                self._mesh_ekle(Z_views, pens, mesh_maskeler, self.x, self.z, self.yaw)

            # 6) 8 Filtre Katmanı
            f_tiles, d_tiles, xf_tiles = [], [], []
            floor_big = depth_big = raw_big = None
            for vi, yv in enumerate(VIEWS):
                ov = pens[vi].copy()
                mrgb = np.zeros_like(ov)
                mrgb[acik_v[vi]] = (70, 210, 90)
                mrgb[engel_v[vi]] = (45, 70, 245)
                mrgb[ust_v[vi]] = (200, 120, 40)
                boy = acik_v[vi] | engel_v[vi] | ust_v[vi]
                ov[boy] = cv2.addWeighted(ov, 0.58, mrgb, 0.42, 0)[boy]
                dm = self.din_mask.maske[vi]
                ov[dm] = (ov[dm].astype(np.float32) * 0.35 + np.array([75, 25, 55], np.float32) * 0.65).astype(np.uint8)

                inv_norm = np.clip((1.0 / np.clip(Z_views[vi], 0.25, 4.5) - 1.0 / 4.5) / (1.0 / 0.25 - 1.0 / 4.5), 0.0, 1.0)
                dcol = cv2.applyColorMap((np.power(inv_norm, 0.55) * 255.0).astype(np.uint8), cv2.COLORMAP_INFERNO)
                dcol[dm] = (dcol[dm].astype(np.float32) * 0.25).astype(np.uint8)

                xf_im = pens[vi].copy()
                for (ui, vpx) in feat["kps"][vi]:
                    cv2.circle(xf_im, (ui, vpx), 2, (80, 230, 255), -1)

                if vi == 1:
                    raw_big = cv2.resize(pens[vi], (512, 400), interpolation=cv2.INTER_LINEAR)
                    floor_big = cv2.resize(ov, (512, 400), interpolation=cv2.INTER_LINEAR)
                    for k in range(64):
                        if sat_on[k] >= 0 and math.isfinite(d_on[k]):
                            rk = (50, 60, 255) if d_on[k] < 0.55 else ((0, 180, 255) if d_on[k] < 0.80 else (255, 220, 70))
                            cv2.circle(floor_big, (k * 8 + 4, int(sat_on[k] * 400 / CH)), 3, rk, -1)
                    depth_big = cv2.resize(dcol, (512, 400), interpolation=cv2.INTER_LINEAR)

                for tile, arr_out in ((cv2.resize(ov, (256, 200)), f_tiles),
                                      (cv2.resize(dcol, (256, 200)), d_tiles),
                                      (cv2.resize(xf_im, (256, 200)), xf_tiles)):
                    cv2.line(tile, (0, 0), (0, 200), (40, 50, 65), 1)
                    cv2.rectangle(tile, (6, 6), (86, 24), (10, 14, 20), -1)
                    cv2.putText(tile, LABELS[yv], (10, 19), cv2.FONT_HERSHEY_SIMPLEX, 0.42, (255, 225, 100), 1, cv2.LINE_AA)
                    arr_out.append(tile)

            bev_bgr = cv2.cvtColor(cur_bev, cv2.COLOR_GRAY2BGR)
            used = mask_bev > 0
            bev_bgr[used] = (bev_bgr[used].astype(np.float32) * 0.65 + np.array([65, 210, 115], np.float32) * 0.35).astype(np.uint8)
            bev_bgr[~used] = (bev_bgr[~used].astype(np.float32) * 0.35).astype(np.uint8)
            if bev_pts is not None:
                for (x0p, y0p), (x1p, y1p) in zip(bev_pts[0][::3], bev_pts[1][::3]):
                    cv2.circle(bev_bgr, (int(x1p), int(y1p)), 2, (80, 235, 255), -1)
            cpx = BEV_N // 2
            cv2.circle(bev_bgr, (cpx, cpx), 9, (70, 170, 255), 2)
            cv2.arrowedLine(bev_bgr, (cpx, cpx), (cpx, cpx - 20), (70, 170, 255), 2, tipLength=0.35)
            bev_big = cv2.resize(bev_bgr, (512, 400), interpolation=cv2.INTER_LINEAR)
            pan = cv2.remap(bgr, PAN_M1, PAN_M2, cv2.INTER_LINEAR, borderMode=cv2.BORDER_CONSTANT, borderValue=0)

            def enc(im, q=78):
                ok, j = cv2.imencode(".jpg", im, [int(cv2.IMWRITE_JPEG_QUALITY), q])
                return j.tobytes() if ok else b""

            imgs_new = {
                "floor": enc(floor_big, 80),
                "depth": enc(depth_big, 78),
                "raw": enc(raw_big, 80),
                "bev": enc(bev_big, 80),
                "floor360": enc(np.hstack(f_tiles), 78),
                "depth360": enc(np.hstack(d_tiles), 76),
                "xfeat": enc(np.hstack(xf_tiles), 76),
                "pan": enc(pan, 76),
            }

            kare_say += 1
            fps_say += 1
            if time.time() - fps_t >= 1.5:
                islem_fps = fps_say / (time.time() - fps_t)
                fps_say, fps_t = 0, time.time()
            ms_isle = (time.perf_counter() - t0) * 1000.0

            if not self.iz or math.hypot(self.x - self.iz[-1][0], self.z - self.iz[-1][1]) >= 0.03:
                self.iz.append([round(self.x, 3), round(self.z, 3)])
                if len(self.iz) > 1200:
                    self.iz = self.iz[-1200:]

            free_m, occ_A, occ_B = harita_temizle_cift(self.grid_A, self.grid_B)
            acik_c = np.argwhere(free_m)
            engA_c = np.argwhere(occ_A)
            engB_c = np.argwhere(occ_B)
            ev_list = [[iid, round(p.x, 2), round(p.z, 2)] for iid, p in self.ev_map.items()]
            hafiza_list = [[n["id"], round(n["x"], 2), round(n["z"], 2), round(n["yaw"], 0)] for n in self.hafiza]

            with self.kilit:
                self.goruntuler = imgs_new
                self.durum_json = {
                    "bagli": True,
                    "kare": kno,
                    "x": round(self.x, 3),
                    "z": round(self.z, 3),
                    "yaw": round(self.yaw, 1),
                    "h_kam_cm": round(self.h_kam * 100.0, 1),
                    "en_yakin": round(en_yakin, 2),
                    "fren": en_yakin < 0.55,
                    "yavasla": en_yakin < 0.80,
                    "bulanik": bulanik,
                    "durgun_net": durgun_net,
                    "blur_sebep": blur_sebep,
                    "sad": alg.get("sad", 0.0),
                    "tenengrad": alg.get("tenengrad", 0.0),
                    "kaynak": kaynak,
                    "xf_eslesme": eslesme,
                    "bev_inl": bev_inl,
                    "dino_sim": dino_sim,
                    "hafiza": hafiza_list,
                    "hafiza_eslesme": hafiza_eslesme,
                    "maske_kilitli": self.din_mask.kilitli,
                    "maske_donus": self.din_mask.n_donus,
                    "gorulen": gorulen,
                    "frontier": front,
                    "oneri": oneri,
                    "otonom": self.surucu.otonom,
                    "otonom_durum": self.surucu.otonom_durum,
                    "radar": radar_360,
                    "acik": (acik_c[:, [1, 0]] - HALF).tolist() if len(acik_c) else [],
                    "engel": (engA_c[:, [1, 0]] - HALF).tolist() if len(engA_c) else [],
                    "engel_b": (engB_c[:, [1, 0]] - HALF).tolist() if len(engB_c) else [],
                    "iz": list(self.iz),
                    "ev": ev_list,
                    "hc": MAP_HC,
                    "garanti_menzil": GARANTI_MENZIL,
                    "mesh_ver": self.mesh_ver,
                    "mesh_kf": len(self.mesh_poses),
                    "islem_fps": round(islem_fps, 1),
                    "islem_ms": round(ms_isle, 0),
                    "robot": self.robot_durum,
                    "kayit": self.kayit_durum,
                }


MOTOR = CanliMotor()


class Sunucu(ThreadingMixIn, HTTPServer):
    daemon_threads = True
    allow_reuse_address = True


class Istek(BaseHTTPRequestHandler):
    def log_message(self, *a):
        pass

    def _yanit(self, veri, tur, kod=200):
        self.send_response(kod)
        self.send_header("Content-Type", tur)
        self.send_header("Cache-Control", "no-store")
        self.send_header("Content-Length", str(len(veri)))
        self.end_headers()
        self.wfile.write(veri)

    def _json(self, veri, kod=200):
        self._yanit(json.dumps(veri, ensure_ascii=False).encode("utf-8"), "application/json; charset=utf-8", kod)

    def _govde(self):
        uz = int(self.headers.get("Content-Length") or 0)
        try:
            return json.loads(self.rfile.read(uz).decode("utf-8") or "{}") if uz else {}
        except ValueError:
            return {}

    def do_GET(self):
        yol = urlsplit(self.path).path
        if yol in ("/", "/index.html"):
            with open(os.path.join(HERE, "index.html"), "rb") as f:
                self._yanit(f.read(), "text/html; charset=utf-8")
        elif yol == "/api/canli":
            MOTOR.son_tarayici_t = time.monotonic()
            with MOTOR.kilit:
                d = dict(MOTOR.durum_json) if MOTOR.durum_json else {}
                d["bagli"] = MOTOR.bagli and (time.time() - MOTOR.son_kare_t < 4.0)
                d["robot"] = MOTOR.robot_durum
                d["kayit"] = MOTOR.kayit_durum
                d["otonom"] = MOTOR.surucu.otonom
                d["otonom_durum"] = MOTOR.surucu.otonom_durum
            self._json(d)
        elif yol.startswith("/img/") and yol.endswith(".jpg"):
            katman = yol[5:-4]
            if katman == "realsense":
                MOTOR.son_rs_istek_t = time.monotonic()
                with MOTOR.kilit:
                    veri = MOTOR.rs_jpeg
                if veri:
                    self._yanit(veri, "image/jpeg")
                else:
                    # İlk kare gelene kadar kısa bilgi kartı göster
                    kart = np.full((240, 640, 3), (18, 23, 32), np.uint8)
                    cv2.putText(kart, "RealSense D435 baglaniyor...", (165, 125), cv2.FONT_HERSHEY_SIMPLEX, 0.65, (140, 200, 255), 1, cv2.LINE_AA)
                    _, buf = cv2.imencode(".jpg", kart)
                    self._yanit(buf.tobytes(), "image/jpeg")
                return
            with MOTOR.kilit:
                veri = MOTOR.goruntuler.get(katman)
            if veri:
                self._yanit(veri, "image/jpeg")
            else:
                self.send_error(404)
        elif yol == "/mesh3d.bin":
            with MOTOR.kilit:
                veri = MOTOR.mesh_bytes
            self._yanit(veri, "application/octet-stream")
        else:
            self.send_error(404)

    def do_POST(self):
        yol = urlsplit(self.path).path
        veri = self._govde()
        if yol == "/api/sifirla":
            MOTOR.harita_sifirla()
            self._json({"tamam": True})
        elif yol == "/api/sur":
            MOTOR.surucu.manuel_ayarla(veri.get("sol", 0), veri.get("sag", 0))
            self._json({"tamam": True})
        elif yol == "/api/dur":
            MOTOR.surucu.acil_dur()
            self._json({"tamam": True})
        elif yol == "/api/otonom":
            MOTOR.surucu.otonom_ayarla(bool(veri.get("acik", False)))
            self._json({"tamam": True, "otonom": MOTOR.surucu.otonom, "durum": MOTOR.surucu.otonom_durum})
        elif yol == "/api/maske_kalibre":
            MOTOR.surucu.maske_kalibre_baslat()
            self._json({"tamam": True, "durum": MOTOR.surucu.otonom_durum})
        elif yol in ("/api/kayit/baslat", "/api/kayit/durdur"):
            try:
                raw = json.dumps(veri).encode("utf-8")
                req = urllib.request.Request(f"{ROBOT_URL}{yol}", data=raw, headers={"Content-Type": "application/json"}, method="POST")
                with urllib.request.urlopen(req, timeout=5.0) as r:
                    self._yanit(r.read(), "application/json; charset=utf-8", r.status)
            except Exception as e:
                self._json({"hata": str(e)}, 502)
        else:
            self.send_error(404)


if __name__ == "__main__":
    print(f"Canlı panel hazır: http://127.0.0.1:{PORT}  (Robot: {ROBOT_URL})", flush=True)
    Sunucu(("127.0.0.1", PORT), Istek).serve_forever()
