"""1. geçiş: 30 Kasım oda kaydını canlı paneldeki hatla kare kare işler.

Hat (tools/canli_panel/sunucu.py ile aynı kurallar): DAv2 derinlik + zemin kalibrasyonu, XFeat 360 yön,
kuşbakışı zemin akışıyla ilerleme, gövde maskesi, ArUco çapası, DINOv2-GeM hafıza, CSM, çift katmanlı 2B harita.
Fark: ArUco her karede burada aranır (Jetson kaydında ~2,5 Hz), canlıdaki otonom/öneri kısmı yok.
Ek olarak yalnız-görsel-odometri (işaret düzeltmesi olmadan) konumu da paralel tutulur.

Çıktılar (tools/sunum/cikti): kareler.json, veriler.npz, 4 video, durgun kareler.
"""
import json
import math
import os
import sys
import time
from collections import deque

import cv2
import numpy as np
import torch
import torch.nn.functional as F
from transformers import AutoModelForDepthEstimation

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from hat import hat  # noqa: E402
import aruco_bulucu  # noqa: E402
import teta_geometri as teta  # noqa: E402
from kayit import Kayit  # noqa: E402
from gorsel import CIKTI, Video, Anonim, esdik_lut, yon_esdik, yazi  # noqa: E402

DEV = "cuda" if torch.cuda.is_available() else "cpu"
CW, CH = hat.CW, hat.CH
VIEWS = hat.VIEWS
KAMS = hat.KAMS
ISIN_V = hat.ISIN_V
ETIKET = {-90: "Sol", 0: "Ön", 90: "Sağ", 180: "Arka"}
PG, PY = 1344, 448  # 360 açılım boyutu (±60°)
DURGUN_KARELER = [0, 270, 455, 705, 900]
# Hareket eşiği: canlı panel kare atlayarak (~5-10 kare/sn) çalıştığı için 1,35 kullanıyor.
# Kayıt 15 kare/sn ardışık işlenince iki kare arası fark küçülüyor. Bu kayıtta ölçülen (64x36 gri ortalama fark):
# duran robot %99 <= 0,13, ileri (PWM 153) %5 >= 0,53, yerinde dönüş ortanca 5,8 -> eşik 0,30.
HAREKET_ESIGI = 0.30

class Modeller:
    def __init__(self):
        self.d = AutoModelForDepthEstimation.from_pretrained("depth-anything/Depth-Anything-V2-Small-hf").to(DEV).eval()
        self.mean = torch.tensor([0.485, 0.456, 0.406], device=DEV).view(1, 3, 1, 1)
        self.std = torch.tensor([0.229, 0.224, 0.225], device=DEV).view(1, 3, 1, 1)
        self.xf = torch.hub.load("verlab/accelerated_features", "XFeat", pretrained=True, top_k=240, trust_repo=True, verbose=False)
        self.xf.dev = torch.device(DEV)
        self.xf.net = self.xf.net.to(DEV).eval()

    @torch.no_grad()
    def dav2_gem(self, pens):
        arr = np.stack([cv2.cvtColor(cv2.resize(im, (252, 252), interpolation=cv2.INTER_AREA), cv2.COLOR_BGR2RGB) for im in pens], 0)
        x = (torch.from_numpy(arr).to(DEV, dtype=torch.float32).permute(0, 3, 1, 2) / 255.0 - self.mean) / self.std
        out = self.d(pixel_values=x, output_hidden_states=True)
        dep = F.interpolate(out.predicted_depth.unsqueeze(1), size=(CH, CW), mode="bicubic", align_corners=False).squeeze(1)
        hs = out.hidden_states[-1][:, 1:, :]
        gf = F.normalize((F.relu(hs).pow(3).mean(dim=1) + 1e-6).pow(1.0 / 3.0), dim=-1)
        g360 = F.normalize(gf.mean(dim=0), dim=-1)
        return dep.cpu().numpy().astype(np.float32), g360.cpu().numpy().astype(np.float32), hs.cpu().numpy()

    @torch.no_grad()
    def xfeat(self, pens, maskeler):
        """sunucu.py _xfeat ile aynı; ek olarak her ışının yüz/piksel bilgisi."""
        arr = np.stack([cv2.cvtColor(im, cv2.COLOR_BGR2RGB) for im in pens], 0)
        t = torch.from_numpy(arr).to(DEV, dtype=torch.float32).permute(0, 3, 1, 2) / 255.0
        outs = self.xf.detectAndCompute(t, top_k=220)
        rays, descs, yer = [], [], []
        for vi, (yv, o) in enumerate(zip(VIEWS, outs)):
            xy = o["keypoints"].cpu().numpy()
            desc = o["descriptors"].cpu().numpy().astype(np.float32)
            kam = KAMS[yv]
            gm = maskeler[vi]
            for ki in range(len(xy)):
                u, v = float(xy[ki, 0]), float(xy[ki, 1])
                ui, vpx = int(round(u)), int(round(v))
                if not (2 <= ui < CW - 2 and 2 <= vpx < CH - 2) or gm[vpx, ui]:
                    continue
                a = (u + 0.5 - kam.cx) / kam.f
                b = (v + 0.5 - kam.cy) / kam.f
                ray = kam.R @ np.array([a, b, 1.0])
                ray /= np.linalg.norm(ray)
                if math.degrees(math.asin(max(-1.0, min(1.0, float(ray[1]))))) < -8.0:
                    continue
                rays.append(ray.astype(np.float32))
                descs.append(desc[ki])
                yer.append((vi, ui, vpx))
        if not rays:
            return {"rays": np.zeros((0, 3), np.float32), "desc": np.zeros((0, 64), np.float32), "yer": []}
        return {"rays": np.array(rays, np.float32), "desc": np.array(descs, np.float32), "yer": yer}


