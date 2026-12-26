using System.Collections.Generic;
using UnityEngine;

namespace HizliOyun
{
    /// <summary>Robotun gezdiği yoldan kapalı ve yumuşak pist çıkarır. pist_dene.py'deki pist_cikar'ın karşılığı.</summary>
    public static class PistCikarici
    {
        /// <param name="araBas">kapıya önceki yaklaşma olmadıysa kapanma bu noktadan sonra aranır</param>
        /// <param name="isaretler">işaretlerin yerleri: pist hiçbirine IsaretPay'den yakın geçmez</param>
        public static Pist Cikar(IList<Vector2> poz, out string hata, int araBas = 0, IList<Vector2> isaretler = null)
        {
            hata = "Başladığın yere dön";
            if (poz.Count < 8) return null;
            var t = new List<Vector2> { poz[0] }; int bas = 0;
            for (int i = 1; i < poz.Count; i++) { if (Vector2.Distance(poz[i], t[t.Count - 1]) >= Ayarlar.PistAdim) t.Add(poz[i]); if (i < araBas) bas = t.Count; }

            float yol = 0f, enYakin = float.MaxValue; int bit = -1;
            for (int i = 1; i < t.Count; i++)
            {
                yol += Vector2.Distance(t[i], t[i - 1]);
                float m = Vector2.Distance(t[i], t[0]);
                if (i >= bas && yol >= Ayarlar.PistEnKisa && m <= Ayarlar.PistKapanma) { if (m < enYakin) { enYakin = m; bit = i; } }
                else if (bit >= 0) break;
            }
            var duz = DuzPist.Cikar(bit > 0 ? t.GetRange(0, bit + 1) : t, isaretler, out bool dar);
            if ((duz != null || dar) && Vector2.Distance(t[bit > 0 ? bit : t.Count - 1], t[0]) < Ayarlar.PistKapanma + 0.15f) { hata = dar ? IsaretHatasi : ""; return dar ? null : duz; }
            if (bit < 0) return null;

            var ham = Ornekle(t.GetRange(0, bit + 1).ToArray());
            while (Kesisim(ham, out int a, out int b))      // ilmek: iki parçadan uzun olan kalır
            {
                var l = new List<Vector2>();
                if (b - a > ham.Length / 2f) for (int i = a + 1; i <= b; i++) l.Add(ham[i]);
                else { for (int i = 0; i <= a; i++) l.Add(ham[i]); for (int i = b + 1; i < ham.Length; i++) l.Add(ham[i]); }
                ham = l.ToArray();
            }
            var pist = Duzelt(ham);
            // iki kolu birbirine değen yer kestirme yapılır, uzun parça pist olur (bütün yolu silmek yerine)
            for (int k = 0; k < 4 && KollarYakin(pist, out int a, out int b); k++)
            {
                var o = pist.Orta; var l = new List<Vector2>();
                if (b - a > o.Length / 2f) for (int i = a; i <= b; i++) l.Add(o[i]);
                else { for (int i = 0; i <= a; i++) l.Add(o[i]); for (int i = b; i < o.Length; i++) l.Add(o[i]); }
                if (l.Count * Ayarlar.PistAdim < Ayarlar.PistEnAz) break;
                pist = Duzelt(l.ToArray());
            }
            if (isaretler != null && EnYakinIsaret(pist.Orta, isaretler) < Ayarlar.IsaretPay - 0.01f)
            {
                pist = new Pist(IsarettenAc(pist.Orta, isaretler));
                if (EnYakinIsaret(pist.Orta, isaretler) < Ayarlar.IsaretEnAz || Mathf.Min(pist.Yaricap) < 0.22f || KollarYakin(pist, out _, out _)) { hata = IsaretHatasi; return null; }
            }
            if (KollarYakin(pist, out _, out _)) { hata = "Yol çok dar, biraz daha açık geç"; return null; }
            if (pist.Boy < Ayarlar.PistEnAz) { hata = "Pist çok kısa"; return null; }
            if (pist.Boy > Ayarlar.PistEnUzun) { hata = "Pist çok uzun"; return null; }
            hata = "";
            return pist;
        }

        public const string IsaretHatasi = "İşarete çok yakın, biraz açıktan geç";

