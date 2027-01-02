"""Bitirme videosunu kurar (1920x1080, 30 fps, İngilizce altyazı gömülü). Önce hizala.py ve calistir.py çıktıları gerekir.
  python tools/bitirme_videosu/kurgu.py <ara klasör> <çıktı.mp4> [sahne adı ...]    sahne verilirse yalnız o sahneler yeniden çizilir
Her sahne ayrı süreçte çizilir, sonda eklenir ve müzik konur. Altyazı metinleri SAHNELER içindedir."""
import glob, subprocess, sys
from multiprocessing import Process
from kaynak import *
from PIL import Image, ImageDraw, ImageFont
W, H, UST, FPS = 1920, 1080, 988, 30
ZEMIN, BEYAZ, GRI, KOYU, VURGU = (14, 15, 18), (244, 244, 242), (150, 152, 160), (38, 40, 46), (255, 138, 31)
YAZI = YARIS + '/tools/isaret_uret/yazi/BarlowCondensed-%s.ttf'
KORKU = KOK + '/.claude/worktrees/antigravity-test-issues-c5a7e6/build/deneme_cikti/tekrar/ekran'
RAPOR = 'C:/Users/PC/Desktop/Final Rapor.pdf'
LOGO = glob.glob(KOK + '/.claude/worktrees/final-report-images-e2ce71/Proje*/assets/logo.png')[0]
MUZIK = YARIS + '/unity/Assets/HizliOyun/Varlik/Muzik/menu.mp3'      # Midnight Cruiser, CC0 (opengameart.org/content/midnight-cruiser)
ARA = sys.argv[1] if len(sys.argv) > 1 else '.'
_f = {}
def font(b, k='SemiBold'): return _f.setdefault((b, k), ImageFont.truetype(YAZI % k, b))
def yumusak(x): x = min(1, max(0, x)); return x * x * (3 - 2 * x)
def yaz(d, xy, m, b, renk=BEYAZ, k='SemiBold', yer='la'): d.text(xy, m, font=font(b, k), fill=renk, anchor=yer)
def rgb(a): return cv2.cvtColor(a, cv2.COLOR_BGR2RGB)
class Kliip:
    "Ekran kaydını sırayla okur, pencere başlığını atar (1920x988)"
    def __init__(s, t0): s.c = cv2.VideoCapture(EKRAN); s.c.set(cv2.CAP_PROP_POS_MSEC, t0 * 1000); s.i = -1; s.g = None
    def al(s, i):
        while s.i < i:
            v, g = s.c.read(); s.i += 1
            if v: s.g = rgb(g[30:30 + UST])
        return s.g
class Ham:
    "Ham 360 görüntüden o andaki kare"
    def __init__(s, t0, t1): s.R = ham_kareler(t0 - .2, t1); s.T = np.array([r[0] for r in s.R])
    def al(s, t): k = max(0, np.searchsorted(s.T, t) - 1); return k, s.R[k][1]
def tuval(): return Image.new('RGB', (W, H), ZEMIN)
def koy(im, a, x=0, y=0): im.paste(Image.fromarray(a), (x, y))
def konum_yukle():
    "Konum motorunun (calistir.py) yolu ve öğrendiği işaret haritası"
    z = np.load(ARA + '/konum.npz'); q = z['P']; return np.column_stack([q[:, 0] - KAYMA, q[:, 1], q[:, 2], np.degrees(np.unwrap(np.radians(q[:, 3])))]), z['M'][-1]

# --- sahneler: her biri (kare no, saniye, süre) alır, PIL resmi döndürür ---
def acilis(sure):
    t0 = 118.5; r = np.load(ARA + '/hizala.npz')['r']; k = Kliip(t0); h = Ham(t0, t0 + sure); n = len(r); p = r[:, 3:6].copy()
    iyi = (r[:, 1] < -.6) & (np.abs(p[:, 2] - 90) < 6) & (np.abs(p[:, 1] + 3.6) < 2.5)      # tutmayan kareler komşularından doldurulur
    for j in range(3): p[:, j] = np.interp(np.arange(n), np.flatnonzero(iyi), p[iyi, j])
    for j in range(3): p[:, j] = np.convolve(np.pad([np.median(x) for x in np.lib.stride_tricks.sliding_window_view(np.pad(p[:, j], 2, 'edge'), 5)], 2, 'edge'), np.ones(5) / 5, 'valid')
    def f(i, t):
        im = tuval(); e = k.al(i); q = min(i, n - 1); x = int(W * yumusak((t - 3.0) / 1.3))
        if x < W:
            g = h.R[int(np.argmin(abs(h.T - r[q, 2])))][1]; e = e.copy(); a = rgb(bakis(g, *p[q], W, UST)); e[:, x:] = a[:, x:]
            if x > 0: e[:, max(0, x - 3):x + 3] = VURGU
        koy(im, e); return im
    return f
