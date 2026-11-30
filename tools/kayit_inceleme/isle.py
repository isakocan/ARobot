"""85 karelik kayitta:
1) Kullanicinin 'sapsari (<27 cm) surekli kalan pikseller' DINAMIK GOVDE/ANTEN MASKESI testi (sifir elle cizim!)
2) DINOv2-GeM canli benzerlik skoru + eslesen eski kare kaydi (arayuzde canli gorunsun!)
3) Renkli 3B nokta bulutu (3B Harita sekmesi icin ~2500 gercek renkli oda noktasi!)
4) 252x252 DAv2 + 4x256x256 Kup Harita XFeat + SE(2) Poz Grafi -> out/sonuc.json"""
import json, math, os, sys, time
from collections import deque
import cv2
import numpy as np
import torch
import torch.nn.functional as F
from transformers import AutoModelForDepthEstimation

HERE = os.path.dirname(os.path.abspath(__file__))
sys.path.insert(0, HERE)
import teta, isaret

KAYIT_DIR = "/Users/isakocan/.gemini/antigravity/brain/c63b7e5a-10ca-4e2f-83e3-68e44b401b7d/scratch/kayit_30kas/kayit_20261130_010230"
OUT_DIR = os.path.join(HERE, "out")
os.makedirs(OUT_DIR, exist_ok=True)

DEVICE = "mps" if torch.backends.mps.is_available() else "cpu"
CW, CH, FGORUS, FEGIM = 256, 256, 90.0, -7.0
VIEWS = (-90, 0, 90, 180)
LABELS = {-90: "SOL -90", 0: "ON 0", 90: "SAG +90", 180: "ARKA 180"}
KAMS = {y: teta.SanalKamera(float(y), FGORUS, CW, CH, FEGIM) for y in VIEWS}


def _view_geom(kam):
    v, u = np.mgrid[0:CH, 0:CW]
    a = (u + 0.5 - kam.cx) / kam.f
    b = (v + 0.5 - kam.cy) / kam.f
    return (np.stack([a, b, np.ones_like(a)], -1).reshape(-1, 3) @ kam.R.T).reshape(CH, CW, 3).astype(np.float32)


ISIN_V = {y: _view_geom(KAMS[y]) for y in VIEWS}

# ------------------------------------------------------------------ DINAMIK SAPSARI DERINLIK MASKESI
# Sifir elle cizilmis poligon! Sadece robot hareket ederken SUREKLI cok yakin (<28 cm) kalan pikselleri ogrenir!
# Ham ters-derinlikte de antenler her karede en parlak/yakin %'de kalir -> hem metrik Z<0.28 hem yuksek disparity ile aninda yakalar!
class DinamikDerinlikMaskesi:
    def __init__(self):
        self.skor = np.zeros((4, CH, CW), dtype=np.float32)
        self.n_hareket = 0
        self.maske = np.zeros((4, CH, CW), dtype=bool)
        # Sadece en alt 12% tampon cizgisi sabit baslangic (ilk 5 kare icin), anten/kablo tamamen dinamik ogrenilir!
        self.maske[:, int(CH * 0.88):, :] = True
        self.sure_ms_top = 0.0

    def guncelle(self, Z_views, h_kam, hareketli):
        if not hareketli:
            return
        t0 = time.perf_counter()
        self.n_hareket += 1
        alpha = 0.24 if self.n_hareket > 5 else (1.0 / self.n_hareket)
        for vi, yv in enumerate(VIEWS):
            # 1) Robotun kendi govde/anten yaricapi (<50 cm) icinde yerden >3 cm yukarida surekli kalanlar
            # 2) Robotun kendi arka/alt sasi plakasini (Z < 0.29 m -> tamamen sasi siniri ici!) surekli kaplayanlar
            h_m = h_kam + Z_views[vi] * ISIN_V[yv][..., 1]
            yakin_govde = ((Z_views[vi] < 0.50) & (h_m > 0.03)) | (Z_views[vi] < 0.29)
            self.skor[vi] = (1.0 - alpha) * self.skor[vi] + alpha * yakin_govde.astype(np.float32)
        if self.n_hareket >= 5:
            raw_m = (self.skor > 0.55).astype(np.uint8)
            ker = np.ones((5, 5), np.uint8)
            for vi in range(4):
                m = cv2.dilate(raw_m[vi], ker, iterations=1) > 0
                m[int(CH * 0.88):, :] = True
                self.maske[vi] = m
        self.sure_ms_top += (time.perf_counter() - t0) * 1000.0


# ------------------------------------------------------------------ Depth Anything V2 Small + Ucretsiz DINOv2-GeM
D_ID = "depth-anything/Depth-Anything-V2-Small-hf"
d_model = AutoModelForDepthEstimation.from_pretrained(D_ID).to(DEVICE).eval()
IM_MEAN = torch.tensor([0.485, 0.456, 0.406], device=DEVICE).view(1, 3, 1, 1)
IM_STD = torch.tensor([0.229, 0.224, 0.225], device=DEVICE).view(1, 3, 1, 1)


@torch.no_grad()
def dav2_ve_gem(imgs_bgr, res=252):
    arr = np.stack([cv2.cvtColor(cv2.resize(im, (res, res), interpolation=cv2.INTER_AREA), cv2.COLOR_BGR2RGB) for im in imgs_bgr], axis=0)
    x = torch.from_numpy(arr).to(DEVICE, dtype=torch.float32).permute(0, 3, 1, 2) / 255.0
    x = (x - IM_MEAN) / IM_STD
    out = d_model(pixel_values=x, output_hidden_states=True)
    dep = F.interpolate(out.predicted_depth.unsqueeze(1), size=(CH, CW), mode="bicubic", align_corners=False).squeeze(1)
    hs = out.hidden_states[-1][:, 1:, :]
    gem_faces = F.normalize((F.relu(hs).pow(3).mean(dim=1) + 1e-6).pow(1.0 / 3.0), dim=-1)
    gem_360 = F.normalize(gem_faces.mean(dim=0), dim=-1)
    return dep.cpu().numpy().astype(np.float32), gem_360.cpu().numpy().astype(np.float32)


