"""Dikey (reels) tanıtım videosu: 1080x1920, 30 fps, İngilizce seslendirme ve altyazı. Görüntüler yatay videoyla aynı kayıttan, kadraj dikeye göre yeniden çizilir.
Önce plan_dikey.py, sonra AROBOT_SHOT_BOYUT=dikey oyunu_ciz.sh <ara>/dikey, seslendirme ve <ses>/kelime.json gerekir.
  python tools/bitirme_videosu/film_dikey.py <ara> <ses klasörü> ciz [sahne ...]          sahneleri ara/v_<sahne>.mp4 olarak çizer
  python tools/bitirme_videosu/film_dikey.py <ara> <ses klasörü> onizle <sahne> <sn> ...  seçilen anları ara/dv_<sahne>.jpg olarak yazar"""
import json
from film import *
import metin_dikey
from plan_dikey import FOV, egim as egimi
DW, DH = 1080, 1920; YAZI_Y = 440            # altyazı üst üçte birde: telefonda alttaki ve sağdaki düğmelerin altında kalmaz
DSIRA = ['acilis', 'surus', 'kamera', 'isaret', 'derin', 'yaris', 'kapanis']
SON = dict(acilis=1.7, surus=.6, kamera=.9, isaret=.7, derin=2., kapanis=2.); K1 = 8.; SABIT = dict(yaris=K1 + 6.2); YER = {'d_yaris2': K1 + .35}; GEC = .3      # GEC: sahneler arası yumuşak geçiş (sn)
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
def altyazi(im, C, t, y=YAZI_Y):
    for ad, (b, s, P) in C.items():
        for j, (p, a) in enumerate(P):
            if a <= t < (P[j + 1][1] if j + 1 < len(P) else s + .3):
                d = ImageDraw.Draw(im); L = bol(d, p, 84, 860); w = max(d.textlength(x, font=font(84)) for x in L); h = 47 * len(L) + 16; kutu(im, (DW / 2 - w / 2 - 36, y - h, DW / 2 + w / 2 + 36, y + h), a=.78, k=18); d = ImageDraw.Draw(im)
                for q, x in enumerate(L): yaz(d, (DW / 2, y - 2 + 94 * (q - (len(L) - 1) / 2)), x, 84, BEYAZ, 'SemiBold', 'mm')
                return
def kayit_notu(im): m = 'Recorded drive, replayed in the app'; w = ImageDraw.Draw(im).textlength(m, font=font(36, 'Medium')); kutu(im, (DW / 2 - w / 2 - 20, 282, DW / 2 + w / 2 + 20, 340), a=.6, k=10); yaz(ImageDraw.Draw(im), (DW / 2, 310), m, 36, BEYAZ, 'Medium', 'mm')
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

def s_acilis(sure, C):
    kalk = 87.7; kt = C['d_acilis2'][2][1][1]; t0 = kalk - kt; g = Dikey(t0, sure)
    def f(i, t): tt = t0 + t; im = pil(g.kare(g.no(tt), ar=float(yum((tt - kalk) / .2)) if tt > kalk else 0, hud=0)); altyazi(im, C, t); return im
    return f
def s_surus(sure, C):
    t0 = 76.5; g = Dikey(t0, sure); r = Gor(t0, sure + GEC); Y = 790
    def f(i, t):
        im = bos(); im.paste(pil(kusbak(r, t0 + t, DW, Y, 1.35, .6)), (0, 0)); im.paste(pil(g.kare(g.no(t0 + t), hud=0)[Y + 8:]), (0, Y + 8)); altyazi(im, C, t, Y + 4); return im
    return f
