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

        // Ekran
        public const float EkranEn = 1600f, EkranBoy = 720f;

        public static Color Renk(int rgb) => new Color32((byte)(rgb >> 16), (byte)(rgb >> 8), (byte)rgb, 255);
    }
}
