"""Ham 360 karelerden, istenen göz yerinden ve bakış yönünden düz görüntü üretir (ekran kartında). Filtre yok, yalnız büyütme ve hafif netleştirme.
Oda, zemin ve OK metre uzakta yuvarlak duvar sayılır: göz iki kare arasında birkaç santim ilerlese de zemin doğru akar."""
import torch, torch.nn.functional as TF
from kaynak import *
D = 'cuda' if torch.cuda.is_available() else 'cpu'
YUK, DUVAR = .189, 3.2
class Arka:
    def __init__(s, ara, t0, t1):
        s.yol = np.load(ara + '/yol.npz'); s.k = s.yol['kare']; s.R = ham_kareler(t0 - .3, t1 + .2); s.T = np.array([r[0] for r in s.R]); s._g = {}
    def goz(s, t): g = s.yol['goz']; return [float(np.interp(t, g[:, 0], g[:, j])) for j in (1, 2, 3, 4)]      # x, z, robot yönü, bakış
    def kare(s, i):
        if i not in s._g:
            if len(s._g) > 3: s._g.pop(next(iter(s._g)))
            a = torch.from_numpy(s.R[i][1]).to(D).permute(2, 0, 1)[None].float() / 255; s._g[i] = a
        return s._g[i]
    def cek(s, t, x, z, yaw, egim, fov, w=1920, h=1080, net=.55):
        "egim aşağı +, fov yatay. BGR uint8 döndürür"
        i = max(0, int(np.searchsorted(s.T, t + 1e-3)) - 1); kt = s.T[i]; kx, kz, ky = [float(np.interp(kt, s.k[:, 0], s.k[:, j])) for j in (1, 2, 3)]
        F = w / 2 / np.tan(np.radians(fov / 2)); R = torch.tensor(don_(yaw, egim), device=D, dtype=torch.float32)
        v, u = torch.meshgrid(torch.arange(h, device=D) + .5, torch.arange(w, device=D) + .5, indexing='ij'); d = torch.stack([(u - w / 2) / F, -(v - h / 2) / F, torch.ones_like(u)], -1) @ R.T
        # ışının odaya değdiği yer, kareyi çeken kameraya göre
        ox, oz = x - kx, z - kz; a = d[..., 0] ** 2 + d[..., 2] ** 2; b = ox * d[..., 0] + oz * d[..., 2]; duv = (-b + torch.sqrt(torch.clamp(b * b - a * (ox * ox + oz * oz - DUVAR ** 2), min=0))) / torch.clamp(a, min=1e-6)
        zem = torch.where(d[..., 1] < -1e-4, -YUK / torch.clamp(d[..., 1], max=-1e-4), torch.full_like(duv, 1e9)); n = torch.minimum(duv, zem)[..., None]
        p = torch.stack([ox + d[..., 0] * n[..., 0], d[..., 1] * n[..., 0], oz + d[..., 2] * n[..., 0]], -1) @ torch.tensor(don_(ky, 0), device=D, dtype=torch.float32)      # kameranın kendi ekseni
        c = ornek(s.kare(i), p)
        if net:
            for sig, g in ((1.6, .5), (4., .5)): c = c + net * g * (c - bulanik(c, sig))
        return (c.clamp(0, 1)[0].permute(1, 2, 0) * 255 + .5).byte().cpu().numpy()
def ornek(g, p, dikis=.07):
    "g: ham kare (1,3,720,1280), p: kamera eksenindeki yönler. İki merceğin birleştiği yer (yanlar) yumuşak geçer"
    p = p / p.norm(dim=-1, keepdim=True) @ torch.tensor(ham.EG.T, device=D, dtype=torch.float32); c = torch.stack([-p[..., 1], p[..., 0], p[..., 2]], -1)
    k2 = torch.stack([-c[..., 0], c[..., 1], -c[..., 2]], -1) @ torch.tensor(ham.L2D.T, device=D, dtype=torch.float32); w = torch.clamp(c[..., 2] / dikis * .5 + .5, 0, 1)[None, None]; cik = 0
    for k, L, a in ((c, ham.L1, w), (k2, ham.L2, 1 - w)):
        th = torch.arccos(k[..., 2].clamp(-1, 1)); n = torch.hypot(k[..., 0], k[..., 1]).clamp(min=1e-9); r = th * (1 + L[3] * (th * th - 1)) * L[2]
        q = torch.stack([(L[0] + k[..., 0] / n * r) / 640 - 1, (L[1] - k[..., 1] / n * r) / 360 - 1], -1)[None]; cik = cik + a * TF.grid_sample(g, q, mode='bicubic', padding_mode='border', align_corners=False)
    return cik
def bulanik(c, sig):
    r = int(sig * 2.5 + .5); k = torch.exp(-torch.arange(-r, r + 1, device=c.device) ** 2 / (2 * sig * sig)); k = (k / k.sum()).view(1, 1, 1, -1).repeat(3, 1, 1, 1)
    return TF.conv2d(TF.conv2d(TF.pad(c, (r, r, r, r), 'replicate'), k, groups=3), k.transpose(2, 3), groups=3)
def don_(yaw, egim): return np.asarray(ham.don(0, yaw, 0) @ ham.don(egim, 0, 0), np.float32)
