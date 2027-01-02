"""Bitirme videosunu kurar: 1920x1080, 30 fps, İngilizce seslendirme ve altyazı. Bütün görüntüler 19 Aralık turunun tek kaydındandır.
  python tools/bitirme_videosu/film.py <ara> <ses klasörü> <çıktı.mp4> [sahne ...]        sahne verilirse yalnız onlar yeniden çizilir
  python tools/bitirme_videosu/film.py <ara> <ses klasörü> onizle <sahne> <sn> [sn ...]   seçilen anları ara/on_<sahne>.jpg olarak yazar"""
import subprocess, wave
from multiprocessing import Process
from kurgu import *
from birlestir import *
from odometri import *
import metin
from cekimler import kayma, yumusak as yum
SESK = sys.argv[2] if len(sys.argv) > 2 else '.'
YAN = {'yaris3': 11.6}                                  # sahne içinde yeri elle verilen cümleler (yana bakış anı)
SON = dict(acilis=1.9, sorun=.5, cozum=.6, cevre=1.9, isaret=.9, odo=.9, derin=.8, yaris=1., sonuc=1.0, kapanis=2.8); SABIT = dict(baslik=3.8, yaris=24.4)
SIRA = ['acilis', 'baslik', 'sorun', 'cozum', 'cevre', 'isaret', 'odo', 'derin', 'yaris', 'sonuc', 'kapanis']
def zaman():
    "her sahnenin süresi ve cümlelerin sahne içindeki [başlangıç, bitiş] anları, seslerin gerçek uzunluğundan"
    Z = {}
    for s in SIRA:
        t = 0.; C = {}
        for ad, sah, m, bos in metin.METIN:
            if sah != s: continue
            with wave.open(f'{SESK}/parca/{ad}.wav') as w: u = w.getnframes() / w.getframerate()
            b = YAN.get(ad, t + bos); C[ad] = (b, b + u, m); t = b + u
        Z[s] = (SABIT.get(s, round((t + SON.get(s, .5)) * FPS) / FPS), C)
    return Z
def pil(a): return Image.fromarray(cv2.cvtColor(a, cv2.COLOR_BGR2RGB))
def np_(t): return (t.clamp(0, 1)[0].permute(1, 2, 0) * 255 + .5).byte().cpu().numpy()
def kutu(im, r, ren=(10, 11, 13), a=.72, k=14):
    "yarı saydam koyu zemin"
    x0, y0, x1, y1 = [int(v) for v in r]; p = im.crop((x0, y0, x1, y1)); m = Image.new('L', p.size, 0); ImageDraw.Draw(m).rounded_rectangle((0, 0, p.width - 1, p.height - 1), k, fill=int(255 * a)); im.paste(Image.new('RGB', p.size, ren), (x0, y0), m)
def etiket(im, m, x=60, y=48):
    d = ImageDraw.Draw(im); w = d.textlength(m, font=font(42)); kutu(im, (x, y, x + w + 44, y + 66), a=.78, k=10); yaz(ImageDraw.Draw(im), (x + 22, y + 33), m, 42, BEYAZ, 'SemiBold', 'lm')
def bol(d, m, b, en):
    "cümleyi en çok iki dengeli satıra böler"
    if d.textlength(m, font=font(b)) <= en: return [m]
    k = m.split(); return list(min(((' '.join(k[:i]), ' '.join(k[i:])) for i in range(1, len(k))), key=lambda s: max(d.textlength(x, font=font(b)) for x in s)))
def altyazi_koy(im, C, t, en=1240):
    for b, s, m in C.values():
        P = [p.strip() for p in m.split('|')]; u = np.array([len(p) + 6 for p in P], float); k = np.concatenate([[0], np.cumsum(u) / u.sum()]) * (s - b) + b      # uzun cümle parça parça görünür
        for j, p in enumerate(P):
            if k[j] <= t < k[j + 1] + (.25 if j == len(P) - 1 else 0):
                d = ImageDraw.Draw(im); L = bol(d, p, 44, en); w = max(d.textlength(x, font=font(44)) for x in L); y0 = 1052 - 54 * len(L) - 20; kutu(im, (W / 2 - w / 2 - 28, y0, W / 2 + w / 2 + 28, 1056)); d = ImageDraw.Draw(im)
                for q, x in enumerate(L): yaz(d, (W / 2, y0 + 12 + 54 * q + 25), x, 44, BEYAZ, 'SemiBold', 'mm')
                return
