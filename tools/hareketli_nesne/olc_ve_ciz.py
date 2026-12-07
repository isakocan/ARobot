"""2. geçiş: yürüyen yaratık + sabit küpler, gölge, MiDaS-V2 dikey örtme; zemin kayması, titreme, gölge ve
gizlenme ölçümü; yan yana karşılaştırma videosu.

    <venv>/bin/python tools/hareketli_nesne/on_isle.py      (önce, bir kez)
    <venv>/bin/python tools/hareketli_nesne/olc_ve_ciz.py
Çıktı: cikti/karsilastirma.mp4, cikti/olcum.json, cikti/olcum_kare.csv, cikti/an_*.png

Kayma ölçümü pozdan bağımsızdır: nesnenin yere değdiği noktanın çevresindeki gerçek zemin dokusu
(benekli mozaik) bir önceki kareden bu kareye Lucas-Kanade ile izlenir, yerel afin dönüşümle o zemin
noktasının gerçekte nereye gittiği bulunur. Çizilen temas noktası ile bu nokta arasındaki fark,
nesnenin o karede zemine göre kaymasıdır (piksel; aynı pozla zemine geri izdüşürülünce cm).
"""
import csv
import json
import math
import os
import subprocess

import cv2
import numpy as np
from PIL import Image, ImageDraw, ImageFont

import hat
import yaratik as Y

BURASI = os.path.dirname(os.path.abspath(__file__))
CIKTI = os.path.join(BURASI, "cikti")
PW, PH = hat.PW, hat.PH

# Grafik renkleri (dataviz koyu tema, doğrulandı): yaratık turuncu, küp1 mavi, küp2 macenta
RENK = {"yaratik": "#e76624", "kup1": "#338ced", "kup2": "#e24d8b"}
AD = {"yaratik": "Yaratık", "kup1": "Küp 1", "kup2": "Küp 2"}
DURUM_AD = {"dur": "DURUYOR", "don": "DÖNÜYOR", "ileri": "İLERLİYOR"}
DURUM_RENK = {"dur": "#9c9c9c", "don": "#c9a227", "ileri": "#3fb27f"}


def hex_rgb(h):
    return tuple(int(h[k:k + 2], 16) for k in (1, 3, 5))


def hex_bgr(h):
    r, g, b = hex_rgb(h)
    return (b, g, r)


def font(boy, agir=False):
    return ImageFont.truetype("/System/Library/Fonts/Avenir Next.ttc", boy, index=2 if agir else 5)


F_BASLIK, F_YAZI, F_KUCUK, F_MINI = font(17, True), font(14), font(12), font(11)


def durumlar(komut):
    """Zamana göre doğru eşlenmiş komuttan ±3 karelik pencereyle durum."""
    N = len(komut)
    out = []
    for i in range(N):
        w = komut[max(0, i - 3):i + 4]
        if all(max(abs(s), abs(g)) < 25 for s, g in w):
            out.append("dur")
        else:
            s, g = komut[i]
            if max(abs(s), abs(g)) < 25:
                out.append("ileri" if any(a * b > 0 and abs(a - b) <= 40 for a, b in w) else "don")
            else:
                out.append("don" if (s * g < 0 or abs(s - g) > 40) else "ileri")
    return out


def zemin_maskesi(z_env):
    y_env = hat.H_KAM + z_env * hat.RAYS_ROB[:, :, 1]
    yer_uzak = hat.H_KAM * np.hypot(hat.RAYS_ROB[:, :, 0], hat.RAYS_ROB[:, :, 2]) / np.maximum(-hat.RAYS_ROB[:, :, 1], 1e-3)
    return (np.abs(y_env) < 0.045) & (hat.RAYS_ROB[:, :, 1] < -0.02) & (yer_uzak > 0.35)


