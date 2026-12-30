"""Dikey (reels) tanıtım videosu: 1080x1920, 30 fps, İngilizce seslendirme ve altyazı. Görüntüler yatay videoyla aynı kayıttan, kadraj dikeye göre yeniden çizilir.
Sıra: zemin_dikey.py, plan_dikey.py, AROBOT_SHOT_BOYUT=dikey oyunu_ciz.sh <ara>/on (karesiz deneme geçişi), çıkan araba.csv <ara> içine, yeniden plan_dikey.py, AROBOT_DENEME_DUNYA=Sehir oyunu_ciz.sh ile dikey ve dikey_son, seslendirme ve <ses>/kelime.json gerekir.
  python tools/bitirme_videosu/film_dikey.py <ara> <ses klasörü> ciz [sahne ...]          sahneleri ara/v_<sahne>.mp4 olarak çizer
  python tools/bitirme_videosu/film_dikey.py <ara> <ses klasörü> onizle <sahne> <sn> ...  seçilen anları ara/dv_<sahne>.jpg olarak yazar"""
import json
from film import *
import metin_dikey
from plan_dikey import FOV, egim as egimi
DW, DH = 1080, 1920; YAZI_Y = 440            # altyazı üst üçte birde: telefonda alttaki ve sağdaki düğmelerin altında kalmaz
DSIRA = ['acilis', 'robot', 'kamera', 'surus', 'teker', 'isaret', 'odo', 'derin', 'yaris', 'kapanis']
SON = dict(acilis=1.7, robot=.7, kamera=.7, surus=.7, teker=1.2, isaret=.4, odo=.7, derin=.17, yaris=4.3, kapanis=5.); GEC = .4      # GEC: sahneler arası yumuşak geçiş (sn)
TEK0 = 34.77                  # derinlik, yarış ve kapanış kayıtta bu andan başlayan tek çekimdir, aralarında kesme yoktur
def tek_bas(ad): Z = dzaman(); return TEK0 + sum(Z[s][0] for s in DSIRA[DSIRA.index('derin'):DSIRA.index(ad)])
KEL = json.load(open(SESK + '/kelime.json')) if os.path.exists(SESK + '/kelime.json') else {}
def dzaman():
    "sahne süreleri, cümle yerleri ve altyazı parçalarının söylendiği anlar"
    Z = {}
    for s in DSIRA:
        t = 0.; C = {}
        for ad, sah, m, bos in metin_dikey.METIN:
            if sah != s: continue
            with wave.open(f'{SESK}/parca/{ad}.wav') as w: u = w.getnframes() / w.getframerate()
            b = t + bos; P = [p.strip() for p in m.split('|')]; k = [x for x in KEL[ad] if x[0][0] not in ".'"]; n = np.cumsum([0] + [len(p.split()) for p in P]); C[ad] = (b, b + u, [(p, b + (k[min(len(k) - 1, round(n[j] * len(k) / n[-1]))][1] if j else 0.)) for j, p in enumerate(P)]); t = b + u
        L = list(C.items())                             # kısa susmalarda yazı yanıp sönmez, ilk sahnede yazı ilk karede vardır
        for (a, (b, e, P)), (_, (b2, _, _)) in zip(L, L[1:]): C[a] = (b, b2 - .3 if b2 - e < .9 else e, P)
        if s == 'acilis': a, (b, e, P) = L[0]; C[a] = (b, C[a][1], [(P[0][0], 0.)] + P[1:])
        Z[s] = (round((t + SON[s]) * FPS) / FPS, C)
    return Z
def altyazi(im, C, t, y=YAZI_Y):
    for ad, (b, s, P) in C.items():
        for j, (p, a) in enumerate(P):
            if a <= t < (P[j + 1][1] if j + 1 < len(P) else s + .3):
                d = ImageDraw.Draw(im); L = bol(d, p, 84, 860); w = max(d.textlength(x, font=font(84)) for x in L); h = 47 * len(L) + 16; kutu(im, (DW / 2 - w / 2 - 36, y - h, DW / 2 + w / 2 + 36, y + h), a=.78, k=18); d = ImageDraw.Draw(im)
                for q, x in enumerate(L): yaz(d, (DW / 2, y - 2 + 94 * (q - (len(L) - 1) / 2)), x, 84, BEYAZ, 'SemiBold', 'mm')
                return
