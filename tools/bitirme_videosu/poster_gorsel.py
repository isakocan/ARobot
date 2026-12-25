"""Posterin görsellerini aynı kayıttan üretir.  python tools/bitirme_videosu/poster_gorsel.py <ara> <çıktı klasörü>   (büyük görsel için ara/afis altında 3840 genişlikte çizilmiş kare gerekir)"""
import sys, glob
ARGS = list(sys.argv); sys.argv = [ARGS[0], ARGS[1], '.']; from film import *; from derinlik import ters, zemin_siniri, sinir_ortu
CK = ARGS[2]; os.makedirs(CK, exist_ok=True); kay = lambda ad, im: im.convert('RGB').save(f'{CK}/{ad}', quality=94, subsampling=0); OW, OH = 1200, 900
Image.open(LOGO).convert('RGBA').save(CK + '/logo_ham.png'); l = Image.open(LOGO).convert('RGB').resize((600, 600), Image.LANCZOS); m = Image.new('L', (2400, 2400), 0); ImageDraw.Draw(m).ellipse((24, 24, 2375, 2375), fill=255); l.putalpha(m.resize((600, 600), Image.LANCZOS)); l.save(CK + '/logo.png')
def yigin(B, r, n, w, h, fov=None):
    "baskı için: ardışık 2n+1 gerçek kare aynı bakışa taşınır, optik akışla hizalanıp ortalanır (gürültü ve sıkıştırma izi azalır, uydurma ayrıntı eklenmez)"
    fov=fov or r['fov']; T=B.T; i0=max(0,int(np.searchsorted(T,r['t']+1e-3))-1); al=lambda j,W,H:B.cek(T[j]+.002,r['x'],r['z'],r['bak']+r['ek'],r['egim'],fov,w=W,h=H,net=0)
    ref=al(i0,w,h).astype(np.float32); W,H=960,540; g0=cv2.cvtColor(cv2.resize(ref,(W,H),interpolation=cv2.INTER_AREA).astype(np.uint8),cv2.COLOR_BGR2GRAY); top=ref.copy(); ag=np.ones((h,w,1),np.float32); dis=cv2.DISOpticalFlow_create(2)
    U,V=np.meshgrid(np.arange(w,dtype=np.float32),np.arange(h,dtype=np.float32))
    for j in range(i0-n,i0+n+1):
        if j==i0: continue
        k=al(j,w,h); g=cv2.cvtColor(cv2.resize(k,(W,H),interpolation=cv2.INTER_AREA),cv2.COLOR_BGR2GRAY); f=cv2.GaussianBlur(dis.calc(g0,g,None),(0,0),6); f=cv2.resize(f,(w,h))*(w/W); k=cv2.remap(k,U+f[...,0],V+f[...,1],cv2.INTER_CUBIC,borderMode=cv2.BORDER_REPLICATE).astype(np.float32)
        d=cv2.GaussianBlur(np.abs(k-ref).mean(2),(0,0),6)[...,None]; q=np.exp(-(d/7.)**2); top+=q*k; ag+=q
    return ref,top/ag
def netles(a,o,g1=1.1,g2=.7):
    a=a.astype(np.float32)
    for s,g in ((o*.55,g1),(o*1.3,g2)): b=cv2.GaussianBlur(a,(0,0),s); a=a+g*np.clip(a-b,-26,26)
    return np.clip(a,0,255).astype(np.uint8)
# büyük görsel: solda gerçek oda, sağda aynı anın oyunu. Pistin düz ve simetrik, robotun dönmediği (en net) an, çizgi çapraz, arabanın hemen solundan
ALT = .72
def araba(ar):
    "oyuncunun arabası: alt ortadaki turuncu gövdeden büyüyen, pistin mavisi olmayan bağlı parça. Çizgi bunun soluna konur ki araba bütün görünsün"
    h, w = ar.shape[:2]; q = ar[::4, ::4, :3].astype(int); m = ((ar[::4, ::4, 3] > 200) & ~((q[..., 0] > q[..., 2] + 70) & (q[..., 0] > 120))).astype(np.uint8); m[:int(h * .6 / 4)] = 0; m[:, :int(w * .38 / 4)] = 0; m[:, int(w * .62 / 4):] = 0
    m = cv2.morphologyEx(m, cv2.MORPH_OPEN, np.ones((5, 5), np.uint8)); _, e, st, mr = cv2.connectedComponentsWithStats(m); i = 1 + int(np.argmax(st[1:, 4])); print('araba', st[i] * 4, 'kadraj', w, h); return cv2.resize((e == i).astype(np.uint8), (w, h), interpolation=cv2.INTER_NEAREST)
