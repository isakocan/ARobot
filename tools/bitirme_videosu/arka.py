"""Ham 360 karelerden, istenen göz yerinden ve bakış yönünden düz görüntü üretir (ekran kartında). Filtre yok, yalnız büyütme ve hafif netleştirme.
Oda, zemin ve OK metre uzakta yuvarlak duvar sayılır: göz iki kare arasında birkaç santim ilerlese de zemin doğru akar."""
import torch, torch.nn.functional as TF
from kaynak import *
D = 'cuda' if torch.cuda.is_available() else 'cpu'
YUK, DUVAR, ODA = .189, 3.2, 1.15      # ODA: işaretlerin çevrelediği alan bu kadar büyütülüp duvar sayılır
class Arka:
    def __init__(s, ara, t0, t1):
        s.yol = np.load(ara + '/yol.npz'); s.k = s.yol['kare']; s.R = ham_kareler(t0 - .3, t1 + .2); s.T = np.array([r[0] for r in s.R]); s._g = {}; J = s.yol['isaret'][:, 1:3]; m = J.mean(0); s.oda = (m + (J[np.argsort(np.arctan2(*(J - m).T))] - m) * ODA) if ODA else None
    def duvar(s, x, z, d):
        "ışın odanın sınırına (işaretlerin asılı olduğu çizgi) yatayda kaç birimde değer"
        a = torch.tensor(s.oda, device=D, dtype=torch.float32); b = torch.roll(a, -1, 0); e = b - a; dx, dz = d[..., 0, None], d[..., 2, None]; px, pz = a[:, 0] - x, a[:, 1] - z; k = dx * e[:, 1] - dz * e[:, 0]; k = torch.where(k.abs() < 1e-6, torch.full_like(k, 1e-6), k); n = (px * e[:, 1] - pz * e[:, 0]) / k; q = (px * dz - pz * dx) / k; n = torch.where((n > .05) & (q >= -1e-3) & (q <= 1.001), n, torch.full_like(n, 1e9)).amin(-1); y = DUVAR / torch.hypot(d[..., 0], d[..., 2]).clamp(min=1e-6); return torch.where(n < 1e8, n, y)
    def goz(s, t): g = s.yol['goz']; return [float(np.interp(t, g[:, 0], g[:, j])) for j in (1, 2, 3, 4)]      # x, z, robot yönü, bakış
    def kare(s, i):
        if i not in s._g:
            if len(s._g) > 3: s._g.pop(next(iter(s._g)))
            a = torch.from_numpy(s.R[i][1]).to(D).permute(2, 0, 1)[None].float() / 255; a.dikis = s.dikis(i, a); s._g[i] = a
        return s._g[i]
    def dikis(s, i, a):
        "birleşme yerinin kaymasını komşu karelerle birlikte bulur ki kareden kareye oynamasın"
        if not hasattr(s, '_m'): s._m = {}
        for j in (i - 1, i, i + 1):
            if 0 <= j < len(s.R) and j not in s._m: s._m[j] = dikis_bedel(a if j == i else torch.from_numpy(s.R[j][1]).to(D).permute(2, 0, 1)[None].float() / 255)
        for j in [j for j in s._m if abs(j - i) > 3]: s._m.pop(j)
        q = [s._m[j] for j in (i - 1, i, i + 1) if j in s._m]; return dikis_coz(sum(x[0] for x in q) / len(q), sum(x[1] for x in q) / len(q))
    def cek(s, t, x, z, yaw, egim, fov, w=1920, h=1080, net=.55):
        "egim aşağı +, fov yatay. BGR uint8 döndürür"
        i = max(0, int(np.searchsorted(s.T, t + 1e-3)) - 1); kt = s.T[i]; kx, kz, ky = [float(np.interp(kt, s.k[:, 0], s.k[:, j])) for j in (1, 2, 3)]
        F = w / 2 / np.tan(np.radians(fov / 2)); R = torch.tensor(don_(yaw, egim), device=D, dtype=torch.float32)
        v, u = torch.meshgrid(torch.arange(h, device=D) + .5, torch.arange(w, device=D) + .5, indexing='ij'); d = torch.stack([(u - w / 2) / F, -(v - h / 2) / F, torch.ones_like(u)], -1) @ R.T
        # ışının odaya değdiği yer, kareyi çeken kameraya göre
        ox, oz = x - kx, z - kz; a = d[..., 0] ** 2 + d[..., 2] ** 2; b = ox * d[..., 0] + oz * d[..., 2]; duv = (-b + torch.sqrt(torch.clamp(b * b - a * (ox * ox + oz * oz - DUVAR ** 2), min=0))) / torch.clamp(a, min=1e-6)
        if s.oda is not None: duv = s.duvar(x, z, d)
        zem = torch.where(d[..., 1] < -1e-4, -YUK / torch.clamp(d[..., 1], max=-1e-4), torch.full_like(duv, 1e9)); n = torch.minimum(duv, zem)[..., None]
        p = torch.stack([ox + d[..., 0] * n[..., 0], d[..., 1] * n[..., 0], oz + d[..., 2] * n[..., 0]], -1) @ torch.tensor(don_(ky, 0), device=D, dtype=torch.float32)      # kameranın kendi ekseni
        c = ornek(s.kare(i), p)
        if net:
            for sig, g in ((1.6, .5), (4., .5)): c = c + net * g * (c - bulanik(c, sig))
        return (c.clamp(0, 1)[0].permute(1, 2, 0) * 255 + .5).byte().cpu().numpy()