def kayit_notu(im): m = 'Recorded drive, replayed in the app'; w = ImageDraw.Draw(im).textlength(m, font=font(36, 'Medium')); kutu(im, (DW / 2 - w / 2 - 20, 246, DW / 2 + w / 2 + 20, 304), a=.6, k=10); yaz(ImageDraw.Draw(im), (DW / 2, 274), m, 36, BEYAZ, 'Medium', 'mm')
def bos(): return Image.new('RGB', (DW, DH), ZEMIN)
class Dikey(Birlestir):
    def __init__(s, t0, sure, yer='dikey'): super().__init__(ARA, t0, t0 + sure + GEC + .1); s.d = f'{ARA}/{yer}'; s.p = np.genfromtxt(s.d + '/plan.csv', delimiter=',', names=True)
    def arka(s, i, w=DW, h=DH): return super().arka(i, w, h)
    def oku(s, tur, i):
        "göstergelerin yalnız orta bölümü kalır (GO!, isim etiketleri): köşedekiler dikeyde çok küçük ve telefonun düğmeleri altında"
        a = super().oku(tur, i)
        if tur == 'hud': a[:560] = 0; a[1560:] = 0
        return a
def kusbak(g, tt, w, h, en, orta=.6):
    "robotun kendisi, yukarıdan"
    i = g.no(tt); v, u = torch.meshgrid(torch.arange(h, device=D) + .5, torch.arange(w, device=D) + .5, indexing='ij'); o = en / w; x, z = (u - w / 2) * o, -(v - h * orta) * o; c = ornek(g.A.kare(i), torch.stack([x, torch.full_like(x, -YUK), z], -1)); return np_(c + .3 * (c - bulanik(c, 1.6)))

def komut():
    "tekerleklere giden gerçek komutlar (0-1), kısa tuş basışları göz takip edebilsin diye yumuşatılır: t -> (sol, sağ)"
    from kaynak import TUR, csv
    R = list(csv.DictReader(open(TUR + '/durum.csv'))); t = np.array([float(r['t_ms']) for r in R]) / 1000 - KAYMA; g = np.arange(-200, 500, 1 / 30); w = np.exp(-.5 * (np.arange(-30, 31) / 12.) ** 2); K = [np.convolve(np.pad(np.interp(g, t, [float(r[k]) / 255 for r in R]), 30, 'edge'), w / w.sum(), 'valid') for k in ('sol', 'sag')]; return lambda x: [float(np.interp(x, g, k)) for k in K]
def ok_yukari(d, x, y, boy, kal=26):
    "tekerlek hızı oku: y tabanı, boy piksel (eksi geri)"
    if abs(boy) < 6: d.ellipse((x - kal / 2, y - kal / 2, x + kal / 2, y + kal / 2), fill=VURGU); return
    s = 1 if boy > 0 else -1; u = y - boy; d.line((x, y, x, u), fill=VURGU, width=kal); d.polygon([(x, u - s * 44), (x - 38, u + s * 4), (x + 38, u + s * 4)], fill=VURGU)
def not_(im, m, y=246, x=DW / 2): w = ImageDraw.Draw(im).textlength(m, font=font(40, 'Medium')); kutu(im, (x - w / 2 - 22, y, x + w / 2 + 22, y + 62), a=.7, k=10); yaz(ImageDraw.Draw(im), (x, y + 30), m, 40, BEYAZ, 'Medium', 'mm')
def karis(a, u, z=ZEMIN): return tuple(int(z[c] + (a[c] - z[c]) * u) for c in range(3))
def s_acilis(sure, C):
    "üstte gerçek robot, altta onun gördüğü koridor. Oyun başlayınca pist kurulur ve alt görüntü ekranı kaplar"
    kalk = 87.7; kt = C['r_acilis2'][2][2][1]; t0 = kalk - kt; g = Dikey(t0, sure); r = Gor(t0, sure + GEC); Y = 850
    def f(i, t):
        tt = t0 + t; im = bos(); y = int((Y + 8) * (1 - float(yum((t - kt - .25) / 1.)))) - 8
        if y > 0: im.paste(pil(kusbak(r, tt, DW, Y, 1.2, .6)).crop((0, Y - y, DW, Y)), (0, 0)); not_(im, 'The robot, from its own camera', 130 - (Y - y))
        im.paste(pil(g.kare(g.no(tt), ar=float(yum((tt - kalk) / .2)) if tt > kalk else 0, hud=0)[max(0, y + 8):]), (0, max(0, y + 8))); altyazi(im, C, t, max(YAZI_Y, y + 4)); return im
    return f
