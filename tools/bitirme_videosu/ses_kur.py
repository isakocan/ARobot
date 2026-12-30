"""Sahneleri birleştirir, seslendirme + müzik + oyun seslerini karıştırıp videoyu bitirir.
  python tools/bitirme_videosu/ses_kur.py <ara> <ses klasörü> <çıktı.mp4>"""
import sys, subprocess, wave, os
import numpy as np
ARGS = list(sys.argv); sys.argv = [sys.argv[0], ARGS[1], ARGS[2]]
TAM = bool(os.environ.get('TAM')); ON, CK = ('t_', 'tam') if TAM else ('f_', 'cekim'); TUR2 = 77. if TAM else 113.      # TAM=1: aynı ses, dikey sahneler (film_tam.py)
if TAM: from film_tam import zaman, SIRA, FPS, ARA, SESK, YARIS
else: from film import zaman, SIRA, FPS, ARA, SESK, YARIS
SR = 48000; V = YARIS + '/unity/Assets/HizliOyun/Varlik'
def oku(y, hiz=1.):
    a = np.frombuffer(subprocess.run(['ffmpeg', '-v', 'error', '-i', y, '-f', 'f32le', '-ac', '2', '-ar', str(int(SR / hiz)), '-'], capture_output=True).stdout, np.float32).reshape(-1, 2); return a.copy()
def bul(ad):
    for k, _, f in os.walk(V + '/Ses'):
        for x in f:
            if x.rsplit('.', 1)[0] == ad and not x.endswith('.meta'): return f'{k}/{x}'
Z = zaman(); bas = {}; t = 0.
for s in SIRA: bas[s] = t; t += round(Z[s][0] * FPS) / FPS
TOP = t; N = int(TOP * SR); konus = np.zeros((N, 2), np.float32); zarf = np.zeros(N, np.float32)
def ekle(k, a, t, g=1.): i = int(t * SR); n = min(len(a), N - i); k[i:i + n] += a[:n] * g
for s in SIRA:
    for ad, (b, e, _) in Z[s][1].items():
        a = oku(f'{SESK}/parca/{ad}.wav'); a *= .11 / np.sqrt((a[abs(a) > .01] ** 2).mean()); ekle(konus, a, bas[s] + b); zarf[int((bas[s] + b - .12) * SR):int((bas[s] + e + .2) * SR)] = 1
# müzik: anlatımda sakin parça, yarışta oyunun kendi müziği. Konuşurken kısılır
k = int(.25 * SR); zarf = np.convolve(np.pad(zarf, k), np.hanning(2 * k) / np.hanning(2 * k).sum(), 'same')[k:-k] if N < 1 else np.interp(np.arange(N), np.arange(0, N, 480), np.convolve(zarf[::480], np.hanning(41) / np.hanning(41).sum(), 'same')).astype(np.float32)
m1, m2 = oku(V + '/Muzik/menu.mp3'), oku(V + '/Muzik/yaris.ogg'); rms = lambda a: np.sqrt((a ** 2).mean()); m1 *= .1 / rms(m1); m2 *= .1 / rms(m2)
b, e = bas['yaris'], bas['sonuc']; sec = np.interp(np.arange(N) / SR, [b - .3, b + .3, e - .3, e + .5], [0, 1, 1, 0]).astype(np.float32)[:, None]; muz = np.zeros((N, 2), np.float32); i = int((b + .3) * SR); muz[:i] = m1[:i]; j = int((e - .3) * SR); muz[j:] = m1[i:i + N - j]; ar = np.zeros((N, 2), np.float32); i0 = int((b - .3) * SR); ar[i0:i0 + int((e - b + 1) * SR)] = m2[:int((e - b + 1) * SR)][:N - i0]
muz = muz * np.cos(sec * np.pi / 2) + ar * np.sin(sec * np.pi / 2); muz *= (.62 - .47 * zarf)[:, None]; tt = np.arange(N) / SR; muz *= np.clip(np.minimum(tt / .8, (TOP - tt) / 2.4), 0, 1)[:, None].astype(np.float32)
# oyun sesleri yalnız yarış sahnesinde, oyunun kendi olay kaydından
SES = {'Basla': [('threeTone2', .7, 1)], 'Altin': [('powerUp2', .3, 1)], 'Nitro': [('phaserUp5', .4, 1)], 'HizSeridi': [('phaserUp3', .4, 1.1)], 'Gecti': [('phaserUp5', .35, 1.25)], 'KuleSarj': [('phaserUp5', .35, .9)], 'Carpisma': [('impact', .3, 1.3)], 'Engel': [('impact', .4, 1)], 'SonTur': [('zafer_fanfar', .5, 1), ('seyirci_cosku', .35, 1)], 'Bitis': [('zafer_fanfar', .6, 1), ('seyirci_cosku', .4, 1)]}
fx = np.zeros((N, 2), np.float32)
for l in open(f'{ARA}/{CK}/olay.csv'):
    q = l.strip().split(','); x = float(q[0])
    if q[1] not in SES: continue
    for a0, sure, yer in ((45.6, 10.2, 0), (TUR2, Z['yaris'][0] - 10.2, 10.2)):
        if a0 <= x < a0 + sure:
            for ad, g, h in SES[q[1]]:
                y = bul(ad)
                if y: a = oku(y, h * (1.06 ** float(q[2]) if q[1] == 'Altin' else 1)); ekle(fx, a, b + yer + x - a0, g * .5)
fx *= np.clip((e - tt) / .3, 0, 1)[:, None].astype(np.float32); kar = konus + muz + fx * (.8 - .45 * zarf)[:, None]
with wave.open(ARA + f'/{ON}ses.wav', 'wb') as w: w.setnchannels(2); w.setsampwidth(2); w.setframerate(SR); w.writeframes((np.clip(kar * .9, -1, 1) * 32767).astype('<i2').tobytes())
r = lambda a, m: 20 * np.log10(np.sqrt((a[m] ** 2).mean()) + 1e-9); m = zarf > .95; print('süre %.2f, konuşurken anlatım %.1f dB, müzik %.1f dB, efekt %.1f dB' % (TOP, r(konus, m), r(muz, m), r(fx, m)), {s: round(x, 1) for s, x in bas.items()})
if len(ARGS) > 3:
    open(ARA + f'/{ON}liste.txt', 'w').write(''.join(f"file '{ON}{s}.mp4'\n" for s in SIRA))
    for ad in Z:                                      # yarım kalmış sahne varsa bitirme
        u = float(subprocess.run(['ffprobe', '-v', 'error', '-show_entries', 'format=duration', '-of', 'csv=p=0', f'{ARA}/{ON}{ad}.mp4'], capture_output=True, text=True).stdout or 0)
        assert abs(u - Z[ad][0]) < .1, f'{ad}: sahne {u} sn, olması gereken {Z[ad][0]:.2f} sn'
    subprocess.run(['ffmpeg', '-v', 'error', '-y', '-f', 'concat', '-safe', '0', '-i', ARA + f'/{ON}liste.txt', '-i', ARA + f'/{ON}ses.wav', '-map', '0:v', '-map', '1:a', '-c:v', 'copy', '-af', 'loudnorm=I=-16:TP=-1.5:LRA=11', '-ar', '48000', '-c:a', 'aac', '-b:a', '192k', '-t', f'{TOP:.3f}', '-movflags', '+faststart', ARGS[3]], check=True); print(ARGS[3])