def eslestir(fa, fb, esik=0.80):
    if len(fa["desc"]) < 10 or len(fb["desc"]) < 10:
        return np.zeros(0, int), np.zeros(0, int)
    s = fa["desc"] @ fb["desc"].T
    i1 = s.argmax(1)
    i2 = s.argmax(0)
    ok = (i2[i1] == np.arange(len(i1))) & (s[np.arange(len(i1)), i1] > esik)
    ia = np.nonzero(ok)[0]
    return ia, i1[ia]


def yaw_farki(fa, fb):
    """sunucu.py: 360 dairesel medyan; (dy_deg, eşleşme, kullanılan çiftler)."""
    ia, ib = eslestir(fa, fb)
    if len(ia) < 10:
        return None, len(ia), (ia[:0], ib[:0])
    r0, r1 = fa["rays"][ia], fb["rays"][ib]
    okl = (np.abs(r0[:, 1]) < 0.75) & (np.abs(r1[:, 1]) < 0.75)
    if okl.sum() < 8:
        return None, len(ia), (ia[:0], ib[:0])
    d_a = (np.arctan2(r0[okl, 0], r0[okl, 2]) - np.arctan2(r1[okl, 0], r1[okl, 2]) + math.pi) % (2 * math.pi) - math.pi
    return math.degrees(float(np.median(d_a))), len(ia), (ia[okl], ib[okl])


def pca_renk(hs):
    """DINOv2 yama öznitelikleri (4, 324, 384) -> ortak PCA ile 4 renkli yüz (256x256)."""
    X = hs.reshape(-1, hs.shape[-1]).astype(np.float64)
    X = X - X.mean(0)
    _, _, vt = np.linalg.svd(X, full_matrices=False)
    P = X @ vt[:3].T
    lo, hi = np.percentile(P, 2, 0), np.percentile(P, 98, 0)
    P = np.clip((P - lo) / (hi - lo + 1e-9), 0, 1)
    n = int(round(math.sqrt(hs.shape[1])))
    yuzler = []
    for vi in range(hs.shape[0]):
        im = (P[vi * hs.shape[1]:(vi + 1) * hs.shape[1]].reshape(n, n, 3) * 255).astype(np.uint8)
        yuzler.append(cv2.resize(im[..., ::-1], (CW, CH), interpolation=cv2.INTER_CUBIC))
    return yuzler