def s_robot(sure, C):
    "robotun kendisi ve parçaları, her satır söylendiği anda belirir"
    t0 = 116.; r = Gor(t0, sure + GEC); Y = 1100; A, B = C['r_robot1'][2], C['r_robot2'][2]
    L = [(A[1][1], '4 wheels', 'one motor each'), (A[3][1], '360° camera', 'Ricoh Theta S'), (B[0][1], 'Arduino Uno', 'controls the motors'), (B[1][1], 'Jetson Nano', 'sends the live video')]
    def f(i, t):
        en = 1.02 - .1 * float(yum(t / sure)); im = bos(); im.paste(pil(kusbak(r, t0 + t, DW, Y, en, .56)), (0, 0)); d = ImageDraw.Draw(im); q = DW / en
        for b, m, a in L:
            j = [x[1] for x in L].index(m); u = float(yum((t - b) / .4)); y = 1262 + j * 112
            if u > 0: yaz(d, (80, y), m, 68, karis(VURGU, u), 'SemiBold', 'lm'); yaz(d, (1000, y), a, 52, karis(BEYAZ, u), 'Medium', 'rm')
            if u > 0 and j < 3: d.line((80, y + 56, 1000, y + 56), fill=karis((52, 54, 62), u), width=2)
        altyazi(im, C, t, Y); return im
    return f
def s_kamera(sure, C):
    "ham kare: iki balık gözü, dik çevrilmiş ve alt alta"
    t0 = 119.; g = Gor(t0, sure + GEC); B = 900; m = Image.new('L', (B * 2, B * 2), 0); ImageDraw.Draw(m).ellipse((8, 8, B * 2 - 8, B * 2 - 8), fill=255); m = m.resize((B, B), Image.LANCZOS)
    def f(i, t):
        a = g.A.R[g.no(t0 + t)][1][:640]; im = bos()
        for j, (x, y) in enumerate(((90, 90), (90, 1000))): p = cv2.rotate(a[:, j * 640:j * 640 + 640], (cv2.ROTATE_90_CLOCKWISE, cv2.ROTATE_90_COUNTERCLOCKWISE)[j]); im.paste(pil(cv2.resize(p, (B, B), interpolation=cv2.INTER_CUBIC)), (x, y), m)
        altyazi(im, C, t, 995); return im
    return f
def tekerler(im, r, tt, v, Y, en, orta, boy):
    im.paste(pil(kusbak(r, tt, DW, Y, en, orta)), (0, 0)); d = ImageDraw.Draw(im); q = DW / en
    for x, k in zip((-.27, .27), v): ok_yukari(d, DW / 2 + x * q, Y * orta + .1 * q, k * boy)
def s_surus(sure, C):
    "üstte gerçek robot ve tekerleklerine giden komut, altta aynı anda oyun"
    t0 = 76.5; g = Dikey(t0, sure); r = Gor(t0, sure + GEC); Y = 850; K = komut()
    def f(i, t):
        im = bos(); u = float(yum((t - C['r_surus1'][2][3][1]) / .4)); tekerler(im, r, t0 + t, [k * u for k in K(t0 + t)], Y, 1.2, .6, 330) if u > 0 else im.paste(pil(kusbak(r, t0 + t, DW, Y, 1.2, .6)), (0, 0)); im.paste(pil(g.kare(g.no(t0 + t), hud=0)[Y + 8:]), (0, Y + 8)); altyazi(im, C, t, Y + 4); return im
    return f
def s_teker(sure, C):
    "üç andan: iki taraf eşit güçte düz gidiş, tek taraf hızlıyken dönüş, komut kesilince duruş. Oklar ve çubuklar söylendiği anda belirir"
    tk, tu = C['r_teker1'][1] - .1, C['r_teker3'][0] - .3; AN = ((-169.55, 0.), (463., tk), (166., tu)); US = (tk, tu - tk, sure - tu); G_ = [Gor(a - .1, u + GEC + .4) for (a, _), u in zip(AN, US)]; bas_ = C['r_teker1'][2][1][1] - .1; Y = 1150; K = komut(); P, _ = konum_yukle(); H = []
    for (a, _), u in zip(AN, US): T = np.arange(a - 1, a + u + 2, 1 / 15); x, z = (np.interp(T, P[:, 0], P[:, j]) for j in (1, 2)); w = np.exp(-.5 * (np.arange(-8, 9) / 3.) ** 2); H.append((T, np.convolve(np.pad(np.hypot(np.gradient(x), np.gradient(z)) * 15, 8, 'edge'), w / w.sum(), 'valid')))
    def tek(j, t):
        tt = AN[j][0] + t - AN[j][1]; im = bos(); u = float(yum((t - bas_) / .35)) * (1 - float(yum((t - tk + .25) / .3))) + float(yum((t - C['r_teker2'][0]) / .3)); v = [k * u for k in K(tt)]; tekerler(im, G_[j], tt, v, Y, 1.2, .56, 420); d = ImageDraw.Draw(im)
        for i, m in enumerate(('Left wheels', 'Right wheels')):
            y = 1300 + i * 104; yaz(d, (80, y), m, 56, BEYAZ, 'Medium', 'lm'); d.rounded_rectangle((430, y - 20, 1000, y + 20), 20, fill=KOYU); e = 570 * max(0, min(1, v[i]))
            if e > 8: d.rounded_rectangle((430, y - 20, 430 + max(40, e), y + 20), 20, fill=VURGU)
        yaz(d, (80, 1525), 'Speed', 56, BEYAZ, 'Medium', 'lm'); yaz(d, (430, 1525), f'{float(np.interp(tt, *H[j])):.1f} m/s', 84, BEYAZ, 'SemiBold', 'lm'); return im
    def f(i, t):
        j = 0 if t < tu else 1; u = float(np.clip((t - (tk, tu)[j]) / .3, 0, 1)); im = tek(j, t) if u == 0 else tek(j + 1, t) if u == 1 else Image.blend(tek(j, t), tek(j + 1, t), u); altyazi(im, C, t, Y); return im
    return f
