"""Sıralama ile örtme (deneme): metreye çevirmeden, "bu piksel yaratıktan açıkça önde mi?".

Zemin cetveli: düz zeminde bir satırın uzaklığı yalnız satıra bağlı (kamera yüksekliği + açı). Her karede
MiDaS'ın her satırdaki zemin değeri alınır (satırın uzak kalan %30'luk dilimi: bir satırda görünen her şey
o satırın zemininden ya yakın ya eşit uzakta olabilir, en uzak olanlar zemindir) ve aşağı indikçe artacak
şekilde düzeltilir. Böylece "MiDaS değeri -> o değeri taşıyan zemin satırının uzaklığı" eşlemesi çıkar.
Ölçek tahmini yok, uzatma yok: her piksel aynı karedeki zeminle kıyaslanır.

Kural: piksel, sanal noktadan PAY kadar açıkça öndeyse örter (eşdeğer uzaklık < (1-PAY) x sanal uzaklık),
%10'luk bölgede yumuşak geçiş, gerisinde örtmez. Şüphede sanal nesne görünür kalır.

İki gösterim kıyaslanır:
  piksel : yaratık piksel piksel örtülür (sıralama kuralıyla)
  bütün  : piksellerin çoğu açıkça arkadaysa (3 kare üst üste > %50) yaratık 0,33 sn'de tamamen kaybolur,
           açığa çıkınca (3 kare üst üste < %20) aynı hızla belirir; arada kırpılmaz.
Karşılaştırma için hattın kuralı (2.4: MiDaS 0,24-0,84 m zemin ölçeği, y > 9 cm, 10 cm pay) da çizilir.

Çıktılar (cikti/): ortme_sirali.json, saklanma.mp4 (forklift arkasına giriş-çıkış, 3 panel),
tum_kayit_sirali.mp4 (normal yaratık yolu, 3 panel).

    <venv>/bin/python tools/hareketli_nesne/ortme_sirali.py
"""
import json
import math
import os
import subprocess

import cv2
import numpy as np

import hat
import yaratik as Y
from olc_ve_ciz import Yazici, font, hex_rgb