class Gor:
    "Düz kamera görüntüsü ve panorama, yumuşatılmış bakışla"
    def __init__(s, t0, sure): s.A = Arka(ARA, t0, t0 + sure + .2)
    def duz(s, t, ek=0., egim=2., fov=86., w=W, h=H): x, z, _, b = s.A.goz(t); return s.A.cek(t, x, z, b + ek, egim, fov, w=w, h=h)
    def no(s, t): return max(0, int(np.searchsorted(s.A.T, t + 1e-3)) - 1)
    def poz(s, i): return [float(np.interp(s.A.T[i], s.A.k[:, 0], s.A.k[:, j])) for j in (1, 2, 3)]
    def pano(s, t, w, h, ust, alt, ek=0.):
        i = s.no(t); b = s.A.goz(t)[3]; c = serit(s.A.kare(i), b + ek - s.poz(i)[2], w, h, ust, alt); return c + .3 * (c - bulanik(c, 1.6))
def logo_koy(im, x, y, b):
    l = Image.open(LOGO).convert('RGB').resize((b, b), Image.LANCZOS); m = Image.new('L', (b * 4, b * 4), 0); ImageDraw.Draw(m).ellipse((6, 6, b * 4 - 7, b * 4 - 7), fill=255); im.paste(l, (x, y), m.resize((b, b), Image.LANCZOS))

def s_acilis(sure, C):
    t0 = 83.5; g = Birlestir(ARA, t0, t0 + sure + .1); kalk = 87.7
    def f(i, t): tt = t0 + t; n = g.no(tt); return pil(g.kare(n, ar=float(yum((tt - kalk) / .25)) if tt > kalk else 0, hud=0))
    return f
def pano_kart(t0, sure, yazi, y0=596, h=344):
    g = Gor(t0, sure)
    def f(i, t): im = tuval(); im.paste(pil(np_(g.pano(t0 + t, W, h, 36, -28.5, ek=t * 5))), (0, y0)); yazi(im, t); return im
    return f
def s_baslik(sure, C):
    def y(im, t):
        logo_koy(im, 120, 96, 118); d = ImageDraw.Draw(im); yaz(d, (264, 112), 'Yıldız Technical University', 42); yaz(d, (264, 162), 'Department of Computer Engineering', 36, GRI, 'Medium')
        yaz(d, (114, 268), 'Augmented Reality-Supported', 128); yaz(d, (114, 400), 'Mobile Robot Game', 128, VURGU)
    return pano_kart(70., sure, y)
def s_kapanis(sure, C):
    def y(im, t):
        d = ImageDraw.Draw(im); yaz(d, (114, 84), 'One camera, a few printed markers,', 92); yaz(d, (114, 184), 'and a room becomes a place to play.', 92, VURGU)
        for x, a, b in ((120, 'Bilal Efe Uysal', 'Student'), (560, 'İsa Koçan', 'Student'), (900, 'Asst. Prof. Dr. Furkan Çakmak', 'Advisor')): yaz(d, (x, 352), a, 50); yaz(d, (x, 412), b, 36, GRI, 'Medium')
        logo_koy(im, 1640, 340, 118)
    return pano_kart(140., sure, y, 540, 380)
def s_sorun(sure, C):
    t0 = 128.; b2 = C['sorun2'][0] - .2; g = Gor(t0, b2 + .1); q = Birlestir(ARA, 92.8, 92.8 + sure - b2 + .1); PW = 700; n = PW / 720 * 1.25
    def kus(t):
        i = g.no(t); v, u = torch.meshgrid(torch.arange(H, device=D) + .5, torch.arange(PW, device=D) + .5, indexing='ij'); o = 1.3 / PW; x, z = (u - PW / 2) * o, -(v - H * .56) * o
        c = ornek(g.A.kare(i), torch.stack([x, torch.full_like(x, -YUK), z], -1)); return np_(c + .3 * (c - bulanik(c, 1.6)))
    def f(i, t):
        if t < b2:
            im = tuval(); im.paste(pil(g.duz(t0 + t, fov=68, w=W - PW - 8)), (0, 0)); im.paste(pil(kus(t0 + t)), (W - PW, 0)); etiket(im, 'What the robot sees'); etiket(im, 'The robot, from above', W - PW + 40); return im
        k = q.no(92.8 + t - b2); a = q.koy(q.arka(k), (cv2.imread(f'{ARA}/kayma/ar/{k:05d}.png', -1), 1.)); im = pil(a); e = float(kayma(q.p['t'][k])[0]) * 100; etiket(im, f'Simulated position error: {e:.0f} cm'); return im
    return f
