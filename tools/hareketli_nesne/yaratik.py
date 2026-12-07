"""Yerde yürüyen ~25 cm dört ayaklı yaratık: yol, adım (ayak yere basınca kaymaz), üçgen ağ, z-tamponlu çizim, gölge.

Dünya: x sağ, y yukarı, z ileri (M0 çerçevesi, metre). Yön açısı psi: ileri = (sin psi, cos psi).
"""
import math

import cv2
import numpy as np

import hat

FPS = 15.0

# ---------------------------------------------------------------- yol
def hiz_plani(t):
    """0,10-0,40 m/sn arası değişen hız; 12 sn'lik döngü: yavaş, hızlan, hızlı, yavaşla, orta."""
    u = t % 12.0
    if u < 2.5:
        return 0.10
    if u < 4.0:
        return 0.10 + 0.30 * (u - 2.5) / 1.5
    if u < 6.5:
        return 0.40
    if u < 8.0:
        return 0.40 - 0.18 * (u - 6.5) / 1.5
    if u < 10.0:
        return 0.22
    return 0.22 - 0.12 * (u - 10.0) / 2.0


def _yumusat(a, k):
    p = np.pad(a, (k, k), mode="edge")
    return np.convolve(p, np.ones(2 * k + 1) / (2 * k + 1), mode="valid")


HUCRE = 0.05
X0, Z0, GN = -2.5, -3.0, 160  # harita: x -2,5..5,5 / z -3..5 m


def doluluk_haritasi(poz, ham, ab, adim=2, ornek=4):
    """MiDaS dikey engel pikselleri (zeminden 9-60 cm) poza göre zemine izdüşülür; sık görülen hücre dolu.
    Zemin olarak hiç görülmemiş hücre de yürünmez sayılır."""
    dolu = np.zeros((GN, GN), np.float32)
    bos = np.zeros((GN, GN), np.float32)
    R = hat.RAYS_ROB[::ornek, ::ornek]
    for i in range(0, len(poz), adim):
        z = hat.derinlik(ham[i], ab[i])[::ornek, ::ornek]
        P = z[..., None] * R
        y = hat.H_KAM + P[..., 1]
        yatay = np.hypot(P[..., 0], P[..., 2])
        th = math.radians(poz[i, 2])
        c, s_ = math.cos(th), math.sin(th)
        wx = poz[i, 0] + P[..., 0] * c + P[..., 2] * s_
        wz = poz[i, 1] - P[..., 0] * s_ + P[..., 2] * c
        gx = ((wx - X0) / HUCRE).astype(int)
        gz = ((wz - Z0) / HUCRE).astype(int)
        ic = (gx >= 0) & (gx < GN) & (gz >= 0) & (gz < GN) & (yatay < 2.6)
        eng = ic & (y > hat.DIKEY_ESIK) & (y < 0.60)
        zem = ic & (np.abs(y) < 0.04)
        np.add.at(dolu, (gz[eng], gx[eng]), 1.0)
        np.add.at(bos, (gz[zem], gx[zem]), 1.0)
    engel = (dolu >= 15) & (dolu > 1.5 * bos)
    occ = cv2.dilate(engel.astype(np.uint8), np.ones((3, 3), np.uint8)) > 0  # yaratık yarıçapı ~ 10 cm pay
    return occ | (bos < 3), engel  # hiç zemin görülmeyen hücre de yürünmez


def _dolu_mu(occ, x, z):
    gx, gz = int((x - X0) / HUCRE), int((z - Z0) / HUCRE)
    if not (0 <= gx < GN and 0 <= gz < GN):
        return True
    return bool(occ[gz, gx])


