"""Model derinliğini seyrek SLAM haritasına karşı ölçer: B (ölçek: m / harita birimi) ve C (zemin / kamera yüksekliği).
Kullanım: python tools/slam_deneme/derinlik_olc.py --harita kayitlar/slam/sonuc/h1/harita.json --derinlik kayitlar/slam/derinlik/h1_fp32 --maske kayitlar/slam/ekdortgen_olcum_ham/maske.png --cikti kayitlar/slam/derinlik/h1_fp32
Yazar: olcek_tablosu.csv (kare başına medyan oran), olcek_ozet.json, zemin_tablosu.csv. Derinlik npy: 512x1024 metre (derinlik_cikar.py)."""
import argparse, json, os, sys
import numpy as np, cv2
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from derinlik_ortak import *

BANT = 3.35  # m / harita birimi (2,00 m bant)


def yukle(dizin, kid, maske):
    d = np.load(os.path.join(dizin, "%06d.npy" % kid)).astype(np.float32)
    g = np.load(os.path.join(dizin, "%06d.mask.npy" % kid)).astype(bool)
    return d, g & maske


def main():
    ap = argparse.ArgumentParser()
    ap.add_argument("--harita", required=True); ap.add_argument("--derinlik", required=True)
    ap.add_argument("--maske", required=True); ap.add_argument("--cikti", required=True)
    ap.add_argument("--kamera_yuksekligi", type=float, default=0.17)
    a = ap.parse_args()
    P, KF = harita_yukle(a.harita)
    pid = {int(p[4]): p[:3] for p in P}
    m = cv2.imread(a.maske, 0)
    m = cv2.resize(m, (1024, 512), interpolation=cv2.INTER_NEAREST) > 127
    H, W = 512, 1024
    dirs, LAT = yon_izgarasi(H, W)
    # kutup şeridi (aşırı gerilmiş) ölçümlere katılmaz: stella ayarındaki %6 ile aynı
    kutup = (np.arange(H) / H < 0.06) | (np.arange(H) / H > 0.94)
    m &= ~kutup[:, None]
    satirlar, tum = [], []
    zemin = []
    for k in KF:
        kid = k["id"]
        if not os.path.exists(os.path.join(a.derinlik, "%06d.npy" % kid)):
            continue
        d, ok = yukle(a.derinlik, kid, m)
        ids = [g for g in k["gozlem"] if g in pid]
        X = np.array([pid[g] for g in ids]).reshape(-1, 3)
        pc = kameraya(k["T_wc"], X)
        r = np.linalg.norm(pc, axis=1)
        u, v = yon_to_piksel(pc / r[:, None], W, H)
        ui = np.clip(u.astype(int), 0, W - 1); vi = np.clip(v.astype(int), 0, H - 1)
        iyi = ok[vi, ui]
        # 3x3 medyan derinlik
        dm = np.array([np.median(d[max(0, y - 1):y + 2, max(0, x - 1):x + 2]) for x, y in zip(ui, vi)])
        iyi &= (dm > 0.05) & (dm < 99)
        if iyi.sum() < 8:
            continue
        oran = dm[iyi] / r[iyi]
        s = float(np.median(oran))
        for rr, dd, oo in zip(r[iyi], dm[iyi], oran):
            tum.append((kid, rr, dd, oo))
        bag = np.abs(dm[iyi] - s * r[iyi]) / (s * r[iyi])
        satirlar.append((kid, int(iyi.sum()), s, float(np.median(bag))))
        # C: zemin. ufuk altı (lat < -0.15 rad = ~9 derece aşağı), maskesiz
        sel = ok & (LAT < -0.15)
        Y = dirs[sel] * d[sel][:, None]
        y = Y[:, 1]   # aşağı pozitif
        y = y[(y > 0.02) & (y < 1.2)]
        if len(y) < 500:
            continue
        hist, kenar = np.histogram(y, bins=np.arange(0.02, 1.2, 0.02))
        j = int(np.argmax(hist)); mod = 0.5 * (kenar[j] + kenar[j + 1])
        yy = y[np.abs(y - mod) < 0.04]
        zemin.append((kid, float(np.median(yy)), len(yy) / sel.sum()))
    os.makedirs(a.cikti, exist_ok=True)
    with open(os.path.join(a.cikti, "olcek_tablosu.csv"), "w") as f:
        f.write("anahtar_id,nokta,olcek_m_per_birim,kare_ici_bagil_hata_medyan\n")
        for s in satirlar:
            f.write("%d,%d,%.4f,%.4f\n" % s)
    with open(os.path.join(a.cikti, "zemin_tablosu.csv"), "w") as f:
        f.write("anahtar_id,kamera_yuksekligi_m,zemin_piksel_orani\n")
        for z in zemin:
            f.write("%d,%.4f,%.4f\n" % z)
    S = np.array([s[2] for s in satirlar])
    T = np.array(tum)  # kid, r_birim, d_model, oran
    ozet = {"kare": len(S), "olcek_medyan": float(np.median(S)), "p10": float(np.percentile(S, 10)), "p90": float(np.percentile(S, 90)),
            "min": float(S.min()), "max": float(S.max()), "bant": BANT,
            "bant_farki_yuzde": float((np.median(S) / BANT - 1) * 100),
            "kare_ici_bagil_hata_medyan_yuzde": float(np.median([s[3] for s in satirlar]) * 100)}
    # kare başına ölçek uygulanmış metrik uzaklıklara göre sınıflar; oranın uzaklıkla değişimi (global bant ölçeği ile)
    sk = {int(s[0]): s[2] for s in satirlar}
    ss = np.array([sk[int(t)] for t in T[:, 0]])
    metrik = ss * T[:, 1]
    bag = np.abs(T[:, 2] - metrik) / metrik
    for ad, lo, hi in (("yakin_lt2", 0, 2), ("orta_2_5", 2, 5), ("uzak_gt5", 5, 1e9)):
        s_ = (metrik >= lo) & (metrik < hi)
        ozet[ad] = {"n": int(s_.sum()), "bagil_hata_medyan_yuzde": float(np.median(bag[s_]) * 100) if s_.any() else None}
    # bant ölçeğiyle (tek global 3,35) uzaklık sınıfına göre model/harita oranı medyanı: sistematik değişim var mı
    gl = T[:, 1] * BANT
    ozet["oran_uzaklik_siniflari_bant_olcegi"] = {}
    for lo, hi in ((0, 1), (1, 2), (2, 3), (3, 5), (5, 8), (8, 1e9)):
        s_ = (gl >= lo) & (gl < hi)
        if s_.sum() > 20:
            ozet["oran_uzaklik_siniflari_bant_olcegi"]["%g-%g m" % (lo, hi)] = {"n": int(s_.sum()), "oran_medyan": float(np.median(T[s_, 3])),
                                                                                  "model_m_medyan": float(np.median(T[s_, 2]))}
    Z = np.array([z[1] for z in zemin])
    if len(Z):
        ozet["zemin"] = {"kare": len(Z), "kamera_yuksekligi_m_medyan": float(np.median(Z)), "p10": float(np.percentile(Z, 10)),
                         "p90": float(np.percentile(Z, 90)), "min": float(Z.min()), "max": float(Z.max()), "gercek": a.kamera_yuksekligi}
    np.save(os.path.join(a.cikti, "olcek_ham_nokta.npy"), T.astype(np.float32))
    json.dump(ozet, open(os.path.join(a.cikti, "olcek_ozet.json"), "w"), indent=1)
    print(json.dumps(ozet, indent=1))


if __name__ == "__main__":
    main()
