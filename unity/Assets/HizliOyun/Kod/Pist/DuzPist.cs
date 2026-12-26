using System.Collections.Generic;
using UnityEngine;

namespace HizliOyun
{
    /// <summary>
    /// Dar yerlerin pisti: tek kol, iki ucunda dönüş alanı. Oyuncu gider, olduğu yerde döner, aynı çizgiden geri gelir.
    /// Robot kolun ucunda yerinde döner. Ekrandaki araba robotun 36 cm önünde olduğu için bu sırada ucun çevresinde yarım daire çizer,
    /// pistin döngüsü de arabanın bu yoludur: gidiş, yarım daire, dönüş, yarım daire. Rakip ve hayalet aynı döngüyü izler.
    /// </summary>
    public sealed class DuzPist
    {
        const float K = Ayarlar.ArabaIleri, Kapi = Ayarlar.DuzKapi;
        /// <summary>Robotun gittiği yol, A ucundan B ucuna, 5 cm aralıkla.</summary>
        public readonly Vector2[] Kol;
        public readonly float Uzun;                  // A-B arası, metre
        readonly float[] _yol, _yaricap;
        float _oran = 1f, _boy;                      // döngü yuvarlatılınca boyu biraz kısalır

        DuzPist(Vector2[] kol)
        {
            Kol = kol; int n = kol.Length;
            _yol = new float[n]; _yaricap = new float[n];
            for (int i = 1; i < n; i++) _yol[i] = _yol[i - 1] + Vector2.Distance(kol[i], kol[i - 1]);
            Uzun = _yol[n - 1];
            var r = Pist.YaricapBul(kol, 4);
            for (int i = 0; i < n; i++) _yaricap[i] = i < 4 || i >= n - 4 ? 99f : r[i];
        }

        public static Pist Kur(IList<Vector2> kol)
        {
            var d = new DuzPist(new List<Vector2>(kol).ToArray());
            var p = d.Dongu();
            var pist = new Pist(p, d);
            d._boy = pist.Boy; d._oran = pist.Boy / (2f * d.Uzun + 2f * Mathf.PI * K);
            return pist;
        }

        public Vector2 A => Kol[0];
        public Vector2 B => Kol[Kol.Length - 1];

        /// <summary>Kolun x metresindeki yer. Uçların dışında düz uzar.</summary>
        public Vector2 Yer(float x)
        {
            int n = Kol.Length;
            if (x <= 0f) return A + Yon(0f) * x;
            if (x >= Uzun) return B + Yon(Uzun) * (x - Uzun);
            int i = Bul(x);
            return Vector2.Lerp(Kol[i], Kol[i + 1], (x - _yol[i]) / Mathf.Max(1e-5f, _yol[i + 1] - _yol[i]));
        }

        /// <summary>Kolun x metresindeki yönü, A'dan B'ye.</summary>
        public Vector2 Yon(float x)
        {
            int i = Bul(Mathf.Clamp(x, 0f, Uzun)), a = Mathf.Max(0, i - 2), b = Mathf.Min(Kol.Length - 1, i + 3);
            return (Kol[b] - Kol[a]).normalized;
        }

        int Bul(float x) { int i = Mathf.Clamp((int)(x / Uzun * (Kol.Length - 1)), 0, Kol.Length - 2); while (i > 0 && _yol[i] > x) i--; while (i < Kol.Length - 2 && _yol[i + 1] < x) i++; return i; }

        /// <summary>Konuma en yakın kol metresi. ara: önceki metrenin çevresinde aranacak uzaklık.</summary>
        public float EnYakin(Vector2 q, float once, float ara)
        {
            float iyi = Mathf.Clamp(once, 0f, Uzun), e = float.MaxValue;
            for (int i = 0; i < Kol.Length - 1; i++)
            {
                if (_yol[i + 1] < once - ara || _yol[i] > once + ara) continue;
                var f = Kol[i + 1] - Kol[i];
                float u = Mathf.Clamp01(Vector2.Dot(q - Kol[i], f) / Mathf.Max(1e-8f, f.sqrMagnitude)), m = (Kol[i] + f * u - q).sqrMagnitude;
                if (m < e) { e = m; iyi = Mathf.Lerp(_yol[i], _yol[i + 1], u); }
            }
            return iyi;
        }

        /// <summary>Gidiş yönünde önümüzdeki en dar yarıçap.</summary>
        public float EnDar(float x, int yon, float uzunluk)
        {
            float r = 99f;
            for (float u = 0f; u <= uzunluk; u += Ayarlar.PistAdim) r = Mathf.Min(r, _yaricap[Bul(Mathf.Clamp(x + yon * u, 0f, Uzun))]);
            return r;
        }