def kayma_olc(g0, g1, zmask0, gor0, X, poz0, poz1):
    """Dünya zemin noktası X'in iki kare arasındaki kayması. Döner: dict veya (None, sebep)."""
    pc0 = hat.dunya_kamera(X[None], *poz0)
    pc1 = hat.dunya_kamera(X[None], *poz1)
    if pc0[0, 2] < 0.3 or pc1[0, 2] < 0.3:
        return None, "arkada"
    p0, p1 = hat.kamera_piksel(pc0)[0], hat.kamera_piksel(pc1)[0]
    m = 24
    if not (m < p0[0] < PW - m and m < p0[1] < PH - m and m < p1[0] < PW - m and m < p1[1] < PH - m):
        return None, "kadraj"
    if gor0[int(p0[1]), int(p0[0])] < 0.5:
        return None, "zemin_ortulu"
    mask = np.zeros((PH, PW), np.uint8)
    cv2.circle(mask, (int(p0[0]), int(p0[1])), 80, 255, -1)
    mask &= zmask0.astype(np.uint8) * 255
    pts = cv2.goodFeaturesToTrack(g0, 160, 0.004, 4, mask=mask)
    if pts is None or len(pts) < 12:
        return None, "doku_yok"
    q, st, _ = cv2.calcOpticalFlowPyrLK(g0, g1, pts, None, winSize=(15, 15), maxLevel=3)
    ok = st.ravel() == 1
    if ok.sum() < 10:
        return None, "izleme"
    pb, stb, _ = cv2.calcOpticalFlowPyrLK(g1, g0, q[ok], None, winSize=(15, 15), maxLevel=3)
    fb = np.linalg.norm(pts[ok].reshape(-1, 2) - pb.reshape(-1, 2), axis=1)
    iy = (stb.ravel() == 1) & (fb < 0.8)
    if iy.sum() < 10:
        return None, "izleme"
    a, b = pts[ok][iy].reshape(-1, 2), q[ok][iy].reshape(-1, 2)
    A, inl = cv2.estimateAffine2D(a, b, method=cv2.RANSAC, ransacReprojThreshold=1.0, maxIters=500)
    if A is None or inl.sum() < 8:
        return None, "izleme"
    inl = inl.ravel() > 0
    art = np.linalg.norm(a[inl] @ A[:, :2].T + A[:, 2] - b[inl], axis=1)
    ph = A[:, :2] @ p0 + A[:, 2]
    w1 = hat.piksel_zemine(p1[None], *poz1)[0]
    wh = hat.piksel_zemine(ph[None], *poz1)[0]
    return dict(p0=p0, p1=p1, ph=ph, px=p1 - ph, cm=float(np.linalg.norm(w1 - wh) * 100.0),
                cm_vec=(w1 - wh) * 100.0, n=int(inl.sum()), artik=float(np.median(art)), z=float(pc1[0, 2])), "ok"


# ---------------------------------------------------------------- çizim yardımcıları
class Yazici:
    def __init__(self, img_bgr):
        self.im = Image.fromarray(img_bgr[:, :, ::-1])
        self.d = ImageDraw.Draw(self.im, "RGBA")

    def yaz(self, xy, metin, f, renk=(239, 239, 239), anchor="la"):
        self.d.text(xy, metin, font=f, fill=renk, anchor=anchor)

    def rozet(self, xy, metin, f, zemin, yazi=(20, 20, 20), anchor="la"):
        x, y = xy
        l, t, r, b = self.d.textbbox((x, y), metin, font=f, anchor=anchor)
        self.d.rounded_rectangle((l - 7, t - 4, r + 7, b + 4), radius=6, fill=zemin)
        self.d.text((x, y), metin, font=f, fill=yazi, anchor=anchor)
        return l - 7, r + 7

    def bgr(self):
        return np.asarray(self.im)[:, :, ::-1].copy()


