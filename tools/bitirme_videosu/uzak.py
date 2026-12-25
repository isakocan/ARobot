"""Uzakta bulanık kaldığı için tanınmayan işaretleri de bulur: her işaretin beklenen görüntüsü (basılı desen, uzaklık, dönüklük) çevresinde aranır.
  python tools/bitirme_videosu/uzak.py <ara>   -> <ara>/uzak.npy: t, no, yön (robota göre, derece), yükseklik (derece), benzerlik"""
import sys
from multiprocessing import Pool
from kaynak import *
ARA = sys.argv[1]; Z = np.load(ARA + '/yol.npz'); K = Z['kare']; I = {int(r[0]): r[1:] for r in Z['isaret']}; YUK = .189
PD, GEN, YUKS, PAY = 8, 13., 7., 4.                      # piksel/derece, şablon yarı alanı, arama payı (derece)
DIC = cv2.aruco.getPredefinedDictionary(cv2.aruco.DICT_4X4_50)
def kagit(n, px=100):
    "21 x 29,7 cm kâğıt, ortasında 18 cm işaret (metre başına px*10 piksel)"
    k = np.full((297, 210), 235, np.uint8); k[58:238, 15:195] = cv2.resize(cv2.aruco.generateImageMarker(DIC, n, 180), (180, 180)); return k
KAG = {n: kagit(n) for n in I}
def yonler(w, h, yaw, el):
    u, v = np.meshgrid((np.arange(w) + .5 - w / 2) / PD, (h / 2 - np.arange(h) - .5) / PD); a, e = np.radians(yaw + u), np.radians(el + v); return np.stack([np.sin(a) * np.cos(e), np.sin(e), np.cos(a) * np.cos(e)], -1)
def sablon(n, x, z, yarig):
    "işaretin (x,z) noktasından görünüşü: gri değer ve örtü"
    m = np.array([I[n][0] - x, I[n][2] - YUK, I[n][1] - z]); yaw = np.degrees(np.arctan2(m[0], m[2])); el = np.degrees(np.arctan2(m[1], np.hypot(m[0], m[2]))); w = int(2 * yarig * PD) | 1; h = int(2 * yarig * 1.5 * PD) | 1
    a = I[n][3]; N = np.array([np.sin(a), 0, np.cos(a)]); N = -N if N @ m > 0 else N; sag = np.array([-N[2], 0, N[0]]); d = yonler(w, h, yaw, el); s = (m @ N) / np.minimum(d @ N, -1e-3); p = d * s[..., None] - m
    u, v = (p @ sag) * 1000 + 105, -p[..., 1] * 1000 + 148.5; c = abs(m @ N) / np.linalg.norm(m); S = cv2.remap(cv2.GaussianBlur(KAG[n], (0, 0), max(.6, np.linalg.norm(m) * 1000 * np.radians(.11))), u.astype(np.float32), v.astype(np.float32), cv2.INTER_LINEAR, borderValue=0); O = ((u > -3) & (u < 213) & (v > -3) & (v < 300)).astype(np.float32); return yaw, el, S.astype(np.float32), O, c
def ara(a):
    cv2.setNumThreads(1); C = []
    for t, g in ham_kareler(a + .21, a + 1.79):
        if not a <= t < a + 2: continue
        x, z, y = [float(np.interp(t, K[:, 0], K[:, j])) for j in (1, 2, 3)]; g = cv2.cvtColor(g, cv2.COLOR_BGR2GRAY)
        for n in I:
            uz = np.hypot(I[n][0] - x, I[n][1] - z)
            if uz < .9: continue
            yaw, el, S, O, c = sablon(n, x, z, max(1.6, np.degrees(.15 / uz) * 1.15))
            if c < .3: continue
            h, w = S.shape; H, W = h + int(2 * 1.6 * PD), w + int(2 * PAY * PD); q = cv2.remap(g, *ham.piksel(yonler(W, H, yaw - y, el)), cv2.INTER_CUBIC).astype(np.float32)
            if (S * O).max() < 40 or O.sum() < 30: continue
            R = cv2.matchTemplate(q, S, cv2.TM_CCOEFF_NORMED, mask=O); R = np.nan_to_num(R, nan=-1, posinf=-1, neginf=-1); _, b, _, (j, i) = cv2.minMaxLoc(R)
            if not (0 < i < R.shape[0] - 1 and 0 < j < R.shape[1] - 1): continue
            R2 = R.copy(); R2[max(0, i - 6):i + 7, max(0, j - 6):j + 7] = -1; f = lambda l, o, r: .5 * (l - r) / min(l - 2 * o + r, -1e-6); jj, ii = j + f(R[i, j - 1], b, R[i, j + 1]), i + f(R[i - 1, j], b, R[i + 1, j])
            C.append((t, n, yaw - y + (jj - (W - w) / 2) / PD, el - (ii - (H - h) / 2) / PD, b, b - R2.max(), uz, c))
    return C
if __name__ == '__main__':
    with Pool(10) as p: C = np.array(sum(p.map(ara, list(range(43, 130, 2)), chunksize=1), []))
    np.save(ARA + '/uzak.npy', C); print(len(C), 'güçlü', ((C[:, 4] > .75) & (C[:, 5] > .08)).sum())