def derinlik_renk(Z, dm):
    inv = np.clip((1.0 / np.clip(Z, 0.25, 4.5) - 1.0 / 4.5) / (1.0 / 0.25 - 1.0 / 4.5), 0.0, 1.0)
    d = cv2.applyColorMap((np.power(inv, 0.55) * 255.0).astype(np.uint8), cv2.COLORMAP_INFERNO)
    d[dm] = (d[dm].astype(np.float32) * 0.25).astype(np.uint8)
    return d


def zemin_boya(pen, acik, eA, eB, ust, dm):
    ov = pen.copy()
    mr = np.zeros_like(ov)
    mr[acik] = (90, 200, 80)
    mr[eA] = (60, 60, 235)
    mr[eB] = (30, 150, 255)
    boy = acik | eA | eB
    ov[boy] = cv2.addWeighted(ov, 0.5, mr, 0.5, 0)[boy]
    ov[dm] = (ov[dm].astype(np.float32) * 0.35 + np.array([70, 30, 60], np.float32) * 0.65).astype(np.uint8)
    return ov


def isaret_ciz(pan, ar_list, gen, yuk):
    """360 açılımda görülen işaretleri çerçeve + uzaklıkla gösterir."""
    yazilar = []
    for a in ar_list:
        uv = yon_esdik([[a["x"], a["y"], a["z"]]], gen, yuk)[0]
        d3 = math.sqrt(a["x"] ** 2 + a["y"] ** 2 + a["z"] ** 2)
        yar = math.degrees(math.atan(0.09 / max(d3, 0.2))) / 360.0 * gen * 1.25
        u, v = int(uv[0]), int(uv[1])
        renk = (60, 200, 255) if not a.get("belirsiz") else (150, 150, 150)
        cv2.rectangle(pan, (int(u - yar), int(v - yar)), (int(u + yar), int(v + yar)), renk, 2, cv2.LINE_AA)
        yazilar.append((int(u - yar), int(v + yar + 4), f"M{a['id']} · {a['mesafe']:.2f} m".replace(".", ","), 15, (20, 20, 20), True, (60, 200, 255)))
    return yazilar