def yol_tasarla(poz, ham=None, ab=None):
    """Robotun (yumuşatılmış) önünde gezen bir hedefe, hız ve dönüş sınırıyla, boş zeminde yürür.

    Yol kayıttan önce bir kez hesaplanır ve dünyaya sabitlenir; çizimde poz gürültüsü yaratığın
    kendi hareketine karışmaz. Dönüş hızı <= 140°/sn, robota 0,55 m'den fazla yaklaşmaz, MiDaS'tan
    çıkan doluluk haritasındaki eşyaların içine girmez (yanlarından ve arkalarından dolaşır).
    """
    N = len(poz)
    if ham is not None:
        occ, engel = doluluk_haritasi(poz, ham, ab)
    else:
        occ = engel = np.zeros((GN, GN), bool)
    xs, zs = _yumusat(poz[:, 0], 9), _yumusat(poz[:, 1], 9)
    yw = _yumusat(np.unwrap(np.radians(poz[:, 2])), 12)
    t = np.arange(N) / FPS
    D = 1.25 + 0.25 * np.sin(2 * math.pi * t / 13.0)
    lat = 0.55 * np.sin(2 * math.pi * t / 9.0)
    Tx = xs + D * np.sin(yw) + lat * np.cos(yw)
    Tz = zs + D * np.cos(yw) - lat * np.sin(yw)

    P = np.zeros((N, 2))
    psi = np.zeros(N)
    v = np.zeros(N)
    # başlangıç: robotun önündeki ilk boş zemin hücresi
    P[0] = (xs[0] + 0.7 * math.sin(yw[0]), zs[0] + 0.7 * math.cos(yw[0]))
    for k in range(60):
        d = 0.7 - 0.01 * k
        P[0] = (xs[0] + d * math.sin(yw[0]) + 0.35 * math.cos(yw[0]), zs[0] + d * math.cos(yw[0]) - 0.35 * math.sin(yw[0]))
        if not _dolu_mu(occ, *P[0]):
            break
    psi[0] = yw[0] + math.pi * 0.5
    dt = 1.0 / FPS
    for i in range(1, N):
        hx, hz = Tx[i] - P[i - 1, 0], Tz[i] - P[i - 1, 1]
        hedef = math.atan2(hx, hz)
        rx, rz = P[i - 1, 0] - xs[i], P[i - 1, 1] - zs[i]
        dr = math.hypot(rx, rz)
        if dr < 0.55:  # robota çarpma: uzaklaşan yöne kır
            kac = math.atan2(rx, rz)
            w = min((0.55 - dr) / 0.2, 1.0)
            hedef = math.atan2((1 - w) * math.sin(hedef) + w * math.sin(kac), (1 - w) * math.cos(hedef) + w * math.cos(kac))
        v[i] = hiz_plani(t[i])
        mx = math.radians(140.0) * dt
        secim = None
        for sapma in (0, 15, -15, 30, -30, 50, -50, 75, -75, 105, -105, 140, -140, 180):
            h = hedef + math.radians(sapma)
            err = (h - psi[i - 1] + math.pi) % (2 * math.pi) - math.pi
            ps = psi[i - 1] + max(-mx, min(mx, err))
            ileri = np.array([math.sin(ps), math.cos(ps)])
            q = P[i - 1] + v[i] * dt * ileri
            bak = P[i - 1] + 0.20 * ileri  # 20 cm ilerisi de boş olmalı
            if not _dolu_mu(occ, *q) and not _dolu_mu(occ, *bak):
                secim = (ps, q)
                break
        if secim is None:  # sıkıştı: yerinde dön (yine yürür gibi en düşük hızla)
            ps = psi[i - 1] + mx
            secim = (ps, P[i - 1] + 0.0 * dt)
        psi[i], P[i] = secim
    v[0] = v[1]
    s = np.concatenate([[0.0], np.cumsum(np.hypot(np.diff(P[:, 0]), np.diff(P[:, 1])))])
    return dict(P=P, psi=psi, v=v, s=s, occ=occ, engel=engel)


# ---------------------------------------------------------------- adım (trot), ayak yere basınca dünyada sabit
C_ADIM = 0.24       # tam döngüde alınan yol (m)
KALCA = {  # ad: (yerel x, yerel z, faz kayması, ön mü)
    "on_sol": (-0.050, 0.095, 0.0, True), "arka_sag": (0.050, -0.095, 0.0, False),
    "on_sag": (0.050, 0.095, 0.5, True), "arka_sol": (-0.050, -0.095, 0.5, False),
}
L1 = L2 = 0.078
KALCA_Y = 0.135
AYAK_R = 0.016


def _yerel_dunya(lx, ly, lz, px, pz, psi):
    c, s = math.cos(psi), math.sin(psi)
    return np.array([px + lx * c + lz * s, ly, pz - lx * s + lz * c])


def _s_poz(yol, s):
    P, psi, ss = yol["P"], np.unwrap(yol["psi"]), yol["s"]
    return np.interp(s, ss, P[:, 0]), np.interp(s, ss, P[:, 1]), float(np.interp(s, ss, psi))