        // ---- döngüdeki yerler (arabanın yolu, metre). Kapı döngünün başıdır ----
        /// <summary>Robot kolun x metresinde verilen yöne giderken arabanın döngüdeki yeri.</summary>
        public float ArabaS(float x, int yon) => (yon > 0 ? x + K - Kapi : 2f * Uzun + K - Kapi + Mathf.PI * K - x) * _oran;
        public float UcBoy => Mathf.PI * K * _oran;
        /// <summary>s hangi parçada: 0 gidiş, 1 B ucu, 2 dönüş, 3 A ucu.</summary>
        public int Parca(float s)
        {
            s = Mathf.Repeat(s, _boy);
            float b1 = ArabaS(Uzun, 1), b2 = b1 + UcBoy, a1 = ArabaS(0f, -1), a2 = a1 + UcBoy;
            return s < b1 ? 0 : s < b2 ? 1 : s < a1 ? 2 : s < a2 ? 3 : 0;
        }
        /// <summary>Araba kolun sonuna 1 m'den yakın: dönüş alanının altınları belirir.</summary>
        public bool UcaYakin(float s) { int p = Parca(s); return p != Parca(s + 1f); }
        /// <summary>Gidiş ya da dönüş kolunun döngüdeki başı ve sonu.</summary>
        public (float bas, float son) KolAralik(bool gidis) => gidis ? (0f, ArabaS(Uzun, 1)) : (ArabaS(Uzun, -1), ArabaS(0f, -1));

        Vector2[] Dongu()
        {
            var l = new List<Vector2>(); const float a = 0.02f;
            for (float x = Kapi; x < Uzun + K; x += a) l.Add(Yer(x));
            Uc(l, B, Yon(Uzun));
            for (float x = Uzun - K; x > -K; x -= a) l.Add(Yer(x));
            Uc(l, A, -Yon(0f));
            for (float x = K; x < Kapi; x += a) l.Add(Yer(x));
            var p = PistCikarici.Ornekle(l.ToArray());
            int n = p.Length; var c = new Vector2[n];      // yarım dairenin iki köşesi biraz yuvarlanır
            for (int i = 0; i < n; i++) c[i] = (p[i] * 2f + p[(i + 1) % n] + p[(i + n - 1) % n]) * 0.25f;
            return PistCikarici.Ornekle(c);
        }

        static void Uc(List<Vector2> l, Vector2 o, Vector2 t)
        {
            var sag = new Vector2(t.y, -t.x);
            for (int i = 0; i <= 56; i++) { float f = Mathf.PI * i / 56f; l.Add(o + (t * Mathf.Cos(f) + sag * Mathf.Sin(f)) * K); }
        }

        // ================================================================ algılama
        /// <summary>Çizilen yol gidip aynı yerden dönüyor mu (iki kol tek pist genişliğinden yakın).</summary>
        public static bool GeriDonuyor(IList<Vector2> t)
        {
            int n = t.Count;
            if (n < 12 || !Uzak(t, out int uc)) return false;
            // Halka çizerken de en uzak nokta yeni geçilmişse yol kendine yakındır: gerçekten ters yöne mi gidiliyor
            int y = 3; float e = float.MaxValue;
            for (int k = 3; k <= uc - 3; k++) { float m = (t[k] - t[n - 1]).sqrMagnitude; if (m < e) { e = m; y = k; } }
            return Vector2.Dot((t[n - 1] - t[n - 7]).normalized, (t[Mathf.Min(n - 1, y + 3)] - t[y - 3]).normalized) < -0.75f;
        }

        static bool Uzak(IList<Vector2> t, out int uc)
        {
            uc = 0; float e = 0f; int n = t.Count;
            for (int i = 1; i < n; i++) { float m = (t[i] - t[0]).sqrMagnitude; if (m > e) { e = m; uc = i; } }
            if (Mathf.Sqrt(e) < Ayarlar.DuzEnKisa || (t[n - 1] - t[uc]).magnitude < Ayarlar.DuzDonusYolu) return false;
            var u = new List<float>();
            for (int i = uc + 1; i < n; i++)
            {
                float m = float.MaxValue;
                for (int k = 0; k <= uc; k++) m = Mathf.Min(m, (t[k] - t[i]).sqrMagnitude);
                u.Add(Mathf.Sqrt(m));
            }
            u.Sort();
            return u.Count > 4 && u[u.Count / 2] < Ayarlar.DuzKolArasi && u[(int)(u.Count * 0.9f)] < Ayarlar.DuzKolArasi * 1.3f;
        }

