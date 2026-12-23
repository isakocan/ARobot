"""İşaret levhalarının robotun kamerasından okunurluğunu ölçer (robot gerekmez).

  python tools/isaret_uret/okunurluk.py oran [dll klasörü]   uzaklık ve bakış açısına göre okunma oranı: boş levha, tasarımlı levha, iki yüzlü ayak
  python tools/isaret_uret/okunurluk.py tur  [dll klasörü]   yapay odada baştan sona tur: düz levhalı ve ayaklı kulelerle konum ve harita hatası
  python tools/isaret_uret/okunurluk.py olcek [dll klasörü]  okunan uzaklık gerçeğinin kaç katı (1,00 olmalı, uzakta büyüyorsa köşeler içeri kayıyor)

Levhanın kendisi (isaret_ciz.py'nin çizdiği sayfa) gerçek mercek modeliyle 1280x720 çift balık gözü kareye yansıtılır,
kareler oyunun konum motoruna (araki_konum.dll) verilir. Bulanıklık, parlaklık ve gürültü gerçek tur kayıtlarına göre seçildi.
"""
import ctypes as C
import math
import os
import sys
from concurrent.futures import ProcessPoolExecutor

import cv2
import numpy as np

BURASI = os.path.dirname(os.path.abspath(__file__))
KOK = os.path.abspath(os.path.join(BURASI, '..', '..'))
sys.path.insert(0, BURASI)
sys.path.insert(0, os.path.join(KOK, 'tools', 'konum_olcum'))

LENS = np.array([[318.20, 316.51, 189.07, -0.0280], [960.28, 317.94, 190.24, -0.0256]])
H_KAM = 0.189
EN, BOY, KX, KY, KARE = 0.210, 0.297, 0.015, 0.070, 0.18
# Gerçek kayıttaki işaretlere oturtulan değerler (piksel bulanıklığı, gürültü, siyah ve beyaz gri tonu)
BULANIK, GURULTU, SIYAH, BEYAZ = 0.50, 3.0, 26.0, 176.0
ORNEK = 3                                  # piksel başına ışın (kenar başına)


def don(rx, ry, rz):
    a, b, c = np.radians([rx, ry, rz])
    Rx = np.array([[1, 0, 0], [0, math.cos(a), -math.sin(a)], [0, math.sin(a), math.cos(a)]])
    Ry = np.array([[math.cos(b), 0, math.sin(b)], [0, 1, 0], [-math.sin(b), 0, math.cos(b)]])
    Rz = np.array([[math.cos(c), -math.sin(c), 0], [math.sin(c), math.cos(c), 0], [0, 0, 1]])
    return Rz @ Ry @ Rx


MERCEK2 = don(0.949, -0.578, 0.639)
EGIM = don(0, 0, 2.12) @ don(0.36, 0, 0)


def isinlar(px, py):
    """Piksel -> robotun düz eksenindeki birim yön (x sağ, y yukarı, z ileri). Daire dışı NaN."""
    i = (px >= 640).astype(int)
    L = LENS[i]
    dx, dy = px - L[..., 0], -(py - L[..., 1])
    r = np.hypot(dx, dy)
    rr = r / L[..., 2]
    th = rr.copy()
    for _ in range(6):
        th -= (th * (1 + L[..., 3] * (th * th - 1)) - rr) / (1 + L[..., 3] * (3 * th * th - 1))
    s = np.sin(th) / np.maximum(r, 1e-9)
    k = np.stack([dx * s, dy * s, np.cos(th)], -1)
    k2 = k @ MERCEK2                       # devrik ile çarpım
    c = np.where(i[..., None] == 0, k, k2 * np.array([-1.0, 1.0, -1.0]))
    d = np.stack([c[..., 1], -c[..., 0], c[..., 2]], -1) @ EGIM
    d[th > math.radians(96)] = np.nan
    return d