def grafik(W, H, i, seri, durum, pencere=15 * 15):
    """Son 15 sn: her karede |kayma| (cm); altta robot durumu şeridi. Tek eksen, ince çizgi."""
    g = np.full((H, W, 3), (25, 25, 25), np.uint8)
    sol, sag, ust, alt = 46, 12, 22, 26
    pw, ph = W - sol - sag, H - ust - alt
    ymax = 3.0
    for v in (0, 1, 2, 3):
        y = int(ust + ph - v / ymax * ph)
        cv2.line(g, (sol, y), (sol + pw, y), (52, 52, 52), 1)
    i0 = i - pencere
    X = lambda k: sol + (k - i0) / pencere * pw  # noqa: E731
    # durum şeridi
    for k in range(max(0, i0), i + 1):
        x0, x1 = int(X(k)), int(X(k + 1)) + 1
        cv2.rectangle(g, (x0, H - alt + 6), (x1, H - alt + 10), hex_bgr(DURUM_RENK[durum[k]]), -1)
    for ad in ("kup2", "kup1", "yaratik"):
        s = seri[ad]
        pts = []
        for k in range(max(1, i0), i + 1):
            v = s[k]
            if np.isnan(v):
                if len(pts) > 1:
                    cv2.polylines(g, [np.array(pts, np.int32)], False, hex_bgr(RENK[ad]), 2, cv2.LINE_AA)
                pts = []
                continue
            pts.append((X(k), ust + ph - min(v, ymax) / ymax * ph))
        if len(pts) > 1:
            cv2.polylines(g, [np.array(pts, np.int32)], False, hex_bgr(RENK[ad]), 2, cv2.LINE_AA)
    y = Yazici(g)
    for v in (0, 1, 2, 3):
        y.yaz((sol - 8, ust + ph - v / ymax * ph), f"{v}", F_MINI, (156, 156, 156), "rm")
    y.yaz((sol, 4), "Karede zemine göre kayma (cm) · son 15 sn", F_KUCUK, (200, 200, 200))
    x = W - sag
    for ad in ("kup2", "kup1", "yaratik"):
        l = y.d.textbbox((0, 0), AD[ad], font=F_KUCUK)[2]
        x -= l
        y.yaz((x, 4), AD[ad], F_KUCUK, (220, 220, 220))
        y.d.rounded_rectangle((x - 22, 10, x - 6, 13), radius=1, fill=RENK[ad])
        x -= 34
    xx = sol
    for k in ("dur", "don", "ileri"):
        y.d.rectangle((xx, H - 11, xx + 10, H - 7), fill=DURUM_RENK[k])
        y.yaz((xx + 14, H - 9), DURUM_AD[k].capitalize(), F_MINI, (156, 156, 156), "lm")
        xx += 96
    y.yaz((W - sag, H - 9), "robot durumu (komut)", F_MINI, (120, 120, 120), "rm")
    return y.bgr()


AN_KARE = {int(k) for k in os.environ.get("AN_KARE", "40,140,255,330,395,470,560,700,790,880,960,1040").split(",")}