def ayaklar(yol, i):
    """i. karede dört ayağın dünya konumu ve yere basıp basmadığı."""
    s = yol["s"][i]
    out = {}
    for ad, (lx, lz, o, _) in KALCA.items():
        phi = s / C_ADIM + o
        n = math.floor(phi)
        fr = phi - n

        def basma(k):
            sm = (k - o + 0.25) * C_ADIM
            px, pz, ps = _s_poz(yol, sm)
            return _yerel_dunya(lx, AYAK_R, lz, px, pz, ps)

        if fr < 0.5:
            out[ad] = (basma(n), True)
        else:
            u = (fr - 0.5) / 0.5
            a, b = basma(n), basma(n + 1)
            p = a + (b - a) * (0.5 - 0.5 * math.cos(math.pi * u))
            p[1] += 0.032 * math.sin(math.pi * u)
            out[ad] = (p, False)
    return out


# ---------------------------------------------------------------- üçgen ağ
def _elipsoid(c, r, n_lat=7, n_lon=12):
    tris = []
    th = np.linspace(0, math.pi, n_lat + 1)
    ph = np.linspace(0, 2 * math.pi, n_lon + 1)
    V = np.array([[[c[0] + r[0] * math.sin(a) * math.sin(b), c[1] + r[1] * math.cos(a), c[2] + r[2] * math.sin(a) * math.cos(b)]
                   for b in ph] for a in th])
    for i in range(n_lat):
        for j in range(n_lon):
            p00, p01, p10, p11 = V[i, j], V[i, j + 1], V[i + 1, j], V[i + 1, j + 1]
            if i > 0:
                tris.append((p00, p01, p11))
            if i < n_lat - 1:
                tris.append((p00, p11, p10))
    return tris


def _silindir(a, b, ra, rb, n=6):
    a, b = np.asarray(a, float), np.asarray(b, float)
    d = b - a
    d /= max(np.linalg.norm(d), 1e-9)
    e1 = np.cross(d, [0, 1, 0] if abs(d[1]) < 0.9 else [1, 0, 0])
    e1 /= np.linalg.norm(e1)
    e2 = np.cross(d, e1)
    ang = np.linspace(0, 2 * math.pi, n + 1)
    A = [a + ra * (math.cos(t) * e1 + math.sin(t) * e2) for t in ang]
    B = [b + rb * (math.cos(t) * e1 + math.sin(t) * e2) for t in ang]
    tris = []
    for k in range(n):
        tris += [(A[k], A[k + 1], B[k + 1]), (A[k], B[k + 1], B[k])]
    return tris


def _ik(kalca, ayak, bukum):
    d = ayak - kalca
    L = np.linalg.norm(d)
    L = min(L, L1 + L2 - 1e-3)
    u = d / max(np.linalg.norm(d), 1e-9)
    a = L / 2.0
    h = math.sqrt(max(L1 * L1 - a * a, 0.0))
    p = bukum - np.dot(bukum, u) * u
    p /= max(np.linalg.norm(p), 1e-9)
    return kalca + u * a + p * h


GOVDE = np.array([150, 214, 64]) / 255.0
KOYU = np.array([78, 128, 40]) / 255.0
KARIN = np.array([206, 236, 150]) / 255.0
GOZ = np.array([255, 190, 40]) / 255.0


def yaratik_ucgenler(yol, i):
    """Dünya koordinatında üçgenler: liste (3x3 dizi, RGB 0-1, ışık yayar mı)."""
    px, pz = yol["P"][i]
    psi = yol["psi"][i]
    s = yol["s"][i]
    bob = 0.006 * abs(math.sin(2 * math.pi * s / C_ADIM))
    W = lambda lx, ly, lz: _yerel_dunya(lx, ly, lz, px, pz, psi)  # noqa: E731
    parca = []

    def ekle(tris, renk, isik=False):
        for t in tris:
            parca.append((np.array([W(*p) for p in t]), renk, isik))

    ekle(_elipsoid((0, 0.150 + bob, 0), (0.068, 0.060, 0.140)), GOVDE)
    ekle(_elipsoid((0, 0.128 + bob, 0.01), (0.050, 0.030, 0.110), 5, 10), KARIN)
    ekle(_elipsoid((0, 0.205 + bob, 0.150), (0.052, 0.048, 0.060), 6, 10), GOVDE)
    ekle(_elipsoid((0, 0.190 + bob, 0.205), (0.028, 0.026, 0.040), 4, 8), KOYU)
    for sx in (-1, 1):
        ekle(_silindir((0.030 * sx, 0.235 + bob, 0.140), (0.042 * sx, 0.272 + bob, 0.128), 0.016, 0.002, 5), KOYU)
        ekle(_elipsoid((0.026 * sx, 0.218 + bob, 0.198), (0.011, 0.011, 0.008), 3, 6), GOZ, True)
    ekle(_silindir((0, 0.170 + bob, -0.130), (0, 0.215 + bob, -0.235), 0.014, 0.004, 5), KOYU)

    ay = ayaklar(yol, i)
    ileri = np.array([math.sin(psi), 0.0, math.cos(psi)])
    for ad, (lx, lz, _, on) in KALCA.items():
        kalca = W(lx, KALCA_Y + bob, lz)
        ayak = ay[ad][0]
        diz = _ik(kalca, ayak, -ileri if on else ileri)
        parca += [(t, KOYU, False) for t in map(np.array, _silindir(kalca, diz, 0.019, 0.014))]
        parca += [(t, KOYU, False) for t in map(np.array, _silindir(diz, ayak, 0.013, 0.011))]
        parca += [(t, KOYU, False) for t in map(np.array, _elipsoid(ayak, (0.017, 0.012, 0.022), 3, 6))]
    return parca, ay


