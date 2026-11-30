"""3 aşamalı hafif bulanıklık kapısı (Jetson Nano 5W, ~4 ms/kare).

Adım 1'de doğrulanan eşikler:
  1) PWM hareket & 250 ms oturma (settle) kapısı
  2) 64x36 SAD (kareler arası hızlı hareket; >6.5 -> hizli_hareket)
  3) Orta kuşak (256x144 eşdeğeri) Tenengrad (<0.60 * s_ref) ve yatay/dikey kenar oranı R_hv (<0.70 * r_ref)
"""

from collections import deque

import cv2
import numpy as np


class BulaniklikKapisi:
    def __init__(self, gecmis=25, oturma_sn=0.25):
        self.prev_small = None
        self.last_move_t = -10.0
        self.oturma_sn = float(oturma_sn)
        self.s_hist = deque(maxlen=gecmis)
        self.r_hist = deque(maxlen=gecmis)

    def kontrol(self, ham_gri, t_sn, sol, sag):
        hareketli = (sol != 0) or (sag != 0)
        donuyor = (sol * sag < 0) or (abs(sol - sag) > 40)
        if hareketli:
            self.last_move_t = t_sn
        settle = (t_sn - self.last_move_t) < self.oturma_sn

        # Aşama 2: 64x36 hızlı örnekleme (1280x720 -> ::20, ::20 tam 36x64; <0.3 ms)
        h, w = ham_gri.shape
        if h == 720 and w == 1280:
            sm = ham_gri[::20, ::20].astype(np.float32)
            roi_raw = ham_gri[180:540:2, ::5]  # 180x256 orta kuşak
        else:
            sm = cv2.resize(ham_gri, (64, 36), interpolation=cv2.INTER_NEAREST).astype(np.float32)
            roi_raw = cv2.resize(ham_gri[h // 4:3 * h // 4, :], (256, 144), interpolation=cv2.INTER_LINEAR)

        sad = float(np.mean(np.abs(sm - self.prev_small))) if self.prev_small is not None else 0.0
        self.prev_small = sm

        # Aşama 3: Tenengrad & R_hv
        roi = cv2.GaussianBlur(roi_raw, (3, 3), 1.0)
        gx = cv2.Sobel(roi, cv2.CV_16S, 1, 0, ksize=3).astype(np.float32)
        gy = cv2.Sobel(roi, cv2.CV_16S, 0, 1, ksize=3).astype(np.float32)
        s_t = float(np.mean(gx * gx + gy * gy))
        r_hv = float(np.mean(np.abs(gx)) / (np.mean(np.abs(gy)) + 1e-3))

        if (not hareketli) and (not settle) and sad < 3.5:
            self.s_hist.append(s_t)
            self.r_hist.append(r_hv)

        s_ref = float(np.median(self.s_hist)) if len(self.s_hist) >= 3 else s_t
        r_ref = float(np.median(self.r_hist)) if len(self.r_hist) >= 3 else r_hv

        sebep = ""
        sad_esik = 5.0 if donuyor else 6.5
        ten_oran = 0.70 if donuyor else 0.60
        rhv_oran = 0.75 if donuyor else 0.70
        if sad > sad_esik:
            sebep = "hizli_donus" if donuyor else "hizli_hareket"
        elif len(self.s_hist) >= 3 and s_t < ten_oran * s_ref:
            sebep = "tenengrad_dusuk"
        elif len(self.r_hist) >= 3 and r_hv < rhv_oran * r_ref:
            sebep = "yatay_blur"

        bulanik = bool(sebep)
        durgun_net = (not hareketli) and (not settle) and (not bulanik) and (sad < 4.5)
        return {
            "bulanik": bulanik,
            "durgun_net": durgun_net,
            "donuyor": donuyor,
            "sebep": sebep,
            "sad": round(sad, 2),
            "tenengrad": round(s_t, 1),
            "r_hv": round(r_hv, 2),
        }
