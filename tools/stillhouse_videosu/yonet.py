"""Telefon turunun seçilen sahnelerini oyunun çekim kipine (yama/cekim_kipi.patch) hazırlar: yaratığın yolu, oyuncunun yaptıkları, robotun gördüğü.
Günlükte yaratığın yalnız hâli ve robota uzaklığı var. Yeri, bu uzaklıkları tutan ve olabildiğince görüntüde kalan en doğal yol olarak bulunur.
  python tools/stillhouse_videosu/yonet.py <tur günlüğü> <esle.npz> <çıktı kökü> <sahne> [bilgi]      (bilgi: kare çizmeden yalnız yolu ve özetini yazar)"""
import json, os, subprocess, sys
import numpy as np
from scipy.ndimage import gaussian_filter1d
from tur import olaylar, FPS
HAL = dict(Gizli=0, Geziyor=1, Yaklasiyor=2, Vuruyor=3, Cekiliyor=4, Kaciyor=5)
# ad: (başlangıç, bitiş, ayarlar, komutlar [tur saniyesi, komut])
SAHNE = {
 'kesif': (15.5, 29, dict(pil=.93, far=0, yuva='Mum Tuz Prizma', secili=0), [(22.1, 'far 1'), (24.1, 'far 0'), (26.1, 'far 1')]),
 'gel': (214.3, 223.6, dict(uzak=1.15, pil=.36, yuva='Prizma Tuz yok', secili=0), [(214.3, 'ilgi 0.4')]),
 'kule': (49.5, 58.8, dict(pil=.85, yuva='Mum Tuz Prizma', secili=0), []),
 'kanit': (105, 126, dict(pil=.66, yuva='Mum Tuz Prizma', secili=1), [(105, 'ilgi 0.15'), (107, 'alet Tuz {-19:.46}'), (108.6, 'sec 2'), (109.4, 'alet Prizma {15:.44}'), (111, 'sec 0'), (118.2, 'tepki Prizma'), (121.2, 'tepki Tuz')]),
 'kovala': (57, 84, dict(pil=.82, yuva='Mum Tuz Prizma', secili=0), [(57, 'ilgi 0.3'), (59.2, 'ilgi 0.6'), (60, 'ilgi 0.95'), (79.75, 'baglam'), (80.6, 'ilgi 0.2')]),
 'foto': (194.5, 208, dict(uzak=1.0, pil=.41, yuva='Prizma Tuz yok', secili=0), [(194.5, 'bolge 1.6 0.6'), (194.5, 'alet Mum 1.9 0.42'), (194.6, 'ilgi 0.3'), (196.3, 'ilgi 0.5'), (198.3, 'foto'), (201.35, 'mumbitir'), (201.4, 'ilgi 0.9'), (205.8, 'ilgi 0.3')]),
 'teshis': (251.5, 259.5, dict(pil=.28, yuva='Prizma Tuz yok', secili=0), [(252.3, 'defter 1'), (253, 'isaret Madde'), (253.8, 'isaret Isi'), (254.5, 'isaret Isik'), (255.3, 'teshis Ifrit'), (258.3, 'defter 0')]),
 'portal': (280, 288.5, dict(pil=.21, yuva='Prizma Tuz yok', secili=0), [(280.6, 'kapi 1'), (281.9, 'portalyuva 0 Termos'), (283.0, 'portal'), (283.1, 'sec 0')]),
 'kacti': (344.5, 361, dict(pil=.78, yuva='Termos Tuz Prizma', secili=0), [(344.5, 'ilgi 0.4'), (344.5, 'kurtulma 0.5'), (346.3, 'ilgi 0.6'), (349.3, 'bas 1'), (351.4, 'bas 0'), (351.2, 'ilgi 1'), (358.0, 'kulekir 1'), (359, 'ilgi 0.22')]),
 'yakala': (368.5, 393, dict(pil=.70, yuva='Termos Tuz Prizma', secili=0), [(368.5, 'teshis Ifrit'), (368.5, 'isaret Madde'), (368.5, 'isaret Isi'), (368.5, 'isaret Isik'), (368.5, 'gecmis 1 1 1'), (368.5, 'kirilmayok'), (368.5, 'kurtulma 2'), (368.5, 'ilgi 0.4'), (370, 'ilgi 0.6'), (379.7, 'bas 1'), (382.65, 'bas 0'), (386, 'rapor')]),
}
def yol(P, T, o, kule, uzak=1.4):
    "yaratığın kare kare yeri ve hâli"
    E = [x for x in o if x['olay'] == 'yaratik']; hal = np.zeros(len(T), int); D, W = np.full(len(T), np.nan), np.zeros(len(T))
    for a, b in zip(E, E[1:] + [dict(t=1e9, mesafe=9)]):
        m = (T >= a['t']) & (T < b['t']); hal[m] = HAL[a['simdi']]
        if a['simdi'] != 'Gizli': D[m] = np.interp(T[m], [a['t'], b['t']], [a['mesafe'], min(b['mesafe'], 2.4)]); D[m] = np.clip(D[m], .72 if a['simdi'] == 'Vuruyor' else .84, uzak); k = np.minimum(T[m] - a['t'], b['t'] - T[m]); W[m] = .12 + np.exp(-k / .25)
    C = np.zeros((len(T), 2)); yaw = np.zeros(len(T)); g = np.arange(-4.2, 4.4, .08); X, Z = np.meshgrid(g, g, indexing='ij'); ko = kule[:, 1:3]; m0 = ko.mean(0); S = ko[np.argsort(np.arctan2(*(ko - m0).T))]; dis = np.zeros_like(X)
    for a, b in zip(S, np.roll(S, -1, 0)): e = b - a; nrm = np.array([e[1], -e[0]]) / np.hypot(*e); nrm = nrm * np.sign(nrm @ (m0 - a)); dis = np.maximum(dis, .28 - ((X - a[0]) * nrm[0] + (Z - a[1]) * nrm[1]))
    duvar = (np.maximum(dis, 0) / .1) ** 2 * 3 + sum((np.maximum(.5 - np.hypot(X - a, Z - b), 0) / .1) ** 2 for a, b in ko)
    son = None; i = 0
    while i < len(T):
        if hal[i] == 0: i += 1; continue
        j = i
        while j < len(T) and hal[j] != 0: j += 1
        ad = np.arange(i, j, 6); M = None; iz = []
        for n in ad:
            r = P[n]; dx, dz = X - r[0], Z - r[1]; d = np.hypot(dx, dz); aci = np.abs((np.degrees(np.arctan2(dx, dz)) - r[2] + 180) % 360 - 180)
            c = duvar + W[n] * ((d - D[n]) / .07) ** 2 + (np.maximum(aci - 9, 0) / 15) ** 2 * (1.6 if hal[n] != 5 else .2) + (np.maximum(.62 - d, 0) / .05) ** 2
            if M is None: M = c; iz.append(None); continue
            hz = {1: 1.2, 2: .8, 3: 40., 4: 1., 5: .5}[hal[n]]; en = np.full_like(M, 1e9); q = np.zeros(M.shape, np.int16)
            for u in range(-2, 3):
                for v in range(-2, 3):
                    s = np.full_like(M, 1e9); s[max(u, 0):len(g) + min(u, 0), max(v, 0):len(g) + min(v, 0)] = M[max(-u, 0):len(g) + min(-u, 0), max(-v, 0):len(g) + min(-v, 0)]; s = s + hz * (u * u + v * v) * (1 if u * u + v * v <= 2 else 2.5); m = s < en; en[m] = s[m]; q[m] = (u + 2) * 5 + v + 2
            M = en + c; iz.append(q)
        a, b = np.unravel_index(M.argmin(), M.shape); K = [(g[a], g[b])]
        for q in iz[:0:-1]: k = q[a, b]; a, b = a - (k // 5 - 2), b - (k % 5 - 2); K.append((g[a], g[b]))
        K = np.array(K[::-1]); y = np.stack([np.interp(np.arange(i, j), ad, K[:, c]) for c in (0, 1)], 1); y = gaussian_filter1d(y, 6, axis=0, mode='nearest'); C[i:j] = y; i = j
    v = np.gradient(C, 1 / FPS, axis=0); rb = np.degrees(np.arctan2(P[:, 0] - C[:, 0], P[:, 1] - C[:, 1])); hy = np.degrees(np.arctan2(v[:, 0], v[:, 1])); yaw = np.where((hal == 5) | ((hal == 1) & (np.hypot(*v.T) > .1)), hy, rb); return C, hal, yaw
def hazirla(gunluk, npz, kok, ad, kare=True):
    z = np.load(npz); t, P, q = z['t'], z['P'].copy(), z['sec']; b, s, ay, km = SAHNE[ad]; yer = f'{kok}/{ad}'; os.makedirs(yer, exist_ok=True); o = olaylar(gunluk)
    I = np.arange(int(b * FPS), int(s * FPS)); I = np.minimum(I, len(t) - 1); T, p = t[I], P[I]; C, hal, yaw = yol(p, T, o, z['kule'], ay.pop('uzak', 1.4))
    vur = [x['t'] for x in o if x['olay'] == 'yaratik' and x['hasar'] and x['onceki'] == 'Vuruyor']; isb = np.zeros(len(T), int)
    for x in vur: isb[(T > x - 2) & (T < x + .5)] = 1; hal[(T > x - .05) & (T < x + .12)] = 3
    with open(yer + '/yaratik.csv', 'w') as f: [f.write(f'{c[0]:.4f},{c[1]:.4f},{h},{i},{y:.2f}\n') for c, h, i, y in zip(C, hal, isb, yaw)]
    K = [x for x in o if x['olay'] == 'kare']; kt = np.array([x['t'] for x in K]); ml, mr = [gaussian_filter1d(np.interp(T, kt, [x[k] for x in K]) / 255, 3) for k in ('ml', 'mr')]; np.savetxt(yer + '/joy.csv', np.stack([(ml - mr) / 2, (ml + mr) / 2], 1).clip(-1, 1), '%.3f', delimiter=',')
    with open(yer + '/komut.csv', 'w') as f:
        for a, k in sorted(km, key=lambda x: x[0]):
            if '{' in k: i0 = min(int((a - b) * FPS), len(p) - 1); u, d = map(float, k[k.index('{') + 1:-1].split(':')); w = np.radians(p[i0, 2] + u); k = k[:k.index('{')] + f'{p[i0,0]+np.sin(w)*d:.3f} {p[i0,1]+np.cos(w)*d:.3f}'
            f.write(f'{a-b:.3f} {k}\n')
    with open(yer + '/ayar.txt', 'w') as f: f.write('kuleler=' + ' '.join(f'{int(k[0])},{k[1]:.4f},{k[2]:.4f},{k[3]:.4f}' for k in z['kule']) + f'\nyukseltme=tuz_kese batarya kapak\nbicim=rgba\nsure={b}\n' + ''.join(f'{k}={v}\n' for k, v in ay.items()))
    d = np.hypot(*(C - p[:, :2]).T); a = (np.degrees(np.arctan2(C[:, 0] - p[:, 0], C[:, 1] - p[:, 1])) - p[:, 2] + 180) % 360 - 180; hz = np.hypot(*np.gradient(C, 1 / FPS, axis=0).T)
    for i in range(0, len(T), 15):
        if hal[i]: print(f'{ad} {T[i]:.1f} {list(HAL)[hal[i]]} {d[i]:.2f} m, açı {a[i]:.0f}, hız {hz[i]:.2f}')
    if kare: subprocess.check_call([sys.executable, os.path.join(os.path.dirname(os.path.abspath(__file__)), 'klasor.py'), npz, yer, f'{b}-{s}'])
if __name__ == '__main__': hazirla(*sys.argv[1:5], kare=len(sys.argv) < 6)