def baslik(sure):
    logo = Image.open(LOGO).convert('RGB').resize((132, 132), Image.LANCZOS); m = Image.new('L', logo.size, 0); ImageDraw.Draw(m).ellipse((1, 1, 130, 130), fill=255)
    def f(i, t):
        im = tuval(); d = ImageDraw.Draw(im); im.paste(logo, (160, 300), m)
        yaz(d, (320, 330), 'Yıldız Technical University', 44); yaz(d, (320, 382), 'Department of Computer Engineering', 36, GRI, 'Medium')
        yaz(d, (154, 500), 'Augmented Reality-Supported', 118); yaz(d, (154, 622), 'Mobile Robot Game', 118); yaz(d, (160, 790), 'BLM9000 Graduation Thesis, December 2026', 36, GRI, 'Medium'); return im
    return f
def sorun(sure):
    t0 = 84.; h = Ham(t0, t0 + sure)
    def f(i, t):
        im = tuval(); a = cv2.resize(h.al(t0 + t)[1][:632], (1920, 948), interpolation=cv2.INTER_CUBIC); koy(im, rgb(a), 0, 20); return im
    return f
def isaret_resmi(no, b):
    a = cv2.aruco.generateImageMarker(cv2.aruco.getPredefinedDictionary(cv2.aruco.DICT_4X4_50), no, b); return Image.fromarray(a).convert('RGB')
def ok(d, a, b, renk=GRI):
    d.line((a, b), fill=renk, width=5); s = 1 if b[0] > a[0] else -1; d.polygon([(b[0] + s * 16, b[1]), (b[0] - s * 6, b[1] - 13), (b[0] - s * 6, b[1] + 13)], fill=renk)
def cozum(sure):
    k = Kliip(128.)
    def f(i, t):
        im = tuval(); d = ImageDraw.Draw(im); y = 470
        for j, (no, x, yy) in enumerate(((0, 130, 300), (3, 300, 490))):
            d.rectangle((x, yy, x + 150, yy + 190), fill=(250, 250, 248)); im.paste(isaret_resmi(no, 116), (x + 17, yy + 22))
        # robot, üstten
        cx = 830
        for a, b in ((-1, -1), (1, -1), (-1, 1), (1, 1)): d.rounded_rectangle((cx + a * 98 - 22, y + b * 70 - 42, cx + a * 98 + 22, y + b * 70 + 42), 10, fill=(70, 72, 80))
        d.rounded_rectangle((cx - 86, y - 128, cx + 86, y + 128), 26, fill=(196, 198, 204)); d.ellipse((cx - 46, y - 46, cx + 46, y + 46), fill=ZEMIN); d.ellipse((cx - 28, y - 28, cx + 28, y + 28), fill=VURGU)
        q = (t % 1.8) / 1.8; r = 150 + q * 210; v = tuple(int(ZEMIN[c] + (VURGU[c] - ZEMIN[c]) * (1 - q) * .7) for c in range(3)); d.arc((cx - r, y - r, cx + r, y + r), 150, 210, fill=v, width=5)
        # telefon, içinde gerçek oyun
        x0, y0, pw, ph = 1270, 318, 560, 304; d.rounded_rectangle((x0 - 16, y0 - 16, x0 + pw + 16, y0 + ph + 16), 34, fill=(58, 60, 68)); e = cv2.resize(k.al(i)[:, 50:1870], (pw, ph), interpolation=cv2.INTER_AREA); koy(im, e, x0, y0)
        ok(d, (980, 420), (1200, 420)); ok(d, (1220, 520), (1000, 520)); yaz(d, (1098, 376), '360° video', 34, BEYAZ, 'Medium', 'mm'); yaz(d, (1106, 562), 'Driving commands', 34, BEYAZ, 'Medium', 'mm')
        for x, a in ((290, 'Paper markers'), (cx, 'Robot with a 360° camera'), (1550, 'Phone')): yaz(d, (x, 790), a, 46, BEYAZ, 'SemiBold', 'mm')
        return im
    return f
