"""Açık zemin kuralını gerçek kayıtta (oda_15fps, 72 sn) dener. Poz ve MiDaS: hareketli_nesne/cikti/on_isle.npz.

İki test, tek geçişte (harita kaydın başından kurulur):
1. Saklanma: yaratık açık zeminden forkliftin 1 m arkasına girip çıkar (ortme_sirali.saklanma_yolu). Robot 250-350.
   karelerde durur, "gerçekte gizli" forkliftin elle okunmuş sınırından gelir (yalnız bu karelerde ölçülür).
2. Tüm kayıt: yaratık hep açık zeminde dolaşır, iki sabit küp açık zeminde durur. Hiçbiri hiçbir eşyanın arkasına
   geçmez, yani her solma yanlıştır.
Kural: harita (acik_zemin) ya da canlı bütün kipi (ayaktan derinlikli sıralama) gizli diyorsa nesne solar.

    <venv>/bin/python tools/sim_ortme/acik_gercek.py
Çıktı: cikti/gercek/{acik_zemin.json, saklanma.mp4, tum_kayit.mp4}
"""
import json
import math
import os
import sys

import cv2
import numpy as np

BURASI = os.path.dirname(os.path.abspath(__file__))
HN = os.path.join(BURASI, "..", "hareketli_nesne")
sys.path.insert(0, HN)
import hat  # noqa: E402
import ortme_sirali as OS  # noqa: E402
import yaratik as Y  # noqa: E402

import acik_zemin as AZ  # noqa: E402
import harita as HR  # noqa: E402
import yol1  # noqa: E402

CIKTI = os.path.join(BURASI, "cikti", "gercek")
PW, PH = hat.PW, hat.PH
VIDEO = os.environ.get("VIDEO", "1") == "1"
YAKIN = float(os.environ.get("YAKIN", 1.6))  # ölçüm yalnız bu uzaklık içindeki karelerde (ötesi bilerek solar)


def kamera(P):
    """hat pozu (x, z, sapma°) -> harita.py'nin kamera biçimi (R: three.js kamera ekseni -> dünya, merkez)."""
    x, z, yaw = P
    th = math.radians(yaw)
    c, s = math.cos(th), math.sin(th)
    Rr = np.array([[c, 0, -s], [0, 1, 0], [s, 0, c]])
    return (Rr.T @ hat.FRONT_CAM.R @ np.diag([1.0, -1.0, -1.0])).astype(np.float32), np.array([x, hat.H_KAM, z], np.float32)


def onbellek(ham, kare, N):
    yol = os.path.join(CIKTI, "onbellek.npz")
    if os.path.exists(yol):
        return np.load(yol)["Z"]
    Z = np.zeros((N, PH, PW), np.float16)
    for i in range(N):
        g = cv2.cvtColor(hat.FRONT_CAM.goruntu(kare(i)), cv2.COLOR_BGR2GRAY).astype(np.float32) / 255
        p = cv2.resize(ham[i].astype(np.float32), (PW, PH), interpolation=cv2.INTER_LINEAR)
        z = OS.esdeger_dogru(yol1.jbu(p, g), OS.cetvel_dogru(p))
        Z[i] = np.where(np.isfinite(z) & (z > 0), z, 12.0)
        if i % 200 == 0:
            print("önbellek", i, flush=True)
    np.savez(yol, Z=Z)
    return Z