def ok2(d, a, b, t, renk=BEYAZ):
    "yönlü ok, üzerinde akan noktalar"
    ok(d, a, b, (120, 122, 130)); s = 1 if b[0] > a[0] else -1; L = abs(b[0] - a[0]) - 30
    for k in range(3): x = a[0] + s * (((t * .55 + k / 3) % 1) * L); d.ellipse((x - 9, a[1] - 9, x + 9, a[1] + 9), fill=renk)
def s_cozum(sure, C):
    t0 = 44.9; b = C['cozum2'][0]; q = Birlestir(ARA, t0, t0 + sure + .1); g = q.A; mm = [isaret_resmi(n, 150) for n in (0, 1, 2)]; ma = Image.new('L', (400, 560), 0); ImageDraw.Draw(ma).rounded_rectangle((0, 0, 399, 559), 22, fill=255); mt = Image.new('L', (780, 439), 0); ImageDraw.Draw(mt).rounded_rectangle((0, 0, 779, 438), 20, fill=255); gr = Gor(t0, sure)
    def kus(t):
        i = gr.no(t); v, u = torch.meshgrid(torch.arange(560, device=D) + .5, torch.arange(400, device=D) + .5, indexing='ij'); o = .78 / 400; x, z = (u - 200) * o, -(v - 315) * o; c = ornek(gr.A.kare(i), torch.stack([x, torch.full_like(x, -YUK), z], -1)); return np_(c + .3 * (c - bulanik(c, 1.6)))
    KOY = tuple(ZEMIN)
    def f(i, t):
        im = tuval(); etiket(im, 'How it works'); kay = int(585 * (1 - float(yum((t - b + .7) / .9)))); a0, a1, a2, a3 = [float(yum((t - x) / .5)) for x in (.1, b + .1, b + .3, b + 8.0)]; q0 = float(yum((t - .3 - 2.6) / .5)) if kay else 1.
        for k, m in enumerate(mm):                     # işaretler söylendiği anda belirir
            y = 226 + k * 192; c = Image.new('RGB', (174, 174), (250, 250, 248)); c.paste(m, (12, 12)); im.paste(Image.blend(Image.new('RGB', c.size, KOY), c, q0), (96 + kay, y))
        im.paste(pil(kus(t0 + t)), (390 + kay, 226), ma); d = ImageDraw.Draw(im); yaz(d, (183 + kay, 836), 'Printed markers', 42, tuple(int(ZEMIN[c] + (BEYAZ[c] - ZEMIN[c]) * q0) for c in range(3)), 'SemiBold', 'mm'); yaz(d, (590 + kay, 836), 'Robot with 360° camera', 42, BEYAZ, 'SemiBold', 'mm')
        if a1 > 0: ok2(d, (826, 330), (1036, 330), t); yaz(d, (931, 286), '360° video', 38, BEYAZ, 'SemiBold', 'mm')
        if a3 > 0: ok2(d, (1036, 560), (826, 560), t, VURGU); yaz(d, (931, 516), 'Driving', 38, BEYAZ, 'SemiBold', 'mm'); yaz(d, (931, 602), 'commands', 38, BEYAZ, 'SemiBold', 'mm')
        if a2 > 0:
            d.rounded_rectangle((1064, 210, 1064 + 812, 210 + 471), 34, fill=(58, 60, 68)); k = q.no(t0 + t); g_ = float(yum((t - b - 6.3) / .6)); im.paste(pil(cv2.resize(q.kare(k, ar=g_, hud=g_), (780, 439), interpolation=cv2.INTER_AREA)), (1080, 226), mt); d = ImageDraw.Draw(im)
            for j, (m, bb) in enumerate((('Find position', 4.6), ('Estimate depth', 5.5), ('Draw the game', 6.4))):
                g_ = float(yum((t - b - bb) / .35)); x = 1064 + j * 274
                if g_ > 0: d.rounded_rectangle((x, 712, x + 264, 780), 12, fill=tuple(int(ZEMIN[c] + (KOYU[c] - ZEMIN[c]) * g_) for c in range(3))); yaz(d, (x + 132, 746), m, 36, tuple(int(ZEMIN[c] + (BEYAZ[c] - ZEMIN[c]) * g_) for c in range(3)), 'SemiBold', 'mm')
            yaz(d, (1470, 836), 'App on a phone or computer', 42, BEYAZ, 'SemiBold', 'mm')
        for r, a in (((800, 240, 1062, 420), a1), ((1062, 200, 1900, 910), a2), ((800, 470, 1062, 640), a3)):      # yeni gelen bölüm yumuşak belirir
            if 0 < a < 1 and not kay: p = im.crop(r); im.paste(Image.blend(Image.new('RGB', p.size, ZEMIN), p, a), r[:2])
        return im
    return f