def klip(t0):
    def s(sure):
        k = Kliip(t0)
        def f(i, t): im = tuval(); koy(im, k.al(i)); return im
        return f
    return s
def korku(sure):
    F = sorted(glob.glob(KORKU + '/*.jpg')); R = [rgb(cv2.resize(cv2.imread(F[n]), (1920, 864), interpolation=cv2.INTER_CUBIC)) for n in (2, 8, 25, 37)]
    def f(i, t):
        im = tuval(); b = sure / len(R); n = min(len(R) - 1, int(t / b)); a = R[n]; g = (t - n * b) / .3
        if n and g < 1: a = cv2.addWeighted(R[n - 1], 1 - g, a, g, 0)
        koy(im, a, 0, 62); return im
    return f
def konum(sure):
    t0 = 88.; h = Ham(t0, t0 + sure); P, M = konum_yukle(); I = {n: M[n] for n in range(37) if np.isfinite(M[n, 0])}
    cv2.setNumThreads(2); Y = P[(P[:, 0] > 45) & (P[:, 0] < 160), 1:3]; hep = np.vstack([Y, [[m[0], m[2]] for m in I.values()]]); lo, hi = hep.min(0) - .5, hep.max(0) + .5
    X0, Y0, PW, PH = 1250, 190, 620, 579; o = min(PW / (hi[0] - lo[0]), PH / (hi[1] - lo[1])); or_ = (lo + hi) / 2
    def nk(x, zz): return (X0 + PW / 2 + (x - or_[0]) * o, Y0 + PH / 2 - (zz - or_[1]) * o)
    ex, ey, ew, eh = 40, 190, 1173, 579
    bul = [{n: np.stack(ham.piksel(v), 1) for n, v in ham.kare(cv2.cvtColor(g, cv2.COLOR_BGR2GRAY)).items() if n in I} for _, g in h.R]      # işaret köşeleri, piksel
    for n in I:                      # birkaç karelik kaçırma ekranda yanıp sönmesin
        q = [k for k in range(len(bul)) if n in bul[k]]
        for a, b in zip(q, q[1:]):
            if 1 < b - a <= 8 and np.hypot(*(bul[a][n] - bul[b][n]).mean(0)) < 90:
                for k in range(a + 1, b): bul[k][n] = bul[a][n] + (bul[b][n] - bul[a][n]) * (k - a) / (b - a)
    def f(i, t):
        im = tuval(); d = ImageDraw.Draw(im); k, g = h.al(t0 + t)
        koy(im, rgb(cv2.resize(g[:632], (ew, eh), interpolation=cv2.INTER_AREA)), ex, ey); x, zz, yw = [np.interp(t0 + t, P[:, 0], P[:, j]) for j in (1, 2, 3)]; rx, ry = nk(x, zz)
        d.rounded_rectangle((X0, Y0, X0 + PW, Y0 + PH), 0, fill=(24, 26, 31)); iz = [nk(*p) for p in P[(P[:, 0] > 45.9) & (P[:, 0] <= t0 + t), 1:3]] + [(rx, ry)]
        for n in bul[k]:
            d.line((rx, ry, *nk(I[n][0], I[n][2])), fill=(150, 88, 32), width=3)
        d.line(iz, fill=(120, 124, 134), width=4, joint='curve')
        for n, m in I.items():
            a, b = nk(m[0], m[2]); g_ = n in bul[k]; d.rectangle((a - 13, b - 13, a + 13, b + 13), fill=VURGU if g_ else (92, 94, 102))
        a = np.radians(yw); s, c = np.sin(a), np.cos(a); d.polygon([(rx + s * 26, ry - c * 26), (rx - s * 16 + c * 15, ry + c * 16 + s * 15), (rx - s * 16 - c * 15, ry + c * 16 - s * 15)], fill=BEYAZ)
        for n, v in bul[k].items():
            q = [(ex + a * ew / 1280, ey + b * eh / 632) for a, b in v]; m = np.mean(q, 0); q = [tuple(m + (np.array(p) - m) * 1.35) for p in q]; d.line(q + q[:2], fill=VURGU, width=5, joint='curve')
        yaz(d, (ex, 132), '360° camera', 40, GRI, 'Medium'); yaz(d, (X0, 132), 'Robot position', 40, GRI, 'Medium'); return im
    return f