def main():
    if os.path.exists(hat.EGO_MASK_DOSYA):
        os.remove(hat.EGO_MASK_DOSYA)
    k = Kayit()
    N = min(len(k), int(os.environ.get("SINIR", len(k))))
    print("kare:", N, "cihaz:", DEV, flush=True)
    M = Modeller()
    anon = Anonim(DEV)
    pan_m1, pan_m2 = esdik_lut(PG, PY)

    h_kam = 0.180
    bev_m1, bev_m2, halka_base, l_vi, l_u, l_v = hat.bev_lut_kur(h_kam)
    din_mask = hat.SafDonusGovdeMaskesi()

    # hibrit konum (canlı hat) ve yalnız görsel odometri
    x = z = yaw = 0.0
    xo = zo = yawo = 0.0
    grid_A = np.zeros((hat.MAP_N, hat.MAP_N), np.float32)
    grid_B = np.zeros((hat.MAP_N, hat.MAP_N), np.float32)
    bev_statik = np.zeros((hat.BEV_N, hat.BEV_N), np.float32)
    n_har, bev_kilitli = 0, False
    prev_feat = prev_bev = prev_sm = prev_gri = None
    ev_map, ar_aday = {}, {}
    hafiza = []
    feat_gecmis = deque(maxlen=12)
    en_iyi_xf = (0.0, None)

    v_gezi = Video("gezi_360.mp4", PG, PY)
    v_der = Video("derinlik.mp4", 1024, 768, crf=28)
    v_yon = Video("yon_xfeat.mp4", PG, PY + 96)
    v_bev = Video("kusbakisi.mp4", 928, 464)

    kayitlar = []
    gemler = np.zeros((N, 384), np.float32)
    kisi = np.zeros((N, anon.EY // 2, anon.EG // 2), bool)
    harita_paket = []
    t_bas = time.time()

    for i in range(N):
        bgr = k.bgr(i)
        gri = cv2.cvtColor(bgr, cv2.COLOR_BGR2GRAY)
        mk = anon.maske_esdik(bgr)
        kisi[i] = cv2.resize(mk, (anon.EG // 2, anon.EY // 2), interpolation=cv2.INTER_NEAREST) > 0
        gbgr = anon.uygula(bgr, mk)  # gösterim için kişiler bulanık

        cur_sm = cv2.resize(gri, (64, 36), interpolation=cv2.INTER_AREA).astype(np.float32)
        vis_sad = float(np.mean(np.abs(cur_sm - prev_sm))) if prev_sm is not None else 5.0
        vis_har = vis_sad >= HAREKET_ESIGI
        prev_sm = cur_sm

        pens = [cv2.remap(bgr, KAMS[y]._m1, KAMS[y]._m2, cv2.INTER_LINEAR, borderMode=cv2.BORDER_CONSTANT, borderValue=0) for y in VIEWS]
        gpens = [cv2.remap(gbgr, KAMS[y]._m1, KAMS[y]._m2, cv2.INTER_LINEAR, borderMode=cv2.BORDER_CONSTANT, borderValue=0) for y in VIEWS]
        cur_bev = cv2.remap(gri, bev_m1, bev_m2, cv2.INTER_LINEAR, borderMode=cv2.BORDER_CONSTANT, borderValue=0)

        alg = k.algilama(i)
        bulanik = bool(alg.get("bulanik", False))
        ar_list = aruco_bulucu.bul(gri)
        t_s = k.t_ms(i) / 1000.0

        # 1) DAv2 + DINOv2-GeM + zemin kalibrasyonu
        dps, gem, hs = M.dav2_gem(pens)
        gemler[i] = gem
        Zv, acik_v, eng_v, eA_v, eB_v, ust_v, ucan_v = [], [], [], [], [], [], []
        for vi, yv in enumerate(VIEWS):
            ar_obs = []
            for a in ar_list:
                if a.get("belirsiz") or a["mesafe"] > 2.0 or a["mesafe"] < 0.25 or a.get("kenar_px", 0) < 22:
                    continue
                cp = KAMS[yv].R.T @ np.array([a["x"], a["y"], a["z"]])
                if cp[2] > 0.25:
                    u = int(round(KAMS[yv].cx + KAMS[yv].f * cp[0] / cp[2]))
                    vp = int(round(KAMS[yv].cy + KAMS[yv].f * cp[1] / cp[2]))
                    if 8 <= u < CW - 8 and 8 <= vp < CH - 8:
                        ar_obs.append((float(np.median(dps[vi][vp - 3:vp + 4, u - 3:u + 4])), float(cp[2])))
            r = hat.zemin_kalibre(dps[vi], ISIN_V[yv], din_mask.maske[vi], h_kam, ar_obs=ar_obs)
            for lst, val in zip((Zv, acik_v, eng_v, eA_v, eB_v, ust_v, ucan_v), r):
                lst.append(val)

        # 2) XFeat 360 yön
        feat = M.xfeat(pens, din_mask.maske)
        dy_deg, eslesme, ciftler = 0.0, 0, None
        dy_ham = None
        if prev_feat is not None:
            dy_ham, eslesme, ciftler = yaw_farki(prev_feat, feat)
            if dy_ham is not None:
                dy_deg = dy_ham
                if abs(dy_deg) < 60.0 and (vis_har or abs(dy_deg) > 0.85):
                    yaw = (yaw + dy_deg + 180.0) % 360.0 - 180.0
                    yawo = (yawo + dy_deg + 180.0) % 360.0 - 180.0
                elif not vis_har:
                    dy_deg = 0.0

        # 3) Kuşbakışı zemin akışı ile ilerleme
        mask_bev = halka_base.copy()
        if n_har >= 8:
            mask_bev[bev_statik > 0.78] = 0
        acik_stack = np.stack(acik_v, 0)
        ok_lut = l_vi >= 0
        fl = np.zeros((hat.BEV_N, hat.BEV_N), bool)
        fl[ok_lut] = acik_stack[l_vi[ok_lut], l_v[ok_lut], l_u[ok_lut]]
        if (mask_bev & (fl.astype(np.uint8) * 255)).sum() > 1800 * 255:
            mask_bev[~fl] = 0
        bev_inl, bev_pts, bev_adim, dx_l, dz_l = 0, None, 0.0, 0.0, 0.0
        kaynak = "xfeat+bev"
        if prev_bev is not None:
            rb = hat.bev_ceviri(prev_bev, cur_bev, mask_bev, dy_deg)
            if rb is not None:
                ddx, ddz, bev_inl, bp0, bp1 = rb
                bev_pts = (bp0, bp1)
                adim = math.hypot(ddx, ddz)
                if vis_har and 0.006 < adim < 0.42:
                    bev_adim, dx_l, dz_l = adim, ddx, ddz
                    ym = math.radians(yaw - 0.5 * dy_deg)
                    x += ddx * math.cos(ym) + ddz * math.sin(ym)
                    z += -ddx * math.sin(ym) + ddz * math.cos(ym)
                    ymo = math.radians(yawo - 0.5 * dy_deg)
                    xo += ddx * math.cos(ymo) + ddz * math.sin(ymo)
                    zo += -ddx * math.sin(ymo) + ddz * math.cos(ymo)
                    if (not bev_kilitli) and (0.025 < adim < 0.30) and (abs(dy_deg) < 3.5):
                        n_har += 1
                        al = 1.0 / n_har
                        bev_statik = (1 - al) * bev_statik + al * (np.abs(cur_bev.astype(np.float32) - prev_bev.astype(np.float32)) < 2.5).astype(np.float32)
                        if n_har >= 14:
                            bev_kilitli = True

        if prev_gri is not None and not bulanik:
            din_mask.saf_donus_oyla(prev_gri, gri, dy_deg, eslesme, bev_adim)
        prev_gri = gri

        # 4) ArUco çapası (canlı kural; zaman kayıttan)
        duzeltme = None
        for a in ar_list:
            iid = int(a["id"])
            if a.get("belirsiz") or a["mesafe"] > 2.2 or a["mesafe"] < 0.25 or a.get("kenar_px", 0) < 22:
                continue
            if a["mesafe"] <= 1.90 and not bulanik:
                m_rob = hat.Poz2(a["x"], a["z"], a["aci"])
                w_m = hat.Poz2(x, z, math.radians(yaw)).sonra(m_rob)
                if iid not in ev_map:
                    ad = ar_aday.get(iid)
                    if ad and (t_s - ad["t"] < 5.0) and math.hypot(w_m.x - ad["x"], w_m.z - ad["z"]) < 0.22:
                        ad["n"] += 1
                        ad["t"] = t_s
                        ad["xs"].append(w_m.x); ad["zs"].append(w_m.z); ad["as"].append(w_m.aci)
                        if ad["n"] >= 6:
                            ev_map[iid] = hat.Poz2(float(np.median(ad["xs"])), float(np.median(ad["zs"])), float(np.median(ad["as"])))
                    else:
                        ar_aday[iid] = {"n": 1, "t": t_s, "x": w_m.x, "z": w_m.z, "xs": [w_m.x], "zs": [w_m.z], "as": [w_m.aci]}
                else:
                    r_ev = ev_map[iid].sonra(m_rob.ters())
                    y_ev = (math.degrees(r_ev.aci) + 180.0) % 360.0 - 180.0
                    d_err = math.hypot(r_ev.x - x, r_ev.z - z)
                    a_err = abs(hat.aci_fark_deg(y_ev, yaw))
                    if duzeltme is None:
                        duzeltme = {"id": iid, "x": r_ev.x, "z": r_ev.z, "yaw": y_ev, "d_err": d_err, "a_err": a_err}
                    if d_err > 0.02 or a_err > 1.2:
                        w_a = 0.14 if a["mesafe"] <= 1.4 else 0.06
                        x = (1 - w_a) * x + w_a * r_ev.x
                        z = (1 - w_a) * z + w_a * r_ev.z
                        yaw = (yaw + w_a * hat.aci_fark_deg(y_ev, yaw) + 180.0) % 360.0 - 180.0
                    kaynak = f"hibrit(M{iid})"

        # 5) DINOv2-GeM hafıza
        dino_sim, haf_es = 0.0, -1
        if hafiza:
            adaylar = hafiza[:-2] if len(hafiza) >= 5 else hafiza
            eni = max(adaylar, key=lambda n: float(np.dot(gem, n["gem"])))
            sv = float(np.dot(gem, eni["gem"]))
            dino_sim = sv
            if sv >= 0.72:
                haf_es = eni["kare"]
        if (not bulanik) and abs(dy_deg) < 4.5:
            if not hafiza or all((math.hypot(x - n["x"], z - n["z"]) >= 0.35) or
                                 (math.hypot(x - n["x"], z - n["z"]) >= 0.18 and abs(hat.aci_fark_deg(yaw, n["yaw"])) >= 45.0)
                                 for n in hafiza):
                hafiza.append({"kare": i, "x": x, "z": z, "yaw": yaw, "gem": gem})

        # 6) Radar + CSM + 2B harita
        harita_izin = (not bulanik) and abs(dy_deg) < 4.0
        dyA, radar_A = [], []
        for vi, yv in enumerate(VIEWS):
            dA, _ = hat.sutun_mesafeleri(Zv[vi], acik_v[vi], eA_v[vi])
            dyA.append((vi, yv, dA))
            kol = np.linspace(-45.0, 45.0, len(dA))
            for jj in range(0, len(dA), 2):
                da = float(dA[jj])
                if math.isfinite(da) and 0.28 <= da <= 1.55:
                    radar_A.append([float(yv + kol[jj]), da])
        csm_ok = False
        if harita_izin and vis_har:
            x, z, yaw, csm_ok = hat.csm_duzelt(grid_A, x, z, yaw, radar_A)
            if csm_ok:
                kaynak += "+csm"
        if harita_izin:
            for vi, yv, dA in dyA:
                hat.harita_guncelle_cift(grid_A, grid_B, x, z, yaw, Zv[vi], acik_v[vi], eA_v[vi], eB_v[vi], dA, offset_deg=float(yv))
        free_m, occ_A, occ_B = hat.harita_temizle_cift(grid_A, grid_B)
        harita_paket.append(np.packbits(np.stack([free_m, occ_A, occ_B]).reshape(-1)))

        kayitlar.append({
            "i": i, "t": k.t_ms(i), "pwm": k.motor_pwm(i), "bulanik": bulanik, "har": bool(vis_har),
            "dy": round(dy_deg, 3), "dy_ham": None if dy_ham is None else round(dy_ham, 3), "es": int(eslesme),
            "bev_inl": int(bev_inl), "adim": round(bev_adim, 4), "dxl": round(dx_l, 4), "dzl": round(dz_l, 4),
            "x": round(x, 4), "z": round(z, 4), "yaw": round(yaw, 3),
            "xo": round(xo, 4), "zo": round(zo, 4), "yawo": round(yawo, 3),
            "kaynak": kaynak, "aruco": ar_list, "duz": duzeltme,
            "dino": round(dino_sim, 4), "haf_es": haf_es, "maske_kilit": bool(din_mask.kilitli),
        })

        # ---------------- görseller
        pan = cv2.remap(gbgr, pan_m1, pan_m2, cv2.INTER_LINEAR)
        g1 = pan.copy()
        yaz = isaret_ciz(g1, [a for a in ar_list if a["mesafe"] <= 3.0], PG, PY)
        yaz.append((14, 12, f"{k.t_ms(i) / 1000:5.1f} sn", 17, (255, 255, 255), True, (25, 25, 25, 170)))
        for ad_, lon in (("ön", 0), ("sağ", 90), ("arka", 180), ("sol", -90)):
            uu = int((lon / 360 + 0.5) * PG) % PG
            yaz.append((max(4, min(PG - 50, uu - 14)), PY - 30, ad_, 14, (255, 255, 255), False, (25, 25, 25, 150)))
        v_gezi.yaz(yazi(g1, yaz))

        # derinlik videosu: 3 satır x 4 yüz
        sat1, sat2, sat3 = [], [], []
        for vi, yv in enumerate(VIEWS):
            dm = din_mask.maske[vi]
            sat1.append(gpens[vi].copy())
            sat2.append(zemin_boya(gpens[vi], acik_v[vi], eA_v[vi], eB_v[vi], ust_v[vi], dm))
            sat3.append(derinlik_renk(Zv[vi], dm))
        der = np.vstack([np.hstack(sat1), np.hstack(sat2), np.hstack(sat3)])
        yz = []
        for vi, yv in enumerate(VIEWS):
            yz.append((vi * 256 + 8, 6, ETIKET[yv], 14, (255, 255, 255), True, (25, 25, 25, 160)))
        v_der.yaz(yazi(der, yz))

        # XFeat yön videosu
        g3 = pan.copy()
        if ciftler is not None and len(ciftler[0]):
            p0 = yon_esdik(prev_feat["rays"][ciftler[0]], PG, PY)
            p1 = yon_esdik(feat["rays"][ciftler[1]], PG, PY)
            for (a0, b0), (a1, b1) in zip(p0, p1):
                if abs(a0 - a1) > PG / 2:
                    continue
                cv2.line(g3, (int(a0), int(b0)), (int(a1), int(b1)), (0, 220, 255), 2, cv2.LINE_AA)
                cv2.circle(g3, (int(a1), int(b1)), 3, (0, 220, 255), -1, cv2.LINE_AA)
        alt = np.full((96, PG, 3), 248, np.uint8)
        g3 = np.vstack([g3, alt])
        # pusula
        cx_, cy_ = 60, PY + 48
        cv2.circle(g3, (cx_, cy_), 38, (200, 200, 200), 2, cv2.LINE_AA)
        a_ = math.radians(yawo)
        cv2.line(g3, (cx_, cy_), (int(cx_ + 34 * math.sin(a_)), int(cy_ - 34 * math.cos(a_))), (40, 110, 230), 3, cv2.LINE_AA)
        dytxt = f"{dy_deg:+.1f}°".replace(".", ",")
        v_yon.yaz(yazi(g3, [
            (115, PY + 14, f"Bu karede dönüş: {dytxt}", 22, (30, 30, 30), True, None),
            (115, PY + 52, f"{eslesme} nokta eşleşti · toplam yön {yawo:+.0f}°", 18, (90, 90, 90), False, None),
            (14, 12, f"{k.t_ms(i) / 1000:5.1f} sn", 17, (255, 255, 255), True, (25, 25, 25, 170)),
        ]))

        # kuşbakışı videosu
        on = cv2.resize(gpens[1], (464, 464), interpolation=cv2.INTER_LINEAR)
        bb = cv2.cvtColor(cur_bev, cv2.COLOR_GRAY2BGR)
        used = mask_bev > 0
        bb[used] = (bb[used].astype(np.float32) * 0.7 + np.array([90, 200, 110], np.float32) * 0.3).astype(np.uint8)
        bb[~used] = (bb[~used].astype(np.float32) * 0.35).astype(np.uint8)
        bb = cv2.resize(bb, (464, 464), interpolation=cv2.INTER_LINEAR)
        sk = 464 / hat.BEV_N
        if bev_pts is not None:
            for (x0p, y0p), (x1p, y1p) in zip(bev_pts[0][::2], bev_pts[1][::2]):
                pa = (int(x1p * sk), int(y1p * sk))
                pb = (int((x1p + 4 * (x1p - x0p)) * sk), int((y1p + 4 * (y1p - y0p)) * sk))
                cv2.arrowedLine(bb, pa, pb, (0, 220, 255), 1, cv2.LINE_AA, tipLength=0.3)
        c = 232
        cv2.circle(bb, (c, c), int(0.13 * hat.PX_M * sk), (255, 160, 60), 2, cv2.LINE_AA)
        cv2.arrowedLine(bb, (c, c), (c, c - 40), (255, 160, 60), 2, cv2.LINE_AA, tipLength=0.3)
        kb = np.hstack([on, bb])
        adim_txt = f"{bev_adim * 100:.1f} cm".replace(".", ",") if bev_adim > 0 else "duruyor"
        v_bev.yaz(yazi(kb, [
            (10, 8, "Ön kamera", 15, (255, 255, 255), True, (25, 25, 25, 160)),
            (474, 8, "Zemin, kuşbakışı (1 piksel = 1 cm)", 15, (255, 255, 255), True, (25, 25, 25, 160)),
            (474, 430, f"Bu karede ilerleme: {adim_txt} · {bev_inl} nokta", 15, (255, 255, 255), True, (25, 25, 25, 170)),
        ]))

        # durgun kareler
        feat_gecmis.append((i, feat, pan))
        if len(feat_gecmis) >= 11:
            i0, f0, p_0 = feat_gecmis[-11]
            dsum = sum(r["dy"] for r in kayitlar[i0 + 1:i + 1])
            if 22.0 <= abs(dsum) <= 40.0:
                ia, ib = eslestir(f0, feat)
                if len(ia) > en_iyi_xf[0]:
                    en_iyi_xf = (len(ia), (i0, i, p_0.copy(), pan.copy(), yon_esdik(f0["rays"][ia], PG, PY), yon_esdik(feat["rays"][ib], PG, PY), dsum))
        if i in DURGUN_KARELER:
            ad = f"kare{i:04d}"
            cv2.imwrite(os.path.join(CIKTI, f"{ad}_ham.jpg"), gbgr, [cv2.IMWRITE_JPEG_QUALITY, 90])
            cv2.imwrite(os.path.join(CIKTI, f"{ad}_360.jpg"), pan, [cv2.IMWRITE_JPEG_QUALITY, 90])
            cv2.imwrite(os.path.join(CIKTI, f"{ad}_kup.jpg"), np.hstack(sat1), [cv2.IMWRITE_JPEG_QUALITY, 90])
            cv2.imwrite(os.path.join(CIKTI, f"{ad}_zemin.jpg"), np.hstack(sat2), [cv2.IMWRITE_JPEG_QUALITY, 90])
            cv2.imwrite(os.path.join(CIKTI, f"{ad}_derinlik.jpg"), np.hstack(sat3), [cv2.IMWRITE_JPEG_QUALITY, 90])
            cv2.imwrite(os.path.join(CIKTI, f"{ad}_dino.jpg"), np.hstack(pca_renk(hs)), [cv2.IMWRITE_JPEG_QUALITY, 90])
            cv2.imwrite(os.path.join(CIKTI, f"{ad}_bev.jpg"), kb, [cv2.IMWRITE_JPEG_QUALITY, 90])

        prev_feat, prev_bev = feat, cur_bev
        if i % 50 == 0:
            el = time.time() - t_bas
            print(f"{i}/{N} {el:.0f}s x={x:+.2f} z={z:+.2f} yaw={yaw:+.1f} | odo {xo:+.2f} {zo:+.2f} {yawo:+.1f} | ev={list(ev_map)} kaynak={kaynak}", flush=True)

    for v in (v_gezi, v_der, v_yon, v_bev):
        v.kapat()

    if en_iyi_xf[1] is not None:
        i0, i1, pa, pb, u0, u1, dsum = en_iyi_xf[1]
        st = np.vstack([pa, np.full((24, PG, 3), 255, np.uint8), pb])
        off = PY + 24
        for (a0, b0), (a1, b1) in zip(u0, u1):
            if abs(a0 - a1) > PG / 2:
                continue
            cv2.line(st, (int(a0), int(b0)), (int(a1), int(b1 + off)), (0, 200, 255), 1, cv2.LINE_AA)
            cv2.circle(st, (int(a0), int(b0)), 3, (0, 200, 255), -1, cv2.LINE_AA)
            cv2.circle(st, (int(a1), int(b1 + off)), 3, (0, 200, 255), -1, cv2.LINE_AA)
        cv2.imwrite(os.path.join(CIKTI, "xfeat_eslesme.jpg"), st, [cv2.IMWRITE_JPEG_QUALITY, 90])
        json.dump({"kare0": i0, "kare1": i1, "eslesme": en_iyi_xf[0], "donus_deg": dsum}, open(os.path.join(CIKTI, "xfeat_eslesme.json"), "w"))

    ev = {str(kk): [p.x, p.z, p.aci] for kk, p in ev_map.items()}
    json.dump({"kareler": kayitlar, "ev": ev, "hafiza": [[n["kare"], n["x"], n["z"], n["yaw"]] for n in hafiza]},
              open(os.path.join(CIKTI, "kareler.json"), "w", encoding="utf-8"))
    np.savez_compressed(os.path.join(CIKTI, "veriler.npz"), gem=gemler, kisi=kisi, harita=np.stack(harita_paket),
                        grid_A=grid_A, grid_B=grid_B)
    print("bitti", time.time() - t_bas, flush=True)


if __name__ == "__main__":
    main()