def piksel(d):
    """Robotun düz eksenindeki yön -> piksel (yalnız ön/arka merceğin kendi yarısı)."""
    d = np.asarray(d, float) @ EGIM.T
    c = np.stack([-d[..., 1], d[..., 0], d[..., 2]], -1)
    on = c[..., 2] >= 0
    k = np.where(on[..., None], c, (c * np.array([-1.0, 1.0, -1.0])) @ MERCEK2.T)
    L = LENS[np.where(on, 0, 1)]
    k = k / np.linalg.norm(k, axis=-1, keepdims=True)
    th = np.arccos(np.clip(k[..., 2], -1, 1))
    n = np.maximum(np.hypot(k[..., 0], k[..., 1]), 1e-12)
    r = th * (1 + L[..., 3] * (th * th - 1)) * L[..., 2]
    return np.stack([L[..., 0] + k[..., 0] / n * r, L[..., 1] - k[..., 1] / n * r], -1)


# ------------------------------------------------------------------ levha dokuları
def dokular():
    """(tür, kule) -> 0..1 yansıtma, A4, 4 piksel/mm. Türler: bos, levha, sol, sag"""
    import pymupdf as fitz
    import isaret_ciz as iz
    cikti = {}
    for tur in ('bos', 'levha', 'sol', 'sag'):
        for no in range(8):
            if tur in ('sol', 'sag') and not 1 <= no <= 6:
                continue
            b = fitz.open()
            if tur == 'bos':
                s = iz.Sayfa(b)
                iz.kare_isaret(s, no, desen=False)
            else:
                iz.levha(b, no, '' if tur == 'levha' else tur)
            p = b[0].get_pixmap(matrix=fitz.Matrix(4 / iz.MM, 4 / iz.MM), colorspace=fitz.csGRAY)
            g = np.frombuffer(p.samples, np.uint8).reshape(p.height, p.width).astype(np.float32) / 255
            cikti[tur, no] = np.clip((g - 0.065) / 0.935, 0, 1)
    return cikti


def mip(g, kat):
    h, w = g.shape
    return cv2.resize(g, (max(4, round(w / kat)), max(4, round(h / kat))), interpolation=cv2.INTER_AREA) if kat > 1.01 else g


class Levha:
    """Dünyada dik duran A4. (x, z): sayfanın alt kenar ortası, aci: baktığı yön (derece, 0 = +z), alt: yerden yükseklik."""

    def __init__(self, doku, x, z, aci, alt):
        a = math.radians(aci)
        self.n = np.array([math.sin(a), 0, math.cos(a)])
        self.u = np.array([-math.cos(a), 0, math.sin(a)])             # bakana göre sağ
        self.o = np.array([x, alt + BOY, z]) - self.u * EN / 2        # sol üst köşe
        self.doku = doku


def duvar_levhasi(doku, x, z, aci, orta=0.17):
    """İşaretin ortası yerden 'orta' kadar yukarıda."""
    return Levha(doku, x, z, aci, orta - (BOY - KY - KARE / 2))


YARI = 37.5                                # ayağın her yüzü, baktığı yönden bu kadar dönük (yüzler arası 105°)


def ayak(sol, sag, x, z, aci, yari=YARI):
    """Sırtı (x, z)'de ve 'aci' yönüne bakan iki yüzlü ayak. yari: yüzlerin duvar yönünden dönüklüğü (derece)."""
    cikti = []
    for doku, yan in ((sol, 1), (sag, -1)):
        yuz = aci + yari * yan
        a = math.radians(yuz)
        sag_yon = np.array([-math.cos(a), math.sin(a)])               # yüze bakana göre sağ (x, z)
        m = np.array([x, z]) - sag_yon * EN / 2 * yan                 # sol yüzün kat yeri kendi sağında
        cikti.append(Levha(doku, m[0], m[1], yuz, 0.0))
    return cikti


