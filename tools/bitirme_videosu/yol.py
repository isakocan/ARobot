"""Robotun kayıttaki yolunu oyunun eksenine taşır, süzer ve çekim planını yazar.
  python tools/bitirme_videosu/yol.py <ara klasör>    -> <ara>/yol.npz, <ara>/cekim/{plan,pist,isaret}.csv
Konum calistir.py çıktısından (konum.npz) gelir. Zamanlar ekran kaydının saniyesidir."""
import json, sys
from kaynak import *
from scipy.ndimage import gaussian_filter1d
FPS, BAS, SON = 30, 42.9, 168.0
YUK = .189                       # kamera yüksekliği (oyunun ölçeği)
def oku(ara):
    z = np.load(ara + '/konum.npz'); q = z['P']; t = q[:, 0] - KAYMA; P = q[:, 1:3]; yaw = np.degrees(np.unwrap(np.radians(q[:, 3]))); M = z['M'][-1]
    G, pist, girdi = [], None, []
    for l in open(TUR + '/olaylar.jsonl', encoding='utf8'):
        o = json.loads(l)
        if o['olay'] == 'pist' and len(o['nokta']) > 9 and o['ms'] / 1000 - KAYMA < BAS: pist = np.array(o['nokta'])
        if o['olay'] == 'kare' and 'gx' in o: s = o['ms'] / 1000 - KAYMA; G.append((s, o['gx'], o['gz'])); girdi.append((s, o['gaz'], o['cubuk'], o['nitro']))
    G = np.array(G); girdi = np.array(girdi); m = (G[:, 0] > BAS + 3) & (G[:, 0] < SON - 4); A = G[m, 1:]; B = np.column_stack([np.interp(G[m, 0] - .05, t, P[:, j]) for j in (0, 1)])
    a, b = A - A.mean(0), B - B.mean(0); U, _, V = np.linalg.svd(b.T @ a); R = U @ np.diag([1, np.sign(np.linalg.det(U @ V))]) @ V      # satır vektörü: oyun = motor @ R + k
    k = A.mean(0) - B.mean(0) @ R; don = -np.degrees(np.arctan2(R[0, 1], R[0, 0])); e = np.hypot(*(B @ R + k - A).T) * 100
    print('oyunla fark cm', np.percentile(e, [50, 95]).round(1), 'dönme', don.round(1))
    I = {n: (*(M[n, [0, 2]] @ R + k), M[n, 1], M[n, 3] + np.radians(don)) for n in range(37) if np.isfinite(M[n, 0])}
    P, yaw = P @ R + k, yaw + don; y = ara + '/duzelt.npz'
    if os.path.exists(y):            # uzak işaretlere de oturtulmuş yol (uzak.py, oturt.py). Düzeltme süzülmüş yola göre bulundu, sonra bir daha süzülmez
        z = np.load(y); P = tek(t, P[:, 0], .10), tek(t, P[:, 1], .10), tek(t, yaw, .045); P, yaw = np.column_stack([np.interp(t, *P[j]) + np.interp(t, z['t'], z['d'][:, j]) for j in (0, 1)]), np.interp(t, *P[2]) + np.interp(t, z['t'], z['d'][:, 2]); I.update({int(r[0]): tuple(r[1:]) for r in z['I']})
    return t, P, yaw, I, pist, girdi
def tek(t, x, sig, dt=1 / 60):
    "düzensiz örnekleri eşit aralığa alıp süzer"
    T = np.arange(t[0], t[-1], dt); return T, gaussian_filter1d(np.interp(T, t, x), sig / dt)
if __name__ == '__main__':
    ara = sys.argv[1]; t, P, yaw, I, pist, girdi = oku(ara); s = (t > BAS - 5) & (t < SON + 40); t, P, yaw = t[s], P[s], yaw[s]
    # kare pozu: ölçüm gürültüsü alınır (0,1 sn), robotun gerçek hareketi kalır
    if os.path.exists(ara + '/duzelt.npz'): kare = np.column_stack([t, P, yaw])
    else: T, x = tek(t, P[:, 0], .10); _, z = tek(t, P[:, 1], .10); _, y = tek(t, yaw, .045); kare = np.column_stack([t, np.interp(t, T, x), np.interp(t, T, z), np.interp(t, T, y)])
    # göz: daha yumuşak, pistin ilerisine bakar
    T, gx = tek(t, P[:, 0], .22); _, gz = tek(t, P[:, 1], .22); _, gy = tek(t, yaw, .30)
    N = len(pist); boy = np.hypot(*(np.roll(pist, -1, 0) - pist).T); S = np.r_[0, np.cumsum(boy)]; j = np.argmin(np.hypot(gx[:, None] - pist[None, :, 0], gz[:, None] - pist[None, :, 1]), 1)
    il = S[j] + .95; q = np.column_stack([np.interp(il % S[-1], S, np.r_[pist[:, c], pist[:1, c]]) for c in (0, 1)]); h = np.degrees(np.arctan2(q[:, 0] - gx, q[:, 1] - gz)); f = (h - gy + 180) % 360 - 180
    bak = gaussian_filter1d(gy + np.clip(f, -35, 35), .32 * 60)
    F = np.arange(BAS, SON, 1 / FPS); al = lambda v: np.interp(F, T, v); g = np.column_stack([np.interp(F, girdi[:, 0], girdi[:, c]) for c in (1, 2, 3)])
    os.makedirs(ara + '/cekim', exist_ok=True); np.savez(ara + '/yol.npz', kare=kare, goz=np.column_stack([F, al(gx), al(gz), al(gy), al(bak)]), pist=pist, isaret=np.array([[n, *v] for n, v in I.items()]))
    np.savetxt(ara + '/cekim/pist.csv', pist, '%.4f', ','); np.savetxt(ara + '/cekim/isaret.csv', [[n, v[0], v[2], v[1], (v[3] + np.pi) % (2 * np.pi) - np.pi] for n, v in I.items()], '%.4f', ',')
    print('hız ort', (np.hypot(np.diff(al(gx)), np.diff(al(gz))) * FPS).mean().round(2), 'kare', len(F), 'pist boyu', S[-1].round(1)); print({n: np.round(v, 2).tolist() for n, v in I.items()})
    # ek bakış ve çekim aralıkları cekimler.py içinde eklenir
    np.savetxt(ara + '/cekim/temel.csv', np.column_stack([F, al(gx), al(gz), al(gy), al(bak), g]), '%.4f', ',')
