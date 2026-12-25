"""Görsel odometriyi raporda anlatıldığı gibi görünür kılar: 360 şeritten dönüş, kuşbakışı zeminden ilerleme.
Ekrandaki sayılar konum motorunun kendi ölçümüdür (konum.npz, H), eşleşme haritası burada aynı yöntemle (Fourier) çizilir."""
import torch
from arka import *
def serit(g, yaw=0., w=1920, h=190, ust=24., alt=-18.5):
    "yatay 360 derece açılmış görüntü, ortası robotun önü + yaw"
    a = torch.deg2rad((torch.arange(w, device=D) + .5) / w * 360 - 180 + yaw); e = torch.deg2rad(torch.linspace(ust, alt, h, device=D)); e, a = torch.meshgrid(e, a, indexing='ij')
    return ornek(g, torch.stack([torch.sin(a) * torch.cos(e), torch.sin(e), torch.cos(a) * torch.cos(e)], -1))
def kusbakisi(g, don=0., n=512, en=1.8, dx=0., dz=0.):
    "robotun çevresindeki zemin, yukarı = ileri"
    q = (torch.arange(n, device=D) + .5) / n * en - en / 2; z, x = torch.meshgrid(-q, q, indexing='ij'); a = np.radians(don); x, z = x + dx, z + dz
    return ornek(g, torch.stack([x * np.cos(a) + z * np.sin(a), torch.full_like(x, -YUK), -x * np.sin(a) + z * np.cos(a)], -1))
def esle(a, b, en=1.8):
    "iki kuşbakışı arasındaki kaymanın haritası (faz ilintisi), merkez = kayma yok"
    n = a.shape[-1]; q = torch.linspace(-1, 1, n, device=D); z, x = torch.meshgrid(-q, q, indexing='ij')
    m = torch.clamp((1 - z.abs()) / .15, 0, 1) * torch.clamp((1 - x.abs()) / .15, 0, 1) * torch.clamp((torch.maximum(z - .12, x.abs() - .55 - (-z).clamp(min=0) * .35)) / .1, 0, 1)      # yalnız zemin: robotun gövdesi ve antenleri dışarıda
    def h(c): c = c.mean(1)[0]; c = c - bulanik(c[None, None].repeat(1, 3, 1, 1), 9.)[0, 0]; c = c / (bulanik((c * c)[None, None].repeat(1, 3, 1, 1), 14.)[0, 0].sqrt() + .006); return torch.fft.fft2(c * m)
    A, B = h(a), h(b); R = A * B.conj(); R = R / (R.abs() + 1e-3 * R.abs().max()); c = torch.fft.fftshift(torch.fft.ifft2(R).real); return bulanik(c[None, None].repeat(1, 3, 1, 1), 2.5)[0, 0]
