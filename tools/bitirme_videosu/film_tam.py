"""Yatay videonun birebir dikeyi: 1080x1920, aynı anlatım, aynı sahneler, aynı sıra ve süreler (film.py), yalnız yerleşim dikey.
Sıra: plan_dikey.py, AROBOT_SHOT_BOYUT=dikey oyunu_ciz.sh ile <ara>/tam, tam_tur (ikinci tur, gece şehri), tam_kayma ve tam_son, bu dosya, sonra TAM=1 ses_kur.py <ara> <ses> <çıktı.mp4>
  python tools/bitirme_videosu/film_tam.py <ara> <ses klasörü> ciz [sahne ...]          sahneleri ara/t_<sahne>.mp4 olarak çizer
  python tools/bitirme_videosu/film_tam.py <ara> <ses klasörü> onizle <sahne> <sn> ...  seçilen anları ara/tv_<sahne>.jpg olarak yazar"""
import film, metin
from film_dikey import *
from plan_dikey import kay_dikey
metin.METIN = [('t_yaris3', 'yaris', 'Look to the side, and the world is still there.', b) if a == 'yaris3' else (a, s, m, b) for a, s, m, b in metin.METIN]; film.YAN['t_yaris3'] = 11.6      # arkaya bakış yok: dikeyde robotun anteni kadraja girer
SIRA = film.SIRA; zaman = film.zaman; YY = 330        # altyazının ortası
def alt(im, C, t, y=YY, b=66, en=940):
    for a, s, m in C.values():
        P = [p.strip() for p in m.split('|')]; u = np.array([len(p) + 6 for p in P], float); k = np.concatenate([[0], np.cumsum(u) / u.sum()]) * (s - a) + a
        for j, p in enumerate(P):
            if k[j] <= t < k[j + 1] + (.25 if j == len(P) - 1 else 0):
                d = ImageDraw.Draw(im); L = bol(d, p, b, en); w = max(d.textlength(x, font=font(b)) for x in L); h = 38 * len(L) + 14; kutu(im, (DW / 2 - w / 2 - 30, y - h, DW / 2 + w / 2 + 30, y + h), a=.78, k=16); d = ImageDraw.Draw(im)
                for q, x in enumerate(L): yaz(d, (DW / 2, y - 2 + 76 * (q - (len(L) - 1) / 2)), x, b, BEYAZ, 'SemiBold', 'mm')
                return
def et(im, m, y=130, b=50): w = ImageDraw.Draw(im).textlength(m, font=font(b)); kutu(im, (60, y, 60 + w + 44, y + 76), a=.78, k=10); yaz(ImageDraw.Draw(im), (82, y + 37), m, b, BEYAZ, 'SemiBold', 'lm')
def serit_kart(g, t, h=430): p = np_(g.pano(t[0], 2400, h, 36, -28.5, ek=t[1] * 5)); return pil(p[:, 660:1740])
def tamg(t0, sure, yer='tam'): return Dikey(t0, sure, yer)

def s_acilis(sure, C):
    t0, kalk = 83.5, 87.7; g = tamg(t0, sure)
    return lambda i, t: pil(g.kare(g.no(t0 + t), ar=float(yum((t0 + t - kalk) / .25)) if t0 + t > kalk else 0, hud=0))
def oyun_serit(g, t, h, ar): return pil(g.kare(g.no(70. + t), ar=ar, hud=0)[720:720 + h])      # başlıkta ham, kapanışta aynı anın oyunlu hâli
def s_baslik(sure, C):
    g = tamg(70., sure, 'tam_son')
    def f(i, t):
        im = bos(); logo_koy(im, 80, 330, 150); d = ImageDraw.Draw(im); yaz(d, (262, 378), 'Yıldız Technical University', 58, BEYAZ, 'SemiBold', 'lm'); yaz(d, (262, 442), 'Department of Computer Engineering', 46, GRI, 'Medium', 'lm')
        yaz(d, (76, 640), 'Augmented Reality-Supported', 93, BEYAZ, 'SemiBold', 'lm'); yaz(d, (76, 750), 'Mobile Robot Game', 93, VURGU, 'SemiBold', 'lm'); im.paste(oyun_serit(g, t, 560, 0), (0, 900)); return im
    return f
