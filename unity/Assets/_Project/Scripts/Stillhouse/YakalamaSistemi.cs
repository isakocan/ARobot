using System;
using UnityEngine;

namespace ARaki.Stillhouse
{
    public struct YakalamaGirdisi
    {
        public float DeltaZaman;
        public float YaratikMesafesi;
        public bool RobotHareketEdiyor;
        public bool FarAcik;
        public bool TelsizAcik;
        public bool KullanBasili;
        public bool KapatTetiklendi;
    }

    public struct YakalamaEtkiCiktisi
    {
        /// <summary>Madde ikincil enerjisi: pozitif = robotu iter, negatif = kendine çeker.</summary>
        public float ItmeCekmeKuvveti;
        /// <summary>Elektrik ikincil enerjisi: kamera parazit/kararma şiddeti (0..1).</summary>
        public float KameraParazit;
        /// <summary>Elektrik ikincil enerjisi: direksiyon gecikmesi (sn).</summary>
        public float KontrolGecikmesi;
        /// <summary>Kikimora kayıtta farı kendi kendine yakar.</summary>
        public bool FariZorlaAc;
    }

    /// <summary>
    /// 5 yakalama aleti (Cam Fanus, Gramofon, Termos, Ayna, Leyden Şişesi) ve ikincil enerji
    /// zorluklarını yöneten durum makinesi. Yanlış alet seçilirse çalışmaz ve robot hasar alır.
    /// </summary>
    public sealed class YakalamaSistemi
    {
        readonly YaratikVerisi hedef;
        readonly bool uyanik;
        readonly float yalitimCarpani;

        public YakalamaAleti SeciliAlet { get; private set; }
        public YakalamaDurumu Durum { get; private set; } = YakalamaDurumu.HazirDegil;
        /// <summary>Yakalama ilerlemesi 0..1.</summary>
        public float Dolum { get; private set; }
        /// <summary>Isı/aşırı yük tehlike göstergesi 0..1 (1 olursa alet bozulur/patlar/kaçar).</summary>
        public float Tehlike { get; private set; }
        public string SonMesaj { get; private set; } = "";

        public event Action<YakalamaDurumu, string> DurumDegisti;

        public YakalamaSistemi(YaratikId tur, bool uyanikHal = false, bool yalitimliKapak = false)
        {
            hedef = StillhouseKatalog.Getir(tur);
            uyanik = uyanikHal;
            yalitimCarpani = yalitimliKapak ? 0.72f : 1.0f;
        }

        public void AletHazirla(YakalamaAleti alet)
        {
            SeciliAlet = alet;
            Dolum = 0f;
            Tehlike = 0f;
            DurumAyarla(YakalamaDurumu.Hazir, $"{alet} on kancada hazir");
        }

