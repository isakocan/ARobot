"""Örtme araştırması Yol 1 (docs/ortme-arastirmasi.md): MiDaS + kenar oturtma + zamanda kararlılık.

Her karede:
1. MiDaS çıktısı (640×380'e büyütülmüş ters derinlik) parlaklık kılavuzlu, derinlik kapılı
   5×5 JBU ile görüntü kenarlarına oturtulur. Telefondaki shader eşi 1,44 ms ölçüldü.
2. Zemin doğrusu cetveliyle zemin-eşdeğer uzaklığa çevrilir (sıralama kuralıyla aynı).
3. Yumuşak örtme olasılığı: sıralama kuralının %10 pay ve %10 geçiş bandı.
4. Önceki karenin olasılık haritası kamera hareketiyle bu kareye taşınır (geri-yansıtma),
   EMA ile harmanlanır. Yeni açılan alan (parlaklık farkı > 0,08, derinlik farkı > %40 ya da kare dışı) geçmişi siler.
5. Çift eşikli histerezis: örtülmek için O > 0,60, tekrar görünmek için O < 0,40.

Poz: simülasyonun gerçek pozu + ArUco'nun bırakacağı kadar küçük gürültü (1 cm, 0,5°).
"""
import math

import cv2
import numpy as np

W, H = 640, 380
F = (W / 2) / math.tan(math.radians(95 / 2))
CX, CY = W / 2, H / 2
EGIM = math.radians(-4.0)
H_KAM = 0.1721

_uu, _vv = np.meshgrid(np.arange(W, dtype=np.float32) + 0.5, np.arange(H, dtype=np.float32) + 0.5)
ISIN = np.stack([(_uu - CX) / F, -(_vv - CY) / F, -np.ones_like(_uu)], -1)  # three.js kamera ekseni, z=−1 ileri


def kamera(rb):
    """three.js YXZ: R = Ry(th)·Rx(eğim). Dönüş: (R, merkez)."""
    th = rb["th"]
    cy, sy, cx, sx = math.cos(th), math.sin(th), math.cos(EGIM), math.sin(EGIM)
    Ry = np.array([[cy, 0, sy], [0, 1, 0], [-sy, 0, cy]], np.float32)
    Rx = np.array([[1, 0, 0], [0, cx, -sx], [0, sx, cx]], np.float32)
    return Ry @ Rx, np.array([rb["x"], H_KAM, rb["z"]], np.float32)


def jbu(p, Y, sig_y=0.08, sig_s=1.5, kapi_oran=0.03):
    """Derinlik kapılı 5×5 joint bilateral: yalnız derinliğin sıçradığı bantta parlaklık kenarına oturtur."""
    pp = cv2.copyMakeBorder(p, 2, 2, 2, 2, cv2.BORDER_REPLICATE)
    Yp = cv2.copyMakeBorder(Y, 2, 2, 2, 2, cv2.BORDER_REPLICATE)
    pay = np.zeros_like(p)
    payda = np.zeros_like(p)
    dmn, dmx = p.copy(), p.copy()
    for dy in range(-2, 3):
        for dx in range(-2, 3):
            pk = pp[2 + dy:2 + dy + H, 2 + dx:2 + dx + W]
            Yk = Yp[2 + dy:2 + dy + H, 2 + dx:2 + dx + W]
            w = math.exp(-(dy * dy + dx * dx) / (2 * sig_s ** 2)) * np.exp(-((Yk - Y) ** 2) / (2 * sig_y ** 2))
            pay += w * pk
            payda += w
            np.minimum(dmn, pk, out=dmn)
            np.maximum(dmx, pk, out=dmx)
    kapi = (dmx - dmn) > kapi_oran * np.abs(dmx)
    return np.where(kapi, pay / payda, p).astype(np.float32)


