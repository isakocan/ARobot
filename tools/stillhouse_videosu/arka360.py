"""Ham 360 kayıtlardan, telefon turunun her anı için robotun ön görüntüsünü yeniden çizer (tools/bitirme_videosu/arka.py çizicisi)."""
import os, sys, csv, tempfile
import numpy as np, cv2, torch, torch.nn.functional as TF
sys.path.insert(0, os.path.join(os.path.dirname(os.path.abspath(__file__)), '..', 'bitirme_videosu')); sys.dont_write_bytecode = True
import arka, govde
from arka import Arka, D
from tur import KOK, KAYIT, FPS
def bul(m, sig): return arka.bulanik(m.repeat(1, 3, 1, 1), sig)[:, :1]
class Depo:
    "ham kareleri sırayla çözer, son kullanılanları bellekte tutar"
    def __init__(s): s.R = [[(int(r['ofset']), int(r['bayt']), r['anahtar'] == '1') for r in csv.DictReader(open(KOK + k + '/kareler.csv'))] for k in KAYIT]; s.c = {}; s.sira = []
    def al(s, v, i):
        i = min(max(i, 0), len(s.R[v]) - 1)
        if (v, i) not in s.c:
            a = i
            while not s.R[v][a][2] and a > 0: a -= 1
            b = i + 1
            while b < len(s.R[v]) and not s.R[v][b][2]: b += 1
            o, n = s.R[v][a][0], sum(q[1] for q in s.R[v][a:b])
            with open(KOK + KAYIT[v] + '/video.h264', 'rb') as f: f.seek(o); h = f.read(n)
            y = tempfile.mktemp('.h264'); open(y, 'wb').write(h); c = cv2.VideoCapture(y, cv2.CAP_FFMPEG); k = a
            while True:
                ok, g = c.read()
                if not ok: break
                s.c[(v, k)] = g; s.sira.append((v, k)); k += 1
            c.release(); os.remove(y)
            while len(s.sira) > 150: s.c.pop(s.sira.pop(0), None)
        return s.c.get((v, i))