def s_odo(sure, C):
    "zeminin robotun altından kayışı ve bundan süren konum. Alt yarı işaret sahnesinin devamıdır"
    t0 = ISARET_T + dzaman()['isaret'][0]; g = Gor(t0 - .4, sure + GEC + .4); Y, en, orta = 960, 1.5, .55; pl = Plan((60, 1050, 960, 480)); bul = isaret_bul(g.A.R, pl.I); st = {}
    def iz(k):
        if st.get('k') == k: return st['c']
        a, b = [cv2.cvtColor(np_(ornek(g.A.kare(j), st.setdefault('P', yer())) ), cv2.COLOR_BGR2GRAY) for j in (max(0, k - 3), k)]; m = np.full(a.shape, 255, np.uint8); o = DW / en; cx, cy = DW / 2, Y * orta; m[int(cy - .4 * o):, int(cx - .42 * o):int(cx + .42 * o)] = 0; m[:20] = 0; m[-90:, 200:-200] = 0; a, b = [cv2.createCLAHE(6., (6, 6)).apply(cv2.GaussianBlur(q, (0, 0), 1.5)) for q in (a, b)]
        q = cv2.goodFeaturesToTrack(a, 90, .003, 62, mask=m); c = []
        if q is not None: p, u, _ = cv2.calcOpticalFlowPyrLK(a, b, q, None, winSize=(41, 41), maxLevel=4); e, w, _ = cv2.calcOpticalFlowPyrLK(b, a, p, None, winSize=(41, 41), maxLevel=4); c = [(x[0], y[0]) for x, y, s1, s2, z in zip(q, p, u, w, e) if s1[0] and s2[0] and np.hypot(*(x - z)[0]) < 2.5]
        if len(c) > 4: H_, ic = cv2.estimateAffinePartial2D(np.array([x for x, _ in c]), np.array([y for _, y in c]), ransacReprojThreshold=5.); c = [x for x, o_ in zip(c, ic[:, 0]) if o_]
        st.update(k=k, c=c); return c
    def yer(): v, u = torch.meshgrid(torch.arange(Y, device=D) + .5, torch.arange(DW, device=D) + .5, indexing='ij'); o = en / DW; x, z = (u - DW / 2) * o, -(v - Y * orta) * o; return torch.stack([x, torch.full_like(x, -YUK), z], -1)
    def f(i, t):
        tt = t0 + t; k = g.no(tt); im = bos(); im.paste(pil(kusbak(g, tt, DW, Y, en, orta)), (0, 0)); d = ImageDraw.Draw(im)
        for a, b in iz(k): d.line((*a, *b), fill=VURGU, width=7); d.ellipse((b[0] - 10, b[1] - 10, b[0] + 10, b[1] + 10), fill=VURGU)
        x, z, _ = pl.poz(tt); pl.ciz(d, tt, bul[k]); yaz(d, (60, 1604), 'Robot position', 50, GRI, 'Medium', 'lm')
        for j, (h, v) in enumerate((('x', x), ('z', z))): yaz(d, (440 + j * 310, 1604), h, 60, GRI, 'Medium', 'lm'); yaz(d, (700 + j * 310, 1604), eksi(v) + ' m', 74, BEYAZ, 'SemiBold', 'rm')
        altyazi(im, C, t, 970); return im
    return f
