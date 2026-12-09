"""Açık zemin kuralını (acik_zemin.py) sim kaydında ölçer ve video üretir.

Kıyas: gerçek z-tampondan nesnenin görünen payı (≥ %50 ise "görünür olmalı"). Kuralın saydamlığı ≥ 0,5 ise
görünür sayılır. Kural birleşik: harita (acik_zemin) ya da canlı bütün kipi (ayaktan derinlikli sıralama,
3 kare, 0,33 sn) gizli diyorsa nesne solar. İkisi ayrı ayrı da ölçülür.
MiDaS çıktısı cikti/<senaryo>/onbellek.npz'de saklanır (yoksa üretilir).

    <venv>/bin/python tools/sim_ortme/acik_sim.py acik
"""
import json
import math
import os
import subprocess
import sys

import cv2
import numpy as np

import analiz as A  # sys.argv[1] senaryo adı (analiz SENARYO'yu oradan alır)
import acik_zemin as AZ
import harita as HR
import yol1

SEN = A.SENARYO
POZ = (float(os.environ.get("POZ_CM", 0)) / 100, math.radians(float(os.environ.get("POZ_DER", 0))))
VIDEO = os.environ.get("VIDEO", "1") == "1"
YAKIN = float(os.environ.get("YAKIN", 1.6))  # ölçüm yalnız bu uzaklık içindeki karelerde (ötesi bilerek solar)
AD = {1: "Yaratık", 2: "Eşya 1", 3: "Eşya 2"} if SEN == "acik" else {k: v.split(" (")[0] for k, v in A.NESNE.items()}
HR_KW = json.loads(os.environ.get("HR_KW", json.dumps(AZ.HARITA_AYAR)))
GZ_KW = json.loads(os.environ.get("GZ_KW", "{}"))


def onbellek(meta):
    yol = os.path.join(A.CIKTI, "onbellek.npz")
    if os.path.exists(yol):
        d = np.load(yol)
        return d["Z"], d["G"]
    midas, rs, prev_ab = A.hat.Midas(), np.random.default_rng(0), None
    N = meta["N"]
    Z = np.zeros((N, A.PH, A.PW), np.float16)
    G = np.zeros((N, A.PH, A.PW), np.uint8)
    for i in range(N):
        front = A.theta_gibi(A.oku(i, "rgb"), rs)
        ham = midas.ham(front)
        _, prev_ab = A.hat.midas_metrik(ham, prev_ab)
        p = cv2.resize(ham, (A.PW, A.PH), interpolation=cv2.INTER_LINEAR)
        g = cv2.cvtColor(front, cv2.COLOR_BGR2GRAY)
        z = A.O.esdeger_dogru(yol1.jbu(p.astype(np.float32), g.astype(np.float32) / 255), A.O.cetvel_dogru(p))
        Z[i], G[i] = np.where(np.isfinite(z) & (z > 0), z, 12.0), g
    np.savez(yol, Z=Z, G=G)
    return Z, G


