"""MiDaS ölçeğini canlı panelin yöntemiyle yeniden kur (deneme varyantı; poz ve yol aynen kalır).

Hat (make_vertical_occlusion.run_midas_metric) ölçeği yalnız FLOOR_MASK'e oturtuyor: 229-379. satırlar,
yani robota 0,24-0,84 m uzaklıktaki zemin. 1-3 m'deki her şey bu doğrunun uzatılmasıyla bulunuyor.
Canlı panel (tools/canli_panel/sunucu.py zemin_kalibre) ise zemini 0,25-2,2 m arasında örnekliyor
(şasiye 22 cm'den yakın olanlar hariç, ~500 örnek, %75 ve %62 artık kırpma, pred = a/Z + b) ve görünen
ArUco'yu (belirsiz değil, 0,25-2,0 m, kenar >= 22 px) ağırlık 28 ile çapa olarak katıyor.
Burada o fonksiyonun ölçek kısmı MiDaS'a birebir uygulanır; hattın 0,8/0,2 süzgeci korunur.

Çıktı: cikti/on_isle_panel.npz (on_isle.npz'nin kopyası, yalnız ab değişik), cikti/olcek_panel.json
(ArUco'nun ölçülen mesafesi ile iki ölçeğin o pikselde verdiği derinlik).

    <venv>/bin/python tools/hareketli_nesne/olcek_panel.py
    VARYANT=panel <venv>/bin/python tools/hareketli_nesne/olc_ve_ciz.py
"""
import json
import os

import cv2
import numpy as np

import hat

CIKTI = os.path.join(os.path.dirname(os.path.abspath(__file__)), "cikti")
ISIN = hat.RAYS_ROB  # z_kamera = 1 ışınları: z_floor doğrudan kamera derinliği


def panel_olcek(d_pred, ar_obs):
    """sunucu.zemin_kalibre'nin ölçek kısmı (govde maskesi yok: ön görüşte gövde görünmüyor)."""
    uz_yatay = np.hypot(ISIN[..., 0], ISIN[..., 2])
    asagi = -ISIN[..., 1]
    z_floor = np.where(asagi > 0.02, hat.H_KAM / np.maximum(asagi, 0.02), np.inf)
    inv_z = np.where(asagi > 0.02, asagi / hat.H_KAM, 0.0)
    sasi = (z_floor * uz_yatay) < 0.22
    aday = (~sasi) & (z_floor >= 0.25) & (z_floor <= 2.2)
    ys, xs = np.nonzero(aday)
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
    if ar_obs and a > 0:
        xs_a, ys_a, ws_a = [X[inl]], [Y[inl]], [np.ones(int(inl.sum()))]
        for d_ar, z_ar in ar_obs:
            xs_a.append(np.array([1.0 / z_ar]))
            ys_a.append(np.array([d_ar]))
            ws_a.append(np.array([28.0]))
        Xw, Yw, Ww = np.concatenate(xs_a), np.concatenate(ys_a), np.sqrt(np.concatenate(ws_a))
        Aw = np.stack([Xw, np.ones_like(Xw)], axis=1) * Ww[:, None]
        solw, _, _, _ = np.linalg.lstsq(Aw, Yw * Ww, rcond=None)
        if solw[0] > 0:
            a, b = float(solw[0]), float(solw[1])
    return np.array([1.0 / a, -b / a])  # hat biçimi: 1/Z = ab[0] * pred + ab[1]


def main():
    meta, _, _, kare = hat.kayit_oku()
    D = dict(np.load(os.path.join(CIKTI, "on_isle.npz")))
    N = len(meta)
    ab_yeni = np.zeros((N, 2))
    prev = None
    kanit = []
    for i in range(N):
        p_full = cv2.resize(D["midas_ham"][i].astype(np.float32), (hat.PW, hat.PH), interpolation=cv2.INTER_LINEAR)
        ar_obs, piks = [], []
        for a in hat.isaret.bul(cv2.cvtColor(kare(i), cv2.COLOR_BGR2GRAY)):
            if a["belirsiz"] or not (0.25 <= a["mesafe"] <= 2.0) or a["kenar_px"] < 22:
                continue
            cp = hat.FRONT_CAM.R.T @ np.array([a["x"], a["y"], a["z"]])
            if cp[2] <= 0.25:
                continue
            u = int(round(hat.FRONT_CAM.cx + hat.FRONT_CAM.f * cp[0] / cp[2]))
            v = int(round(hat.FRONT_CAM.cy + hat.FRONT_CAM.f * cp[1] / cp[2]))
            if 8 <= u < hat.PW - 8 and 8 <= v < hat.PH - 8:
                ar_obs.append((float(np.median(p_full[v - 3:v + 4, u - 3:u + 4])), float(cp[2])))
                piks.append((a["id"], u, v))
        ab = panel_olcek(p_full, ar_obs)
        prev = ab if prev is None else 0.80 * prev + 0.20 * ab
        ab_yeni[i] = prev
        for (iid, u, v), (p, z) in zip(piks, ar_obs):
            zh = 1.0 / np.clip(D["ab"][i][0] * p + D["ab"][i][1], 0.14, 4.0)
            zp = 1.0 / np.clip(prev[0] * p + prev[1], 0.14, 4.0)
            kanit.append(dict(kare=i, id=iid, aruco_m=round(z, 3), hat_m=round(float(zh), 3), panel_m=round(float(zp), 3)))
    D["ab"] = ab_yeni
    np.savez_compressed(os.path.join(CIKTI, "on_isle_panel.npz"), **D)
    ar = np.array([k["aruco_m"] for k in kanit])
    ozet = {"isaretli_kare": len({k["kare"] for k in kanit})}
    for ad in ("hat_m", "panel_m"):
        e = np.array([k[ad] for k in kanit]) - ar
        ozet[ad.replace("_m", "") + "_aruco_hatasi_cm"] = dict(medyan=round(float(np.median(e)) * 100, 1),
                                                               mutlak_medyan=round(float(np.median(np.abs(e))) * 100, 1))
    json.dump(dict(ozet=ozet, gozlemler=kanit), open(os.path.join(CIKTI, "olcek_panel.json"), "w"), ensure_ascii=False, indent=1)
    print(json.dumps(ozet, ensure_ascii=False))


if __name__ == "__main__":
    main()
