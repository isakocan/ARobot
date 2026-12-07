"""AR küpünün oda_15fps'te temiz oturduğu takip hattının birebir kopyası.

Kaynak (repo dışında, Gemini çalışma klasörü, 5 Ara 2026):
  - test_ucuz_vo.py      : Poz2, EV_TRUE, BEV/üst şerit LUT, faz korelasyonu (yaw), BEV Lucas-Kanade (dx, dz)
  - make_ar_cube_test.py : detect_aruco_temporal (zamansal IPPE seçimi, err<=1.2 px, eğim<=32°)
  - make_two_videos.py   : mesafe ağırlıklı ArUco birleştirici (video1_aydinlik_ortme_takip.mp4),
                           make_full_72s_demo.py ile aynı takip
  - make_vertical_occlusion.py : MiDaS-V2 zemin ölçekli metrik derinlik, y > 9 cm dikey engel örtmesi (2.4 kararı)

Sayılara ve kurallara dokunulmadı; yalnız tek dosyada toplandı ve Birlestirici sınıfına sarıldı.
tools/yon_testi'ndeki yalnız-M0 konum hesabı burada KULLANILMIYOR.
"""
import json
import math
import os
import sys

import cv2
import numpy as np

KOK = os.path.abspath(os.path.join(os.path.dirname(__file__), "..", ".."))
sys.path.insert(0, os.path.join(KOK, "robot/jetson/surus_koprusu"))
import teta_geometri as teta  # noqa: E402
import aruco_bulucu as isaret  # noqa: E402

KAYIT = os.path.join(KOK, "veri_setleri/datasets-v1/oda_15fps")
MIDAS_VARSAYILAN = ("/Users/isakocan/.gemini/antigravity/brain/2bab201a-dc5a-42c6-ab6f-660cfeff91e9/"
                    "scratch/midas_fp32/midas-tflite-float/midas.tflite")

# ---------------------------------------------------------------- test_ucuz_vo.py
BEV_R = 1.15
BEV_N = 230
PX_M = BEV_N / (2.0 * BEV_R)
H_KAM = 0.1721  # adim2_sonuc.json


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


# Gerçek işaret haritası (adim2_sonuc.json, 96 ortak görüşlü kare)
EV_TRUE = {
    0: Poz2(0.0, 0.0, 0.0),
    2: Poz2(2.494, 2.100, math.radians(-89.6)),
}


def build_bev_lut(h_kam=H_KAM):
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
    return m1, m2, halka


def build_pan_strip_lut(gen=512, yuk=96, lat_min=5.0, lat_max=45.0):
    v, u = np.mgrid[0:yuk, 0:gen]
    lon = ((u + 0.5) / gen - 0.5) * 2.0 * math.pi
    lat = math.radians(lat_max) - (v + 0.5) / yuk * math.radians(lat_max - lat_min)
    d = np.stack([np.cos(lat) * np.sin(lon), np.sin(lat), np.cos(lat) * np.cos(lon)], -1).reshape(-1, 3)
    uv = teta.yon_pikseller(d).reshape(yuk, gen, 2)
    m1, m2 = cv2.convertMaps(np.ascontiguousarray(uv[:, :, 0], np.float32),
                             np.ascontiguousarray(uv[:, :, 1], np.float32), cv2.CV_16SC2)
    return m1, m2


def yaw_phase_corr(pan_a, pan_b, hanning_y):
    a = (pan_a.astype(np.float32) - pan_a.mean()) * hanning_y
    b = (pan_b.astype(np.float32) - pan_b.mean()) * hanning_y
    fa = np.fft.rfft2(a)
    fb = np.fft.rfft2(b)
    R = fa * np.conj(fb)
    cc = np.fft.irfft2(R / (np.abs(R) + 1e-6), s=a.shape)
    best_r = cc[:4, :].max(axis=0)
    best_r = np.maximum(best_r, cc[-3:, :].max(axis=0))
    idx = int(np.argmax(best_r))
    W = a.shape[1]
    l_val, c_val, r_val = best_r[(idx - 1) % W], best_r[idx], best_r[(idx + 1) % W]
    denom_q = (l_val - 2 * c_val + r_val)
    sub = 0.5 * (l_val - r_val) / denom_q if abs(denom_q) > 1e-9 else 0.0
    sub = max(-0.5, min(0.5, float(sub)))
    shift = idx + sub
    if shift > W / 2:
        shift -= W
    return shift * (360.0 / W)


