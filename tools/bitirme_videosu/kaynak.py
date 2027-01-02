"""19 Aralık turunun ortak kaynakları: ekran kaydı, ham 360 görüntü, konum. Zamanlar ekran kaydının saniyesidir."""
import csv, json, os, sys
import numpy as np, cv2
KOK = 'C:/Users/PC/Desktop/ARobot'
TUR = KOK + '/veri_setleri/turlar/2026-12-19_00-04-58_hizli'
EKRAN = 'C:/Users/PC/Desktop/Kayıt 2026-12-19 001809.mp4'
YARIS = KOK + '/.claude/worktrees/game-racing-pokemon-mode-037cd8'
sys.path.insert(0, YARIS + '/tools/konum_olcum'); sys.dont_write_bytecode = True
import ham
KAYMA = 220.516                 # tur günlüğü saati - ekran kaydı saati (yarış saatinden)
SATIR = list(csv.DictReader(open(TUR + '/kareler.csv'))); KT = np.array([float(r['t_ms']) for r in SATIR]) / 1000 - KAYMA
def ham_kareler(t0, t1):
    "t0-t1 arasındaki ham 360 kareler: [(t, görüntü)]"
    a, b = np.searchsorted(KT, [t0 - .2, t1 + .2]); k = a
    while SATIR[k]['anahtar'] != '1': k -= 1
    bo = int(SATIR[k]['ofset']); n = int(SATIR[b]['ofset']) + int(SATIR[b]['bayt']) - bo; y = os.path.join(os.environ['TEMP'], f'ham_{os.getpid()}_{k}.h264')
    with open(TUR + '/video.h264', 'rb') as f, open(y, 'wb') as h: f.seek(bo); h.write(f.read(n))
    c = cv2.VideoCapture(y, cv2.CAP_FFMPEG); R = []
    for i in range(k, b + 1):
        v, g = c.read()
        if not v: break
        if i >= a: R.append((KT[i], g))
    c.release(); os.remove(y); return R
def bakis(g, yaw, pitch, fov, w, h, roll=0, ara=cv2.INTER_CUBIC):
    "Ham kareden düz kamera görünümü. yaw sağa +, pitch yukarı +, fov yatay (derece)"
    F = w / 2 / np.tan(np.radians(fov / 2)); R = ham.don(0, yaw, 0) @ ham.don(-pitch, 0, 0) @ ham.don(0, 0, roll)
    u, v = np.meshgrid(np.arange(w) + .5, np.arange(h) + .5); d = np.stack([(u - w / 2) / F, -(v - h / 2) / F, np.ones_like(u)], -1) @ R.T
    return cv2.remap(g, *ham.piksel(d), ara)
def ekran_kare(t):
    c = cv2.VideoCapture(EKRAN); c.set(cv2.CAP_PROP_POS_MSEC, t * 1000); v, g = c.read(); c.release(); return g
