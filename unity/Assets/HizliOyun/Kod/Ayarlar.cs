using UnityEngine;

namespace HizliOyun
{
    /// <summary>Bütün oyun sayıları burada. Başka dosyada çıplak sayı yazılmaz.</summary>
    public static class Ayarlar
    {
        public const string UygulamaAdi = "Mini Pist";

        // Görünüm (Oyuncak pist)
        public static Color Yol, KenarTasi, KenarTasi2, OrtaCizgi, AnaDugme, Nitro, HayaletRengi;      // temaya göre, aşağıda
        public static readonly Color Altin = Renk(0xFFC21A), Kontur = Renk(0x1A1D2B);
        public const float ArabaOlcek = 0.088f, YaratikBoyu = 0.22f;

        // Pist çıkarma (tools/hizli_oyun/pist_dene.py ile aynı)
        public const float PistAdim = 0.05f, PistSapma = 0.10f, PistRmin = 0.45f, PistKapanma = 0.45f, PistEnKisa = 5f, PistEnUzun = 25f, PistSonGauss = 3f;
        public const float PistKolArasi = 0.60f, PistKolYolu = 1.5f;   // yol boyunca 1,5 m'den uzak iki kol en az 60 cm ayrı olmalı
        public const int PistYumusatma = 600;
        public const float TurKatsayi = 1.15f;

        // Sürüş yardımı
        public const float HizNormal = 0.44f, HizNitro = 0.44f, AltinHiz = 0.08f, HizYavas = 0.22f, HizEnAz = 0.14f, TekerEnCok = 0.44f;
        public const float IleriTaban = 0.22f, IleriHiz = 0.35f, VirajBakis = 0.50f, VirajYaricap = 0.50f;
        public const float YerindeAci = 55f, YerindeDonus = 1.1f, DonusEnCok = 1.3f, DonusEnAzHiz = 0.16f;
        public const float SeritHiz = 0.22f, SeritEnCok = 0.17f, SeritOnde = 0.15f;   // çubuk robotun şeridini saniyede 22 cm kaydırır
        public const float DonusK = 3.5f, DonusE = 0.25f;   // yedi gerçek kayıttan ölçüldü
        public const float KayipYan = 0.50f, KayipSure = 1f;

        // Oyuncunun arabası ve kamera
        public const float ArabaIleri = 0.36f;   // küçük arabanın yerde göründüğü uzaklık, altın ve çizgi buna göre
        public const float GovdeOlcek = 0.045f;
        public static readonly Vector3 GovdeYer = new Vector3(0f, -0.12f, 0.24f);
        public const float KameraGorus = 88f;
        public const float GozKonum = 0.12f, GozBakis = 0.30f, GozIleri = 0.60f, GozYan = 0.7f, GozAyrilma = 35f;   // Goz.cs, 35 büyütülmez: fren burnu da görmeli
        public const float GovdeDonusPay = 0.6f, GovdeDonusEnCok = 18f;

        // Keşif turu
        public const float KapiUzak = 0.60f, KesifHiz = 0.44f, KesifDarHiz = 0.12f, KesifDonus = 1.0f;
        public const float KayitAralik = 1f / 15f;      // hayalet kaydı

        // Pist görünümü
        public const float PistYarim = 0.29f, TasEn = 0.045f, TasBoy = 0.022f, OkBoy = 0.125f, OkYaricap = 0.70f, OkAralik = 0.19f, KemerBoy = 0.36f;
        public const int TasAdim = 2;        // 10 cm'de bir renk değişir, sık şerit hızlı görünür
        public const float SolmaBas = 2.6f, SolmaSon = 4.0f;

        // Hız hissi: yolda oyuncuya akan ışık ve kenar bayrakları
        public const float AkisHiz = 0.5f, AkisNitro = 1.6f, AkisParlak = 0.10f, AkisNitroParlak = 0.28f;
        public const float BayrakAralik = 0.60f, BayrakYan = 0.36f, BayrakBoy = 0.11f, BayrakKolArasi = 0.34f;

        public const int KuralSurumu = 1;   // hız, altın, engel ya da nitro sayısı değişince artır: eski hayaletler gösterilmez
        // Yarış kuralları (docs/hizli-oyun/1-tasarim.md)
        public const float YarisHedef = 100f, YarisUst = 150f, GeriSayim = 3f, RoketPencere = 0.6f, RoketSure = 1f;
        public const int TurEnAz = 2, TurEnCok = 6;
        public const float SeritYan = 0.15f;                         // sol, orta, sağ şerit
        public const int AltinDizi = 7;
        public const float AltinAralik = 0.16f, AltinDiziAralik = 2.4f, AltinYari = 0.09f, AltinYana = 0.08f, AltinYukseklik = 0.055f, AltinYaricap = 0.027f;
        public const float EngelAralik = 2.4f, EngelBoyuna = 0.09f, EngelYana = 0.09f, EngelBasBosluk = 0.9f, EngelSure = 1.8f, EngelBagisik = 1.5f;
        public const int EngelAltin = 3, AltinDolu = 5;   // 5 altında en hızlı, çarpınca sıfırlanır
        public const float NitroAltin = 0.12f, NitroEnAz = 0.25f, NitroTuketim = 0.30f, SeritNitro = 0.9f, SeritBoy = 0.34f, SeritEn = 0.17f;
        public const float KivilcimYaricap = 0.70f, KivilcimCubuk = 0.5f, KivilcimDolma = 0.8f, KivilcimNitro = 0.8f, KivilcimAra = 0.25f;
        public const float CarpisBoyuna = 0.17f, CarpisYana = 0.13f, CarpisItme = 0.05f, CarpisAra = 1f;
        /// <summary>Bu kadar saniye hiç işaret görülmezse pist gizlenir ve uyarı çıkar, sürüş sürer.</summary>
        public const float PistGizle = 8f;
        public const float BitisHiz = 0.22f, ZayifPozYasi = 8f, ZayifPozHiz = 0.16f, OnKapaliSure = 1f;

