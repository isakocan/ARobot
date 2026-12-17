"""Pist çıkarma ve sürüş yardımının masaüstü sınaması (robot ve Unity gerekmez). docs/hizli-oyun/2-pist-surus-hayalet.md
   bu dosyadaki kuralların ve sayıların aynısını ister.   python tools/hizli_oyun/pist_dene.py çıktı.png
   Robot benzetimi: poz 15 Hz, 160 ms eski, 1,5 cm / 0,8° gürültülü; komut 100 ms gecikmeli, 320 ms rampalı."""
import math, sys
import numpy as np, cv2
rng = np.random.default_rng(7)
ADIM, SAPMA, RMIN, KAPANMA, EN_KISA, SON_GAUSS = .05, .10, .45, .45, 5.0, 3.0

def ornekle(p, ar, kapali=False):
    q = np.vstack([p, p[:1]]) if kapali else p
    d = np.r_[0, np.cumsum(np.hypot(*np.diff(q, axis=0).T))]; n = max(8, int(round(d[-1] / ar)))
    s = np.linspace(0, d[-1], n, endpoint=not kapali); return np.c_[np.interp(s, d, q[:, 0]), np.interp(s, d, q[:, 1])]
def yaricap(p, k=3):
    a, c = np.roll(p, k, 0), np.roll(p, -k, 0); A, B, C = np.hypot(*(p - a).T), np.hypot(*(c - p).T), np.hypot(*(c - a).T)
    S = abs((p[:, 0] - a[:, 0]) * (c[:, 1] - a[:, 1]) - (p[:, 1] - a[:, 1]) * (c[:, 0] - a[:, 0])) / 2; return A * B * C / np.maximum(4 * S, 1e-6)
def kesisim(p):
    n = len(p); a, b = p, np.roll(p, -1, 0); cr = lambda u, v: u[0] * v[1] - u[1] * v[0]
    for i in range(n):
        for j in range(i + 2, n):
            if i == 0 and j == n - 1: continue
            if cr(b[i] - a[i], a[j] - a[i]) * cr(b[i] - a[i], b[j] - a[i]) < 0 and cr(b[j] - a[j], a[i] - a[j]) * cr(b[j] - a[j], b[i] - a[j]) < 0: return i, j
    return None

def pist_cikar(poz):
    """poz: (x, z) dizisi. 1) 5 cm'den az oynayan noktaları at 2) kapanınca kes 3) küçük ilmekleri sil 4) yumuşat."""
    t = [poz[0]]
    for q in poz[1:]:
        if np.hypot(*(q - t[-1])) >= ADIM: t.append(q)
    t = np.array(t); yol = 0; bit = None
    for i in range(1, len(t)):
        yol += np.hypot(*(t[i] - t[i - 1])); m = np.hypot(*(t[i] - t[0]))
        if yol >= EN_KISA and m <= KAPANMA:
            if bit is None or m < bit[1]: bit = (i, m)
        elif bit: break
    if not bit: return None, 'tur kapanmadı'
    ham = ornekle(t[:bit[0] + 1], ADIM, True)
    while (k := kesisim(ham)):                                   # ilmek: iki parçadan uzun olan kalır
        i, j = k; ham = ham[i + 1:j + 1] if j - i > len(ham) / 2 else np.vstack([ham[:i + 1], ham[j + 1:]])
    ham = ornekle(ham, ADIM, True); p = ham.copy()
    for tur in range(600):
        r = yaricap(p); w = np.clip((RMIN * 1.6 - r) / (RMIN * 1.6), .05, 1)[:, None] * .5
        w = (np.roll(w, 1, 0) + w + np.roll(w, -1, 0)) / 3
        p = p * (1 - w) + w * (np.roll(p, 1, 0) + np.roll(p, -1, 0)) / 2
        D = np.hypot(p[:, None, 0] - ham[None, :, 0], p[:, None, 1] - ham[None, :, 1]); j = D.argmin(1); m = D[np.arange(len(p)), j]; f = m > SAPMA
        p[f] = ham[j[f]] + (p[f] - ham[j[f]]) * (SAPMA / m[f])[:, None]
    g = np.exp(-.5 * (np.arange(-9, 10) / SON_GAUSS) ** 2); g /= g.sum(); p = sum(np.roll(p, k, 0) * g[k + 9] for k in range(-9, 10))   # gürültü kıvrımını alır
    p = ornekle(p, ADIM, True); D = np.hypot(p[:, None, 0] - ham[None, :, 0], p[:, None, 1] - ham[None, :, 1]).min(1)
    return p, 'en dar %.2f m, sapma en cok %.0f cm' % (yaricap(p, 4).min(), D.max() * 100)