def derinlik(sure):
    import pymupdf; b = pymupdf.open(RAPOR); s = [i for i in range(9, len(b)) if 'Figure 8: Depth and open' in b[i].get_text()][0]      # rapordaki Şekil 8
    R = [b.extract_image(x[0])['image'] for x in b[s].get_images(full=True)[-2:]]; A, B = [rgb(cv2.resize(cv2.imdecode(np.frombuffer(r, np.uint8), 1), (906, 408), interpolation=cv2.INTER_AREA)) for r in R]
    def f(i, t):
        im = tuval(); d = ImageDraw.Draw(im); koy(im, A, 40, 290); koy(im, B, 974, 290); yaz(d, (40, 232), 'Estimated depth', 40, GRI, 'Medium'); yaz(d, (974, 232), 'Open floor and obstacles', 40, GRI, 'Medium'); return im
    return f
def sonuc(sure):
    S = (('4.6 cm', 'median position error', '13.5 min game, 44.7 m driven'), ('152–163 ms', 'video latency', 'robot to application'), ('273 / 273', 'correct hiding decisions', 'virtual objects up to 1.3 m'))
    def f(i, t):
        im = tuval(); d = ImageDraw.Draw(im)
        for j, (a, b, c) in enumerate(S): x = 130 + j * 600; yaz(d, (x, 350), a, 132); yaz(d, (x + 4, 520), b, 48); yaz(d, (x + 4, 584), c, 36, GRI, 'Medium')
        return im
    return f
def kapanis(sure):
    logo = Image.open(LOGO).convert('RGB').resize((104, 104), Image.LANCZOS); m = Image.new('L', logo.size, 0); ImageDraw.Draw(m).ellipse((1, 1, 102, 102), fill=255)
    def f(i, t):
        im = tuval(); d = ImageDraw.Draw(im); yaz(d, (156, 200), 'A few paper markers and one camera', 92); yaz(d, (156, 300), 'turn a home into a game.', 92)
        for x, a, b in ((160, 'Bilal Efe Uysal', 'Student'), (680, 'İsa Koçan', 'Student'), (1200, 'Asst. Prof. Dr. Furkan Çakmak', 'Advisor')): yaz(d, (x, 560), a, 52); yaz(d, (x, 626), b, 36, GRI, 'Medium')
        im.paste(logo, (160, 790), m); yaz(d, (290, 804), 'Yıldız Technical University', 38); yaz(d, (290, 848), 'Department of Computer Engineering', 32, GRI, 'Medium'); return im
    return f