def s_kapanis(sure, C):
    g = tamg(70., sure, 'tam_son')
    def f(i, t):
        im = bos(); d = ImageDraw.Draw(im); yaz(d, (76, 560), 'One camera, a few printed markers,', 73, BEYAZ, 'SemiBold', 'lm'); yaz(d, (76, 655), 'and a room becomes a place to play.', 73, VURGU, 'SemiBold', 'lm'); im.paste(oyun_serit(g, t, 560, 1), (0, 760))
        for x, y, a, b in ((76, 1370, 'Bilal Efe Uysal', 'Student'), (76, 1500, 'İsa Koçan', 'Student'), (76, 1630, 'Asst. Prof. Dr. Furkan Çakmak', 'Advisor')): yaz(d, (x, y), a, 58, BEYAZ, 'SemiBold', 'lm'); yaz(d, (x, y + 54), b, 44, GRI, 'Medium', 'lm')
        logo_koy(im, 840, 1350, 160); return im
    return f
class PistUstten:
    """robotun gerçek üstten görüntüsü, altında oyunun pisti. Pist, oyunun robotu sandığı yere göre çizilir: hata büyüdükçe robotun altından kayar"""
    EN, ORTA, YARIM = 1.7, .55, .29
    def __init__(s, g, t0, sure, w, h):
        s.g, s.w, s.h = g, w, h; s.P = np.loadtxt(f'{ARA}/tam/pist.csv', delimiter=','); n = np.roll(s.P, -1, 0) - np.roll(s.P, 1, 0); n /= np.linalg.norm(n, axis=1)[:, None]; s.N = np.stack([n[:, 1], -n[:, 0]], 1); s.u = np.concatenate([[0], np.cumsum(np.linalg.norm(np.diff(s.P, axis=0), axis=1))])
        K = np.stack([kusbak(g, t0 + a, w, h, s.EN, s.ORTA) for a in np.linspace(0, sure, 15)]).astype(np.float32); o = np.median(K, 0); sap = np.median(np.abs(K - o).mean(3), 0); koyu = o.max(2) < 105; renk = o.max(2) - o.min(2) > 70
        m = ((koyu | renk) & (sap < 22)).astype(np.uint8); m = cv2.morphologyEx(m, cv2.MORPH_CLOSE, np.ones((15, 15), np.uint8)); _, L, S, _ = cv2.connectedComponentsWithStats(m); m = np.isin(L, [k for k in range(1, len(S)) if S[k, 4] > 900]).astype(np.float32); s.m = cv2.GaussianBlur(m, (0, 0), 1.5)[..., None]
    def ciz(s, tt, r):
        a = kusbak(s.g, tt, s.w, s.h, s.EN, s.ORTA); y = np.radians(r['yaw']); c, q = np.cos(y), np.sin(y); AA = 2
        def px(P): X, Z = P[:, 0] - r['x'], P[:, 1] - r['z']; return np.stack([(s.w / 2 + (c * X - q * Z) * s.w / s.EN), (s.h * s.ORTA - (q * X + c * Z) * s.w / s.EN)], 1)
        b = a.copy(); yol = lambda e: px(s.P + s.N * e); ek_ = lambda p: np.round(p * 16).astype(np.int32); serit_ = lambda e0, e1, renk, sec=None: [cv2.fillConvexPoly(b, ek_(np.stack([A[k], A[k + 1], B[k + 1], B[k]])), renk if sec is None else renk[int(s.u[k] / .1) % 2], cv2.LINE_AA, 4) for A, B in [(yol(e0), yol(e1))] for k in range(len(A) - 1) if np.linalg.norm(s.P[k] - (r['x'], r['z'])) < 1.6 and np.linalg.norm(s.P[k + 1] - s.P[k]) < .2]
        Y = s.YARIM; serit_(-Y, Y, (214, 74, 22)); KB = ((40, 60, 225), (245, 245, 245))
        for e in (-1, 1): serit_(e * (Y - .035), e * (Y - .012), (250, 250, 250)); serit_(e * Y, e * (Y + .05), KB, 1)
        [cv2.line(b, *map(tuple, ek_(px(np.stack([np.array([np.interp(v, s.u, s.P[:, 0]), np.interp(v, s.u, s.P[:, 1])]) for v in (u0, u0 + .13)])))), (250, 250, 250), 9, cv2.LINE_AA, 4) for u0 in np.arange(0, s.u[-1] - .2, .34) if np.hypot(np.interp(u0, s.u, s.P[:, 0]) - r['x'], np.interp(u0, s.u, s.P[:, 1]) - r['z']) < 1.6]
        o = a * .12 + b * .88; b = np.where(np.abs(b.astype(int) - a).sum(2, keepdims=True) > 0, o, a); return (b * (1 - s.m) + a * s.m).clip(0, 255).astype(np.uint8)
