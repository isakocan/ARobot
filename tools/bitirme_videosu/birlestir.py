"""Oyunun çizdiği katmanı (ar, hud) aynı anın net kamera görüntüsüyle doğrusal ışıkta birleştirir (ekran kartında)."""
from arka import *
class Birlestir:
    def __init__(s, ara, t0, t1, net=.55):
        s.A = Arka(ara, t0, t1); s.p = np.genfromtxt(ara + '/cekim/plan.csv', delimiter=',', names=True); s.d = ara + '/cekim'; s.net = net
    def no(s, t): return int(np.argmin(abs(s.p['t'] - t)))
    def arka(s, i, w=1920, h=1080):
        r = s.p[i]; return s.A.cek(r['t'], r['x'], r['z'], r['bak'] + r['ek'], r['egim'], r['fov'], w=w, h=h, net=s.net)
    @staticmethod
    def koy(g, *K):
        "K: (katman, güç) çiftleri, sırayla üste konur"
        c = torch.from_numpy(g).to(D).float().div_(255).pow_(2.2)
        for k, a in K:
            if a <= 0: continue
            t = torch.from_numpy(k).to(D).float().div_(255); c = t[..., :3].pow(2.2) * a + (1 - t[..., 3:] * a) * c
        return c.clamp_(0, 1).pow_(1 / 2.2).mul_(255).add_(.5).clamp_(0, 255).byte().cpu().numpy()
    def oku(s, tur, i): return cv2.imread(f'{s.d}/{tur}/{i:05d}.png', cv2.IMREAD_UNCHANGED)
    def kare(s, i, ar=1., hud=1.): return s.koy(s.arka(i), *[(s.oku(t, i), a) for t, a in (('ar', ar), ('hud', hud)) if a > 0])