def kusbakisi(hr, P, nesneler, w, h, x0=-0.6, x1=3.6, z0=-1.6, z1=2.6):
    r = hr.resim(1)
    j0, j1 = int((x0 - HR.X0) / HR.HUCRE), int((x1 - HR.X0) / HR.HUCRE)
    i0, i1 = int((z0 - HR.Z0) / HR.HUCRE), int((z1 - HR.Z0) / HR.HUCRE)
    k = min(w / (j1 - j0), h / (i1 - i0))
    img = cv2.resize(r[i0:i1, j0:j1], (int((j1 - j0) * k), int((i1 - i0) * k)), interpolation=cv2.INTER_NEAREST)
    pk = lambda x, z: (int((x - x0) / HR.HUCRE * k), int((z - z0) / HR.HUCRE * k))  # noqa: E731
    for (x, z), renk in nesneler:
        cv2.circle(img, pk(x, z), 4, renk, -1, cv2.LINE_AA)
    R, C = kamera(P)
    ileri = R @ np.array([0, 0, -1.0])
    cv2.circle(img, pk(C[0], C[2]), 5, (40, 210, 250), -1, cv2.LINE_AA)
    cv2.line(img, pk(C[0], C[2]), pk(C[0] + 0.3 * ileri[0], C[2] + 0.3 * ileri[2]), (40, 210, 250), 2, cv2.LINE_AA)
    out = np.full((h, w, 3), (24, 22, 21), np.uint8)
    out[:img.shape[0], :img.shape[1]] = img[:h, :w]
    return out