def s_cevre(sure, C):
    t0 = 119.; b = C['cevre2'][0] - .15; g = Gor(t0, sure)
    def f(i, t):
        if t < b: im = tuval(); a = g.A.R[g.no(t0 + t)][1][:632]; im.paste(pil(cv2.resize(a, (1920, 948), interpolation=cv2.INTER_CUBIC)), (0, 66)); etiket(im, 'Raw camera frame'); return im
        ek = 150 * float(yum((t - b - .7) / (sure - b - 1.1))); im = pil(g.duz(t0 + t, ek=ek, egim=-1., fov=80)); pw, ph, x0, y0 = 1560, 260, 180, 140; p = np_(g.pano(t0 + t, pw, ph, 32, -28, ek=60)); im.paste(pil(p), (x0, y0)); d = ImageDraw.Draw(im); d.rectangle((x0 - 3, y0 - 3, x0 + pw + 2, y0 + ph + 2), outline=BEYAZ, width=3)
        xm = x0 + pw / 2 + (ek - 60) / 360 * pw; d.rectangle((xm - 40 / 360 * pw, y0 + 8, xm + 40 / 360 * pw, y0 + ph - 9), outline=VURGU, width=6); etiket(im, 'Unwrapped 360° view', 180, 48); return im
    return f
def eksi(x, n=2): return f'{x:.{n}f}'.replace('-', '−')
class Plan:
    "üstten harita: robotun yolu, işaretler ve robot"
    def __init__(s, kutu_):
        s.P, M = konum_yukle(); s.I = {n: M[n] for n in range(37) if np.isfinite(M[n, 0])}; Y = s.P[(s.P[:, 0] > 45) & (s.P[:, 0] < 160), 1:3]; hep = np.vstack([Y, [[m[0], m[2]] for m in s.I.values()]]); lo, hi = hep.min(0) - .35, hep.max(0) + .35; s.k = kutu_; x, y, w, h = kutu_; s.o = min(w / (hi[0] - lo[0]), h / (hi[1] - lo[1])); s.m = (lo + hi) / 2
    def nk(s, x, z): return (s.k[0] + s.k[2] / 2 + (x - s.m[0]) * s.o, s.k[1] + s.k[3] / 2 - (z - s.m[1]) * s.o)
    def poz(s, tt): return [float(np.interp(tt, s.P[:, 0], s.P[:, j])) for j in (1, 2, 3)]
    def ciz(s, d, tt, gorulen, iz0=45.9):
        x, z, yw = s.poz(tt); rx, ry = s.nk(x, z); mx, my, mw, mh = s.k; d.rounded_rectangle((mx, my, mx + mw, my + mh), 14, fill=(24, 26, 31))
        for n in gorulen: d.line((rx, ry, *s.nk(s.I[n][0], s.I[n][2])), fill=VURGU, width=5)
        iz = [s.nk(*p) for p in s.P[(s.P[:, 0] > iz0) & (s.P[:, 0] <= tt), 1:3]] + [(rx, ry)]; d.line(iz, fill=(132, 136, 146), width=6, joint='curve')
        for n, m in s.I.items(): a, b = s.nk(m[0], m[2]); g = n in gorulen; d.rectangle((a - 16, b - 16, a + 16, b + 16), fill=VURGU if g else (92, 94, 102)); yaz(d, (a + 26, b - 2), str(n), 38, BEYAZ if g else GRI, 'SemiBold', 'lm')
        a = np.radians(yw); q, c = np.sin(a), np.cos(a); d.polygon([(rx + q * 34, ry - c * 34), (rx - q * 21 + c * 20, ry + c * 21 + q * 20), (rx - q * 21 - c * 20, ry + c * 21 - q * 20)], fill=BEYAZ)
def isaret_bul(R, I, doldur=True):
    "her karede görülen işaretlerin köşe yönleri (derece), birkaç karelik kaçırmalar doldurulur"
    fark = lambda a, b: (a - b + 180) % 360 - 180; bul = [{n: np.stack([np.degrees(np.arctan2(v[:, 0], v[:, 2])), np.degrees(np.arctan2(v[:, 1], np.hypot(v[:, 0], v[:, 2])))], 1) for n, v in ham.kare(cv2.cvtColor(k, cv2.COLOR_BGR2GRAY)).items() if n in I} for _, k in R]
    for n in I if doldur else ():
        q = [k for k in range(len(bul)) if n in bul[k]]
        for a, b in zip(q, q[1:]):
            if 1 < b - a <= 8:
                u = fark(bul[b][n], bul[a][n])
                if np.abs(u.mean(0)).max() < 25:
                    for k in range(a + 1, b): bul[k][n] = bul[a][n] + u * (k - a) / (b - a)
    return bul