        public static float EnYakinIsaret(IList<Vector2> p, IList<Vector2> isaretler)
        {
            float e = float.MaxValue; foreach (var m in isaretler) foreach (var q in p) e = Mathf.Min(e, (q - m).sqrMagnitude);
            return Mathf.Sqrt(e);
        }

        /// <summary>İşarete yakın geçen yer yana doğru yumuşak bir yay ile açılır (dik köşe oluşmaz), kalan yol yerinde durur.</summary>
        static Vector2[] IsarettenAc(Vector2[] p, IList<Vector2> isaretler)
        {
            const float hedef = Ayarlar.IsaretPay + 0.02f;
            float alan = 0f; for (int i = 0; i < p.Length; i++) alan += Carp(p[i], p[(i + 1) % p.Length]);
            for (int tur = 0; tur < 40; tur++)
            {
                int n = p.Length, en = -1; float eksik = 0.01f; var isaret = Vector2.zero;
                for (int i = 0; i < n; i++) foreach (var m in isaretler) { float u = Vector2.Distance(p[i], m); if (hedef - u > eksik) { eksik = hedef - u; en = i; isaret = m; } }
                if (en < 0) break;
                var tg = (p[(en + 3) % n] - p[(en + n - 3) % n]).normalized; var yan = new Vector2(tg.y, -tg.x);
                float d = Vector2.Dot(p[en] - isaret, yan);
                // yol işaretin tam üstünden geçiyorsa pistin içine açılır (orası gezilmiş boş yer), yoksa geçtiği yandan
                float y = Mathf.Abs(d) < 0.12f ? Mathf.Sign(-alan) * -1f : Mathf.Sign(d), it = Mathf.Min(0.2f, hedef - d * y);
                int yarim = Mathf.Min(n / 2 - 1, Mathf.RoundToInt(Mathf.Lerp(0.8f, 1.3f, eksik / 0.5f) / Ayarlar.PistAdim));
                var yeni = (Vector2[])p.Clone();
                for (int k = -yarim; k <= yarim; k++)
                {
                    int j = ((en + k) % n + n) % n; var t = (p[(j + 3) % n] - p[(j + n - 3) % n]).normalized;
                    yeni[j] = p[j] + new Vector2(t.y, -t.x) * (y * it * (0.5f + 0.5f * Mathf.Cos(Mathf.PI * k / (yarim + 1f))));
                }
                for (int s = 0; s < 3; s++)
                {
                    var q = (Vector2[])yeni.Clone();
                    for (int k = -yarim - 6; k <= yarim + 6; k++) { int j = ((en + k) % n + n) % n; q[j] = (yeni[j] * 2f + yeni[(j + 1) % n] + yeni[(j + n - 1) % n]) * 0.25f; }
                    yeni = q;
                }
                p = Ornekle(yeni);
            }
            return p;
        }

        static Pist Duzelt(Vector2[] ham) => new Pist(Ornekle(Gauss(CentikDoldur(Yumusat(Ornekle(ham))))));

        static Vector2[] Yumusat(Vector2[] ham)
        {
            int n = ham.Length; var p = (Vector2[])ham.Clone(); var yeni = new Vector2[n]; var w = new float[n];
            const float esik = Ayarlar.PistRmin * 1.6f;
            for (int tur = 0; tur < Ayarlar.PistYumusatma; tur++)
            {
                var r = Pist.YaricapBul(p, 3);
                for (int i = 0; i < n; i++) w[i] = Mathf.Clamp((esik - r[i]) / esik, 0.05f, 1f) * 0.5f;
                for (int i = 0; i < n; i++)
                {
                    int g = (i + n - 1) % n, s = (i + 1) % n;
                    var q = Vector2.Lerp(p[i], (p[g] + p[s]) * 0.5f, (w[g] + w[i] + w[s]) / 3f);
                    int j = 0; float e = float.MaxValue;
                    for (int k = 0; k < n; k++) { float m = (q - ham[k]).sqrMagnitude; if (m < e) { e = m; j = k; } }
                    if (e > Ayarlar.PistSapma * Ayarlar.PistSapma) q = ham[j] + (q - ham[j]) * (Ayarlar.PistSapma / Mathf.Sqrt(e));
                    yeni[i] = q;
                }
                (p, yeni) = (yeni, p);
            }
            return p;
        }

