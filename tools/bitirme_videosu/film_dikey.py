"""Dikey (reels) tanıtım videosu: 1080x1920, 30 fps, İngilizce seslendirme ve altyazı. Görüntüler yatay videoyla aynı kayıttan, kadraj dikeye göre yeniden çizilir.
Önce plan_dikey.py, sonra AROBOT_SHOT_BOYUT=dikey oyunu_ciz.sh <ara>/dikey, seslendirme ve <ses>/kelime.json gerekir.
  python tools/bitirme_videosu/film_dikey.py <ara> <ses klasörü> ciz [sahne ...]          sahneleri ara/v_<sahne>.mp4 olarak çizer
  python tools/bitirme_videosu/film_dikey.py <ara> <ses klasörü> onizle <sahne> <sn> ...  seçilen anları ara/dv_<sahne>.jpg olarak yazar"""
import json
from film import *
import metin_dikey
from plan_dikey import FOV, egim as egimi
DW, DH = 1080, 1920; YAZI_Y = 440            # altyazı üst üçte birde: telefonda alttaki ve sağdaki düğmelerin altında kalmaz
DSIRA = ['acilis', 'surus', 'kamera', 'isaret', 'derin', 'yaris', 'sonuc', 'kapanis']
SON = dict(acilis=1.5, surus=.45, kamera=.75, isaret=.7, derin=.9, sonuc=.8, kapanis=1.9); SABIT = dict(yaris=11.2); K1 = 5.; YER = {'d_yaris2': K1 + .35}
KEL = json.load(open(SESK + '/kelime.json')) if os.path.exists(SESK + '/kelime.json') else {}
def dzaman():
    "sahne süreleri, cümle yerleri ve altyazı parçalarının söylendiği anlar"
    Z = {}
    for s in DSIRA:
        t = 0.; C = {}
        for ad, sah, m, bos in metin_dikey.METIN:
            if sah != s: continue
            with wave.open(f'{SESK}/parca/{ad}.wav') as w: u = w.getnframes() / w.getframerate()
            b = YER.get(ad, t + bos); P = [p.strip() for p in m.split('|')]; k = [x for x in KEL[ad] if x[0][0] not in ".'"]; n = np.cumsum([0] + [len(p.split()) for p in P]); C[ad] = (b, b + u, [(p, b + (k[min(len(k) - 1, round(n[j] * len(k) / n[-1]))][1] if j else 0.)) for j, p in enumerate(P)]); t = b + u
        L = list(C.items())                             # kısa susmalarda yazı yanıp sönmez, ilk sahnede yazı ilk karede vardır
        for (a, (b, e, P)), (_, (b2, _, _)) in zip(L, L[1:]): C[a] = (b, b2 - .3 if b2 - e < .9 else e, P)
        if s == 'acilis': a, (b, e, P) = L[0]; C[a] = (b, C[a][1], [(P[0][0], 0.)] + P[1:])
        Z[s] = (SABIT.get(s, round((t + SON.get(s, .5)) * FPS) / FPS), C)
    return Z
def altyazi(im, C, t, y=YAZI_Y, atla=()):
    for ad, (b, s, P) in C.items():
        for j, (p, a) in enumerate(P):
            if (ad, j) not in atla and a <= t < (P[j + 1][1] if j + 1 < len(P) else s + .3):
                d = ImageDraw.Draw(im); w = d.textlength(p, font=font(88)); kutu(im, (DW / 2 - w / 2 - 36, y - 64, DW / 2 + w / 2 + 36, y + 64), a=.78, k=18); yaz(ImageDraw.Draw(im), (DW / 2, y - 2), p, 88, BEYAZ, 'SemiBold', 'mm'); return
