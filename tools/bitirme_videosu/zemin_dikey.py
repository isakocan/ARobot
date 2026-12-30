"""Kayıttaki odanın açık zemini, derinlik modelinden: oyunun çimi eşyanın ve duvarın üstüne taşmasın diye <ara>/zemin.csv olarak yazılır.
  python tools/bitirme_videosu/zemin_dikey.py <ara> <ses klasörü>
İlk satır x0,z0,hücre,sayı. Sonraki satırlar hücre hücre: 1 açık, 2 dolu ya da görülmedi. ara/zemin.jpg bakmak içindir."""
from film_dikey import *
if __name__ == '__main__':
    p0 = np.genfromtxt(ARA + '/dikey/plan.csv', delimiter=',', names=True); P = []
    for n in range(0, int(np.searchsorted(p0['t'], 92.)), 8):          # her 0,27 sn'de öne ve iki yana bakılır
        for ek_ in (0., 75., -75.): r = p0[n].copy(); r['ek'] = ek_; r['egim'] = 4.; P.append(r)
    class G: A = Arka(ARA, 42.9, 92.3); p = np.array(P); no = staticmethod(lambda t: 0 if t == 0 else len(P))
    class Z(Zemin): UZAK = 3.2
    z = Z(G, 0, 1, 80.); o, var = z.o, z.var; m = cv2.morphologyEx(((var > .6) & (o < .45)).astype(np.uint8), cv2.MORPH_CLOSE, np.ones((5, 5), np.uint8)); k = np.where(m > 0, 1, 2)      # açık olduğu görülmeyen her yer dolu sayılır
    open(ARA + '/zemin.csv', 'w').write(f'{z.X0},{z.Z0},{z.H},{z.N}\n' + '\n'.join(''.join(map(str, r)) for r in k))
    im = np.array([[60, 60, 60], [90, 200, 90], [60, 60, 230]], np.uint8)[k]; c = lambda x, y: (int((x - z.X0) / z.H), int((y - z.Z0) / z.H))
    for l in open(ARA + '/dikey/pist.csv'): a = [float(v) for v in l.split(',')[:2]]; cv2.circle(im, c(*a), 0, (255, 120, 40), -1)
    for l in open(ARA + '/dikey/isaret.csv'): a = [float(v) for v in l.split(',')]; cv2.circle(im, c(a[1], a[3]), 2, (0, 200, 255), -1)
    cv2.imwrite(ARA + '/zemin.jpg', cv2.resize(im[::-1], None, fx=3, fy=3, interpolation=cv2.INTER_NEAREST)); print('açık %d, dolu %d hücre' % ((k == 1).sum(), (k == 2).sum()))
