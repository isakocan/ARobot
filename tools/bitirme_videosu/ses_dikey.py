"""Dikey videonun sesi: sessiz koridor, pist kalkınca oyunun yarış müziği girer, konuşurken kısılır. Sonra sahneleri birleştirir.
  python tools/bitirme_videosu/ses_dikey.py <ara> <ses klasörü> <çıktı.mp4>"""
import sys, subprocess, wave, os
import numpy as np
ARGS = list(sys.argv); sys.argv = sys.argv[:3]
from film_dikey import dzaman, DSIRA, FPS, ARA, SESK, YARIS, K1
SR = 48000; V = YARIS + '/unity/Assets/HizliOyun/Varlik'
def oku(y, hiz=1.): return np.frombuffer(subprocess.run(['ffmpeg', '-v', 'error', '-i', y, '-f', 'f32le', '-ac', '2', '-ar', str(int(SR / hiz)), '-'], capture_output=True).stdout, np.float32).reshape(-1, 2).copy()
def bul(ad): return next(f'{k}/{x}' for k, _, f in os.walk(V + '/Ses') for x in f if x.rsplit('.', 1)[0] == ad and not x.endswith('.meta'))
Z = dzaman(); bas = {}; t = 0.
for s in DSIRA: bas[s] = t; t += round(Z[s][0] * FPS) / FPS
TOP = t; N = int(TOP * SR); konus, fx = np.zeros((N, 2), np.float32), np.zeros((N, 2), np.float32); zarf = np.zeros(N, np.float32); tt = np.arange(N) / SR
def ekle(k, a, t, g=1.): i = int(t * SR); n = min(len(a), N - i); k[i:i + n] += a[:n] * g
for s in DSIRA:
    for ad, (b, e, _) in Z[s][1].items(): a = oku(f'{SESK}/parca/{ad}.wav'); a *= .11 / np.sqrt((a[abs(a) > .01] ** 2).mean()); ekle(konus, a, bas[s] + b); zarf[int(max(0, bas[s] + b - .1) * SR):int((bas[s] + e + .15) * SR)] = 1
zarf = np.interp(np.arange(N), np.arange(0, N, 480), np.convolve(zarf[::480], np.hanning(31) / np.hanning(31).sum(), 'same')).astype(np.float32)
kalk = Z['acilis'][1]['d_acilis2'][0] + .1; m = oku(V + '/Muzik/yaris.ogg'); m *= .1 / np.sqrt((m ** 2).mean()); muz = np.zeros((N, 2), np.float32); ekle(muz, m, kalk); muz *= ((.72 - .52 * zarf) * np.clip((TOP - tt) / 1.6, 0, 1))[:, None].astype(np.float32)
ekle(fx, oku(bul('phaserUp3')), kalk - .05, .3)
SES = {'Basla': [('threeTone2', .7, 1)], 'Altin': [('powerUp2', .3, 1)], 'Nitro': [('phaserUp5', .4, 1)], 'HizSeridi': [('phaserUp3', .4, 1.1)], 'Gecti': [('phaserUp5', .35, 1.25)], 'Carpisma': [('impact', .3, 1.3)], 'Engel': [('impact', .4, 1)]}
for l in open(ARA + '/dikey/olay.csv'):
    q = l.strip().split(','); x = float(q[0])
    for a0, sure, yer in ((45.7, K1, bas['yaris']), (113.8, Z['yaris'][0] - K1, bas['yaris'] + K1)):
        if q[1] in SES and a0 <= x < a0 + sure:
            for ad, g, h in SES[q[1]]: ekle(fx, oku(bul(ad), h * (1.06 ** float(q[2]) if q[1] == 'Altin' else 1)), yer + x - a0, g * .5)
kar = konus + muz + fx * (.8 - .4 * zarf)[:, None]
with wave.open(ARA + '/ses_dikey.wav', 'wb') as w: w.setnchannels(2); w.setsampwidth(2); w.setframerate(SR); w.writeframes((np.clip(kar * .9, -1, 1) * 32767).astype('<i2').tobytes())
r = lambda a, k: 20 * np.log10(np.sqrt((a[k] ** 2).mean()) + 1e-9); k = zarf > .95; print('süre %.2f, konuşurken anlatım %.1f dB, müzik %.1f dB, efekt %.1f dB' % (TOP, r(konus, k), r(muz, k), r(fx, k)), {s: round(x, 1) for s, x in bas.items()})
if len(ARGS) > 3:
    for ad in Z:
        u = float(subprocess.run(['ffprobe', '-v', 'error', '-show_entries', 'format=duration', '-of', 'csv=p=0', f'{ARA}/v_{ad}.mp4'], capture_output=True, text=True).stdout or 0); assert abs(u - Z[ad][0]) < .1, f'{ad}: sahne {u} sn, olması gereken {Z[ad][0]:.2f} sn'
    open(ARA + '/v_liste.txt', 'w').write(''.join(f"file 'v_{s}.mp4'\n" for s in DSIRA))
    subprocess.run(['ffmpeg', '-v', 'error', '-y', '-f', 'concat', '-safe', '0', '-i', ARA + '/v_liste.txt', '-i', ARA + '/ses_dikey.wav', '-map', '0:v', '-map', '1:a', '-c:v', 'copy', '-af', 'loudnorm=I=-14:TP=-1.5:LRA=11', '-ar', '48000', '-c:a', 'aac', '-b:a', '192k', '-t', f'{TOP:.3f}', '-movflags', '+faststart', ARGS[3]], check=True); print(ARGS[3])