def kayit_notu(im): m = 'Recorded drive, replayed in the app'; w = ImageDraw.Draw(im).textlength(m, font=font(36, 'Medium')); kutu(im, (DW / 2 - w / 2 - 20, 282, DW / 2 + w / 2 + 20, 340), a=.6, k=10); yaz(ImageDraw.Draw(im), (DW / 2, 310), m, 36, BEYAZ, 'Medium', 'mm')
def bos(): return Image.new('RGB', (DW, DH), ZEMIN)
class Dikey(Birlestir):
    def __init__(s, t0, sure): super().__init__(ARA, t0, t0 + sure + .1); s.p = np.genfromtxt(ARA + '/dikey/plan.csv', delimiter=',', names=True); s.d = ARA + '/dikey'
    def arka(s, i, w=DW, h=DH): return super().arka(i, w, h)
    def oku(s, tur, i):
        "göstergelerin yalnız orta bölümü kalır (GO!, isim etiketleri): köşedekiler dikeyde çok küçük ve telefonun düğmeleri altında"
        a = super().oku(tur, i)
        if tur == 'hud': a[:560] = 0; a[1560:] = 0
        return a
def kusbak(g, tt, w, h, en, orta=.6):
    "robotun kendisi, yukarıdan"
    i = g.no(tt); v, u = torch.meshgrid(torch.arange(h, device=D) + .5, torch.arange(w, device=D) + .5, indexing='ij'); o = en / w; x, z = (u - w / 2) * o, -(v - h * orta) * o; c = ornek(g.A.kare(i), torch.stack([x, torch.full_like(x, -YUK), z], -1)); return np_(c + .3 * (c - bulanik(c, 1.6)))

def s_acilis(sure, C):
    kalk = 87.7; t0 = kalk - C['d_acilis2'][0] - .1; g = Dikey(t0, sure)
    def f(i, t): tt = t0 + t; im = pil(g.kare(g.no(tt), ar=float(yum((tt - kalk) / .2)) if tt > kalk else 0, hud=0)); altyazi(im, C, t); return im
    return f
def s_surus(sure, C):
    t0 = 78.6; g = Dikey(t0, sure); r = Gor(t0, sure); Y = 790
    def f(i, t):
        im = bos(); im.paste(pil(kusbak(r, t0 + t, DW, Y, 1.35, .6)), (0, 0)); im.paste(pil(g.kare(g.no(t0 + t), hud=0)[Y + 8:]), (0, Y + 8)); altyazi(im, C, t, Y + 4); return im
    return f