def ciz_turu(kose, dur=True):
    """İnsan gibi çizme: köşeden köşeye düz git, köşede ya yerinde dön ya da 25 cm yarıçapla yuvarla, salınım ve gürültü ekle."""
    k = np.array(kose + [kose[0]], float); y = []
    for a, b in zip(k[:-1], k[1:]):
        n = int(np.hypot(*(b - a)) / .02); u = np.linspace(0, 1, n)[:, None]; y.append(a + (b - a) * u)
        if dur: y.append(np.repeat(b[None], 12, 0))
    y = np.vstack(y); n = len(y); sal = np.c_[np.sin(np.arange(n) / 31), np.cos(np.arange(n) / 43)] * .03
    if not dur: y = np.c_[np.convolve(np.r_[y[-12:, 0], y[:, 0], y[:12, 0]], np.ones(25) / 25, 'valid'), np.convolve(np.r_[y[-12:, 1], y[:, 1], y[:12, 1]], np.ones(25) / 25, 'valid')]; sal = sal[:len(y)]
    return y + sal[:len(y)] + rng.normal(0, .015, y.shape)

# dönüş hızı = k * (|sol - sağ| - eşik). 'kotu' 15 Ara kayıtlarındaki iki ölçüme oturur, 'iyi' kaymasız ideal robot
KIP = {'iyi': (2.08, 0.0), 'orta': (3.5, .22), 'kotu': (8.3, .42)}
class Robot:
    """teker hızı = ölçülen PWM eğrisi. Dönüş iki varsayımla sınanır: 'iyi' (ideal iz genişliği) ve 'kotu' (geniş sürtünme eşiği)."""
    def __init__(s, kip, x, z, yaw): s.kip, s.x, s.z, s.yaw, s.l, s.r, s.k, s.w, s.gecmis = kip, x, z, yaw, 0, 0, [], 0, [(0, x, z, yaw)]
    def don(s, d): k, e = KIP[s.kip]; return math.copysign(k * max(0, abs(d) - e), d)
    def adim(s, l, r, dt, t):
        s.k.append((t, l, r)); hl, hr = next(((a, b) for (q, a, b) in reversed(s.k) if q <= t - .10), (0, 0)); m = .44 / .32 * dt
        s.l += np.clip(hl - s.l, -m, m); s.r += np.clip(hr - s.r, -m, m); s.w += (s.don(s.l - s.r) - s.w) * dt / .08
        v = (s.l + s.r) / 2; s.yaw += s.w * dt; s.x += v * math.sin(s.yaw) * dt; s.z += v * math.cos(s.yaw) * dt; s.gecmis.append((t, s.x, s.z, s.yaw))
    def poz(s, t):
        g = next((q for q in reversed(s.gecmis) if q[0] <= t - .16), s.gecmis[0]); return g[1] + rng.normal(0, .015), g[2] + rng.normal(0, .015), g[3] + math.radians(rng.normal(0, .8))