plan = np.genfromtxt(ARA + '/afis/plan.csv', delimiter=',', names=True); bul_ = lambda t: min(glob.glob(ARA + '/afis/ar/*.png'), key=lambda f: abs(plan['t'][int(f[-9:-4])] - t)); f = bul_(77.367); n = int(f[-9:-4]); r = plan[n]; B = Birlestir(ARA, r['t'] - .6, r['t'] + .6); ar = cv2.imread(f, -1); bh, bw = ar.shape[:2]; g = netles(yigin(B.A, r, 4, bw, bh)[1], bw / r['fov'] / 7.2, 1.3, .8)
g = (255 * (g / 255.) ** .9).astype(np.uint8); o = B.koy(g, (ar, 1.)); EGRI = .5; X = np.arange(bw)[None] + (np.arange(bh)[:, None] - bh * .5) * EGRI; ys, xs = np.nonzero(araba(ar)); c = (xs + (ys - bh * .5) * EGRI).min() - bw * .022; a = np.clip(X - c + .5, 0, 1)[..., None]; v = g * (1 - a) + o * a; k = np.clip(9 * (1 + EGRI ** 2) ** .5 - abs(X - c), 0, 1)[..., None]; v = v * (1 - k) + np.array(VURGU[::-1]) * k; bw_ = v.shape[1]; oran = 594 / 290; yh = int(bw_ / oran); y0 = int((bh - yh) * ALT); im = pil(v[y0:y0 + yh].astype(np.uint8)); d = ImageDraw.Draw(im); fz = lambda b: ImageFont.truetype(YAZI % 'SemiBold', b)
for x, m_ in ((int(bw_ * .0609), 'What the robot sees'), (bw_ - int(bw_ * .0609), 'What the player sees')):
    w = d.textlength(m_, font=fz(96)); xx = x if x < bw_ / 2 else x - w; kutu(im, (xx - 40, yh - 230, xx + w + 40, yh - 90), a=.82, k=20); d = ImageDraw.Draw(im); d.text((xx, yh - 160), m_, font=fz(96), fill=BEYAZ, anchor='lm')