def bev_trans_given_yaw(bev_a, bev_b, mask_a, dyaw_deg):
    pts = cv2.goodFeaturesToTrack(bev_a, 280, 0.008, 5, mask=mask_a)
    if pts is None or len(pts) < 12:
        return 0.0, 0.0, 0
    q, st, err = cv2.calcOpticalFlowPyrLK(bev_a, bev_b, pts, None, winSize=(21, 21), maxLevel=3)
    ok = (st.ravel() == 1) & (err.ravel() < 18.0)
    if ok.sum() < 10:
        return 0.0, 0.0, 0
    p_back, st_b, _ = cv2.calcOpticalFlowPyrLK(bev_b, bev_a, q[ok], None, winSize=(21, 21), maxLevel=3)
    fb = np.linalg.norm(pts[ok].reshape(-1, 2) - p_back.reshape(-1, 2), axis=1)
    good = (st_b.ravel() == 1) & (fb < 1.0)
    if good.sum() < 10:
        return 0.0, 0.0, 0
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
        return 0.0, 0.0, 0
    return -float(np.median(du[inl])) / PX_M, float(np.median(dv[inl])) / PX_M, int(inl.sum())


# ---------------------------------------------------------------- make_ar_cube_test.py
def detect_aruco_temporal(ham_gri, prev_robot_yaw_deg, ev_map):
    if not isaret.ARUCO_VAR or ham_gri is None:
        return []
    sonuc = {}
    for yuz in isaret.YUZLER:
        g = yuz.goruntu(ham_gri)
        koseler, idler, _ = isaret._BUL(g)
        if idler is None:
            continue
        for k, i in zip(koseler, idler.ravel()):
            iid = int(i)
            if iid not in ev_map:
                continue
            k = k.reshape(4, 2)
            cozum = isaret.ippe_poz(k, yuz) if isaret.IPPE_VAR else []
            if not cozum:
                continue
            valid = []
            for t, nk, err, egim in cozum:
                if err > 1.2 or egim > 32.0:
                    continue
                tr = yuz.R @ t
                n3 = yuz.R @ nk
                n = np.array([n3[0], 0.0, n3[2]])
                nn = np.linalg.norm(n)
                if nn < 1e-6:
                    continue
                n /= nn
                if n[0] * -tr[0] + n[2] * -tr[2] < 0:
                    n = -n
                m_rob = Poz2(float(tr[0]), float(tr[2]), float(math.atan2(n[0], n[2])))
                r_ev = ev_map[iid].sonra(m_rob.ters())
                yaw_d = (math.degrees(r_ev.aci) + 180.0) % 360.0 - 180.0
                valid.append((err, egim, float(math.hypot(tr[0], tr[2])), r_ev.x, r_ev.z, yaw_d))
            if not valid:
                continue
            if len(valid) > 1 and prev_robot_yaw_deg is not None:
                valid.sort(key=lambda c: abs(aci_fark_deg(c[5], prev_robot_yaw_deg)))
            chosen = valid[0]
            merkez_uzak = float(abs(k[:, 0].mean() - yuz.cx) + abs(k[:, 1].mean() - yuz.cy))
            if iid not in sonuc or merkez_uzak < sonuc[iid][0]:
                sonuc[iid] = (merkez_uzak, iid, chosen[2], chosen[3], chosen[4], chosen[5], chosen[0])
    out = list(sonuc.values())
    out.sort(key=lambda r: r[2])
    return out


