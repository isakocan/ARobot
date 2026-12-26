using UnityEngine;

namespace HizliOyun
{
    /// <summary>Kapalı pist. Her ~5 cm'de orta nokta, teğet, sağ normal ve yarıçap. Yol s metre, yan konum d sağa artı.</summary>
    public sealed class Pist
    {
        public readonly Vector2[] Orta, Teget, Normal;
        public readonly float[] Yaricap;
        public readonly int[] Yon;      // +1 sağa, −1 sola döner
        public readonly int N;
        public readonly float Adim, Boy;
        public readonly string Id;
        /// <summary>Tek kollu pistse kolu, halka pistte null.</summary>
        public readonly DuzPist Duz;

        public Pist(Vector2[] p) : this(p, null) { }

        public Pist(Vector2[] p, DuzPist duz)
        {
            Duz = duz;
            N = p.Length;
            Orta = p;
            Teget = new Vector2[N]; Normal = new Vector2[N]; Yon = new int[N];
            for (int i = 0; i < N; i++)
            {
                Boy += Vector2.Distance(p[i], p[Sar(i + 1)]);
                var t = (p[Sar(i + 2)] - p[Sar(i - 2)]).normalized;
                Teget[i] = t;
                Normal[i] = new Vector2(t.y, -t.x);
                Yon[i] = Vector2.Dot(p[Sar(i + 4)] + p[Sar(i - 4)] - 2f * p[i], Normal[i]) >= 0f ? 1 : -1;
            }
            Adim = Boy / N;
            Yaricap = YaricapBul(p, 4);
            if (duz != null) for (int i = 0; i < N; i++) { bool uc = Vector2.Distance(p[i], duz.A) < Ayarlar.ArabaIleri + 0.02f || Vector2.Distance(p[i], duz.B) < Ayarlar.ArabaIleri + 0.02f; Yaricap[i] = uc ? Ayarlar.DuzUcYaricap : Mathf.Max(Yaricap[i], Ayarlar.DuzUcYaricap); if (uc) Yon[i] = 1; }
            Id = Ozet(p);
        }

        public int Sar(int i) => ((i % N) + N) % N;

        void Ara(float s, out int a, out int b, out float u)
        {
            float f = s / Adim, taban = Mathf.Floor(f);
            a = Sar((int)taban); b = Sar(a + 1); u = f - taban;
        }

        public Vector2 OrtaS(float s) { Ara(s, out int a, out int b, out float u); return Vector2.Lerp(Orta[a], Orta[b], u); }
        public Vector2 TegetS(float s) { Ara(s, out int a, out int b, out float u); return Vector2.Lerp(Teget[a], Teget[b], u).normalized; }
        public Vector2 Yer(float s, float d) { var t = TegetS(s); return OrtaS(s) + new Vector2(t.y, -t.x) * d; }
        public float YawS(float s) { var t = TegetS(s); return Mathf.Atan2(t.x, t.y) * Mathf.Rad2Deg; }

        /// <summary>i noktasından ileri doğru verilen uzunluktaki en dar yarıçap.</summary>
        public float EnDar(int i, float uzunluk)
        {
            float r = float.MaxValue;
            for (int k = 0, n = Mathf.RoundToInt(uzunluk / Ayarlar.PistAdim); k < n; k++) r = Mathf.Min(r, Yaricap[Sar(i + k)]);
            return r;
        }

        public float HizSiniri(float s, float hiz)
        {
            Ara(s, out int a, out _, out _);
            return VirajHizi(EnDar(a, Ayarlar.VirajBakis), hiz);
        }

        public static float VirajHizi(float rv, float hiz) => Mathf.Min(hiz, Mathf.Max(Ayarlar.HizEnAz, hiz * Mathf.Min(1f, rv / Ayarlar.VirajYaricap)));

        public float TahminiTur(float hiz)
        {
            float t = 0f;
            for (int i = 0; i < N; i++) t += Adim / VirajHizi(EnDar(i, Ayarlar.VirajBakis), hiz);
            return t * Ayarlar.TurKatsayi;
        }

        public int EnYakin(Vector2 p)
        {
            int iyi = 0; float e = float.MaxValue;
            for (int i = 0; i < N; i++) { float m = (Orta[i] - p).sqrMagnitude; if (m < e) { e = m; iyi = i; } }
            return iyi;
        }

        /// <summary>Noktanın yolun kenar taşına uzaklığı, metre. Eksi: yolun üstünde.</summary>
        public float YolaUzak(Vector2 q)
        {
            const float yarim = Ayarlar.PistYarim + Ayarlar.TasEn;
            if (Duz == null)
            {
                float e = float.MaxValue;
                for (int i = 0; i < N; i++)
                {
                    var f = Orta[Sar(i + 1)] - Orta[i];
                    e = Mathf.Min(e, (Orta[i] + f * Mathf.Clamp01(Vector2.Dot(q - Orta[i], f) / Mathf.Max(1e-8f, f.sqrMagnitude)) - q).sqrMagnitude);
                }
                return Mathf.Sqrt(e) - yarim;
            }
            float u = Vector2.Distance(q, Duz.Yer(Duz.EnYakin(q, 0f, 999f))) - yarim, uc = Mathf.Min(Vector2.Distance(q, Duz.A), Vector2.Distance(q, Duz.B)) - Ayarlar.DuzAlan - Ayarlar.TasEn;
            return Mathf.Min(u, uc);
        }

        public static float[] YaricapBul(Vector2[] p, int k)
        {
            int n = p.Length; var r = new float[n];
            for (int i = 0; i < n; i++)
            {
                Vector2 a = p[((i - k) % n + n) % n], b = p[i], c = p[(i + k) % n];
                float alan = Mathf.Abs((b.x - a.x) * (c.y - a.y) - (b.y - a.y) * (c.x - a.x)) * 0.5f;
                r[i] = (b - a).magnitude * (c - b).magnitude * (c - a).magnitude / Mathf.Max(4f * alan, 1e-6f);
            }
            return r;
        }

        /// <summary>Milimetreye yuvarlanmış noktaların özeti. Hayaletler yalnız aynı pistte kullanılır.</summary>
        static string Ozet(Vector2[] p)
        {
            uint h = 2166136261;
            foreach (var q in p)
                foreach (int v in new[] { Mathf.RoundToInt(q.x * 1000f), Mathf.RoundToInt(q.y * 1000f) })
                    for (int k = 0; k < 4; k++) h = (h ^ (uint)((v >> (8 * k)) & 255)) * 16777619;
            return h.ToString("x8");
        }
    }
}
