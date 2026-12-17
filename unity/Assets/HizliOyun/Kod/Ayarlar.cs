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
        public const float HizNormal = 0.33f, HizNitro = 0.42f, HizYavas = 0.22f, HizEnAz = 0.14f, TekerEnCok = 0.44f;
        public const float IleriTaban = 0.22f, IleriHiz = 0.35f, VirajBakis = 0.50f, VirajYaricap = 0.50f;
        public const float YerindeAci = 55f, YerindeDonus = 1.1f, DonusEnCok = 1.3f, DonusEnAzHiz = 0.16f;
        public const float SeritPayi = 0.45f, SeritEnCok = 0.08f;
        public const float DonusK = 3.5f, DonusE = 0.22f;
        public const float KayipYan = 0.50f, KayipSure = 1f;

        // Oyuncunun arabası ve kamera
        public const float ArabaIleri = 0.44f, ArabaYan = 0.17f, ArabaYumusatma = 0.12f, CubukAci = 12f;
        public const float KameraGorus = 88f;
        public const float BakisCubuk = 10f, BakisViraj = 0.35f, BakisIleri = 1f, BakisEnCok = 14f, BakisYumusatma = 0.18f, ArabaKadraj = 24f;   // araba görüntü ortasından en çok bu kadar derece uzakta

        // Pist görünümü
        public const float PistYarim = 0.29f, TasEn = 0.045f, TasBoy = 0.022f, OkBoy = 0.125f, OkYaricap = 0.70f, OkAralik = 0.19f, KemerBoy = 0.36f;
        public const int TasAdim = 4;        // 20 cm'de bir renk değişir
        public const float SolmaBas = 2.6f, SolmaSon = 4.0f;
        public static readonly Color OrtaCizgi = Color.white;

        // Ekran
        public const float EkranEn = 1600f, EkranBoy = 720f;

        public static Color Renk(int rgb) => new Color32((byte)(rgb >> 16), (byte)(rgb >> 8), (byte)rgb, 255);
    }
}