# ---------------------------------------------------------------- make_two_videos.py (takip kısmı)
class Birlestirici:
    """Ucuz CPU odometri (tahmin) + mesafe ağırlıklı zamansal-IPPE ArUco (düzeltme). Her kare bir kez çağrılır."""

    def __init__(self):
        self.bev_m1, self.bev_m2, self.halka = build_bev_lut(H_KAM)
        self.pan_m1, self.pan_m2 = build_pan_strip_lut(512, 96, 5.0, 45.0)
        self.hanning_y = np.hanning(96).astype(np.float32)[:, None]
        self.x = self.z = self.yaw = 0.0
        self.inited = False
        self.gap_frames = 0
        self.prev_bev = self.prev_pan = None
        self.bev_statik = np.zeros((BEV_N, BEV_N), np.float32)
        self.n_har = 0

    def adim(self, gri, stationary, kazanc_dur=None):
        """kazanc_dur: ArUco kazancı için ayrı duruş bilgisi (None = stationary ile aynı, küp hattındaki gibi)."""
        cur_bev = cv2.remap(gri, self.bev_m1, self.bev_m2, cv2.INTER_LINEAR)
        cur_pan = cv2.remap(gri, self.pan_m1, self.pan_m2, cv2.INTER_LINEAR)
        dy = dx_l = dz_l = 0.0
        if self.prev_bev is not None:
            mask = self.halka.copy()
            if self.n_har >= 8:
                mask[self.bev_statik > 0.78] = 0
            dy = yaw_phase_corr(self.prev_pan, cur_pan, self.hanning_y)
            if abs(dy) > 45.0:
                dy = 0.0
            dx_l, dz_l, _ = bev_trans_given_yaw(self.prev_bev, cur_bev, mask, dy)
            ad = math.hypot(dx_l, dz_l)
            if 0.008 < ad < 0.30 and abs(dy) < 4.0 and self.n_har < 20:
                self.n_har += 1
                al = 1.0 / self.n_har
                self.bev_statik = (1.0 - al) * self.bev_statik + al * (
                    np.abs(cur_bev.astype(np.float32) - self.prev_bev.astype(np.float32)) < 2.5).astype(np.float32)
        self.prev_bev, self.prev_pan = cur_bev, cur_pan

        ad = math.hypot(dx_l, dz_l)
        if self.inited:
            if not (stationary and abs(dy) < 0.4 and ad < 0.008):
                if 0.005 < ad < 0.42:
                    ym = math.radians(self.yaw + 0.5 * dy)
                    self.x += dx_l * math.cos(ym) + dz_l * math.sin(ym)
                    self.z += -dx_l * math.sin(ym) + dz_l * math.cos(ym)
                self.yaw = (self.yaw + dy + 180.0) % 360.0 - 180.0

        ars = detect_aruco_temporal(gri, self.yaw if self.inited else None, EV_TRUE)
        good = [a for a in ars if a[2] <= 2.2]
        kaynak = "vo"
        if good:
            ws = [1.0 / ((a[2] ** 3) + 0.05) for a in good]
            w_sum = sum(ws)
            ax = sum(a[3] * w for a, w in zip(good, ws)) / w_sum
            az = sum(a[4] * w for a, w in zip(good, ws)) / w_sum
            sa = sum(math.sin(math.radians(a[5])) * w for a, w in zip(good, ws)) / w_sum
            ca = sum(math.cos(math.radians(a[5])) * w for a, w in zip(good, ws)) / w_sum
            ayaw = math.degrees(math.atan2(sa, ca))
            min_d = min(a[2] for a in good)
            if not self.inited:
                self.x, self.z, self.yaw = ax, az, ayaw
                self.inited = True
            else:
                jump_cm = math.hypot(ax - self.x, az - self.z) * 100.0
                if (stationary if kazanc_dur is None else kazanc_dur):
                    k_gain = 0.04 if min_d <= 1.6 else 0.015
                elif len(good) >= 2:
                    k_gain = 0.45
                elif min_d <= 1.55:
                    k_gain = 0.38
                elif min_d <= 1.85:
                    k_gain = 0.18
                else:
                    k_gain = 0.0 if (self.gap_frames < 5 and jump_cm > 12.0) else 0.08
                if self.gap_frames > 15 and min_d <= 1.8:
                    k_gain = 0.25
                self.x += k_gain * (ax - self.x)
                self.z += k_gain * (az - self.z)
                self.yaw = (self.yaw + k_gain * aci_fark_deg(ayaw, self.yaw) + 180.0) % 360.0 - 180.0
            self.gap_frames = 0
            kaynak = "aruco_uzak" if (min_d > 1.85 and len(good) == 1) else "aruco"
            idler = [a[1] for a in good]
            mind = min_d
        else:
            self.gap_frames += 1
            idler, mind = [], -1.0
            if self.gap_frames > 30:
                kaynak = "kor"
        return dict(x=self.x, z=self.z, yaw=self.yaw, inited=self.inited, kaynak=kaynak,
                    gap=self.gap_frames, idler=idler, min_d=mind, vo_dy=dy, vo_ad=ad, vo_dx=dx_l, vo_dz=dz_l)


