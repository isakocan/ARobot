"""ham sahne karelerinde görünen kâğıt işaretlerin yeri (kutu): isaret_sil.py ile aynı ölçüm"""
import numpy as np, cv2
def yerler(yer, npz):
    L = np.load(npz)['kule']; P = np.loadtxt(yer + '/poz.csv', delimiter=',', skiprows=1, usecols=(2, 3, 4)); d = cv2.aruco.ArucoDetector(cv2.aruco.getPredefinedDictionary(cv2.aruco.DICT_4X4_50)); son = {}
    def f(i):
        g = cv2.imread(f'{yer}/ham/{i:06d}.jpg'); h, w = g.shape[:2]; F = w / 2 / np.tan(np.radians(47.5)); y0 = int(h * .3); c, n, _ = d.detectMarkers(cv2.resize(g[y0:int(h * .72)], None, fx=1.5, fy=1.5, interpolation=cv2.INTER_CUBIC)); r = []
        bul = {int(k): q[0] / 1.5 + (0, y0) for q, k in zip(c, [] if n is None else n.ravel())}
        for k, a, b, _ in L:
            e = (np.arctan2(a - P[i, 0], b - P[i, 1]) - np.radians(P[i, 2]) + np.pi) % (2 * np.pi) - np.pi
            if abs(e) > .85: continue
            m = np.array([w / 2 + F * np.tan(e), h * .45])
            if int(k) in bul: q = bul[int(k)]; o = q.mean(0) - m; s = np.ptp(q, 0).max() * .72; son[k] = son.get(k, (o, s)) if False else (o, s, i)
            if k in son and i - son[k][2] < 40: o, s = son[k][:2]; x, y = m + o; r.append((x - s, y - s, x + s, y + s))
        return r
    return f
