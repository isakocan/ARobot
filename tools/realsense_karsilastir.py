#!/usr/bin/env python3
"""Theta S (Depth Anything V2 Small + zemin_kalibre) vs Intel RealSense D435 (gercek mm) karsilastirma & kalibrasyon.

- Jetson :8080 (Theta S tek kare) + Jetson :8082 (RealSense D435 16-bit mm + RGB) senkron ceker.
- XFeat ile RealSense RGB <-> Theta S ON 0° goruntusunu otomatik piksel-piksel eslestirir (ArUco veya manuel hizalama gerektirmez!).
- Mesafe bantlarina gore (0.3-0.8 m, 0.8-1.5 m, 1.5-2.5 m, 2.5-4.0 m) gercek cm hatasini raporlar.
- Kamera yuksekligi (h_kam) ve egimi (pitch) icin en dusuk hatali kalibrasyon degerlerini bulur.
"""

import base64
import json
import math
import os
import subprocess
import sys
import urllib.request

import cv2
import numpy as np
import torch
import torch.nn.functional as F
from transformers import AutoModelForDepthEstimation

HERE = os.path.dirname(os.path.abspath(__file__))
REPO_ROOT = os.path.abspath(os.path.join(HERE, ".."))
sys.path.insert(0, os.path.join(REPO_ROOT, "robot", "jetson", "surus_koprusu"))
sys.path.insert(0, os.path.join(REPO_ROOT, "tools", "canli_panel"))
import teta_geometri as teta

ROBOT_HOST = os.environ.get("ROBOT_HOST", "172.30.20.6")
OUT_DIR = os.path.join(REPO_ROOT, "scratch_realsense")
DEVICE = "mps" if torch.backends.mps.is_available() else "cpu"


def theta_kare_cek(host):
    """Jetson MJPEG akisindan anlik tek Theta S JPEG karesi ceker."""
    req = urllib.request.Request(f"http://{host}:8080/goruntu.mjpg?fps=15")
    with urllib.request.urlopen(req, timeout=8.0) as resp:
        buf = b""
        while len(buf) < 2000000:
            ch = resp.read(32768)
            if not ch:
                break
            buf += ch
            s = buf.find(b"\xff\xd8")
            if s != -1:
                e = buf.find(b"\xff\xd9", s + 2)
                if e != -1:
                    im = cv2.imdecode(np.frombuffer(buf[s:e + 2], np.uint8), cv2.IMREAD_COLOR)
                    if im is not None:
                        return im
    raise RuntimeError("Theta S karesi alinamadi")


def realsense_paket_cek(host):
    """Once dogrudan :8082 dener; EDUROAM port 8082'yi keserse SSH uzerinden Jetson 127.0.0.1:8082'den alir."""
    raw = None
    try:
        with urllib.request.urlopen(f"http://{host}:8082/api/rs/paket", timeout=2.5) as r:
            raw = r.read().decode("utf-8")
    except Exception:
        raw = subprocess.check_output(
            ["ssh", "-o", "ConnectTimeout=5", "jetson",
             "python3 -c 'import urllib.request; print(urllib.request.urlopen(\"http://127.0.0.1:8082/api/rs/paket\", timeout=10).read().decode())'"],
            timeout=15.0,
        ).decode("utf-8")
    d = json.loads(raw)
    dep_png = base64.b64decode(d["depth_png_b64"])
    dep_mm = cv2.imdecode(np.frombuffer(dep_png, np.uint8), cv2.IMREAD_UNCHANGED)
    rgb = None
    if d.get("rgb_jpg_b64"):
        rgb_jpg = base64.b64decode(d["rgb_jpg_b64"])
        rgb = cv2.imdecode(np.frombuffer(rgb_jpg, np.uint8), cv2.IMREAD_COLOR)
    return dep_mm, rgb, d