class Cizici:
    def __init__(self):
        o = (np.arange(ORNEK) - (ORNEK - 1) / 2) / ORNEK
        X, Y = np.meshgrid((np.arange(1280)[:, None] + o).ravel(), (np.arange(720)[:, None] + o).ravel())
        self.d = np.concatenate([isinlar(X[i:i + 270], Y[i:i + 270]).astype(np.float32) for i in range(0, len(Y), 270)])
        X, Y = np.meshgrid(np.arange(1280.0), np.arange(720.0))
        self.d1 = isinlar(X, Y).astype(np.float32)
        r = np.random.default_rng(3)
        z = np.zeros((1024, 1024), np.float32)
        for b, g in ((1024, .25), (512, .3), (256, .35), (64, .45), (16, .4), (6, .35)):
            z += g * cv2.resize(r.standard_normal((b, b)).astype(np.float32), (1024, 1024), interpolation=cv2.INTER_CUBIC)
        self.zemin = np.clip(0.5 + 0.16 * z, 0.05, 1)                 # 1 piksel = 4 mm, döşenir
        self.duvar = np.clip(0.78 + 0.05 * np.roll(z, 200, 0), 0.2, 1)

    def _ornekle(self, g, u, v):
        h, w = g.shape
        return cv2.remap(g, (np.mod(u, 1) * w).astype(np.float32), (np.mod(v, 1) * h).astype(np.float32), cv2.INTER_LINEAR, borderMode=cv2.BORDER_WRAP)

    def kare(self, poz, levhalar, oda, rng):
        """poz: x, z, yaw (derece). oda: x0, x1, z0, z1 ya da None (yalnız levhalar ve düz fon)."""
        x, z, yw = poz
        c, s = math.cos(math.radians(yw)), math.sin(math.radians(yw))

        def dunya(d):
            return d[..., 0] * c + d[..., 2] * s, d[..., 1], -d[..., 0] * s + d[..., 2] * c
        with np.errstate(divide='ignore', invalid='ignore'):
            wx, wy, wz = dunya(self.d1)
            if oda is None:
                renk = np.where(wy < -0.05, 0.45, 0.78).astype(np.float32)
            else:
                tz = np.where(wy < 0, -H_KAM / wy, np.inf)
                tx = np.where(wx > 0, (oda[1] - x) / wx, (oda[0] - x) / wx)
                td = np.where(wz > 0, (oda[3] - z) / wz, (oda[2] - z) / wz)
                derin = np.minimum(np.minimum(tz, tx), td)
                yer = tz <= np.minimum(tx, td)
                px, py, pz = x + derin * wx, H_KAM + derin * wy, z + derin * wz
                renk = np.where(yer, self._ornekle(self.zemin, px / 4.096, pz / 4.096),
                                self._ornekle(self.duvar, (px + pz) / 4.096, py / 4.096)).astype(np.float32)
                renk = np.where(py > 2.5, 0.9, renk)
            kam = np.array([x, H_KAM, z])
            # Uzaktan yakına: yakındaki levha öndekini örter
            for L in sorted(levhalar, key=lambda l: -np.hypot(*(l.o + l.u * EN / 2 - kam)[[0, 2]])):
                q = L.o - kam
                if q @ L.n >= 0:
                    continue                                          # arkadan bakılıyor
                kose = np.array([q + L.u * a * EN + np.array([0, -b * BOY, 0]) for a in np.linspace(0, 1, 9) for b in np.linspace(0, 1, 9)])
                r = np.stack([kose[:, 0] * c - kose[:, 2] * s, kose[:, 1], kose[:, 0] * s + kose[:, 2] * c], -1)
                p = piksel(r)
                for yarim in (0, 1):
                    q2 = p[(p[:, 0] >= 640) == bool(yarim)]
                    if len(q2) == 0:
                        continue
                    # Dikişten taşan levhada payı geniş tut: merceğin kendi yarısının tamamı çizilsin
                    pay = 6 if len(q2) == len(p) else 40
                    x0, x1 = int(max(640 * yarim, q2[:, 0].min() - pay)), int(min(640 * (yarim + 1), q2[:, 0].max() + pay + 1))
                    y0, y1 = int(max(0, q2[:, 1].min() - pay)), int(min(720, q2[:, 1].max() + pay + 1))
                    if x1 <= x0 or y1 <= y0:
                        continue
                    ex, ey, ez = dunya(self.d[y0 * ORNEK:y1 * ORNEK, x0 * ORNEK:x1 * ORNEK])
                    dn = ex * L.n[0] + ez * L.n[2]
                    t = np.where(dn < -1e-4, (q @ L.n) / dn, np.nan)
                    u, v = ((t * ex - q[0]) * L.u[0] + (t * ez - q[2]) * L.u[2]) / EN, -(t * ey - q[1]) / BOY
                    ic = (u >= 0) & (u < 1) & (v >= 0) & (v < 1)
                    if not ic.any():
                        continue
                    g = mip(L.doku, np.median(t[ic]) / 190 / ORNEK / 0.00025)
                    h, w = g.shape
                    deger = cv2.remap(g, np.nan_to_num(u * w - 0.5).astype(np.float32), np.nan_to_num(v * h - 0.5).astype(np.float32),
                                      cv2.INTER_LINEAR, borderMode=cv2.BORDER_REPLICATE)
                    b = np.s_[y0:y1, x0:x1]
                    buyuk = np.repeat(np.repeat(renk[b], ORNEK, 0), ORNEK, 1)
                    renk[b] = cv2.resize(np.where(ic, deger, buyuk).astype(np.float32), (x1 - x0, y1 - y0), interpolation=cv2.INTER_AREA)
        g = np.where(np.isnan(wx), 0.0, SIYAH + (BEYAZ - SIYAH) * renk).astype(np.float32)
        g = cv2.GaussianBlur(g, (0, 0), BULANIK)
        g = np.clip(g + rng.normal(0, GURULTU, g.shape), 0, 255).astype(np.uint8)
        return cv2.imdecode(cv2.imencode('.jpg', g, [cv2.IMWRITE_JPEG_QUALITY, 80])[1], 0)


