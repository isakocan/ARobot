"""Elimizdeki malzemeye uygun derinlik ve görünüm reçetesi önizlemesi (gerçek kayıt + simülasyon).

Aynı MiDaS-V2 + zemin geometrisi hattından dört iş birden çıkar:
1. Zemin haritası + bütün hâlde örtme (piksel kesme yok, 1,6-2,0 m menzil).
2. Yumuşak çözülme efekti (nesne eşya arkasına geçince ya da uzaklaşınca sis gibi erir) + temas gölgesi.
3. Yapay karanlık + yumuşak 3D fener (bulanık + zamanda süzülmüş MiDaS yakınlığı, titremez).
4. Çarpışma freni + açık zemin kontrolü (aynı 4 cm haritanın hemen ön şeridinden).

Çalıştırma (önbellekli derinlikleri kullanır, birkaç saniye sürer):
    uv run --with opencv-python-headless --with numpy --with pillow python tools/sim_ortme/recete_onizleme.py
"""
import json
import math
import os
import subprocess
import sys

import cv2
import numpy as np

BURASI = os.path.dirname(os.path.abspath(__file__))
HN = os.path.join(BURASI, "..", "hareketli_nesne")
sys.path.insert(0, BURASI)
sys.path.insert(0, HN)

import hat  # noqa: E402
import ortme_sirali as OS  # noqa: E402
import yaratik as Y  # noqa: E402
from olc_ve_ciz import Yazici, font, hex_rgb  # noqa: E402

import acik_zemin as AZ  # noqa: E402
import harita as HR  # noqa: E402
import yol1  # noqa: E402

SONUC = os.path.join(BURASI, "sonuc")
PW, PH = hat.PW, hat.PH


def _smoothstep(a, b, x):
    t = np.clip((x - a) / (b - a), 0.0, 1.0)
    return t * t * (3.0 - 2.0 * t)


