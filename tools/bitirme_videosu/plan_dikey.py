"""Dikey (1080x1920) çekim planı: konum yatay videonunkiyle aynı, kadraj ve arkaya bakış dikeye göre.
  python tools/bitirme_videosu/plan_dikey.py <ara>     -> <ara>/dikey ve <ara>/dikey_son içine {plan,pist,isaret}.csv (son: derinlikten kapanışa tek çekim)"""
import os, shutil, sys
import numpy as np
from cekimler import ek, yumusak, KALK
FOV = 54.; EGIM = -6.                       # hafif yukarı bakış: robotun gövdesi altta görünmez, araba yazıların üstünde kalır
BAKIS = [(52.9, 0), (55.6, 80), (56.6, 80), (59.3, 0)]      # yarışta sağa, pistin karşısına bakış. 95 dereceden sonra robotun anteni kadraja girer
DUNYA = 63.35                               # rampadan inerken oda başka dünyaya döner (anlatılmaz, arkada olur)
CEK = {'on': [], 'dikey': [(87.5, 92.), (76.2, 84.6)], 'dikey_son': [(42.9, 73.2)]}      # dikey_son: geri sayımdan kapanışa tek çekim
def izle(ara, q, pay=6., serbest=False):
    "araba.csv varsa (ilk çizimden kalır) bakış arabayı yumuşakça izler: araba ortadan pay dereceden fazla uzaklaşmaz, yana bakarken izleme bırakılır"
    y = ara + '/araba.csv'
    if not os.path.exists(y): print('araba.csv yok, önce bir kez çiz'); return np.zeros(len(q))
    a = np.loadtxt(y, delimiter=','); x, z = (np.interp(q[:, 0], a[:, 0], a[:, j]) for j in (1, 3)); k = (np.degrees(np.arctan2(x - q[:, 1], z - q[:, 2])) - q[:, 4] + 180) % 360 - 180; k = np.clip(k, -30, 30); k = k - np.clip(k, -pay, pay)
    g = np.exp(-.5 * (np.arange(-45, 46) / 14.) ** 2); k = np.convolve(np.pad(k, 45, 'edge'), g / g.sum(), 'valid')
    if serbest: return k
    return k * (1 - np.clip(ek(q[:, 0], BAKIS) / 40, 0, 1)) * np.interp(q[:, 0], [45.9, 47.6, 84.6, 86.2], [0, 1, 1, 0])      # oyun çizilmeden önce izleme yok: robotun ön köşesi kadraja girmesin
def suz(x, s): g = np.exp(-.5 * (np.arange(-4 * s, 4 * s + 1) / s) ** 2); return np.convolve(np.pad(x, 4 * s, 'edge'), g / g.sum(), 'valid')
def sakin(q):
    "kayıttaki tık tık direksiyon ve nitro basışları yumuşatılır: araba şeritler arasında süzülür, nitro yanıp sönmez"
    q = q.copy(); q[:, 6] = suz(q[:, 6], 11); q[:, 7] = suz(q[:, 7], 15) > .5; return q