# ------------------------------------------------------------------ motor
_is = {}


def kur(dll):
    cv2.setNumThreads(1)
    from calistir import Ham, Isaret, Poz
    os.add_dll_directory(os.path.abspath(dll))
    _is.update(L=C.CDLL(os.path.join(os.path.abspath(dll), 'araki_konum.dll')), Poz=Poz, Ham=Ham, Isaret=Isaret, ciz=Cizici(), doku=dokular())


def okut(g, duruyor=0):
    p, h = _is['Poz'](), _is['Ham']()
    g = np.ascontiguousarray(g)
    _is['L'].araki_adim(g.ctypes.data_as(C.c_void_p), 1280, 720, 1280, duruyor, C.byref(p))
    _is['L'].araki_ham_oku(C.byref(h))
    return p, h


def oran_isi(a):
    """Robotun çevresine aynı uzaklık ve açıda altı levha: kaçı doğru okundu?"""
    tur, uzak, aci, tohum = a
    rng = np.random.default_rng(tohum)
    ciz, doku = _is['ciz'], _is['doku']
    bas = rng.uniform(0, 90)
    lev = []
    n = 4 if tur.startswith('ayak') else 6                            # motorun ham çıktısı en çok 8 işaret verir
    for i in range(n):
        no, yon = i + 1, math.radians(bas + 360 / n * i + rng.uniform(-4, 4))
        x, z = uzak * math.sin(yon), uzak * math.cos(yon)
        bakis = math.degrees(yon) + 180 + aci * (1 if rng.random() < .5 else -1)      # duvarın baktığı yön
        if tur.startswith('ayak'):
            lev.append(ayak(doku['sol', no], doku['sag', no], x, z, bakis, float(tur[4:] or YARI)))
        else:
            lev.append([duvar_levhasi(doku[tur, no], x, z, bakis)])
    g = ciz.kare((0, 0, rng.uniform(-3, 3)), [l for t in lev for l in t], None, rng)
    _, h = okut(g)
    okunan = set(h.id[:h.n])
    return tur, uzak, aci, [bool({no, 10 + no, 30 + no} & okunan) for no in range(1, n + 1)]


def oran(dll):
    uzak, aci = (1.0, 1.5, 2.0, 2.4, 2.8, 3.2, 3.6), (0, 15, 30, 45, 60, 70, 80)
    turler = [('bos', 'Boş A4 + işaret (şimdiki)'), ('levha', 'Tasarımlı düz levha')] + [('ayak' + y, f'İki yüzlü ayak, yüzler {y}° dönük') for y in ('30', '37.5', '45')]
    isler = [(t, u, a, hash((u, a, k)) % 2 ** 31) for t, _ in turler for u in uzak for a in aci for k in range(12)]
    say = {}
    with ProcessPoolExecutor(6, initializer=kur, initargs=(dll,)) as ex:
        for t, u, a, r in ex.map(oran_isi, isler, chunksize=4):
            say.setdefault((t, u, a), []).extend(r)
    for t, ad in turler:
        print(f'\n{ad}: okunma yüzdesi (satır uzaklık m, sütun duvara göre bakış açısı)')
        print('        ' + ''.join(f'{a:6d}°' for a in aci))
        for u in uzak:
            print(f'  {u:.1f} m ' + ''.join(f'{100 * np.mean(say[t, u, a]):6.0f} ' for a in aci))
        print(f'  0-70° ve 1-3,2 m ortalaması: %{100 * np.mean([np.mean(say[t, u, a]) for u in uzak if u < 3.5 for a in aci if a < 75]):.0f}')


