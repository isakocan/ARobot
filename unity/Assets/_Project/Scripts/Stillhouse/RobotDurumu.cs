using System;
using UnityEngine;

namespace ARaki.Stillhouse
{
    /// <summary>
    /// 3 vitesli saha robotu durumu: hız, motor ses yarıçapı, batarya (tur süresi),
    /// 3 eşya slotu, hasar, kulede saklanma/tamir ve otomatik sigorta hesabı.
    /// Sayılar: docs/oyun-kararlar.md "Arayüz (3 vites)".
    /// </summary>
    public sealed class RobotDurumu
    {
        public const int MaksSlot = 3;

        public Vites AktifVites { get; private set; } = Vites.Normal;
        public bool FarAcik { get; set; }
        public bool TelsizAcik { get; set; } = true;
        public bool KuledeSaklaniyor { get; set; }

        /// <summary>0..1 arası kalan batarya (başlangıçta far açık normal sürüşte 4,4-5,9 dk).</summary>
        public float Batarya { get; private set; } = 1.0f;
        public float MaksBataryaSaniye { get; set; } = 240f;

        public int Hasar { get; private set; }
        public int MaksHasar { get; set; } = 3;
        public int EfektifMaksHasar => MaksHasar + (ZirhliTampon ? 1 : 0);
        public bool Bozuldu => Hasar >= EfektifMaksHasar || Batarya <= 0f;

        public int BozulmaSayisi { get; private set; }
        public int CekilenFotografSayisi { get; private set; }
        public int AcilanPortalSayisi { get; private set; }

        public string[] Slotlar { get; } = new string[MaksSlot];

        // Yükseltme bayrakları
        public bool SessizDisli { get; set; }
        public bool GucluFar { get; set; }
        public bool ZirhliTampon { get; set; }

        public event Action DurumDegisti;

        public Vites SonrakiVites()
        {
            AktifVites = AktifVites switch
            {
                Vites.Yavas => Vites.Normal,
                Vites.Normal => Vites.Hizli,
                _ => Vites.Yavas
            };
            DurumDegisti?.Invoke();
            return AktifVites;
        }

        public void VitesAyarla(Vites vites)
        {
            AktifVites = vites;
            DurumDegisti?.Invoke();
        }

        public float HedefHizMsn(bool hareketEdiyor) => VitesHizi(AktifVites, hareketEdiyor);

        /// <summary>Kumandada vites yok: tetik tam basılınca robotun en yüksek hızı (hızlı vitesle aynı, yükseltme ve hasar dahil).</summary>
        public float EnYuksekHizMsn() => VitesHizi(Vites.Hizli, true);

        /// <summary>
        /// Kumandayla sürerken vites tetiğe göre kendiliğinden seçilir (ses yarıçapı ve pil tüketimi vitese bağlı):
        /// hızın %35'ine kadar yavaş, %70'ine kadar normal, üstü hızlı. Değişmediyse olay tetiklenmez.
        /// </summary>
        public void VitesiHizaGoreAyarla(float oran01)
        {
            float o = Mathf.Abs(oran01);
            var v = o < 0.35f ? Vites.Yavas : o < 0.70f ? Vites.Normal : Vites.Hizli;
            if (v != AktifVites) VitesAyarla(v);
        }

        float VitesHizi(Vites vites, bool hareketEdiyor)
        {
            if (Bozuldu || !hareketEdiyor) return 0f; // Bozulan robot sürülemez, tur orada biter
            float hiz = vites switch
            {
                Vites.Yavas => 0.15f,
                Vites.Normal => 0.30f,
                Vites.Hizli => 0.45f,
                _ => 0f
            };
            if (SessizDisli) hiz *= 0.92f;
            if (ZirhliTampon) hiz *= 0.94f;
            // Hasar biriktikçe robot hafifçe ağırlaşır (karar: hasar birikir, yavaşlar)
            if (Hasar > 0) hiz *= Mathf.Max(0.76f, 1f - Hasar * 0.07f);
            return hiz;
        }

        public float MotorSesYaricapi(bool hareketEdiyor, bool uyanikDullahan = false)
        {
            if (!hareketEdiyor) return 0f;
            float r = AktifVites switch
            {
                Vites.Yavas => 0.5f,
                Vites.Normal => 1.5f,
                Vites.Hizli => 3.0f,
                _ => 0f
            };
            if (SessizDisli) r *= 0.65f;
            if (uyanikDullahan) r *= 1.5f;
            return r;
        }

        public void Guncelle(float dt, bool hareketEdiyor)
        {
            if (Bozuldu) return;
            // Oranlar gece turlarının sürüş kayıtlarından. Tam pil far açık normal sürüşte ~4 dakika, dolaşarak 5 dakikaya yakın gider
            float tuketim = !hareketEdiyor ? 0.4f : AktifVites switch
            {
                Vites.Yavas => 0.65f,
                Vites.Normal => 0.85f,
                Vites.Hizli => 1.25f,
                _ => 0.4f
            };
            if (FarAcik) tuketim += GucluFar ? 0.25f : 0.15f;
            if (ZirhliTampon) tuketim += 0.10f;

            Batarya = Mathf.Clamp01(Batarya - (tuketim * dt) / Mathf.Max(MaksBataryaSaniye, 1f));
            if (Batarya <= 0f)
            {
                BozulmaSayisi++;
                DurumDegisti?.Invoke();
            }
        }

        public void HasarAl(int miktar = 1)
        {
            if (Bozuldu) return;
            Hasar = Mathf.Min(Hasar + miktar, EfektifMaksHasar);
            if (Hasar >= EfektifMaksHasar)
            {
                BozulmaSayisi++;
                FarAcik = false;
                TelsizAcik = false;
            }
            DurumDegisti?.Invoke();
        }

        public void TamirEt()
        {
            if (Hasar <= 0) return;
            Hasar = 0;
            DurumDegisti?.Invoke();
        }

        public int PortalAc(OyunAsamasi asama, int bazPortalUcreti = 20)
        {
            AcilanPortalSayisi++;
            DurumDegisti?.Invoke();
            // Taşma'dan sonra şirket korktuğu için portal ücretsiz
            return asama >= OyunAsamasi.Tasma ? 0 : bazPortalUcreti;
        }

        /// <summary>Olaylardan gelen ek tüketim (Wisp'in emişi gibi), saniye cinsinden normal sürüş karşılığı.</summary>
        public void EkTuket(float saniye)
        {
            if (Bozuldu) return;
            Batarya = Mathf.Clamp01(Batarya - saniye / Mathf.Max(MaksBataryaSaniye, 1f));
            if (Batarya <= 0f) { BozulmaSayisi++; DurumDegisti?.Invoke(); }
        }

        public void PilYenile()
        {
            Batarya = 1.0f;
            DurumDegisti?.Invoke();
        }

        public void FotografCek()
        {
            CekilenFotografSayisi++;
            DurumDegisti?.Invoke();
        }

        public int OtomatikSigortaKesintisi(int bazPrim = 35) =>
            Bozuldu ? Mathf.Min(95, bazPrim + Mathf.Max(0, BozulmaSayisi - 1) * 15) : 0;

        public bool SlotaKoy(int indeks, string esyaAdi)
        {
            if (indeks < 0 || indeks >= MaksSlot) return false;
            Slotlar[indeks] = esyaAdi;
            DurumDegisti?.Invoke();
            return true;
        }
    }
}
