"""Robotun yolunu ve işaretlerin yerini, görülen bütün işaretlere (uzak.npy) birlikte oturtur.
  python tools/bitirme_videosu/oturt.py <ara>   -> <ara>/duzelt.npz: t, d (x, z metre, yön derece düzeltmesi), I (işaretler). yol.py varsa bunu uygular"""
import sys
import numpy as np
from scipy.optimize import least_squares
from scipy.sparse import lil_matrix, csr_matrix
ARA = sys.argv[1]; Z = np.load(ARA + '/yol.npz'); K = Z['kare']; J = Z['isaret']; C = np.load(ARA + '/uzak.npy'); C = C[(C[:, 4] > .7) & (C[:, 5] > .08)]; YUK = .189; fark = lambda a, b: (a - b + 180) % 360 - 180
T = np.unique(C[:, 0]); no = np.searchsorted(T, C[:, 0]); nl = [int(n) for n in J[:, 0]]; im = np.array([nl.index(int(n)) for n in C[:, 1]]); P0 = np.column_stack([np.interp(T, K[:, 0], K[:, j]) for j in (1, 2, 3)]); M0 = J[:, 1:4].copy(); N, Mn = len(T), len(nl)
SY, SE = .12, .15; dt = np.diff(T)
def ac(p): return p[:3 * N].reshape(N, 3), p[3 * N:].reshape(Mn, 3)
def kal(p):
    q, m = ac(p); P = P0 + q * [.1, .1, 1.]; M = M0 + m * .1; dx, dz = M[im, 0] - P[no, 0], M[im, 1] - P[no, 1]; u = np.hypot(dx, dz)
    r1 = fark(C[:, 2] + P[no, 2], np.degrees(np.arctan2(dx, dz))) / SY; r2 = (C[:, 3] - np.degrees(np.arctan2(M[im, 2] - YUK, u))) / SE
    s = lambda r: np.sign(r) * np.sqrt(2 * (np.sqrt(1 + (r / 2) ** 2) - 1)) * 2 ** .5      # aykırı ölçüm yumuşar
    dq = np.diff(q, axis=0) / np.sqrt(np.maximum(dt, .03) / .067)[:, None]; return np.concatenate([s(r1), s(r2), (dq * [.1 / .006, .1 / .006, 1 / .45]).ravel(), (q * [.1 / .10, .1 / .10, 1 / 3.]).ravel() * .3, (m * [.1 / .10, .1 / .10, .1 / .02]).ravel()])
n = len(C); R = 2 * n + 3 * (N - 1) + 3 * N + 3 * Mn; S = lil_matrix((R, 3 * N + 3 * Mn), dtype=np.int8)
for k in range(n):
    for b in (k, n + k): S[b, 3 * no[k]:3 * no[k] + 3] = 1; S[b, 3 * N + 3 * im[k]:3 * N + 3 * im[k] + 3] = 1
for i in range(N - 1):
    for c in range(3): S[2 * n + 3 * i + c, 3 * i + c] = 1; S[2 * n + 3 * i + c, 3 * i + 3 + c] = 1
b = 2 * n + 3 * (N - 1)
for i in range(3 * N + 3 * Mn): S[b + i, i] = 1
r = least_squares(kal, np.zeros(3 * N + 3 * Mn), jac_sparsity=csr_matrix(S), method='trf', x_scale=1., max_nfev=25, tr_solver='lsmr'); q, m = ac(r.x); q = q * [.1, .1, 1.]; M = M0 + m * .1
def olc(P, M): dx, dz = M[im, 0] - P[no, 0], M[im, 1] - P[no, 1]; return fark(C[:, 2] + P[no, 2], np.degrees(np.arctan2(dx, dz))), np.hypot(dx, dz)
for ad, (e, u) in (('önce', olc(P0, M0)), ('sonra', olc(P0 + q, M))):
    for a, b_ in ((.9, 2), (2, 3.5), (3.5, 7)): k = (u >= a) & (u < b_); print(ad, f'{a}-{b_} m', k.sum(), 'yön farkı ortanca %.2f p90 %.2f p98 %.2f' % tuple(np.percentile(abs(e[k]), [50, 90, 98])), 'yanda cm p90 %.1f' % np.percentile(np.radians(abs(e[k])) * u[k] * 100, 90))
print('düzeltme cm p50 p95', np.percentile(np.hypot(q[:, 0], q[:, 1]) * 100, [50, 95]).round(1), 'yön', np.percentile(abs(q[:, 2]), [50, 95]).round(2), 'işaret cm', dict(zip(nl, (m * 10).round(1).tolist())), 'kare', N, r.nfev)
Y = J.copy(); Y[:, 1:4] = M; np.savez(ARA + '/duzelt.npz', t=T, d=q, I=Y)
e, u = olc(P0 + q, M); az = fark(C[:, 2], 0)
if len(sys.argv) > 2:
    for k, nm in enumerate(nl): w = im == k; print(nm, w.sum(), 'ort %.2f p90 %.2f' % (e[w].mean(), np.percentile(abs(e[w]), 90)))
    for a in range(-180, 180, 20): w = (az >= a) & (az < a + 20); print(a, w.sum(), 'ort %.2f yakın %.2f uzak %.2f' % (np.median(e[w]), np.median(e[w & (u < 2.5)]), np.median(e[w & (u > 3)])), end=' | ')
    print(); [print(int(a), 'p90 %.2f' % np.percentile(abs(e[(C[:, 0] >= a) & (C[:, 0] < a + 4)]), 90), end=' ') for a in range(44, 130, 4)]
