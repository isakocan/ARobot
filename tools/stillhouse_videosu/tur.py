"""27 Aralık telefon turunun (Ifrit) yolunu, aynı odada robotla çekilmiş ham 360 kayıtların karelerine eşler.
Telefon turunda görüntü yok, yalnız konum ve olay günlüğü var. Her an için aynı yere en yakın ham kare seçilir, seçilen kareler olabildiğince art arda gelir.
  python tools/stillhouse_videosu/tur.py <tur günlüğü klasörü> <çıktı .npz>"""
import csv, json, sys
import numpy as np
from scipy.ndimage import gaussian_filter1d, median_filter
KOK = 'C:/Users/PC/Desktop/ARobot/veri_setleri/turlar/'
KAYIT = ['2026-12-27_00-21-57_hizli', '2026-12-26_22-33-13_hizli']; FPS = 30
def olaylar(p):
    r = []
    for l in open(p + '/olaylar.jsonl', encoding='utf8', errors='replace'):
        try: r.append(json.loads(l))
        except ValueError: pass
    return r
def uyum(a, b):
    "a -> b katı dönüşüm: b = a @ R.T + t"
    o = sorted(set(a) & set(b)); P = np.array([a[i][:2] for i in o]); Q = np.array([b[i][:2] for i in o]); p, q = P - P.mean(0), Q - Q.mean(0); U, _, V = np.linalg.svd(p.T @ q); R = V.T @ np.diag([1, np.sign(np.linalg.det(V.T @ U.T))]) @ U.T; return R, Q.mean(0) - R @ P.mean(0)
def tur_yolu(p):
    "telefon turunun süzülmüş yolu (30 kare/sn) ve kuleleri"
    o = olaylar(p); L = {x['id']: (x['x'], x['z'], np.radians(x.get('aci', 0))) for x in o if x['olay'] == 'kule'}; d = [r for r in csv.DictReader(open(p + '/durum.csv'))]
    d = np.array([[float(r[k]) for k in ('t_ms', 'x', 'z', 'yaw')] for r in d]); d[:, 3] = np.degrees(np.unwrap(np.radians(d[:, 3]))); t = np.arange(0, d[-1, 0] / 1000, 1 / FPS); P = np.stack([np.interp(t, d[:, 0] / 1000, d[:, j]) for j in (1, 2, 3)], 1)
    for j in range(3): P[:, j] = gaussian_filter1d(median_filter(P[:, j], 9), (6, 6, 4)[j])
    return t, P, L, o
def havuz(L):
    "ham karelerin telefon turu ekseninde pozu: kayıt no, kare sırası (kareler.csv), x, z, yön, dönüş hızı"
    H, I = [], {}
    for v, k in enumerate(KAYIT):
        J = {q['id']: (q['x'], q['z'], q['aci']) for q in json.load(open(KOK + k + '/hizli/pist.json', encoding='utf8'))['isaretler']}; R, s = uyum(J, L); don = np.degrees(np.arctan2(R[0, 1], R[0, 0])); I[v] = {n: (*(np.array(q[:2]) @ R.T + s), q[2] + np.radians(don)) for n, q in J.items()}
        d = np.array([[float(r[c]) for c in ('t_ms', 'ekrandaki_kare', 'x', 'z', 'yaw', 'guven')] for r in csv.DictReader(open(KOK + k + '/durum.csv'))]); kr = [(int(r['kare']), float(r['t_ms'])) for r in csv.DictReader(open(KOK + k + '/kareler.csv'))]; sira = {a: i for i, (a, _) in enumerate(kr)}
        d = d[(d[:, 5] > .6) & (d[:, 1] > 0)]; _, u = np.unique(d[:, 1], return_index=True); d = d[u]; y = np.degrees(np.unwrap(np.radians(d[:, 4]))); w = np.abs(np.gradient(y) / np.maximum(np.gradient(d[:, 0] / 1000), .02)); P = d[:, 2:4] @ R.T + s
        H += [(v, sira[int(r[1])], *P[i], y[i] + don, w[i]) for i, r in enumerate(d) if int(r[1]) in sira]
    return np.array(H), I