def yaris(p, kip, hiz=.33, tur=3, tablo=None, serit=lambda t: 0.0):
    """Sürüş yardımı: ileri bakış noktası + viraj hızı. Dönüş isteği kalibrasyon tablosunun tersiyle tekere çevrilir."""
    n = len(p); tan = np.roll(p, -2, 0) - np.roll(p, 2, 0); tan /= np.hypot(*tan.T)[:, None]; nor = np.c_[tan[:, 1], -tan[:, 0]]; R = yaricap(p, 4)
    ro = Robot(kip, *p[0], math.atan2(*tan[0])); dt = 1 / 60; t = 0; s = 0; toplam = 0; l = r = 0; iz = []; sapma = []; turlar = []; son = 0; pp = None
    while toplam < tur * n and t < 400:
        if int(t * 15) != int((t - dt) * 15) or pp is None:
            x, z, yaw = pp = ro.poz(t); pen = [(s + k) % n for k in range(-4, 13)]; e = [np.hypot(p[k, 0] - x, p[k, 1] - z) for k in pen]; yeni = pen[int(np.argmin(e))]
            toplam += (yeni - s + n // 2) % n - n // 2; s = yeni; d = float((np.array([x, z]) - p[s]) @ nor[s]); sapma.append(d - serit(t))
            if toplam >= (len(turlar) + 1) * n: turlar.append(t - son); son = t
            ileri = .22 + .35 * hiz; h = (s + int(ileri / ADIM)) % n; hd = p[h] + nor[h] * serit(t)
            a = (math.atan2(hd[0] - x, hd[1] - z) - yaw + math.pi) % (2 * math.pi) - math.pi
            rv = min(R[(s + k) % n] for k in range(0, 10)); v = min(hiz, max(.14, hiz * min(1, rv / .50)));
            if abs(a) > math.radians(55): v = 0.0
            w = np.clip(2 * max(v, .16) * math.sin(a) / ileri, -1.3, 1.3) if v > 0 else math.copysign(1.1, a)
            k, es = KIP[tablo or kip]; D = math.copysign(abs(w) / k + es * min(1, abs(w) / .25), w)   # tablo tersi, eşik küçük istekte yumuşak
            l, r = v + D / 2, v - D / 2; f = max(0, max(l, r) - .44); l -= f; r -= f
        ro.adim(l, r, dt, t); t += dt; iz.append((ro.x, ro.z))
    return np.array(iz), turlar, np.array(sapma)

if __name__ == '__main__':
    if '--yanlis-tablo' in sys.argv:                              # kalibrasyon yapılmazsa ne olur
        p, _ = pist_cikar(ciz_turu([(0, 0), (0, 1.8), (2.4, 1.8), (2.4, 0)], False))
        for g in KIP:
            for b in KIP: iz, tl, e = yaris(p, g, tablo=b, tur=2); print(f"gercek {g:4s} tablo {b:4s} tur {[round(q) for q in tl]} sn  serit hatasi ort {abs(e).mean()*100:.0f} p95 {np.percentile(abs(e), 95)*100:.0f} cm")
        sys.exit()
    sekil = {'dikdortgen 2,4x1,8': [(0, 0), (0, 1.8), (2.4, 1.8), (2.4, 0)], 'L odasi': [(0, 0), (0, 2.6), (1.1, 2.6), (1.1, 1.3), (2.7, 1.3), (2.7, 0)],
             'dar koridor 3,4x0,9': [(0, 0), (0, 3.4), (.9, 3.4), (.9, 0)], 'fasulye': [(0, 0), (-.2, 1.4), (.7, 2.4), (1.8, 2.1), (1.5, 1.2), (2.2, .2), (1.1, -.5)]}
    sat = []
    for ad, kose in sekil.items():
        for dur in (True, False):
            p, not_ = pist_cikar(ciz_turu(kose, dur))
            if p is None: print(ad, 'OLMADI', not_); continue
            u = len(p) * ADIM; kart = np.full((430, 430, 3), 248, np.uint8); c = (p.max(0) + p.min(0)) / 2; P = lambda q: ((q - c) * [95, -95] + 215).astype(np.int32)
            cv2.polylines(kart, [P(p)], True, (200, 110, 50), 55, cv2.LINE_AA); cv2.polylines(kart, [P(p)], True, (255, 255, 255), 2, cv2.LINE_AA)
            for kip, renk in (('iyi', (0, 170, 0)), ('kotu', (40, 40, 230))):
                iz, tl, e = yaris(p, kip, serit=lambda t: .14 * math.sin(t * .5)); cv2.polylines(kart, [P(iz)], False, renk, 1, cv2.LINE_AA)
                print(f"{ad:20s} {'durarak' if dur else 'akici  '} pist {u:4.1f} m {not_}  {kip:4s} tur {[round(q, 1) for q in tl]} sn  serit hatasi ort {abs(e).mean()*100:.0f} cm p95 {np.percentile(abs(e), 95)*100:.0f} cm")
            cv2.putText(kart, f'{ad} {u:.1f} m', (8, 20), 0, .5, (0, 0, 0), 1, cv2.LINE_AA); sat.append(kart)
    cv2.imwrite(sys.argv[1], np.vstack([np.hstack(sat[i:i + 4]) for i in range(0, len(sat), 4)]))