# ---------------------------------------------------------------- ön kamera + MiDaS-V2 (make_vertical_occlusion.py)
PW, PH = 640, 380
FRONT_CAM = teta.SanalKamera(0.0, 95.0, PW, PH, -4.0)
_vv, _uu = np.mgrid[0:PH, 0:PW]
_aa = (_uu + 0.5 - FRONT_CAM.cx) / FRONT_CAM.f
_bb = (_vv + 0.5 - FRONT_CAM.cy) / FRONT_CAM.f
RAYS_ROB = (np.stack([_aa, _bb, np.ones_like(_aa)], axis=-1).reshape(-1, 3) @ FRONT_CAM.R.T).reshape(PH, PW, 3)
FLOOR_MASK = (RAYS_ROB[:, :, 1] < -0.12) & (_vv > int(PH * 0.60))
FLOOR_Z_CAM = np.where(FLOOR_MASK, H_KAM / np.maximum(-RAYS_ROB[:, :, 1], 1e-3), 0.0).astype(np.float32)
DIKEY_ESIK = 0.09  # 2.4 kararı: yalnız zeminden > 9 cm yükselen pikseller örter


class Midas:
    def __init__(self, yol=None):
        from ai_edge_litert.interpreter import Interpreter
        self.interp = Interpreter(model_path=yol or os.environ.get("MIDAS_TFLITE", MIDAS_VARSAYILAN), num_threads=4)
        self.interp.allocate_tensors()
        self.inp = self.interp.get_input_details()[0]
        self.out = self.interp.get_output_details()[0]

    def ham(self, bgr_front):
        rgb = cv2.cvtColor(cv2.resize(bgr_front, (256, 256), interpolation=cv2.INTER_AREA), cv2.COLOR_BGR2RGB)
        self.interp.set_tensor(self.inp["index"], (rgb.astype(np.float32) / 255.0)[None, ...])
        self.interp.invoke()
        return self.interp.get_tensor(self.out["index"]).squeeze().astype(np.float32)


def midas_metrik(pred, prev_ab=None):
    """make_vertical_occlusion.run_midas_metric'in ikinci yarısı: zemin ışınlarıyla ölçek + 0.8/0.2 süzgeç."""
    pred_full = cv2.resize(pred, (PW, PH), interpolation=cv2.INTER_LINEAR)
    f_inv = 1.0 / np.clip(FLOOR_Z_CAM[FLOOR_MASK], 0.3, 3.0)
    p_v = pred_full[FLOOR_MASK]
    A = np.stack([p_v, np.ones_like(p_v)], axis=1)
    ab, *_ = np.linalg.lstsq(A, f_inv, rcond=None)
    res = np.abs(ab[0] * p_v + ab[1] - f_inv)
    inl = res < np.percentile(res, 75)
    if inl.sum() > 200:
        ab, *_ = np.linalg.lstsq(A[inl], f_inv[inl], rcond=None)
    if prev_ab is not None:
        ab = 0.80 * prev_ab + 0.20 * ab
    inv_z = np.clip(ab[0] * pred_full + ab[1], 0.14, 4.0)
    return (1.0 / inv_z).astype(np.float32), ab


def derinlik(ham, ab):
    """Saklanan MiDaS ham çıktısı + o karenin ölçeği -> metrik kamera derinliği (PH, PW)."""
    p = cv2.resize(np.asarray(ham, np.float32), (PW, PH), interpolation=cv2.INTER_LINEAR)
    return (1.0 / np.clip(ab[0] * p + ab[1], 0.14, 4.0)).astype(np.float32)