def zemin_kalibre_basit(d_pred, isin, h_kam):
    uz_yatay = np.hypot(isin[..., 0], isin[..., 2])
    asagi = -isin[..., 1]
    z_floor = np.where(asagi > 0.02, h_kam / np.maximum(asagi, 0.02), np.inf)
    inv_z = np.where(asagi > 0.02, asagi / h_kam, 0.0)
    sasi = (z_floor * uz_yatay) < 0.22
    aday = (~sasi) & (z_floor >= 0.25) & (z_floor <= 2.2)
    ys, xs = np.nonzero(aday)
    step = max(1, len(ys) // 500)
    X = inv_z[ys[::step], xs[::step]]
    Y = d_pred[ys[::step], xs[::step]]
    A = np.stack([X, np.ones_like(X)], axis=1)
    sol, _, _, _ = np.linalg.lstsq(A, Y, rcond=None)
    a, b = float(sol[0]), float(sol[1])
    for pct in (75, 62):
        res = np.abs(Y - (a * X + b))
        inl = res <= np.percentile(res, pct)
        if inl.sum() >= 25:
            sol, _, _, _ = np.linalg.lstsq(A[inl], Y[inl], rcond=None)
            if sol[0] > 0:
                a, b = float(sol[0]), float(sol[1])
    return np.clip(a / np.maximum(d_pred - b, a / 6.0), 0.15, 6.0), a, b


def main():
    os.makedirs(OUT_DIR, exist_ok=True)
    print(f"Robot: {ROBOT_HOST} | Cihaz: {DEVICE}")
    dep_mm, rs_rgb, meta = realsense_paket_cek(ROBOT_HOST)
    theta_bgr = theta_kare_cek(ROBOT_HOST)
    print(f"Yakalandi! Theta={theta_bgr.shape}, RS_Depth={dep_mm.shape}, RS_RGB={None if rs_rgb is None else rs_rgb.shape}")

    cv2.imwrite(os.path.join(OUT_DIR, "theta_ham.jpg"), theta_bgr)
    cv2.imwrite(os.path.join(OUT_DIR, "rs_depth_mm.png"), dep_mm)
    if rs_rgb is not None:
        cv2.imwrite(os.path.join(OUT_DIR, "rs_rgb.jpg"), rs_rgb)

    CW, CH = 256, 256
    # DAv2 + XFeat yukle
    d_model = AutoModelForDepthEstimation.from_pretrained("depth-anything/Depth-Anything-V2-Small-hf").to(DEVICE).eval()
    im_mean = torch.tensor([0.485, 0.456, 0.406], device=DEVICE).view(1, 3, 1, 1)
    im_std = torch.tensor([0.229, 0.224, 0.225], device=DEVICE).view(1, 3, 1, 1)
    xf = torch.hub.load("verlab/accelerated_features", "XFeat", pretrained=True, top_k=512, trust_repo=True, verbose=False)
    xf.dev = torch.device(DEVICE)
    xf.net = xf.net.to(DEVICE).eval()

    # RealSense hangi yone bakiyorsa 4 Theta yuzu (-90, 0, 90, 180) arasindan otomatik bul!
    en_iyi_yaw = 0.0
    if rs_rgb is not None:
        rs_sm = cv2.resize(rs_rgb, (320, 240), interpolation=cv2.INTER_AREA)
        with torch.no_grad():
            t_rs = torch.from_numpy(cv2.cvtColor(rs_sm, cv2.COLOR_BGR2RGB)[None]).to(DEVICE, dtype=torch.float32).permute(0, 3, 1, 2) / 255.0
            o_rs = xf.detectAndCompute(t_rs, top_k=512)[0]
        d1_rs = o_rs["descriptors"].cpu().numpy()
        en_cok = -1
        for yv in (-90.0, 0.0, 90.0, 180.0):
            kv = teta.SanalKamera(yv, 90.0, CW, CH, -7.0)
            imv = cv2.remap(theta_bgr, kv._m1, kv._m2, cv2.INTER_LINEAR)
            with torch.no_grad():
                t_th = torch.from_numpy(cv2.cvtColor(imv, cv2.COLOR_BGR2RGB)[None]).to(DEVICE, dtype=torch.float32).permute(0, 3, 1, 2) / 255.0
                o_th = xf.detectAndCompute(t_th, top_k=512)[0]
            d0_th = o_th["descriptors"].cpu().numpy()
            sim = d0_th @ d1_rs.T
            i1 = sim.argmax(axis=1); i2 = sim.argmax(axis=0)
            n_m = int(((i2[i1] == np.arange(len(i1))) & (sim[np.arange(len(i1)), i1] > 0.78)).sum())
            print(f"  Yon tarama yaw={yv:+5.0f}°: {n_m} eslesme")
            if n_m > en_cok:
                en_cok = n_m
                en_iyi_yaw = yv
        print(f"RealSense otomatik eslesen Theta yonu: {en_iyi_yaw:+.0f}° ({en_cok} eslesme)")

    kam = teta.SanalKamera(en_iyi_yaw, 90.0, CW, CH, -7.0)
    th_on = cv2.remap(theta_bgr, kam._m1, kam._m2, cv2.INTER_LINEAR)
    v, u = np.mgrid[0:CH, 0:CW]
    a_ = (u + 0.5 - kam.cx) / kam.f
    b_ = (v + 0.5 - kam.cy) / kam.f
    isin = (np.stack([a_, b_, np.ones_like(a_)], -1).reshape(-1, 3) @ kam.R.T).reshape(CH, CW, 3).astype(np.float32)

    with torch.no_grad():
        arr = cv2.cvtColor(cv2.resize(th_on, (252, 252), interpolation=cv2.INTER_AREA), cv2.COLOR_BGR2RGB)[None]
        x = (torch.from_numpy(arr).to(DEVICE, dtype=torch.float32).permute(0, 3, 1, 2) / 255.0 - im_mean) / im_std
        out = d_model(pixel_values=x)
        d_pred = F.interpolate(out.predicted_depth.unsqueeze(1), size=(CH, CW), mode="bicubic", align_corners=False)[0, 0].cpu().numpy().astype(np.float32)

    Z_dav2, a_fit, b_fit = zemin_kalibre_basit(d_pred, isin, 0.180)
    print(f"Mevcut zemin_kalibre (h=18.0cm, pitch=-7°): a={a_fit:.3f}, b={b_fit:.3f}")

    # XFeat ile RealSense RGB <-> Theta S ON goruntusunu eslestirip gercek mm ile karsilastir!
    if rs_rgb is not None:
        rs_sm = cv2.resize(rs_rgb, (320, 240), interpolation=cv2.INTER_AREA)
        with torch.no_grad():
            t_th = torch.from_numpy(cv2.cvtColor(th_on, cv2.COLOR_BGR2RGB)[None]).to(DEVICE, dtype=torch.float32).permute(0, 3, 1, 2) / 255.0
            t_rs = torch.from_numpy(cv2.cvtColor(rs_sm, cv2.COLOR_BGR2RGB)[None]).to(DEVICE, dtype=torch.float32).permute(0, 3, 1, 2) / 255.0
            o_th = xf.detectAndCompute(t_th, top_k=512)[0]
            o_rs = xf.detectAndCompute(t_rs, top_k=512)[0]
        k0, d0 = o_th["keypoints"].cpu().numpy(), o_th["descriptors"].cpu().numpy()
        k1, d1 = o_rs["keypoints"].cpu().numpy(), o_rs["descriptors"].cpu().numpy()
        sim = d0 @ d1.T
        i1 = sim.argmax(axis=1)
        i2 = sim.argmax(axis=0)
        ok = (i2[i1] == np.arange(len(i1))) & (sim[np.arange(len(i1)), i1] > 0.78)
        ia = np.nonzero(ok)[0]
        print(f"XFeat Theta<->RealSense ham eslesme: {len(ia)}")
        if len(ia) >= 10:
            p_th = k0[ia]
            p_rs = k1[i1[ia]]
            H_mat, inl = cv2.findHomography(p_rs, p_th, cv2.RANSAC, 5.0)
            inl_m = inl.ravel().astype(bool) if inl is not None else np.ones(len(ia), bool)
            print(f"Geometrik inlier eslesme: {inl_m.sum()}")
            z_gt, z_pr, d_raw = [], [], []
            dh, dw = dep_mm.shape
            for (ut, vt), (ur, vr) in zip(p_th[inl_m], p_rs[inl_m]):
                ux, vx = int(round(ur * dw / 320.0)), int(round(vr * dh / 240.0))
                if not (4 <= ux < dw - 4 and 4 <= vx < dh - 4):
                    continue
                patch = dep_mm[vx - 3:vx + 4, ux - 3:ux + 4]
                vp = patch[(patch > 200) & (patch < 5000)]
                if len(vp) < 5:
                    continue
                z_true = float(np.median(vp)) / 1000.0
                ut_i, vt_i = int(round(ut)), int(round(vt))
                if 2 <= ut_i < CW - 2 and 2 <= vt_i < CH - 2:
                    z_gt.append(z_true)
                    z_pr.append(float(Z_dav2[vt_i, ut_i]))
                    d_raw.append(float(d_pred[vt_i, ut_i]))
            z_gt, z_pr, d_raw = np.array(z_gt), np.array(z_pr), np.array(d_raw)
            if len(z_gt) >= 6:
                err_cm = np.abs(z_pr - z_gt) * 100.0
                rel = np.abs(z_pr - z_gt) / z_gt * 100.0
                bias_cm = np.median(z_pr - z_gt) * 100.0
                ratio = float(np.median(z_gt / np.maximum(z_pr, 1e-3)))
                print(f"\n=== GERCEK REALSENSE D435 vs DAv2 SONUCU ({len(z_gt)} dogrulanmis nokta) ===")
                print(f"  Medyan Mutlak Hata : {np.median(err_cm):.1f} cm  (%{np.median(rel):.1f})")
                print(f"  Ortalama Hata (MAE): {np.mean(err_cm):.1f} cm")
                print(f"  Sistematik Sapma   : {bias_cm:+.1f} cm  (olcek carpani = {ratio:.3f}x -> optimal h_kam ~ {18.0*ratio:.1f} cm)")
                for lo, hi in ((0.3, 0.8), (0.8, 1.5), (1.5, 2.5), (2.5, 4.5)):
                    bm = (z_gt >= lo) & (z_gt < hi)
                    if bm.any():
                        print(f"  [{lo:.1f}-{hi:.1f} m] (n={bm.sum():2d}): med={np.median(err_cm[bm]):5.1f} cm | sapma={np.median(z_pr[bm]-z_gt[bm])*100:+5.1f} cm")
                # RealSense'ten dogrudan ideal (a*, b*) fiti
                A_gt = np.stack([1.0 / z_gt, np.ones_like(z_gt)], axis=1)
                sol_gt, _, _, _ = np.linalg.lstsq(A_gt, d_raw, rcond=None)
                z_opt = np.clip(sol_gt[0] / np.maximum(d_raw - sol_gt[1], 1e-3), 0.15, 6.0)
                print(f"  Ideal DAv2 (a,b) ile tavan dogruluk: med={np.median(np.abs(z_opt-z_gt)*100):.1f} cm (DAv2'nin ic lineerlik siniri)")

    # Gorsel karsilastirma paneli kaydet
    def col(Z):
        inv = np.clip((1.0 / np.clip(Z, 0.25, 4.5) - 1.0 / 4.5) / (1.0 / 0.25 - 1.0 / 4.5), 0.0, 1.0)
        return cv2.applyColorMap((np.power(inv, 0.55) * 255).astype(np.uint8), cv2.COLORMAP_INFERNO)

    rs_z = np.where(dep_mm > 150, dep_mm.astype(np.float32) / 1000.0, 4.5)
    p1 = cv2.resize(th_on, (320, 240))
    p2 = cv2.resize(col(Z_dav2), (320, 240))
    p3 = cv2.resize(rs_rgb, (320, 240)) if rs_rgb is not None else np.zeros((240, 320, 3), np.uint8)
    p4 = cv2.resize(col(rs_z), (320, 240))
    p4[cv2.resize((dep_mm <= 150).astype(np.uint8), (320, 240), interpolation=cv2.INTER_NEAREST) > 0] = (20, 20, 20)
    for im, lbl in ((p1, "Theta S ON"), (p2, "DAv2 Tahmin (h=18cm)"), (p3, "RealSense D435 RGB"), (p4, "RealSense Gercek mm")):
        cv2.rectangle(im, (4, 4), (195, 24), (10, 14, 20), -1)
        cv2.putText(im, lbl, (8, 19), cv2.FONT_HERSHEY_SIMPLEX, 0.48, (255, 225, 100), 1, cv2.LINE_AA)
    out_img = np.vstack([np.hstack([p1, p2]), np.hstack([p3, p4])])
    out_p = os.path.join(OUT_DIR, "karsilastirma.png")
    cv2.imwrite(out_p, out_img)
    print(f"\nGorsel panel kaydedildi: {out_p}")


if __name__ == "__main__":
    main()