def zemin_kalibre(d_pred, isin, govde, h_kam, ar_obs=None):
    uz_yatay = np.hypot(isin[..., 0], isin[..., 2])
    asagi = -isin[..., 1]
    z_floor = np.where(asagi > 0.02, h_kam / np.maximum(asagi, 0.02), np.inf)
    inv_z = np.where(asagi > 0.02, asagi / h_kam, 0.0)
    yatay = z_floor * uz_yatay
    sasi = yatay < 0.22
    aday = (~govde) & (~sasi) & (z_floor >= 0.25) & (z_floor <= 2.2)

    ys, xs = np.nonzero(aday)
    if len(ys) < 60:
        return np.full((CH, CW), 2.0, np.float32), np.zeros((CH, CW), bool), np.zeros((CH, CW), bool), np.zeros((CH, CW), bool)
    step = max(1, len(ys) // 500)
    X = inv_z[ys[::step], xs[::step]]
    Y = d_pred[ys[::step], xs[::step]]
    A = np.stack([X, np.ones_like(X)], axis=1)
    sol, _, _, _ = np.linalg.lstsq(A, Y, rcond=None)
    a, b = float(sol[0]), float(sol[1])
    inl = np.ones(len(X), dtype=bool)
    for pct in (75, 65):
        res = np.abs(Y - (a * X + b))
        inl = res <= np.percentile(res, pct)
        if inl.sum() >= 25:
            sol, _, _, _ = np.linalg.lstsq(A[inl], Y[inl], rcond=None)
            if sol[0] > 0:
                a, b = float(sol[0]), float(sol[1])

    if ar_obs is not None and len(ar_obs) > 0 and a > 0:
        Xi = X[inl]; Yi = Y[inl]
        xs_a = [Xi]; ys_a = [Yi]; ws_a = [np.ones_like(Xi)]
        for d_ar, z_ar in ar_obs:
            xs_a.append(np.array([1.0 / z_ar], np.float32))
            ys_a.append(np.array([d_ar], np.float32))
            ws_a.append(np.array([25.0], np.float32))
        Xw = np.concatenate(xs_a); Yw = np.concatenate(ys_a); Ww = np.sqrt(np.concatenate(ws_a))
        Aw = np.stack([Xw, np.ones_like(Xw)], axis=1) * Ww[:, None]
        solw, _, _, _ = np.linalg.lstsq(Aw, Yw * Ww, rcond=None)
        if solw[0] > 0:
            a, b = float(solw[0]), float(solw[1])

    Z = np.clip(a / np.maximum(d_pred - b, a / 6.0), 0.15, 6.0)
    h_m = h_kam + Z * isin[..., 1]
    gecerli = (~govde) & (~sasi)
    acik = gecerli & (h_m >= -0.045) & (h_m <= 0.028) & (Z <= 2.8)
    engel = gecerli & (h_m > 0.028) & (h_m <= 0.26) & (Z <= 2.6)
    ust = gecerli & (h_m > 0.26) & (Z <= 2.4)
    return Z, acik, engel, ust


def sutun_mesafeleri(Z, acik, engel):
    PW = 64; step = CW // PW
    d = np.full(PW, np.nan, np.float32); sat = np.full(PW, -1, np.int32)
    for k in range(PW):
        x0, x1 = k * step, (k + 1) * step
        ys_e, xs_e = np.nonzero(engel[:, x0:x1])
        if len(ys_e) >= 3:
            d[k] = float(np.percentile(Z[ys_e, x0 + xs_e], 15))
            sat[k] = int(np.percentile(ys_e, 85))
        else:
            ys_a = np.nonzero(acik[:, x0:x1])[0]
            if len(ys_a) >= 6:
                y_top = int(np.percentile(ys_a, 10))
                d[k] = float(min(2.8, np.median(Z[y_top, x0:x1])))
                sat[k] = y_top
    return d, sat


# ------------------------------------------------------------------ XFeat + Geometri
xf_model = torch.hub.load("verlab/accelerated_features", "XFeat", pretrained=True, top_k=300, trust_repo=True, verbose=False)
xf_model.dev = torch.device(DEVICE)
xf_model.net = xf_model.net.to(DEVICE).eval()


def aci_fark_deg(a, b): return (a - b + 180.0) % 360.0 - 180.0
def aci_fark_rad(a, b): return (a - b + math.pi) % (2.0 * math.pi) - math.pi


def _dondur(x, z, aci):
    c, s = math.cos(aci), math.sin(aci)
    return x * c + z * s, -x * s + z * c


class Poz2:
    def __init__(self, x, z, aci): self.x, self.z, self.aci = float(x), float(z), float(aci)
    def uygula(self, lx, lz): dx, dz = _dondur(lx, lz, self.aci); return self.x + dx, self.z + dz
    def ters(self): c, s = math.cos(self.aci), math.sin(self.aci); return Poz2(-(self.x * c - self.z * s), -(self.x * s + self.z * c), -self.aci)
    def sonra(self, b): x, z = self.uygula(b.x, b.z); return Poz2(x, z, self.aci + b.aci)


KAYIT_ROWS = [json.loads(l) for l in open(os.path.join(KAYIT_DIR, "kareler.jsonl")) if l.strip()]
EV_RAW = json.load(open(os.path.join(KAYIT_DIR, "ev.json")))["isaretler"]
EV_DICT = {int(q["id"]): q for q in EV_RAW}
EV = {int(q["id"]): Poz2(q["x"], q["z"], q["aci"]) for q in EV_RAW}


def aruco_bul_ev(gri):
    bul = isaret.bul(gri)
    gor, en_iyi = [], None
    for q in bul:
        gor.append([q['id'], round(q['mesafe'], 2), round(q['yon'], 1)])
        if q['id'] not in EV or q['mesafe'] > 2.2:
            continue
        m_rob = Poz2(q['x'], q['z'], q['aci'])
        r_ev = EV[q['id']].sonra(m_rob.ters())
        yaw_deg = (math.degrees(r_ev.aci) + 180.0) % 360.0 - 180.0
        skor = q['mesafe'] + (0.8 if q['belirsiz'] else 0.0)
        if en_iyi is None or skor < en_iyi[0]:
            en_iyi = (skor, r_ev.x, r_ev.z, yaw_deg, q['mesafe'], q['id'], q['belirsiz'], q)
    if en_iyi is None:
        return None, gor
    return dict(x=en_iyi[1], z=en_iyi[2], yaw=en_iyi[3], mesafe=en_iyi[4], id=en_iyi[5], belirsiz=en_iyi[6], ham=en_iyi[7]), gor


@torch.no_grad()
def xfeat_cubemap(pens_bgr, maskeler):
    arr = np.stack([cv2.cvtColor(im, cv2.COLOR_BGR2RGB) for im in pens_bgr], axis=0)
    t = torch.from_numpy(arr).to(DEVICE, dtype=torch.float32).permute(0, 3, 1, 2) / 255.0
    outs = xf_model.detectAndCompute(t, top_k=280)
    all_rays, all_desc, all_uvf, all_lon = [], [], [], []
    for vi, (yv, o) in enumerate(zip(VIEWS, outs)):
        xy = o["keypoints"].cpu().numpy()
        desc = o["descriptors"].cpu().numpy().astype(np.float32)
        if len(xy) == 0:
            continue
        kam = KAMS[yv]; gm = maskeler[vi]
        for k_i in range(len(xy)):
            u, v = float(xy[k_i, 0]), float(xy[k_i, 1])
            ui, vi_px = int(round(u)), int(round(v))
            if not (2 <= ui < CW - 2 and 2 <= vi_px < CH - 2) or gm[vi_px, ui]:
                continue
            a = (u + 0.5 - kam.cx) / kam.f; b = (v + 0.5 - kam.cy) / kam.f
            ray = kam.R @ np.array([a, b, 1.0], np.float64); ray /= np.linalg.norm(ray)
            lat = math.degrees(math.asin(max(-1.0, min(1.0, float(ray[1])))))
            if lat < -8.0:
                continue
            all_rays.append(ray.astype(np.float32)); all_desc.append(desc[k_i])
            all_uvf.append((vi, ui, vi_px)); all_lon.append(math.degrees(math.atan2(float(ray[0]), float(ray[2]))))
    if not all_rays:
        return dict(rays=np.zeros((0, 3), np.float32), desc=np.zeros((0, 64), np.float32), uvf=[], lon=np.zeros(0, np.float32))
    return dict(rays=np.array(all_rays, np.float32), desc=np.array(all_desc, np.float32), uvf=all_uvf, lon=np.array(all_lon, np.float32))


def esle(d1, d2, thr=0.80):
    if len(d1) < 6 or len(d2) < 6:
        return np.zeros(0, np.int32), np.zeros(0, np.int32)
    s = d1 @ d2.T
    i1 = s.argmax(axis=1); i2 = s.argmax(axis=0)
    ok = (i2[i1] == np.arange(len(i1))) & (s[np.arange(len(i1)), i1] > thr)
    ia = np.nonzero(ok)[0]
    return ia.astype(np.int32), i1[ia].astype(np.int32)


def planar_2pt_ransac(r1, r2, n_iter=60, thr=0.025):
    n = len(r1)
    if n < 8:
        return np.ones(n, dtype=bool), 0.0
    lon1 = np.arctan2(r1[:, 0], r1[:, 2]); lon2 = np.arctan2(r2[:, 0], r2[:, 2])
    dy_rot = float(np.median((lon1 - lon2 + math.pi) % (2 * math.pi) - math.pi))
    c, s = math.cos(dy_rot), math.sin(dy_rot)
    r2_rot = np.stack([r2[:, 0] * c + r2[:, 2] * s, r2[:, 1], -r2[:, 0] * s + r2[:, 2] * c], axis=1)
    best_mask = np.arccos(np.clip(np.sum(r1 * r2_rot, axis=1), -1.0, 1.0)) < 0.045
    best_cnt = int(best_mask.sum()); best_dy = dy_rot
    rng = np.random.RandomState(11)
    for k in range(n_iter):
        phi = dy_rot if k == 0 else aci_fark_rad(dy_rot + rng.normal(0.0, 0.08), 0.0)
        i, j = rng.randint(0, n, size=2)
        if i == j: continue
        cp, sp = math.cos(phi), math.sin(phi)
        A = np.array([r2[i, 1] * (r1[i, 0] * cp + r1[i, 2] * sp), r2[j, 1] * (r1[j, 0] * cp + r1[j, 2] * sp)])
        B = np.array([r2[i, 2] * r1[i, 1] + r2[i, 1] * (r1[i, 0] * sp - r1[i, 2] * cp), r2[j, 2] * r1[j, 1] + r2[j, 1] * (r1[j, 0] * sp - r1[j, 2] * cp)])
        C = np.array([r2[i, 0] * r1[i, 1] * cp, r2[j, 0] * r1[j, 1] * cp])
        det = A[0] * B[1] - A[1] * B[0]
        if abs(det) < 1e-6: continue
        ct = (C[0] * B[1] - C[1] * B[0]) / det; st = (A[0] * C[1] - A[1] * C[0]) / det
        if math.hypot(ct, st) < 1e-4: continue
        th = math.atan2(st, ct); cpt, spt = math.cos(phi - th), math.sin(phi - th)
        res = np.abs(-r2[:, 0] * r1[:, 1] * cp + r2[:, 2] * r1[:, 1] * math.sin(th) + r2[:, 1] * (r1[:, 0] * cpt + r1[:, 2] * spt))
        m = res < thr; cnt = int(m.sum())
        if cnt > best_cnt + 4:
            best_cnt, best_mask, best_dy = cnt, m, phi
    return best_mask, math.degrees(best_dy)


def kuresel_pnp_huber(P_world, rays_cam, x0, z0, yaw0_rad, n_iter=80, esik_rad=0.045):
    n = len(P_world)
    if n < 6: return None
    beta = np.arctan2(rays_cam[:, 0], rays_cam[:, 2])
    rng = np.random.RandomState(7)

    def _coz_xz(yaw, idx):
        ang = yaw + beta[idx]; c_, s_ = np.cos(ang), np.sin(ang)
        M = np.stack([c_, -s_], axis=1)
        rhs = c_ * P_world[idx, 0] - s_ * P_world[idx, 2]
        try:
            sol, _, _, _ = np.linalg.lstsq(M, rhs, rcond=None)
            return float(sol[0]), float(sol[1])
        except np.linalg.LinAlgError:
            return None

    def _hata(x, z, yaw):
        dx, dy, dz = P_world[:, 0] - x, P_world[:, 1], P_world[:, 2] - z
        c, s = math.cos(yaw), math.sin(yaw)
        pred = np.stack([dx * c - dz * s, dy, dx * s + dz * c], axis=1)
        pred /= np.maximum(np.linalg.norm(pred, axis=1, keepdims=True), 1e-8)
        return np.arccos(np.clip(np.sum(pred * rays_cam, axis=1), -1.0, 1.0))

    best_cnt, best_pose, best_mask = -1, None, None
    for k in range(n_iter):
        idx = rng.choice(n, size=2, replace=False)
        dyaw = 0.0 if k == 0 else rng.normal(0.0, 0.15 if k < 45 else 0.5)
        yaw = aci_fark_rad(yaw0_rad + dyaw, 0.0)
        xz = _coz_xz(yaw, idx)
        if xz is None or math.hypot(xz[0] - x0, xz[1] - z0) > 2.0: continue
        m = _hata(xz[0], xz[1], yaw) < esik_rad; cnt = int(m.sum())
        if cnt > best_cnt:
            best_cnt, best_pose, best_mask = cnt, (xz[0], xz[1], yaw), m
    if best_pose is None or best_cnt < 8: return None
    x, z, yaw = best_pose; Pw, rc = P_world[best_mask], rays_cam[best_mask]; delta = 0.03
    for _ in range(8):
        c, s = math.cos(yaw), math.sin(yaw)
        dx, dy, dz = Pw[:, 0] - x, Pw[:, 1], Pw[:, 2] - z
        xc, zc = dx * c - dz * s, dx * s + dz * c
        r = np.maximum(np.sqrt(xc * xc + dy * dy + zc * zc), 1e-6)
        pred = np.stack([xc / r, dy / r, zc / r], axis=1)
        diff = pred - rc; enorm = np.linalg.norm(diff, axis=1)
        sw = np.repeat(np.sqrt(np.where(enorm <= delta, 1.0, delta / np.maximum(enorm, 1e-8))), 3)
        res = diff.reshape(-1) * sw; eps = 1e-4; J = np.zeros((len(res), 3), np.float64)
        for j, (ex, ez, ey) in enumerate(((eps, 0, 0), (0, eps, 0), (0, 0, eps))):
            c2, s2 = math.cos(yaw + ey), math.sin(yaw + ey)
            dx2, dz2 = Pw[:, 0] - (x + ex), Pw[:, 2] - (z + ez)
            xc2, zc2 = dx2 * c2 - dz2 * s2, dx2 * s2 + dz2 * c2
            r2 = np.maximum(np.sqrt(xc2 * xc2 + dy * dy + zc2 * zc2), 1e-6)
            p2 = np.stack([xc2 / r2, dy / r2, zc2 / r2], axis=1)
            J[:, j] = ((p2 - pred).reshape(-1) / eps) * sw
        step = -np.linalg.solve(J.T @ J + 1e-4 * np.eye(3), J.T @ res)
        if np.linalg.norm(step[:2]) > 0.5 or abs(step[2]) > 0.4: break
        x += float(step[0]); z += float(step[1]); yaw = aci_fark_rad(yaw + float(step[2]), 0.0)
    return x, z, yaw, int((_hata(x, z, yaw) < esik_rad).sum())


def se2_poz_graf_optimize(nodes, edges, n_iter=10):
    N = len(nodes)
    if N < 2 or not edges: return nodes
    X = np.array(nodes, dtype=np.float64)
    for _ in range(n_iter):
        H = np.zeros((3 * N, 3 * N), dtype=np.float64); b = np.zeros(3 * N, dtype=np.float64)
        H[0:3, 0:3] += np.eye(3) * 1e6
        for (i, j, dx_m, dz_m, dy_m, wp, wy) in edges:
            xi, zi, yi = X[i]; xj, zj, yj = X[j]; ci, si = math.cos(yi), math.sin(yi)
            rx = xj - xi; rz = zj - zi
            lx = rx * ci - rz * si; lz = rx * si + rz * ci; ly = aci_fark_rad(yj - yi, 0.0)
            e = np.array([lx - dx_m, lz - dz_m, aci_fark_rad(ly - dy_m, 0.0)], np.float64)
            en = math.hypot(e[0], e[1]); hk = 1.0 if en < 0.15 else 0.15 / en
            W = np.diag([wp * hk, wp * hk, wy * hk])
            Ji = np.array([[-ci, si, -rx * si - rz * ci], [-si, -ci, rx * ci - rz * si], [0.0, 0.0, -1.0]])
            Jj = np.array([[ci, -si, 0.0], [si, ci, 0.0], [0.0, 0.0, 1.0]])
            ii, jj = 3 * i, 3 * j
            H[ii:ii+3, ii:ii+3] += Ji.T @ W @ Ji; H[jj:jj+3, jj:jj+3] += Jj.T @ W @ Jj
            H[ii:ii+3, jj:jj+3] += Ji.T @ W @ Jj; H[jj:jj+3, ii:ii+3] += Jj.T @ W @ Ji
            b[ii:ii+3] += Ji.T @ W @ e; b[jj:jj+3] += Jj.T @ W @ e
        dx = -np.linalg.solve(H + np.eye(3 * N) * 1e-4, b)
        for k in range(N):
            X[k, 0] += dx[3 * k]; X[k, 1] += dx[3 * k + 1]; X[k, 2] = aci_fark_rad(X[k, 2] + dx[3 * k + 2], 0.0)
        if np.linalg.norm(dx) < 1e-4: break
    return X.tolist()


class BulaniklikKapisi:
    def __init__(self):
        self.prev_small = None; self.last_move_t = -10.0; self.s_hist = deque(maxlen=25); self.r_hist = deque(maxlen=25)
    def kontrol(self, kare_gri, t, sol, sag):
        hareketli = (sol != 0 or sag != 0); donuyor = (sol * sag < 0) or (abs(sol - sag) > 40)
        if hareketli: self.last_move_t = t
        settle = (t - self.last_move_t) < 0.25
        sm = cv2.resize(kare_gri, (64, 36), interpolation=cv2.INTER_AREA).astype(np.float32)
        sad = float(np.mean(np.abs(sm - self.prev_small))) if self.prev_small is not None else 0.0
        self.prev_small = sm
        h, w = kare_gri.shape
        roi = cv2.GaussianBlur(cv2.resize(kare_gri[h // 4:3 * h // 4, :], (256, 144), interpolation=cv2.INTER_AREA), (3, 3), 1.0)
        gx = cv2.Sobel(roi, cv2.CV_16S, 1, 0, ksize=3).astype(np.float32)
        gy = cv2.Sobel(roi, cv2.CV_16S, 0, 1, ksize=3).astype(np.float32)
        s_t = float(np.mean(gx * gx + gy * gy)); r_hv = float(np.mean(np.abs(gx)) / (np.mean(np.abs(gy)) + 1e-3))
        if (not hareketli) and (not settle) and sad < 3.5:
            self.s_hist.append(s_t); self.r_hist.append(r_hv)
        s_ref = float(np.median(self.s_hist)) if len(self.s_hist) >= 3 else s_t
        r_ref = float(np.median(self.r_hist)) if len(self.r_hist) >= 3 else r_hv
        sebep = ""
        if donuyor: sebep = "donus"
        elif sad > 6.5: sebep = "hizli_hareket"
        elif len(self.s_hist) >= 3 and s_t < 0.60 * s_ref: sebep = "tenengrad_dusuk"
        elif len(self.r_hist) >= 3 and r_hv < 0.70 * r_ref: sebep = "yatay_blur"
        bulanik = bool(sebep)
        return dict(bulanik=bulanik, durgun_net=(not hareketli) and (not settle) and (not bulanik) and (sad < 4.5),
                    sebep=sebep, sad=round(sad, 2), tenengrad=round(s_t, 1))


MAP_N, MAP_HC = 200, 0.05; HALF = MAP_N // 2
DIRS8 = [(-1, 0), (-1, 1), (0, 1), (1, 1), (1, 0), (1, -1), (0, -1), (-1, -1)]


def harita_guncelle(grid, px, pz, yaw_deg, d_arr, offset_deg=0.0):
    kolon_yon = np.linspace(-45.0, 45.0, len(d_arr))
    for j in range(0, len(d_arr), 2):
        dist = float(d_arr[j])
        if not math.isfinite(dist) or dist < 0.24: continue
        ang = math.radians(yaw_deg + offset_deg + float(kolon_yon[j]))
        sx, sz = math.sin(ang), math.cos(ang)
        bos_son = min(dist - 0.05, 2.2)
        if bos_son > 0.26:
            ts = np.arange(0.24, bos_son, MAP_HC)
            gxs = np.round((px + sx * ts) / MAP_HC).astype(np.int32) + HALF
            gzs = np.round((pz + sz * ts) / MAP_HC).astype(np.int32) + HALF
            ok = (gxs >= 0) & (gxs < MAP_N) & (gzs >= 0) & (gzs < MAP_N)
            grid[gzs[ok], gxs[ok]] = np.maximum(-4.0, grid[gzs[ok], gxs[ok]] - 0.55)
        if dist < 2.3:
            gx = int(round((px + sx * dist) / MAP_HC)) + HALF; gz = int(round((pz + sz * dist) / MAP_HC)) + HALF
            if 0 <= gx < MAP_N and 0 <= gz < MAP_N:
                grid[gz, gx] = min(5.0, grid[gz, gx] + 0.90)


def frontier_bul(grid, px, pz, yaw_deg):
    free = grid < -0.5; occ = grid > 0.5; unk = (~free) & (~occ)
    sis = cv2.dilate(occ.astype(np.uint8), np.ones((7, 7), np.uint8)) > 0
    trav = free & (~sis)
    adj = np.zeros_like(trav)
    adj[1:, :] |= unk[:-1, :]; adj[:-1, :] |= unk[1:, :]; adj[:, 1:] |= unk[:, :-1]; adj[:, :-1] |= unk[:, 1:]
    fmask = trav & adj; ys, xs = np.nonzero(fmask)
    if len(ys) < 4: return None
    vis = np.zeros_like(fmask); best = None
    for y0, x0 in zip(ys, xs):
        if vis[y0, x0]: continue
        q = deque([(int(y0), int(x0))]); vis[y0, x0] = True; cl = []
        while q:
            cy, cx = q.popleft(); cl.append((cy, cx))
            for dy, dx in DIRS8:
                ny, nx = cy + dy, cx + dx
                if 0 <= ny < MAP_N and 0 <= nx < MAP_N and fmask[ny, nx] and not vis[ny, nx]:
                    vis[ny, nx] = True; q.append((ny, nx))
        if len(cl) < 5: continue
        arr = np.array(cl, np.float32); gz, gx = arr.mean(axis=0)
        fx, fz = (gx - HALF) * MAP_HC, (gz - HALF) * MAP_HC
        dist = math.hypot(fx - px, fz - pz); ang = math.degrees(math.atan2(fx - px, fz - pz))
        score = (len(cl) ** 0.6) / (dist + 0.45 * math.radians(abs(aci_fark_deg(ang, yaw_deg))) + 0.5)
        if best is None or score > best[0]:
            best = (score, round(float(fx), 2), round(float(fz), 2), round(float(dist), 2), round(float(aci_fark_deg(ang, yaw_deg)), 1))
    return dict(x=best[1], z=best[2], dist=best[3], yon=best[4]) if best else None


# ------------------------------------------------------------------ ANA DONGU
t_start = time.time()
blur_gate = BulaniklikKapisi()
din_mask = DinamikDerinlikMaskesi()
grid = np.zeros((MAP_N, MAP_N), np.float32)
harita_P = np.zeros((0, 3), np.float32)
harita_D = np.zeros((0, 64), np.float32)
voxel_say = {}

# 3B dolu ucgen mesh (WebGL icin RGB dokulu gercek yuzey!) + secili anahtar kareler
mesh_tris = []  # list of float32 arrays (M, 6) [x,y,z,r,g,b]
mesh_poses = []  # son mesh eklenen (x, z, yaw)


def mesh_yuzey_ekle(Z_views, pens, maskeler, x, z, yaw_deg, h_kam):
    """4 kup harita yuzunden dolu RGB 3B ucgen yuzey (mesh) uretir (derinlik sicramasi >18cm ise baglamaz!)."""
    c_y, s_y = math.cos(math.radians(yaw_deg)), math.sin(math.radians(yaw_deg))
    step = 6  # 40x40 izgaradan yuz basina ~2500 dolu ucgen!
    vs = np.arange(10, CH - 18, step)
    us = np.arange(6, CW - 6, step)
    verts_all = []
    for vi, yv in enumerate(VIEWS):
        Zv = Z_views[vi][np.ix_(vs, us)]
        gm = maskeler[vi][np.ix_(vs, us)]
        isin = ISIN_V[yv][np.ix_(vs, us)]
        rgb = pens[vi][np.ix_(vs, us)][..., ::-1].astype(np.float32) / 255.0  # BGR->RGB 0..1

        pr = Zv[..., None] * isin
        wx = x + pr[..., 0] * c_y + pr[..., 2] * s_y
        wy = h_kam + pr[..., 1]
        wz = z - pr[..., 0] * s_y + pr[..., 2] * c_y
        ok = (~gm) & (Zv >= 0.32) & (Zv <= 2.9) & (wy >= -0.05) & (wy <= 1.45)

        # 2x2 hucreler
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
        # 2 ucgen: (v00, v10, v01) ve (v01, v10, v11) -> shape (K, 6, 6) -> (6K, 6)
        tris = np.stack([v00, v10, v01, v01, v10, v11], axis=1).reshape(-1, 6).astype(np.float32)
        verts_all.append(tris)
    if verts_all:
        mesh_tris.append(np.vstack(verts_all))
        mesh_poses.append((x, z, yaw_deg))

H_KAM = 0.178
x, z, yaw = 0.0, 0.0, 0.0
baslangic_kilit = False
prev_feat = None; prev_t = KAYIT_ROWS[0]["t"]
keyframes = []; pg_nodes = []; pg_edges = []; lc_count = 0
iz = []; kare_verileri = []; ar_gt_list = []

for idx, r in enumerate(KAYIT_ROWS):
    bgr = cv2.imread(os.path.join(KAYIT_DIR, r["jpg"]))
    gri = cv2.cvtColor(bgr, cv2.COLOR_BGR2GRAY)
    dt = max(0.05, min(2.0, r["t"] - prev_t)); prev_t = r["t"]
    sol, sag = int(r["sol"]), int(r["sag"])
    hareketli = (sol != 0 or sag != 0)

    if hareketli:
        ort = 0.5 * (sol + sag)
        if abs(ort) > 30:
            v = (ort / 130.0) * 0.47 * dt
            x += math.sin(math.radians(yaw)) * v
            z += math.cos(math.radians(yaw)) * v

    bg = blur_gate.kontrol(gri, r["t"], sol, sag)
    pens = [cv2.remap(bgr, KAMS[y].mx, KAMS[y].my, cv2.INTER_LINEAR) for y in VIEWS]

    ar_poz, gorulen = aruco_bul_ev(gri)
    if (not baslangic_kilit) and ar_poz is not None and ar_poz["mesafe"] <= 1.6:
        x, z, yaw = ar_poz["x"], ar_poz["z"], ar_poz["yaw"]
        baslangic_kilit = True
        if ar_poz["id"] in EV_DICT:
            h_est = EV_DICT[ar_poz["id"]]["yukseklik"] - ar_poz["ham"]["y"]
            if 0.14 <= h_est <= 0.22:
                H_KAM = float(h_est)

    dps, gem_vec = dav2_ve_gem(pens, res=252)

    Z_views, acik_v, engel_v, ust_v = [], [], [], []
    for vi, yv in enumerate(VIEWS):
        ar_obs = None
        if idx < 4 and ar_poz is not None and (not ar_poz["belirsiz"]) and ar_poz["mesafe"] <= 1.8:
            vec = np.array([ar_poz["ham"]["x"], ar_poz["ham"]["y"], ar_poz["ham"]["z"]], np.float64)
            cp = KAMS[yv].R.T @ vec
            if cp[2] > 0.2:
                u = int(round(KAMS[yv].cx + KAMS[yv].f * cp[0] / cp[2]))
                v = int(round(KAMS[yv].cy + KAMS[yv].f * cp[1] / cp[2]))
                if 6 <= u < CW - 6 and 6 <= v < CH - 6:
                    ar_obs = [(float(np.median(dps[vi][v-3:v+4, u-3:u+4])), float(cp[2]))]
        Zv, av, ev, uv = zemin_kalibre(dps[vi], ISIN_V[yv], din_mask.maske[vi], H_KAM, ar_obs=ar_obs)
        Z_views.append(Zv); acik_v.append(av); engel_v.append(ev); ust_v.append(uv)

    # DINAMIK SAPSARI DERINLIK MASKESINI GUNCELLE (sadece hareketli karelerde, duz zemini yemeden!)
    din_mask.guncelle(Z_views, H_KAM, hareketli)

    d_on, sat_on = sutun_mesafeleri(Z_views[1], acik_v[1], engel_v[1])
    orta_d = d_on[np.abs(np.linspace(-45.0, 45.0, 64)) <= 26.0]
    orta_d = orta_d[np.isfinite(orta_d)]
    en_yakin = float(min(3.5, np.percentile(orta_d, 15))) if len(orta_d) >= 4 else 2.5

    feat = xfeat_cubemap(pens, din_mask.maske)
    eslesme, pnp_inl = 0, 0; kaynak = "pwm"
    if prev_feat is not None:
        ia, ib = esle(prev_feat["desc"], feat["desc"], thr=0.80)
        eslesme = len(ia)
        if eslesme >= 10:
            inl_m, dy = planar_2pt_ransac(prev_feat["rays"][ia], feat["rays"][ib])
            if inl_m.sum() >= 6 and abs(dy) < 110.0:
                yaw = (yaw + dy + 180.0) % 360.0 - 180.0
                kaynak = "cubemap_2pt"

    if (not bg["bulanik"]) and len(harita_P) >= 15 and len(feat["desc"]) >= 12:
        im_h, im_f = esle(harita_D, feat["desc"], thr=0.78)
        if len(im_h) >= 8:
            res_pnp = kuresel_pnp_huber(harita_P[im_h], feat["rays"][im_f], x, z, math.radians(yaw))
            if res_pnp is not None and res_pnp[3] >= 10:
                px_p, pz_p, py_p, inl = res_pnp
                if math.hypot(px_p - x, pz_p - z) < (1.2 if inl >= 22 else 0.65):
                    x, z = px_p, pz_p; yaw = (math.degrees(py_p) + 180.0) % 360.0 - 180.0
                    pnp_inl = inl; kaynak = "cubemap_pnp"

    # Canli DINOv2-GeM benzerlik olcumu (her karede eski anahtar karelere kiyasla -> arayuzde gorunsun!)
    dino_sim, dino_match = 0.0, -1
    if len(keyframes) >= 6:
        best_s = max(((float(np.dot(gem_vec, kf["gem"])), kf["frame_i"]) for kf in keyframes[:-5]), default=(0.0, -1))
        dino_sim, dino_match = round(best_s[0] * 100.0, 1), int(best_s[1])

    local_P_kf, local_D_kf = [], []
    if not bg["bulanik"]:
        c_y, s_y = math.cos(math.radians(yaw)), math.sin(math.radians(yaw))
        yeni_P, yeni_D = [], []
        for k_i, (vi, ui, vi_px) in enumerate(feat["uvf"]):
            zm = float(Z_views[vi][vi_px, ui])
            if 0.45 <= zm <= 3.0:
                pr = zm * ISIN_V[VIEWS[vi]][vi_px, ui]
                local_P_kf.append(pr); local_D_kf.append(feat["desc"][k_i])
                wx = x + pr[0] * c_y + pr[2] * s_y; wy = pr[1]; wz = z - pr[0] * s_y + pr[2] * c_y
                vk = (int(round(wx / 0.14)), int(round(wy / 0.14)), int(round(wz / 0.14)))
                if voxel_say.get(vk, 0) < 3:
                    voxel_say[vk] = voxel_say.get(vk, 0) + 1
                    yeni_P.append([wx, wy, wz]); yeni_D.append(feat["desc"][k_i])
        if len(yeni_P) >= 3:
            yP = np.array(yeni_P, np.float32); yD = np.array(yeni_D, np.float32)
            harita_P = np.vstack([harita_P, yP]) if len(harita_P) else yP
            harita_D = np.vstack([harita_D, yD]) if len(harita_D) else yD
            if len(harita_P) > 3500:
                harita_P = harita_P[-3500:]; harita_D = harita_D[-3500:]

        # Dolu RGB 3B mesh icin aralikli 12 net 360 anahtar kare (siyah bosluklar minimuma iner!)
        if len(mesh_poses) == 0 or (din_mask.n_hareket >= 5 and all(math.hypot(x - mx, z - mz) > 0.35 for mx, mz, _ in mesh_poses) and len(mesh_poses) < 14):
            if din_mask.n_hareket >= 5 or idx == 0:
                mesh_yuzey_ekle(Z_views, pens, din_mask.maske, x, z, yaw, H_KAM)

        if len(local_P_kf) >= 12 and (len(keyframes) == 0 or math.hypot(x - keyframes[-1]["x"], z - keyframes[-1]["z"]) > 0.15 or abs(aci_fark_deg(yaw, math.degrees(keyframes[-1]["yaw"]))) > 15.0 or idx == len(KAYIT_ROWS) - 1):
            kf_id = len(keyframes); y_rad = math.radians(yaw)
            kf = dict(id=kf_id, frame_i=idx, x=x, z=z, yaw=y_rad, gem=gem_vec,
                      local_P=np.array(local_P_kf, np.float32), desc=np.array(local_D_kf, np.float32))
            keyframes.append(kf); pg_nodes.append([x, z, y_rad])
            for back in (1, 2):
                if kf_id - back >= 0:
                    prev_kf = keyframes[kf_id - back]
                    rel = Poz2(prev_kf["x"], prev_kf["z"], prev_kf["yaw"]).ters().sonra(Poz2(x, z, y_rad))
                    pg_edges.append((kf_id - back, kf_id, rel.x, rel.z, aci_fark_rad(rel.aci, 0.0), 40.0 if back == 1 else 15.0, 120.0 if back == 1 else 50.0))

            if kf_id >= 8:
                sims = sorted(((float(np.dot(gem_vec, keyframes[j]["gem"])), j) for j in range(kf_id - 6)), reverse=True)
                for sim, j in sims[:2]:
                    if sim < 0.84: continue
                    old_kf = keyframes[j]
                    im_o, im_c = esle(old_kf["desc"], feat["desc"], thr=0.80)
                    if len(im_o) >= 22:
                        rel_prior = Poz2(old_kf["x"], old_kf["z"], old_kf["yaw"]).ters().sonra(Poz2(x, z, y_rad))
                        res_lc = kuresel_pnp_huber(old_kf["local_P"][im_o], feat["rays"][im_c], rel_prior.x, rel_prior.z, rel_prior.aci, n_iter=80)
                        if res_lc is not None and res_lc[3] >= 22:
                            rx_lc, rz_lc, ry_lc, _ = res_lc
                            if math.hypot(rx_lc - rel_prior.x, rz_lc - rel_prior.z) < 0.90:
                                pg_edges.append((j, kf_id, rx_lc, rz_lc, ry_lc, 90.0, 260.0))
                                lc_count += 1
                                pg_nodes = se2_poz_graf_optimize(pg_nodes, pg_edges, n_iter=10)
                                new_P, new_D, voxel_say = [], [], {}
                                for kfi, kfo in enumerate(keyframes):
                                    kfo["x"], kfo["z"], kfo["yaw"] = pg_nodes[kfi]
                                    ck, sk = math.cos(kfo["yaw"]), math.sin(kfo["yaw"])
                                    lp = kfo["local_P"]
                                    wx = kfo["x"] + lp[:, 0] * ck + lp[:, 2] * sk; wy = lp[:, 1]; wz = kfo["z"] - lp[:, 0] * sk + lp[:, 2] * ck
                                    for m_i in range(len(lp)):
                                        vk = (int(round(wx[m_i] / 0.14)), int(round(wy[m_i] / 0.14)), int(round(wz[m_i] / 0.14)))
                                        if voxel_say.get(vk, 0) < 3:
                                            voxel_say[vk] = voxel_say.get(vk, 0) + 1
                                            new_P.append([wx[m_i], wy[m_i], wz[m_i]]); new_D.append(kfo["desc"][m_i])
                                if new_P:
                                    harita_P = np.array(new_P[-3500:], np.float32); harita_D = np.array(new_D[-3500:], np.float32)
                                x, z, y_rad = pg_nodes[-1]; yaw = (math.degrees(y_rad) + 180.0) % 360.0 - 180.0
                                kaynak = "dinov2_lc_pg"; dino_match = old_kf["frame_i"]; dino_sim = round(sim * 100.0, 1)
                                break

    prev_feat = feat; iz.append([round(x, 3), round(z, 3)])
    ar_hata_cm, ar_hata_deg = None, None
    if ar_poz is not None and ar_poz["mesafe"] <= 1.6 and not ar_poz["belirsiz"]:
        ar_hata_cm = round(math.hypot(x - ar_poz["x"], z - ar_poz["z"]) * 100.0, 1)
        ar_hata_deg = round(abs(aci_fark_deg(yaw, ar_poz["yaw"])), 1)
        ar_gt_list.append((idx, ar_poz["id"], ar_hata_cm, ar_hata_deg, kaynak))

    # Canli 360 radar isinlari (4 yuz x 16 = 64 isin -> 2D haritada radar tarama efekti!)
    radar_360 = []
    for vi, yv in enumerate(VIEWS):
        dy_arr, _ = sutun_mesafeleri(Z_views[vi], acik_v[vi], engel_v[vi])
        if not bg["bulanik"]:
            harita_guncelle(grid, x, z, yaw, dy_arr, offset_deg=float(yv))
        kol_y = np.linspace(-45.0, 45.0, len(dy_arr))
        for jj in range(0, len(dy_arr), 4):
            dist = float(dy_arr[jj])
            if math.isfinite(dist) and 0.25 <= dist <= 2.6:
                radar_360.append([round(float(yv + kol_y[jj]), 1), round(dist, 2)])
    front = frontier_bul(grid, x, z, yaw)

    # Gorselleri kaydet (dinamik maskeyi mor-gri hafif tarayarak goster ki kullanici antenlerin nasil otomatik maskelendigini gorsun!)
    f_tiles, d_tiles = [], []
    for vi, yv in enumerate(VIEWS):
        ov = pens[vi].copy()
        mrgb = np.zeros_like(ov)
        mrgb[acik_v[vi]] = (70, 210, 90)
        mrgb[engel_v[vi]] = (45, 70, 245)
        mrgb[ust_v[vi]] = (200, 120, 40)
        boy = acik_v[vi] | engel_v[vi] | ust_v[vi]
        ov[boy] = cv2.addWeighted(ov, 0.58, mrgb, 0.42, 0)[boy]
        # Dinamik ogrenilen govde/anten maskesini koyu mor tint ile goster (tamamen otomatik!)
        dm = din_mask.maske[vi]
        ov[dm] = (ov[dm].astype(np.float32) * 0.35 + np.array([75, 25, 55], np.float32) * 0.65).astype(np.uint8)

        inv_norm = np.clip((1.0 / np.clip(Z_views[vi], 0.25, 4.5) - 1.0 / 4.5) / (1.0 / 0.25 - 1.0 / 4.5), 0.0, 1.0)
        dcol = cv2.applyColorMap((np.power(inv_norm, 0.55) * 255.0).astype(np.uint8), cv2.COLORMAP_INFERNO)
        # Derinlikte de dinamik maskelenen yerleri hafif koyulastir ki maskenin ne kadar siki oturdugu gorunsun!
        dcol[dm] = (dcol[dm].astype(np.float32) * 0.25).astype(np.uint8)

        if vi == 1:
            ov_big = cv2.resize(ov, (512, 400), interpolation=cv2.INTER_LINEAR)
            for k in range(64):
                if sat_on[k] >= 0 and math.isfinite(d_on[k]):
                    rk = (50, 60, 255) if d_on[k] < 0.55 else ((0, 180, 255) if d_on[k] < 0.80 else (255, 220, 70))
                    cv2.circle(ov_big, (k * 8 + 4, int(sat_on[k] * 400 / CH)), 3, rk, -1)
            cv2.imwrite(os.path.join(OUT_DIR, f"floor_{idx:04d}.jpg"), ov_big, [int(cv2.IMWRITE_JPEG_QUALITY), 82])
            cv2.imwrite(os.path.join(OUT_DIR, f"depth_{idx:04d}.jpg"), cv2.resize(dcol, (512, 400)), [int(cv2.IMWRITE_JPEG_QUALITY), 80])

        ft = cv2.resize(ov, (256, 200), interpolation=cv2.INTER_AREA)
        dt = cv2.resize(dcol, (256, 200), interpolation=cv2.INTER_AREA)
        for tile in (ft, dt):
            cv2.line(tile, (0, 0), (0, 200), (40, 50, 65), 1)
            cv2.rectangle(tile, (6, 6), (86, 24), (10, 14, 20), -1)
            cv2.putText(tile, LABELS[yv], (10, 19), cv2.FONT_HERSHEY_SIMPLEX, 0.42, (255, 225, 100), 1, cv2.LINE_AA)
        f_tiles.append(ft); d_tiles.append(dt)

    cv2.imwrite(os.path.join(OUT_DIR, f"floor360_{idx:04d}.jpg"), np.hstack(f_tiles), [int(cv2.IMWRITE_JPEG_QUALITY), 82])
    cv2.imwrite(os.path.join(OUT_DIR, f"depth360_{idx:04d}.jpg"), np.hstack(d_tiles), [int(cv2.IMWRITE_JPEG_QUALITY), 80])

    acik_c = np.argwhere(grid < -0.7); eng_c = np.argwhere(grid > 0.8)
    kare_verileri.append(dict(
        i=idx, t=round(r["t"] - KAYIT_ROWS[0]["t"], 2), sol=sol, sag=sag,
        x=round(x, 3), z=round(z, 3), yaw=round(yaw, 1),
        en_yakin=round(en_yakin, 2), fren=en_yakin < 0.55, yavasla=en_yakin < 0.80,
        bulanik=bg["bulanik"], durgun_net=bg["durgun_net"], blur_sebep=bg["sebep"],
        sad=bg["sad"], tenengrad=bg["tenengrad"],
        kaynak=kaynak, xf_nokta=len(feat["lon"]), xf_eslesme=eslesme,
        pnp_inl=pnp_inl, harita3d=len(harita_P),
        dino_sim=dino_sim, dino_match=dino_match,
        gorulen=gorulen, ar_hata_cm=ar_hata_cm, ar_hata_deg=ar_hata_deg,
        frontier=front, radar=radar_360,
        acik=(acik_c[:, [1, 0]] - HALF).tolist() if len(acik_c) else [],
        engel=(eng_c[:, [1, 0]] - HALF).tolist() if len(eng_c) else [],
    ))

# Dolu 3B RGB mesh dosyasini kaydet (WebGL aninda yukler!)
mesh_arr = np.vstack(mesh_tris).astype(np.float32) if mesh_tris else np.zeros((0, 6), np.float32)
mesh_arr.tofile(os.path.join(OUT_DIR, "mesh3d.bin"))

ev_list = [[int(q["id"]), round(q["x"], 2), round(q["z"], 2)] for q in EV_RAW]
json.dump(dict(ev=ev_list, hc=MAP_HC, iz=iz, mesh_verts=len(mesh_arr), kareler=kare_verileri),
          open(os.path.join(OUT_DIR, "sonuc.json"), "w", encoding="utf-8"))

m0_all = [x for x in ar_gt_list if x[1] == 0]
m0_ret = [x for x in m0_all if x[0] >= 70]
print(f"Sure: {time.time()-t_start:.1f}s | Dinamik maske (<50cm) ort: {din_mask.sure_ms_top/max(1,din_mask.n_hareket):.3f} ms/kare")
print(f"Maskelenen piksel orani (SOL/ON/SAG/ARKA): {[round(float(din_mask.maske[v].mean())*100, 1) for v in range(4)]}%")
print(f"3B Dolu RGB Mesh: {len(mesh_arr)//3} ucgen ({len(mesh_poses)} anahtar kare, {mesh_arr.nbytes/1e6:.2f} MB) | LC={lc_count}")
if m0_all: print(f"Marker 0 tum medyan: {np.median([x[2] for x in m0_all]):.1f} cm")
if m0_ret: print(f"Marker 0 donus medyan: {np.median([x[2] for x in m0_ret]):.1f} cm")
print("TAMAMLANDI!", flush=True)
