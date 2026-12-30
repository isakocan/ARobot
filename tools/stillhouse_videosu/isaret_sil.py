"""Oyunda işaretlerin üstünde kule durur. Kule ince olduğu için arkasında kalan kâğıt işaret, odanın kendi duvarıyla kapatılır. Kapı işareti (0) zaten tümüyle örtülüdür.
  python tools/stillhouse_videosu/isaret_sil.py <sahne klasörü> <esle.npz>      önce kareler -> ham taşınır, sonuç kareler'e yazılır"""
import os, sys
from concurrent.futures import ThreadPoolExecutor
import cv2, numpy as np
yer, L = sys.argv[1], np.load(sys.argv[2])['kule']; cv2.setNumThreads(1); H_, YUK, EG = 8., .189, np.radians(4.)
if not os.path.exists(yer + '/ham'): os.rename(yer + '/kareler', yer + '/ham')
os.makedirs(yer + '/kareler', exist_ok=True); P = np.loadtxt(yer + '/poz.csv', delimiter=',', skiprows=1, usecols=(2, 3, 4))
AY = cv2.aruco.DetectorParameters(); AY.minMarkerPerimeterRate = .01; AY.adaptiveThreshWinSizeMax = 43; AR = [cv2.aruco.ArucoDetector(cv2.aruco.getPredefinedDictionary(cv2.aruco.DICT_4X4_50), AY) for _ in range(7)]
aci = lambda i, a, b: (np.arctan2(a - P[i, 0], b - P[i, 1]) - np.radians(P[i, 2]) + np.pi) % (2 * np.pi) - np.pi
def bul(i):
    "işaretin görüntüdeki yeri ile hesaplanan yeri arasındaki açı farkı"
    g = cv2.imread(f'{yer}/ham/{i:06d}.jpg'); h, w = g.shape[:2]; g = g[int(h * .3):int(h * .72)]; F = w / 2 / np.tan(np.radians(47.5)); c, n, _ = AR[i % 7].detectMarkers(cv2.resize(g, None, fx=1.5, fy=1.5, interpolation=cv2.INTER_CUBIC)); r = []
    for q, k in zip(c, [] if n is None else n.ravel()):
        for m, a, b, _ in L:
            if m == k:
                f = np.arctan((q[0][:, 0].mean() / 1.5 - w / 2) / F) - aci(i, a, b)
                if abs(f) < .3: r.append((i, int(k), f))
    return r
with ThreadPoolExecutor(7) as E: BUL = np.array([x for r in E.map(bul, range(len(P))) for x in r] or [(0, -1, 0)], float)
def kay(i, n):
    q = BUL[BUL[:, 1] == n]
    if not len(q): return 0., 0
    k = np.abs(q[:, 0] - i); m = k <= 45
    return (float(np.average(q[m, 2], weights=1 / (1 + k[m]) ** 2)), int(k.min())) if m.any() else (0., 99)
def is_(i):
    g = cv2.imread(f'{yer}/ham/{i:06d}.jpg'); h, w = g.shape[:2]; F = w / 2 / np.tan(np.radians(47.5)); x, z, y = P[i]; o = g.astype(np.float32)
    for n, a, b, _ in L:
        if n == 0: continue
        d = np.hypot(a - x, b - z); ek, uz = kay(i, n); e = aci(i, a, b) + ek
        if abs(e) > 1.0 or d < .25: continue
        ya = .15 / d + (.016 if uz < 6 else .055 if d < 3 else .085); u0, u1 = [w / 2 + F * np.tan(np.clip(e + k * ya, -1.3, 1.3)) for k in (-1, 1)]; der = max(.2, d * np.cos(e)); v = lambda yk: h / 2 - F * np.tan(np.arctan2(yk - YUK, der) + EG)
        u0, u1, v0, v1 = int(u0), int(u1), int(v(.34) - .012 * F), int(v(-.02) + .008 * F); c = max(6, int((u1 - u0) * .12))
        if u1 < 0 or u0 >= w: continue
        v0, v1 = max(0, v0), min(h, v1); S = [o[v0:v1, max(0, q - c):max(0, q) + c].mean(1) if 0 <= q < w else None for q in (u0, u1)]; S = [S[0] if S[0] is not None else S[1], S[1] if S[1] is not None else S[0]]
        if S[0] is None or v1 - v0 < 4: continue
        t = np.clip((np.arange(max(0, u0), min(w, u1)) - u0) / max(1, u1 - u0), 0, 1)[None, :, None]; r = S[0][:, None] * (1 - t) + S[1][:, None] * t; r += np.random.default_rng(i).normal(0, 1.5, r.shape[:2] + (1,))
        X, Y = np.meshgrid(np.arange(r.shape[1]) + max(0, u0) - u0, np.arange(r.shape[0])); fx, fy = max(4, (u1 - u0) * .10), max(3, (v1 - v0) * .10); m = np.clip(np.minimum(np.minimum(X, u1 - u0 - X) / fx, np.minimum(Y, r.shape[0] - Y) / fy), 0, 1)[..., None]; q = o[v0:v1, max(0, u0):min(w, u1)]; q[:] = q * (1 - m) + r * m
    cv2.imwrite(f'{yer}/kareler/{i:06d}.jpg', o.clip(0, 255).astype(np.uint8), [1, 94])
with ThreadPoolExecutor(6) as E: list(E.map(is_, range(len(P))))
print(yer, len(P))
