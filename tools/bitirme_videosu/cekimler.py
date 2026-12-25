"""Çekim planı: hangi saniyelerde çekilecek, oyuncu nereye bakacak.
  python tools/bitirme_videosu/cekimler.py <ara> [adım] [kayma]     adım > 1: seyrek ön izleme, kayma: konum yanılınca ne olduğunu gösteren çekim"""
import sys, os
import numpy as np
# bakış anahtarları: (saniye, ek yön derece sağa +). Aralar yumuşak geçer.
BAKIS = [(114.4, 0), (116.8, -75), (119.8, -75), (121.4, -170), (122.7, -170), (125.3, 0)]
EGIM, FOV = 3.0, 86.
CEK = [(83.4, 92.5), (45.4, 61.5), (112.8, 128), (62, 83.4)]                # yazılacak aralıklar
KALK = [87.7]                      # pistin yerden kurulduğu an
def yumusak(x): x = np.clip(x, 0, 1); return x * x * x * (x * (6 * x - 15) + 10)
def ek(t, B=None):
    B = B or BAKIS; t = np.asarray(t, float); y = np.full(t.shape, float(B[0][1]))
    for (a, u), (b, v) in zip(B, B[1:]): m = t >= a; y[m] = u + (v - u) * yumusak((t[m] - a) / (b - a))
    m = t >= B[-1][0]; y[m] = B[-1][1]; return y
def egim(e): return EGIM - 6.0 * yumusak((np.abs(e) - 12) / 40)      # yana bakınca ufuk iner, robotun gövdesi kadraja girmez
KAY = (92.8, 103.6)              # 'konum yanlış olursa' çekimi: oyun katmanı bilerek kaydırılır, kamera görüntüsü yerinde kalır
def kayma(t): u = yumusak((np.asarray(t, float) - KAY[0] - 3.2) / 4.); return .22 * u, 7. * u      # metre, derece
if __name__ == '__main__':
    ara, adim = sys.argv[1], int(sys.argv[2]) if len(sys.argv) > 2 else 1; q = np.loadtxt(ara + '/cekim/temel.csv', delimiter=','); t = q[:, 0]; e = ek(t); kay = np.zeros(len(t)); kalk = np.zeros(len(t))
    for a, b in CEK: kay[(t >= a) & (t < b)] = 1
    kay[np.arange(len(t)) % adim != 0] = 0
    for a in KALK: kalk[np.searchsorted(t, a)] = 1
    if len(sys.argv) > 3:                        # kayma çekimi ayrı klasöre
        d, a = kayma(t); y = np.radians(q[:, 3]); q[:, 1] += np.cos(y) * d; q[:, 2] -= np.sin(y) * d; q[:, 3] += a; q[:, 4] += a; kay[:] = (t >= KAY[0]) & (t < KAY[1]); kalk[:] = 0; import shutil; os.makedirs(ara + '/kayma', exist_ok=True); [shutil.copy(ara + '/cekim/' + f, ara + '/kayma/' + f) for f in ('pist.csv', 'isaret.csv')]
    np.savetxt(ara + ('/kayma' if len(sys.argv) > 3 else '/cekim') + '/plan.csv', np.column_stack([q[:, :5], e, egim(e), np.full(len(t), FOV), q[:, 5:8], kay, kalk]), '%.4f', ',', header='t,x,z,yaw,bak,ek,egim,fov,gaz,cubuk,nitro,cek,kalk', comments='')
    print('kare', len(t), 'çekilecek', int(kay.sum()))