        /// <summary>Gidilip dönülen yoldan tek kollu pist. Yol öyle değilse null.</summary>
        /// <param name="dar">yol düz pist ama işaretlere çok yakın, açılamadı</param>
        public static Pist Cikar(IList<Vector2> t, IList<Vector2> isaretler, out bool dar)
        {
            dar = false;
            if (!Uzak(t, out int uc)) return null;
            var orta = new List<Vector2>();
            for (int i = 0; i <= uc; i++)
            {
                int j = -1; float e = Ayarlar.DuzKolArasi * Ayarlar.DuzKolArasi;
                for (int k = uc + 1; k < t.Count; k++) { float m = (t[k] - t[i]).sqrMagnitude; if (m < e) { e = m; j = k; } }
                orta.Add(j >= 0 ? (t[i] + t[j]) * 0.5f : t[i]);
            }
            // Baştan sona doğru: gidiş neredeyse düzse cetvel gibi düz olur
            var ort = Vector2.zero; foreach (var q in orta) ort += q; ort /= orta.Count;
            float xx = 0f, yy = 0f, xy = 0f;
            foreach (var q in orta) { var f = q - ort; xx += f.x * f.x; yy += f.y * f.y; xy += f.x * f.y; }
            float aci = 0.5f * Mathf.Atan2(2f * xy, xx - yy);
            var d = new Vector2(Mathf.Cos(aci), Mathf.Sin(aci)); if (Vector2.Dot(t[uc] - t[0], d) < 0f) d = -d;
            float sap = 0f; foreach (var q in orta) sap = Mathf.Max(sap, Mathf.Abs(Vector2.Dot(q - ort, new Vector2(d.y, -d.x))));
            Vector2[] kol;
            if (sap < Ayarlar.DuzSapma) kol = new[] { ort + d * Vector2.Dot(t[0] - ort, d), ort + d * Vector2.Dot(t[uc] - ort, d) };
            else
            {
                kol = Acik(orta);
                for (int tur = 0; tur < 60; tur++)
                {
                    var y = (Vector2[])kol.Clone();
                    for (int i = 1; i < kol.Length - 1; i++) y[i] = (kol[i - 1] + kol[i] * 2f + kol[i + 1]) * 0.25f;
                    kol = y;
                }
            }
            // Kapının gerisi: robot keşfe 60 cm geriden başladı, orası boş
            var l = new List<Vector2> { kol[0] - (kol[Mathf.Min(kol.Length - 1, 6)] - kol[0]).normalized * Kapi }; l.AddRange(kol);
            var son = new List<Vector2>(Acik(l));
            if (isaretler == null || isaretler.Count == 0) return Kur(son);
            // işarete dayanan uç kısalır, yandaki işaretten yol bütünüyle yana kayar
            float U(Vector2 q) { float m = float.MaxValue; foreach (var i in isaretler) m = Mathf.Min(m, Vector2.Distance(q, i)); return m; }
            bool Uc(bool b) => son.Count > 9 && U(b ? son[son.Count - 1] : son[0]) < Ayarlar.IsaretUc;
            for (int tur = 0; tur < 12; tur++)
            {
                while (Uc(true)) son.RemoveAt(son.Count - 1);
                while (Uc(false)) son.RemoveAt(0);
                var it = Vector2.zero; float eksik = 0f;
                foreach (var q in son) foreach (var i in isaretler) { float u = Vector2.Distance(q, i); if (Ayarlar.IsaretPay - u > eksik) { eksik = Ayarlar.IsaretPay - u; it = (q - i) / Mathf.Max(1e-3f, u); } }
                if (eksik < 0.005f) break;
                for (int k = 0; k < son.Count; k++) son[k] += it * eksik;
            }
            dar = PistCikarici.EnYakinIsaret(son, isaretler) < Ayarlar.IsaretEnAz || U(son[0]) < Ayarlar.IsaretUc - 0.12f || U(son[son.Count - 1]) < Ayarlar.IsaretUc - 0.12f || Vector2.Distance(son[0], son[son.Count - 1]) < Ayarlar.DuzEnKisa;
            return dar ? null : Kur(son);
        }

        /// <summary>Açık çizgiyi ~5 cm eşit aralığa böler.</summary>
        static Vector2[] Acik(List<Vector2> p)
        {
            var d = new float[p.Count];
            for (int i = 1; i < p.Count; i++) d[i] = d[i - 1] + Vector2.Distance(p[i], p[i - 1]);
            float boy = d[p.Count - 1]; int n = Mathf.Max(8, Mathf.RoundToInt(boy / Ayarlar.PistAdim)) + 1, j = 0; var c = new Vector2[n];
            for (int i = 0; i < n; i++)
            {
                float s = boy * i / (n - 1);
                while (j < p.Count - 2 && d[j + 1] < s) j++;
                c[i] = Vector2.Lerp(p[j], p[j + 1], (s - d[j]) / Mathf.Max(1e-6f, d[j + 1] - d[j]));
            }
            return c;
        }
    }
}