        public YakalamaEtkiCiktisi Guncelle(YakalamaGirdisi g, out bool robotHasarAldi)
        {
            robotHasarAldi = false;
            var etki = new YakalamaEtkiCiktisi();

            if (Durum == YakalamaDurumu.HazirDegil || Durum == YakalamaDurumu.Yakalandi || Durum == YakalamaDurumu.Basarisiz)
                return etki;

            if (Durum == YakalamaDurumu.Hazir)
            {
                if (!g.KullanBasili) return etki;

                // Baskın enerji yanlışsa alet çalışmaz ve robot hasar alır
                if (SeciliAlet != hedef.YakalamaAleti)
                {
                    robotHasarAldi = true;
                    DurumAyarla(YakalamaDurumu.Basarisiz, "Yanlis yakalama aleti");
                    return etki;
                }

                DurumAyarla(YakalamaDurumu.Aktif, "Yakalama basladi");
            }

            float hizCarpani = uyanik ? 1.25f : 1.0f;
            float dt = g.DeltaZaman;

            // 1. Alete özel dolum ve mesafe koşulları
            bool doluyor = AletKosuluUygunMu(g, out float dolumHizi);
            if (doluyor && g.KullanBasili)
                Dolum = Mathf.Clamp01(Dolum + dolumHizi * dt);
            else
                Dolum = Mathf.Clamp01(Dolum - 0.14f * dt);

            // 2. İkincil enerji etkileri (docs/oyun-wiki.md bölüm 8)
            if (hedef.IkincilEnerjiVarMi(Enerji.Madde))
            {
                float yon = hedef.Id == YaratikId.Karakoncolos ? -1f : 1f; // Karakoncolos çeker, diğerleri iter
                etki.ItmeCekmeKuvveti = yon * (uyanik ? 1.35f : 0.85f);
            }

            if (hedef.IkincilEnerjiVarMi(Enerji.Isi))
            {
                // Alet ısınır (Ayna, Fanus buğu) ya da donar (Gramofon iğnesi, Leyden ağzı)
                Tehlike = Mathf.Clamp01(Tehlike + 0.14f * hizCarpani * yalitimCarpani * dt);
            }

            if (hedef.IkincilEnerjiVarMi(Enerji.Elektrik))
            {
                etki.KameraParazit = hedef.Id == YaratikId.Dullahan ? 0.95f : 0.55f;
                etki.KontrolGecikmesi = hedef.Id == YaratikId.Changeling ? 0.35f : 0.12f;
                if (hedef.Id == YaratikId.Kikimora && !g.FarAcik && Dolum > 0.45f && Dolum < 0.52f)
                    etki.FariZorlaAc = true;
            }

            // Leyden Şişesi dolduktan sonra fazla tutulursa patlar
            if (SeciliAlet == YakalamaAleti.LeydenSisesi && Dolum >= 0.92f && g.KullanBasili)
                Tehlike = Mathf.Clamp01(Tehlike + 0.45f * yalitimCarpani * dt);

            // Termos dolunca kapak zamanında kapanmazsa kaçar
            if (SeciliAlet == YakalamaAleti.Termos && Dolum >= 0.90f && !g.KapatTetiklendi)
                Tehlike = Mathf.Clamp01(Tehlike + 0.35f * yalitimCarpani * dt);

            if (Dolum >= 0.88f && Durum == YakalamaDurumu.Aktif)
                DurumAyarla(YakalamaDurumu.KapatmaPenceresi, "Simdi kapat!");

            if (Durum == YakalamaDurumu.KapatmaPenceresi && (g.KapatTetiklendi || !g.KullanBasili))
            {
                DurumAyarla(YakalamaDurumu.Yakalandi, $"{hedef.Ad} yakalandi");
                return etki;
            }

            if (Tehlike >= 1.0f)
            {
                robotHasarAldi = SeciliAlet == YakalamaAleti.LeydenSisesi || SeciliAlet == YakalamaAleti.Termos;
                DurumAyarla(YakalamaDurumu.Basarisiz, "Sure doldu, yaratik kacti");
            }

            return etki;
        }

        bool AletKosuluUygunMu(YakalamaGirdisi g, out float hiz)
        {
            hiz = 0.26f;
            switch (SeciliAlet)
            {
                case YakalamaAleti.CamFanus:
                    // Çok yaklaşmak gerekir (< 1.1 m)
                    hiz = 0.42f;
                    return g.YaratikMesafesi <= 1.1f;

                case YakalamaAleti.Gramofon:
                    // Kayıtta robot kıpırdamaz; Kikimora far açıkken susar
                    if (g.RobotHareketEdiyor) return false;
                    if (hedef.Id == YaratikId.Kikimora && g.FarAcik) return false;
                    hiz = 0.24f;
                    return g.YaratikMesafesi <= 2.4f;

                case YakalamaAleti.Termos:
                    // Ifrit far yakılınca daha hızlı dolar; Karakoncolos'ta yüksek gerilim
                    hiz = (hedef.Id == YaratikId.Ifrit && g.FarAcik) ? 0.38f : 0.25f;
                    return g.YaratikMesafesi <= 2.0f;

                case YakalamaAleti.Ayna:
                    // Lampad'ın kendi meşalesi yeter, Changeling için far açık olmalı
                    if (hedef.Id == YaratikId.Changeling && !g.FarAcik) return false;
                    hiz = 0.30f;
                    return g.YaratikMesafesi <= 2.2f;

                case YakalamaAleti.LeydenSisesi:
                    // Wisp'te far kapalı olmalı, Gremlin'de çok hızlı dolar
                    if (hedef.Id == YaratikId.Wisp && g.FarAcik) return false;
                    if (hedef.Id == YaratikId.Gremlin && !g.RobotHareketEdiyor) return false;
                    hiz = hedef.Id == YaratikId.Gremlin ? 0.48f : 0.28f;
                    return g.YaratikMesafesi <= 2.2f;

                default:
                    return false;
            }
        }

        void DurumAyarla(YakalamaDurumu yeni, string mesaj)
        {
            Durum = yeni;
            SonMesaj = mesaj;
            DurumDegisti?.Invoke(yeni, mesaj);
        }
    }
}
