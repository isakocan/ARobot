"""Stillhouse videosunu kurar: 1920x1080, 30 fps, İngilizce seslendirme ve altyazı. Bütün sahneler 27 Aralık telefon turunun aynısıdır (yonet.py), oyunun kendi sesiyle.
  python tools/stillhouse_videosu/film.py <kök> ciz [sahne ...]              kök: cek/<sahne>/oyun.mp4, ses/<parça>.wav ve esle.npz'nin bulunduğu klasör
  python tools/stillhouse_videosu/film.py <kök> onizle <sahne> <sn> ...      kök/on_<sahne>.jpg
  python tools/stillhouse_videosu/film.py <kök> ses <çıktı.mp4>              sesi karıştırır, videoyu bitirir"""
import os, subprocess, sys, wave
KOK_, IS, EK = sys.argv[1], sys.argv[2], sys.argv[3:]; sys.argv = [sys.argv[0]]
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__))); sys.path.insert(1, os.path.join(os.path.dirname(os.path.abspath(__file__)), '..', 'bitirme_videosu')); sys.dont_write_bytecode = True
import cv2, numpy as np
from PIL import Image, ImageDraw, ImageFont
import importlib.util as iu
_m = iu.spec_from_file_location('metin_s', os.path.join(os.path.dirname(os.path.abspath(__file__)), 'metin.py')); metin = iu.module_from_spec(_m); _m.loader.exec_module(metin)
from kurgu import font, yaz, LOGO
W, H, FPS, SR = 1920, 1080, 30, 48000
BEYAZ, GRI, KEHRIBAR, ZEMIN = (244, 242, 236), (158, 154, 146), (240, 172, 62), (11, 12, 13)
yum = lambda x: (lambda q: q * q * (3 - 2 * q))(min(1., max(0., x)))
# sahne: ([(klip, klipteki başlangıç, süre)], {cümle: sahnedeki başlangıç anı}). Süre None: cümleler bitince
from plan import SAHNELER, SES_KAT
SIRA = list(SAHNELER)
def parca(ad):
    with wave.open(f'{KOK_}/ses/{ad}.wav') as w: return w.getnframes() / w.getframerate()
def zaman(s):
    K, C = SAHNELER[s]; M = {a: m for a, _, m, _ in metin.METIN}; return sum(k[2] for k in K), {a: (b, b + parca(a), M[a]) for a, b in C.items()}
class Klip:
    def __init__(s, ad, bas, tur='oyun.mp4'): s.y, s.i = f'{KOK_}/cek/{ad}', round(bas * FPS); s.ham = tur != 'oyun.mp4'; s.c = None if s.ham else cv2.VideoCapture(s.y + '/oyun.mp4'); s.n = -1; s.g = None
    def al(s, t):
        "ardışık okur, geri gitmez"
        k = s.i + round(t * FPS)
        if s.ham: return cv2.cvtColor(cv2.imread(f"{s.y}/{'ham' if os.path.exists(s.y + '/ham') else 'kareler'}/{k:06d}.jpg"), cv2.COLOR_BGR2RGB)
        if s.n < 0 or k > s.n + 40: s.c.set(cv2.CAP_PROP_POS_FRAMES, k); s.n = k - 1
        while s.n < k:
            ok, g = s.c.read(); s.n += 1
            if ok: s.g = g
        return cv2.cvtColor(s.g, cv2.COLOR_BGR2RGB)
def kutu(im, r, a=.74, k=14):
    x0, y0, x1, y1 = map(int, r); p = im.crop((x0, y0, x1, y1)); m = Image.new('L', p.size, 0); ImageDraw.Draw(m).rounded_rectangle((0, 0, p.width - 1, p.height - 1), k, fill=int(255 * a)); im.paste(Image.new('RGB', p.size, (8, 9, 10)), (x0, y0), m)