class Goz(Arka):
    ODA = 1.12
    def __init__(s, kule):
        J = kule[:, 1:3]; m = J.mean(0); s.oda = m + (J[np.argsort(np.arctan2(*(J - m).T))] - m) * s.ODA; s.depo = Depo(); s._g = {}; s._m = {}; s.gm = [torch.from_numpy(govde.maske(v)).to(D)[None, None].repeat(1, 3, 1, 1) for v in (0, 1)]
    def ham(s, a):
        if a not in s._g:
            while len(s._g) > 8: s._g.pop(next(iter(s._g)))
            g = torch.from_numpy(s.depo.al(*a)).to(D).permute(2, 0, 1)[None].float() / 255; g.dikis = s.dikis(a, g); s._g[a] = g
        return s._g[a]
    def dikis(s, a, g):
        v, i = a; q = []
        for j in (i - 1, i, i + 1):
            h = s.depo.al(v, j)
            if h is None: continue
            if (v, j) not in s._m: s._m[(v, j)] = arka.dikis_bedel(torch.from_numpy(h).to(D).permute(2, 0, 1)[None].float() / 255)
            q.append(s._m[(v, j)])
        while len(s._m) > 60: s._m.pop(next(iter(s._m)))
        return arka.dikis_coz(sum(x[0] for x in q) / len(q), sum(x[1] for x in q) / len(q))
    def yon(s, kay, x, z, yaw, egim, fov, w, h):
        "ekranın her noktasının, ham kareyi çeken kameradaki yönü (oda duvarı ve zemin bilinen yüzeylerdir)"
        F = w / 2 / np.tan(np.radians(fov / 2)); R = torch.tensor(arka.don_(yaw, egim), device=D, dtype=torch.float32); v, u = torch.meshgrid(torch.arange(h, device=D) + .5, torch.arange(w, device=D) + .5, indexing='ij'); d = torch.stack([(u - w / 2) / F, -(v - h / 2) / F, torch.ones_like(u)], -1) @ R.T
        duv = s.duvar(x, z, d); zem = torch.where(d[..., 1] < -1e-4, -arka.YUK / torch.clamp(d[..., 1], max=-1e-4), torch.full_like(duv, 1e9)); n = torch.minimum(duv, zem)
        return torch.stack([x - kay[2] + d[..., 0] * n, d[..., 1] * n, z - kay[3] + d[..., 2] * n], -1) @ torch.tensor(arka.don_(kay[4], 0), device=D, dtype=torch.float32)
    def ciz(s, kay, ek, x, z, yaw, egim=4., fov=95., w=1920, h=1080, net=.45):
        "kay: en yakın ham kare, ek: robotun kendisini kapatmak için aynı yerden başka yöne bakan kareler. Satır: kayıt, sıra, x, z, yön"
        al = lambda k: (int(k[0]), int(k[1])); p = s.yon(kay, x, z, yaw, egim, fov, w, h); c = arka.ornek(s.ham(al(kay)), p); m = arka.ornek(s.gm[int(kay[0])], p)[:, :1].clamp(0, 1)
        for e in ek:
            if m.max() < .02: break
            q = s.yon(e, x, z, yaw, egim, fov, w, h); b = arka.ornek(s.ham(al(e)), q); n = arka.ornek(s.gm[int(e[0])], q)[:, :1].clamp(0, 1); o = ((1 - m) * (1 - n)); halka = o * (bul(m, 14.) > .02)      # delik çevresinde iki karenin rengi eşitlenir
            if halka.sum() > 200: b = b * ((c * halka).sum((2, 3), True) / (b * halka).sum((2, 3), True).clamp(min=1e-3)).clamp(.6, 1.6)
            y = (bul(m, 5.) * 2.2).clamp(0, 1).maximum(m) * (1 - n); c = c * (1 - y) + b * y; m = torch.minimum(m, n)
        kalan = float(m.mean())
        if kalan > 1e-4:      # hiçbir karenin görmediği küçük köşe: çevredeki zemin yayılır
            m = (bul(m, 6.) * 3).clamp(0, 1).maximum(m); k = 8; a = 1 - (m > .02).float(); y, n = TF.avg_pool2d(c * a, k), TF.avg_pool2d(a, k); dol = torch.zeros_like(y); dolu = torch.zeros_like(n)
            for sig in (1.5, 4., 10., 25.): nn = arka.bulanik(n.repeat(1, 3, 1, 1), sig)[:, :1]; yy = arka.bulanik(y, sig) / nn.clamp(min=1e-4); g = (nn > .02).float() * (1 - dolu); dol = dol + yy * g; dolu = dolu + g
            c = c * (1 - m) + TF.interpolate(dol, size=(h, w), mode='bilinear', align_corners=False) * m
        if net:
            for sig, g in ((1.6, .5), (4., .5)): c = c + net * g * (c - arka.bulanik(c, sig))
        return (c.clamp(0, 1)[0].permute(1, 2, 0) * 255 + .5).byte().cpu().numpy(), kalan
def ortu(w=96, h=54, egim=4., fov=95., adim=5):
    "robot gövdesinin kadrajda kapladığı yer: [kayıt, robot yönü - bakış yönü (5 derecelik), piksel]"
    F = w / 2 / np.tan(np.radians(fov / 2)); v, u = torch.meshgrid(torch.arange(h, device=D) + .5, torch.arange(w, device=D) + .5, indexing='ij'); d = torch.stack([(u - w / 2) / F, -(v - h / 2) / F, torch.ones_like(u)], -1); r = []
    for k in (0, 1):
        g = torch.from_numpy(govde.maske(k)).to(D)[None, None].repeat(1, 3, 1, 1); r.append([arka.ornek(g, d @ torch.tensor(arka.don_(0, egim), device=D, dtype=torch.float32).T @ torch.tensor(arka.don_(a, 0), device=D, dtype=torch.float32))[0, 0].clamp(0, 1).flatten().cpu().numpy() for a in range(0, 360, adim)])
    return np.array(r, np.float32)
if __name__ == '__main__':
    z = np.load(sys.argv[1]); t, P, q, e = z['t'], z['P'], z['sec'], z['ek']; g = Goz(z['kule']); I = []
    for a in map(float, sys.argv[3:]):
        i = int(a * FPS); j = min(i // 2, len(q) - 1); r = q[j]; im, k = g.ciz(r, e[j], *P[i], w=960, h=540); im = im.copy(); cv2.putText(im, f'{a:.1f} hata {np.hypot(*(r[2:4]-P[i,:2]))*100:.0f} ek {[int(np.hypot(*(b[2:4]-P[i,:2]))*100) for b in e[j]]} delik {k*100:.1f}', (10, 30), 0, .7, (0, 0, 255), 2); I.append(im)
    while len(I) % 4: I.append(I[0] * 0)
    cv2.imwrite(sys.argv[2], np.vstack([np.hstack(I[j:j + 4]) for j in range(0, len(I), 4)]))