def main():
    os.makedirs(CIKTI, exist_ok=True)
    D = np.load(os.path.join(HN, "cikti", "on_isle.npz"))
    poz, ham, ab = D["poz"], D["midas_ham"], D["ab"]
    meta, _, _, kare = hat.kayit_oku()
    N = len(meta)
    Z = onbellek(ham, kare, N)
    yol_s, (bas, son), _ = OS.saklanma_yolu(poz, N)
    yol_t = Y.yol_tasarla(poz, ham, ab)
    yr = math.radians(poz[0, 2])
    kup = {2: (poz[0, 0] + 0.85 * math.sin(yr), poz[0, 1] + 0.85 * math.cos(yr)), 3: (1.15, 1.55)}
    kup_tri = {k: Y.kup_ucgenler(*c, 0.26, np.array([11, 158, 245] if k == 2 else [153, 72, 236]) / 255.0) for k, c in kup.items()}
    hr = HR.Harita(**AZ.HARITA_AYAR)
    gz = AZ.Gorunurluk(hr)
    butun = {k: OS.Butun() for k in ("s", 1, 2, 3)}
    kayit = []
    ff = {}
    for i in range(N):
        P = tuple(poz[i])
        kam = kamera(P)
        z = Z[i].astype(np.float32)
        hr.isle(z, kam=kam)
        zd = HR.ayak_duzelt(z, ayak_carpan=1.0, sadece_uzat=True, menzil=4.0, yay=True)
        r = {"i": i}
        cizim = {}
        # tüm kayıt: yaratık + iki küp
        tri, _ = Y.yaratik_ucgenler(yol_t, i)
        L = Y.Katman()
        L.ucgenler(tri, P, 1)
        for k in (2, 3):
            L.ucgenler(kup_tri[k][0], P, k)
        konum = {1: tuple(yol_t["P"][i]), 2: kup[2], 3: kup[3]}
        if bas <= i < son:
            tri_s, _ = Y.yaratik_ucgenler(yol_s, i)
            Ls = Y.Katman()
            Ls.ucgenler(tri_s, P, 1)
        for k, LL, xz in [(1, L, konum[1]), (2, L, konum[2]), (3, L, konum[3])] + ([("s", Ls, tuple(yol_s["P"][i]))] if bas <= i < son else []):
            m = LL.kim == (1 if k == "s" else k)
            n = int(m.sum())
            gp = float((OS.gor_sirali(zd, LL.z)[m] < 0.5).mean()) if n > 40 else None
            ab_ = butun[k].guncelle(gp)
            ah, bilgi = gz.adim(k, *xz, kam[1])
            a = gz.son_alfa(min(ah, ab_), bilgi)
            cizim[k] = a
            if n > 40:
                o = dict(kural=round(a, 3), harita=round(ah, 3), butun=round(ab_, 3), engel=round(bilgi["engel"], 3), giris=round(bilgi["giris"], 3), uzak=round(bilgi["uzak"], 2))
                if k == "s" and 250 <= i <= 350:
                    gt = OS.FORKLIFT & (LL.z > OS.FORKLIFT_UZAK)
                    o["gercek"] = round(1.0 - float(gt[m].mean()), 3)
                elif k != "s":
                    o["gercek"] = 1.0
                r[str(k)] = o
        kayit.append(r)
        if VIDEO:
            front = hat.FRONT_CAM.goruntu(kare(i))
            gy = np.zeros((PH, PW), np.float32)
            for ad, LL, ks, aralik in (("tum_kayit", L, (1, 2, 3), True), ("saklanma", Ls if bas <= i < son else None, ("s",), bas <= i < son)):
                if not aralik:
                    continue
                kim_ad = {1: "Yaratık", 2: "Küp 1", 3: "Küp 2", "s": "Yaratık"}
                vis_k = np.ones((PH, PW), np.float32)
                vis_h = np.ones((PH, PW), np.float32)
                for k in ks:
                    m = LL.kim == (1 if k == "s" else k)
                    vis_k[m] = cizim[k]
                    vis_h[m] = r.get(str(k), {}).get("harita", 1.0)
                nes = [((konum[k] if k != "s" else tuple(yol_s["P"][i])), (180, 120, 255) if k in (1, "s") else (245, 160, 60)) for k in ks]
                pan = [OS.ciz(front, LL, gy, vis_k, vis_k), OS.ciz(front, LL, gy, vis_h, vis_h), kusbakisi(hr, P, nes, PW, PH)]
                rz = "   ".join(f"{kim_ad[k]} {cizim[k]:.2f}" for k in ks)
                im = OS.panel_birlestir(pan, [("Birleşik: harita ya da canlı bütün kipi", (rz, "#3fb27f")), ("Yalnız harita", None),
                                              ("Harita, kuşbakışı (MiDaS zemininden)", None)],
                                        "Açık zemin kuralı · gerçek kayıt oda_15fps" + (" · forkliftin arkasına girip çıkma" if ad == "saklanma" else " · yaratık ve küpler hep açık zeminde"),
                                        f"kare {i} · {i / 15:.1f} sn · saydamlık 1 görünür, 0 yok · harita: renk eşya yüksekliği, koyu boş, gri bilinmiyor, sarı robot")
                if ad not in ff:
                    ff[ad] = OS.ffmpeg(os.path.join(CIKTI, ad + ".mp4"), im.shape[1], im.shape[0])
                ff[ad].stdin.write(im.tobytes())
        if i % 100 == 0:
            print(i, flush=True)
    for f in ff.values():
        f.stdin.close()
        f.wait()
    ozet = {}
    for k, ad in (("s", "Saklanma yaratığı (250-350)"), ("1", "Yaratık, açık zemin"), ("2", "Küp 1"), ("3", "Küp 2")):
        kk = [r[k] for r in kayit if k in r and "gercek" in r[k] and r[k]["uzak"] <= YAKIN]
        ger = np.array([o["gercek"] >= 0.5 for o in kk], bool)
        o = {"kare": len(kk), "gercek_gorunur": int(ger.sum())}
        for kural in ("kural", "harita", "butun"):
            t = np.array([x[kural] >= 0.5 for x in kk], bool)
            o[kural] = dict(yanlis=int((t != ger).sum()), fazla_gizli=int((~t & ger).sum()), kacan=int((t & ~ger).sum()),
                            gecis=int((t[1:] != t[:-1]).sum()))
        ozet[ad] = o
        print(ad, json.dumps(o, ensure_ascii=False))
    json.dump({"ozet": ozet, "kareler": kayit, "saklanma": [bas, son]}, open(os.path.join(CIKTI, "acik_zemin.json"), "w"), ensure_ascii=False, indent=1)


if __name__ == "__main__":
    main()
