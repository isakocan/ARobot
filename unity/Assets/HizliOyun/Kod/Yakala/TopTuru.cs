using System.Collections.Generic;
using UnityEngine;

namespace HizliOyun
{
    /// <summary>Garajda seçilen toplar: görünüşü (kodla çizilen küre dokusu), sekişi ve izinin rengi. Safaride atılan ve serbest sürüşte itilen top aynıdır.</summary>
    public sealed class TopTuru
    {
        public string Id, Ad; public int Fiyat; public Color Iz;
        /// <summary>Yerden dönen hız payı. Yakalamayı etkilemez, yalnız görünüş.</summary>
        public float Sekis;
        System.Func<Vector3, Color> _boya; Texture2D _doku;

        static Color R(int k) => Ayarlar.Renk(k);
        static float Adim(float a, float b, float x) => Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(a, b, x));

        public static readonly List<TopTuru> Hepsi = new List<TopTuru>
        {
            new TopTuru { Id = "voleybol", Ad = "Voleybol", Fiyat = 0, Sekis = 0.60f, Iz = Color.white, _boya = Voleybol },
            new TopTuru { Id = "futbol", Ad = "Futbol", Fiyat = 100, Sekis = 0.58f, Iz = Color.white, _boya = Futbol },
            new TopTuru { Id = "basketbol", Ad = "Basketbol", Fiyat = 100, Sekis = 0.72f, Iz = R(0xFF8A3C), _boya = Basketbol },
            new TopTuru { Id = "tenis", Ad = "Tenis", Fiyat = 150, Sekis = 0.74f, Iz = R(0xDDF23A), _boya = Tenis },
            new TopTuru { Id = "plaj", Ad = "Plaj Topu", Fiyat = 150, Sekis = 0.82f, Iz = R(0x5CC8FF), _boya = Plaj },
            new TopTuru { Id = "karpuz", Ad = "Karpuz", Fiyat = 250, Sekis = 0.36f, Iz = R(0xFF5A68), _boya = Karpuz },
            new TopTuru { Id = "bilardo", Ad = "Bilardo", Fiyat = 300, Sekis = 0.24f, Iz = R(0xB9C2D8), _boya = Bilardo },
            new TopTuru { Id = "gezegen", Ad = "Gezegen", Fiyat = 400, Sekis = 0.66f, Iz = R(0xF2B27A), _boya = Gezegen },
            new TopTuru { Id = "disko", Ad = "Disko", Fiyat = 600, Sekis = 0.50f, Iz = R(0xFF8AF0), _boya = Disko },
            new TopTuru { Id = "lav", Ad = "Lav", Fiyat = 800, Sekis = 0.42f, Iz = R(0xFF7A1E), _boya = Lav },
        };
        public static TopTuru Bul(string id) => Hepsi.Find(t => t.Id == id) ?? Hepsi[0];

        /// <summary>Topun yüzünde o yöndeki renk (simge çizerken).</summary>
        public Color Renk(Vector3 yon) => _boya(yon.normalized);

        public Texture2D Doku()
        {
            if (_doku != null) return _doku;
            const int en = 512, boy = 256;
            var c = new Color[en * boy];
            for (int y = 0; y < boy; y++)
            {
                float e = ((y + 0.5f) / boy - 0.5f) * Mathf.PI, ce = Mathf.Cos(e), se = Mathf.Sin(e);
                for (int x = 0; x < en; x++) { float b = (x + 0.5f) / en * Mathf.PI * 2f; c[y * en + x] = _boya(new Vector3(ce * Mathf.Cos(b), se, ce * Mathf.Sin(b))); }
            }
            _doku = new Texture2D(en, boy, TextureFormat.RGBA32, true) { wrapModeU = TextureWrapMode.Repeat, wrapModeV = TextureWrapMode.Clamp, name = "Top_" + Id };
            _doku.SetPixels(c); _doku.Apply(true, true);
            return _doku;
        }

