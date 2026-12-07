"""Yön testi: aynı yaratığı kaydın üstüne 1, 4 ve 8 yönlü resimle yerleştirip yan yana video üretir.

Robot konumu poz.json'dan (M0 işaretine göre gerçek konum). Yaratık M0 çerçevesinde sabit bir
noktada durur ve yerinde yavaşça döner, böylece bütün açılar ve resim geçişleri görülür.
Sanal kamera yaratığa bakar (oyuncunun başını çevirmesi gibi).

Resimler (kes.py çıktısı, baş solda): 0 ön, 1 ön çapraz, 2 yan, 3 arka çapraz (baş sağda), 4 arka.
Kullanım: python yerlestir.py [ad]   -> cikti/<ad>_yon_testi.mp4 ve örnek kareler
"""
import csv
import json
import math
import os
import subprocess
import sys

import cv2
import numpy as np

KOK = os.path.abspath(os.path.join(os.path.dirname(__file__), "..", ".."))
sys.path.insert(0, os.path.join(KOK, "robot/jetson/surus_koprusu"))
import teta_geometri as teta  # noqa: E402

BURA = os.path.dirname(os.path.abspath(__file__))
KAYIT = os.path.join(KOK, "veri_setleri/datasets-v1/oda_15fps")
AD = sys.argv[1] if len(sys.argv) > 1 else "barghest"

H_KAM = 0.172          # kamera yüksekliği (adim2_sonuc.json, h_kam_cm 17.21)
YARATIK_XZ = (0.45, 1.75)  # M0 çerçevesinde (m)
YARATIK_BOY = 0.25     # resmin tam yüksekliği (m), robot boyunda
GOLGE = (0.14, 0.08)   # gölge yarı eksenleri (m): ileri, yan
DONUS_HIZI = 40.0      # derece/sn, yaratığın kendi etrafında dönüşü
KARELER = (0, 248)     # M0'ın sürekli göründüğü bölüm
GEN, YUK, FOV, EGIM = 480, 360, 75.0, 6.0


def resimleri_yukle():
    ims = [cv2.imread(os.path.join(BURA, "resimler", f"{AD}_{i}.png"), cv2.IMREAD_UNCHANGED) for i in range(5)]
    ayna = lambda im: im[:, ::-1].copy()  # noqa: E731
    # Açı θ: robot yaratığın soluna doğru pozitif (derece). Sol taraftan bakınca baş solda görünür.
    sekiz = {0: ims[0], 45: ims[1], 90: ims[2], 135: ayna(ims[3]), 180: ims[4],
             -45: ayna(ims[1]), -90: ayna(ims[2]), -135: ims[3]}
    dort = {0: ims[0], 90: ims[2], 180: ims[4], -90: ayna(ims[2])}
    bir = {0: ims[0]}
    return [("1 yön", bir), ("4 yön", dort), ("8 yön", sekiz)]


def sec(set_, teta_deg):
    adim = 360 // len(set_) if len(set_) > 1 else 360
    if len(set_) == 1:
        return set_[0], 0
    k = int(round(teta_deg / adim)) * adim
    k = (k + 180) % 360 - 180
    if k == -180:
        k = 180
    return set_[k], k


def pozlari_hazirla():
    P = json.load(open(os.path.join(BURA, "poz.json")))
    a, b = KARELER
    idx = np.arange(a, b)
    var = np.array([P[i] is not None for i in idx])
    x = np.array([P[i]["x"] if P[i] else np.nan for i in idx])
    z = np.array([P[i]["z"] if P[i] else np.nan for i in idx])
    yaw = np.array([P[i]["yaw"] if P[i] else np.nan for i in idx])
    iv = np.nonzero(var)[0]
    yaw_u = np.unwrap(yaw[iv])
    x = np.interp(np.arange(len(idx)), iv, x[iv])
    z = np.interp(np.arange(len(idx)), iv, z[iv])
    yaw = np.interp(np.arange(len(idx)), iv, yaw_u)
    # hafif yumuşatma (ArUco titremesi)
    k = np.exp(-0.5 * (np.arange(-3, 4) / 1.5) ** 2)
    k /= k.sum()
    pad = lambda s: np.convolve(np.pad(s, 3, mode="edge"), k, mode="valid")  # noqa: E731
    return idx, pad(x), pad(z), pad(yaw)


def m0_den_robota(qx, qz, rx, rz, ryaw):
    F = np.array([math.sin(ryaw), math.cos(ryaw)])
    R = np.array([F[1], -F[0]])
    d = np.array([qx - rx, qz - rz])
    return float(d @ R), float(d @ F)


def kamera(yaw_deg):
    return teta.SanalKamera(yaw_deg, FOV, GEN, YUK, EGIM)


def projekte(kam, P):
    """Robot çerçevesindeki 3B noktalar (N,3) -> sanal kamera pikseli (N,2), derinlik (N,)."""
    c = np.asarray(P, float) @ kam.R  # (sağ, aşağı, ileri)
    u = kam.f * c[:, 0] / c[:, 2] + kam.cx
    v = kam.f * c[:, 1] / c[:, 2] + kam.cy
    return np.stack([u, v], -1), c[:, 2]