def kup_ucgenler(cx, cz, size, renk):
    hs = size * 0.5
    v = np.array([(cx - hs, 0, cz - hs), (cx + hs, 0, cz - hs), (cx + hs, 0, cz + hs), (cx - hs, 0, cz + hs),
                  (cx - hs, size, cz - hs), (cx + hs, size, cz - hs), (cx + hs, size, cz + hs), (cx - hs, size, cz + hs)], float)
    yuz = [(0, 1, 2, 3), (4, 5, 6, 7), (0, 1, 5, 4), (1, 2, 6, 5), (2, 3, 7, 6), (3, 0, 4, 7)]
    tris = []
    for a, b, c, d in yuz:
        tris += [(v[[a, b, c]], renk, False), (v[[a, c, d]], renk, False)]
    kenar = [(0, 1), (1, 2), (2, 3), (3, 0), (4, 5), (5, 6), (6, 7), (7, 4), (0, 4), (1, 5), (2, 6), (3, 7)]
    return tris, [(v[a], v[b]) for a, b in kenar]


# ---------------------------------------------------------------- z-tamponlu yazılım çizimi
ISIK = np.array([-0.35, 0.85, 0.40])
ISIK /= np.linalg.norm(ISIK)
Z_YAKIN = 0.12


def _yakin_kirp(P):
    out = []
    n = len(P)
    for k in range(n):
        a, b = P[k], P[(k + 1) % n]
        ai, bi = a[2] >= Z_YAKIN, b[2] >= Z_YAKIN
        if ai:
            out.append(a)
        if ai != bi:
            t = (Z_YAKIN - a[2]) / (b[2] - a[2])
            out.append(a + t * (b - a))
    return out