def s_isaret(sure, C):
    t0 = 87.8; g = Gor(t0, sure); PH, UST, ALT = 440, 51., -31.5; Y0 = 0; pl = Plan((60, 486, 1010, 470)); I = pl.I; bul = isaret_bul(g.A.R, I); fark = lambda a, b: (a - b + 180) % 360 - 180; yer = {}
    def f(i, t):
        tt = t0 + t; im = tuval(); im.paste(pil(np_(g.pano(tt, W, PH, UST, ALT))), (0, Y0)); d = ImageDraw.Draw(im); k = g.no(tt); don = g.A.goz(tt)[3] - g.poz(k)[2]; x, z, _ = pl.poz(tt); L = []
        for n, v in bul[k].items():
            az = fark(v[:, 0], don); az = az[0] + fark(az, az[0]); q = np.stack([W / 2 + az / 360 * W, Y0 + (UST - v[:, 1]) / (UST - ALT) * PH], 1); m = q.mean(0); q = m + (q - m) * 1.35; q = [tuple(p) for p in q]; d.line(q + q[:2], fill=VURGU, width=6, joint='curve'); L.append((m[0], q, n))
        son = {}
        for cx, q, n in sorted(L):
            e = I[n]; m2 = f'x {eksi(e[0], 1)}   y {eksi(e[1], 1)}   z {eksi(e[2], 1)} m'; w = d.textlength(m2, font=font(38)) + 36; ust, alt = min(p[1] for p in q), max(p[1] for p in q); lx = min(W - w - 10, max(10, cx - w / 2)); sec = yer.get(n)
            for sat in ([sec] if sec else []) + ['ust', 'ust2', 'alt']:
                ly = {'ust': ust - 116, 'alt': alt + 16, 'ust2': ust - 226}[sat]
                if ly > 6 and ly + 100 < PH + 30 and all(lx > r[2] + 8 or lx + w < r[0] - 8 or ly > r[3] + 6 or ly + 100 < r[1] - 6 for r in son.values()): break
            yer[n] = sat; son[n] = (lx, ly, lx + w, ly + 100); kutu(im, son[n], a=.84, k=10); d = ImageDraw.Draw(im); yaz(d, (lx + 18, ly + 6), f'Marker {n}', 38, VURGU); yaz(d, (lx + 18, ly + 49), m2, 38)
        pl.ciz(d, tt, bul[k]); yaz(d, (1150, 540), 'Robot position', 48, GRI, 'Medium')
        for r, (h, v) in enumerate((('x', x), ('z', z))): yaz(d, (1150, 650 + r * 140), h, 110, GRI, 'Medium'); yaz(d, (1800, 650 + r * 140), eksi(v) + ' m', 118, BEYAZ, 'SemiBold', 'ra')
        return im
    return f