# ------------------------------------------------------------------ baştan sona tur
def tur_isi(tur):
    """4,6 x 5,4 m oda, Kapı ve üç kule. Robot odayı dolaşır, motorun bulduğu poz ve harita gerçekle karşılaştırılır."""
    rng = np.random.default_rng(5)
    ciz, doku = _is['ciz'], _is['doku']
    oda = (-2.3, 2.3, -0.02, 5.4)
    yer = {1: (-2.28, 2.1, 90.0), 2: (2.28, 2.9, 270.0), 3: (0.3, 5.38, 180.0)}
    lev = [duvar_levhasi(doku['levha', 0], 0, 0, 0, 0.17)]
    for no, (x, z, a) in yer.items():
        if tur == 'ayak':
            r = math.radians(a)                                       # sırt duvardan 14 cm önde
            lev += ayak(doku['sol', no], doku['sag', no], x + 0.14 * math.sin(r), z + 0.14 * math.cos(r), a)
        else:
            lev.append(duvar_levhasi(doku['levha', no], x, z, a))
    # Yol: duvar boylarından geçen kapalı eğri (yandan bakış bol olsun)
    nokta = np.array([(0, 0.65), (0, 1.6), (-1.3, 1.5), (-1.75, 3.2), (-1.2, 4.6), (0.4, 4.5), (1.6, 4.4), (1.8, 2.9), (1.4, 1.3), (0.2, 1.2), (0, 2.6)])
    from scipy.interpolate import CubicSpline
    t = np.r_[0, np.cumsum(np.hypot(*np.diff(nokta, axis=0).T))]
    cs = CubicSpline(t, nokta)
    adim = 0.35 / 15                                                  # 0,35 m/sn, 15 kare/sn
    yol = cs(np.arange(0, t[-1], adim))
    yon = np.degrees(np.unwrap(np.arctan2(*np.gradient(yol, axis=0).T)))
    L = _is['L']
    L.araki_sifirla()
    hata, gorunen, kayit = [], [], []
    for k in range(-15, len(yol)):
        i = max(k, 0)
        p, h = okut(ciz.kare((yol[i][0], yol[i][1], yon[i]), lev, oda, rng), int(k <= 0))
        gorunen.append(h.n)
        if p.inited:
            hata.append((p.x, p.z, p.yaw, yol[i][0], yol[i][1], yon[i], p.guven))
        kayit.append(sorted(h.id[:h.n]))
    a = (_is['Isaret'] * 20)()
    n = L.araki_harita_oku(a, 20)
    return tur, np.array(hata), np.array(gorunen), [(q.id, q.x, q.z, math.degrees(q.aci), q.gozlem) for q in a[:n]], yer