def s_sorun(sure, C):
    t0 = 128.; b2 = C['sorun2'][0] - .2; g = Gor(t0, b2 + .1); t1 = 94.; q = tamg(t1, sure - b2, 'tam_kayma'); dg = np.genfromtxt(f'{ARA}/tam_dogru/plan.csv', delimiter=',', names=True); Y = 940; ust = PistUstten(Gor(t1, sure - b2), t1, sure - b2 - .1, DW, DH - Y - 8)
    def f(i, t):
        im = bos()
        if t < b2: im.paste(pil(g.duz(t0 + t, fov=62, egim=1., w=DW, h=Y)), (0, 0)); im.paste(pil(kusbak(g, t0 + t, DW, DH - Y - 8, 1.25, .5)), (0, Y + 8)); et(im, 'What the robot sees'); et(im, 'The robot, from above', Y + 40); return im
        tt = t1 + t - b2; k = q.no(tt); gercek = q.p.copy(); [gercek.__setitem__(a, dg[a]) for a in ('x', 'z', 'yaw', 'bak')]; p_ = q.p; q.p = gercek; a = q.arka(k); q.p = p_
        im.paste(pil(q.koy(a, (q.oku('ar', k), 1.))[470:470 + Y]), (0, 0)); im.paste(pil(ust.ciz(tt, q.p[k])), (0, Y + 8)); e = float(kay_dikey(tt)[0]) * 100; et(im, f'Simulated position error: {e:.0f} cm'); et(im, 'The robot and the track, from above', Y + 40); return im
    return f
def s_cozum(sure, C):
    "robot ve işaretler üstte, telefon altta. Her parça söylendiği anda belirir"
    t0 = 75.2; b = C['cozum2'][0]; q = tamg(t0, sure); gr = Gor(t0, sure + .3); mm = [isaret_resmi(n, 126) for n in (0, 1, 2)]; RW, RH = 350, 440; TW, TH = 860, 484; ma, mt = Image.new('L', (RW, RH), 0), Image.new('L', (TW, TH), 0); ImageDraw.Draw(ma).rounded_rectangle((0, 0, RW - 1, RH - 1), 22, fill=255); ImageDraw.Draw(mt).rounded_rectangle((0, 0, TW - 1, TH - 1), 20, fill=255)
    def dok(d, x, a, b_, t, renk):
        s = 1 if b_ > a else -1; d.line((x, a, x, b_), fill=(120, 122, 130), width=6); d.polygon([(x, b_ + s * 18), (x - 15, b_ - s * 6), (x + 15, b_ - s * 6)], fill=(120, 122, 130))
        for k in range(3): y = a + s * (((t * .55 + k / 3) % 1) * (abs(b_ - a) - 14)); d.ellipse((x - 10, y - 10, x + 10, y + 10), fill=renk)
    def f(i, t):
        im = bos(); kay = int(330 * (1 - float(yum((t - b + .7) / .9)))); a1, a2, a3 = [float(yum((t - x) / .5)) for x in (b + .1, b + .3, b + 8.)]; q0 = float(yum((t - 2.9) / .5)); y0 = 470 + kay; x0 = int(90 + ((DW - RW) / 2 - 90) * (1 - float(yum((t - 2.) / .8)))); im.paste(pil(kusbak(gr, t0 + t, RW, RH, .74, .56)), (x0, y0), ma); d = ImageDraw.Draw(im); yaz(d, (x0 + RW / 2, y0 + RH + 44), 'Robot with 360° camera', 46, BEYAZ, 'SemiBold', 'mm')
        for k, m in enumerate(mm if q0 > 0 else ()): c = Image.new('RGB', (150, 150), (250, 250, 248)); c.paste(m, (12, 12)); im.paste(Image.blend(Image.new('RGB', c.size, ZEMIN), c, q0), (520 + k * 170, y0 + 120))
        G = []
        if q0 > 0: yaz(d, (765, y0 + 318), 'Printed markers', 46, karis(BEYAZ, q0), 'SemiBold', 'mm')
        if a1 > 0: x = Image.new('RGB', (480, 150), ZEMIN); e = ImageDraw.Draw(x); dok(e, 60, 4, 122, t, BEYAZ); yaz(e, (100, 66), '360° video', 50, BEYAZ, 'SemiBold', 'lm'); G.append((x, (110, 990), a1))
        if a3 > 0: x = Image.new('RGB', (480, 150), ZEMIN); e = ImageDraw.Draw(x); dok(e, 40, 140, 24, t, VURGU); yaz(e, (80, 66), 'Driving commands', 50, BEYAZ, 'SemiBold', 'lm'); G.append((x, (560, 990), a3))
        if a2 > 0:
            x = Image.new('RGB', (DW, 700), ZEMIN); e = ImageDraw.Draw(x); e.rounded_rectangle((94, 0, 94 + TW + 32, TH + 32), 34, fill=(58, 60, 68)); k = q.no(t0 + t); g_ = float(yum((t - b - 6.3) / .6)); x.paste(pil(cv2.resize(q.kare(k, ar=g_, hud=0)[940:940 + 608], (TW, TH), interpolation=cv2.INTER_AREA)), (110, 16), mt); e = ImageDraw.Draw(x); yaz(e, (DW / 2, 566), 'App on a phone or computer', 46, BEYAZ, 'SemiBold', 'mm')
            for j, (m, bb) in enumerate((('Find position', 4.6), ('Estimate depth', 5.5), ('Draw the game', 6.4))):
                h = float(yum((t - b - bb) / .35)); X = 94 + j * 300
                if h > 0: e.rounded_rectangle((X, 612, X + 288, 690), 12, fill=karis(KOYU, h)); yaz(e, (X + 144, 650), m, 44, karis(BEYAZ, h), 'SemiBold', 'mm')
            G.append((x, (0, 1160), a2))
        for x, p, a in G: im.paste(x if a >= 1 else Image.blend(Image.new('RGB', x.size, ZEMIN), x, a), p)
        et(im, 'How it works'); return im
    return f
