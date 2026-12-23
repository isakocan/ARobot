"""Kamera yüksekliği ve zemin hareketinin ölçeği doğru mu: yere konan eşya robot ilerleyince kayıyor mu?
  python tools/konum_olcum/zemin_olcek.py <kayıt klasörü> <calistir.py çıktısı.npz> [...]

1) Zemindeki doku parçaları, işaretlerden bulunan 32-55 cm'lik yolun iki ucunda hangi kamera yüksekliğinde üst üste geliyor.
   Motordaki H_KAM bu değerden %e sapıksa yerdeki eşya her 1 m'de e cm kayar.
2) İşaretten ölçülen yaklaşma / zeminden ölçülen hareket (A.odo_olcek bu oranı 1 yapmalı). Uzaklığa göre değişmemeli,
   değişiyorsa köşe bulma uzakta yanlıdır.
Birim işaret ölçeğidir (kenar 18 cm sayılır): başka boyda basılmış işaretle H_KAM da o oranda değişir."""
import sys, numpy as np, cv2
from concurrent.futures import ProcessPoolExecutor
from ham import don, L1, L2, L2D
from oku import kareler
HS = np.arange(.160, .2061, .002); YAN, ILERI = 2.05, -.35
n = 41; uu, vv = np.meshgrid((np.arange(n) - n // 2) * .006, (n // 2 - np.arange(n)) * .006)
YER = [(a, r) for a in (0, 15, -15, 30, -30, 50, -50, 130, -130, 150, -150, 165, -165, 180) for r in (.45, .6, .75, .9, 1.05, 1.2)]
def piksel(d, EG):
    d = d / np.linalg.norm(d, axis=-1, keepdims=True) @ EG.T
    c = np.stack([-d[..., 1], d[..., 0], d[..., 2]], -1); on = c[..., 2] >= 0
    k2 = np.stack([-c[..., 0], c[..., 1], -c[..., 2]], -1) @ L2D.T; k = np.where(on[..., None], c, k2); L = np.where(on[..., None], np.array(L1), np.array(L2))
    th = np.arccos(np.clip(k[..., 2], -1, 1)); m = np.maximum(np.hypot(k[..., 0], k[..., 1]), 1e-12); r = th * (1 + L[..., 3] * (th * th - 1)) * L[..., 2]
    return (L[..., 0] + k[..., 0] / m * r).astype(np.float32), (L[..., 1] - k[..., 1] / m * r).astype(np.float32)
def yama(g, X, Z, H, EG):
    t = cv2.remap(g, *piksel(np.stack([X, np.full_like(X, -H), Z], -1), EG), cv2.INTER_LINEAR).astype(np.float32)
    return (t - cv2.GaussianBlur(t, (0, 0), 4))[4:-4, 4:-4]
def ciftler(P, adet=160):
    ok = (P[:, 4] > 0) & (P[:, 9] > .9); C = []
    for a in range(0, len(P) - 60, 3):
        for k in range(10, 60, 3):
            b = a + k
            if not ok[a:b + 1].all(): break
            d = P[b, 1:3] - P[a, 1:3]; dy = np.radians((P[b, 3] - P[a, 3] + 180) % 360 - 180)
            if abs(np.degrees(dy)) > 12: break
            if .32 < np.hypot(*d) < .55: C.append((a, b, d, dy, np.radians(P[a, 3]))); break
    s = sorted(np.random.default_rng(1).permutation(len(C))[:adet]); return [C[i] for i in s]
def isle(G):
    EG = don(0, 0, YAN) @ don(-ILERI, 0, 0); S = np.zeros(len(HS)); say = 0
    for A, B, t, dy in G:
        c, s = np.cos(dy), np.sin(dy)
        for a, r in YER:
            x, z = np.sin(np.radians(a)) * r, np.cos(np.radians(a)) * r; xb, zb = (x - t[0]) * c - (z - t[1]) * s, (x - t[0]) * s + (z - t[1]) * c
            if not .42 < np.hypot(xb, zb) < 1.25 or 70 < abs(np.degrees(np.arctan2(xb, zb))) < 110: continue
            X, Z = x + uu, z + vv; X0, Z0 = X - t[0], Z - t[1]; v = []
            for H in HS:
                p, q = yama(A, X, Z, H, EG), yama(B, X0 * c - Z0 * s, X0 * s + Z0 * c, H, EG); v.append((p * q).sum() / np.sqrt((p * p).sum() * (q * q).sum() + 50. * p.size))
            if max(v) < .25: continue                     # dokusuz ya da örtülü yer
            S += np.clip(v, -.1, 1); say += 1
    return S, say
def yukseklik(kl, P):
    C = ciftler(P); ist = {i for c in C for i in c[:2]}; K = {i: g for i, (t, g) in enumerate(kareler(kl)) if i in ist}; G = []
    for a, b, d, dy, yw in C:
        if K.get(a) is None or K.get(b) is None: continue
        c, q = np.cos(yw), np.sin(yw); G.append((K[a], K[b], np.array([d[0] * c - d[1] * q, d[0] * q + d[1] * c]), dy))
    with ProcessPoolExecutor(6) as ex: R = list(ex.map(isle, [G[i::6] for i in range(6)]))
    S = sum(r[0] for r in R); m = sum(r[1] for r in R); j = int(np.clip(S.argmax(), 1, len(HS) - 2)); e = HS[j] + .001 * (S[j - 1] - S[j + 1]) / (S[j - 1] - 2 * S[j] + S[j + 1])
    return e, m, S.max() / m, np.interp(.189, HS, S) / m
def oran(H, K=8):
    say = {}
    T = [{k: r[:3] for k, r in enumerate(x[1:]) if np.isfinite(r[0]) and r[6] < .8} for x in H]
    for i in range(len(H) - K):
        if not T[i] or not T[i + K] or not np.isfinite(H[i + 1:i + K + 1, 0, :3]).all(): continue
        px = pz = ya = 0.
        for dx, dz, dw in H[i + 1:i + K + 1, 0, :3]:
            a = ya + np.radians(dw) / 2; px += dx * np.cos(a) + dz * np.sin(a); pz += -dx * np.sin(a) + dz * np.cos(a); ya += np.radians(dw)
        if np.hypot(px, pz) < .06 or abs(np.degrees(ya)) > 12: continue
        for k in T[i].keys() & T[i + K].keys():
            t0, t1 = T[i][k], T[i + K][k]; d0 = np.hypot(t0[0], t0[2]); o = (px * t0[0] + pz * t0[2]) / d0; y = d0 - np.hypot(t1[0], t1[2])
            if abs(o) > .05 and abs(y - o) < .25: say.setdefault(min(5, int((d0 - .6) / .4)), []).append((o, y, d0))
    for b in sorted(say):
        a = np.array(say[b])
        if len(a) >= 40: print('   %.1f m: yaklaşma / zemin %.3f  (n=%d)' % (a[:, 2].mean(), (a[:, 0] * a[:, 1]).sum() / (a[:, 0] ** 2).sum(), len(a)))
    a = np.concatenate([np.array(v) for v in say.values()]); print('   hepsi: %.3f' % ((a[:, 0] * a[:, 1]).sum() / (a[:, 0] ** 2).sum()), flush=True)
if __name__ == '__main__':
    for f in sys.argv[2:]:
        s = np.load(f); print(f.replace('\\', '/').split('/')[-1]); oran(s['H']); e, m, tepe, simdi = yukseklik(sys.argv[1], s['P'])
        print('   zemin en iyi %.4f m yükseklikte örtüşüyor (%d parça, örtüşme %.3f, 0.189 m iken %.3f)' % (e, m, tepe, simdi), flush=True)