def dunya_kamera(P, rx, rz, ryaw_deg):
    """Dünya noktaları (N,3: x, y=yükseklik, z) -> ön kamera koordinatı (N,3: sağ, aşağı, ileri)."""
    P = np.asarray(P, np.float64).reshape(-1, 3)
    dx, dy, dz = P[:, 0] - rx, P[:, 1] - H_KAM, P[:, 2] - rz
    th = math.radians(ryaw_deg)
    c, s = math.cos(th), math.sin(th)
    p_rob = np.stack([dx * c - dz * s, dy, dx * s + dz * c], axis=1)
    return p_rob @ FRONT_CAM.R  # (R.T @ p).T


def kamera_piksel(Pc):
    return np.stack([FRONT_CAM.cx + FRONT_CAM.f * Pc[:, 0] / Pc[:, 2],
                     FRONT_CAM.cy + FRONT_CAM.f * Pc[:, 1] / Pc[:, 2]], axis=1)


def piksel_zemine(uv, rx, rz, ryaw_deg):
    """Ön kamera pikselleri (N,2) -> dünya zemin noktaları (N,2: x, z). Ufkun üstü NaN."""
    uv = np.asarray(uv, np.float64).reshape(-1, 2)
    ray_c = np.stack([(uv[:, 0] - FRONT_CAM.cx) / FRONT_CAM.f, (uv[:, 1] - FRONT_CAM.cy) / FRONT_CAM.f,
                      np.ones(len(uv))], axis=1)
    ray_r = ray_c @ FRONT_CAM.R.T
    t = np.where(ray_r[:, 1] < -1e-4, -H_KAM / np.minimum(ray_r[:, 1], -1e-4), np.nan)
    lx, lz = ray_r[:, 0] * t, ray_r[:, 2] * t
    th = math.radians(ryaw_deg)
    c, s = math.cos(th), math.sin(th)
    return np.stack([rx + lx * c + lz * s, rz - lx * s + lz * c], axis=1)


def kayit_oku(kayit=KAYIT):
    """meta, küp hattının gördüğü komut (birebir), zamana göre doğru eşlenmiş komut, kare okuyucu.

    Küp betikleri komutu pwm_by_kare.get(kareler.csv 'kare') ile alıyordu. kareler.csv 0..1074,
    algilama.jsonl ise Jetson sayacı 6787..7860 kullanıyor; eşleşme hiç tutmuyor ve hat her karede
    (0, 0) = "duruyor" görüyordu. Küp bu hâliyle doğrulandığı için hat_komut aynen böyle bırakıldı.
    gercek_komut yalnız ölçümde durum sınıflaması (duruyor / dönüyor / ilerliyor) için kullanılır.
    """
    meta = [dict(r) for r in __import__("csv").DictReader(open(os.path.join(kayit, "kareler.csv")))]
    pwm, kayitlar = {}, []
    for line in open(os.path.join(kayit, "algilama.jsonl")):
        if not line.strip():
            continue
        r = json.loads(line)
        if "tur" not in r and "kare" in r:
            pwm[int(r["kare"])] = (int(r.get("sol", 0)), int(r.get("sag", 0)))
            kayitlar.append((float(r["t_ms"]), int(r.get("sol", 0)), int(r.get("sag", 0))))
    hat_komut = [pwm.get(int(m["kare"]), (0, 0)) for m in meta]
    kayitlar.sort()
    ts = np.array([k[0] for k in kayitlar])
    gercek_komut = []
    for m in meta:
        j = int(np.argmin(np.abs(ts - float(m["t_ms"]))))
        gercek_komut.append((kayitlar[j][1], kayitlar[j][2]))
    mjpg = open(os.path.join(kayit, "kareler.mjpg"), "rb")

    def kare(i):
        mjpg.seek(int(meta[i]["ofset"]))
        return cv2.imdecode(np.frombuffer(mjpg.read(int(meta[i]["bayt"])), np.uint8), cv2.IMREAD_COLOR)

    return meta, hat_komut, gercek_komut, kare