ISARET_T = 97.4               # önde duran işaretin yaklaşıp yandan geçtiği an
def s_isaret(sure, C): return isaret_sahne(sure, C)
def isaret_sahne(sure, C, xyz=False):
    "C verilmezse altyazıyı çağıran koyar. xyz: işaretlerin yeri de yazılır"
    t0 = ISARET_T; g = Gor(t0, sure + GEC); IH, IF, IE = 960, 78., -7.; pl = Plan((60, 1050, 960, 480)); bul = isaret_bul(g.A.R, pl.I); F = DW / 2 / np.tan(np.radians(IF / 2)); fark = lambda a, b: (a - b + 180) % 360 - 180
    for n in pl.I:                                     # robot dönerken kaçan kareler: işaret odada durur, yönü robotun dönüşü çıkarılarak doldurulur
        q = [k for k in range(len(bul)) if n in bul[k]]; yon = lambda k: np.array([g.poz(k)[2], 0.])
        for a, b in zip(q, q[1:]):
            if 1 < b - a <= 24:
                A = bul[a][n] + yon(a); u = bul[b][n] + yon(b) - A; u[:, 0] = fark(u[:, 0], 0)
                for k in range(a + 1, b): bul[k][n] = A + u * (k - a) / (b - a) - yon(k)
    def f(i, t):
        tt = t0 + t; im = bos(); im.paste(pil(g.duz(tt, egim=IE, fov=IF, w=DW, h=IH)), (0, 0)); k = g.no(tt); don = g.A.goz(tt)[3] - g.poz(k)[2]; x, z, _ = pl.poz(tt); d = ImageDraw.Draw(im); son = []; boy = {}
        for n, v in bul[k].items():
            az, el = np.radians(fark(v[:, 0], don)), np.radians(v[:, 1])
            if np.abs(az).max() > np.radians(IF / 2 + 3): continue
            p = np.stack([np.sin(az) * np.cos(el), np.sin(el), np.cos(az) * np.cos(el)], 1) @ don_(0, IE); q = np.stack([DW / 2 + F * p[:, 0] / p[:, 2], IH / 2 - F * p[:, 1] / p[:, 2]], 1); m = q.mean(0); q = m + (q - m) * 1.35; q = [tuple(a) for a in q]; d.line(q + q[:2], fill=VURGU, width=7, joint='curve'); son.append((m[0], min(a[1] for a in q), n)); boy[n] = max(a[1] for a in q) - min(a[1] for a in q)
        for cx, y, n in son:
            m = f'Marker {n}'; e = pl.I[n]
            if xyz: m2 = f'x {eksi(e[0], 1)}  y {eksi(e[1], 1)}  z {eksi(e[2], 1)} m'; w = d.textlength(m2, font=font(46)) + 40; lx = min(DW - w - 20, max(20, cx - w / 2)); y += 150 + boy[n]; kutu(im, (lx, y - 134, lx + w, y - 16), a=.84, k=10); d = ImageDraw.Draw(im); yaz(d, (lx + 20, y - 104), m, 46, VURGU, 'SemiBold', 'lm'); yaz(d, (lx + 20, y - 48), m2, 46, BEYAZ, 'SemiBold', 'lm'); continue
            w = d.textlength(m, font=font(46)) + 36; lx = min(DW - w - 20, max(20, cx - w / 2)); kutu(im, (lx, y - 84, lx + w, y - 16), a=.84, k=10); yaz(ImageDraw.Draw(im), (lx + w / 2, y - 51), m, 46, VURGU, 'SemiBold', 'mm')
        d = ImageDraw.Draw(im); pl.ciz(d, tt, bul[k]); yaz(d, (60, 1604), 'Robot position', 50, GRI, 'Medium', 'lm')
        for j, (h, v) in enumerate((('x', x), ('z', z))): yaz(d, (440 + j * 310, 1604), h, 60, GRI, 'Medium', 'lm'); yaz(d, (700 + j * 310, 1604), eksi(v) + ' m', 74, BEYAZ, 'SemiBold', 'rm')
        if C: altyazi(im, C, t, 970)
        return im
    return f
