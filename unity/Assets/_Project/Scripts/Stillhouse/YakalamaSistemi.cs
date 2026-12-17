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
        /// <summary>Yaratık yarı yolda kilitten kurtulup kovalamaca başlattı.</summary>
        public bool Kurtuldu;
    }

    /// <summary>
    /// 5 yakalama aleti (Cam Fanus, Gramofon, Termos, Ayna, Leyden Şişesi) ve ikincil enerji
    /// zorluklarını yöneten durum makinesi. Robota doğrudan hasar vermez: yanlış alet tutmaz, taşan alet elden fırlar,
    /// hasarı yalnız yaratığın kendi vuruşu verir (TurOyunu).
    /// </summary>
    public sealed class YakalamaSistemi
    {
        readonly YaratikVerisi hedef;
        bool uyanik;
        readonly bool yalitimliKapak;
        readonly int zorlukSeviye;
        readonly float yalitimCarpani;
        readonly float zorlukCarpani;
        readonly System.Random _rng = new System.Random();
        bool _kikimoraFarTetiklendi;
        int _kalanKurtulma;
        float _kurtulmaEsigi;
        float _tabanDolum;
        float _yanlisSure;
        /// <summary>Yanlış alet bu kadar basılı tutulunca elden kayar. Daha önce bırakan bedel ödemez.</summary>
        public const float YanlisAletPayi = 1.2f;
        /// <summary>Kurma mekanizması yükseltmesi: alet daha hızlı dolar (1 = standart).</summary>
        public float AletHizi { get; set; } = 1f;
        public bool YanlisAlet => Durum != YakalamaDurumu.HazirDegil && SeciliAlet != hedef.YakalamaAleti;
        public bool TasmaylaBitti { get; private set; }

        public YakalamaAleti SeciliAlet { get; private set; }
        public YakalamaDurumu Durum { get; private set; } = YakalamaDurumu.HazirDegil;
        /// <summary>Yakalama ilerlemesi 0..1.</summary>
        public float Dolum { get; private set; }
        /// <summary>Isı/aşırı yük tehlike göstergesi 0..1 (1 olursa alet bozulur/patlar/kaçar).</summary>
        public float Tehlike { get; private set; }
        /// <summary>Alet o an aktif olarak yaratığı çekiyor/kaydediyor mu?</summary>
        public bool Doluyor { get; private set; }
        /// <summary>Yaratık en az bir kez kilitten kurtulup zayıfladı mı?</summary>
        public bool Zayifladi => _tabanDolum > 0.05f;
        public string SonMesaj { get; private set; } = "";

        public event Action<YakalamaDurumu, string> DurumDegisti;

        public YakalamaSistemi(YaratikId tur, bool uyanikHal = false, bool yalitimliKapak = false, int zorluk = 1)
        {
            hedef = StillhouseKatalog.Getir(tur);
            uyanik = uyanikHal;
            this.yalitimliKapak = yalitimliKapak;
            zorlukSeviye = Mathf.Clamp(zorluk, 1, 5);
            yalitimCarpani = yalitimliKapak ? 0.65f : 1.0f;
            zorlukCarpani = Mathf.Clamp(0.84f + 0.11f * (zorlukSeviye - 1), 0.80f, 1.32f);
            KurtulmaPlanla();
        }

        void KurtulmaPlanla()
        {
            // Sabit ezber yok: bazen tek seferde tutulur, çoğu zaman %28-%78 arası rastgele bir anda kurtulur,
            // zor/uyanık turlarda bazen 2 kez direnebilir (Yalıtımlı Kapak bunu belirgin azaltır).
            double r = _rng.NextDouble();
            double tekSefer = (uyanik || zorlukSeviye >= 4) ? 0.15 : zorlukSeviye == 3 ? 0.25 : 0.35;
            double ikiKez = (uyanik || zorlukSeviye >= 4) ? 0.30 : zorlukSeviye == 3 ? 0.15 : 0.07;
            if (yalitimliKapak) { tekSefer += 0.15; ikiKez *= 0.30; }

            if (r < tekSefer)
            {
                _kalanKurtulma = 0;
                _kurtulmaEsigi = 2f;
            }
            else if (r > 1.0 - ikiKez)
            {
                _kalanKurtulma = 2;
                _kurtulmaEsigi = 0.24f + (float)_rng.NextDouble() * 0.20f; // %24..%44
            }
            else
            {
                _kalanKurtulma = 1;
                _kurtulmaEsigi = 0.28f + (float)_rng.NextDouble() * 0.50f; // %28..%78 arası öngörülemez
            }
        }

        /// <summary>Taşma anında mevcut ilerlemeyi ve kancayı bozmadan uyanık kurallara geçirir.</summary>
        public void Uyandir()
        {
            uyanik = true;
        }

        public void AletHazirla(YakalamaAleti alet)
        {
            SeciliAlet = alet;
            _yanlisSure = 0f;
            TasmaylaBitti = false;
            // Doğru aletle yaratık daha önce zayıfladıysa kazanılan ilerleme korunur (emeği çöpe atmaz!)
            Dolum = alet == hedef.YakalamaAleti ? _tabanDolum : 0f;
            Tehlike = 0f;
            Doluyor = false;
            _kikimoraFarTetiklendi = Dolum >= 0.44f;
            DurumAyarla(YakalamaDurumu.Hazir, $"{alet} on kancada hazir");
        }

        /// <summary>Saha eğitiminde varlık aletten sıyrılmaz: oyuncu önce doğru anı öğrenir.</summary>
        public void KurtulmaKapat()
        {
            _kalanKurtulma = 0;
            _kurtulmaEsigi = 2f;
        }

        public void Sifirla()
        {
            Dolum = _tabanDolum;
            Tehlike = 0f;
            Doluyor = false;
            _kikimoraFarTetiklendi = Dolum >= 0.44f;
            DurumAyarla(YakalamaDurumu.HazirDegil, "");
        }

        public void BasarisizYap(string mesaj)
        {
            Dolum = _tabanDolum;
            Tehlike = 0f;
            Doluyor = false;
            DurumAyarla(YakalamaDurumu.Basarisiz, mesaj ?? "Yakalama basarisiz");
        }

        public YakalamaEtkiCiktisi Guncelle(YakalamaGirdisi g)
        {
            Doluyor = false;
            var etki = new YakalamaEtkiCiktisi();

            if (Durum == YakalamaDurumu.HazirDegil || Durum == YakalamaDurumu.Yakalandi || Durum == YakalamaDurumu.Basarisiz)
                return etki;

            if (Durum == YakalamaDurumu.Hazir)
            {
                if (!g.KullanBasili) return etki;

                // Yakında yakalanacak görünür bir varlık yoksa boş odaya basıldığında haksız hasar verme (1.6-2.0 m derinlik bandına uyumlu)
                if (g.YaratikMesafesi > 1.95f)
                {
                    SonMesaj = "Yakinda varlik yok";
                    return etki;
                }

                DurumAyarla(YakalamaDurumu.Aktif, "Yakalama basladi");
            }

            // Yanlış alet hiç dolmaz: kısa süre boşa çeker, oyuncu fark edip bırakabilir. Israr ederse elden kayar
            if (SeciliAlet != hedef.YakalamaAleti)
            {
                if (!g.KullanBasili) { _yanlisSure = 0f; DurumAyarla(YakalamaDurumu.Hazir, "Birakildi"); return etki; }
                _yanlisSure += g.DeltaZaman;
                if (_yanlisSure >= YanlisAletPayi) DurumAyarla(YakalamaDurumu.Basarisiz, "Yanlis yakalama aleti");
                return etki;
            }

            float hizCarpani = (uyanik ? 1.18f : 1.0f) * zorlukCarpani;
            float dt = g.DeltaZaman;

            // 1. Alete özel dolum ve mesafe koşulları
            bool doluyor = AletKosuluUygunMu(g, out float dolumHizi);
            Doluyor = doluyor && g.KullanBasili;
            if (Doluyor)
                Dolum = Mathf.Clamp01(Dolum + dolumHizi * AletHizi * dt);
            else
                Dolum = Mathf.Clamp(Dolum - 0.12f * dt, _tabanDolum, 1f);

            // 1b. Yaratığın direnip kilitten kurtulması: rastgele bir anda fırlayıp kovalamaca başlatır, ilerleme tabanda korunur!
            if (Doluyor && _kalanKurtulma > 0 && Dolum >= _kurtulmaEsigi)
            {
                _kalanKurtulma--;
                _tabanDolum = Mathf.Clamp(Dolum - 0.08f, 0.18f, 0.72f);
                if (_kalanKurtulma > 0) _kurtulmaEsigi = 0.62f + (float)_rng.NextDouble() * 0.17f;
                Dolum = _tabanDolum;
                Tehlike = 0f;
                Doluyor = false;
                etki.Kurtuldu = true;
                DurumAyarla(YakalamaDurumu.Basarisiz, "Kilitten kurtuldu");
                return etki;
            }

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
                TasmaylaBitti = true;
                DurumAyarla(YakalamaDurumu.Basarisiz, "Sure doldu, yaratik kacti");
            }

            return etki;
        }

        bool AletKosuluUygunMu(YakalamaGirdisi g, out float hiz)
        {
            hiz = 0.22f;
            switch (SeciliAlet)
            {
                case YakalamaAleti.CamFanus:
                    // Yaklaşmak gerekir (< 1.25 m; 1.6-2.0 m AR derinlik bandı içinde net ve gergin)
                    hiz = 0.34f;
                    return g.YaratikMesafesi <= 1.25f;

                case YakalamaAleti.Gramofon:
                    // Kayıtta robot kıpırdamaz; Kikimora far açıkken susar
                    if (g.RobotHareketEdiyor) return false;
                    if (hedef.Id == YaratikId.Kikimora && g.FarAcik) return false;
                    hiz = 0.235f;
                    return g.YaratikMesafesi <= 1.85f;

                case YakalamaAleti.Termos:
                    // Ifrit far yakılınca daha hızlı dolar; Karakoncolos'ta yüksek gerilim
                    hiz = (hedef.Id == YaratikId.Ifrit && g.FarAcik) ? 0.32f : 0.235f;
                    return g.YaratikMesafesi <= 1.65f;

                case YakalamaAleti.Ayna:
                    // Lampad'ın kendi meşalesi yeter, Changeling için far açık olmalı
                    if (hedef.Id == YaratikId.Changeling && !g.FarAcik) return false;
                    hiz = 0.26f;
                    return g.YaratikMesafesi <= 1.75f;

                case YakalamaAleti.LeydenSisesi:
                    // Wisp'te far kapalı olmalı, Gremlin'de hızlı dolar (hareket ederken daha hızlı)
                    if (hedef.Id == YaratikId.Wisp && g.FarAcik) return false;
                    if (hedef.Id == YaratikId.Gremlin && !g.RobotHareketEdiyor) return false;
                    hiz = hedef.Id == YaratikId.Gremlin ? 0.34f : 0.25f;
                    return g.YaratikMesafesi <= 1.75f;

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