def s_kamera(sure, C):
    t0 = 117.; b = C['d_kamera'][2][2][1] - .15; g = Gor(t0, sure + GEC); B = 940; m = Image.new('L', (B, B), 0); ImageDraw.Draw(m).ellipse((4, 4, B - 5, B - 5), fill=255)
    def f(i, t):
        if t < b:                                      # iki mercek alt alta, dik çevrilmiş
            im = bos(); a = g.A.R[g.no(t0 + t)][1]; u = np.zeros((640, 1280, 3), np.uint8); u[:] = a[:640]; k = float(yum(t / .5))
            for j, (p, don) in enumerate(((u[:, :640], cv2.ROTATE_90_CLOCKWISE), (u[:, 640:], cv2.ROTATE_90_COUNTERCLOCKWISE))): im.paste(pil(cv2.resize(cv2.rotate(p, don), (B, B), interpolation=cv2.INTER_CUBIC)), ((DW - B) // 2, 14 + j * (DH - B - 28)), m)
            altyazi(im, C, t, DH // 2); return im
        ek_ = 185 * float(yum((t - b - .2) / (sure - b - .4))); im = pil(g.duz(t0 + t, ek=ek_, egim=-9., fov=FOV, w=DW, h=DH)); pw, ph, x0, y0 = 960, 170, 60, 250; im.paste(pil(np_(g.pano(t0 + t, pw, ph, 34, -30, ek=92))), (x0, y0)); d = ImageDraw.Draw(im); d.rectangle((x0 - 3, y0 - 3, x0 + pw + 2, y0 + ph + 2), outline=BEYAZ, width=3)
        xm = x0 + pw / 2 + (ek_ - 92) / 360 * pw; e = FOV / 720 * pw; d.rectangle((max(x0, xm - e), y0 + 6, min(x0 + pw, xm + e), y0 + ph - 7), outline=VURGU, width=6); altyazi(im, C, t, 540); return im
    return f
ISARET_T = 97.4               # önde duran işaretin yaklaşıp yandan geçtiği an
def s_isaret(sure, C):
    t0 = ISARET_T; g = Gor(t0, sure + GEC); IH, IF, IE = 960, 78., -7.; pl = Plan((60, 1050, 960, 480)); bul = isaret_bul(g.A.R, pl.I); F = DW / 2 / np.tan(np.radians(IF / 2)); fark = lambda a, b: (a - b + 180) % 360 - 180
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
        q = lambda a: cv2.GaussianBlur(a, (0, 0), 1.6); s.o = (q(dolu) + .02) / (q(bos_) + q(dolu) + .04)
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
DERIN_T = 54.6
def s_derin(sure, C):
    "derinlik modelinin işi: açık zemini bulmak ve pisti oraya çizmek. Model kare bir görünümde çalışır, ortasından dikey pay alınır"
    from derinlik import ters
    t0 = DERIN_T; g = Dikey(t0, sure); st = {}; P1, P2 = C['d_derin1'][2], C['d_derin2'][2]; b1, b2, b4 = P1[2][1] - .1, P2[1][1] - .35, P2[2][1] + .15; X = (DH - DW) // 2; KF = float(np.degrees(2 * np.arctan(np.tan(np.radians(FOV / 2)) * DH / DW))); zem = Zemin(g, t0 + b2 - 2., sure - b2 + 2., KF)
    def f(i, t):
        tt = t0 + t; n = g.no(tt); r = g.p[n]; a = g.arka(n); y1 = int(DH * (1 - yum((t - b1) / 1.1))); u = float(np.clip((t - b2) / 1.9, 0, 1)); u = u * u * (3 - 2 * u); yari = .3 + 6. * u ** 1.6; s4 = float(yum((t - b4) / .8)); o = a
        if s4 > 0: o = g.koy(a, (g.oku('ar', n), s4))
        ic = None
        if t > b2 and s4 < 1: o, ic = zem.ciz(o, r, yari, 1 - s4)
        if y1 < DH and u < 1:
            d = ters(g.A.cek(r['t'], r['x'], r['z'], r['bak'] + r['ek'], float(r['egim']), KF, w=960, h=960, net=0)); d = d if 'd' not in st else .5 * st['d'] + .5 * d; st['d'] = d; k = (np.percentile(d, 1), np.percentile(d, 97)); q = st['q'] = k if 'q' not in st else tuple(.9 * x + .1 * y for x, y in zip(st['q'], k))
            c = np.clip((cv2.resize(d.astype(np.float32), (DH, DH), interpolation=cv2.INTER_CUBIC)[:, X:X + DW] - q[0]) / (q[1] - q[0]), 0, 1) ** .6; c = cv2.applyColorMap((c * 245).astype(np.uint8), cv2.COLORMAP_INFERNO); m = np.zeros((DH, DW), np.float32); m[y1:] = 1
            if ic is not None: m *= (1 - ic) * (1 - float(yum((u - .45) / .5)))      # daire açıldıkça derinlik görüntüsü çekilir
            o = (o * (1 - m[..., None]) + c * m[..., None]).astype(np.uint8)
            if 0 < y1 < DH: o[max(0, y1 - 3):y1 + 3] = VURGU[::-1]
        im = pil(o); altyazi(im, C, t); return im
    return f
def s_yaris(sure, C):
    a, b = 45.7, 113.2; q = Dikey(a, K1); r = Dikey(b, sure - K1)
    def f(i, t):
        im = pil(q.kare(q.no(a + t)) if t < K1 else r.kare(r.no(b + t - K1)))
        if t < 4.5: kayit_notu(im)
        altyazi(im, C, t); return im
    return f
def s_kapanis(sure, C):
    t0 = 125.93 - sure; g = Dikey(t0, sure, 'dikey_son'); Y = 760            # yazılar üstte, oyun altta: araba bütün görünür, sonda bitişten geçer
    def f(i, t):
        im = bos(); im.paste(pil(g.kare(g.no(t0 + t), hud=0)[Y:]), (0, Y)); d = ImageDraw.Draw(im); yaz(d, (60, 222), 'Augmented Reality-Supported', 91); yaz(d, (60, 320), 'Mobile Robot Game', 91, VURGU)
        logo_koy(im, 60, 460, 108); d = ImageDraw.Draw(im); yaz(d, (196, 464), 'Yıldız Technical University', 48); yaz(d, (196, 520), 'Department of Computer Engineering', 40, GRI, 'Medium')
        for x, a, b in ((60, 'Bilal Efe Uysal', 'Student'), (375, 'İsa Koçan', 'Student'), (600, 'Asst. Prof. Dr. Furkan Çakmak', 'Advisor')): yaz(d, (x, 618), a, 40); yaz(d, (x, 666), b, 34, GRI, 'Medium')
        altyazi(im, C, t, 880); return im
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
