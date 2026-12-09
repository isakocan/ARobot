"""Haritalı örtme denemesi: MiDaS'tan zemin üstü yükseklik haritası (2,5B) kurulur, örtme haritadan okunur.

Neden zemin ayağı: MiDaS'ın cetvelle metreye çevrilmiş değeri zeminde doğru ama dik yüzeylerde çok yanlış
(kasayı 0,4 kat, duvarı 3-8 kat uzak görüyor). Bu yüzden eşyanın yeri MiDaS değerinden değil, eşyanın
zemine değdiği satırdan bulunur. Kamera yüksekliği ve eğimi bilindiği için o satırın uzaklığı geometriden gelir.
MiDaS yalnız "bu piksel zemin mi değil mi" sorusunu yanıtlar.

Her karede, her sütunda (2 pikselde bir) aşağıdan yukarı:
1. Zemin pikseli: MiDaS uzaklığı o satırdaki zemin uzaklığına %20 içinde yakınsa. Bu pikseller haritada boş kanıtıdır.
2. Ayak: zemin olmayan ilk 4 piksellik dizinin alt ucu. Yeri zemin geometrisinden, haritada dolu kanıtıdır.
3. Tepe: ayaktan yukarı, zemin yeniden görünene ya da MiDaS uzaklığı sıçrayana (1,6 kat) kadar. Yükseklik
   tepenin ayakla aynı yatay uzaklıkta olduğu varsayımıyla bulunur.
Harita 4 cm hücreli, log-olasılık tutar (dolu +1,0, boş −0,3, kare başına hücre bir kez).

Örtme: sanal pikselin ışını 2 cm adımla yürünür. Sanal derinlikten önce dolu bir hücrenin yüksekliğinin altından
geçerse gizli. Işının geçtiği hücrelerin hepsi gözlenmişse karar haritanındır, gözlenmemiş hücre varsa canlı kural
(Yol 1) kullanılır.
"""
import math

import numpy as np

import yol1

W, H, F, CX, CY = yol1.W, yol1.H, yol1.F, yol1.CX, yol1.CY
HUCRE = 0.04
X0, X1, Z0, Z1 = -4.5, 4.5, -4.5, 3.5
NX, NZ = int(round((X1 - X0) / HUCRE)), int(round((Z1 - Z0) / HUCRE))

