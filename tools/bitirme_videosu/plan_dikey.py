"""Dikey (1080x1920) çekim planı: konum yatay videonunkiyle aynı, kadraj ve arkaya bakış dikeye göre.
  python tools/bitirme_videosu/plan_dikey.py <ara>     -> <ara>/dikey/{plan,pist,isaret,temel}.csv"""
import os, shutil, sys
import numpy as np
from cekimler import ek, yumusak, KALK
FOV = 54.; EGIM = -6.                       # hafif yukarı bakış: robotun gövdesi altta görünmez, araba yazıların üstünde kalır
BAKIS = [(114.2, 0), (116., 170), (118.2, 170), (119.8, 0)]          # arkaya bakış, yatay videodakinden daha hızlı
CEK = [(85.4, 92.), (45.4, 61.), (62., 67.), (78.4, 82.), (113.4, 126.)]
def egim(e): return EGIM - 6. * yumusak((np.abs(e) - 12) / 40)
if __name__ == '__main__':
    ara = sys.argv[1]; d = ara + '/dikey'; os.makedirs(d, exist_ok=True); q = np.loadtxt(ara + '/cekim/temel.csv', delimiter=','); t = q[:, 0]; e = ek(t, BAKIS); c = np.zeros(len(t)); k = np.zeros(len(t))
    for a, b in CEK: c[(t >= a) & (t < b)] = 1
    if len(sys.argv) > 2: c[np.arange(len(t)) % int(sys.argv[2]) != 0] = 0      # seyrek ön izleme
    for a in KALK: k[np.searchsorted(t, a)] = 1
    for f in ('pist.csv', 'isaret.csv'): shutil.copy(ara + '/cekim/' + f, d)
    np.savetxt(d + '/plan.csv', np.column_stack([q[:, :5], e, egim(e), np.full(len(t), FOV), q[:, 5:8], c, k]), '%.4f', ',', header='t,x,z,yaw,bak,ek,egim,fov,gaz,cubuk,nitro,cek,kalk', comments=''); print('kare', int(c.sum()))