def s_odo(sure, C):
    b2, b3, b4 = [C[a][0] - .2 for a in ('odo2', 'odo3', 'odo4')]; g = Gor(95., 18.); z = np.load(ARA + '/konum.npz'); T = z['P'][:, 0] - KAYMA; Hh = z['H'][:, 0, :3]; SW, SH, KN, ADIM = 1800, 262, 660, 5; son = {}; pl = Plan((560, 130, 1300, 800)); g2 = Gor(52.6, 3.4); bul = isaret_bul(g2.A.R, pl.I, False)      # 54.13-54.54 arasında gerçekten hiç işaret görünmüyor
    def olc(tt, zemin):
        "5 kare (0,33 sn) aralıklı iki kare, saniyede üç kez yenilenir. Sayılar konum motorunun kendi ölçümü"
        j = g.no(tt); j -= j % ADIM; i = max(0, j - ADIM)
        if son.get('j') == (j, zemin): return son
        k0, k1 = [int(np.argmin(abs(T - g.A.T[x]))) for x in (i, j)]; dx, dz, dy = Hh[k0 + 1:k1 + 1].sum(0); A0, A1 = g.A.kare(i), g.A.kare(j); son.update(j=(j, zemin), dy=dy, dz=dz)
        if zemin: son.update(kb=[np_(kusbakisi(A0, 0, KN, 1.5)), np_(kusbakisi(A1, 0, KN, 1.5))]); return son
        s0, s1 = [np_(serit(a, 0, SW, SH, 30., -22.4)) for a in (A0, A1)]; g0, g1 = [cv2.cvtColor(a, cv2.COLOR_BGR2GRAY) for a in (s0, s1)]; mm = np.zeros_like(g0); mm[40:int(SH * .62), 40:-40] = 255; q = cv2.goodFeaturesToTrack(g0, 40, .02, 130, mask=mm); cz = []
        if q is not None:
            tah = q.copy(); tah[..., 0] -= dy / 360 * SW; r, st, _ = cv2.calcOpticalFlowPyrLK(g0, g1, q, tah, winSize=(25, 25), flags=cv2.OPTFLOW_USE_INITIAL_FLOW); cz = [(a[0], b[0]) for a, b, o in zip(q, r, st) if o[0] and abs((b - a)[0, 0] + dy / 360 * SW) < 22 and abs((b - a)[0, 1]) < 11 and 0 < b[0, 0] < SW][:9]
        son.update(s0=s0, s1=s1, cz=cz); return son
    def buyuk(d, a, b, y=846): yaz(d, (W / 2 - 14, y), a, 56, GRI, 'Medium', 'rm'); yaz(d, (W / 2 + 14, y), b, 92, BEYAZ, 'SemiBold', 'lm')
    def f(i, t):
        tt = 100.6 + t if t < b2 else 95.6 + t - b2 if t < b3 else 103. + t - b3 if t < b4 else 52.95 + (t - b4) * .5      # her adım kendi en anlaşılır anından
        im = tuval(); d = ImageDraw.Draw(im); etiket(im, 'Visual odometry')
        if t < b3:                                     # dönüş: iki şerit
            o = olc(tt, False); y0, y1 = 156, 156 + SH + 70; im.paste(pil(o['s0']), (60, y0)); im.paste(pil(o['s1']), (60, y1)); d = ImageDraw.Draw(im)
            for a, b in o['cz']: d.line((60 + a[0], y0 + a[1], 60 + b[0], y1 + b[1]), fill=VURGU, width=6); [d.ellipse((x - 9, y - 9, x + 9, y + 9), fill=VURGU) for x, y in ((60 + a[0], y0 + a[1]), (60 + b[0], y1 + b[1]))]
            if t > b2: buyuk(d, 'Turned ' + ('' if abs(o['dy']) < 1 else 'right' if o['dy'] > 0 else 'left'), f'{abs(o["dy"]):.0f}°')
        elif t < b4:                                   # ilerleme: iki kuşbakışı
            o = olc(tt, True); X = (250, 1010); [im.paste(pil(a), (x, 130)) for a, x in zip(o['kb'], X)]; d = ImageDraw.Draw(im); L = o['dz'] * KN / 1.5 * 2; cx, cy = X[1] + KN / 2, 130 + KN * .24 + L / 2; d.line((cx, cy, cx, cy - L), fill=VURGU, width=14); d.polygon([(cx, cy - L - 36), (cx - 30, cy - L + 8), (cx + 30, cy - L + 8)], fill=VURGU); buyuk(d, 'Moved forward', f'{max(0, o["dz"]) * 100:.0f} cm', 872)
        else:                                          # hepsi birlikte: konum
            G = bul[g2.no(tt)]; pl.ciz(d, tt, G); n = len(G); yaz(d, (70, 236), 'Markers in view', 52, GRI, 'Medium'); yaz(d, (70, 292), str(n), 190, VURGU if n == 0 else BEYAZ, 'SemiBold')
            yaz(d, (70, 566), 'Position', 52, GRI, 'Medium'); yaz(d, (70, 634), 'tracked', 104, BEYAZ, 'SemiBold'); yaz(d, (70, 860), 'Half speed', 36, GRI, 'Medium')
        return im
    return f
