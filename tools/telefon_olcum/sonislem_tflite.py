"""Örtme son işlemlerini (araştırma raporu Yol 1) TFLite modeli olarak dışa aktarır.

Amaç telefonda (S21+ Mali-G78) GPU maliyetini benchmark_model ile ölçmek. Unity'de bunlar
shader olarak yazılacak, TFLite GPU delegesi kaba bir vekil ölçüdür (genelde elle shader'dan yavaş).

Girdi boyutları: kılavuz parlaklık 380×640, MiDaS çıktısı 256×256, sanal derinlik 380×640.
Çıktılar `cikti/*.tflite`:
  yukselt.tflite   : yalnız MiDaS çıktısını 380×640'a çift-doğrusal büyütme (taban)
  fgf.tflite       : Fast Guided Filter (s=2, r=4), parlaklık kılavuzlu
  jbu.tflite       : derinlik kapılı 5×5 Joint Bilateral Upsampling
  ortme.tflite     : yumuşak örtme olasılığı + EMA + çift eşik histerezis
  hepsi.tflite     : JBU + örtme zinciri (tek geçişte toplam maliyet)
  bos*.tflite      : aynı giriş-çıkışlı boş modeller, CPU↔GPU kopyalama payını ayırmak için

Kullanım: <venv>/bin/python tools/telefon_olcum/sonislem_tflite.py
"""
import os

import torch
import torch.nn.functional as F
import litert_torch

H, W = 380, 640
BURASI = os.path.dirname(os.path.abspath(__file__))
CIKTI = os.path.join(BURASI, "cikti")


def kutu(x, r):
    return F.avg_pool2d(x, 2 * r + 1, stride=1, padding=r, count_include_pad=False)


def buyut(d):
    return F.interpolate(d, size=(H, W), mode="bilinear", align_corners=False)


class Yukselt(torch.nn.Module):
    def forward(self, d_lr):
        return buyut(d_lr)


class FGF(torch.nn.Module):
    """He ve Sun 2015 hızlı kılavuzlu filtre: 1/2 çözünürlükte katsayı, tam çözünürlükte uygula."""

    def __init__(self, r=4, eps=1e-3):
        super().__init__()
        self.r, self.eps = r, eps

    def forward(self, Y, d_lr):
        p = buyut(d_lr)
        Ys = F.avg_pool2d(Y, 2)
        ps = F.avg_pool2d(p, 2)
        mI, mp = kutu(Ys, self.r), kutu(ps, self.r)
        cov = kutu(Ys * ps, self.r) - mI * mp
        var = kutu(Ys * Ys, self.r) - mI * mI
        a = cov / (var + self.eps)
        b = mp - a * mI
        a = F.interpolate(kutu(a, self.r), size=(H, W), mode="bilinear", align_corners=False)
        b = F.interpolate(kutu(b, self.r), size=(H, W), mode="bilinear", align_corners=False)
        return a * Y + b


class JBU(torch.nn.Module):
    """5×5 komşulukta parlaklık benzerliği ağırlıklı ortalama. Yalnız derinliğin sıçradığı bantta uygulanır."""

    def __init__(self, sig_y=0.08, sig_s=1.5, esik=0.03):
        super().__init__()
        self.sig_y, self.esik = sig_y, esik
        ofs = [(dy, dx) for dy in range(-2, 3) for dx in range(-2, 3)]
        self.ofs = ofs
        self.ws = [float(torch.exp(torch.tensor(-(dy * dy + dx * dx) / (2 * sig_s ** 2)))) for dy, dx in ofs]

    def forward(self, Y, d_lr):
        d = buyut(d_lr)
        Yp, dp = F.pad(Y, (2, 2, 2, 2), mode="replicate"), F.pad(d, (2, 2, 2, 2), mode="replicate")
        pay = torch.zeros_like(d)
        payda = torch.zeros_like(d)
        dmin, dmax = d, d
        for (dy, dx), ws in zip(self.ofs, self.ws):
            Yk = Yp[:, :, 2 + dy:2 + dy + H, 2 + dx:2 + dx + W]
            dk = dp[:, :, 2 + dy:2 + dy + H, 2 + dx:2 + dx + W]
            w = ws * torch.exp(-((Yk - Y) ** 2) / (2 * self.sig_y ** 2))
            pay = pay + w * dk
            payda = payda + w
            dmin, dmax = torch.minimum(dmin, dk), torch.maximum(dmax, dk)
        kapi = ((dmax - dmin) > self.esik * dmax).float()  # derinlik kapısı: yalnız kontur bandı
        return kapi * (pay / payda) + (1 - kapi) * d


class Ortme(torch.nn.Module):
    """p = smoothstep(-δ, δ, z_sanal − z_gercek), O = α·p + (1−α)·O_önceki, histerezis 0,40/0,60."""

    def __init__(self, alfa=0.35, pay=0.05):
        super().__init__()
        self.alfa, self.pay = alfa, pay

    def forward(self, z_gercek, z_sanal, O_onceki, gizli_onceki):
        dl = self.pay * z_sanal
        t = torch.clamp((z_sanal - z_gercek + dl) / (2 * dl), 0, 1)
        p = t * t * (3 - 2 * t)
        O = self.alfa * p + (1 - self.alfa) * O_onceki
        gizli = torch.where(O > 0.6, torch.ones_like(O), torch.where(O < 0.4, torch.zeros_like(O), gizli_onceki))
        return O, gizli


class Bos21(torch.nn.Module):
    """Kopyalama tabanı: FGF/JBU ile aynı giriş-çıkış, hesap yok denecek kadar az."""

    def forward(self, Y, d_lr):
        return Y + d_lr[:, :, :1, :1]


class Bos42(torch.nn.Module):
    def forward(self, a, b, c, d):
        return a + b, c + d


class Bos52(torch.nn.Module):
    def forward(self, Y, d_lr, z, O, g):
        return Y + z + d_lr[:, :, :1, :1], O + g


class Hepsi(torch.nn.Module):
    def __init__(self):
        super().__init__()
        self.jbu, self.ort = JBU(), Ortme()

    def forward(self, Y, d_lr, z_sanal, O_onceki, gizli_onceki):
        return self.ort(self.jbu(Y, d_lr), z_sanal, O_onceki, gizli_onceki)


def main():
    os.makedirs(CIKTI, exist_ok=True)
    Y = torch.rand(1, 1, H, W)
    d = torch.rand(1, 1, 256, 256) + 0.5
    zs = torch.rand(1, 1, H, W) + 0.5
    O = torch.rand(1, 1, H, W)
    g = (O > 0.5).float()
    isler = {
        "yukselt": (Yukselt(), (d,)),
        "fgf": (FGF(), (Y, d)),
        "jbu": (JBU(), (Y, d)),
        "ortme": (Ortme(), (zs, zs, O, g)),
        "hepsi": (Hepsi(), (Y, d, zs, O, g)),
        "bos21": (Bos21(), (Y, d)),
        "bos42": (Bos42(), (zs, zs, O, g)),
        "bos52": (Bos52(), (Y, d, zs, O, g)),
    }
    for ad, (m, girdi) in isler.items():
        yol = os.path.join(CIKTI, f"{ad}.tflite")
        litert_torch.convert(m.eval(), girdi).export(yol)
        print(ad, os.path.getsize(yol), "bayt", flush=True)


if __name__ == "__main__":
    main()