CIKTI = os.path.join(os.path.dirname(os.path.abspath(__file__)), "cikti")
PW, PH = hat.PW, hat.PH
PAY = float(os.environ.get("PAY", 0.10))
CETVEL = os.environ.get("CETVEL", "dogru")  # satir: parametresiz satır cetveli, dogru: zemin doğrusu
PAYLAR = (0.10, 0.15, 0.20, 0.30)
GECIS = 0.10
SATIR_Z = Y.Z_ZEMIN[:, PW // 2]
CETVEL_V = np.where(np.isfinite(SATIR_Z) & (SATIR_Z < 6.0))[0]
CETVEL_Z = SATIR_Z[CETVEL_V]


# ---------------------------------------------------------------- zemin cetveli
def _artan(y):
    """Havuz-komşu-ihlal (PAV): y'ye en yakın azalmayan dizi."""
    bloklar = []
    for v in y:
        bloklar.append([float(v), 1])
        while len(bloklar) > 1 and bloklar[-2][0] > bloklar[-1][0]:
            a, b = bloklar.pop(), bloklar.pop()
            n = a[1] + b[1]
            bloklar.append([(a[0] * a[1] + b[0] * b[1]) / n, n])
    return np.concatenate([np.full(n, m) for m, n in bloklar])


def cetvel(p_full):
    q = np.percentile(p_full[CETVEL_V, 16:PW - 16], 30, axis=1)
    q = _artan(q)
    return q + np.arange(len(q)) * 1e-7 * (np.abs(q).max() + 1e-6)  # kesin artan (interp için)


def cetvel_dogru(p_full):
    """Parametreli cetvel: canlı panelin zemin doğrusu (0,25-2,2 m zemin, artık kırpma), ArUco'suz."""
    import olcek_panel
    return olcek_panel.panel_olcek(p_full, [])


def esdeger_dogru(p_full, ab):
    return (1.0 / np.clip(ab[0] * p_full + ab[1], 1.0 / 8.0, 1.0 / 0.15)).astype(np.float32)


def esdeger(p_full, q):
    """Her pikselin MiDaS değerini taşıyan zemin satırının uzaklığı (kamera derinliği, m)."""
    return np.interp(p_full, q, CETVEL_Z, left=np.inf, right=CETVEL_Z[-1]).astype(np.float32)


def gor_sirali(z_eq, z_sanal, pay=PAY):
    zs = np.where(np.isfinite(z_sanal), z_sanal, 1e6)
    return np.clip((z_eq - (1.0 - pay) * zs) / (GECIS * zs), 0.0, 1.0)


class Butun:
    """Bütün hâlinde saklanma: histerezisli karar + kısa geçiş."""

    def __init__(self, gir=0.5, cik=0.2, tut=3, adim=0.2):
        self.gir, self.cik, self.tut, self.adim = gir, cik, tut, adim
        self.gizli, self.say, self.alfa = False, 0, 1.0

    def guncelle(self, oran):
        if oran is None:
            self.say = 0
        elif (not self.gizli and oran > self.gir) or (self.gizli and oran < self.cik):
            self.say += 1
            if self.say >= self.tut:
                self.gizli, self.say = not self.gizli, 0
        else:
            self.say = 0
        hedef = 0.0 if self.gizli else 1.0
        self.alfa += max(-self.adim, min(self.adim, hedef - self.alfa))
        return self.alfa


# ---------------------------------------------------------------- saklanma yolu
def saklanma_yolu(poz, N):
    """Kare 300'deki forkliftin (taban ön-alt kenarı piksel 274,196) 1 m arkasına girip geri çıkan yol (robot 250-350 duruyor)."""
    k0, P = 300, tuple(poz[300])
    F = hat.piksel_zemine(np.array([[274.0, 196.0]]), *P)[0]
    d = (F - np.array(P[:2])) / np.linalg.norm(F - np.array(P[:2]))
    W0 = hat.piksel_zemine(np.array([[170.0, 205.0]]), *P)[0]  # forkliftin solunda açık zemin (1,4 m)
    W1 = F + 1.00 * d
    v, dt = 0.35, 1.0 / Y.FPS
    git = int(math.ceil(np.linalg.norm(W1 - W0) / (v * dt)))
    bekle = 15
    bas = 228
    son = bas + 2 * git + bekle
    yol = dict(P=np.tile(W0, (N, 1)).astype(float), psi=np.zeros(N), s=np.zeros(N), v=np.zeros(N))
    h_git = math.atan2(*(W1 - W0))
    h_don = h_git + math.pi
    s = 0.0
    for i in range(bas, min(son, N)):
        k = i - bas
        if k <= git:
            u, ps = k / git, h_git
            s = k * v * dt
        elif k <= git + bekle:
            u = 1.0
            ps = h_git + math.pi * min(1.0, (k - git) / (bekle * 0.8))
        else:
            u = 1.0 - (k - git - bekle) / git
            ps = h_don
            s = git * v * dt + (k - git - bekle) * v * dt
        yol["P"][i] = W0 + u * (W1 - W0)
        yol["psi"][i] = ps
        yol["s"][i] = s
    # ayaklar() konumu s'ten ara değerle buluyor: s her yerde kesin artan olmalı (beklemede ~0 adım)
    yol["s"] += np.arange(N) * 1e-5
    yol["s"][:bas] = yol["s"][bas] - (bas - np.arange(bas)) * 1e-5
    if son < N:
        yol["P"][son:] = yol["P"][son - 1]
        yol["psi"][son:] = yol["psi"][son - 1]
        yol["s"][son:] = yol["s"][son - 1] + (np.arange(son, N) - son + 1) * 1e-5
    return yol, (bas, min(son, N)), dict(F=F.tolist(), W0=W0.tolist(), W1=W1.tolist(), robot=list(P), kare=k0)


# Robot 250-350 arası fiziksel olarak duruyor: forklift görüntüde sabit. Kare 300'den elle okunan sınırlar:
# taban x 227-320, y 138-198; direk x 257-293, y < 138. Yaratık bu bölgeye düşen ve forkliftten (taban
# önü ~1,9 m, gövde ~0,8 m derin) uzakta olan pikselleri için gerçekte gizlidir.
FORKLIFT = np.zeros((PH, PW), bool)
FORKLIFT[138:199, 227:321] = True
FORKLIFT[:138, 257:294] = True
FORKLIFT_UZAK = 2.0


# ---------------------------------------------------------------- çizim
YESIL = "#3fb27f"


def ciz(front, L, gy, vis, golge_vis, alfa_ek=1.0):
    kaplama = (L.kim > 0).astype(np.float32)
    taban = np.where(L.kim == 1, 1.0, np.maximum(0.74, getattr(L, "kenar_maske", np.zeros((PH, PW))) * 0.96))
    alfa = kaplama * taban * vis * np.where(L.kim == 1, alfa_ek, 1.0)
    golge = gy * golge_vis
    out = front.astype(np.float32) * (1.0 - golge[..., None])
    out = out * (1.0 - alfa[..., None]) + (L.renk[:, :, ::-1] * 255.0) * alfa[..., None]
    return np.clip(out, 0, 255).astype(np.uint8)


def panel_birlestir(paneller, basliklar, ust, alt_satir):
    s = 0.8
    w, h = int(PW * s), int(PH * s)
    W = 8 + 3 * (w + 8)
    H = 46 + h + 34
    tuval = np.full((H, W, 3), (24, 22, 21), np.uint8)
    for k, p in enumerate(paneller):
        x = 8 + k * (w + 8)
        tuval[46:46 + h, x:x + w] = cv2.resize(p, (w, h), interpolation=cv2.INTER_AREA)
    y = Yazici(tuval)
    y.yaz((8, 10), ust, font(16, True))
    for k, (b, rozet) in enumerate(basliklar):
        x = 8 + k * (w + 8)
        y.rozet((x + 8, 56), b, font(12), (0, 0, 0, 170), (239, 239, 239))
        if rozet:
            y.rozet((x + w - 8, 56), rozet[0], font(12, True), hex_rgb(rozet[1]) + (235,), (20, 20, 20), "ra")
    y.yaz((8, 46 + h + 10), alt_satir, font(12), (190, 190, 190))
    return y.bgr()


def ffmpeg(yol, W, H):
    return subprocess.Popen(["ffmpeg", "-y", "-loglevel", "error", "-f", "rawvideo", "-pix_fmt", "bgr24", "-s", f"{W}x{H}",
                             "-r", "15", "-i", "-", "-c:v", "libx264", "-preset", "slow", "-crf", "23", "-pix_fmt", "yuv420p",
                             "-movflags", "+faststart", yol], stdin=subprocess.PIPE)


def kare_isle(i, front, ham_i, ab_i, P, nesneler, golge_fn, gercek=False):
    """nesneler: [(kim, üçgenler, kenarlar)] -> katman, gölge, üç kuralın görünürlüğü ve gizli oranları."""
    L = Y.Katman()
    for kim, tri, ken in nesneler:
        L.ucgenler(tri, P, kim)
    for kim, tri, ken in nesneler:
        if ken:
            L.kenarlar(ken, P, kim)
    gy = np.zeros((PH, PW), np.float32)
    golge_fn(gy, P)
    z_hat = hat.derinlik(ham_i, ab_i)
    p_full = cv2.resize(ham_i.astype(np.float32), (PW, PH), interpolation=cv2.INTER_LINEAR)
    zeq = {"satir": esdeger(p_full, cetvel(p_full)), "dogru": esdeger_dogru(p_full, cetvel_dogru(p_full))}
    z_eq = zeq[CETVEL]
    gv = dict(hat=Y.gorunurluk(z_hat, L.z), sirali=gor_sirali(z_eq, L.z))
    gz = dict(hat=Y.gorunurluk(z_hat, Y.Z_ZEMIN), sirali=gor_sirali(z_eq, Y.Z_ZEMIN))
    oran = {}
    for kim, _, _ in nesneler:
        m = L.kim == kim
        n = int(m.sum())
        oran[kim] = {"n": n}
        if n > 40:
            gizli = {"hat": gv["hat"] < 0.5}
            for c, ze in zeq.items():
                for pay in PAYLAR:
                    gizli[f"{c}_{pay:.2f}"] = gor_sirali(ze, L.z, pay) < 0.5
            gt = (FORKLIFT & (L.z > FORKLIFT_UZAK)) if gercek else None
            for k, g in gizli.items():
                oran[kim][k] = float(g[m].mean())
                if gt is not None:
                    oran[kim][k + "_yanlis_gizli"] = float((g & ~gt)[m].mean())
                    oran[kim][k + "_kacan"] = float((~g & gt)[m].mean())
            if gt is not None:
                oran[kim]["gercek"] = float(gt[m].mean())
    return L, gy, gv, gz, oran


# ---------------------------------------------------------------- ana
def main():
    D = np.load(os.path.join(CIKTI, "on_isle.npz"))
    poz, ham, ab = D["poz"], D["midas_ham"], D["ab"]
    meta, _, _, kare = hat.kayit_oku()
    N = len(meta)
    sonuc = {"pay": PAY, "paylar": PAYLAR}

    # MiDaS yönü: yakın = büyük değer olmalı
    p0 = cv2.resize(ham[300].astype(np.float32), (PW, PH))
    assert np.median(p0[-20:]) > np.median(p0[CETVEL_V[0]:CETVEL_V[0] + 10]), "MiDaS yönü beklenenden farklı"

    # 1) saklanma testi
    yol, (bas, son), geo = saklanma_yolu(poz, N)
    sonuc["saklanma"] = dict(geo, bas=bas, son=son)
    but = Butun()
    satir = []
    ff = None
    for i in range(bas, son):
        front = hat.FRONT_CAM.goruntu(kare(i))
        P = tuple(poz[i])
        tri, ayak = Y.yaratik_ucgenler(yol, i)

        def golge_fn(gy, P_, i=i, ayak=ayak):
            Y.golge_ciz(gy, P_, yol["P"][i], yol["psi"][i], 0.085, 0.175, 0.55)
            for pf, basiyor in ayak.values():
                if basiyor:
                    Y.golge_ciz(gy, P_, (pf[0], pf[2]), 0.0, 0.024, 0.024, 0.40, n=12, sigma_m=0.010)

        L, gy, gv, gz, oran = kare_isle(i, front, ham[i], ab[i], P, [(1, tri, None)], golge_fn, gercek=250 <= i <= 350)
        o = oran[1]
        a = but.guncelle(o.get(f"{CETVEL}_{PAY:.2f}"))
        mesafe = float(np.hypot(*(yol["P"][i] - np.array(P[:2]))))
        satir.append(dict(kare=i, mesafe=round(mesafe, 2), piksel=o["n"], hat=o.get("hat"), sirali=o.get(f"{CETVEL}_{PAY:.2f}"),
                          butun_alfa=round(a, 2), **{k: round(v, 3) for k, v in o.items() if k not in ("n", "hat")}))
        paneller = [ciz(front, L, gy, gv["hat"], gz["hat"]),
                    ciz(front, L, gy, gv["sirali"], gz["sirali"]),
                    ciz(front, L, gy, np.ones((PH, PW), np.float32), gz["sirali"] * a, alfa_ek=a)]
        f = lambda x: "-" if x is None else f"%{100 * x:.0f}"  # noqa: E731
        bas_ = [("Hat kuralı (piksel)", (f"gizli {f(o.get('hat'))}", "#9c9c9c")),
                ("Sıralama, piksel piksel", (f"gizli {f(o.get(f'{CETVEL}_{PAY:.2f}'))}", YESIL)),
                ("Sıralama, bütün + geçiş", ("GİZLİ" if but.gizli else "görünür", "#e76624" if but.gizli else YESIL))]
        im = panel_birlestir(paneller, bas_, "Forkliftin arkasına girip çıkma · oda_15fps",
                             f"kare {i} · yaratık robottan {mesafe:.2f} m · forklift tabanı ~1,9 m · pay %{100 * PAY:.0f}")
        if ff is None:
            ff = ffmpeg(os.path.join(CIKTI, "saklanma.mp4"), im.shape[1], im.shape[0])
        ff.stdin.write(im.tobytes())
        if i in (bas + 20, bas + (son - bas) // 2, son - 20):
            cv2.imwrite(os.path.join(CIKTI, f"saklanma_{i:04d}.png"), im)
    ff.stdin.close()
    ff.wait()
    sonuc["saklanma"]["kareler"] = satir
    print("saklanma bitti", flush=True)
    if os.environ.get("SADECE") == "saklanma":
        json.dump(sonuc, open(os.path.join(CIKTI, "ortme_sirali_saklanma.json"), "w"), ensure_ascii=False, indent=1)
        return

    # 2) tüm kayıt: normal yaratık yolu + iki sabit küp, yanlış örtme sayımı
    yol2 = Y.yol_tasarla(poz, ham, ab)
    yr = math.radians(poz[0, 2])
    kup1 = (poz[0, 0] + 0.85 * math.sin(yr), poz[0, 1] + 0.85 * math.cos(yr))
    kupler = {2: Y.kup_ucgenler(*kup1, 0.26, np.array([11, 158, 245]) / 255.0),
              3: Y.kup_ucgenler(1.15, 1.55, 0.26, np.array([153, 72, 236]) / 255.0)}
    but2 = Butun()
    kayit = []
    ff = None
    for i in range(N):
        front = hat.FRONT_CAM.goruntu(kare(i))
        P = tuple(poz[i])
        tri, ayak = Y.yaratik_ucgenler(yol2, i)

        def golge_fn(gy, P_, i=i, ayak=ayak):
            Y.golge_ciz(gy, P_, yol2["P"][i], yol2["psi"][i], 0.085, 0.175, 0.55)
            for pf, basiyor in ayak.values():
                if basiyor:
                    Y.golge_ciz(gy, P_, (pf[0], pf[2]), 0.0, 0.024, 0.024, 0.40, n=12, sigma_m=0.010)
            for k in (2, 3):
                c = kup1 if k == 2 else (1.15, 1.55)
                Y.golge_ciz(gy, P_, c, 0.0, 0.26 * 0.62, 0.26 * 0.62, 0.50)

        nes = [(1, tri, None), (2, kupler[2][0], kupler[2][1]), (3, kupler[3][0], kupler[3][1])]
        L, gy, gv, gz, oran = kare_isle(i, front, ham[i], ab[i], P, nes, golge_fn)
        a = but2.guncelle(oran[1].get(f"{CETVEL}_{PAY:.2f}"))
        kayit.append(dict(kare=i, oran={str(k): v for k, v in oran.items()}, butun_gizli=but2.gizli, butun_alfa=round(a, 2)))
        paneller = [ciz(front, L, gy, gv["hat"], gz["hat"]), ciz(front, L, gy, gv["sirali"], gz["sirali"]),
                    ciz(front, L, gy, np.where(L.kim == 1, 1.0, gv["sirali"]).astype(np.float32), gz["sirali"], alfa_ek=a)]
        f = lambda x: "-" if x is None else f"%{100 * x:.0f}"  # noqa: E731
        o = oran[1]
        bas_ = [("Hat kuralı (piksel)", (f"gizli {f(o.get('hat'))}", "#9c9c9c")),
                ("Sıralama, piksel piksel", (f"gizli {f(o.get(f'{CETVEL}_{PAY:.2f}'))}", YESIL)),
                ("Sıralama, bütün + geçiş", ("GİZLİ" if but2.gizli else "görünür", "#e76624" if but2.gizli else YESIL))]
        im = panel_birlestir(paneller, bas_, "Tüm kayıt · yaratık + iki sabit küp · yanlış örtme kontrolü",
                             f"kare {i} · {i / 15:.1f} sn · bu kayıtta yaratık ve küpler hiçbir eşyanın arkasına geçmiyor")
        if ff is None:
            ff = ffmpeg(os.path.join(CIKTI, "tum_kayit_sirali.mp4"), im.shape[1], im.shape[0])
        ff.stdin.write(im.tobytes())
        if i % 100 == 0:
            print(i, flush=True)
    ff.stdin.close()
    ff.wait()

    # özet
    def say(kim, anahtar):
        v = [k["oran"][str(kim)].get(anahtar) for k in kayit if k["oran"][str(kim)].get(anahtar) is not None]
        return dict(cizilen=len(v), gizli_10dan_fazla=sum(1 for x in v if x > 0.10), gizli_50den_fazla=sum(1 for x in v if x > 0.50))

    oz = {}
    for kim, ad in ((1, "yaratik"), (2, "kup1"), (3, "kup2")):
        oz[ad] = {"hat": say(kim, "hat")}
        for c in ("satir", "dogru"):
            for pay in PAYLAR:
                oz[ad][f"{c}_{pay:.2f}"] = say(kim, f"{c}_{pay:.2f}")
    oz["yaratik"]["butun_gizli_kare"] = sum(1 for k in kayit if k["butun_gizli"])
    sonuc["tum_kayit"] = oz
    sl = sonuc["saklanma"]["kareler"]
    sonuc["saklanma_ozet"] = {
        "kare": len(sl),
        "hat_gizli_50den_fazla": sum(1 for s in sl if (s["hat"] or 0) > 0.5),
        "sirali_gizli_50den_fazla": sum(1 for s in sl if (s["sirali"] or 0) > 0.5),
        "butun_tam_gizli": sum(1 for s in sl if s["butun_alfa"] == 0.0),
    }
    json.dump(sonuc, open(os.path.join(CIKTI, "ortme_sirali.json"), "w"), ensure_ascii=False, indent=1)
    print(json.dumps({"tum_kayit": oz, "saklanma": sonuc["saklanma_ozet"]}, ensure_ascii=False, indent=1))


if __name__ == "__main__":
    main()