def main():
    # VARYANT: başka bir duruş kaynağıyla çıkarılmış poz (on_isle.py). Yaratığın yolu ve küplerin yeri her
    # zaman temel (hat) pozdan kurulur ki varyantlar aynı dünya yolunu çizsin; yalnız çizim pozu değişir.
    varyant = os.environ.get("VARYANT", "hat")
    D0 = np.load(os.path.join(CIKTI, "on_isle.npz"))
    D = D0 if varyant == "hat" else np.load(os.path.join(CIKTI, f"on_isle_{varyant}.npz"))
    poz, gecerli, ab, ham = D["poz"], D["gecerli"], D["ab"], D["midas_ham"]
    poz0 = D0["poz"]
    ek = "" if varyant == "hat" else f"_{varyant}"
    video = os.environ.get("VIDEO", "1") == "1"
    kaynak = D["kaynak"]
    meta, _, gercek_komut, kare = hat.kayit_oku()
    N = int(os.environ.get("KARE_SINIR", len(meta)))
    durum = durumlar([tuple(k) for k in gercek_komut])
    yol = Y.yol_tasarla(poz0, D0["midas_ham"], D0["ab"])

    # Sabit küpler: küp hattındakiyle aynı yer ve boy (make_two_videos.py)
    yr = math.radians(poz0[0, 2])
    kup1 = (poz0[0, 0] + 0.85 * math.sin(yr), poz0[0, 1] + 0.85 * math.cos(yr))
    kup2 = (1.15, 1.55)
    KUP_BOY = 0.26
    kup_tri = {}
    for ad, (cx, cz), renk in (("kup1", kup1, np.array([11, 158, 245]) / 255.0),
                               ("kup2", kup2, np.array([153, 72, 236]) / 255.0)):
        kup_tri[ad] = Y.kup_ucgenler(cx, cz, KUP_BOY, renk)
    capa = {"kup1": np.array([kup1[0], 0.0, kup1[1]]), "kup2": np.array([kup2[0], 0.0, kup2[1]])}
    KIM = {"yaratik": 1, "kup1": 2, "kup2": 3}

    OUT_W, BAS, GR_H = 8 + PW + 8 + PW + 8, 54, 128
    OUT_H = BAS + PH + 10 + GR_H + 8
    ff = None if not video else subprocess.Popen(["ffmpeg", "-y", "-loglevel", "error", "-f", "rawvideo", "-pix_fmt", "bgr24",
                           "-s", f"{OUT_W}x{OUT_H}", "-r", "15", "-i", "-", "-c:v", "libx264", "-preset", "slow",
                           "-crf", "24", "-pix_fmt", "yuv420p", "-movflags", "+faststart",
                           os.path.join(CIKTI, f"karsilastirma{ek}.mp4")], stdin=subprocess.PIPE)

    seri = {k: np.full(N, np.nan) for k in KIM}
    satirlar = []
    an_kareler = {}
    g_prev = zmask_prev = gor_prev = None
    izler = {k: [] for k in KIM}

    BAS_K = int(os.environ.get("KARE_BAS", 0))
    for i in range(BAS_K, N):
        bgr = kare(i)
        front = hat.FRONT_CAM.goruntu(bgr)
        gri = cv2.cvtColor(front, cv2.COLOR_BGR2GRAY)
        z_env = hat.derinlik(ham[i], ab[i])
        zmask = zemin_maskesi(z_env)
        gor_zemin = Y.gorunurluk(z_env, Y.Z_ZEMIN)
        P = tuple(poz[i])

        # --- sanal katman
        L = Y.Katman()
        parca, ayak = Y.yaratik_ucgenler(yol, i)
        L.ucgenler(parca, P, KIM["yaratik"])
        for ad in ("kup1", "kup2"):
            L.ucgenler(kup_tri[ad][0], P, KIM[ad])
        for ad in ("kup1", "kup2"):
            L.kenarlar(kup_tri[ad][1], P, KIM[ad])
        kenar = getattr(L, "kenar_maske", np.zeros((PH, PW), np.float32))

        # --- gölgeler (önce zemine)
        gy = np.zeros((PH, PW), np.float32)
        Y.golge_ciz(gy, P, yol["P"][i], yol["psi"][i], 0.085, 0.175, 0.55)
        for ad_, (pf, basiyor) in ayak.items():
            if basiyor:
                Y.golge_ciz(gy, P, (pf[0], pf[2]), 0.0, 0.024, 0.024, 0.40, n=12, sigma_m=0.010)
        gk = np.zeros((PH, PW), np.float32)
        for ad in ("kup1", "kup2"):
            Y.golge_ciz(gk, P, (capa[ad][0], capa[ad][2]), 0.0, KUP_BOY * 0.62, KUP_BOY * 0.62, 0.50)
        golge = np.maximum(gy, gk) * gor_zemin

        vis = Y.gorunurluk(z_env, L.z)
        kaplama = (L.kim > 0).astype(np.float32)
        taban_alfa = np.where(L.kim == 1, 1.0, np.maximum(0.74, kenar * 0.96))
        alfa = kaplama * taban_alfa * vis

        out = front.astype(np.float32) * (1.0 - golge[..., None])
        sanal = L.renk[:, :, ::-1] * 255.0
        out = out * (1.0 - alfa[..., None]) + sanal * alfa[..., None]
        sol_panel = np.clip(out, 0, 255).astype(np.uint8)

        # --- ölçümler
        sat = dict(kare=i, t=round(i / 15.0, 3), durum=durum[i], kaynak=str(kaynak[i]))
        olcumler = {}
        for ad in KIM:
            X = np.array([yol["P"][i - 1, 0], 0.0, yol["P"][i - 1, 1]]) if ad == "yaratik" else capa[ad]
            if i == BAS_K or not (gecerli[i] and gecerli[i - 1]):
                r, neden = None, "poz_yok"
            else:
                r, neden = kayma_olc(g_prev, gri, zmask_prev, gor_prev, X, tuple(poz[i - 1]), P)
            olcumler[ad] = r
            sat[f"{ad}_neden"] = neden
            if r:
                seri[ad][i] = r["cm"]
                sat.update({f"{ad}_px": round(float(np.linalg.norm(r["px"])), 3), f"{ad}_pxx": round(float(r["px"][0]), 3),
                            f"{ad}_pxy": round(float(r["px"][1]), 3), f"{ad}_cm": round(r["cm"], 3),
                            f"{ad}_cmx": round(float(r["cm_vec"][0]), 3), f"{ad}_cmz": round(float(r["cm_vec"][1]), 3),
                            f"{ad}_z": round(r["z"], 3), f"{ad}_n": r["n"], f"{ad}_artik": round(r["artik"], 3)})

        # gizlenme (yaratık): örtülen oran, örtme sınırının gerçek kenarlara uzaklığı
        k1 = L.kim == 1
        n1 = int(k1.sum())
        sat["yaratik_piksel"] = n1
        if n1 > 0:
            gizli = k1 & (vis < 0.5)
            hfr = float(gizli.sum()) / n1
            sat["yaratik_gizli"] = round(hfr, 4)
            if 0.05 < hfr < 0.95 and n1 > 150:
                ic = cv2.erode(k1.astype(np.uint8), np.ones((5, 5), np.uint8)) > 0
                gz = gizli.astype(np.uint8)
                sinir = ((cv2.dilate(gz, np.ones((3, 3), np.uint8)) - cv2.erode(gz, np.ones((3, 3), np.uint8))) > 0) & ic
                # Zemin temas satırı testi: gizleyen dikey eşya pikselinden aşağı inilir, eşyanın bittiği satır
                # eşyanın yere bastığı yerdir; uzaklığı düz zemin geometrisinden (MiDaS ölçeğinden bağımsız) bulunur.
                # Eşya yaratığın en yakın noktasından > 5 cm uzaktaysa o sütundaki gizleme yanlış sayılır.
                dikey = (hat.H_KAM + z_env * hat.RAYS_ROB[:, :, 1]) > hat.DIKEY_ESIK
                d_yar = math.hypot(yol["P"][i, 0] - P[0], yol["P"][i, 1] - P[1]) - 0.17
                dogru = yanlis = 0
                for u in range(0, PW, 2):
                    col = np.where(gizli[:, u])[0]
                    if len(col) == 0:
                        continue
                    v = col.max() + 1
                    while v < PH and dikey[v, u]:  # gizleyen eşyanın en alt satırına in
                        v += 1
                    if v >= PH - 1:
                        continue
                    w = hat.piksel_zemine(np.array([[u + 0.5, v + 0.5]]), *P)[0]
                    d_eng = math.hypot(w[0] - P[0], w[1] - P[1])
                    if d_eng <= d_yar + 0.05:
                        dogru += 1
                    else:
                        yanlis += 1
                if dogru + yanlis:
                    sat["gizli_sutun_dogru"] = dogru
                    sat["gizli_sutun_yanlis"] = yanlis
                if sinir.sum() > 8:
                    kenarlar = cv2.Canny(cv2.GaussianBlur(gri, (3, 3), 0), 40, 120)
                    dt = cv2.distanceTransform((kenarlar == 0).astype(np.uint8), cv2.DIST_L2, 3)
                    sat["ortme_sinir_px"] = round(float(np.median(dt[sinir])), 2)
                    sat["ortme_sinir_p90"] = round(float(np.percentile(dt[sinir], 90)), 2)
            # gölge: yaratığın gölgesi ve görünürlüğü
            gys = float(gy.sum())
            if gys > 1:
                sat["golge_gorunur"] = round(float((gy * gor_zemin).sum()) / gys, 4)
            c = hat.dunya_kamera(np.array([[yol["P"][i, 0], 0, yol["P"][i, 1]]]), *P)
            if c[0, 2] > 0.3:
                sat["yaratik_mesafe"] = round(float(c[0, 2]), 3)
                if gys > 1:
                    gm = gy > 0.05 * gy.max()
                    basan = [pf for pf, b_ in ayak.values() if b_]
                    icte = 0
                    for pf in basan:
                        q = hat.dunya_kamera(np.array([[pf[0], 0.0, pf[2]]]), *P)
                        u = hat.kamera_piksel(q)[0]
                        if 0 <= u[0] < PW and 0 <= u[1] < PH and gm[int(u[1]), int(u[0])]:
                            icte += 1
                    sat["ayak_golgede"] = f"{icte}/{len(basan)}"
        sat["poz_sicrama_cm"] = round(float(np.hypot(*(poz[i, :2] - poz[i - 1, :2])) * 100), 2) if i > 0 else 0.0
        sat["poz_sicrama_deg"] = round(float(abs(hat.aci_fark_deg(poz[i, 2], poz[i - 1, 2]))), 2) if i > 0 else 0.0
        sat["gap_once"] = int(D["gap"][i - 1]) if i > 0 else 0
        satirlar.append(sat)

        # --- sağ panel: ölçüm görünümü
        sag = (front.astype(np.float32) * 0.55).astype(np.uint8)
        for ad, kim in KIM.items():
            km = (L.kim == kim).astype(np.uint8)
            if km.any():
                gizli = (km > 0) & (vis < 0.5)
                sag[gizli] = (sag[gizli] * 0.4 + np.array([40, 40, 200]) * 0.6).astype(np.uint8)
                cs, _ = cv2.findContours(km, cv2.RETR_EXTERNAL, cv2.CHAIN_APPROX_SIMPLE)
                cv2.drawContours(sag, cs, -1, hex_bgr(RENK[ad]), 1, cv2.LINE_AA)
        for ad, r in olcumler.items():
            if r:
                izler[ad].append((i, r["p1"], r["px"]))
            izler[ad] = [e for e in izler[ad] if i - e[0] < 15]
            if r:
                p1, ph_ = r["p1"], r["ph"]
                bp = (int(round(p1[0])), int(round(p1[1])))
                cv2.circle(sag, bp, 4, hex_bgr(RENK[ad]), -1, cv2.LINE_AA)
                uc = p1 - r["px"] * 10.0
                cv2.line(sag, bp, (int(round(uc[0])), int(round(uc[1]))), (255, 255, 255), 1, cv2.LINE_AA)
                cv2.circle(sag, (int(round(uc[0])), int(round(uc[1]))), 6, (255, 255, 255), 1, cv2.LINE_AA)

        # --- birleştir
        fr = np.full((OUT_H, OUT_W, 3), (25, 25, 25), np.uint8)
        fr[BAS:BAS + PH, 8:8 + PW] = sol_panel
        fr[BAS:BAS + PH, 16 + PW:16 + 2 * PW] = sag
        fr[BAS + PH + 10:BAS + PH + 10 + GR_H, 8:OUT_W - 8] = grafik(OUT_W - 16, GR_H, i, seri, durum)
        y = Yazici(fr)
        y.yaz((8, 14), "Yürüyen yaratık ve sabit küp · zemin sabitliği", F_BASLIK)
        y.yaz((8, 36), "oda_15fps · küp hattı: ucuz VO + mesafe ağırlıklı ArUco · MiDaS-V2 dikey örtme (y > 9 cm)", F_KUCUK, (156, 156, 156))
        kay = {"aruco": ("ArUco", "#3fb27f"), "aruco_uzak": ("Uzak ArUco", "#c9a227"), "vo": ("Ucuz VO", "#338ced"),
               "kor": ("Kör bölge (yalnız VO)", "#d65745")}[str(kaynak[i])]
        l, _ = y.rozet((OUT_W - 8, 24), f"{i / 15.0:05.1f} sn · kare {i:04d}", F_YAZI, (50, 50, 50), (230, 230, 230), "rm")
        l, _ = y.rozet((l - 18, 24), kay[0], F_YAZI, kay[1], (15, 15, 15), "rm")
        y.rozet((l - 18, 24), DURUM_AD[durum[i]], F_YAZI, DURUM_RENK[durum[i]], (15, 15, 15), "rm")
        y.rozet((18, BAS + 18), "AR görünümü", F_KUCUK, (0, 0, 0, 150), (235, 235, 235), "lm")
        y.rozet((26 + PW, BAS + 18), "Ölçüm: nokta = çizilen temas · halka = zeminin gerçek yeri (fark ×10) · kırmızı = gizlenen",
                F_MINI, (0, 0, 0, 150), (235, 235, 235), "lm")
        yy0 = BAS + PH - 14
        xx0 = 26 + PW
        for ad in ("yaratik", "kup1", "kup2"):
            r = olcumler[ad]
            m = f"{AD[ad]}: {np.linalg.norm(r['px']):.2f} px · {r['cm']:.2f} cm" if r else f"{AD[ad]}: —"
            xx0 = y.rozet((xx0, yy0), m, F_MINI, (0, 0, 0, 160), hex_rgb(RENK[ad]), "lm")[1] + 8
        fr = y.bgr()
        if ff:
            ff.stdin.write(fr.tobytes())
        if i in AN_KARE:
            an_kareler[i] = fr
        g_prev, zmask_prev, gor_prev = gri, zmask, gor_zemin
        if i % 100 == 0:
            print(i, flush=True)

    if ff:
        ff.stdin.close()
        ff.wait()
    os.makedirs(os.path.join(CIKTI, "kareler"), exist_ok=True)
    for k, im in an_kareler.items():
        cv2.imwrite(os.path.join(CIKTI, "kareler", f"an_{k:04d}.png"), im)

    anahtarlar = sorted({k for s in satirlar for k in s}, key=lambda k: (k not in ("kare", "t", "durum", "kaynak"), k))
    with open(os.path.join(CIKTI, f"olcum_kare{ek}.csv"), "w", newline="") as f:
        w = csv.DictWriter(f, fieldnames=anahtarlar)
        w.writeheader()
        w.writerows(satirlar)
    json.dump(ozet(satirlar, yol, kup1), open(os.path.join(CIKTI, f"olcum{ek}.json"), "w"), ensure_ascii=False, indent=1)
    print(json.dumps(ozet(satirlar, yol, kup1), ensure_ascii=False, indent=1))