kay('kahraman.jpg', im)
# 1 robot
G_ = Gor(50, 3); i = G_.no(50.2); V, U = torch.meshgrid(torch.arange(OH, device=D) + .5, torch.arange(OW, device=D) + .5, indexing='ij'); q = 1.15 / OW; x, z = (U - OW / 2) * q, -(V - OH * .42) * q; c = ornek(G_.A.kare(i), torch.stack([x, torch.full_like(x, -YUK), z], -1)); kay('a_robot.jpg', pil(np_(c + .4 * (c - bulanik(c, 2.)))))
# 2 işaret: köşeleri ve yeri
t = 66.0; G_ = Gor(t - .5, 1.5); i = G_.no(t); _, M_ = konum_yukle(); x, z, _, b = G_.A.goz(t); bul = {n: v for n, v in ham.kare(cv2.cvtColor(G_.A.R[i][1], cv2.COLOR_BGR2GRAY)).items() if np.isfinite(M_[n, 0])}; ky = G_.poz(i)[2]; h_ = lambda v: np.degrees(np.arctan2(v[:, 0].mean(), v[:, 2].mean())) + ky; n = max(bul, key=lambda n: np.ptp(bul[n][:, 1])); FV = 50; yw = h_(bul[n]); eg = 4.
im = pil(G_.A.cek(G_.A.T[i], *G_.poz(i)[:2], yw, eg - 6, FV, w=OW, h=OH, net=.5)); d = ImageDraw.Draw(im); F = OW / 2 / np.tan(np.radians(FV / 2)); R = ham.don(0, yw - ky, 0) @ ham.don(eg - 6, 0, 0); v = bul[n] @ R; P = np.stack([OW / 2 + v[:, 0] / v[:, 2] * F, OH / 2 - v[:, 1] / v[:, 2] * F], 1); mm = P.mean(0); P = [tuple(mm + (p - mm) * 1.12) for p in P]; d.line(P + P[:2], fill=VURGU, width=14, joint='curve'); e = M_[n]; s_ = f'x {eksi(e[0], 1)}   y {eksi(e[1], 1)}   z {eksi(e[2], 1)} m'; w = d.textlength(s_, font=fz(76)); y = max(p[1] for p in P) + 60; kutu(im, (mm[0] - w / 2 - 36, y, mm[0] + w / 2 + 36, y + 120), a=.84, k=18); ImageDraw.Draw(im).text((mm[0], y + 60), s_, font=fz(76), fill=BEYAZ, anchor='mm'); kay('a_isaret.jpg', im); print('işaret', n)
# 3 odometri: iki kuşbakışı üst üste değil, iki şerit
G_ = Gor(95, 4); z_ = np.load(ARA + '/konum.npz'); T = z_['P'][:, 0] - KAYMA; don_ = lambda j: z_['H'][int(np.argmin(abs(T - G_.A.T[j - 5]))) + 1:int(np.argmin(abs(T - G_.A.T[j]))) + 1, 0, 2].sum(); j = min(range(6, len(G_.A.R) - 2), key=lambda j: abs(abs(don_(j)) - 13)); i = j - 5; dy = don_(j); SW, SH = 2400, 420; s0, s1 = [np_(serit(G_.A.kare(a), 0, SW, SH, 34., -29.)) for a in (i, j)]
g0, g1 = [cv2.cvtColor(a, cv2.COLOR_BGR2GRAY) for a in (s0, s1)]; mk = np.zeros_like(g0); mk[60:250, 640:1760] = 255; q = cv2.goodFeaturesToTrack(g0, 40, .02, 150, mask=mk); th = q.copy(); th[..., 0] -= dy / 360 * SW; r, st, _ = cv2.calcOpticalFlowPyrLK(g0, g1, q, th, winSize=(31, 31), flags=cv2.OPTFLOW_USE_INITIAL_FLOW); cz = [(a[0], b[0]) for a, b, o_ in zip(q, r, st) if o_[0] and abs((b - a)[0, 0] + dy / 360 * SW) < 26 and abs((b - a)[0, 1]) < 16]; x0 = 600; im = Image.new('RGB', (OW, OH), BEYAZ); im.paste(pil(s0[:, x0:x0 + OW]), (0, 0)); im.paste(pil(s1[:, x0:x0 + OW]), (0, OH - SH)); d = ImageDraw.Draw(im); say = 0
for a, b in cz:
    if 30 < a[0] - x0 < OW - 30 and 30 < b[0] - x0 < OW - 30 and say < 7: say += 1; A_, B_ = (a[0] - x0, a[1]), (b[0] - x0, b[1] + OH - SH); d.line((*A_, *B_), fill=VURGU, width=10); [d.ellipse((p[0] - 16, p[1] - 16, p[0] + 16, p[1] + 16), fill=VURGU) for p in (A_, B_)]
kay('a_odo.jpg', im); print('odometri', say, round(dy, 1))
# 4 açık zemin
t = 50.4; G_ = Gor(t - .3, 1); x, zz, _, b = G_.A.goz(t); a = G_.A.cek(t, x, zz, b - 8, -3, 84, w=OW, h=OH); ac, y = sinir_ortu(zemin_siniri(ters(a), -3, 84, OW, OH), OW, OH); ac = ac[..., None]; v = a * (1 - .45 * ac) + np.array([92, 190, 66]) * .45 * ac; k = np.clip(1 - abs(np.arange(OH)[:, None] - y[None]) / 5 + .5, 0, 1)[..., None]; v = v * (1 - k) + np.array([90, 235, 70]) * k; kay('a_derin.jpg', pil(v.astype(np.uint8)))
# 5 oyun
f = bul_(48.2); r = plan[int(f[-9:-4])]; B = Birlestir(ARA, 47, 49); g = B.A.cek(r['t'], r['x'], r['z'], r['bak'] + r['ek'], r['egim'], r['fov'], w=bw, h=bh, net=.35); o = B.koy(g, (cv2.imread(f, -1), 1.)); w = int(bh * 4 / 3); x0 = int((bw - w) * .42); kay('a_oyun.jpg', pil(cv2.resize(o[:, x0:x0 + w], (OW, OH), interpolation=cv2.INTER_AREA)))