def main():
    meta = json.load(open(os.path.join(A.CIKTI, "meta.json")))
    N = meta["N"]
    Z, G = onbellek(meta)
    rs = np.random.default_rng(3)
    hr = HR.Harita(**HR_KW)
    gz = AZ.Gorunurluk(hr, **GZ_KW)
    butun = {k: A.O.Butun() for k in A.NESNE}
    sabit = {2: (meta["kup1"]["x"], meta["kup1"]["z"]), 3: (meta["kup2"]["x"], meta["kup2"]["z"])}
    kayit = []
    s = 0.6
    pw, ph = int(A.PW * s), int(A.PH * s)
    OW, OH = 8 + 4 * (pw + 8), 44 + ph + 8 + 26
    if VIDEO:
        ff = subprocess.Popen(["ffmpeg", "-y", "-loglevel", "error", "-f", "rawvideo", "-pix_fmt", "bgr24", "-s", f"{OW}x{OH}",
                               "-r", "15", "-i", "-", "-c:v", "libx264", "-preset", "slow", "-crf", "23", "-pix_fmt", "yuv420p",
                               "-movflags", "+faststart", os.path.join(A.CIKTI, "acik_zemin.mp4")], stdin=subprocess.PIPE)
        rs_g = np.random.default_rng(0)
    for i in range(N):
        rb = meta["pozlar"][i]["robot"]
        rbg = {"x": rb["x"] + rs.normal(0, POZ[0]), "z": rb["z"] + rs.normal(0, POZ[0]), "th": rb["th"] + rs.normal(0, POZ[1])}
        kam = yol1.kamera(rbg)
        z = Z[i].astype(np.float32)
        hr.isle(z, kam=kam)
        sz, vz, vk = A.oku(i, "sahne_z"), A.oku(i, "sanal_z"), A.oku(i, "sanal_kim")
        zd = HR.ayak_duzelt(z, ayak_carpan=1.0, sadece_uzat=True, menzil=4.0, yay=True)
        ya = meta["pozlar"][i]["yaratik"]
        konum = {1: (ya["x"], ya["z"]), **sabit}
        r = {"i": i}
        alfa_k, alfa_b = {}, {}
        for kim in A.NESNE:
            a, bilgi = gz.adim(kim, *konum[kim], kam[1])
            m = vk == kim
            n = int(m.sum())
            gp = float((A.O.gor_sirali(zd, vz, A.PAY)[m] < 0.5).mean()) if n > 40 else None
            alfa_b[kim] = butun[kim].guncelle(gp)
            alfa_h = a
            a = gz.son_alfa(min(a, alfa_b[kim]), bilgi)   # birleşik: harita ya da canlı bütün kipi gizli diyorsa solar, uzakta solar
            alfa_k[kim] = a
            if n > 40:
                gercek = float((sz[m] >= vz[m] - 0.005).mean())
                r[kim] = dict(gercek=round(gercek, 3), kural=round(a, 3), harita=round(alfa_h, 3), butun=round(alfa_b[kim], 3), engel=round(bilgi["engel"], 3),
                              giris=round(bilgi["giris"], 3), uzak=round(bilgi["uzak"], 2))
        kayit.append(r)
        if VIDEO:
            front = A.theta_gibi(A.oku(i, "rgb"), rs_g).astype(np.float32)
            vr = A.oku(i, "sanal_rgba")
            gercek_vis = np.where(sz < vz - 0.005, 0.0, 1.0).astype(np.float32)
            vis_k = np.ones((A.PH, A.PW), np.float32)
            vis_b = np.ones((A.PH, A.PW), np.float32)
            vis_h = np.ones((A.PH, A.PW), np.float32)
            for kim in A.NESNE:
                vis_k[vk == kim] = alfa_k[kim]
                vis_b[vk == kim] = alfa_b[kim]
                if kim in r:
                    vis_h[vk == kim] = r[kim]["harita"]
            poz = dict(meta["pozlar"][i])
            paneller = [("Gerçek örtme (z-tampon)", A.bindir(front, vr, gercek_vis)),
                        ("Birleşik: harita ya da canlı bütün kipi, solarak", A.bindir(front, vr, vis_k)),
                        ("Yalnız harita (bütün nesne)", A.bindir(front, vr, vis_h)),
                        ("Harita, kuşbakışı", A.kusbakisi(hr, poz, pw, ph, *A.KUS_SINIR.get(SEN, ())))]
            tuval = np.full((OH, OW, 3), (24, 22, 21), np.uint8)
            for k, (_, img) in enumerate(paneller):
                x = 8 + k * (pw + 8)
                tuval[44:44 + ph, x:x + pw] = cv2.resize(img, (pw, ph), interpolation=cv2.INTER_AREA)
            from olc_ve_ciz import Yazici, font
            yz = Yazici(tuval)
            yz.yaz((8, 10), "Açık zemin kuralı · simülasyon", font(16, True))
            asama = next((a["ad"] for a in meta["asamalar"] if a["t0"] <= i / 15 < a["t1"]), meta["asamalar"][-1]["ad"])
            yz.yaz((OW - 8, 12), f"{asama} · kare {i} · {i / 15:.1f} sn", font(12), (190, 190, 190), "ra")
            for k, (ad, _) in enumerate(paneller):
                yz.rozet((8 + k * (pw + 8) + 8, 54), ad, font(12), (0, 0, 0, 170), (239, 239, 239))
            ozet = "   ".join(f"{AD[k]} {alfa_k[k]:.2f}" for k in A.NESNE if k in r)
            yz.rozet((8 + pw + 8 + 8, 44 + ph - 22), ozet or "nesne görüşte değil", font(11), (0, 0, 0, 150), (239, 239, 239))
            yz.yaz((8, OH - 20), "Saydamlık: 1 görünür, 0 yok. Harita: renk eşya yüksekliği, koyu boş zemin, gri bilinmiyor, ince çizgi gerçek eşya, sarı robot, pembe yaratık.",
                   font(11), (160, 160, 160))
            ff.stdin.write(yz.bgr().tobytes())
    if VIDEO:
        ff.stdin.close()
        ff.wait()
    # ölçüm: nesne ve aşama başına yanlış kare
    ozet = {}
    for kim, ad in AD.items():
        for asama in meta["asamalar"] + [{"ad": "Toplam", "t0": 0, "t1": 1e9}]:
            kk = [s_[kim] for s_ in kayit if kim in s_ and asama["t0"] <= s_["i"] / 15 < asama["t1"] and s_[kim]["uzak"] <= YAKIN]
            if not kk:
                continue
            ger = np.array([k["gercek"] >= 0.5 for k in kk])
            o = {"kare": len(kk), "gercek_gorunur": int(ger.sum())}
            for kural in ("kural", "harita", "butun"):
                tah = np.array([k[kural] >= 0.5 for k in kk])
                o[kural + "_yanlis"] = int((tah != ger).sum())
                o[kural + "_fazla_gizli"] = int((~tah & ger).sum())
                o[kural + "_kacan"] = int((tah & ~ger).sum())
                o[kural + "_gecis"] = int((tah[1:] != tah[:-1]).sum())
            o["gercek_gecis"] = int((ger[1:] != ger[:-1]).sum())
            ozet.setdefault(ad, {})[asama["ad"]] = o
    json.dump({"ozet": ozet, "kareler": kayit, "hr_kw": HR_KW, "gz_kw": GZ_KW, "poz": POZ},
              open(os.path.join(A.CIKTI, "acik_zemin.json"), "w"), ensure_ascii=False, indent=1)
    for ad, a in ozet.items():
        for asama, o in a.items():
            print(f"{ad[:12]:12s} | {asama[:40]:40s} | kare {o['kare']:3d} gerçek görünür {o['gercek_gorunur']:3d} | "
                  f"kural yanlış {o['kural_yanlis']:3d} (fazla gizli {o['kural_fazla_gizli']}, kaçan {o['kural_kacan']}, geçiş {o['kural_gecis']}) | "
                  f"harita {o['harita_yanlis']:3d} | bütün {o['butun_yanlis']:3d} | gerçek geçiş {o['gercek_gecis']}")


if __name__ == "__main__":
    main()