        // ---------------------------------------------------------------- desenler (d: kürenin üstündeki yön)
        /// <summary>Altı yüzde üçer şerit, komşu yüzlerde şerit yönü değişir: voleybol topunun bilinen dikişi.</summary>
        static Color Voleybol(Vector3 d)
        {
            Color beyaz = R(0xFBF7EC), sari = R(0xFFC61A), mavi = R(0x2C5BE0), dikis = R(0x24304F), yan1, yan2;
            float ax = Mathf.Abs(d.x), ay = Mathf.Abs(d.y), az = Mathf.Abs(d.z), a, b;
            if (ax >= ay && ax >= az) { a = d.y / ax; b = d.z / ax; yan1 = yan2 = sari; }
            else if (ay >= az) { a = d.z / ay; b = d.x / ay; yan1 = yan2 = mavi; }
            else { a = d.x / az; b = d.y / az; yan1 = sari; yan2 = mavi; }
            // küre üstünde eşit genişlik: teğet yerine açı
            a = Mathf.Atan(a) * 4f / Mathf.PI; b = Mathf.Atan(b) * 4f / Mathf.PI;
            var renk = a < -0.333f ? yan1 : a > 0.333f ? yan2 : beyaz;
            float cizgi = Mathf.Min(Mathf.Abs(Mathf.Abs(a) - 0.333f), 1f - Mathf.Max(Mathf.Abs(a), Mathf.Abs(b)));
            return Color.Lerp(dikis, renk, Adim(0.022f, 0.050f, cizgi));
        }

        static Vector3[] _bes, _alti;
        /// <summary>12 siyah beşgen, 20 beyaz altıgen: yirmi yüzlünün köşeleri ve yüzleri.</summary>
        static Color Futbol(Vector3 d)
        {
            if (_bes == null)
            {
                float f = (1f + Mathf.Sqrt(5f)) * 0.5f; var k = new List<Vector3>(); var y = new List<Vector3>();
                foreach (float s in new[] { -1f, 1f }) foreach (float t in new[] { -f, f }) { k.Add(new Vector3(0f, s, t).normalized); k.Add(new Vector3(s, t, 0f).normalized); k.Add(new Vector3(t, 0f, s).normalized); }
                for (int i = 0; i < 12; i++) for (int j = i + 1; j < 12; j++) for (int l = j + 1; l < 12; l++)
                    if (Vector3.Dot(k[i], k[j]) > 0.4f && Vector3.Dot(k[j], k[l]) > 0.4f && Vector3.Dot(k[i], k[l]) > 0.4f) y.Add((k[i] + k[j] + k[l]).normalized);
                _alti = y.ToArray(); _bes = k.ToArray();
            }
            float en1 = -1f, en2 = -1f; bool siyah = false;
            foreach (var n in _bes) { float u = Vector3.Dot(d, n) / 2.3274f; if (u > en1) { en2 = en1; en1 = u; siyah = true; } else if (u > en2) en2 = u; }
            foreach (var n in _alti) { float u = Vector3.Dot(d, n) / 2.2673f; if (u > en1) { en2 = en1; en1 = u; siyah = false; } else if (u > en2) en2 = u; }
            return Color.Lerp(R(0x3A4260), siyah ? R(0x1C2136) : R(0xFAF8F2), Adim(0.004f, 0.011f, en1 - en2));
        }

        static Color Basketbol(Vector3 d)
        {
            float c = Mathf.Min(Mathf.Abs(d.y), Mathf.Abs(d.z), Mathf.Abs(Mathf.Abs(d.x) - 0.60f) * 1.2f);
            return Color.Lerp(R(0x3A1D12), R(0xF07A2A), Adim(0.018f, 0.042f, c));
        }

        static Color Tenis(Vector3 d)
        {
            float f = d.y - 2.2f * (d.x * d.x - d.z * d.z) * (1f - 0.35f * d.y * d.y);
            float egim = 1f + 4.4f * Mathf.Sqrt(Mathf.Max(0f, 1f - d.y * d.y));
            return Color.Lerp(R(0xFBFBF0), R(0xCFE82E), Adim(0.035f, 0.065f, Mathf.Abs(f) / egim * 1.6f));
        }

        static Color Plaj(Vector3 d)
        {
            if (Mathf.Abs(d.y) > 0.955f) return R(0xFFFFFF);
            float u = Mathf.Repeat(Mathf.Atan2(d.z, d.x) / (Mathf.PI * 2f), 1f) * 6f; int i = Mathf.FloorToInt(u) % 6;
            return i == 0 ? R(0xFF4B3E) : i == 2 ? R(0x29A8FF) : i == 4 ? R(0xFFC61A) : R(0xFBF7EC);
        }

        static Color Karpuz(Vector3 d)
        {
            float bo = Mathf.Atan2(d.z, d.x), e = Mathf.Asin(Mathf.Clamp(d.y, -1f, 1f));
            float dalga = Mathf.Sin(e * 13f) * 0.10f + Mathf.Sin(e * 29f + 1.7f) * 0.05f;
            float s = Mathf.Abs(Mathf.Sin((bo + dalga) * 4.5f));      // 9 koyu şerit
            var renk = Color.Lerp(R(0x1F6B34), R(0x7CCB4E), Adim(0.42f, 0.56f, s));
            return Color.Lerp(renk, R(0xB98A4A), Adim(0.985f, 0.990f, Mathf.Abs(d.y)));
        }

