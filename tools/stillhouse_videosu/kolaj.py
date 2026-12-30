"""Videodan seçilen saniyeleri tek resimde gösterir.  python kolaj.py <video> <çıktı.jpg> <sütun> <en> <sn> ..."""
import sys, cv2, numpy as np
v, c, n, en = sys.argv[1], sys.argv[2], int(sys.argv[3]), int(sys.argv[4]); k = cv2.VideoCapture(v); f = k.get(5) or 30; I = []
for a in map(float, sys.argv[5:]):
    k.set(1, int(a * f)); ok, g = k.read()
    if not ok: print('yok', a); continue
    g = cv2.resize(g, (en, round(en * g.shape[0] / g.shape[1])), interpolation=cv2.INTER_AREA); cv2.putText(g, f'{a:g}', (6, g.shape[0] - 8), 0, .6, (0, 255, 255), 2); I.append(g)
while len(I) % n: I.append(I[0] * 0)
cv2.imwrite(c, np.vstack([np.hstack(I[j:j + n]) for j in range(0, len(I), n)]), [1, 88])