def bol(d, m, b, en):
    if d.textlength(m, font=font(b)) <= en: return [m]
    k = m.split(); return list(min(((' '.join(k[:i]), ' '.join(k[i:])) for i in range(1, len(k))), key=lambda s: max(d.textlength(x, font=font(b)) for x in s)))
def altyazi(im, C, t, orta=W / 2, alt=1046, en=1000):
    "oyunun sol direksiyonu ile sağ düğmeleri arasında kalır"
    for b, s, m in C.values():
        P = [p.strip() for p in m.split('|')]; u = np.array([len(p) + 6 for p in P], float); k = np.concatenate([[0], np.cumsum(u) / u.sum()]) * (s - b) + b
        for j, p in enumerate(P):
            if k[j] <= t < k[j + 1] + (.3 if j == len(P) - 1 else 0):
                d = ImageDraw.Draw(im); L = bol(d, p, 46, en); w = max(d.textlength(x, font=font(46)) for x in L); y0 = alt - 56 * len(L) - 20; kutu(im, (orta - w / 2 - 28, y0, orta + w / 2 + 28, alt)); d = ImageDraw.Draw(im)
                for q, x in enumerate(L): yaz(d, (orta, y0 + 10 + 56 * q + 27), x, 46, BEYAZ, 'SemiBold', 'mm')
                return
def kapak(im): return Image.fromarray(im)
def pil(a): return Image.fromarray(a)
STENCIL = None
def baslik_yaz(d, xy, m, b, renk, yer='lm'): d.text(xy, m, font=font(b, 'SemiBold'), fill=renk, anchor=yer)
def oyun_sahnesi(s):
    "arka arkaya oyun klipleri, aralarında kısa yumuşak geçiş"
    K, _ = SAHNELER[s]; B = np.cumsum([0] + [k[2] for k in K]); A = [Klip(*k[:2]) for k in K]
    def f(t):
        j = min(int(np.searchsorted(B, t + 1e-6, 'right')) - 1, len(K) - 1); g = A[j].al(t - B[j])
        if j and t - B[j] < .5: q = yum((t - B[j]) / .5); g = cv2.addWeighted(A[j - 1].al(t - B[j - 1]), 1 - q, g, q, 0)      # eski an yenisine karışır
        if len(K[j]) > 3:                                       # yavaş yakınlaşma: uzaktaki küçük tepki görülsün
            z, cx, cy = K[j][3]; z = 1 + (z - 1) * yum((t - B[j]) / 1.4); w, h = W / z, H / z; x, y = np.clip(cx * W - w / 2, 0, W - w), np.clip(cy * H - h / 2, 0, H - h); g = cv2.warpAffine(g, np.float32([[z, 0, -x * z], [0, z, -y * z]]), (W, H), flags=cv2.INTER_CUBIC)
        return pil(g)
    return f
def s_oda(s):
    "aynı an, önce robotun gördüğü oda, sonra oyun"
    (k, b, u), = SAHNELER[s][0]; h, o = Klip(k, b, 'ham'), Klip(k, b); don = SAHNELER[s][1]['oda2'] + .75
    def f(t):
        if t < don: return pil(h.al(t))
        a = yum((t - don) / 1.1); g = o.al(t)
        if a >= 1: return pil(g)
        x = np.linspace(0, 1, W)[None, :, None]; m = np.clip((a * 1.35 - x) / .35, 0, 1); return pil((h.al(t) * (1 - m) + g * m).astype(np.uint8))
    return f
def s_baslik(s):
    (k, b, u), = SAHNELER[s][0]; h = Klip(k, b)
    def f(t):
        g = cv2.GaussianBlur(cv2.resize(h.al(t), (480, 270), interpolation=cv2.INTER_AREA), (0, 0), 5); g = (cv2.resize(g, (W, H), interpolation=cv2.INTER_CUBIC) * .28).astype(np.uint8); im = pil(g); d = ImageDraw.Draw(im); a = yum(t / .5); c = lambda r: tuple(int(x * a) for x in r)
        baslik_yaz(d, (W / 2, 452), 'STILLHOUSE', 210, c(BEYAZ), 'mm'); baslik_yaz(d, (W / 2, 610), 'A ghost hunt in your own home, played with a real robot', 58, c(KEHRIBAR), 'mm'); return im
    return f