class Zemin:
    """derinlik modelinin bulduğu açık zemin, uygulamadaki gibi karelerden biriktirilip odaya sabit bir haritaya yazılır: kenarı kareden kareye oynamaz.
    Her karede her yönde zeminin bittiği yer (zemin_siniri) oy verir, gösterirken göz yerinden dışarı doğru ilk dolu hücrede biter"""
    H, X0, Z0, N, UZAK = .05, -8., -4., 280, 5.
    def __init__(s, g, t0, sure, kf):
        from derinlik import ters, zemin_siniri
        bos_, dolu = np.zeros((s.N, s.N), np.float32), np.zeros((s.N, s.N), np.float32); tk = np.tan(np.radians(kf / 2)); u = ((np.arange(256) + .5) / 128 - 1) * tk; adim = np.arange(.3, s.UZAK + .6, .04)
        for n in range(g.no(t0), g.no(t0 + sure), 4):
            r = g.p[n]; e = np.radians(r['egim']); a = np.radians(r['bak'] + r['ek']); y = zemin_siniri(ters(g.A.cek(r['t'], r['x'], r['z'], r['bak'] + r['ek'], r['egim'], kf, w=960, h=960, net=0)), float(r['egim']), kf, 960, 960)
            v = (y * 2 - 1) * tk; asa, il = np.sin(e) + v * np.cos(e), np.cos(e) - v * np.sin(e); b = YUK / np.maximum(asa, 1e-3) * np.hypot(u, il); X, Z = np.cos(a) * u + np.sin(a) * il, np.cos(a) * il - np.sin(a) * u; h = np.hypot(X, Z); X, Z = X / h, Z / h; ag = 1 / (1 + adim)
            ix, iz = ((r['x'] + X[:, None] * adim - s.X0) / s.H).astype(int), ((r['z'] + Z[:, None] * adim - s.Z0) / s.H).astype(int); ic = (ix >= 0) & (iz >= 0) & (ix < s.N) & (iz < s.N); W_ = np.broadcast_to(ag, ix.shape)
            for D_, m in ((bos_, adim < np.minimum(b, s.UZAK)[:, None]), (dolu, (adim >= b[:, None]) & (adim < b[:, None] + .35))): m = m & ic; np.add.at(D_, (iz[m], ix[m]), W_[m])
        q = lambda a: cv2.GaussianBlur(a, (0, 0), 1.6); s.var = q(bos_) + q(dolu); s.o = (q(dolu) + .02) / (s.var + .04)
    def sinir(s, r, w=DW, h=DH):
        "her sütunda zeminin bittiği satır (piksel) ve oradaki uzaklık"
        F = w / 2 / np.tan(np.radians(r['fov'] / 2)); e, a = np.radians(r['egim']), np.radians(r['bak'] + r['ek']); u = (np.linspace(0, w, 271) - w / 2) / F; il = np.cos(e) + .1 * np.sin(-e); X, Z = np.cos(a) * u + np.sin(a) * il, np.cos(a) * il - np.sin(a) * u; adim = np.arange(.4, s.UZAK, .02); k = adim / np.hypot(u, il)[:, None]
        o = cv2.remap(s.o, ((r['x'] + X[:, None] * k - s.X0) / s.H - .5).astype(np.float32), ((r['z'] + Z[:, None] * k - s.Z0) / s.H - .5).astype(np.float32), cv2.INTER_LINEAR, borderValue=1.); dl = o > .5; b = np.where(dl.any(1), adim[dl.argmax(1)], s.UZAK); b = cv2.GaussianBlur(cv2.medianBlur(b.astype(np.float32)[None], 5), (0, 0), 2.)[0]
        y = h / 2 + F * np.tan(np.arctan(YUK * np.hypot(u, 1) / b) - e); return np.interp(np.arange(w) + .5, np.linspace(0, w, 271), y)
    def ciz(s, im, r, yari, guc):
        "zemini ve üstündeki 25 cm'lik kareleri çizer. yari: robottan dışarı açılan dairenin yarıçapı (m)"
        h, w = im.shape[:2]; y = torch.tensor(s.sinir(r), device=D, dtype=torch.float32); F = w / 2 / np.tan(np.radians(r['fov'] / 2)); R = torch.tensor(don_(r['bak'] + r['ek'], r['egim']), device=D, dtype=torch.float32); v, u = torch.meshgrid(torch.arange(h, device=D) + .5, torch.arange(w, device=D) + .5, indexing='ij'); q = torch.stack([(u - w / 2) / F, -(v - h / 2) / F, torch.ones_like(u)], -1) @ R.T; k = YUK / (-q[..., 1]).clamp(min=1e-4); X, Z = q[..., 0] * k, q[..., 2] * k; m = torch.hypot(X, Z)
        alan = ((v - y[None]) / 10).clamp(0, 1) * ((yari - m) / .12).clamp(0, 1); c = torch.zeros_like(u)
        for P, o in ((X, r['x']), (Z, r['z'])):         # çizgi her yönde aynı kalınlıkta: bir pikselin yerde kaç metre ettiğine bölünür
            g_ = torch.hypot(torch.diff(P, dim=1, append=P[:, -1:]), torch.diff(P, dim=0, append=P[-1:])).clamp(min=1e-4); f = ((P + o) / .25 + .5) % 1 - .5; c = torch.maximum(c, (2.1 - f.abs() * .25 / g_).clamp(0, 1) * (.045 / g_).clamp(0, 1))
        halka_ = (1 - ((m - yari).abs() / (.05 + .03 * m))).clamp(0, 1) * ((v - y[None]) / 10).clamp(0, 1); a = ((.26 * alan + .5 * alan * c + .7 * halka_) * guc).clamp(0, .9)[..., None]; t = torch.from_numpy(im).to(D).float(); return (t * (1 - a) + torch.tensor([120., 225., 90.], device=D) * a).clamp(0, 255).byte().cpu().numpy(), ((yari - m) / .12).clamp(0, 1).cpu().numpy()