        static Color Bilardo(Vector3 d)
        {
            var siyah = R(0x1B1F2E); var beyaz = R(0xFFFFFF);
            if (Mathf.Abs(d.x) < 0.80f) return siyah;
            float m = Mathf.Sqrt(d.y * d.y + d.z * d.z), daire = Adim(0.50f, 0.47f, m);
            float ust = Mathf.Abs(new Vector2(d.z, d.y - 0.125f).magnitude - 0.105f), alt = Mathf.Abs(new Vector2(d.z, d.y + 0.120f).magnitude - 0.130f);
            return Color.Lerp(siyah, Color.Lerp(siyah, beyaz, Adim(0.034f, 0.050f, Mathf.Min(ust, alt))), daire);
        }

        static Color Gezegen(Vector3 d)
        {
            float bo = Mathf.Atan2(d.z, d.x);
            float y = d.y + 0.035f * Mathf.Sin(bo * 3f + d.y * 9f) + 0.018f * Mathf.Sin(bo * 7f - d.y * 14f);
            var renk = Color.Lerp(R(0xFBE3BE), R(0xD9783F), Adim(0.35f, 0.65f, 0.5f + 0.5f * Mathf.Sin(y * 15f)));
            renk = Color.Lerp(renk, R(0x9C4A3A), Adim(0.72f, 0.86f, Mathf.Sin(y * 7.5f + 0.6f)) * 0.75f);
            float leke = new Vector2(Mathf.DeltaAngle(bo * Mathf.Rad2Deg, 200f) * Mathf.Deg2Rad * 0.62f, d.y + 0.30f).magnitude;
            return Color.Lerp(Color.Lerp(R(0xC43B2E), R(0xFFF1D6), Adim(0.15f, 0.18f, leke)), renk, Adim(0.19f, 0.22f, leke));
        }

        static Color Disko(Vector3 d)
        {
            const int sira = 12;
            float v = (Mathf.Asin(Mathf.Clamp(d.y, -1f, 1f)) / Mathf.PI + 0.5f) * sira; int j = Mathf.Clamp(Mathf.FloorToInt(v), 0, sira - 1);
            int adet = Mathf.Max(3, Mathf.RoundToInt(sira * 2f * Mathf.Sin((j + 0.5f) / sira * Mathf.PI)));
            float u = Mathf.Repeat(Mathf.Atan2(d.z, d.x) / (Mathf.PI * 2f), 1f) * adet; int i = Mathf.FloorToInt(u) % adet;
            float r = Mathf.Repeat(Mathf.Sin(i * 12.9898f + j * 78.233f) * 43758.55f, 1f);
            var renk = r > 0.80f ? Color.white : r > 0.55f ? Color.HSVToRGB(Mathf.Repeat(r * 9f, 1f), 0.45f, 1f) : Color.Lerp(R(0x7E8AB0), R(0xD5DCF0), r / 0.55f);
            float kenar = Mathf.Min(Mathf.Min(Mathf.Repeat(u, 1f), 1f - Mathf.Repeat(u, 1f)), Mathf.Min(Mathf.Repeat(v, 1f), 1f - Mathf.Repeat(v, 1f)));
            return Color.Lerp(R(0x3B4468), renk, Adim(0.03f, 0.09f, kenar));
        }

        static Vector3[] _tas;
        static Color Lav(Vector3 d)
        {
            if (_tas == null)
            {
                _tas = new Vector3[26];      // küreye eşit dağılmış, biraz kaydırılmış noktalar
                for (int i = 0; i < _tas.Length; i++) { float y = 1f - 2f * (i + 0.5f) / _tas.Length, a = i * 2.39996f + 0.5f * Mathf.Sin(i * 7.1f); float r = Mathf.Sqrt(1f - y * y); _tas[i] = new Vector3(r * Mathf.Cos(a), y, r * Mathf.Sin(a)); }
            }
            float en1 = -2f, en2 = -2f; int k = 0;
            for (int i = 0; i < _tas.Length; i++) { float u = Vector3.Dot(d, _tas[i]); if (u > en1) { en2 = en1; en1 = u; k = i; } else if (u > en2) en2 = u; }
            float c = en1 - en2;
            var kaya = Color.Lerp(R(0x3A2430), R(0x5A3440), Mathf.Repeat(k * 0.37f, 1f));
            return c < 0.030f ? Color.Lerp(R(0xFFF08A), R(0xFF9A1E), Adim(0.006f, 0.030f, c)) : Color.Lerp(R(0xFF4A12), kaya, Adim(0.045f, 0.085f, c));
        }
    }
}