class Ust:
    "robotun kendisi, ham 360 görüntüden yukarıdan bakış"
    def __init__(s, npz): import arka360, torch, arka; s.T, s.arka = torch, arka; z = np.load(npz); s.q = z['sec']; s.depo = arka360.Depo()
    def al(s, t, w, h, en=1.15, orta=.52):
        T, D = s.T, s.arka.D; r = s.q[min(int(t * 15), len(s.q) - 1)]; g = T.from_numpy(s.depo.al(int(r[0]), int(r[1]))).to(D).permute(2, 0, 1)[None].float() / 255; v, u = T.meshgrid(T.arange(h, device=D) + .5, T.arange(w, device=D) + .5, indexing='ij'); o = en / w; x, z = (u - w / 2) * o, -(v - h * orta) * o
        c = s.arka.ornek(g, T.stack([x, T.full_like(x, -s.arka.YUK), z], -1)); c = c + .4 * (c - s.arka.bulanik(c, 1.6)); return (c.clamp(0, 1)[0].permute(1, 2, 0) * 255 + .5).byte().cpu().numpy()[..., ::-1].copy()
def s_robot(s):
    "solda gerçek robot, sağda telefonda onun gördüğü. Oyun söylenince telefondaki oda kararır"
    from yonet import SAHNE
    (k, b, u), = SAHNELER[s][0]; R = Ust(KOK_ + '/esle.npz'); h, o = Klip(k, b, 'ham'), Klip(k, b); t0 = SAHNE[k][0] + b; don = SAHNELER[s][1]['robot2'] + .55; RW, RH = 560, 700; PW, PH = 1080, 608; ma = Image.new('L', (RW, RH), 0); ImageDraw.Draw(ma).rounded_rectangle((0, 0, RW - 1, RH - 1), 24, fill=255); mp = Image.new('L', (PW, PH), 0); ImageDraw.Draw(mp).rounded_rectangle((0, 0, PW - 1, PH - 1), 22, fill=255)
    def f(t):
        im = Image.new('RGB', (W, H), ZEMIN); d = ImageDraw.Draw(im); im.paste(pil(R.al(t0 + t, RW, RH)), (90, 110), ma); a = yum((t - don) / .9); g = h.al(t) * (1 - a) + (o.al(t) * a if t > don - .1 else 0)
        X, Y = 740, 156; d.rounded_rectangle((X - 20, Y - 20, X + PW + 20, Y + PH + 20), 40, fill=(58, 59, 62)); im.paste(pil(cv2.resize(g.astype(np.uint8), (PW, PH), interpolation=cv2.INTER_AREA)), (X, Y), mp); yaz(d, (90 + RW / 2, 852), 'The robot, seen from above', 42, GRI, 'Medium', 'mm'); yaz(d, (X + PW / 2, 852), 'Your phone', 42, GRI, 'Medium', 'mm'); return im
    return f
def s_kule(s):
    "işaret bulunur, üstünde kule belirir"
    from isaret_yer import yerler
    (k, b, u), = SAHNELER[s][0]; h, o = Klip(k, b, 'ham'), Klip(k, b); don = SAHNELER[s][1]['kule1'] + 1.6; Y = yerler(f'{KOK_}/cek/{k}', KOK_ + '/esle.npz')
    def f(t):
        a = yum((t - don) / .9); g = h.al(t).astype(np.float32) * (1 - a) + (o.al(t) * a if t > don - .1 else 0); im = pil(g.astype(np.uint8)); q = min(yum((t - .5) / .4), 1 - a)
        if q > 0:
            d = ImageDraw.Draw(im)
            for x0, y0, x1, y1 in Y(round((b + t) * FPS)): d.rounded_rectangle((x0, y0, x1, y1), 8, outline=tuple(int(c * q + 120 * (1 - q)) for c in KEHRIBAR), width=6)
        return im
    return f
