"""PatchMatch surucusu icin girdi klasoru hazirlar (h1 haritasi).
Kip 1 (varsayilan): anahtar kareler, zaman sirasiyla.
Kip 2 (--siklik D): kare pozlari (poz.jsonl), yalniz OTELEMEYE gore secim: son secilenden en az D birim (harita birimi) yer degistirince yeni gorunum.
  Robot dururken / yerinde donerken gorunum alinmaz. Izlemenin baslamadigi kareler atlanir.
  Poz duzeltmesi: poz.jsonl anlik (cevrim ici) poz, harita.msg ise iyilestirilmis son poz. Anahtar kare anlarinda ikisinin konum farki olculur;
  ortanca > 2 cm ise her kare en yakin (zamanca) anahtar kareye baglanir: T_kare_son = T_ak_son @ inv(T_ak_anlik) @ T_kare_anlik. Degilse duzeltmesiz.
  Seyrek noktalar: zamanca en yakin anahtar karenin landmark'lari.
  python tools/slam_deneme/yogun_girdi_hazirla.py [--harita kayitlar/slam/sonuc/h1] [--cikti kayitlar/slam/yogun/girdi_h1] [--siklik 0.015]
Her gorunum NNN icin: NNN.png (640x320 BGR), NNN_maske.png (0 = kullanma), NNN_poz.txt (R_cw satir sirasi 9 sayi + t_cw 3 sayi, dunya->kamera),
NNN_seyrek.txt (dunya xyz), index.txt (NNN kf_id kare_no t_sn).
rot_cw dordeyi (x,y,z,w) sirasindadir (Eigen coeffs; kimlik = [0,0,0,1]); harita.json'daki poz_wc ile capraz dogrulanir."""
import argparse
import json
import os
import sys

import cv2
import msgpack
import numpy as np

sys.path.insert(0, os.path.dirname(__file__))
from derinlik_ortak import harita_yukle, kare_numarasi  # noqa: E402

OLCEK = 3.349


def dordey_matris(q):
    x, y, z, w = q
    n = np.sqrt(x * x + y * y + z * z + w * w)
    x, y, z, w = x / n, y / n, z / n, w / n
    return np.array([[1 - 2 * (y * y + z * z), 2 * (x * y - z * w), 2 * (x * z + y * w)],
                     [2 * (x * y + z * w), 1 - 2 * (x * x + z * z), 2 * (y * z - x * w)],
                     [2 * (x * z - y * w), 2 * (y * z + x * w), 1 - 2 * (x * x + y * y)]])


def yaz(cikti, ad, img, maske_k, R, t, X, a):
    cv2.imwrite(os.path.join(cikti, ad + ".png"), img)
    cv2.imwrite(os.path.join(cikti, ad + "_maske.png"), maske_k)
    np.savetxt(os.path.join(cikti, ad + "_poz.txt"), np.concatenate([R.ravel(), t])[None], fmt="%.17g")
    np.savetxt(os.path.join(cikti, ad + "_seyrek.txt"), X, fmt="%.17g")


