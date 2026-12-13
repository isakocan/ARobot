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
        readonly float zorlukCarpani;
        bool _kikimoraFarTetiklendi;

        public YakalamaAleti SeciliAlet { get; private set; }
        public YakalamaDurumu Durum { get; private set; } = YakalamaDurumu.HazirDegil;
        /// <summary>Yakalama ilerlemesi 0..1.</summary>
        public float Dolum { get; private set; }
        /// <summary>Isı/aşırı yük tehlike göstergesi 0..1 (1 olursa alet bozulur/patlar/kaçar).</summary>
        public float Tehlike { get; private set; }
        /// <summary>Alet o an aktif olarak yaratığı çekiyor/kaydediyor mu?</summary>
        public bool Doluyor { get; private set; }
        public string SonMesaj { get; private set; } = "";

        public event Action<YakalamaDurumu, string> DurumDegisti;

        public YakalamaSistemi(YaratikId tur, bool uyanikHal = false, bool yalitimliKapak = false, int zorluk = 1)
        {
            hedef = StillhouseKatalog.Getir(tur);
            uyanik = uyanikHal;
            yalitimCarpani = yalitimliKapak ? 0.65f : 1.0f;
            zorlukCarpani = Mathf.Clamp(0.84f + 0.11f * (Mathf.Clamp(zorluk, 1, 5) - 1), 0.80f, 1.32f);
        }

        public void AletHazirla(YakalamaAleti alet)
        {
            SeciliAlet = alet;
            Dolum = 0f;
            Tehlike = 0f;
            Doluyor = false;
            _kikimoraFarTetiklendi = false;
            DurumAyarla(YakalamaDurumu.Hazir, $"{alet} on kancada hazir");
        }

        public void Sifirla()
        {
            Dolum = 0f;
            Tehlike = 0f;
            Doluyor = false;
            _kikimoraFarTetiklendi = false;
            DurumAyarla(YakalamaDurumu.HazirDegil, "");
        }

        public void BasarisizYap(string mesaj)
        {
            Dolum = 0f;
            Tehlike = 0f;
            Doluyor = false;
            DurumAyarla(YakalamaDurumu.Basarisiz, mesaj ?? "Yakalama basarisiz");
        }

        public YakalamaEtkiCiktisi Guncelle(YakalamaGirdisi g, out bool robotHasarAldi)
        {
            robotHasarAldi = false;
            Doluyor = false;
            var etki = new YakalamaEtkiCiktisi();

            if (Durum == YakalamaDurumu.HazirDegil || Durum == YakalamaDurumu.Yakalandi || Durum == YakalamaDurumu.Basarisiz)
                return etki;

            if (Durum == YakalamaDurumu.Hazir)
            {
                if (!g.KullanBasili) return etki;

                // Yakında yakalanacak görünür bir varlık yoksa boş odaya basıldığında haksız hasar verme
                if (g.YaratikMesafesi > 3.2f)
                {
                    SonMesaj = "Yakinda varlik yok";
                    return etki;
                }

                // Baskın enerji yanlışsa alet çalışmaz ve robot hasar alır
                if (SeciliAlet != hedef.YakalamaAleti)
                {
                    robotHasarAldi = true;
                    DurumAyarla(YakalamaDurumu.Basarisiz, "Yanlis yakalama aleti");
                    return etki;
                }

                DurumAyarla(YakalamaDurumu.Aktif, "Yakalama basladi");
            }

            float hizCarpani = (uyanik ? 1.18f : 1.0f) * zorlukCarpani;
            float dt = g.DeltaZaman;

            // 1. Alete özel dolum ve mesafe koşulları
            bool doluyor = AletKosuluUygunMu(g, out float dolumHizi);
            Doluyor = doluyor && g.KullanBasili;
            if (Doluyor)
                Dolum = Mathf.Clamp01(Dolum + dolumHizi * dt);
            else
                Dolum = Mathf.Clamp01(Dolum - 0.12f * dt);

            // 2. İkincil enerji etkileri (docs/oyun-wiki.md bölüm 8)
            if (hedef.IkincilEnerjiVarMi(Enerji.Madde) && Doluyor)
            {
                float yon = hedef.Id == YaratikId.Karakoncolos ? -1f : 1f; // Karakoncolos çeker, diğerleri iter
                etki.ItmeCekmeKuvveti = yon * (uyanik ? 1.25f : 0.90f) * Mathf.Clamp(zorlukCarpani, 0.85f, 1.25f);
            }

            if (hedef.IkincilEnerjiVarMi(Enerji.Isi))
            {
                // Alet ısınır (Ayna, Fanus buğu) ya da donar (Gramofon iğnesi, Leyden ağzı)
                Tehlike = Mathf.Clamp01(Tehlike + 0.12f * hizCarpani * yalitimCarpani * dt);
            }

            if (hedef.IkincilEnerjiVarMi(Enerji.Elektrik))
            {
                etki.KameraParazit = hedef.Id == YaratikId.Dullahan ? 0.92f : 0.50f;
                etki.KontrolGecikmesi = hedef.Id == YaratikId.Changeling ? 0.28f : 0.10f;
                if (hedef.Id == YaratikId.Kikimora && !_kikimoraFarTetiklendi && !g.FarAcik && Dolum > 0.44f && Dolum < 0.54f)
                {
                    _kikimoraFarTetiklendi = true;
                    etki.FariZorlaAc = true;
                }
            }

            // Leyden Şişesi dolduktan sonra fazla tutulursa patlar (15 fps / 200-400 ms gecikmeye adil pencere)
            if (SeciliAlet == YakalamaAleti.LeydenSisesi && Dolum >= 0.90f && g.KullanBasili)
                Tehlike = Mathf.Clamp01(Tehlike + 0.36f * zorlukCarpani * yalitimCarpani * dt);

            // Termos dolunca kapak zamanında kapanmazsa kaçar
            if (SeciliAlet == YakalamaAleti.Termos && Dolum >= 0.88f && !g.KapatTetiklendi)
                Tehlike = Mathf.Clamp01(Tehlike + 0.28f * zorlukCarpani * yalitimCarpani * dt);

            if (Dolum >= 0.84f && Durum == YakalamaDurumu.Aktif)
                DurumAyarla(YakalamaDurumu.KapatmaPenceresi, "Simdi kapat!");

            // Termos ve Leyden zamanında bırakma ister; Fanus/Gramofon/Ayna %100 dolunca da doğrudan kapanır
            bool zamanlamaAleti = SeciliAlet == YakalamaAleti.Termos || SeciliAlet == YakalamaAleti.LeydenSisesi;
            if (Durum == YakalamaDurumu.KapatmaPenceresi && (g.KapatTetiklendi || !g.KullanBasili || (!zamanlamaAleti && Dolum >= 0.995f)))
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
            hiz = 0.28f;
            switch (SeciliAlet)
            {
                case YakalamaAleti.CamFanus:
                    // Yaklaşmak gerekir (< 1.65 m; aktif çekimde yaratık kilitlenir, ucuz darbe vuramaz)
                    hiz = 0.44f;
                    return g.YaratikMesafesi <= 1.65f;

                case YakalamaAleti.Gramofon:
                    // Kayıtta robot kıpırdamaz; Kikimora far açıkken susar
                    if (g.RobotHareketEdiyor) return false;
                    if (hedef.Id == YaratikId.Kikimora && g.FarAcik) return false;
                    hiz = 0.30f;
                    return g.YaratikMesafesi <= 2.80f;

                case YakalamaAleti.Termos:
                    // Ifrit far yakılınca daha hızlı dolar; Karakoncolos'ta yüksek gerilim
                    hiz = (hedef.Id == YaratikId.Ifrit && g.FarAcik) ? 0.42f : 0.30f;
                    return g.YaratikMesafesi <= 2.50f;

                case YakalamaAleti.Ayna:
                    // Lampad'ın kendi meşalesi yeter, Changeling için far açık olmalı
                    if (hedef.Id == YaratikId.Changeling && !g.FarAcik) return false;
                    hiz = 0.34f;
                    return g.YaratikMesafesi <= 2.65f;

                case YakalamaAleti.LeydenSisesi:
                    // Wisp'te far kapalı olmalı, Gremlin'de hızlı dolar (hareket ederken daha hızlı)
                    if (hedef.Id == YaratikId.Wisp && g.FarAcik) return false;
                    if (hedef.Id == YaratikId.Gremlin && !g.RobotHareketEdiyor) return false;
                    hiz = hedef.Id == YaratikId.Gremlin ? 0.44f : 0.32f;
                    return g.YaratikMesafesi <= 2.65f;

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