        /// <summary>Pistin içine giren dar çentikler (keşifte yalpalama, konum sıçraması) açılır, dış virajlara dokunulmaz.</summary>
        static Vector2[] CentikDoldur(Vector2[] ham)
        {
            int n = ham.Length; var p = (Vector2[])ham.Clone(); var w = new float[n]; float alan = 0f;
            for (int i = 0; i < n; i++) alan += Carp(p[i], p[(i + 1) % n]);
            for (int tur = 0; tur < 800; tur++)
            {
                bool var_ = false; System.Array.Clear(w, 0, n);
                for (int i = 0; i < n; i++)
                {
                    Vector2 a = p[i] - p[(i + n - 4) % n], b = p[(i + 4) % n] - p[i];
                    float c = Carp(a, b) * Mathf.Sign(alan), r = a.magnitude * b.magnitude * (p[(i + 4) % n] - p[(i + n - 4) % n]).magnitude / Mathf.Max(1e-6f, 2f * Mathf.Abs(c));
                    if (c >= 0f || r > 0.60f || Vector2.Distance(p[i], ham[i]) > 0.5f) continue;
                    var_ = true; for (int k = -5; k <= 5; k++) w[(i + k + n) % n] = 0.5f;
                }
                if (!var_) break;
                var y = (Vector2[])p.Clone();
                for (int i = 0; i < n; i++) if (w[i] > 0f) y[i] = Vector2.Lerp(p[i], (p[(i + n - 1) % n] + p[(i + 1) % n]) * 0.5f, w[i]);
                p = y;
            }
            return p;
        }

        static Vector2[] Gauss(Vector2[] p)
        {
            int n = p.Length; var c = new Vector2[n];
            for (int i = 0; i < n; i++)
            {
                float top = 0f;
                for (int k = -9; k <= 9; k++)
                {
                    float o = k / Ayarlar.PistSonGauss, g = Mathf.Exp(-0.5f * o * o);
                    c[i] += p[((i + k) % n + n) % n] * g; top += g;
                }
                c[i] /= top;
            }
            return c;
        }

        /// <summary>Kapalı eğriyi eşit aralıklı noktalara böler.</summary>
        public static Vector2[] Ornekle(Vector2[] p)
        {
            int m = p.Length; var d = new float[m + 1];
            for (int i = 0; i < m; i++) d[i + 1] = d[i] + Vector2.Distance(p[i], p[(i + 1) % m]);
            int n = Mathf.Max(8, Mathf.RoundToInt(d[m] / Ayarlar.PistAdim)), j = 0; var c = new Vector2[n];
            for (int i = 0; i < n; i++)
            {
                float s = d[m] * i / n;
                while (j < m - 1 && d[j + 1] < s) j++;
                c[i] = Vector2.Lerp(p[j], p[(j + 1) % m], (s - d[j]) / Mathf.Max(1e-6f, d[j + 1] - d[j]));
            }
            return c;
        }

        static float Carp(Vector2 u, Vector2 v) => u.x * v.y - u.y * v.x;

        static bool Kesisim(Vector2[] p, out int a, out int b)
        {
            int n = p.Length;
            for (a = 0; a < n; a++)
                for (b = a + 2; b < n; b++)
                {
                    if (a == 0 && b == n - 1) continue;
                    Vector2 a0 = p[a], a1 = p[(a + 1) % n], b0 = p[b], b1 = p[(b + 1) % n];
                    if (Carp(a1 - a0, b0 - a0) * Carp(a1 - a0, b1 - a0) < 0f && Carp(b1 - b0, a0 - b0) * Carp(b1 - b0, a1 - b0) < 0f) return true;
                }
            a = b = -1;
            return false;
        }

        static bool KollarYakin(Pist p, out int a, out int b)
        {
            float en = Ayarlar.PistKolArasi; a = b = -1;
            int ara = Mathf.RoundToInt(Ayarlar.PistKolYolu / p.Adim);
            for (int i = 0; i < p.N; i++)
                for (int j = i + ara; j < p.N && i + p.N - j >= ara; j++)
                { float m = Vector2.Distance(p.Orta[i], p.Orta[j]); if (m < en) { en = m; a = i; b = j; } }
            return a >= 0;
        }
    }
}