class Katman:
    def __init__(self):
        self.renk = np.zeros((hat.PH, hat.PW, 3), np.float32)
        self.z = np.full((hat.PH, hat.PW), np.inf, np.float32)
        self.kim = np.zeros((hat.PH, hat.PW), np.int8)

    def ucgenler(self, parca, poz, kim):
        rx, rz, ryaw = poz
        if not parca:
            return
        T = np.stack([p[0] for p in parca])  # (n,3,3)
        Pc = hat.dunya_kamera(T.reshape(-1, 3), rx, rz, ryaw).reshape(-1, 3, 3)
        for (Tw, renk, isik), tc in zip(parca, Pc):
            if (tc[:, 2] < Z_YAKIN).all():
                continue
            nrm = np.cross(Tw[1] - Tw[0], Tw[2] - Tw[0])
            nn = np.linalg.norm(nrm)
            if nn < 1e-12:
                continue
            nrm /= nn
            # Ağ yön sırası karışık olabilir: iki yüzlü Lambert
            lam = abs(float(np.dot(nrm, ISIK)))
            sh = 1.0 if isik else 0.42 + 0.58 * lam
            poly = [tc[0], tc[1], tc[2]]
            if (tc[:, 2] < Z_YAKIN).any():
                poly = _yakin_kirp(poly)
                if len(poly) < 3:
                    continue
            poly = np.array(poly)
            uv = hat.kamera_piksel(poly)
            for k in range(1, len(poly) - 1):
                self._ciz(uv[[0, k, k + 1]], poly[[0, k, k + 1], 2], renk * sh, kim)

    def _ciz(self, uv, z, renk, kim):
        x0, y0 = max(int(math.floor(uv[:, 0].min())), 0), max(int(math.floor(uv[:, 1].min())), 0)
        x1, y1 = min(int(math.ceil(uv[:, 0].max())) + 1, hat.PW), min(int(math.ceil(uv[:, 1].max())) + 1, hat.PH)
        if x1 <= x0 or y1 <= y0:
            return
        m = np.zeros((y1 - y0, x1 - x0), np.uint8)
        q = np.round((uv - [x0, y0]) * 16).astype(np.int32)
        cv2.fillConvexPoly(m, q, 1, lineType=cv2.LINE_8, shift=4)
        if not m.any():
            return
        A = np.array([[uv[0, 0], uv[0, 1], 1], [uv[1, 0], uv[1, 1], 1], [uv[2, 0], uv[2, 1], 1]])
        try:
            a, b, c = np.linalg.solve(A, 1.0 / z)
        except np.linalg.LinAlgError:
            a, b, c = 0.0, 0.0, float(np.mean(1.0 / z))
        yy, xx = np.mgrid[y0:y1, x0:x1]
        zz = 1.0 / np.maximum(a * (xx + 0.5) + b * (yy + 0.5) + c, 1e-3)
        zb = self.z[y0:y1, x0:x1]
        w = (m > 0) & (zz < zb)
        zb[w] = zz[w]
        self.renk[y0:y1, x0:x1][w] = renk
        self.kim[y0:y1, x0:x1][w] = kim

    def kenarlar(self, kenar, poz, kim, renk=(1.0, 1.0, 1.0)):
        """Küpün beyaz kenarları (orijinal küp görünümü); z testiyle önde kalan kısımlar."""
        rx, rz, ryaw = poz
        self.kenar_maske = getattr(self, "kenar_maske", np.zeros((hat.PH, hat.PW), np.float32))
        for a, b in kenar:
            pc = hat.dunya_kamera(np.array([a, b]), rx, rz, ryaw)
            seg = _yakin_kirp([pc[0], pc[1]])
            if len(seg) < 2:
                continue
            seg = np.array(seg[:2])
            uv = hat.kamera_piksel(seg)
            m = np.zeros((hat.PH, hat.PW), np.uint8)
            cv2.line(m, tuple(np.round(uv[0] * 16).astype(int)), tuple(np.round(uv[1] * 16).astype(int)), 255, 2,
                     cv2.LINE_AA, shift=4)
            ez = float(seg[:, 2].mean())
            w = (m > 0) & ((self.kim == kim) | (self.z > ez))
            self.renk[w] = renk
            self.kim[w] = kim
            self.z[w] = np.minimum(self.z[w], ez)
            self.kenar_maske[w] = np.maximum(self.kenar_maske[w], m[w] / 255.0)


# ---------------------------------------------------------------- gölge (zeminde, aynı dikey örtme kuralına uyar)
def golge_ciz(golge, poz, merkez, psi, rx_, rz_, guc, n=28, sigma_m=0.03):
    """Zemin üstünde yumuşak elips gölge. golge: (H,W) float [0,1] birikim."""
    rx, rz, ryaw = poz
    t = np.linspace(0, 2 * math.pi, n, endpoint=False)
    c, s = math.cos(psi), math.sin(psi)
    lx, lz = rx_ * np.cos(t), rz_ * np.sin(t)
    P = np.stack([merkez[0] + lx * c + lz * s, np.zeros(n), merkez[1] - lx * s + lz * c], 1)
    pc = hat.dunya_kamera(P, rx, rz, ryaw)
    if (pc[:, 2] < Z_YAKIN).any():
        return
    uv = hat.kamera_piksel(pc)
    if uv[:, 0].max() < -40 or uv[:, 0].min() > hat.PW + 40 or uv[:, 1].max() < -40 or uv[:, 1].min() > hat.PH + 40:
        return
    m = np.zeros((hat.PH, hat.PW), np.float32)
    cv2.fillPoly(m, [np.round(uv * 16).astype(np.int32)], 1.0, cv2.LINE_AA, shift=4)
    zc = float(pc[:, 2].mean())
    sig = max(0.8, sigma_m * hat.FRONT_CAM.f / zc)
    m = cv2.GaussianBlur(m, (0, 0), sig)
    np.maximum(golge, m * guc, out=golge)


Z_ZEMIN = np.where(hat.RAYS_ROB[:, :, 1] < -1e-3, hat.H_KAM / np.maximum(-hat.RAYS_ROB[:, :, 1], 1e-3), np.inf).astype(np.float32)


def gorunurluk(z_env, z_sanal):
    """2.4 kararı (make_vertical_occlusion.py): yalnız y > 9 cm engeller örter, 10 cm pay, 14 cm geçiş."""
    y_env = hat.H_KAM + z_env * hat.RAYS_ROB[:, :, 1]
    eff = np.where(y_env > hat.DIKEY_ESIK, z_env, 99.0)
    return np.clip((eff - (z_sanal - 0.10)) / 0.14, 0.0, 1.0)