def ciz(arka, kam, cx, cz, yuz_yaw_rob, im):
    out = arka.copy()
    # gölge: zeminde, yaratığın yönüne göre döndürülmüş elips
    F = np.array([math.sin(yuz_yaw_rob), math.cos(yuz_yaw_rob)])
    S = np.array([F[1], -F[0]])
    t = np.linspace(0, 2 * math.pi, 40, endpoint=False)
    pts = [(cx + GOLGE[0] * math.cos(a) * F[0] + GOLGE[1] * math.sin(a) * S[0], -H_KAM,
            cz + GOLGE[0] * math.cos(a) * F[1] + GOLGE[1] * math.sin(a) * S[1]) for a in t]
    uv, dz = projekte(kam, pts)
    if (dz > 0.05).all():
        m = np.zeros(out.shape[:2], np.uint8)
        cv2.fillPoly(m, [np.round(uv).astype(np.int32)], 255)
        m = cv2.GaussianBlur(m, (0, 0), 4).astype(np.float32)[..., None] / 255 * 0.55
        out = (out * (1 - m)).astype(np.uint8)
    # resim: ayak ortası zeminde, kameraya dönük düz pano
    (uf, vf), (ut, vt) = projekte(kam, [(cx, -H_KAM, cz), (cx, -H_KAM + YARATIK_BOY, cz)])[0]
    h = vf - vt
    if h < 4:
        return out
    w = h * im.shape[1] / im.shape[0]
    x0, y0 = int(round(uf - w / 2)), int(round(vf - h))
    ri = cv2.resize(im, (max(1, int(round(w))), max(1, int(round(h)))), interpolation=cv2.INTER_AREA)
    xa, ya = max(0, x0), max(0, y0)
    xb, yb = min(GEN, x0 + ri.shape[1]), min(YUK, y0 + ri.shape[0])
    if xb <= xa or yb <= ya:
        return out
    parca = ri[ya - y0:yb - y0, xa - x0:xb - x0]
    a = parca[:, :, 3:4].astype(np.float32) / 255
    out[ya:yb, xa:xb] = (parca[:, :, :3] * a + out[ya:yb, xa:xb] * (1 - a)).astype(np.uint8)
    return out


def main():
    setler = resimleri_yukle()
    idx, rx, rz, ryaw = pozlari_hazirla()
    kareler = list(csv.DictReader(open(os.path.join(KAYIT, "kareler.csv"))))
    mjpg = open(os.path.join(KAYIT, "kareler.mjpg"), "rb")
    os.makedirs(os.path.join(BURA, "cikti"), exist_ok=True)
    yol = os.path.join(BURA, "cikti", f"{AD}_yon_testi.mp4")
    W = GEN * 3
    ff = subprocess.Popen(["ffmpeg", "-y", "-loglevel", "error", "-f", "rawvideo", "-pix_fmt", "bgr24",
                           "-s", f"{W}x{YUK}", "-r", "15", "-i", "-", "-c:v", "libx264", "-pix_fmt", "yuv420p",
                           "-crf", "20", yol], stdin=subprocess.PIPE)
    kam_yaw = None
    t0 = int(kareler[idx[0]]["t_ms"])
    ornekler = []
    for j, i in enumerate(idx):
        k = kareler[i]
        mjpg.seek(int(k["ofset"]))
        bgr = cv2.imdecode(np.frombuffer(mjpg.read(int(k["bayt"])), np.uint8), cv2.IMREAD_COLOR)
        t = (int(k["t_ms"]) - t0) / 1000.0
        cx, cz = m0_den_robota(*YARATIK_XZ, rx[j], rz[j], ryaw[j])
        # yaratığın M0'daki yüz yönü zamanla döner -> robot çerçevesine çevir
        yuz_m0 = math.radians(180.0 + DONUS_HIZI * t)  # başta M0'a (robota doğru) bakar
        yuz_rob = yuz_m0 - ryaw[j]
        # θ: yaratıktan robota vektörün yaratığın yönüne göre açısı (sol pozitif)
        F = np.array([math.sin(yuz_rob), math.cos(yuz_rob)])
        L = np.array([-F[1], F[0]])
        d = np.array([-cx, -cz])
        teta_deg = math.degrees(math.atan2(d @ L, d @ F))
        hedef = math.degrees(math.atan2(cx, cz))
        if kam_yaw is None:
            kam_yaw = hedef
        kam_yaw += ((hedef - kam_yaw + 180) % 360 - 180) * 0.35
        kam = kamera(kam_yaw)
        arka = cv2.remap(bgr, kam._m1, kam._m2, cv2.INTER_LINEAR, borderMode=cv2.BORDER_CONSTANT)
        paneller = []
        for ad, set_ in setler:
            im, kk = sec(set_, teta_deg)
            p = ciz(arka, kam, cx, cz, yuz_rob, im)
            cv2.rectangle(p, (0, 0), (GEN, 26), (20, 20, 20), -1)
            cv2.putText(p, f"{ad}   aci {teta_deg:+5.0f}  resim {kk:+d}", (8, 18), cv2.FONT_HERSHEY_SIMPLEX, 0.5, (230, 230, 230), 1, cv2.LINE_AA)
            paneller.append(p)
        kare = np.hstack(paneller)
        ff.stdin.write(kare.tobytes())
        if j in (10, 60, 120, 180):
            cv2.imwrite(os.path.join(BURA, "cikti", f"ornek_{j}.jpg"), kare)
    ff.stdin.close()
    ff.wait()
    print("yazıldı:", yol, len(idx), "kare")


if __name__ == "__main__":
    main()