def s_cevre(sure, C):
    t0 = 119.; b = C['cevre2'][0] - .15; g = Gor(t0, sure); B = 720; m = Image.new('L', (B * 2, B * 2), 0); ImageDraw.Draw(m).ellipse((6, 6, B * 2 - 6, B * 2 - 6), fill=255); m = m.resize((B, B), Image.LANCZOS)
    def f(i, t):
        if t < b:
            a = g.A.R[g.no(t0 + t)][1][:640]; im = bos()
            for j, y in enumerate((430, 1170)): p = cv2.rotate(a[:, j * 640:j * 640 + 640], (cv2.ROTATE_90_CLOCKWISE, cv2.ROTATE_90_COUNTERCLOCKWISE)[j]); im.paste(pil(cv2.resize(p, (B, B), interpolation=cv2.INTER_CUBIC)), (180, y), m)
            et(im, 'Raw camera frame'); return im
        fv = 54.; ek = 88 * float(yum((t - b - .7) / (sure - b - 1.1))); im = pil(g.duz(t0 + t, ek=ek, egim=egimi(ek), fov=fv, w=DW, h=DH)); pw, ph, x0, y0 = 960, 170, 60, 470; im.paste(pil(np_(g.pano(t0 + t, pw, ph, 32, -28, ek=60))), (x0, y0)); d = ImageDraw.Draw(im); d.rectangle((x0 - 3, y0 - 3, x0 + pw + 2, y0 + ph + 2), outline=BEYAZ, width=3)
        xm = x0 + pw / 2 + (ek - 60) / 360 * pw; d.rectangle((xm - fv / 720 * pw, y0 + 6, xm + fv / 720 * pw, y0 + ph - 7), outline=VURGU, width=6); et(im, 'Unwrapped 360° view'); return im
    return f
