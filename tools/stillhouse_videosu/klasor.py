"""Seçilen tur aralıklarını oyunun Kayıt kipinin okuduğu klasöre yazar (kareler, poz, bilgi). Kareler 30/sn.
  python tools/stillhouse_videosu/klasor.py <esle.npz> <çıktı klasörü> <bas-son> [<bas-son> ...]   (tur saniyesi)"""
import json, os, sys, time
from concurrent.futures import ThreadPoolExecutor
import numpy as np, cv2
from arka360 import Goz, FPS
if __name__ == '__main__':
    z = np.load(sys.argv[1]); c = sys.argv[2]; os.makedirs(c + '/kareler', exist_ok=True); g = Goz(z['kule']); t, P, q, e = z['t'], z['P'], z['sec'], z['ek']; I = []; W = int(os.environ.get('EN', 1920)); H = W * 9 // 16
    for a in sys.argv[3:]: b, s = map(float, a.split('-')); I += list(range(int(b * FPS), int(s * FPS)))
    with open(c + '/poz.csv', 'w') as f:
        f.write('kare,t_ms,x,z,yaw,kaynak\n'); [f.write(f'{n},{n*1000/FPS:.2f},{P[i,0]:.5f},{P[i,1]:.5f},{(P[i,2]+180)%360-180:.4f},tur\n') for n, i in enumerate(I)]
    np.savetxt(c + '/tur_sn.txt', t[I], '%.4f'); json.dump(dict(kare_sayisi=len(I), fps=FPS, goruntu=[W, H], derinlik=[128, 76], yatay_fov=95, kamera_egim_asagi_derece=4, kamera_yukseklik_m=.189), open(c + '/bilgi.json', 'w'))
    b = time.time()
    with ThreadPoolExecutor(6) as h:
        for n, i in enumerate(I):
            j = min(i // 2, len(q) - 1); im, _ = g.ciz(q[j], e[j], *P[i], w=W, h=H); h.submit(cv2.imwrite, f'{c}/kareler/{n:06d}.jpg', im, [cv2.IMWRITE_JPEG_QUALITY, 95])
            if n % 100 == 99: print(n + 1, len(I), f'{(time.time()-b)/(n+1)*1000:.0f} ms/kare', flush=True)