def tur_olc(dll):
    with ProcessPoolExecutor(2, initializer=kur, initargs=(dll,)) as ex:
        for tur, h, g, harita, yer in ex.map(tur_isi, ('levha', 'ayak')):
            print(f"\n{'İki yüzlü ayaklar' if tur == 'ayak' else 'Duvarda düz levhalar'}: {len(g)} kare")
            # Dünya Kapı levhasından kurulur. Kapı'nın yönündeki ufak ölçüm farkı bütün haritayı birlikte döndürür, oyunu etkilemez: önce o dönme çıkarılır
            P, G = h[:, :2], h[:, 3:5]
            mp, mg = P.mean(0), G.mean(0)
            A, B = P - mp, G - mg
            don_ = math.atan2((A[:, 0] * B[:, 1] - A[:, 1] * B[:, 0]).sum(), (A * B).sum())
            c, s = math.cos(don_), math.sin(don_)
            R = np.array([[c, -s], [s, c]])
            olcek = (A @ R.T * B).sum() / (A ** 2).sum()

            def hizala(x, z):
                return R @ (np.array([x, z]) - mp) + mg
            fark = np.linalg.norm(A @ R.T + mg - G, axis=1)
            yf = np.abs((h[:, 2] - h[:, 5] - math.degrees(don_) + 180) % 360 - 180)
            print(f'  haritanın bütün olarak dönüklüğü {math.degrees(don_):.1f}°, ölçek {olcek:.3f}')
            print(f'  konum hatası  orta {np.median(fark) * 100:.1f} cm, %95 {np.percentile(fark, 95) * 100:.1f} cm, en çok {fark.max() * 100:.1f} cm')
            print(f'  yön hatası    orta {np.median(yf):.2f}°, %95 {np.percentile(yf, 95):.2f}°')
            print(f'  hiç işaret görülmeyen kare %{100 * np.mean(g == 0):.0f}, tek görülen %{100 * np.mean(g == 1):.0f}, güven ortalaması {h[:, 6].mean():.2f}')
            aci_ek = -math.degrees(don_)
            kule = {}
            for i, x, z, aci, gozlem in harita:
                if i < 8:
                    if i in yer:
                        fx, fz = hizala(x, z) - np.array(yer[i][:2])
                        print(f'  levha {i}: yer hatası {100 * math.hypot(fx, fz):.1f} cm, yön hatası {abs((aci + aci_ek - yer[i][2] + 180) % 360 - 180):.1f}°, {gozlem} kare')
                    continue
                # Oyunun yaptığı: yüzden kuleye geçiş (ArucoKonumlayici.KuleleriTopla)
                no, yan = i % 10, 1 if i < 20 else -1
                yon = math.radians(aci - yan * YARI)
                kay = EN / 2 * math.cos(math.radians(YARI))
                kule.setdefault(no, []).append((x - yan * math.cos(yon) * kay, z + yan * math.sin(yon) * kay, math.degrees(yon), gozlem, 'sol' if yan > 0 else 'sağ'))
            for no, yuzler in sorted(kule.items()):
                r = math.radians(yer[no][2])
                geri = 0.14 - EN / 2 * math.sin(math.radians(YARI))   # iki işaretin ortası duvardan bu kadar önde
                gercek = np.array([yer[no][0] + geri * math.sin(r), yer[no][1] + geri * math.cos(r)])
                for x, z, yon, gozlem, ad in yuzler:
                    print(f'  ayak {no} yalnız {ad} yüzden: kulenin yer hatası {100 * np.linalg.norm(hizala(x, z) - gercek):.1f} cm, yön hatası {abs((yon + aci_ek - yer[no][2] + 180) % 360 - 180):.1f}°, {gozlem} kare')
                if len(yuzler) == 2:
                    a, b = yuzler
                    print(f'         iki yüzün kuleyi gösterdiği yerler arasında {100 * math.hypot(a[0] - b[0], a[1] - b[1]):.1f} cm')


def olcek(dll):
    kur(dll)
    for tur, ad in (('bos', 'Boş A4 + işaret'), ('levha', 'Tasarımlı levha')):
        for u in (0.8, 1.2, 1.6, 2.0, 2.4, 2.8):
            oranlar = []
            for aci in (0, 30, 45):
                for k in range(5):
                    rng = np.random.default_rng(k * 7 + aci)
                    bas, lev = rng.uniform(0, 60), []
                    for i in range(6):
                        yon = math.radians(bas + 60 * i)
                        lev.append(duvar_levhasi(_is['doku'][tur, i + 1], u * math.sin(yon), u * math.cos(yon), math.degrees(yon) + 180 + aci))
                    _, h = okut(_is['ciz'].kare((0, 0, 0), lev, None, rng))
                    oranlar += [math.hypot(h.tx[i], h.tz[i]) / u for i in range(h.n)]
            o = np.array(oranlar)
            print(f'{ad}  {u:.1f} m: okunan / gerçek {o.mean():.3f}, dağılım {o.std():.3f}, {len(o)} okuma')


if __name__ == '__main__':
    is_ = sys.argv[1] if len(sys.argv) > 1 else 'oran'
    klasor = sys.argv[2] if len(sys.argv) > 2 else os.path.join(KOK, 'unity', 'Assets', 'Plugins', 'x86_64')
    {'tur': tur_olc, 'olcek': olcek}.get(is_, oran)(klasor)