        // Rakipler
        public const float RakipIleri = 0.34f, RakipYan = 0.17f, VerimIlk = 0.87f, VerimEnAz = 0.5f, VerimEnCok = 1.05f, VerimSure = 5f;
        public const float DengeUzak = 1.2f, DengeGecis = 0.6f, DengeGuc = 0.06f, DengeSonYol = 5f;
        public const float TurboKisilik = 1.16f, FistikKisilik = 1.07f;

        // Yarış görünümü
        public const float NitroGorus = 92f, GorusSure = 0.25f, Yatma = 14f, YatmaSure = 0.10f, OnTeker = 30f, BurunAci = 4f, SurucuBoy = 0.075f, TaklaZipla = 0.06f;
        public const float KoniBoy = 0.095f, EtiketYukseklik = 0.15f, RakipSolmaUzak = 0.44f, RakipSolmaYakin = 0.33f, HayaletGuc = 0.6f;   // oyuncunun hizasından geride kalan araba görünmez, ekranı kapatmaz
        public static readonly Color HapRengi = new Color(0f, 0f, 0f, 0.56f), RakipRengi = Renk(0x36C24B), Yildiz = Renk(0xFFF1D6), Kivilcim = Renk(0xFF9A2E);

        // Yakala
        public const float YakalaSure = 90f, CilginSure = 15f, HalkaSure = 1.1f, HalkaYaricap = 0.15f, AtisAra = 0.45f, AvOmur = 12f, EjderOmur = 8f, UcanYan = 0.70f, YuruyenYan = 0.24f, AvBakis = 25f;

        // Görünürlük ve ses
        public const float GorunurYakin = 0.6f, GorunurSure = 0.25f, MotorSes = 0.22f, MuzikSes = 0.35f, MuzikKisik = 0.15f;
        public const float Sicrama = 0.40f;       // konum bundan çok atlarsa ekran kararıp yeni yerde açılır

        // Ekran
        public const float GecisSure = 0.25f, SonucBekle = 25f, AnaBekle = 40f, IsaretFark = 0.15f;
        public const int AdHarf = 10, AltinPara = 10;
        public static readonly int[] SiraOdul = { 100, 60, 30, 0, 0 };
        public static readonly Color Panel = new Color(0.043f, 0.071f, 0.141f, 0.96f), KoyuDugme = Renk(0x2A3654), KartMavi = Renk(0x2B50D8), KartYesil = Renk(0x1E9E5A);
        public const float EkranEn = 1600f, EkranBoy = 720f;

        static readonly int Arka = Shader.PropertyToID("_HizliArka"), Ton = Shader.PropertyToID("_HizliTon");
        public static bool Gece { get; private set; }
        static float _doygun, _parlak;

        static Ayarlar() => Renkler(false);

        static void Renkler(bool gece)
        {
            Gece = gece;
            Yol = Renk(gece ? 0x0A0F24 : 0x2B50D8); KenarTasi = Renk(gece ? 0x25F0E0 : 0xFF5A36); KenarTasi2 = gece ? KenarTasi : Color.white;
            OrtaCizgi = gece ? Renk(0xFF2FA8) : Color.white; AnaDugme = Renk(gece ? 0xFF2FA8 : 0xFF4B3E); Nitro = Renk(gece ? 0x25F0E0 : 0x29C7FF); HayaletRengi = Renk(gece ? 0xAAB8FF : 0x5D6FE0);
            _doygun = gece ? 0.15f : 0.35f; _parlak = gece ? 0.34f : 0.62f;
        }

        /// <summary>Oyuncak ya da gece. Pist ve ekran bundan sonra yeniden kurulur.</summary>
        public static void TemaSec(bool gece) { Renkler(gece); ArkaAyarla(false); }

        /// <summary>Kamera görüntüsünün solukluğu. Yaratık yakalarken biraz daha canlıdır.</summary>
        public static void ArkaAyarla(bool yakala)
        {
            Shader.SetGlobalVector(Arka, new Vector4(yakala ? Mathf.Min(0.55f, _doygun * 1.6f) : _doygun, yakala ? Mathf.Min(0.85f, _parlak * 1.37f) : _parlak, 0.35f));
            Shader.SetGlobalColor(Ton, Gece ? new Color(0.80f, 0.90f, 1.15f) : new Color(0.96f, 0.98f, 1.06f));
        }

        public static Color Renk(int rgb) => new Color32((byte)(rgb >> 16), (byte)(rgb >> 8), (byte)rgb, 255);
    }
}