def s_kapanis(s):
    K = SAHNELER[s][0]; f0 = oyun_sahnesi(s); son = sum(k[2] for k in K); b = SAHNELER[s][1]['kapanis1'] + parca('kapanis1') + .5
    def f(t):
        im = f0(min(t, 6.9)); a = yum((t - b) / .8)
        if a <= 0: return im
        g = cv2.GaussianBlur(cv2.resize(np.array(im), (480, 270), interpolation=cv2.INTER_AREA), (0, 0), .1 + 6 * a); im = pil((cv2.resize(g, (W, H), interpolation=cv2.INTER_CUBIC) * (1 - .8 * a)).astype(np.uint8)); d = ImageDraw.Draw(im); c = lambda r: tuple(int(x * a) for x in r)
        baslik_yaz(d, (W / 2, 380), 'STILLHOUSE', 170, c(BEYAZ), 'mm')
        N = [('Bilal Efe Uysal', 'Student'), ('İsa Koçan', 'Student'), ('Asst. Prof. Dr. Furkan Çakmak', 'Advisor')]; G = [d.textlength(m, font=font(46, 'SemiBold')) for m, _ in N]; x0 = (W - sum(G) - 220) / 2      # adların arası eşit 110
        for j, (m, r) in enumerate(N): x = x0 + sum(G[:j]) + 110 * j + G[j] / 2; yaz(d, (x, 610), m, 46, c(BEYAZ), 'SemiBold', 'mm'); yaz(d, (x, 662), r, 36, c(GRI), 'Medium', 'mm')
        yaz(d, (W / 2, 800), 'Yıldız Technical University, Department of Computer Engineering', 42, c(GRI), 'Medium', 'mm'); return im
    return f
ALT = dict(portal=1074)                  # menünün alt düğmesi altyazının altında kalmasın
def kur(s): return globals().get('s_' + s, oyun_sahnesi)(s)
def ciz(s):
    u, C = zaman(s); f = kur(s); n = round(u * FPS); p = subprocess.Popen(['ffmpeg', '-v', 'error', '-y', '-f', 'rawvideo', '-pix_fmt', 'rgb24', '-s', f'{W}x{H}', '-r', str(FPS), '-i', '-', '-c:v', 'libx264', '-preset', 'medium', '-crf', '17', '-pix_fmt', 'yuv420p', f'{KOK_}/f_{s}.mp4'], stdin=subprocess.PIPE)
    for i in range(n): im = f(i / FPS); altyazi(im, C, i / FPS, alt=ALT.get(s, 1046)); p.stdin.write(im.tobytes())
    p.stdin.close(); p.wait(); print(s, n, flush=True)
def onizle(s, T):
    u, C = zaman(s); f = kur(s); I = []
    for t in T: im = f(t); altyazi(im, C, t, alt=ALT.get(s, 1046)); I.append(np.array(im.resize((960, 540), Image.LANCZOS)))
    while len(I) % 2: I.append(I[0] * 0)
    Image.fromarray(np.vstack([np.hstack(I[j:j + 2]) for j in range(0, len(I), 2)])).save(f'{KOK_}/on_{s}.jpg', quality=88)
