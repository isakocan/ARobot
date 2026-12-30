"""Dikey (1080x1920) çekim planı: konum yatay videonunkiyle aynı, kadraj ve arkaya bakış dikeye göre.
  python tools/bitirme_videosu/plan_dikey.py <ara>     -> <ara>/dikey ve <ara>/dikey_son içine {plan,pist,isaret}.csv (son: derinlikten kapanışa tek çekim)"""
import os, shutil, sys
import numpy as np
from cekimler import yumusak, KALK
FOV = 54.; EGIM = -6.                       # hafif yukarı bakış: robotun gövdesi altta görünmez, araba yazıların üstünde kalır
def tur(t, a=52.9, b=60.2, r=1.3):
    "yarışta sağdan tam tur etrafa bakış: r saniyede yumuşakça hızlanır, sabit hızla döner, yumuşakça durur"
    x = np.linspace(a, b, 2000); h = yumusak((x - a) / r) * yumusak((b - x) / r); y = np.cumsum(h); return np.interp(t, x, 360 * y / y[-1])
CEK = {'dikey': [(87.5, 92.), (76.2, 84.6)], 'dikey_son': [(42.9, 70.8)]}      # dikey_son: geri sayımdan kapanışa tek çekim
def egim(e): return EGIM - 6. * yumusak((np.abs(e) - 12) / 40)
if __name__ == '__main__':
    ara = sys.argv[1]; q = np.loadtxt(ara + '/cekim/temel.csv', delimiter=','); t = q[:, 0]; k = np.zeros(len(t))
    for a in KALK: k[np.searchsorted(t, a)] = 1
    for ad, A in CEK.items():
        d = f'{ara}/{ad}'; os.makedirs(d, exist_ok=True); e = (tur(t) + 180) % 360 - 180; c = np.zeros(len(t))
        for a, b in A: c[(t >= a) & (t < b)] = 1
        for f in ('pist.csv', 'isaret.csv'): shutil.copy(ara + '/cekim/' + f, d)
        np.savetxt(d + '/plan.csv', np.column_stack([q[:, :5], e, egim(e), np.full(len(t), FOV), q[:, 5:8], c, k]), '%.4f', ',', header='t,x,z,yaw,bak,ek,egim,fov,gaz,cubuk,nitro,cek,kalk', comments=''); print(ad, 'kare', int(c.sum()))
