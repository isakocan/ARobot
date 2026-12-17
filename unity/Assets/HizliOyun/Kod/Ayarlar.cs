using UnityEngine;

namespace HizliOyun
{
    /// <summary>Bütün oyun sayıları burada. Başka dosyada çıplak sayı yazılmaz.</summary>
    public static class Ayarlar
    {
        public const string UygulamaAdi = "Mini Pist";

        // Görünüm (Oyuncak pist)
        public static readonly Color Yol = Renk(0x2B50D8), KenarTasi = Renk(0xFF5A36), AnaDugme = Renk(0xFF4B3E),
            Nitro = Renk(0x29C7FF), Altin = Renk(0xFFC21A), Kontur = Renk(0x1A1D2B);
        public const float ArabaOlcek = 0.088f, YaratikBoyu = 0.22f;

        // Pist çıkarma (tools/hizli_oyun/pist_dene.py ile aynı)
        public const float PistAdim = 0.05f, PistSapma = 0.10f, PistRmin = 0.45f, PistKapanma = 0.45f, PistEnKisa = 5f, PistEnUzun = 25f, PistSonGauss = 3f;
        public const float PistKolArasi = 0.60f, PistKolYolu = 1.5f;   // yol boyunca 1,5 m'den uzak iki kol en az 60 cm ayrı olmalı
        public const int PistYumusatma = 600;
        public const float TurKatsayi = 1.15f;

        // Sürüş yardımı
        public const float HizNormal = 0.33f, HizNitro = 0.44f, AltinHiz = 0.08f, HizYavas = 0.22f, HizEnAz = 0.14f, TekerEnCok = 0.44f;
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

        // Pist görünümü
        public const float PistYarim = 0.29f, TasEn = 0.045f, TasBoy = 0.022f, OkBoy = 0.125f, OkYaricap = 0.70f, OkAralik = 0.19f, KemerBoy = 0.36f;
        public const int TasAdim = 2;        // 10 cm'de bir renk değişir, sık şerit hızlı görünür
        public const float SolmaBas = 2.6f, SolmaSon = 4.0f;
        public static readonly Color OrtaCizgi = Color.white;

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
        public const float BitisHiz = 0.22f, ZayifPozYasi = 0.7f, ZayifPozHiz = 0.16f, OnKapaliSure = 1f;

        // Rakipler
        public const float RakipIleri = 0.34f, RakipYan = 0.17f, VerimIlk = 0.87f, VerimEnAz = 0.5f, VerimEnCok = 1.05f, VerimSure = 5f;
        public const float DengeUzak = 1.2f, DengeGecis = 0.6f, DengeGuc = 0.06f, DengeSonYol = 5f;
        public const float TurboKisilik = 1.16f, FistikKisilik = 1.07f;

        // Yarış görünümü
        public const float NitroGorus = 92f, GorusSure = 0.25f, Yatma = 14f, YatmaSure = 0.10f, OnTeker = 30f, BurunAci = 4f, SurucuBoy = 0.075f, TaklaZipla = 0.06f;
        public const float KoniBoy = 0.095f, EtiketYukseklik = 0.19f, RakipSolmaUzak = 0.30f, RakipSolmaYakin = 0.14f;
        public static readonly Color HapRengi = new Color(0f, 0f, 0f, 0.56f), RakipRengi = Renk(0x36C24B), HayaletRengi = Renk(0x5D6FE0), Yildiz = Renk(0xFFF1D6), Kivilcim = Renk(0xFF9A2E);

        // Ekran
        public const float EkranEn = 1600f, EkranBoy = 720f;

        public static Color Renk(int rgb) => new Color32((byte)(rgb >> 16), (byte)(rgb >> 8), (byte)rgb, 255);
    }
}