def s_derin(sure, C):
    "derinlik modelinin işi: açık zemini bulmak ve pisti oraya çizmek. Model kare bir görünümde çalışır, ortasından dikey pay alınır"
    t0 = tek_bas('derin'); P1, P2 = C['d_derin1'][2], C['d_derin2'][2]; return derin_sahne(sure, C, t0, Dikey(t0, sure, 'dikey_son'), P1[2][1] - .1, P2[1][1] - .35, P2[2][1] + .15)
def derin_sahne(sure, C, t0, g, b1, b2, b4):
    from derinlik import ters
    st = {}; X = (DH - DW) // 2; KF = float(np.degrees(2 * np.arctan(np.tan(np.radians(FOV / 2)) * DH / DW))); zem = Zemin(g, t0 + b2 - 2., sure - b2 + 2., KF)
    def f(i, t):
        tt = t0 + t; n = g.no(tt); r = g.p[n].copy(); r['t'] = tt if tt < g.p['t'][0] else r['t']; a = g.A.cek(r['t'], r['x'], r['z'], r['bak'] + r['ek'], r['egim'], r['fov'], w=DW, h=DH, net=g.net); y1 = int(DH * (1 - yum((t - b1) / 1.1))); u = float(np.clip((t - b2) / 1.9, 0, 1)); u = u * u * (3 - 2 * u); yari = .3 + 6. * u ** 1.6; s4 = float(yum((t - b4) / .8)); o = a
        if s4 > 0: o = g.koy(a, (g.oku('ar', n), s4), (g.oku('hud', n), s4))
        ic = None
        if t > b2 and s4 < 1: o, ic = zem.ciz(o, r, yari, 1 - s4)
        if y1 < DH and u < 1:
            d = ters(g.A.cek(r['t'], r['x'], r['z'], r['bak'] + r['ek'], float(r['egim']), KF, w=960, h=960, net=0)); d = d if 'd' not in st else .5 * st['d'] + .5 * d; st['d'] = d; k = (np.percentile(d, 1), np.percentile(d, 97)); q = st['q'] = k if 'q' not in st else tuple(.9 * x + .1 * y for x, y in zip(st['q'], k))
            c = np.clip((cv2.resize(d.astype(np.float32), (DH, DH), interpolation=cv2.INTER_CUBIC)[:, X:X + DW] - q[0]) / (q[1] - q[0]), 0, 1) ** .6; c = cv2.applyColorMap((c * 245).astype(np.uint8), cv2.COLORMAP_INFERNO); m = np.zeros((DH, DW), np.float32); m[y1:] = 1
            if ic is not None: m *= (1 - ic) * (1 - float(yum((u - .45) / .5)))      # daire açıldıkça derinlik görüntüsü çekilir
            o = (o * (1 - m[..., None]) + c * m[..., None]).astype(np.uint8)
            if 0 < y1 < DH: o[max(0, y1 - 3):y1 + 3] = VURGU[::-1]
        im = pil(o)
        if C: altyazi(im, C, t)
        return im
    return f
def s_yaris(sure, C):
    "ilk cümle sürerken gerçek robotun aynı andaki hâli küçük pencerede"
    t0 = tek_bas('yaris'); g = Dikey(t0, sure, 'dikey_son'); b, e = .9, C['d_yaris1'][1] + .2; r = Gor(t0, e + 1.); PW, PH = 330, 400; m = Image.new('L', (PW * 2, PH * 2), 0); ImageDraw.Draw(m).rounded_rectangle((0, 0, PW * 2 - 1, PH * 2 - 1), 36, fill=255); m = m.resize((PW, PH), Image.LANCZOS)
    def f(i, t):
        im = pil(g.kare(g.no(t0 + t))); k = float(np.clip(min(t - 1.2, 6.2 - t) / .3, 0, 1))
        if k > 0: a = im.copy(); kayit_notu(a); im = Image.blend(im, a, k)
        u = float(np.clip(min(t - b, e - t) / .35, 0, 1))
        if u > 0: a = im.copy(); ImageDraw.Draw(a).rounded_rectangle((DW - PW - 46, 554, DW - 34, 560 + PH + 6), 22, fill=BEYAZ); a.paste(pil(kusbak(r, t0 + t, PW, PH, 1.1, .56)), (DW - PW - 40, 560), m); not_(a, 'The real robot', 560 + PH - 74, DW - 40 - PW / 2); im = Image.blend(im, a, u)
        altyazi(im, C, t); return im
    return f
