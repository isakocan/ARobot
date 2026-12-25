"""Açılış geçişi için: her oyun karesinde ham 360 görüntünün hangi açıyla çizildiğini bulur (gerçek oda ile oyun üst üste otursun).
  python tools/bitirme_videosu/hizala.py <başlangıç sn> <bitiş sn> <çıktı.npz>"""
import sys
from multiprocessing import Pool
from kaynak import *
from scipy.optimize import minimize
W, H = 384, 198; FPS = 30; GEC = (0., .04, .08, .12)
M = np.zeros((H, W), bool); M[36:97, 48:332] = 1
def gri(a): return cv2.GaussianBlur(cv2.cvtColor(a, cv2.COLOR_BGR2GRAY), (0, 0), 1.3).astype(np.float32)
def parca(a):
    t0, n = a; cv2.setNumThreads(1); c = cv2.VideoCapture(EKRAN); c.set(cv2.CAP_PROP_POS_MSEC, t0 * 1000); R = ham_kareler(t0 - .3, t0 + n / FPS); T = np.array([r[0] for r in R]); p = None; S = []
    for i in range(n):
        t = t0 + i / FPS; v, e = c.read(); e = gri(cv2.resize(e[30:1018], (W, H), interpolation=cv2.INTER_AREA))[M]; e -= e.mean(); en = None
        def sk(q, g):
            b = gri(bakis(g, *q, W, H, 0, cv2.INTER_LINEAR))[M]; b -= b.mean(); return -(e @ b) / np.sqrt((e @ e) * (b @ b) + 1)
        for k in sorted({max(0, np.searchsorted(T, t - g) - 1) for g in GEC}):
            g = R[k][1]
            if p is None: p = min((sk((y, -3.8, 88), g), (y, -3.8, 88)) for y in range(-32, 33, 4))[1]
            s0 = np.array(p, float); r = minimize(sk, s0, args=(g,), method='Nelder-Mead', options=dict(maxiter=28, initial_simplex=[s0, s0 + [1.5, 0, 0], s0 + [0, .8, 0], s0 + [0, 0, 1.5]]))
            if en is None or r.fun < en[0]: en = (r.fun, T[k], *r.x)
        p = en[2:]; S.append((t, *en))
    c.release(); return S
if __name__ == '__main__':
    a, b, cik = float(sys.argv[1]), float(sys.argv[2]), sys.argv[3]; N = round((b - a) * FPS); k = 10; s = [N * i // k for i in range(k + 1)]
    with Pool(k) as p: r = sum(p.map(parca, [(a + x / FPS, y - x) for x, y in zip(s, s[1:])]), [])
    r = np.array(r); np.savez(cik, r=r); print('benzerlik ortanca %.3f en kötü %.3f' % (-np.median(r[:, 1]), -r[:, 1].max()), 'yön', r[::15, 3].round(1), 'eğim', np.median(r[:, 4]).round(2), 'açı', r[::15, 5].round(1))