def s_isaret(sure, C): return isaret_sahne(sure, None, xyz=True)
def s_odo(sure, C):
    "yatay videodaki üç adım: dönüş (iki şerit), ilerleme (iki kuşbakışı), hepsi birlikte konum"
    b2, b3, b4 = [C[a][0] - .2 for a in ('odo2', 'odo3', 'odo4')]; g = Gor(95., 18.); z = np.load(ARA + '/konum.npz'); T = z['P'][:, 0] - KAYMA; Hh = z['H'][:, 0, :3]; SW, SH, KN, ADIM = 2700, 393, 490, 5; X0 = (SW - DW) // 2; son = {}; pl = Plan((60, 480, 960, 520)); bul = isaret_bul(g.A.R, pl.I)
    def olc(tt, zemin):
        j = g.no(tt); j -= j % ADIM; i = max(0, j - ADIM)
        if son.get('j') == (j, zemin): return son
        k0, k1 = [int(np.argmin(abs(T - g.A.T[x]))) for x in (i, j)]; _, dz, dy = Hh[k0 + 1:k1 + 1].sum(0); A0, A1 = g.A.kare(i), g.A.kare(j); son.update(j=(j, zemin), dy=dy, dz=dz)
        if zemin: son.update(kb=[np_(kusbakisi(A0, 0, KN, 1.5)), np_(kusbakisi(A1, 0, KN, 1.5))]); return son
        s0, s1 = [np_(serit(a, 0, SW, SH, 30., -22.4)) for a in (A0, A1)]; g0, g1 = [cv2.cvtColor(a, cv2.COLOR_BGR2GRAY) for a in (s0, s1)]; mm = np.zeros_like(g0); mm[60:int(SH * .62), X0 + 50:X0 + DW - 50] = 255; q = cv2.goodFeaturesToTrack(g0, 40, .02, 130, mask=mm); cz = []
        if q is not None: tah = q.copy(); tah[..., 0] -= dy / 360 * SW; r, st, _ = cv2.calcOpticalFlowPyrLK(g0, g1, q, tah, winSize=(31, 31), flags=cv2.OPTFLOW_USE_INITIAL_FLOW); cz = [(a[0], b[0]) for a, b, o in zip(q, r, st) if o[0] and abs((b - a)[0, 0] + dy / 360 * SW) < 33 and abs((b - a)[0, 1]) < 16 and X0 + 10 < b[0, 0] < X0 + DW - 10][:8]
        son.update(s0=s0, s1=s1, cz=cz); return son
    def buyuk(d, a, b, y): yaz(d, (DW / 2 - 14, y), a, 66, GRI, 'Medium', 'rm'); yaz(d, (DW / 2 + 14, y), b, 110, BEYAZ, 'SemiBold', 'lm')
    def f(i, t):
        tt = 100.6 + t if t < b2 else 95.6 + t - b2 if t < b3 else 103. + t - b3 if t < b4 else 108. + t - b4; im = bos()
        if t < b3:
            o = olc(tt, False); y0, y1 = 480, 480 + SH + 100; im.paste(pil(o['s0'][:, X0:X0 + DW]), (0, y0)); im.paste(pil(o['s1'][:, X0:X0 + DW]), (0, y1)); d = ImageDraw.Draw(im)
            for a, b in o['cz']: p, q = (a[0] - X0, y0 + a[1]), (b[0] - X0, y1 + b[1]); d.line((*p, *q), fill=VURGU, width=7); [d.ellipse((x - 11, y - 11, x + 11, y + 11), fill=VURGU) for x, y in (p, q)]
            if t > b2: buyuk(d, 'Turned ' + ('' if abs(o['dy']) < 1 else 'right' if o['dy'] > 0 else 'left'), f'{abs(o["dy"]):.0f}°', 1500)
        elif t < b4:
            o = olc(tt, True); X = (40, 550); [im.paste(pil(a), (x, 620)) for a, x in zip(o['kb'], X)]; d = ImageDraw.Draw(im); L = o['dz'] * KN / 1.5 * 2; cx, cy = X[1] + KN / 2, 620 + KN * .24 + L / 2; d.line((cx, cy, cx, cy - L), fill=VURGU, width=13); d.polygon([(cx, cy - L - 34), (cx - 28, cy - L + 8), (cx + 28, cy - L + 8)], fill=VURGU); buyuk(d, 'Moved forward', f'{max(0, o["dz"]) * 100:.0f} cm', 1260)
        else:
            d = ImageDraw.Draw(im); pl.ciz(d, tt, bul[g.no(tt)])
            for j, (m, r) in enumerate((('Markers', VURGU), ('+ Turning', BEYAZ), ('+ Moving', BEYAZ), ('= Position', VURGU))): yaz(d, (76, 1100 + j * 122), m, 98, karis(r, float(yum((t - b4 - .15 - j * .5) / .3))), 'SemiBold', 'lm')
            yaz(d, (80, 1600), 'Extended Kalman filter', 48, GRI, 'Medium', 'lm')
        et(im, 'Visual odometry'); return im
    return f