def s_derin(sure, C):
    "derinlik modelinin işi: açık zemini bulmak ve oyunu yalnız oraya, güvenilir olduğu 2 metreye kadar çizmek"
    from derinlik import ters, ortu
    t0 = 46.3; g = Birlestir(ARA, t0, t0 + sure + .2); z = np.load(ARA + '/zemin.npz'); zT, zL = z['T'], z['L'].astype(np.float32); st = {}; b2, b3 = C['derin2'][0] - .1, C['derin3'][0]; b4 = b3 + (C["derin3"][1] - b3) * .47
    def zemin_uzak(eg, fv):
        F = W / 2 / np.tan(np.radians(fv / 2)); u, v = np.meshgrid((np.arange(W) + .5 - W / 2) / F, (np.arange(H) + .5 - H / 2) / F); e = np.radians(eg); q = YUK / np.maximum(np.sin(e) + v * np.cos(e), 1e-4); return (q * np.hypot(u, np.cos(e) - v * np.sin(e))).astype(np.float32)
    def f(i, t):
        tt = t0 + t; n = g.no(tt); r = g.p[n]; eg, fv = float(r['egim']), float(r['fov']); a = g.arka(n); w1 = int(W * yum((t - .9) / 1.1)); w2 = int(W * yum((t - b2) / 1.)); o = a.copy(); s3 = float(yum((t - b3) / .8)); s4 = float(yum((t - b4) / .7))
        if w1 > w2:
            d = ters(a); d = d if 'd' not in st else .55 * st['d'] + .45 * d; st['d'] = d; k = (np.percentile(d, 1), np.percentile(d, 97)); q = st['q'] = k if 'q' not in st else tuple(.9 * u + .1 * v for u, v in zip(st['q'], k))
            c = np.clip((cv2.resize(d.astype(np.float32), (W, H), interpolation=cv2.INTER_CUBIC) - q[0]) / (q[1] - q[0]), 0, 1) ** .6; o[:, w2:w1] = cv2.applyColorMap((c * 245).astype(np.uint8), cv2.COLORMAP_INFERNO)[:, w2:w1]
        if w2 > 0:
            j = min(len(zT) - 2, max(0, np.searchsorted(zT, tt) - 1)); u = float(np.clip((tt - zT[j]) / (zT[j + 1] - zT[j]), 0, 1)); ac, _ = ortu(zL[j] * (1 - u) + zL[j + 1] * u, float(r['x']), float(r['z']), float(r['bak'] + r['ek']), eg, fv, uzak=3.4); A = cv2.resize(ac, (W, H), interpolation=cv2.INTER_LINEAR); U = st['U'] = zemin_uzak(eg, fv) if 'U' not in st or st.get('e') != (eg, fv) else st['U']; st['e'] = (eg, fv)
            M = cv2.GaussianBlur(A * (1 - s3 * (U > 2.)), (0, 0), 3); gu = .45 * (1 - .7 * s4); v = a.astype(np.float32)
            if s4 > 0: v = g.koy(a, (g.oku('ar', n), s4)).astype(np.float32); gu *= 1 - s4
            v = v * (1 - gu * M[..., None]) + np.array([92, 190, 66]) * gu * M[..., None]; k = np.clip(1 - abs(M - .5) / .32, 0, 1)[..., None] * .9 * (1 - s4); v = v * (1 - k) + np.array([110, 240, 90]) * k; v = v.astype(np.uint8).copy()
            if s3 > 0:                                   # 2 metre çizgisi, yalnız açık zeminde
                y = np.argmax(U <= 2., 0); acik = cv2.GaussianBlur((A > .3).astype(np.float32), (0, 0), 20); xs = np.arange(0, W, 6); ok_ = [x for x in xs if acik[min(H - 1, y[x] + 45), x] > .4 and abs(x - W / 2) < W / 2 * s3]; ok_ = list(range(min(ok_), max(ok_) + 1, 6)) if ok_ else ok_
                for x in ok_: cv2.line(v, (int(x), int(y[x])), (int(min(W - 1, x + 6)), int(y[min(W - 1, x + 6)])), VURGU[::-1], 6, cv2.LINE_AA)
                if ok_: st['son'] = (float(np.median(ok_)), float(y[W // 2]))
            o[:, :w2] = v[:, :w2]
        for x in (w1, w2):
            if 0 < x < W: o[:, max(0, x - 2):x + 2] = VURGU[::-1]
        im = pil(o); etiket(im, 'Game on the open floor' if t > b4 + .3 else 'Open floor' if t > b2 + .5 else 'Estimated depth' if t > 1.4 else 'Camera')
        if 1.4 < t < b2 + .5: G = cv2.applyColorMap(np.linspace(245, 0, 260).astype(np.uint8)[None].repeat(18, 0), cv2.COLORMAP_INFERNO); kutu(im, (1440, 48, 1860, 114), k=10); im.paste(pil(G), (1532, 72)); d_ = ImageDraw.Draw(im); yaz(d_, (1464, 81), 'near', 30, BEYAZ, 'Medium', 'lm'); yaz(d_, (1840, 81), 'far', 30, BEYAZ, 'Medium', 'rm')
        if s3 > .6 and 'son' in st: x, y = W / 2, st['son'][1]; kutu(im, (x - 62, y - 92, x + 62, y - 20), a=.84, k=10); yaz(ImageDraw.Draw(im), (x, y - 56), '2 m', 54, VURGU, 'SemiBold', 'mm')
        return im
    return f
def s_yaris(sure, C):
    k1 = 10.2; a, b = 45.6, 113.0; q = Birlestir(ARA, a, a + k1 + .1); r = Birlestir(ARA, b, b + sure - k1 + .1)
    def f(i, t):
        im = pil(q.kare(q.no(a + t)) if t < k1 else r.kare(r.no(b + t - k1)))
        if t < 4.5: d = ImageDraw.Draw(im); m = 'Recorded drive, replayed in the app'; kutu(im, (40, 186, 40 + d.textlength(m, font=font(30, 'Medium')) + 32, 232), a=.6, k=8); yaz(ImageDraw.Draw(im), (56, 209), m, 30, BEYAZ, 'Medium', 'lm')
        return im
    return f
def s_sonuc(sure, C):
    t0 = 62.2; g = Birlestir(ARA, t0, t0 + sure + .1); S = (('sonuc2', '4.6 cm', 'position error (median)'), ('sonuc3', '160 ms', 'video delay'), ('sonuc4', '273 / 273', 'correct hiding, up to 1.3 m'))
    def f(i, t):
        im = tuval(); im.paste(pil(g.kare(g.no(t0 + t), hud=0)[260:880]), (0, 0)); d = ImageDraw.Draw(im)
        for j, (c, a, b) in enumerate(S):
            u = float(yum((t - C[c][0]) / .4)); x = 110 + j * 610
            if u > 0: yaz(d, (x, 650), a, 150, tuple(int(ZEMIN[k] + (BEYAZ[k] - ZEMIN[k]) * u) for k in range(3))); yaz(d, (x + 4, 822), b, 44, tuple(int(ZEMIN[k] + (GRI[k] - ZEMIN[k]) * u) for k in range(3)), 'Medium')
        return im
    return f
SOL = {'acilis': (.4, 0), 'yaris': (.15, .15), 'kapanis': (.2, .9)}
def kare(ad, f, i, sure, C):
    t = i / FPS; im = f(i, t); altyazi_koy(im, C, t, 960 if ad == 'yaris' else 1240); a = np.asarray(im); ac, kap = SOL.get(ad, (.2, .2)); k = min(1, (t + 1 / FPS) / ac if ac else 1, (sure - t) / kap if kap else 1); return a if k >= 1 else (a * float(yum(k))).astype(np.uint8)
def ciz(ad):
    cv2.setNumThreads(3); sure, C = zaman()[ad]; f = globals()['s_' + ad](sure, C); n = round(sure * FPS)
    p = subprocess.Popen(['ffmpeg', '-v', 'error', '-y', '-f', 'rawvideo', '-pix_fmt', 'rgb24', '-s', f'{W}x{H}', '-r', str(FPS), '-i', '-', '-vf', 'scale=out_color_matrix=bt709:out_range=tv', '-c:v', 'libx264', '-preset', 'medium', '-crf', '16', '-pix_fmt', 'yuv420p', '-colorspace', 'bt709', '-color_primaries', 'bt709', '-color_trc', 'bt709', '-threads', '3', f'{ARA}/f_{ad}.mp4'], stdin=subprocess.PIPE)
    for i in range(n): p.stdin.write(kare(ad, f, i, sure, C).tobytes())
    p.stdin.close(); print(ad, 'tamam' if p.wait() == 0 else 'HATA', n, flush=True)
if __name__ == '__main__':
    Z = zaman()
    if sys.argv[3] == 'onizle':
        ad = sys.argv[4]; sure, C = Z[ad]; f = globals()['s_' + ad](sure, C); print(ad, 'süre', round(sure, 2), {k: (round(v[0], 1), round(v[1], 1)) for k, v in C.items()}); I = [cv2.resize(cv2.cvtColor(kare(ad, f, round(float(x) * FPS), sure, C), cv2.COLOR_RGB2BGR), (1280, 720), interpolation=cv2.INTER_AREA) for x in sys.argv[5:]]; cv2.imwrite(f'{ARA}/on_{ad}.jpg', np.vstack(I)); sys.exit()
    torch.cuda.empty_cache(); kuyruk = [s for s in SIRA if not sys.argv[4:] or s in sys.argv[4:]]; calis = []
    while kuyruk or calis:
        calis = [p for p in calis if p.is_alive()]
        while kuyruk and len(calis) < int(os.environ.get('KAC', 2)): p = Process(target=ciz, args=(kuyruk.pop(0),)); p.start(); calis.append(p)
        if calis: calis[0].join(.2)