def mercek(g, c, m):
    "c: mercek eksenindeki yönler, m: 1 ya da 2 numaralı merceğin gördüğü"
    k, L = (c, ham.L1) if m == 1 else (torch.stack([-c[..., 0], c[..., 1], -c[..., 2]], -1) @ torch.tensor(ham.L2D.T, device=D, dtype=torch.float32), ham.L2)
    th = torch.arccos(k[..., 2].clamp(-1, 1)); n = torch.hypot(k[..., 0], k[..., 1]).clamp(min=1e-9); r = th * (1 + L[3] * (th * th - 1)) * L[2]
    return TF.grid_sample(g, torch.stack([(L[0] + k[..., 0] / n * r) / 640 - 1, (L[1] - k[..., 1] / n * r) / 360 - 1], -1)[None], mode='bicubic', padding_mode='border', align_corners=False)
# İki mercek birkaç santim ayrı durduğu için yakın cisimler birleşme yerinde iki kere görünürdü. Birleşme çemberinin (ps) her
# noktasında iki görüntü arasındaki kayma (derece) ölçülür, iki yana 10 derece içinde yayılarak kapatılır.
PD, YARI, KAYLAR = 6, 6., np.arange(-6., 1.51, .25); YAY = 10.
def halka(fi, ps): return torch.stack([torch.cos(fi) * torch.cos(ps), torch.cos(fi) * torch.sin(ps), torch.sin(fi)], -1)
def dikis_bedel(g):
    ps = torch.deg2rad((torch.arange(360 * PD, device=D) + .5) / PD); u = torch.arange(-3., 3.01, 1 / PD, device=D); B = []; al = lambda fi, m: mercek(g, halka(*torch.meshgrid(torch.deg2rad(fi), ps, indexing='ij')), m)
    def duz(a): a = a.mean(1, keepdim=True); a = a - a.mean(2, keepdim=True); return a
    for k in KAYLAR: a, b = duz(al(u - k / 2, 1)), duz(al(u + k / 2, 2)); B.append(((a - b).abs().clamp(max=.25)).mean((0, 1, 2)))
    B = torch.stack(B); n = 2 * PD + 1; B = TF.avg_pool1d(TF.pad(B[None], (n // 2, n // 2), 'circular'), n, 1)[0]
    r = al(u, 1).mean(2)[0], al(u, 2).mean(2)[0]; return B.cpu().numpy(), torch.stack(r).cpu().numpy()
def dikis_coz(B, r):
    "çember boyunca yumuşak kalan en ucuz kayma (dinamik programlama)"
    n = B.shape[1]; h = len(KAYLAR); B = B + 1.2e-3 * np.abs(KAYLAR + 1.75)[:, None]; C = np.concatenate([B, B, B], 1); ce = .012 * np.abs(KAYLAR[:, None] - KAYLAR[None]); T = C[:, 0]; iz = np.zeros((h, 3 * n), np.int16)
    for i in range(1, 3 * n): q = T[None] + ce; iz[:, i] = q.argmin(1); T = q.min(1) + C[:, i]
    y = np.zeros(3 * n, int); y[-1] = T.argmin()
    for i in range(3 * n - 1, 0, -1): y[i - 1] = iz[y[i], i]
    yum = lambda v, s: cv2.GaussianBlur(np.concatenate([v] * 3)[None].astype(np.float32), (0, 0), s)[0, n:2 * n]; d = cv2.GaussianBlur(KAYLAR[y][None].astype(np.float32), (0, 0), 1.2 * PD)[0, n:2 * n]
    k = np.stack([np.clip(yum(r[1, c] + .03, 5 * PD) / yum(r[0, c] + .03, 5 * PD), .75, 1.33) for c in range(3)]); return torch.tensor(np.concatenate([d[None], np.log(k)]), device=D, dtype=torch.float32)
def ornek(g, p, dikis=.028):
    "g: ham kare (1,3,720,1280), p: kamera eksenindeki yönler. İki merceğin birleştiği yer (yanlar) hizalanıp yumuşak geçer"
    p = p / p.norm(dim=-1, keepdim=True) @ torch.tensor(ham.EG.T, device=D, dtype=torch.float32); c = torch.stack([-p[..., 1], p[..., 0], p[..., 2]], -1); w = torch.clamp(c[..., 2] / dikis * .5 + .5, 0, 1)[None, None]; ds = getattr(g, 'dikis', None)
    if ds is None: return w * mercek(g, c, 1) + (1 - w) * mercek(g, c, 2)
    fi = torch.asin(c[..., 2].clamp(-1, 1)); ps = torch.atan2(c[..., 1], c[..., 0]); n = ds.shape[1]; x = torch.remainder(ps / (2 * np.pi) * n - .5, n); i = x.floor().long() % n; f = x - x.floor(); q = ds[:, i] * (1 - f) + ds[:, (i + 1) % n] * f
    d = torch.deg2rad(q[0]); u1 = torch.clamp(.5 - fi / np.radians(2 * YAY), 0, 1); u1 = torch.where(fi < np.radians(YAY), u1, torch.zeros_like(u1)); u2 = 1 - u1
    a = mercek(g, halka(fi - d * u1, ps), 1) * torch.exp(q[1:] * u1)[None]; b = mercek(g, halka(fi + d * u2, ps), 2) * torch.exp(-q[1:] * u2)[None]; return w * a + (1 - w) * b
def bulanik(c, sig):
    r = int(sig * 2.5 + .5); k = torch.exp(-torch.arange(-r, r + 1, device=c.device) ** 2 / (2 * sig * sig)); k = (k / k.sum()).view(1, 1, 1, -1).repeat(3, 1, 1, 1)
    return TF.conv2d(TF.conv2d(TF.pad(c, (r, r, r, r), 'replicate'), k, groups=3), k.transpose(2, 3), groups=3)
def don_(yaw, egim): return np.asarray(ham.don(0, yaw, 0) @ ham.don(egim, 0, 0), np.float32)
