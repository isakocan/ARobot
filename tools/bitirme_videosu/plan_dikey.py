"""Dikey (1080x1920) çekim planı: konum yatay videonunkiyle aynı, kadraj ve arkaya bakış dikeye göre.
  python tools/bitirme_videosu/plan_dikey.py <ara>     -> <ara>/dikey ve <ara>/dikey_son içine {plan,pist,isaret}.csv (son: kapanış, hep öne bakar)"""
import os, shutil, sys
import numpy as np
from cekimler import ek, yumusak, KALK
FOV = 54.; EGIM = -6.                       # hafif yukarı bakış: robotun gövdesi altta görünmez, araba yazıların üstünde kalır
BAKIS = [(113.9, 0), (116.1, 170), (117.7, 170), (119.4, 0)]          # arkaya bakış, yatay videodakinden daha hızlı
CEK = {'dikey': [(87.5, 91.8), (76.2, 84.6), (62.3, 67.2), (45.4, 54.4), (112.9, 120.)], 'dikey_son': [(117.4, 126.)]}
def egim(e): return EGIM - 6. * yumusak((np.abs(e) - 12) / 40)
if __name__ == '__main__':
    ara = sys.argv[1]; q = np.loadtxt(ara + '/cekim/temel.csv', delimiter=','); t = q[:, 0]; k = np.zeros(len(t))
    for a in KALK: k[np.searchsorted(t, a)] = 1
    for ad, A in CEK.items():
        d = f'{ara}/{ad}'; os.makedirs(d, exist_ok=True); e = ek(t, BAKIS) if ad == 'dikey' else np.zeros(len(t)); c = np.zeros(len(t))
        for a, b in A: c[(t >= a) & (t < b)] = 1
        for f in ('pist.csv', 'isaret.csv'): shutil.copy(ara + '/cekim/' + f, d)
        np.savetxt(d + '/plan.csv', np.column_stack([q[:, :5], e, egim(e), np.full(len(t), FOV), q[:, 5:8], c, k]), '%.4f', ',', header='t,x,z,yaw,bak,ek,egim,fov,gaz,cubuk,nitro,cek,kalk', comments=''); print(ad, 'kare', int(c.sum()))