# ad, çizen, süre, sol etiket, altyazılar [(başlangıç, metin)], açılma/kapanma (sn)
SAHNELER = [
    ('01_acilis', acilis, 7.2, '', [(0, 'This is a real room, seen by a small robot.'), (3.6, 'This is the same room in our game.')], (.4, 0)),
    ('02_baslik', baslik, 3.6, '', [], (.25, .25)),
    ('03_sorun', sorun, 8.4, '', [(0, 'In most AR games, only the player moves in the real world.'), (4.2, 'Here, a real robot moves too, so the game must know where it is.')], (.25, .25)),
    ('04_cozum', cozum, 7.6, '', [(0, 'The player drives the robot from a phone.'), (3.6, 'One 360° camera and a few paper markers, no extra sensors.')], (.25, .25)),
    ('05a_yaris', klip(44.4), 5.6, 'Mini Pist', [(0, 'A race on a virtual track, laid on the real floor.')], (.25, 0)),
    ('05b_yaris', klip(128.6), 5.0, 'Mini Pist', [(0, 'The robot follows the track while the player changes lanes and overtakes.')], (0, 0)),
    ('05c_yaris', klip(161.6), 5.6, 'Mini Pist', [(0, 'Coins, obstacles and rivals stay in place as the robot moves.')], (0, 0)),
    ('05d_safari', klip(211.6), 5.0, 'Mini Pist', [(0, 'In Safari mode, players catch creatures against the clock.')], (0, .25)),
    ('06_korku', korku, 10.0, 'Stillhouse', [(0, 'The same system runs a longer exploration game.'), (5.0, 'Players search a dark house for an invisible creature.')], (.25, .25)),
    ('07_konum', konum, 11.0, '', [(0, 'Each marker the camera sees tells the robot where it is.'), (5.6, 'Between markers, changes in the image track its motion.')], (.25, .25)),
    ('08_derinlik', derinlik, 6.4, '', [(0, 'The same camera also gives depth.'), (2.8, 'The game places objects on open floor and stops the robot before obstacles.')], (.25, .25)),
    ('09_sonuc', sonuc, 6.0, '', [(0, 'Measured on recordings of the real robot.')], (.25, .25)),
    ('10_kapanis', kapanis, 6.4, '', [], (.25, .8)),
]
def altyazi(im, etiket, m):
    d = ImageDraw.Draw(im); d.rectangle((0, UST, W, H), fill=ZEMIN); x = 48
    if etiket: yaz(d, (x, 1034), etiket, 48, VURGU, 'SemiBold', 'lm'); x += d.textlength(etiket, font=font(48)) + 36
    if m: yaz(d, (x, 1034), m, 48, BEYAZ, 'SemiBold', 'lm')
def ciz(n):
    s = [x for x in SAHNELER if x[0] == n][0]; ad, cizen, sure, etiket, alt, (ac, kap) = s; f = cizen(sure); n = round(sure * FPS)
    p = subprocess.Popen(['ffmpeg', '-v', 'error', '-y', '-f', 'rawvideo', '-pix_fmt', 'rgb24', '-s', f'{W}x{H}', '-r', str(FPS), '-i', '-', '-c:v', 'libx264', '-preset', 'medium', '-crf', '17', '-pix_fmt', 'yuv420p', '-threads', '3', f'{ARA}/{ad}.mp4'], stdin=subprocess.PIPE)
    for i in range(n):
        t = i / FPS; im = f(i, t); m = [a for b, a in alt if t >= b]; altyazi(im, etiket, m[-1] if m else ''); a = np.asarray(im)
        k = min(1, (t + 1 / FPS) / ac if ac else 1, (sure - t) / kap if kap else 1)
        if k < 1: a = (a * yumusak(k)).astype(np.uint8)
        p.stdin.write(a.tobytes())
    p.stdin.close(); p.wait(); print(ad, 'tamam', flush=True)
if __name__ == '__main__':
    cik, sec = sys.argv[2], sys.argv[3:]; S = [s for s in SAHNELER if not sec or any(s[0].startswith(x) for x in sec)]
    kuyruk = list(S); calis = []
    while kuyruk or calis:
        calis = [p for p in calis if p.is_alive()]
        while kuyruk and len(calis) < 6: p = Process(target=ciz, args=(kuyruk.pop(0)[0],)); p.start(); calis.append(p)
        if calis: calis[0].join(.2)
    if any(not os.path.exists(f'{ARA}/{s[0]}.mp4') for s in SAHNELER): sys.exit('eksik sahne var, birlestirilmedi')
    open(ARA + '/liste.txt', 'w').write(''.join(f"file '{s[0]}.mp4'\n" for s in SAHNELER)); top = sum(round(s[2] * FPS) for s in SAHNELER) / FPS
    subprocess.run(['ffmpeg', '-v', 'error', '-y', '-f', 'concat', '-safe', '0', '-i', ARA + '/liste.txt', '-i', MUZIK, '-map', '0:v', '-map', '1:a', '-c:v', 'copy', '-af', f'loudnorm=I=-23:TP=-2,afade=t=in:d=0.6,afade=t=out:st={top - 2.5:.2f}:d=2.5', '-ar', '48000', '-c:a', 'aac', '-b:a', '160k', '-t', f'{top:.2f}', '-movflags', '+faststart', cik], check=True)
    print('süre %.1f sn' % top, cik)