def _cozulme_dokusu(h, w, tohum=7):
    """Çok katmanlı yumuşak gürültü dokusu [0, 1]: hayalet çözülmesi için (Unity'de tek 128x128 doku)."""
    rs = np.random.default_rng(tohum)
    acc = np.zeros((h, w), np.float32)
    for k, ag in ((24, 0.55), (48, 0.30), (96, 0.15)):
        g = rs.random((max(4, h // k), max(4, w // k)), dtype=np.float32)
        acc += ag * cv2.resize(g, (w, h), interpolation=cv2.INTER_CUBIC)
    acc = (acc - acc.min()) / max(acc.max() - acc.min(), 1e-6)
    return acc.astype(np.float32)


NOISE = _cozulme_dokusu(PH, PW)

# Fener konisi (bakış merkezinden eliptik yumuşak hüzme)
_yy, _xx = np.mgrid[0:PH, 0:PW].astype(np.float32)
_rx = (_xx - PW * 0.50) / (PW * 0.42)
_ry = (_yy - PH * 0.56) / (PH * 0.46)
_r = np.hypot(_rx, _ry)
FENER_KONI = (1.0 - _smoothstep(0.18, 1.05, _r)).astype(np.float32)
VIGNETTE = (1.0 - 0.38 * _smoothstep(0.55, 1.35, _r)).astype(np.float32)


class YumusakFener:
    """Bulanıklaştırılmış ve zamanda yumuşatılmış (EMA) MiDaS derinliği ile 3D fener + yapay karanlık."""

    def __init__(self, ema=0.25, sigma=14.0):
        self.ema = ema
        self.sigma = sigma
        self.z_s = None

    def guncelle(self, z_m):
        z = np.clip(np.where(np.isfinite(z_m), z_m, 3.5), 0.25, 3.8).astype(np.float32)
        zb = cv2.GaussianBlur(z, (0, 0), self.sigma)
        if self.z_s is None:
            self.z_s = zb
        else:
            self.z_s = (1.0 - self.ema) * self.z_s + self.ema * zb
        return self.z_s

    def uygula(self, bgr_u8, z_m, fener_acik=True):
        """Görüntüye korku karanlığı + 3D mesafe sönümlü fener + 1,5 m sonrası yumuşak sis uygular."""
        zs = self.guncelle(z_m)
        img = bgr_u8.astype(np.float32) / 255.0

        # Mesafe sönümü: 0,4-1,2 m parlak, 1,6 m'de loş, 2,4 m'de karanlık
        mesafe_isik = np.clip((2.45 - zs) / 1.95, 0.0, 1.0) ** 1.35
        # Korku ortam karanlığı (hafif soğuk mavi-gri, düz siyah değil)
        ortam = (0.14 + 0.14 * np.clip((1.7 - zs) / 1.4, 0.0, 1.0))[..., None] * np.array([1.08, 0.96, 0.86], np.float32)

        if fener_acik:
            huzme = (0.96 * FENER_KONI * (0.24 + 0.76 * mesafe_isik))[..., None] * np.array([0.88, 0.98, 1.06], np.float32)
        else:
            huzme = 0.0

        isik = np.clip(ortam + huzme, 0.0, 1.18)
        out = img * isik * VIGNETTE[..., None]

        # 1,45 m sonrası yumuşak derinlik sisi (MiDaS'ın bozulduğu uzağı atmosferle kapatır)
        sis = _smoothstep(1.45, 2.55, zs) * 0.78
        sis_renk = np.array([22.0 / 255.0, 18.0 / 255.0, 15.0 / 255.0], np.float32)  # BGR koyu soğuk sis
        out = out * (1.0 - sis[..., None]) + sis_renk * sis[..., None]
        return np.clip(out * 255.0, 0, 255).astype(np.uint8), isik


def cozulme_ciz(arka_bgr, L_renk_rgb, L_kim, gy, nesne_alfa, fener_isik, z_sanal, nesne_parlak=None):
    """AR nesnesini temas gölgesi + fener ışığı + hayalet çözülmesi (duman kenarlı erime) ile çizer."""
    out = arka_bgr.astype(np.float32)
    nesne_parlak = nesne_parlak or {}

    # 1. Temas gölgesi (nesnenin görünürlüğüyle birlikte solar)
    if gy is not None:
        g_alfa = np.zeros((PH, PW), np.float32)
        for kim, a in nesne_alfa.items():
            # Gölgeler toplamda nesnelerin en yüksek görünürlüğüne göre zayıflar (tek nesne için birebir)
            g_alfa = np.maximum(g_alfa, a)
        out *= (1.0 - np.clip(gy * g_alfa, 0.0, 0.72))[..., None]

    # 2. Nesne pikselleri (kim kim ayrı ayrı çözülme efekti alır)
    for kim, a in nesne_alfa.items():
        if a <= 0.005:
            continue
        m = (L_kim == kim)
        if not m.any():
            continue
        if a >= 0.99:
            maske = m.astype(np.float32)
            parilti = np.zeros((PH, PW), np.float32)
        else:
            # a 1->0 inerken yumuşak gürültü dokusu üzerinden sis gibi erir
            esik = 1.0 - a
            maske = np.where(m, _smoothstep(esik - 0.16, esik + 0.16, NOISE), 0.0)
            # Erime sınırında hafif soluk hayalet parıltısı
            parilti = np.where(m, np.exp(-((NOISE - esik) / 0.10) ** 2) * (1.0 - abs(2.0 * a - 1.0)), 0.0)

        # Nesneyi ortam ışığı + fenerle uyumlu aydınlat (hafif kendi ışıltısı kalsın ki karanlıkta ürkütücü dursun)
        renk_bgr = L_renk_rgb[:, :, ::-1] * 255.0
        kendi = nesne_parlak.get(kim, 0.42)
        obj_isik = np.clip(kendi + (1.0 - kendi) * fener_isik, 0.28, 1.15)
        lit = renk_bgr * obj_isik
        # Derinlik sisiyle uyum
        if z_sanal is not None:
            zs = np.where(np.isfinite(z_sanal), z_sanal, 1.5)
            sis = _smoothstep(1.45, 2.35, zs) * 0.55
            lit = lit * (1.0 - sis[..., None]) + np.array([28.0, 24.0, 22.0], np.float32) * sis[..., None]

        # Çözülme kenarına hafif soğuk duman ışıltısı ekle
        duman_bgr = np.array([225.0, 210.0, 175.0], np.float32)
        lit = lit * (1.0 - 0.65 * parilti[..., None]) + duman_bgr * (0.65 * parilti[..., None])
        etki = np.clip(maske * min(1.0, a * 1.25), 0.0, 1.0)
        out = out * (1.0 - etki[..., None]) + lit * etki[..., None]

    return np.clip(out, 0, 255).astype(np.uint8)


def on_fren_kontrol(hr, kam, d_min=0.28, d_max=0.58, yari_en=0.16):
    """Aynı 4 cm zemin haritasından çarpışma freni ve ön alan açıklığı kontrolü."""
    R, C = kam
    ileri = R @ np.array([0.0, 0.0, -1.0], np.float32)
    ileri_xz = np.array([ileri[0], ileri[2]], np.float32)
    n = np.linalg.norm(ileri_xz)
    if n < 1e-6:
        return False, 9.9, False
    ileri_xz /= n
    sag_xz = np.array([ileri_xz[1], -ileri_xz[0]], np.float32)

    # Ön şeritte 4 cm ızgara örnekleri
    ds = np.arange(d_min, d_max + 1e-6, 0.04)
    ls = np.arange(-yari_en, yari_en + 1e-6, 0.04)
    dd, ll = np.meshgrid(ds, ls, indexing="ij")
    px = C[0] + dd * ileri_xz[0] + ll * sag_xz[0]
    pz = C[2] + dd * ileri_xz[1] + ll * sag_xz[1]
    hi, hj, ok = hr._hucre(px.ravel(), pz.ravel())
    dolu_say = 0
    en_yakin = 9.9
    for idx_k, (i_, j_, o_) in enumerate(zip(hi, hj, ok)):
        if o_ and hr.lo[i_, j_] > hr.esik:
            dolu_say += 1
            d_val = float(dd.ravel()[idx_k])
            if d_val < en_yakin:
                en_yakin = d_val

    # Eşya koyma noktası: robotun 65 cm önü açık zemin mi?
    ex, ez = C[0] + 0.65 * ileri_xz[0], C[2] + 0.65 * ileri_xz[1]
    ei, ej, eok = hr._hucre(np.array([ex]), np.array([ez]))
    esya_acik = False
    if eok[0]:
        i0, i1 = max(int(ei[0]) - 3, 0), min(int(ei[0]) + 4, HR.NZ)
        j0, j1 = max(int(ej[0]) - 3, 0), min(int(ej[0]) + 4, HR.NX)
        bolge = hr.lo[i0:i1, j0:j1]
        esya_acik = bool((bolge < -0.10).mean() > 0.55 and (bolge > hr.esik).sum() == 0)

    return dolu_say >= 3, en_yakin, esya_acik


def kusbakisi_fren(hr, kam, nesneler, w, h, fren_var, sinir=(-0.6, 3.6, -1.6, 2.6), kutular=None):
    """Kuşbakışı harita + robotun önündeki 58 cm'lik çarpışma freni bölgesi."""
    x0, x1, z0, z1 = sinir
    r = hr.resim(1)
    j0, j1 = max(0, int((x0 - HR.X0) / HR.HUCRE)), min(HR.NX, int((x1 - HR.X0) / HR.HUCRE))
    i0, i1 = max(0, int((z0 - HR.Z0) / HR.HUCRE)), min(HR.NZ, int((z1 - HR.Z0) / HR.HUCRE))
    k = min(w / max(j1 - j0, 1), h / max(i1 - i0, 1))
    img = cv2.resize(r[i0:i1, j0:j1], (int((j1 - j0) * k), int((i1 - i0) * k)), interpolation=cv2.INTER_NEAREST)
    pk = lambda x, z: (int((x - x0) / HR.HUCRE * k), int((z - z0) / HR.HUCRE * k))  # noqa: E731

    if kutular:
        for bx, bz, bw, bd in kutular:
            cv2.rectangle(img, pk(bx - bw / 2, bz - bd / 2), pk(bx + bw / 2, bz + bd / 2), (210, 210, 210), 1)

    R, C = kam
    ileri = R @ np.array([0.0, 0.0, -1.0], np.float32)
    f_xz = np.array([ileri[0], ileri[2]], np.float32)
    f_xz /= max(np.linalg.norm(f_xz), 1e-6)
    s_xz = np.array([f_xz[1], -f_xz[0]], np.float32)

    # Fren bölgesi kutusu (0,28 - 0,58 m, ±0,16 m)
    koseler = np.array([
        pk(C[0] + 0.28 * f_xz[0] - 0.16 * s_xz[0], C[2] + 0.28 * f_xz[1] - 0.16 * s_xz[1]),
        pk(C[0] + 0.58 * f_xz[0] - 0.16 * s_xz[0], C[2] + 0.58 * f_xz[1] - 0.16 * s_xz[1]),
        pk(C[0] + 0.58 * f_xz[0] + 0.16 * s_xz[0], C[2] + 0.58 * f_xz[1] + 0.16 * s_xz[1]),
        pk(C[0] + 0.28 * f_xz[0] + 0.16 * s_xz[0], C[2] + 0.28 * f_xz[1] + 0.16 * s_xz[1]),
    ], np.int32)
    renk_fren = (60, 75, 245) if fren_var else (80, 200, 120)
    overlay = img.copy()
    cv2.fillPoly(overlay, [koseler], renk_fren)
    img = cv2.addWeighted(overlay, 0.30, img, 0.70, 0)
    cv2.polylines(img, [koseler], True, renk_fren, 2, cv2.LINE_AA)

    for (x, z), renk in nesneler:
        cv2.circle(img, pk(x, z), 5, renk, -1, cv2.LINE_AA)
        cv2.circle(img, pk(x, z), 5, (20, 20, 20), 1, cv2.LINE_AA)

    cv2.circle(img, pk(C[0], C[2]), 6, (40, 210, 250), -1, cv2.LINE_AA)
    cv2.line(img, pk(C[0], C[2]), pk(C[0] + 0.35 * f_xz[0], C[2] + 0.35 * f_xz[1]), (40, 210, 250), 2, cv2.LINE_AA)

    out = np.full((h, w, 3), (24, 22, 21), np.uint8)
    ox = (w - img.shape[1]) // 2
    oy = (h - img.shape[0]) // 2
    out[oy:oy + img.shape[0], ox:ox + img.shape[1]] = img[:h, :w]
    return out


def _kamera_gercek(P):
    x, z, yaw = P
    th = math.radians(yaw)
    c, s = math.cos(th), math.sin(th)
    Rr = np.array([[c, 0, -s], [0, 1, 0], [s, 0, c]])
    return (Rr.T @ hat.FRONT_CAM.R @ np.diag([1.0, -1.0, -1.0])).astype(np.float32), np.array([x, hat.H_KAM, z], np.float32)


def gercek_demo():
    """Gerçek kayıt (oda_15fps) üstünde eski vs yeni + harita videosu ve seçili kareler."""
    D = np.load(os.path.join(HN, "cikti", "on_isle.npz"))
    poz, ham, ab = D["poz"], D["midas_ham"], D["ab"]
    meta, _, _, kare = hat.kayit_oku()
    N = len(meta)
    Z = np.load(os.path.join(BURASI, "cikti", "gercek", "onbellek.npz"))["Z"]

    yol_t = Y.yol_tasarla(poz, ham, ab)
    yr = math.radians(poz[0, 2])
    kup = {2: (poz[0, 0] + 0.85 * math.sin(yr), poz[0, 1] + 0.85 * math.cos(yr)), 3: (1.15, 1.55)}
    kup_tri = {
        2: Y.kup_ucgenler(*kup[2], 0.24, np.array([250, 175, 65]) / 255.0),
        3: Y.kup_ucgenler(*kup[3], 0.24, np.array([120, 215, 245]) / 255.0),
    }

    hr = HR.Harita(**AZ.HARITA_AYAR)
    gz = AZ.Gorunurluk(hr)
    butun = {k: OS.Butun() for k in (1, 2, 3)}
    fener = YumusakFener()
    fren_say = 0
    fren_kareler = []
    secili = {}

    s = 0.8
    w, h = int(PW * s), int(PH * s)
    W_out, H_out = 8 + 3 * (w + 8), 46 + h + 34
    ff = OS.ffmpeg(os.path.join(SONUC, "recete_gercek.mp4"), W_out, H_out)

    for i in range(N):
        P = tuple(poz[i])
        kam = _kamera_gercek(P)
        z = Z[i].astype(np.float32)
        hr.isle(z, kam=kam)
        zd = HR.ayak_duzelt(z, ayak_carpan=1.0, sadece_uzat=True, menzil=4.0, yay=True)

        tri, _ = Y.yaratik_ucgenler(yol_t, i)
        L = Y.Katman()
        L.ucgenler(tri, P, 1)
        for k in (2, 3):
            L.ucgenler(kup_tri[k][0], P, k)
            L.kenarlar(kup_tri[k][1], P, k)

        gy = np.zeros((PH, PW), np.float32)
        Y.golge_ciz(gy, P, yol_t["P"][i], yol_t["psi"][i], 0.14, 0.22, 0.52)
        for k in (2, 3):
            Y.golge_ciz(gy, P, kup[k], 0.0, 0.16, 0.16, 0.45)

        konum = {1: tuple(yol_t["P"][i]), 2: kup[2], 3: kup[3]}
        alfalar = {}
        for k in (1, 2, 3):
            m = L.kim == k
            gp = float((OS.gor_sirali(zd, L.z)[m] < 0.5).mean()) if m.sum() > 40 else None
            ab_ = butun[k].guncelle(gp)
            ah, bilgi = gz.adim(k, *konum[k], kam[1])
            alfalar[k] = gz.son_alfa(min(ah, ab_), bilgi)

        fren_ham, d_engel, esya_acik = on_fren_kontrol(hr, kam)
        fren_say = min(fren_say + 1, 5) if fren_ham else max(fren_say - 1, 0)
        fren_aktif = fren_say >= 2
        if fren_aktif:
            fren_kareler.append((i, round(d_engel, 2)))

        front = hat.FRONT_CAM.goruntu(kare(i))

        # Sol panel: Eski ham MiDaS kesmesi (2.4 kuralı — yanlış kesmeyi gösterir)
        z_eski = hat.derinlik(ham[i], ab[i])
        vis_eski = Y.gorunurluk(z_eski, L.z)
        gvis_eski = Y.gorunurluk(z_eski, Y.Z_ZEMIN)
        panel_eski = OS.ciz(front, L, gy, vis_eski, gvis_eski)

        # Orta panel: Yeni reçete (yapay karanlık + yumuşak 3D fener + temas gölgesi + çözülme)
        karanlik_front, isik = fener.uygula(front, z, fener_acik=True)
        panel_yeni = cozulme_ciz(karanlik_front, L.renk, L.kim, gy, alfalar, isik, L.z, nesne_parlak={1: 0.48, 2: 0.55, 3: 0.55})

        # Sağ panel: Kuşbakışı harita + fren bölgesi
        nes = [(konum[1], (200, 120, 255)), (konum[2], (65, 175, 250)), (konum[3], (245, 215, 120))]
        panel_har = kusbakisi_fren(hr, kam, nes, PW, PH, fren_aktif)

        rozet_fren = (f"FREN: Engel {int(d_engel * 100)} cm", "#e04f4f") if fren_aktif else ("Ön açık", "#3fb27f")
        rozet_zemin = ("Açık zemin: Eşya konabilir", "#3fb27f") if esya_acik else ("Zemin uygun değil", "#c9a227")

        im = OS.panel_birlestir(
            [panel_eski, panel_yeni, panel_har],
            [
                ("Eski: ham derinlikle piksel kesme", None),
                ("Yeni: fener + karanlık + yumuşak çözülme", rozet_fren),
                ("Zemin haritası + ön fren bölgesi", rozet_zemin),
            ],
            "Gerçek kayıt (oda_15fps) · Elimizdeki malzemeye göre ayarlanmış derinlik",
            f"kare {i} · {i / 15:.1f} sn · Mor: yaratık, sarı/mavi: yere bırakılan eşyalar, ön kutu: 58 cm fren bölgesi",
        )
        ff.stdin.write(im.tobytes())

        if i in (285, 80, 150, 420):
            secili[i] = (panel_eski.copy(), panel_yeni.copy(), panel_har.copy(), fren_aktif, d_engel)
        if fren_aktif and "fren" not in secili and i > 60:
            secili["fren"] = (i, panel_eski.copy(), panel_yeni.copy(), panel_har.copy(), d_engel)

    ff.stdin.close()
    ff.wait()
    print(f"Gerçek kayıt bitti: {N} kare, fren uyarısı verilen kare sayısı: {len(fren_kareler)}")
    if fren_kareler:
        print("  İlk fren anları:", fren_kareler[:5])
    return secili


def sim_demo():
    """Simülasyon (acik) üstünde: yaratık eşyadan çıkıp eşyaya girer, eşya arkada kalınca yumuşakça erir."""
    cikti = os.path.join(BURASI, "cikti", "acik")
    meta = json.load(open(os.path.join(cikti, "meta.json")))
    N = meta["N"]
    Z = np.load(os.path.join(cikti, "onbellek.npz"))["Z"]

    def oku(i, tur):
        b = open(os.path.join(cikti, "kareler", f"{i:04d}_{tur}.bin"), "rb").read()
        if tur == "rgb":
            return cv2.imdecode(np.frombuffer(b, np.uint8), cv2.IMREAD_COLOR)
        if tur.endswith("_z"):
            z = np.frombuffer(b, "<u2").reshape(PH, PW)[::-1].astype(np.float32) / 1000.0
            return np.where(z > 0, z, np.inf).astype(np.float32)
        if tur.endswith("_kim"):
            return np.frombuffer(b, np.uint8).reshape(PH, PW)[::-1].copy()
        return np.frombuffer(b, np.uint8).reshape(PH, PW, 4)[::-1].copy()  # sanal_rgba (RGBA)

    hr = HR.Harita(**AZ.HARITA_AYAR)
    gz = AZ.Gorunurluk(hr)
    butun = {k: OS.Butun() for k in (1, 2, 3)}
    fener = YumusakFener()
    sabit = {2: (meta["kup1"]["x"], meta["kup1"]["z"]), 3: (meta["kup2"]["x"], meta["kup2"]["z"])}
    kutular = [(k["x"], k["z"], k["w"], k["d"]) for k in meta.get("kutular", [])]

    s = 0.8
    w, h = int(PW * s), int(PH * s)
    W_out, H_out = 8 + 3 * (w + 8), 46 + h + 34
    ff = subprocess.Popen(["ffmpeg", "-y", "-loglevel", "error", "-f", "rawvideo", "-pix_fmt", "bgr24", "-s", f"{W_out}x{H_out}",
                           "-r", "15", "-i", "-", "-c:v", "libx264", "-preset", "fast", "-crf", "23", "-pix_fmt", "yuv420p",
                           "-movflags", "+faststart", os.path.join(SONUC, "recete_sim.mp4")], stdin=subprocess.PIPE)

    secili = {}
    fren_say = 0
    fren_kare = 0
    for i in range(N):
        rb = meta["pozlar"][i]["robot"]
        kam = yol1.kamera(rb)
        z = Z[i].astype(np.float32)
        hr.isle(z, kam=kam)
        zd = HR.ayak_duzelt(z, ayak_carpan=1.0, sadece_uzat=True, menzil=4.0, yay=True)

        sz, vz, vk = oku(i, "sahne_z"), oku(i, "sanal_z"), oku(i, "sanal_kim")
        ya = meta["pozlar"][i]["yaratik"]
        konum = {1: (ya["x"], ya["z"]), **sabit}

        alfalar = {}
        for kim in (1, 2, 3):
            a_h, bilgi = gz.adim(kim, *konum[kim], kam[1])
            m = vk == kim
            gp = float((OS.gor_sirali(zd, vz, 0.10)[m] < 0.5).mean()) if m.sum() > 40 else None
            a_b = butun[kim].guncelle(gp)
            alfalar[kim] = gz.son_alfa(min(a_h, a_b), bilgi)

        fren_ham, d_engel, esya_acik = on_fren_kontrol(hr, kam)
        fren_say = min(fren_say + 1, 5) if fren_ham else max(fren_say - 1, 0)
        fren_aktif = fren_say >= 2
        if fren_aktif:
            fren_kare += 1

        front = oku(i, "rgb")
        vr = oku(i, "sanal_rgba")  # RGBA
        sanal_rgb = (vr[:, :, :3].astype(np.float32) / 255.0)
        sanal_bgr = vr[:, :, 2::-1].astype(np.float32)
        sanal_a = (vr[:, :, 3].astype(np.float32) / 255.0)

        # Sol panel: Gerçekte ne olmalıydı (tam derinlik z-tamponu)
        gercek_vis = np.where(sz < vz - 0.005, 0.0, 1.0).astype(np.float32)
        sa_g = (sanal_a * gercek_vis)[..., None]
        panel_gercek = np.clip(front.astype(np.float32) * (1.0 - sa_g) + sanal_bgr * sa_g, 0, 255).astype(np.uint8)

        # Orta panel: Yeni oyun görünümü
        karanlik_front, isik = fener.uygula(front, z, fener_acik=True)
        panel_yeni = cozulme_ciz(karanlik_front, sanal_rgb, np.where(sanal_a > 0.15, vk, 0), None, alfalar, isik, vz,
                                 nesne_parlak={1: 0.45, 2: 0.55, 3: 0.55})

        # Sağ panel: Kuşbakışı harita + fren bölgesi
        nes = [(konum[1], (200, 120, 255)), (konum[2], (65, 175, 250)), (konum[3], (245, 215, 120))]
        panel_har = kusbakisi_fren(hr, kam, nes, PW, PH, fren_aktif, sinir=(-2.4, 2.4, -2.6, 2.0), kutular=kutular)

        asama = next((a["ad"] for a in meta["asamalar"] if a["t0"] <= i / 15 < a["t1"]), meta["asamalar"][-1]["ad"])
        rozet_fren = (f"FREN: Engel {int(d_engel * 100)} cm", "#e04f4f") if fren_aktif else ("Ön açık", "#3fb27f")
        rozet_zemin = ("Açık zemin: Eşya konabilir", "#3fb27f") if esya_acik else ("Zemin uygun değil", "#c9a227")
        im = OS.panel_birlestir(
            [panel_gercek, panel_yeni, panel_har],
            [
                ("Gerçekte ne olmalı (kusursuz derinlik)", None),
                ("Yeni: fener + karanlık + yumuşak çözülme", rozet_fren),
                ("Zemin haritası + ön fren bölgesi", rozet_zemin),
            ],
            f"Oda simülasyonu · {asama}",
            f"kare {i} · {i / 15:.1f} sn · Yaratık {alfalar[1]:.2f} · Eşya1 {alfalar[2]:.2f} · Eşya2 {alfalar[3]:.2f}",
        )
        ff.stdin.write(im.tobytes())

        if "giris" not in secili and i > 90 and 0.28 < alfalar[1] < 0.72 and (vk == 1).sum() > 200:
            secili["giris"] = (i, panel_gercek.copy(), panel_yeni.copy(), panel_har.copy(), alfalar[1])
        if "acik" not in secili and 60 < i < 120 and alfalar[1] > 0.95 and (vk == 1).sum() > 400:
            secili["acik"] = (i, panel_gercek.copy(), panel_yeni.copy(), panel_har.copy(), alfalar[1])
        if "arkada" not in secili and i > 200 and alfalar[2] < 0.10 and (vk == 2).sum() > 150:
            secili["arkada"] = (i, panel_gercek.copy(), panel_yeni.copy(), panel_har.copy(), alfalar[2])
        if fren_aktif and "fren" not in secili:
            secili["fren"] = (i, panel_gercek.copy(), panel_yeni.copy(), panel_har.copy(), d_engel)

    ff.stdin.close()
    ff.wait()
    print(f"Simülasyon bitti: {N} kare, fren kareleri: {fren_kare}, yakalanan anlar: {list(secili.keys())}")
    return secili


def _gercek_kare_oku(kare_no):
    """Mevcut recete_gercek.mp4'ten tek kareyi okur (videoyu baştan üretmeden özet kart için)."""
    cap = cv2.VideoCapture(os.path.join(SONUC, "recete_gercek.mp4"))
    cap.set(cv2.CAP_PROP_POS_FRAMES, kare_no)
    ok, frame = cap.read()
    cap.release()
    assert ok, f"kare {kare_no} okunamadı"
    s = 0.8
    w, h = int(PW * s), int(PH * s)
    paneller = []
    for k in range(3):
        x = 8 + k * (w + 8)
        paneller.append(cv2.resize(frame[46:46 + h, x:x + w], (PW, PH), interpolation=cv2.INTER_CUBIC))
    return paneller


def ozet_kart_yap(gercek_sec, sim_sec):
    """Tek bakışta 4 örnekli yüksek çözünürlüklü PNG özet kartı."""
    w, h = PW, PH
    pad = 14
    ust = 54
    bas = 34
    W_tot = pad + 2 * (w + pad)
    H_tot = ust + 2 * (bas + h + pad) + 28
    tuval = np.full((H_tot, W_tot, 3), (22, 20, 19), np.uint8)

    p1 = gercek_sec[285][0]
    p2 = gercek_sec[285][1]

    giris_info = sim_sec.get("giris") or sim_sec.get("acik")
    p3 = giris_info[2] if giris_info else gercek_sec[285][1]
    giris_etiket = f"3. Eşyaya girince yarım kesilmez, sis gibi erir (sim, kare {giris_info[0]})" if giris_info else "3. Açık zeminde dolaşım"

    if "fren" in sim_sec:
        fi, _, _, p4, fd = sim_sec["fren"]
        fren_etiket = f"4. Aynı haritadan çarpışma freni: engel {int(fd * 100)} cm (sim, kare {fi})"
    elif "fren" in gercek_sec:
        fi, _, _, p4, fd = gercek_sec["fren"]
        fren_etiket = f"4. Aynı haritadan çarpışma freni: engel {int(fd * 100)} cm (kare {fi})"
    else:
        p4 = gercek_sec[285][2]
        fren_etiket = "4. Robotun çıkardığı zemin haritası (koyu = açık, renkli = engel)"

    kartlar = [
        (0, 0, p1, "1. ESKİ: Ham derinlik modeli açık zemindeki yaratığı yanlış kesiyor", "#e04f4f"),
        (1, 0, p2, "2. YENİ (aynı gerçek kare): Karanlık + 3D fener, yaratık ve gölgesi sağlam", "#3fb27f"),
        (0, 1, p3, giris_etiket, "#8b7cf6"),
        (1, 1, p4, fren_etiket, "#e5a93c"),
    ]
    for col, row, img, _, _ in kartlar:
        x = pad + col * (w + pad)
        y = ust + row * (bas + h + pad) + bas
        tuval[y:y + h, x:x + w] = img

    yz = Yazici(tuval)
    yz.yaz((pad, 14), "Elimizdeki Malzemeye Göre Derinlik ve Görünüm Örnekleri (MiDaS-V2 + Düz Zemin)", font(20, True))
    for col, row, _, etiket, renk in kartlar:
        x = pad + col * (w + pad)
        y = ust + row * (bas + h + pad) + 6
        yz.rozet((x, y), etiket, font(14, True), hex_rgb(renk) + (235,), (18, 18, 18))
    yz.yaz((pad, H_tot - 22), "Özet: Zor yerleri oyundan çıkardık. Yakın zeminde güvenilir harita, eşya arkasında yumuşak erime, uzakta karanlık + yumuşak 3D fener.",
           font(13), (185, 185, 185))
    cv2.imwrite(os.path.join(SONUC, "recete_ozet.png"), yz.bgr())
    print("Özet kart yazıldı:", os.path.join(SONUC, "recete_ozet.png"))


def main():
    os.makedirs(SONUC, exist_ok=True)
    if os.environ.get("SKIP_GERCEK") == "1" and os.path.exists(os.path.join(SONUC, "recete_gercek.mp4")):
        p_eski, p_yeni, p_har = _gercek_kare_oku(285)
        g = {285: (p_eski, p_yeni, p_har, False, 9.9)}
    else:
        g = gercek_demo()
    s = sim_demo()
    ozet_kart_yap(g, s)


if __name__ == "__main__":
    main()
