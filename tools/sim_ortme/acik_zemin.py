"""Açık zemin kuralı: örtme piksel piksel değil, nesnenin tamamı için ve yumuşak geçişle.

Neden: MiDaS'ın sağlam verdiği tek şey ~2 m'ye kadar zemin (simde 0-1 m 1,00 kat, 1-2 m 0,94-1,02 kat).
Dik yüzeylerde 0,4-8 kat yanılıyor, eşya kenarı ve altı boş eşya güvenilmez. Bu yüzden yalnız zemin
geometrisine dayanılır:
- Harita (harita.Harita): her karede zemin (boş) ve eşyaların zemine değdiği yer (dolu) güncellenir.
- Görüş: nesnenin birkaç noktasından kameraya ışın haritada yürütülür. Noktaların çoğu bir eşyanın
  arkasında kalıyorsa nesne yavaşça solar, açığa çıkınca belirir (çift eşik + birkaç kare tutma).
- Giriş: yaratık haritadaki dolu hücreye yaklaştıkça solar, eşyanın içine girip kaybolur.
- Uzaklık: nesne robottan 1,6 m'den uzaklaşınca solar, 2 m'de yok olur. Gerçek kayıtta MiDaS 1,9 m'deki
  forklifti arkasındaki duvardan ayıramadı, bütün yanlışlar 2 m'den uzakta çıktı.
Oyunda yaratık yalnız açık zeminde dolaşır, eşyaya girip çıkar. Eşyalar açık zemine bırakılır.
Harita robot kımıldamadan altı boş eşyayı (kanepe) bilemez. Bu yüzden canlı bütün kipiyle birlikte kullanılır:
ikisinden biri gizli diyorsa nesne solar (acik_sim.py).
"""
import math

import numpy as np

import harita as HR


# Harita ayarı (sim ölçümü): boş kanıtı zayıf (0,15), çünkü altı boş eşyada alttan görünen zemin eşyayı
# siliyordu. Ayak çarpanı 1,0 (1,1 kasayı 10-15 cm geriye itiyordu), görüntünün %90'ı işlenir.
HARITA_AYAR = {"t0": 0.3, "bos": 0.15, "ayak_carpan": 1.0, "merkez": 0.9}


def noktalar(x, z, yaricap=0.1, yukseklik=(0.08, 0.16, 0.24)):
    """Nesneyi temsil eden dünya noktaları: merkez ve dört yanı, üç yükseklikte (yöne bağlı değil)."""
    xz = [(x, z), (x + yaricap, z), (x - yaricap, z), (x, z + yaricap), (x, z - yaricap)]
    return np.array([(a, h, b) for a, b in xz for h in yukseklik], np.float32)


class Gorunurluk:
    def __init__(self, hr, gir=0.6, cik=0.3, tut=3, sure=0.4, fps=15, giris_bant=0.2, pay=0.08, menzil=(1.6, 2.0)):
        self.hr = hr
        self.gir, self.cik, self.tut = gir, cik, tut
        self.adim_alfa = 1.0 / (sure * fps)
        self.giris_bant, self.pay = giris_bant, pay
        self.menzil = menzil  # bu uzaklıktan sonra solar, sonunda yok (MiDaS ve zemin geometrisi ~2 m'ye kadar güvenilir)
        self.durum = {}

    def engel_orani(self, P, C):
        """Noktalardan kameraya ışınların eşya arkasında kalan payı."""
        d = P - C
        L = np.linalg.norm(d, axis=1)
        gizli, _ = self.hr._yuru(np.broadcast_to(C, d.shape), d / L[:, None], L - self.pay)
        return float(gizli.mean())

    def engel_uzaklik(self, x, z, r=0.4):
        """Merkezden en yakın dolu hücrenin kenarına yatay uzaklık (r içinde yoksa r)."""
        i, j, _ = self.hr._hucre(np.array([x]), np.array([z]))
        n = int(math.ceil(r / HR.HUCRE))
        i0, i1 = max(int(i[0]) - n, 0), min(int(i[0]) + n + 1, HR.NZ)
        j0, j1 = max(int(j[0]) - n, 0), min(int(j[0]) + n + 1, HR.NX)
        ii, jj = np.nonzero(self.hr.lo[i0:i1, j0:j1] > self.hr.esik)
        if not len(ii):
            return r
        cz = HR.Z0 + (ii + i0 + 0.5) * HR.HUCRE
        cx = HR.X0 + (jj + j0 + 0.5) * HR.HUCRE
        return float(max(np.min(np.hypot(cx - x, cz - z)) - HR.HUCRE / 2, 0.0))

    def adim(self, kim, x, z, C, P=None):
        """Bir nesnenin bu karedeki saydamlığı (1 görünür, 0 yok). C: kamera merkezi (dünya)."""
        P = noktalar(x, z) if P is None else P
        o = self.engel_orani(P, C)
        st = self.durum.get(kim)
        if st is None:
            st = self.durum[kim] = {"gizli": o > self.gir, "say": 0, "alfa": 0.0 if o > self.gir else 1.0}
        istek = (o > self.gir) if not st["gizli"] else not (o < self.cik)
        if istek != st["gizli"]:
            st["say"] += 1
            if st["say"] >= self.tut:
                st["gizli"], st["say"] = istek, 0
        else:
            st["say"] = 0
        hedef = 0.0 if st["gizli"] else 1.0
        st["alfa"] += max(-self.adim_alfa, min(self.adim_alfa, hedef - st["alfa"]))
        giris = min(1.0, self.engel_uzaklik(x, z) / self.giris_bant) if self.giris_bant else 1.0
        uzak = float(math.hypot(x - C[0], z - C[2]))
        menzil = 1.0 if not self.menzil else min(1.0, max(0.0, (self.menzil[1] - uzak) / (self.menzil[1] - self.menzil[0])))
        return min(st["alfa"], giris), {"engel": o, "giris": giris, "menzil": menzil, "uzak": uzak}

    def son_alfa(self, alfa, bilgi):
        """Görüş ya da birleşik kuraldan gelen saydamlığa uzaklık solmasını uygular."""
        return min(alfa, bilgi["menzil"])