def ana():
    ap = argparse.ArgumentParser(description=__doc__, formatter_class=argparse.RawDescriptionHelpFormatter)
    ap.add_argument("--harita", default="kayitlar/slam/sonuc/h1")
    ap.add_argument("--kareler", default="kayitlar/slam/ekdortgen_olcum_ham")
    ap.add_argument("--maske", default=None, help="1280x640 maske (255 = kullan); ontanim <kareler>/maske.png")
    ap.add_argument("--cikti", default="kayitlar/slam/yogun/girdi_h1")
    ap.add_argument("--en", type=int, default=640)
    ap.add_argument("--boy", type=int, default=320)
    ap.add_argument("--siklik", type=float, default=None, help="kip 2: en az bu kadar (harita birimi) yer degistirince gorunum al")
    ap.add_argument("--duzeltme", choices=["otomatik", "var", "yok"], default="otomatik")
    a = ap.parse_args()
    os.makedirs(a.cikti, exist_ok=True)
    m = msgpack.unpackb(open(os.path.join(a.harita, "harita.msg"), "rb").read(), raw=False, strict_map_key=False)
    _, KF = harita_yukle(os.path.join(a.harita, "harita.json"))
    kare = kare_numarasi(KF, os.path.join(a.kareler, "zamanlar.csv"))
    maske = cv2.imread(a.maske or os.path.join(a.kareler, "maske.png"), cv2.IMREAD_GRAYSCALE)
    maske = np.where(maske > 127, 255, 0).astype(np.uint8)
    h = maske.shape[0]
    maske[: int(0.06 * h)] = 0          # kutup bantlari (ayar_yogun.yaml mask_rectangles ile ayni)
    maske[int(0.94 * h):] = 0
    maske_k = cv2.resize(maske, (a.en, a.boy), interpolation=cv2.INTER_NEAREST)
    L = m["landmarks"]
    sira = sorted(range(len(KF)), key=lambda i: KF[i]["t"])
    # anahtar kare poz ve landmark'lari
    Rcw, tcw, Xs = {}, {}, {}
    hata_max = 0.0
    for i in range(len(KF)):
        k = KF[i]
        e = m["keyframes"][str(k["id"])]
        R = dordey_matris(e["rot_cw"])
        t = np.array(e["trans_cw"], dtype=float)
        Rwc, c = k["T_wc"][:3, :3], k["T_wc"][:3, 3]
        hata_max = max(hata_max, np.abs(Rwc - R.T).max(), np.abs(c + R.T @ t).max())
        ids = [j for j in e["lm_ids"] if j >= 0]
        Xs[i] = np.array([L[str(j)]["pos_w"] if str(j) in L else L[j]["pos_w"] for j in ids], dtype=float)
        Rcw[i], tcw[i] = R, t
    print("poz capraz-dogrulama (poz_wc vs dordey) en buyuk sapma: %.2e" % hata_max)
    idx = []
    if a.siklik is None:
        for n, i in enumerate(sira):
            k = KF[i]
            kn, fark = kare[i]
            img = cv2.resize(cv2.imread(os.path.join(a.kareler, "%06d.jpg" % kn)), (a.en, a.boy), interpolation=cv2.INTER_AREA)
            ad = "%03d" % n
            yaz(a.cikti, ad, img, maske_k, Rcw[i], tcw[i], Xs[i], a)
            idx.append("%s %d %d %.4f" % (ad, k["id"], kn, k["t"]))
        open(os.path.join(a.cikti, "index.txt"), "w").write("\n".join(idx) + "\n")
        print("kip 1: gorunum %d" % len(sira))
        return
    # ---- kip 2
    z = np.loadtxt(os.path.join(a.kareler, "zamanlar.csv"), delimiter=",", skiprows=1)
    z_kare, z_t = z[:, 1].astype(int), z[:, 2]
    P = [json.loads(s) for s in open(os.path.join(a.harita, "poz.jsonl"), encoding="utf-8")]
    fr = []   # (t_ms, kare, T_wc anlik)
    for j in P:
        mm = j.get("poz_wc") or j.get("poz_cw")
        if mm and j.get("izleniyor", True):
            fr.append((float(j["t_ms"]), int(z_kare[int(np.argmin(np.abs(z_t - j["t_ms"])))]), np.array(mm, float).reshape(4, 4)))
    ft = np.array([f[0] for f in fr])
    print("poz.jsonl: %d kare izleniyor" % len(fr))
    # anahtar kare anlik pozu (t en yakin kare)
    kt = np.array([KF[i]["t"] * 1000.0 for i in range(len(KF))])
    onl, fark = {}, []
    for i in range(len(KF)):
        f = fr[int(np.argmin(np.abs(ft - kt[i])))]
        onl[i] = f[2]
        fark.append(np.linalg.norm(f[2][:3, 3] - KF[i]["T_wc"][:3, 3]))
    fark = np.array(fark)
    print("anlik-son poz konum farki (anahtar kare anlarinda, %d adet): ortanca %.4f birim = %.1f cm, en buyuk %.4f birim = %.1f cm, %%90 %.4f birim"
          % (len(fark), np.median(fark), np.median(fark) * OLCEK * 100, fark.max(), fark.max() * OLCEK * 100, np.percentile(fark, 90)))
    duz = (np.median(fark) * OLCEK > 0.02) if a.duzeltme == "otomatik" else (a.duzeltme == "var")
    print("duzeltme uygulaniyor: %s (esik: ortanca > 2 cm)" % duz)
    secili, son_c = [], None
    kn_idx = []
    for (tm, kn, T) in fr:
        i = int(np.argmin(np.abs(kt - tm)))   # zamanca en yakin anahtar kare
        if duz:
            T = KF[i]["T_wc"] @ np.linalg.inv(onl[i]) @ T
        c = T[:3, 3]
        if son_c is None or np.linalg.norm(c - son_c) >= a.siklik:
            secili.append((tm, kn, T, i))
            son_c = c
    print("secilen gorunum: %d (d = %.4f birim = %.1f cm)" % (len(secili), a.siklik, a.siklik * OLCEK * 100))
    for n, (tm, kn, T, i) in enumerate(secili):
        Rc = T[:3, :3].T
        t = -Rc @ T[:3, 3]
        img = cv2.resize(cv2.imread(os.path.join(a.kareler, "%06d.jpg" % kn)), (a.en, a.boy), interpolation=cv2.INTER_AREA)
        ad = "%03d" % n
        yaz(a.cikti, ad, img, maske_k, Rc, t, Xs[i], a)
        idx.append("%s %d %d %.4f" % (ad, KF[i]["id"], kn, tm / 1000.0))
    open(os.path.join(a.cikti, "index.txt"), "w").write("\n".join(idx) + "\n")


if __name__ == "__main__":
    ana()