def oku(y, *a): return np.frombuffer(subprocess.run(['ffmpeg', '-v', 'error', *a, '-i', y, '-f', 'f32le', '-ac', '2', '-ar', str(SR), '-'], capture_output=True).stdout, np.float32).reshape(-1, 2).copy()
def seskur(cikti):
    bas, t = {}, 0.
    for s in SIRA: bas[s] = t; t += round(zaman(s)[0] * FPS) / FPS
    N = int(t * SR); konus, oyun = np.zeros((N, 2), np.float32), np.zeros((N, 2), np.float32); zarf = np.zeros(N, np.float32); onb = {}
    def ekle(k, a, x, g=1.): i = int(x * SR); n = min(len(a), N - i); k[i:i + n] += a[:n] * g
    for s in SIRA:
        for ad, (b, e, _) in zaman(s)[1].items(): a = oku(f'{KOK_}/ses/{ad}.wav'); a *= .11 / np.sqrt((a[abs(a) > .01] ** 2).mean()); ekle(konus, a, bas[s] + b); zarf[int((bas[s] + b - .15) * SR):int((bas[s] + e + .25) * SR)] = 1
        x = bas[s]
        for k, b, u in [q[:3] for q in SAHNELER[s][0]]:
            if k not in onb: onb[k] = np.fromfile(f'{KOK_}/cek/{k}/oyun.f32', np.float32).reshape(-1, 2)
            a = onb[k][int(max(0, b - .15) * SR):int((b + u + .15) * SR)].copy(); g = int(.3 * SR); g = min(g, len(a) // 2); r = np.sin(np.linspace(0, np.pi / 2, g))[:, None]; a[:g] *= r; a[-g:] *= r[::-1]; ekle(oyun, a.astype(np.float32), max(0, x - (.15 if b >= .15 else 0)), SES_KAT.get(s, 1.)); x += u
    z = np.interp(np.arange(N), np.arange(0, N, 480), np.convolve(zarf[::480], np.hanning(41) / np.hanning(41).sum(), 'same')).astype(np.float32); tt = np.arange(N) / SR
    r = np.sqrt((oyun ** 2).mean()); oyun *= .07 / max(r, 1e-6); oyun = np.tanh(oyun * 1.2) / 1.2; oyun *= (1 - .55 * z)[:, None]; kar = (konus + oyun) * np.clip(np.minimum(tt / .4, (t - tt) / 2.), 0, 1)[:, None].astype(np.float32); m = z > .95; db = lambda a, m: 20 * np.log10(np.sqrt((a[m] ** 2).mean()) + 1e-9)
    print(f'süre {t:.1f}, konuşurken anlatım {db(konus, m):.0f} dB, oyun {db(oyun, m):.0f} dB, konuşma dışında oyun {db(oyun, z < .05):.0f} dB', {s: round(x, 1) for s, x in bas.items()})
    with wave.open(KOK_ + '/ses.wav', 'wb') as w: w.setnchannels(2); w.setsampwidth(2); w.setframerate(SR); w.writeframes((np.clip(kar * .9, -1, 1) * 32767).astype('<i2').tobytes())
    open(KOK_ + '/liste.txt', 'w').write(''.join(f"file 'f_{s}.mp4'\n" for s in SIRA))
    for s in SIRA: u = float(subprocess.run(['ffprobe', '-v', 'error', '-show_entries', 'format=duration', '-of', 'csv=p=0', f'{KOK_}/f_{s}.mp4'], capture_output=True, text=True).stdout or 0); assert abs(u - zaman(s)[0]) < .1, (s, u, zaman(s)[0])
    subprocess.run(['ffmpeg', '-v', 'error', '-y', '-f', 'concat', '-safe', '0', '-i', KOK_ + '/liste.txt', '-i', KOK_ + '/ses.wav', '-map', '0:v', '-map', '1:a', '-c:v', 'copy', '-af', 'loudnorm=I=-16:TP=-1.5:LRA=11', '-ar', '48000', '-c:a', 'aac', '-b:a', '256k', '-movflags', '+faststart', cikti], check=True)
if __name__ == '__main__':
    if IS == 'ciz': [ciz(s) for s in EK or SIRA]
    elif IS == 'onizle': onizle(EK[0], list(map(float, EK[1:])))
    else: seskur(EK[0])