# kamera ekseninde ışınların eğimli (dünya) dikey bileşeni: Ry y'yi değiştirmez, yalnız eğim
_cx, _sx = math.cos(yol1.EGIM), math.sin(yol1.EGIM)
_DY = _cx * yol1.ISIN[..., 1] - _sx * yol1.ISIN[..., 2]
ZF = np.where(_DY < -1e-4, yol1.H_KAM / np.maximum(-_DY, 1e-4), np.inf).astype(np.float32)  # zemin derinliği (kamera z)
ZF_SATIR = ZF[:, W // 2]
_QF = 1.0 / np.where(np.isfinite(ZF), ZF, 1e9)


def egim(z_eq, w=6):
    """Sütun boyunca ters derinlik eğiminin zemindeki eğime oranı: zemin ~1, dik yüzey ~0."""
    import cv2
    q = cv2.GaussianBlur(1.0 / z_eq, (0, 0), 1.5)
    s = np.zeros_like(q)
    s[w // 2:w // 2 + H - w] = (q[w:] - q[:-w]) / np.maximum(_QF[w:] - _QF[:-w], 1e-6)
    return s


class Harita:
    def __init__(self, menzil=2.5, zemin_tol=0.20, egim_esik=0.6, ayak_n=10, sicrama=1.6, dolu=0.25, bos=0.3, esik=0.5, ayak_carpan=1.1, sinir=(-3.0, 4.0),
                 adim_sut=2, merkez=0.6, poz_gurultu=(0.0, 0.0), tohum=2):
        self.menzil, self.zemin_tol, self.ayak_n, self.sicrama = menzil, zemin_tol, ayak_n, sicrama
        self.egim_esik, self.esik, self.ayak_carpan = egim_esik, esik, ayak_carpan
        self.dolu, self.bos, self.sinir, self.adim_sut = dolu, bos, sinir, adim_sut
        self.merkez = merkez  # yalnız görüntünün orta bölümü işlenir (kenarda 95° kırpmanın gerilmesi MiDaS'ı bozuyor)
        self.lo = np.zeros((NZ, NX), np.float32)
        self.h_top = np.zeros((NZ, NX), np.float32)
        self.h_n = np.zeros((NZ, NX), np.float32)
        self.gm, self.gd = poz_gurultu[0], math.radians(poz_gurultu[1])
        self.rs = np.random.default_rng(tohum)
        self.v_uzak = int(np.argmax(ZF_SATIR < menzil))  # menzil içindeki en üst satır
        self.son_ayak = None

    def _poz(self, rb):
        return {"x": rb["x"] + self.rs.normal(0, self.gm), "z": rb["z"] + self.rs.normal(0, self.gm),
                "th": rb["th"] + self.rs.normal(0, self.gd)}

    @staticmethod
    def _hucre(x, z):
        i = np.floor((z - Z0) / HUCRE).astype(np.int64)
        j = np.floor((x - X0) / HUCRE).astype(np.int64)
        ok = (i >= 0) & (i < NZ) & (j >= 0) & (j < NX)
        return i, j, ok

    def _dunya(self, u, v, t, kam):
        R, C = kam
        d = yol1.ISIN[v, u] * t[..., None]
        return d @ R.T + C

    def isle(self, z_eq, rb=None, kam=None):
        """Bir karenin MiDaS uzaklığını (zemin-eşdeğer, m) haritaya ekler. kam verilirse (ör. Yol 1'in gürültülü
        pozu) o kullanılır, yoksa rb'ye bu sınıfın poz gürültüsü eklenir."""
        kam = kam if kam is not None else yol1.kamera(self._poz(rb))
        self.kam = kam
        yari = self.merkez * W / 2
        sut = np.arange(int(CX - yari), int(CX + yari), self.adim_sut)
        satirlar = np.arange(H - 1, self.v_uzak - 1, -1)          # aşağıdan yukarı
        zs = z_eq[np.ix_(satirlar, sut)]                          # (satır, sütun)
        zf = ZF_SATIR[satirlar][:, None]
        zemin = np.abs(zs / zf - 1.0) < self.zemin_tol
        if self.egim_esik is not None:
            zemin |= egim(z_eq)[np.ix_(satirlar, sut)] > self.egim_esik
        # ayak: zemin olmayan ilk ayak_n'lik dizi
        zd = (~zemin).astype(np.int32)
        k = np.cumsum(zd, 0)
        k_n = np.vstack([np.zeros((self.ayak_n, len(sut)), np.int32), k[:-self.ayak_n]])
        dizi = (k - k_n) >= self.ayak_n                           # bu satırda biten ayak_n'lik zemin dışı dizi
        var = dizi.any(0)
        bitis = np.argmax(dizi, 0)
        ayak_i = np.where(var, bitis - self.ayak_n + 1, len(satirlar))  # ayağın satır indeksi
        # boş kanıt: ayağın altındaki zemin pikselleri
        ii = np.arange(len(satirlar))[:, None]
        bos_m = zemin & (ii < ayak_i[None, :])
        bi, bj = np.nonzero(bos_m)
        bos_h = set()
        if len(bi):
            P = self._dunya(sut[bj], satirlar[bi], ZF_SATIR[satirlar[bi]], kam)
            hi, hj, ok = self._hucre(P[:, 0], P[:, 2])
            bos_h = np.unique(hi[ok] * NX + hj[ok])
        # ayak ve tepe
        dolu_h, yuk = [], []
        ayaklar = []
        for c in np.nonzero(var)[0]:
            a = ayak_i[c]
            va = satirlar[a]
            d = ZF_SATIR[va] * self.ayak_carpan
            z_ref = np.median(zs[a:a + self.ayak_n, c])
            t = a
            while t + 1 < len(satirlar) and not zemin[t + 1, c] and zs[t + 1, c] < self.sicrama * z_ref:
                t += 1
            ust_v = satirlar[t] if t + 1 < len(satirlar) else 0     # menzil sınırına dek sürdüyse görüntü üstü
            if t + 1 >= len(satirlar):
                col = z_eq[:satirlar[-1], sut[c]][::-1]
                kes = np.nonzero(col >= self.sicrama * z_ref)[0]
                ust_v = satirlar[-1] - 1 - (kes[0] if len(kes) else len(col) - 1)
            u = sut[c]
            Pa = self._dunya(np.array([u]), np.array([va]), np.array([d]), kam)[0]
            # tepe: aynı yatay uzaklıkta, ışının yüksekliği
            R, C = kam
            dr = yol1.ISIN[ust_v, u] @ R.T
            yatay_a = math.hypot(Pa[0] - C[0], Pa[2] - C[2])
            yatay_d = math.hypot(dr[0], dr[2])
            h = C[1] + dr[1] * (yatay_a / max(yatay_d, 1e-6))
            ayaklar.append((u, va, ust_v))
            dolu_h.append((Pa[0], Pa[2]))
            yuk.append(max(h, 0.03))
        self.son_ayak = ayaklar
        if dolu_h:
            xs, zs_ = np.array(dolu_h).T
            hi, hj, ok = self._hucre(xs, zs_)
            idx = hi[ok] * NX + hj[ok]
            hh = np.array(yuk)[ok]
            lo = self.lo.reshape(-1)
            ht, hn = self.h_top.reshape(-1), self.h_n.reshape(-1)
            np.add.at(ht, idx, hh)
            np.add.at(hn, idx, 1.0)
            u_idx = np.unique(idx)
            lo[u_idx] += self.dolu
            bos_h = np.setdiff1d(bos_h, u_idx) if len(bos_h) else bos_h
        if len(bos_h):
            self.lo.reshape(-1)[bos_h] -= self.bos
        np.clip(self.lo, *self.sinir, out=self.lo)

    def _yuru(self, C, d, son, adim=0.02):
        """Işınları yürür. Dönüş: (gizli, bilinmez)."""
        n = len(d)
        gizli = np.zeros(n, bool)
        bilinmez = np.zeros(n, bool)
        dolu = self.lo > self.esik
        gozlu = np.abs(self.lo) > 0.25
        h = np.where(self.h_n > 0, self.h_top / np.maximum(self.h_n, 1), 0.0)
        t = 0.15
        tmax = float(son.max())
        while t < tmax:
            akt = t < son
            P = C[akt] + d[akt] * t
            i, j, ok = self._hucre(P[:, 0], P[:, 2])
            ia = np.nonzero(akt)[0]
            iok, jok = np.clip(i, 0, NZ - 1), np.clip(j, 0, NX - 1)
            dl = ok & dolu[iok, jok] & (P[:, 1] < h[iok, jok])
            gizli[ia[dl]] = True
            bilinmez[ia[ok & ~gozlu[iok, jok]]] = True
            t += adim
        return gizli, bilinmez

    def ortme(self, z_sanal, canli_vis, pay=0.06, kenar=0.04):
        """Dönüş: (görünürlük, haritanın karar verdiği piksel maskesi).
        Karar haritanın olması için ışın, sağa, sola ve yukarı kenar (m) kaydırılınca da aynı sonucu vermeli.
        Eşyanın kenarına yakın ışınlarda (hücre 4 cm, ayak birkaç cm kayık) ve bilinmeyen yerde canlı kural kalır."""
        vis = canli_vis.copy()
        karar = np.zeros((H, W), bool)
        vv, uu = np.nonzero(np.isfinite(z_sanal))
        if not len(vv):
            return vis, karar
        R, C = self.kam
        d = yol1.ISIN[vv, uu] @ R.T                                 # (n,3) dünya yönü, kamera z başına
        zs = z_sanal[vv, uu]
        son = zs - np.maximum(pay * zs, 0.05)
        C0 = np.broadcast_to(C, d.shape)
        gizli, bilinmez = self._yuru(C0, d, son)
        karar_p = gizli | ~bilinmez
        if kenar > 0:
            sag = R[:, 0] * kenar                                    # kameranın sağı ve yukarısı (dünya)
            yuk = R[:, 1] * kenar
            for k in (sag, -sag, yuk):
                g2, _ = self._yuru(C0 + k, d, son)
                karar_p &= g2 == gizli
        vis[vv[karar_p], uu[karar_p]] = np.where(gizli[karar_p], 0.0, 1.0)
        karar[vv[karar_p], uu[karar_p]] = True
        return vis, karar

    def resim(self, olcek=2):
        """Kuşbakışı harita: koyu boş, açık dolu (yüksekliğe göre), gri bilinmeyen."""
        import cv2
        h = np.where(self.h_n > 0, self.h_top / np.maximum(self.h_n, 1), 0.0)
        r = np.full((NZ, NX, 3), 90, np.uint8)
        r[self.lo < -0.25] = (40, 36, 34)
        dl = self.lo > self.esik
        renk = cv2.applyColorMap(np.clip(h / 1.0 * 255, 0, 255).astype(np.uint8), cv2.COLORMAP_TURBO)
        r[dl] = renk[dl]
        return cv2.resize(r, (NX * olcek, NZ * olcek), interpolation=cv2.INTER_NEAREST)
