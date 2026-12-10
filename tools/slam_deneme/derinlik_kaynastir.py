"""Anahtar kare derinliklerini poz_wc ile dünyada birleştirir: doluluk ızgarası (duvar/eşya kuşağı), zemin ızgarası, bulut (.ply) ve görüntüler.
Kullanım: python tools/slam_deneme/derinlik_kaynastir.py --harita kayitlar/slam/sonuc/h1/harita.json --derinlik kayitlar/slam/derinlik/h1_fp32 --kareler kayitlar/slam/ekdortgen_olcum_ham --maske kayitlar/slam/ekdortgen_olcum_ham/maske.png --cikti kayitlar/slam/derinlik/h1_fp32 --gosterim kayitlar/gosterim/slam
Ölçek sürümleri: 'kare' (olcek_tablosu.csv'deki kare başına m/birim) ve 'tek' (tüm koşunun medyanı). Her ikisinde de dünya çerçevesi harita birimi, metreye BANT (3,35 m/birim) ile çevrilir."""
import argparse, os, sys, json
import numpy as np, cv2
import matplotlib; matplotlib.use("Agg")
import matplotlib.pyplot as plt
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from derinlik_ortak import *

BANT = 3.35
HUCRE = 0.20


def nokta_bulutu(KF, P, derinlik, kareler, maske, olcek_kare, olcek_tek, mod, kare_no, kamera_h=0.17, maks_m=8.0, adim=4):
    """Döner: kid dizisi, dünya metre (N,3) [x, y(aşağı), z], renk (N,3), yükseklik (zeminden, m), zemin_piksel bayrağı."""
    H, W = 512, 1024
    dirs, LAT = yon_izgarasi(H, W)
    kutup = (np.arange(H) / H < 0.06) | (np.arange(H) / H > 0.94)
    mk = cv2.resize(maske, (W, H), interpolation=cv2.INTER_NEAREST) > 127
    mk &= ~kutup[:, None]
    kc = np.array([k["T_wc"][:3, 3] for k in KF])
    zemin_y = float(np.median(kc[:, 1]) + kamera_h / BANT)   # birim, y aşağı
    out = {"kid": [], "X": [], "renk": [], "h": [], "alt": []}
    for k, kn in zip(KF, kare_no):
        f = os.path.join(derinlik, "%06d.npy" % k["id"])
        if not os.path.exists(f):
            continue
        d = np.load(f).astype(np.float32)
        g = np.load(f.replace(".npy", ".mask.npy")).astype(bool)
        ok = g & mk & (d > 0.1) & (d < maks_m)
        s = olcek_kare.get(k["id"]) if mod == "kare" else olcek_tek
        if s is None:
            continue
        yy, xx = np.mgrid[0:H:adim, 0:W:adim]
        sel = ok[yy, xx]
        yy, xx = yy[sel], xx[sel]
        du = d[yy, xx] / s                                  # harita birimi
        pc = dirs[yy, xx] * du[:, None]
        pw = pc @ k["T_wc"][:3, :3].T + k["T_wc"][:3, 3]    # dünya (birim)
        im = cv2.imread(os.path.join(kareler, "%06d.jpg" % kn))
        im = cv2.resize(im, (W, H), interpolation=cv2.INTER_AREA)[..., ::-1]
        out["kid"].append(np.full(len(pw), k["id"])); out["X"].append(pw * BANT); out["renk"].append(im[yy, xx])
        out["h"].append((zemin_y - pw[:, 1]) * BANT); out["alt"].append(LAT[yy, xx] < -0.15)
    return {a: np.concatenate(b) for a, b in out.items()}, zemin_y


def izgara(B, esik=3, band=(0.10, 1.50), zemin_band=0.06):
    X = B["X"]
    x0, z0 = X[:, 0].min() - 1, X[:, 2].min() - 1
    W = int(np.ceil((X[:, 0].max() + 1 - x0) / HUCRE)); Hh = int(np.ceil((X[:, 2].max() + 1 - z0) / HUCRE))
    ci = ((X[:, 0] - x0) / HUCRE).astype(int); ri = ((X[:, 2] - z0) / HUCRE).astype(int)
    def say(maske_):
        # hücre başına benzersiz anahtar kare sayısı
        anahtar = np.unique(np.stack([ri[maske_], ci[maske_], B["kid"][maske_]], 1), axis=0)
        g = np.zeros((Hh, W), np.int32)
        np.add.at(g, (anahtar[:, 0], anahtar[:, 1]), 1)
        return g
    duvar = say((B["h"] >= band[0]) & (B["h"] <= band[1]))
    zem = say(B["alt"] & (np.abs(B["h"]) <= zemin_band))
    return {"duvar_sayac": duvar, "zemin_sayac": zem, "x0": x0, "z0": z0, "hucre": HUCRE, "esik": esik}