SON_TUR = 85.15                              # oyunda kapıdan ikinci kez geçilen an
def kay_dikey(t): u = yumusak((np.asarray(t, float) - 97.2) / 3.2); return .38 * u, 3. * u      # düz yolda yana kayma: metre, derece
def egim(e): return EGIM - 6. * yumusak((np.abs(e) - 12) / 40)
if __name__ == '__main__':
    ara = sys.argv[1]; q = np.loadtxt(ara + '/cekim/temel.csv', delimiter=','); q = sakin(q); t = q[:, 0]; k = np.zeros(len(t))
    for a in KALK: k[np.searchsorted(t, a)] = 1
    for ad, A in CEK.items():
        d = f'{ara}/{ad}'; os.makedirs(d, exist_ok=True); e = ek(t, BAKIS) + izle(ara, q); c = np.zeros(len(t))
        for a, b in A: c[(t >= a) & (t < b)] = 1
        for f in ('pist.csv', 'isaret.csv', 'zemin.csv'): shutil.copy(ara + ('/' if f == 'zemin.csv' else '/cekim/') + f, d)
        w = np.zeros(len(t)); w[np.searchsorted(t, DUNYA)] = ad == 'dikey_son'
        np.savetxt(d + '/plan.csv', np.column_stack([q[:, :5], e, egim(e) - 2.2 * yumusak(np.interp(t, [84.6, 85.8, 87.2, 88.4], [0, 1, 1, 0])), np.full(len(t), FOV), q[:, 5:8], c, k, w]), '%.4f', ',', header='t,x,z,yaw,bak,ek,egim,fov,gaz,cubuk,nitro,cek,kalk,dunya', comments=''); print(ad, 'kare', int(c.sum()))
    # yatay videonun birebir dikeyi (film_tam.py): aynı anlar, dünya değişimi yok, yalnız yana bakış. tam_kayma: konum yanılınca ne olduğu
    B = [(114.3, 0), (116.6, 80), (119.4, 80), (122., 0)]; e = ek(t, B); g = np.interp(t, [45.3, 46.3, 81., 83.2, 88.2, 90.], [0, 1, 1, 0, 0, 1]) * (1 - np.clip(e / 40, 0, 1)); e = e + izle(ara, q, serbest=True) * g
    eg = egim(e) - 2.2 * yumusak(np.interp(t, [81., 83.2, 87.2, 88.4], [0, 1, 1, 0])); c = np.zeros(len(t))
    for a, b in ((45.4, 57.8), (62., 92.5), (112.8, 127.7)): c[(t >= a) & (t < b)] = 1
    def yaz_(ad, r, e, eg, fv, cc, kk, w):
        d = f'{ara}/{ad}'; os.makedirs(d, exist_ok=True); [shutil.copy(ara + ('/' if f == 'zemin.csv' else '/cekim/') + f, d) for f in ('pist.csv', 'isaret.csv', 'zemin.csv')]
        np.savetxt(d + '/plan.csv', np.column_stack([r[:, :5], e, eg, np.full(len(t), fv), r[:, 5:8], cc, kk, w]), '%.4f', ',', header='t,x,z,yaw,bak,ek,egim,fov,gaz,cubuk,nitro,cek,kalk,dunya', comments=''); print(ad, 'kare', int(cc.sum()))
    ara_ = lambda a, b: ((t >= a) & (t < b)) * 1.; sifir = np.zeros(len(t)); yaz_('tam', q, e, eg, FOV, c, k, sifir)
    # ikinci tur: yana bakış, kapıdan geçiş, son tur başlarken gece şehri ve helikopter, sonra kesmeden sonuç sahnesi
    e2 = ek(t, [(78.3, 0), (80.2, 80), (81.6, 80), (83.6, 0)]); w = sifir.copy(); w[np.searchsorted(t, SON_TUR)] = 1; yaz_('tam_tur', q, e2 + izle(ara, q, serbest=True) * (1 - np.clip(e2 / 40, 0, 1)), egim(e2), FOV, ara_(76.8, 107.), sifir, w)
    yaz_('tam_son', q, sifir, sifir + 2., 96., ara_(69.9, 78.4), sifir, sifir)      # başlık ve kapanış şeridi: aynı an ham ve oyunlu
    m, a = kay_dikey(t); y = np.radians(q[:, 3]); r = q.copy(); r[:, 1] += np.cos(y) * m; r[:, 2] -= np.sin(y) * m; r[:, 3] += a; r[:, 4] += a; yaz_('tam_kayma', r, sifir, sifir + 5., 75., ara_(93.9, 103.9), sifir, sifir); yaz_('tam_dogru', q, sifir, sifir + 5., 75., sifir, sifir, sifir)