def s_kapanis(sure, C):
    "yarış sürerken son cümle, sonra görüntü yumuşakça bulanır ve künye üstünde belirir"
    t0 = tek_bas('kapanis'); g = Dikey(t0, sure, 'dikey_son'); b = C['d_kapanis'][1] + .1; K = Image.new('RGBA', (DW, DH), (0, 0, 0, 0)); logo = Image.new('RGB', (150, 150)); logo_koy(logo, 0, 0, 150); d = ImageDraw.Draw(K); yaz(d, (DW / 2, 700), 'Augmented Reality-Supported', 91, BEYAZ, 'SemiBold', 'mm'); yaz(d, (DW / 2, 802), 'Mobile Robot Game', 91, VURGU, 'SemiBold', 'mm')
    m = Image.new('L', (600, 600), 0); ImageDraw.Draw(m).ellipse((6, 6, 593, 593), fill=255); K.paste(logo, (DW // 2 - 75, 910), m.resize((150, 150), Image.LANCZOS)); d = ImageDraw.Draw(K); yaz(d, (DW / 2, 1112), 'Yıldız Technical University', 52, BEYAZ, 'SemiBold', 'mm'); yaz(d, (DW / 2, 1170), 'Department of Computer Engineering', 42, GRI, 'Medium', 'mm')
    for x, y, a, c in ((330, 1290, 'Bilal Efe Uysal', 'Student'), (750, 1290, 'İsa Koçan', 'Student'), (540, 1420, 'Asst. Prof. Dr. Furkan Çakmak', 'Advisor')): yaz(d, (x, y), a, 48, BEYAZ, 'SemiBold', 'mm'); yaz(d, (x, y + 50), c, 38, GRI, 'Medium', 'mm')
    def f(i, t):
        o = g.kare(g.no(t0 + t)); k = float(yum((t - b) / 1.2))
        if k > 0: u = cv2.GaussianBlur(cv2.resize(o, (DW // 4, DH // 4), interpolation=cv2.INTER_AREA), (0, 0), .3 + 9 * k); u = cv2.resize(u, (DW, DH), interpolation=cv2.INTER_CUBIC).astype(np.float32) * (1 - .68 * k); q = min(1., k * 4); o = (o * (1 - q) + u * q).clip(0, 255).astype(np.uint8)
        im = pil(o); a = float(yum((t - b - .5) / .9))
        if a > 0: x = K.copy(); x.putalpha(K.getchannel('A').point(lambda v: int(v * a))); im.paste(x, (0, 0), x)
        altyazi(im, C, t); return im
    return f
def dciz(ad):
    cv2.setNumThreads(3); sure, C = dzaman()[ad]; f = globals()['s_' + ad](sure, C); n = round((sure + (GEC if ad != DSIRA[-1] else 0)) * FPS)      # sonraki sahneye geçiş payı
    p = subprocess.Popen(['ffmpeg', '-v', 'error', '-y', '-f', 'rawvideo', '-pix_fmt', 'rgb24', '-s', f'{DW}x{DH}', '-r', str(FPS), '-i', '-', '-vf', 'scale=out_color_matrix=bt709:out_range=tv', '-c:v', 'libx264', '-preset', 'medium', '-crf', '16', '-pix_fmt', 'yuv420p', '-colorspace', 'bt709', '-color_primaries', 'bt709', '-color_trc', 'bt709', '-threads', '3', f'{ARA}/v_{ad}.mp4'], stdin=subprocess.PIPE)
    for i in range(n): p.stdin.write(np.asarray(f(i, i / FPS)).tobytes())
    p.stdin.close(); print(ad, 'tamam' if p.wait() == 0 else 'HATA', n, flush=True)
if __name__ == '__main__':
    Z = dzaman()
    if sys.argv[3] == 'onizle':
        ad = sys.argv[4]; sure, C = Z[ad]; f = globals()['s_' + ad](sure, C); print(ad, 'süre', round(sure, 2), {k: [(p, round(a, 2)) for p, a in v[2]] for k, v in C.items()}); I = [cv2.resize(cv2.cvtColor(np.asarray(f(round(float(x) * FPS), float(x))), cv2.COLOR_RGB2BGR), (540, 960), interpolation=cv2.INTER_AREA) for x in sys.argv[5:]]; cv2.imwrite(f'{ARA}/dv_{ad}.jpg', np.hstack(I)); sys.exit()
    kuyruk = [s for s in DSIRA if not sys.argv[4:] or s in sys.argv[4:]]; calis = []; print({s: round(v[0], 2) for s, v in Z.items()}, 'toplam', round(sum(v[0] for v in Z.values()), 2), flush=True)
    while kuyruk or calis:
        calis = [p for p in calis if p.is_alive()]
        while kuyruk and len(calis) < int(os.environ.get('KAC', 2)): p = Process(target=dciz, args=(kuyruk.pop(0),)); p.start(); calis.append(p)
        if calis: calis[0].join(.2)
