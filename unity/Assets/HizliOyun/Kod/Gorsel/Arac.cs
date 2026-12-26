using UnityEngine;

namespace HizliOyun
{
    /// <summary>Garajdaki arabalar: hangi gövde, hangi boya, sürücü nerede oturur. Takili.araba bu listenin sırasıdır, sona eklenir (eski kayıtlar bozulmasın).</summary>
    public static class Arac
    {
        // gövde: 0 kırmızı kamyonet, 1 yeşil (tavanında tahta), 2 mor (kapalı kasa), 3 sarı (kabinin arkasında lamba direği), 4 motosiklet
        static readonly (int govde, string boya)[] Liste = { (0, ""), (1, ""), (2, ""), (3, ""), (4, ""), (3, "pembe"), (0, "buz"), (2, "gece"), (4, "gecemotoru"), (3, "altin") };

        // Sürücünün ayaklarının yeri, modelin kendi ölçüsünde. Yeşilde tahtaların üstünde, morda tavanda, kamyonetlerde kasada, yüzü kabinin üstünden görünecek yükseklikte durur (kullanıcı, 27 Ara: "yeşil arabanın tahtası karakterin üstüne geliyor")
        static readonly Vector3[] KoltukYeri = { new Vector3(0f, 0.95f, -0.80f), new Vector3(0f, 1.41f, -0.42f), new Vector3(0f, 1.30f, -0.42f), new Vector3(0f, 1.02f, -0.86f), new Vector3(0f, 0.84f, -0.58f) };

        public static int Govde(int araba) => Liste[Mathf.Clamp(araba, 0, Liste.Length - 1)].govde;
        public static Vector3 Koltuk(int araba) => KoltukYeri[Govde(araba)];
        /// <summary>Sürücü tavanda durur: resimde sığsın diye araba biraz küçük çizilir.</summary>
        public static bool Yuksek(int araba) => Koltuk(araba).y > 1f;

        public static GameObject Kur(Varliklar v, int araba, Transform ust)
        {
            string boya = Liste[Mathf.Clamp(araba, 0, Liste.Length - 1)].boya;
            var doku = boya == "" ? v.aracDokusu : System.Array.Find(v.aracBoyalari, d => d != null && d.name == "colormap-" + boya);
            return v.Kur(v.araclar[Govde(araba)], doku != null ? doku : v.aracDokusu, ust);
        }

        static Texture2D _isikDoku;
        /// <summary>Arabanın altındaki neon ışığın rengi. Kapalıysa saydam.</summary>
        public static Color Neon(string id)
        {
            switch (id)
            {
                case "mavi": return Ayarlar.Renk(0x2FA8FF);
                case "pembe": return Ayarlar.Renk(0xFF4FB0);
                case "yesil": return Ayarlar.Renk(0x45F06A);
                case "mor": return Ayarlar.Renk(0xA45BFF);
                case "altin": return Ayarlar.Renk(0xFFC021);
                case "gokkusagi": return Color.HSVToRGB(Mathf.Repeat(Time.time * 0.22f, 1f), 0.72f, 1f);
                default: return Color.clear;
            }
        }

        /// <summary>Yere vuran yumuşak ışık: ortası dolu, kenarı söner.</summary>
        public static Texture2D IsikDokusu()
        {
            if (_isikDoku != null) return _isikDoku;
            const int b = 96;
            _isikDoku = new Texture2D(b, b, TextureFormat.RGBA32, true) { wrapMode = TextureWrapMode.Clamp };
            for (int y = 0; y < b; y++)
                for (int x = 0; x < b; x++)
                {
                    float r = new Vector2((x - 47.5f) / 47.5f, (y - 47.5f) / 47.5f).magnitude, u = Mathf.Clamp01(1f - r);
                    _isikDoku.SetPixel(x, y, new Color(1f, 1f, 1f, u * u * (3f - 2f * u)));
                }
            _isikDoku.Apply();
            return _isikDoku;
        }
    }
}