def s_derin(sure, C):
    b1, b2 = 1.0, C['derin2'][0] - .1; b4 = C['derin2'][0] + (C['derin2'][1] - C['derin2'][0]) * .7; h = derin_sahne(sure, None, 46.3, tamg(46.3, sure), b1, b2, b4)
    def f(i, t): im = h(i, t); et(im, 'Game on the open floor' if t > b4 + .5 else 'Open floor' if t > b2 + .7 else 'Estimated depth' if t > 1.5 else 'Camera'); return im
    return f
def s_yaris(sure, C):
    k1 = 10.2; a, b = 45.6, 77.; q, r = tamg(a, k1), tamg(b, sure - k1, 'tam_tur')
    def f(i, t):
        im = pil(q.kare(q.no(a + t)) if t < k1 else r.kare(r.no(b + t - k1)))
        if t < 4.5: et(im, 'Recorded drive, replayed in the app', 130, 40)
        return im
    return f
def s_sonuc(sure, C):
    t0 = 91.2; g = tamg(t0, sure, 'tam_tur'); Y = 1080; S = (('sonuc2', '4.6 cm', 'position error (median)'), ('sonuc3', '0.8°', 'direction error (median)'), ('sonuc4', '1 camera', 'no extra position sensor'))
    def f(i, t):
        im = bos(); im.paste(pil(g.kare(g.no(t0 + t), hud=0)[640:640 + Y]), (0, 0)); d = ImageDraw.Draw(im)
        for j, (c, a, b) in enumerate(S):
            u = float(yum((t - C[c][0]) / .4)); y = 1210 + j * 170
            if u > 0: yaz(d, (76, y), a, 128, karis(BEYAZ, u), 'SemiBold', 'lm'); yaz(d, (550, y + 10), b, 54, karis(GRI, u), 'Medium', 'lm')
        return im
    return f
def tkare(ad, f, i, sure, C): t = i / FPS; im = f(i, t); alt(im, C, t); a = np.asarray(im); ac, kap = film.SOL.get(ad, (.2, .2)); k = min(1, (t + 1 / FPS) / ac if ac else 1, (sure - t) / kap if kap else 1); return a if k >= 1 else (a * float(yum(k))).astype(np.uint8)
def tciz(ad):
    cv2.setNumThreads(3); sure, C = zaman()[ad]; f = globals()['s_' + ad](sure, C); n = round(sure * FPS)
    p = subprocess.Popen(['ffmpeg', '-v', 'error', '-y', '-f', 'rawvideo', '-pix_fmt', 'rgb24', '-s', f'{DW}x{DH}', '-r', str(FPS), '-i', '-', '-vf', 'scale=out_color_matrix=bt709:out_range=tv', '-c:v', 'libx264', '-preset', 'medium', '-crf', '17', '-pix_fmt', 'yuv420p', '-colorspace', 'bt709', '-color_primaries', 'bt709', '-color_trc', 'bt709', '-threads', '3', f'{ARA}/t_{ad}.mp4'], stdin=subprocess.PIPE)
    for i in range(n): p.stdin.write(tkare(ad, f, i, sure, C).tobytes())
    p.stdin.close(); print(ad, 'tamam' if p.wait() == 0 else 'HATA', n, flush=True)
if __name__ == '__main__':
    Z = zaman()
    if sys.argv[3] == 'onizle':
        ad = sys.argv[4]; sure, C = Z[ad]; f = globals()['s_' + ad](sure, C); I = [cv2.resize(cv2.cvtColor(tkare(ad, f, round(float(x) * FPS), sure, C), cv2.COLOR_RGB2BGR), (432, 768), interpolation=cv2.INTER_AREA) for x in sys.argv[5:]]; cv2.imwrite(f'{ARA}/tv_{ad}.jpg', np.hstack(I)); print(ad, round(sure, 2)); sys.exit()
    kuyruk = [s for s in SIRA if not sys.argv[4:] or s in sys.argv[4:]]; calis = []; print('toplam', round(sum(v[0] for v in Z.values()), 2), flush=True)
    while kuyruk or calis:
        calis = [p for p in calis if p.is_alive()]
        while kuyruk and len(calis) < int(os.environ.get('KAC', 2)): p = Process(target=tciz, args=(kuyruk.pop(0),)); p.start(); calis.append(p)
        if calis: calis[0].join(.2)