class Yol1:
    def __init__(self, alfa=0.35, pay=0.10, gecis=0.10, ust=0.60, alt=0.40, poz_gurultu=(0.01, 0.5), tohum=1,
                 y_esik=0.08, z_esik=0.40, duzelt=None):
        self.alfa, self.pay, self.gecis, self.ust, self.alt = alfa, pay, gecis, ust, alt
        self.y_esik, self.z_esik = y_esik, z_esik
        self.gm, self.gd = poz_gurultu[0], math.radians(poz_gurultu[1])
        self.rs = np.random.default_rng(tohum)
        self.duzelt = duzelt  # z_eq düzeltici (ör. harita.ayak_duzelt), None ise yok
        self.O = self.gizli = self.z = self.z_ham = self.kam = None

    def _poz(self, rb):
        return {"x": rb["x"] + self.rs.normal(0, self.gm), "z": rb["z"] + self.rs.normal(0, self.gm),
                "th": rb["th"] + self.rs.normal(0, self.gd)}

    def _tasi(self, z, kam, Ycur):
        """Bu karenin her pikselini önceki kareye yansıtıp O, gizli ve derinliği oradan örnekler."""
        R, C = kam
        R0, C0 = self.kam
        X = ISIN * np.minimum(z, 12.0)[..., None]
        Xd = X @ R.T + C                     # dünya
        X0 = (Xd - C0) @ R0                  # önceki kamera (R0ᵀ·v)
        z0 = -X0[..., 2]
        ok = z0 > 0.05
        u0 = np.where(ok, F * X0[..., 0] / np.maximum(z0, 1e-3) + CX - 0.5, -10).astype(np.float32)
        v0 = np.where(ok, -F * X0[..., 1] / np.maximum(z0, 1e-3) + CY - 0.5, -10).astype(np.float32)
        ici = ok & (u0 >= 0) & (u0 <= W - 1) & (v0 >= 0) & (v0 <= H - 1)
        O0 = cv2.remap(self.O, u0, v0, cv2.INTER_LINEAR, borderMode=cv2.BORDER_REPLICATE)
        g0 = cv2.remap(self.gizli, u0, v0, cv2.INTER_NEAREST, borderMode=cv2.BORDER_REPLICATE)
        zp = cv2.remap(self.z, u0, v0, cv2.INTER_NEAREST, borderMode=cv2.BORDER_REPLICATE)
        Yp = cv2.remap(self.Y, u0, v0, cv2.INTER_LINEAR, borderMode=cv2.BORDER_REPLICATE)
        # yeni açılan alan: parlaklık farkı ya da büyük derinlik farkı. Derinlik eşiği gevşek, çünkü
        # MiDaS'ın uzak bölgede zemin-eşdeğer uzaklığı kareden kareye %15'ten fazla oynuyor.
        # önceki karede o noktada sanal nesne yoksa örtme geçmişi tanımsız, taşınmaz
        var0 = cv2.remap(self.var, u0, v0, cv2.INTER_NEAREST, borderMode=cv2.BORDER_CONSTANT, borderValue=0) > 0.5
        tutarli = ici & var0 & (np.abs(Yp - Ycur) < self.y_esik) & (np.abs(zp - z0) < self.z_esik * z0)
        return O0, g0, tutarli

    def adim(self, Y, p_full, ab, z_sanal, rb):
        """Y: parlaklık 0..1, p_full: 640×380 MiDaS ham, ab: zemin doğrusu cetveli, z_sanal: sanal derinlik (inf=yok).
        Dönüş: görünürlük (1 = sanal nesne görünür)."""
        import ortme_sirali as Ors
        pj = jbu(p_full.astype(np.float32), Y.astype(np.float32))
        z = Ors.esdeger_dogru(pj, ab).astype(np.float32)
        z = np.where(np.isfinite(z) & (z > 0), z, 12.0).astype(np.float32)
        self.z_ham = z
        return self.adim_z(Y, self.duzelt(z) if self.duzelt else z, z_sanal, rb)

    def adim_z(self, Y, z, z_sanal, rb):
        """adim'in JBU ve cetvelden sonraki kısmı. z: kenara oturtulmuş zemin-eşdeğer uzaklık (m)."""
        import ortme_sirali as Ors
        var = np.isfinite(z_sanal)
        p_ort = np.where(var, 1.0 - Ors.gor_sirali(z, z_sanal, self.pay), 0.0).astype(np.float32)
        kam = kamera(self._poz(rb))
        if self.O is None:
            O, g_on = p_ort, (p_ort > 0.5).astype(np.float32)
        else:
            O0, g0, tutarli = self._tasi(z, kam, Y)
            O = np.where(tutarli, self.alfa * p_ort + (1 - self.alfa) * O0, p_ort).astype(np.float32)
            g_on = np.where(tutarli, g0, (p_ort > 0.5)).astype(np.float32)
        gizli = np.where(O > self.ust, 1.0, np.where(O < self.alt, 0.0, g_on)).astype(np.float32)
        self.O, self.gizli, self.z, self.kam, self.Y = O, gizli, z, kam, Y
        self.var = var.astype(np.float32)
        return 1.0 - gizli