def s_kamera(sure, C):
    t0 = 119.; b = C['d_kamera2'][0] - .1; g = Gor(t0, sure); B = 940; m = Image.new('L', (B, B), 0); ImageDraw.Draw(m).ellipse((4, 4, B - 5, B - 5), fill=255)
    def f(i, t):
        if t < b:                                      # iki mercek alt alta, dik çevrilmiş
            im = bos(); a = g.A.R[g.no(t0 + t)][1]; u = np.zeros((640, 1280, 3), np.uint8); u[:] = a[:640]; k = float(yum(t / .5))
            for j, (p, don) in enumerate(((u[:, :640], cv2.ROTATE_90_CLOCKWISE), (u[:, 640:], cv2.ROTATE_90_COUNTERCLOCKWISE))): im.paste(pil(cv2.resize(cv2.rotate(p, don), (B, B), interpolation=cv2.INTER_CUBIC)), ((DW - B) // 2, 14 + j * (DH - B - 28)), m)
            altyazi(im, C, t, DH // 2); return im
        ek_ = 185 * float(yum((t - b - .1) / (sure - b - .2))); im = pil(g.duz(t0 + t, ek=ek_, egim=-9., fov=FOV, w=DW, h=DH)); pw, ph, x0, y0 = 960, 170, 60, 250; im.paste(pil(np_(g.pano(t0 + t, pw, ph, 34, -30, ek=92))), (x0, y0)); d = ImageDraw.Draw(im); d.rectangle((x0 - 3, y0 - 3, x0 + pw + 2, y0 + ph + 2), outline=BEYAZ, width=3)
        xm = x0 + pw / 2 + (ek_ - 92) / 360 * pw; e = FOV / 720 * pw; d.rectangle((max(x0, xm - e), y0 + 6, min(x0 + pw, xm + e), y0 + ph - 7), outline=VURGU, width=6); altyazi(im, C, t, 540); return im
    return f
ISARET_T = 97.9               # önde duran işaretin yaklaşıp yandan geçtiği an
def s_isaret(sure, C):
    t0 = ISARET_T; g = Gor(t0, sure); IH, IF, IE = 960, 78., -7.; pl = Plan((60, 1050, 960, 480)); bul = isaret_bul(g.A.R, pl.I); F = DW / 2 / np.tan(np.radians(IF / 2)); fark = lambda a, b: (a - b + 180) % 360 - 180
    for n in pl.I:                                     # robot dönerken kaçan kareler: işaret odada durur, yönü robotun dönüşü çıkarılarak doldurulur
        q = [k for k in range(len(bul)) if n in bul[k]]; yon = lambda k: np.array([g.poz(k)[2], 0.])
        for a, b in zip(q, q[1:]):
            if 1 < b - a <= 24:
                A = bul[a][n] + yon(a); u = bul[b][n] + yon(b) - A; u[:, 0] = fark(u[:, 0], 0)
                for k in range(a + 1, b): bul[k][n] = A + u * (k - a) / (b - a) - yon(k)
    def f(i, t):
        tt = t0 + t; im = bos(); im.paste(pil(g.duz(tt, egim=IE, fov=IF, w=DW, h=IH)), (0, 0)); k = g.no(tt); don = g.A.goz(tt)[3] - g.poz(k)[2]; x, z, _ = pl.poz(tt); d = ImageDraw.Draw(im); son = []
        for n, v in bul[k].items():
            az, el = np.radians(fark(v[:, 0], don)), np.radians(v[:, 1])
            if np.abs(az).max() > np.radians(IF / 2 + 3): continue
            p = np.stack([np.sin(az) * np.cos(el), np.sin(el), np.cos(az) * np.cos(el)], 1) @ don_(0, IE); q = np.stack([DW / 2 + F * p[:, 0] / p[:, 2], IH / 2 - F * p[:, 1] / p[:, 2]], 1); m = q.mean(0); q = m + (q - m) * 1.35; q = [tuple(a) for a in q]; d.line(q + q[:2], fill=VURGU, width=7, joint='curve'); son.append((m[0], min(a[1] for a in q), n))
        for cx, y, n in son: m = f'Marker {n}'; w = d.textlength(m, font=font(46)) + 36; lx = min(DW - w - 20, max(20, cx - w / 2)); kutu(im, (lx, y - 84, lx + w, y - 16), a=.84, k=10); yaz(ImageDraw.Draw(im), (lx + w / 2, y - 51), m, 46, VURGU, 'SemiBold', 'mm')
        d = ImageDraw.Draw(im); pl.ciz(d, tt, bul[k]); yaz(d, (60, 1604), 'Robot position', 50, GRI, 'Medium', 'lm')
        for j, (h, v) in enumerate((('x', x), ('z', z))): yaz(d, (440 + j * 310, 1604), h, 60, GRI, 'Medium', 'lm'); yaz(d, (700 + j * 310, 1604), eksi(v) + ' m', 74, BEYAZ, 'SemiBold', 'rm')
        altyazi(im, C, t, 970); return im
    return f
def s_derin(sure, C):
    "derinlik modelinin işi: açık zemini bulmak ve oyunu gerçek zemine çizmek. Model kare bir görünümde çalışır, ortasından dikey pay alınır"
    from derinlik import ters, zemin_siniri, sinir_ortu
    t0 = 47.2; g = Dikey(t0, sure); st = {}; P2 = C['d_derin2'][2]; b2, b4 = P2[0][1] + .1, P2[1][1] + .25; X = (DH - DW) // 2; KF = float(np.degrees(2 * np.arctan(np.tan(np.radians(FOV / 2)) * DH / DW)))
    def f(i, t):
        tt = t0 + t; n = g.no(tt); r = g.p[n]; eg = float(r['egim']); a = g.arka(n); y1 = int(DH * (1 - yum((t - .35) / .8))); y2 = int(DH * (1 - yum((t - b2) / .8))); s4 = float(yum((t - b4) / .5)); o = a.copy()
        if y1 < DH and s4 < 1:
            ham_ = ters(g.A.cek(r['t'], r['x'], r['z'], r['bak'] + r['ek'], eg, KF, w=960, h=960, net=0)); yon = float(r['bak'] + r['ek']); y = zemin_siniri(ham_, eg, KF, 960, 960)
            if 's' in st: x = np.arange(len(y)); y = .78 * np.interp(x + ((yon - st['yon'] + 180) % 360 - 180) * len(y) / KF, x, st['s']) + .22 * y
            st['s'], st['yon'] = y, yon
            if y2 > 0:
                d = ham_ if 'd' not in st else .55 * st['d'] + .45 * ham_; st['d'] = d; k = (np.percentile(d, 1), np.percentile(d, 97)); q = st['q'] = k if 'q' not in st else tuple(.9 * u + .1 * v for u, v in zip(st['q'], k))
                c = np.clip((cv2.resize(d.astype(np.float32), (DH, DH), interpolation=cv2.INTER_CUBIC)[:, X:X + DW] - q[0]) / (q[1] - q[0]), 0, 1) ** .6; o[y1:y2] = cv2.applyColorMap((c * 245).astype(np.uint8), cv2.COLORMAP_INFERNO)[y1:y2]
        if y2 < DH:
            v = a.astype(np.float32)
            if s4 > 0: v = g.koy(a, (g.oku('ar', n), s4)).astype(np.float32)
            if s4 < 1: M, y = sinir_ortu(st['s'], DH, DH); M, y = M[:, X:X + DW], y[X:X + DW]; gu = .42 * (1 - s4); v = v * (1 - gu * M[..., None]) + np.array([92, 190, 66]) * gu * M[..., None]; k = np.clip(1 - abs(np.arange(DH)[:, None] - y[None]) / 5 + .5, 0, 1)[..., None] * .9 * (1 - s4); v = v * (1 - k) + np.array([110, 240, 90]) * k
            o[y2:] = v.astype(np.uint8)[y2:]
        for y in (y1, y2):
            if 0 < y < DH: o[max(0, y - 3):y + 3] = VURGU[::-1]
        im = pil(o); altyazi(im, C, t); return im
    return f
def s_yaris(sure, C):
    a, b = 45.7, 113.8; q = Dikey(a, K1); r = Dikey(b, sure - K1)
    def f(i, t):
        im = pil(q.kare(q.no(a + t)) if t < K1 else r.kare(r.no(b + t - K1)))
        if t < 4.5: kayit_notu(im)
        altyazi(im, C, t); return im
    return f
def s_sonuc(sure, C):
    t0 = 62.2; g = Dikey(t0, sure); u0 = C['d_sonuc'][2][2][1]
    def f(i, t):
        im = pil(g.kare(g.no(t0 + t), hud=0)); altyazi(im, C, t, atla={('d_sonuc', 2)}); u = float(yum((t - u0) / .25))
        if u > 0: c = im.copy(); kutu(c, (170, 270, 910, 640), a=.82, k=24); d = ImageDraw.Draw(c); yaz(d, (DW / 2, 415), '4.6 cm', 250, BEYAZ, 'SemiBold', 'mm'); yaz(d, (DW / 2, 580), 'typical position error', 56, VURGU, 'SemiBold', 'mm'); im = Image.blend(im, c, u)
        return im
    return f
def s_kapanis(sure, C):
    t0 = 119.75; g = Dikey(t0, sure); Y = 760            # yazılar üstte, oyun altta: araba bütün görünür, sonda bitişten geçer
    def f(i, t):
        im = bos(); im.paste(pil(g.kare(g.no(t0 + t), hud=0)[Y:]), (0, Y)); d = ImageDraw.Draw(im); yaz(d, (60, 222), 'Augmented Reality-Supported', 91); yaz(d, (60, 320), 'Mobile Robot Game', 91, VURGU)
        logo_koy(im, 60, 460, 108); d = ImageDraw.Draw(im); yaz(d, (196, 464), 'Yıldız Technical University', 48); yaz(d, (196, 520), 'Department of Computer Engineering', 40, GRI, 'Medium')
        for x, a, b in ((60, 'Bilal Efe Uysal', 'Student'), (375, 'İsa Koçan', 'Student'), (600, 'Asst. Prof. Dr. Furkan Çakmak', 'Advisor')): yaz(d, (x, 618), a, 40); yaz(d, (x, 666), b, 34, GRI, 'Medium')
        altyazi(im, C, t, 880); return im
    return f
def dciz(ad):
    cv2.setNumThreads(3); sure, C = dzaman()[ad]; f = globals()['s_' + ad](sure, C); n = round(sure * FPS)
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