def ply_yaz(yol, X, renk, maks=500000):
    if len(X) > maks:
        i = np.random.default_rng(0).choice(len(X), maks, replace=False); X, renk = X[i], renk[i]
    with open(yol, "wb") as f:
        f.write(("ply\nformat binary_little_endian 1.0\nelement vertex %d\nproperty float x\nproperty float y\nproperty float z\nproperty uchar red\nproperty uchar green\nproperty uchar blue\nend_header\n" % len(X)).encode())
        a = np.zeros(len(X), dtype=[("p", "<f4", 3), ("c", "u1", 3)])
        a["p"] = X.astype(np.float32); a["c"] = renk
        f.write(a.tobytes())


def main():
    ap = argparse.ArgumentParser()
    ap.add_argument("--harita", required=True); ap.add_argument("--derinlik", required=True); ap.add_argument("--kareler", required=True)
    ap.add_argument("--maske", required=True); ap.add_argument("--cikti", required=True); ap.add_argument("--gosterim", required=True)
    ap.add_argument("--etiket", default="")
    a = ap.parse_args()
    P, KF = harita_yukle(a.harita)
    kare_no = [x[0] for x in kare_numarasi(KF, os.path.join(a.kareler, "zamanlar.csv"))]
    maske = cv2.imread(a.maske, 0)
    T = np.genfromtxt(os.path.join(a.cikti, "olcek_tablosu.csv"), delimiter=",", skip_header=1)
    olcek_kare = {int(r[0]): float(r[2]) for r in T}
    olcek_tek = float(np.median(T[:, 2]))
    kc = np.array([k["T_wc"][:3, 3] for k in KF]) * BANT
    os.makedirs(a.gosterim, exist_ok=True)
    sonuc = {}
    for mod in ("kare", "tek"):
        B, zemin_y = nokta_bulutu(KF, P, a.derinlik, a.kareler, maske, olcek_kare, olcek_tek, mod, kare_no)
        G = izgara(B)
        np.savez_compressed(os.path.join(a.cikti, "izgara_%s.npz" % mod), **G)
        dolu = G["duvar_sayac"] >= G["esik"]; zem = (G["zemin_sayac"] >= 2) & ~dolu
        sonuc[mod] = {"nokta": int(len(B["X"])), "dolu_hucre": int(dolu.sum()), "bos_gezilebilir_hucre": int(zem.sum()),
                      "dolu_hucre_esik1": int((G["duvar_sayac"] >= 1).sum()), "hucre_m": HUCRE, "olcek_tek": olcek_tek}
        ply_yaz(os.path.join(a.cikti, "bulut_%s.ply" % mod), B["X"], B["renk"])
        if mod == "kare":
            Bk, Gk, dolu_k, zem_k = B, G, dolu, zem
    json.dump(sonuc, open(os.path.join(a.cikti, "kaynastir_ozet.json"), "w"), indent=1)
    print(json.dumps(sonuc, indent=1))
    # --- görüntüler (kare başına ölçek sürümü) ---
    ext = lambda G: (G["x0"], G["x0"] + G["duvar_sayac"].shape[1] * HUCRE, G["z0"], G["z0"] + G["duvar_sayac"].shape[0] * HUCRE)
    img = np.full(dolu_k.shape + (3,), 0.55)
    img[zem_k] = (0.80, 0.90, 0.80); img[dolu_k] = (0.10, 0.10, 0.15)
    plt.figure(figsize=(9, 9)); plt.imshow(img, origin="lower", extent=ext(Gk), interpolation="nearest")
    plt.plot(kc[:, 0], kc[:, 2], "r-", lw=1.2, label="robot yolu"); plt.legend(); plt.axis("equal"); plt.xlabel("x (m)"); plt.ylabel("z (m)")
    plt.title("Üstten ızgara: koyu=dolu (>=3 kare, 0.10-1.50 m), açık yeşil=zemin, gri=bilinmiyor (kare başına ölçek), %d dolu hücre" % dolu_k.sum(), fontsize=8)
    plt.savefig(os.path.join(a.gosterim, "derinlik_ustten_izgara.png"), dpi=130, bbox_inches="tight"); plt.close()
    # üstten bulut: tavan atılmış (yükseklik < 1.6 m), yükseklik sırasına göre yüksek olan üstte
    s = (Bk["h"] > 0.03) & (Bk["h"] < 1.6)
    sira = np.argsort(Bk["h"][s]); Xs = Bk["X"][s][sira]; Cs = Bk["renk"][s][sira]
    plt.figure(figsize=(9, 9)); plt.scatter(Xs[::3, 0], Xs[::3, 2], c=Cs[::3] / 255.0, s=0.3, marker=".", linewidths=0)
    plt.plot(kc[:, 0], kc[:, 2], "r-", lw=1.2); plt.axis("equal"); plt.xlabel("x (m)"); plt.ylabel("z (m)")
    plt.title("Üstten renkli bulut (tavan atılmış, zeminden 0.03-1.6 m)", fontsize=9)
    plt.savefig(os.path.join(a.gosterim, "derinlik_ustten_bulut.png"), dpi=130, bbox_inches="tight"); plt.close()
    # yandan: x - yükseklik, dar z dilimi yok; tüm nokta, x'e karşı yükseklik
    plt.figure(figsize=(11, 4)); r = np.random.default_rng(0).choice(len(Bk["X"]), min(250000, len(Bk["X"])), replace=False)
    plt.scatter(Bk["X"][r, 0], Bk["h"][r], c=Bk["renk"][r] / 255.0, s=0.3, marker=".", linewidths=0)
    plt.axhline(0, color="k", lw=0.5); plt.axhline(0.17, color="r", lw=0.5, ls="--"); plt.ylim(-1, 4); plt.gca().set_aspect("equal")
    plt.xlabel("x (m)"); plt.ylabel("zeminden yükseklik (m)"); plt.title("Yandan (x - yükseklik), kırmızı kesik = kamera 0.17 m", fontsize=9)
    plt.savefig(os.path.join(a.gosterim, "derinlik_yandan.png"), dpi=130, bbox_inches="tight"); plt.close()
    # ölçek dağılımı
    ozet = json.load(open(os.path.join(a.cikti, "olcek_ozet.json")))
    fig, ax = plt.subplots(1, 2, figsize=(11, 4))
    ax[0].hist(T[:, 2], bins=30); ax[0].axvline(BANT, color="r", label="bant 3.35"); ax[0].axvline(np.median(T[:, 2]), color="k", ls="--", label="medyan %.2f" % np.median(T[:, 2]))
    ax[0].set_xlabel("kare başına medyan m / harita birimi"); ax[0].set_ylabel("kare"); ax[0].legend()
    Tn = np.load(os.path.join(a.cikti, "olcek_ham_nokta.npy"))
    sub = Tn[np.random.default_rng(0).choice(len(Tn), min(6000, len(Tn)), replace=False)]
    ax[1].scatter(sub[:, 1] * BANT, sub[:, 3], s=2, alpha=0.3); ax[1].axhline(BANT, color="r"); ax[1].set_ylim(0, 12); ax[1].set_xscale("log")
    ax[1].set_xlabel("harita uzaklığı x 3.35 (m)"); ax[1].set_ylabel("model m / harita birimi (nokta başına)")
    plt.savefig(os.path.join(a.gosterim, "derinlik_olcek_dagilimi.png"), dpi=130, bbox_inches="tight"); plt.close()
    # örnek kareler
    ornek = [KF[len(KF) // 6], KF[len(KF) // 2], KF[5 * len(KF) // 6]]
    fig, ax = plt.subplots(3, 2, figsize=(14, 10))
    for i, k in enumerate(ornek):
        kn = kare_no[[q["id"] for q in KF].index(k["id"])]
        im = cv2.imread(os.path.join(a.kareler, "%06d.jpg" % kn))[..., ::-1]
        d = np.load(os.path.join(a.derinlik, "%06d.npy" % k["id"])).astype(np.float32)
        ax[i, 0].imshow(im); ax[i, 0].set_title("kare %d (anahtar %d)" % (kn, k["id"]), fontsize=8); ax[i, 0].axis("off")
        h = ax[i, 1].imshow(np.clip(d, 0, 10), cmap="turbo"); ax[i, 1].axis("off"); ax[i, 1].set_title("derinlik (m, 10 m'de kırpıldı)", fontsize=8)
        plt.colorbar(h, ax=ax[i, 1], fraction=0.025, label="m")
    plt.savefig(os.path.join(a.gosterim, "derinlik_ornek.png"), dpi=110, bbox_inches="tight"); plt.close()


if __name__ == "__main__":
    main()
