"""Dikey (1080x1920) çekim planı: konum yatay videonunkiyle aynı, kadraj ve arkaya bakış dikeye göre.
  python tools/bitirme_videosu/plan_dikey.py <ara>     -> <ara>/dikey ve <ara>/dikey_son içine {plan,pist,isaret}.csv (son: derinlikten kapanışa tek çekim)"""
import os, shutil, sys
import numpy as np
from cekimler import ek, yumusak, KALK
FOV = 54.; EGIM = -6.                       # hafif yukarı bakış: robotun gövdesi altta görünmez, araba yazıların üstünde kalır
BAKIS = [(52.9, 0), (55.6, 80), (56.6, 80), (59.3, 0)]      # yarışta sağa, pistin karşısına bakış. 95 dereceden sonra robotun anteni kadraja girer
CEK = {'dikey': [(87.5, 92.), (76.2, 84.6)], 'dikey_son': [(42.9, 70.8)]}      # dikey_son: geri sayımdan kapanışa tek çekim
def izle(ara, q, pay=6.):
    "araba.csv varsa (ilk çizimden kalır) bakış arabayı yumuşakça izler: araba ortadan pay dereceden fazla uzaklaşmaz, yana bakarken izleme bırakılır"
    y = ara + '/araba.csv'
    if not os.path.exists(y): print('araba.csv yok, önce bir kez çiz'); return np.zeros(len(q))
    a = np.loadtxt(y, delimiter=','); x, z = (np.interp(q[:, 0], a[:, 0], a[:, j]) for j in (1, 3)); k = (np.degrees(np.arctan2(x - q[:, 1], z - q[:, 2])) - q[:, 4] + 180) % 360 - 180; k = np.clip(k, -30, 30); k = k - np.clip(k, -pay, pay)
    g = np.exp(-.5 * (np.arange(-45, 46) / 14.) ** 2); return np.convolve(np.pad(k, 45, 'edge'), g / g.sum(), 'valid') * (1 - np.clip(ek(q[:, 0], BAKIS) / 40, 0, 1)) * np.interp(q[:, 0], [45.9, 47.6, 84.6, 86.2], [0, 1, 1, 0])      # oyun çizilmeden önce izleme yok: robotun ön köşesi kadraja girmesin
def egim(e): return EGIM - 6. * yumusak((np.abs(e) - 12) / 40)
if __name__ == '__main__':
    ara = sys.argv[1]; q = np.loadtxt(ara + '/cekim/temel.csv', delimiter=','); t = q[:, 0]; k = np.zeros(len(t))
    for a in KALK: k[np.searchsorted(t, a)] = 1
    for ad, A in CEK.items():
        d = f'{ara}/{ad}'; os.makedirs(d, exist_ok=True); e = ek(t, BAKIS) + izle(ara, q); c = np.zeros(len(t))
        for a, b in A: c[(t >= a) & (t < b)] = 1
        for f in ('pist.csv', 'isaret.csv', 'zemin.csv'): shutil.copy(ara + ('/' if f == 'zemin.csv' else '/cekim/') + f, d)
        np.savetxt(d + '/plan.csv', np.column_stack([q[:, :5], e, egim(e) - 2.2 * yumusak(np.interp(t, [84.6, 85.8, 87.2, 88.4], [0, 1, 1, 0])), np.full(len(t), FOV), q[:, 5:8], c, k]), '%.4f', ',', header='t,x,z,yaw,bak,ek,egim,fov,gaz,cubuk,nitro,cek,kalk', comments=''); print(ad, 'kare', int(c.sum()))