def _ist(a):
    a = np.asarray([v for v in a if v is not None and not np.isnan(v)], float)
    if len(a) == 0:
        return None
    return dict(n=int(len(a)), medyan=round(float(np.median(a)), 3), p95=round(float(np.percentile(a, 95)), 3),
                en_cok=round(float(a.max()), 3))


def ozet(sat, yol, kup1):
    o = {"kup1_konum": [round(kup1[0], 3), round(kup1[1], 3)], "kup2_konum": [1.15, 1.55],
         "yaratik": {"yol_m": round(float(yol["s"][-1]), 2), "hiz_min": float(yol["v"].min()), "hiz_max": float(yol["v"].max())}}
    for ad in ("yaratik", "kup1", "kup2"):
        d = {"olculen_kare": sum(1 for s in sat if f"{ad}_cm" in s)}
        d["neden"] = {}
        for s in sat:
            d["neden"][s[f"{ad}_neden"]] = d["neden"].get(s[f"{ad}_neden"], 0) + 1
        for dm in ("dur", "don", "ileri", None):
            ss = [s for s in sat if f"{ad}_cm" in s and (dm is None or s["durum"] == dm)]
            d[dm or "hepsi"] = dict(px=_ist([s[f"{ad}_px"] for s in ss]), cm=_ist([s[f"{ad}_cm"] for s in ss]),
                                    mesafe_m=_ist([s[f"{ad}_z"] for s in ss]))
        for kn in ("aruco", "aruco_uzak", "vo", "kor"):
            ss = [s for s in sat if f"{ad}_cm" in s and s["kaynak"] == kn]
            d[f"kaynak_{kn}"] = dict(px=_ist([s[f"{ad}_px"] for s in ss]), cm=_ist([s[f"{ad}_cm"] for s in ss]))
        # 1 sn (15 kare) pencerede birikmiş kayma: ardışık ölçülen karelerde vektör toplamı
        top = []
        seri = [(s["kare"], s.get(f"{ad}_cmx"), s.get(f"{ad}_cmz"), s.get(f"{ad}_pxx"), s.get(f"{ad}_pxy")) for s in sat]
        for k in range(0, len(seri) - 15):
            w = seri[k:k + 15]
            if all(e[1] is not None for e in w):
                top.append((math.hypot(sum(e[1] for e in w), sum(e[2] for e in w)),
                            math.hypot(sum(e[3] for e in w), sum(e[4] for e in w))))
        d["birikmis_1sn"] = dict(cm=_ist([t[0] for t in top]), px=_ist([t[1] for t in top]))
        d["olcum_artik_px"] = _ist([s.get(f"{ad}_artik") for s in sat])
        o[ad] = {**o.get(ad, {}), **d}
    gz = [s for s in sat if "yaratik_gizli" in s]
    o["gizlenme"] = dict(
        cizilen_kare=len(gz),
        kismi_ortulu_kare=sum(1 for s in gz if 0.05 < s["yaratik_gizli"] < 0.95),
        tam_ortulu_kare=sum(1 for s in gz if s["yaratik_gizli"] >= 0.95),
        sinir_kenara_px=_ist([s.get("ortme_sinir_px") for s in sat]),
        sinir_kenara_p90_px=_ist([s.get("ortme_sinir_p90") for s in sat]))
    ay = [s["ayak_golgede"] for s in sat if "ayak_golgede" in s]
    o["golge"] = dict(
        basan_ayak_golgede=f"{sum(int(a.split('/')[0]) for a in ay)}/{sum(int(a.split('/')[1]) for a in ay)}",
        yaratik_cogu_gizliyken_golge_gorunur=_ist([s.get("golge_gorunur") for s in gz if s["yaratik_gizli"] > 0.5]),
        yaratik_gorunurken_golge_gorunur=_ist([s.get("golge_gorunur") for s in gz if s["yaratik_gizli"] < 0.05]))
    dil = {}
    for ad_, (a0, a1) in {"0-1m": (0, 1), "1-2m": (1, 2), "2m+": (2, 99)}.items():
        ss = [s for s in gz if "yaratik_mesafe" in s and a0 <= s["yaratik_mesafe"] < a1 and s["yaratik_piksel"] > 150]
        dil[ad_] = dict(kare=len(ss), gizli_ort=round(float(np.mean([s["yaratik_gizli"] for s in ss])), 4) if ss else None,
                        gizli_10dan_fazla=sum(1 for s in ss if s["yaratik_gizli"] > 0.10))
    o["gizlenme"]["mesafe_dilimi"] = dil
    dg = sum(s.get("gizli_sutun_dogru", 0) for s in sat)
    yn = sum(s.get("gizli_sutun_yanlis", 0) for s in sat)
    o["gizlenme"]["zemin_temas_testi"] = dict(dogru_sutun=dg, yanlis_sutun=yn,
                                             yanlis_orani=round(yn / max(dg + yn, 1), 3),
                                             kare_cogu_yanlis=sum(1 for s in sat if s.get("gizli_sutun_yanlis", 0) > s.get("gizli_sutun_dogru", 0)))
    # aynı karede yaratık ve küp kayması (eşleşik), yön benzerliği
    es = {}
    for c in ("kup1", "kup2"):
        pr = [s for s in sat if "yaratik_px" in s and f"{c}_px" in s]
        cos = []
        for s in pr:
            a_ = np.array([s["yaratik_pxx"], s["yaratik_pxy"]]); b_ = np.array([s[f"{c}_pxx"], s[f"{c}_pxy"]])
            if np.linalg.norm(a_) > 0.8 and np.linalg.norm(b_) > 0.8:
                cos.append(float(a_ @ b_ / (np.linalg.norm(a_) * np.linalg.norm(b_))))
        es[c] = dict(kare=len(pr), yaratik_px=_ist([s["yaratik_px"] for s in pr]), kup_px=_ist([s[f"{c}_px"] for s in pr]),
                     yon_kosinus=_ist(cos))
    o["esles"] = es
    o["buyuk_kaymalar"] = [dict(kare=s["kare"], durum=s["durum"], kaynak=s["kaynak"], gap_once=s["gap_once"],
                                poz_cm=s["poz_sicrama_cm"], poz_deg=s["poz_sicrama_deg"],
                                **{f"{c}_px": s.get(f"{c}_px") for c in ("yaratik", "kup1", "kup2")})
                           for s in sat if any((s.get(f"{c}_px") or 0) > 5 for c in ("yaratik", "kup1", "kup2"))]
    return o


if __name__ == "__main__":
    main()