def fark(a): return np.abs((a + 180) % 360 - 180)
def yonler(d): return (fark(d) / 60) ** 2      # robotun gövdesi olabildiğince kadraj dışında
def esle(P, H, K=500, yasak=None, hedef=None, uz=.10, yonp=.15):
    "her an için ham kare (Viterbi): yakınlık + art arda akış. P 15 kare/sn"
    from scipy.spatial import cKDTree
    m = (H[:, 5] < 60) & (H[:, 1] > 1000) & ((H[:, 0] == 0) | ((H[:, 1] < 12000) & (H[:, 1] > 3000)))      # başta konum daha oturmamış, 26 Aralık kaydının sonunda insanlar var, kullanılmaz
    if yasak is not None: m &= ~yasak
    ix = np.flatnonzero(m); dort = lambda xz, y: np.c_[xz, yonp * np.cos(np.radians(y)), yonp * np.sin(np.radians(y))]; T = cKDTree(dort(H[ix, 2:4], H[ix, 4])); _, a = T.query(dort(P[:, :2], P[:, 2]), K); a = ix[a]; d = np.hypot(*(H[a, 2:4] - P[:, None, :2]).transpose(2, 0, 1)); dy = np.abs((H[a, 4] - P[:, 2, None] + 180) % 360 - 180); C = (d / uz) ** 2 + (yonler(H[a, 4] - P[:, 2, None]) if hedef is None else hedef(H, a, P));
    kk = np.argsort(C, 1)[:, :70]; a = np.take_along_axis(a, kk, 1); C = np.take_along_axis(C, kk, 1); M = C[0]; iz = np.zeros(a.shape, int)
    for i in range(1, len(P)):
        s = H[a[i - 1]], H[a[i]]; ayni = s[0][:, None, 0] == s[1][None, :, 0]; df = s[1][None, :, 1] - s[0][:, None, 1]; g = np.where(ayni & (np.abs(df) <= 4), .15 * np.abs(np.abs(df) - 1), 6 + 4 * (~ayni)); q = M[:, None] + g; iz[i] = q.argmin(0); M = q.min(0) + C[i]
    r = np.zeros(len(P), int); r[-1] = M.argmin()
    for i in range(len(P) - 1, 0, -1): r[i - 1] = iz[i, r[i]]
    return a[np.arange(len(P)), r]
if __name__ == '__main__':
    t, P, L, o = tur_yolu(sys.argv[1]); H, I = havuz(L); print('ham kare', len(H), 'işaret farkı', {v: {n: round(float(np.hypot(*(np.array(I[v][n][:2]) - L[n][:2]))), 3) for n in L if n in I[v]} for v in I})
    n = len(P[::2]); s = np.concatenate([esle(P[::2][i:i + 1800], H) for i in range(0, n, 1800)]); q = H[s]; e = np.hypot(*(q[:, 2:4] - P[::2, :2]).T); at = (np.abs(np.diff(q[:, 1])) > 4) | (np.diff(q[:, 0]) != 0); T = t[::2]; dy = np.abs((q[:, 4] - P[::2, 2] + 180) % 360 - 180)
    for a in range(0, int(T[-1]), 10): m = (T >= a) & (T < a + 10); print(f'{a}: ort {e[m].mean()*100:.0f} cm, en çok {e[m].max()*100:.0f}, kesme {at[m[1:]].sum()}, yön {dy[m].mean():.0f}/{dy[m].max():.0f}', end=' | ')
    # gövdenin kapattığı yeri doldurmak için: yakın yerden, birlikte bakınca en az delik bırakan iki kare daha
    from arka360 import ortu
    O = ortu(); no = lambda h, y: h[..., 0].astype(int) * 72 + (np.round((h[..., 4] - y) / 5).astype(int) % 72); M = O.reshape(144, -1); M = (M > .1).astype(np.float32); B = M[no(q, P[::2, 2])]; EK = []
    print('ilk karede gövde %', (B.mean(1) * 100).mean().round(1))
    ust = np.zeros((54, 96), np.float32); ust[:27] = 1; ust = ust.ravel()      # zeminin üstünde kalan (anten) uzaktan doldurulamaz, zemin doldurulur
    for uz, yp, ag in ((.16, .5, 900 * (ust * 6 + .3)), (.35, 1., 900 * np.ones_like(ust)), (.35, 1., 900 * np.ones_like(ust))):
        KB = (B * ag) @ M.T / M.shape[1]; L_ = []
        for i in range(0, n, 1800):
            A = KB[i:i + 1800]; L_.append(esle(P[::2][i:i + 1800], H, K=900, uz=uz, yonp=yp, hedef=lambda H_, a_, P_: np.take_along_axis(A, no(H_[a_], P_[:, 2, None]), 1)))
        EK.append(H[np.concatenate(L_)]); B = B * M[no(EK[-1], P[::2, 2])]; print('ek kare uzaklığı cm', np.percentile(np.hypot(*(EK[-1][:, 2:4] - P[::2, :2]).T) * 100, [50, 90]).round(), 'kalan gövde %', np.percentile(B.mean(1) * 100, [50, 80, 95]).round(1))
    # ham görüntünün uzak kaldığı kısa yerlerde (kule dibi) yol en çok 30 cm kalacak kadar ham kareye çekilir
    fk = np.repeat(q[:, 2:4], 2, 0)[:len(P)] - P[:, :2]; u = np.hypot(*fk.T); it = fk * np.clip(1 - .30 / np.maximum(u, 1e-6), 0, 1)[:, None]; P = P.copy(); P[:, :2] += np.stack([gaussian_filter1d(it[:, j], 14) for j in (0, 1)], 1)
    np.savez(sys.argv[2], ek=np.stack(EK, 1), t=t, P=P, sec=q, hata=e, kule=np.array([[n, *L[n]] for n in sorted(L)]), isaret=np.array([[v, n, *I[v][n]] for v in I for n in I[v]]))
