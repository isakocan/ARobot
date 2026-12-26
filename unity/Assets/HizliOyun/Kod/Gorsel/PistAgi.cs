using System.Collections.Generic;
using UnityEngine;

namespace HizliOyun
{
    /// <summary>Pistin görüntüsü: yol, kenar taşı ve orta çizgi tek ağda, viraj okları ikinci ağda, başlangıç kemeri ayrı nesne.</summary>
    public sealed class PistAgi : MonoBehaviour
    {
        static readonly int Solma = Shader.PropertyToID("_HizliSolma"), Kalkis = Shader.PropertyToID("_HizliKalkis"), Gorunur = Shader.PropertyToID("_HizliGorunur"), RitimId = Shader.PropertyToID("_HizliRitim");
        Transform _kemer;
        float _boy, _kalkMetre = 999f;
        /// <summary>Pist kesitinin görünürlüğü, 0..1. Boşsa hep 1.</summary>
        public System.Func<float, float> KesitGorunur;
        readonly List<(Transform t, Material mat, float s)> _isikKemer = new List<(Transform, Material, float)>();
        readonly List<Vector3> _v = new List<Vector3>();
        readonly List<Color32> _c = new List<Color32>();
        readonly List<Vector2> _uv = new List<Vector2>(), _yol = new List<Vector2>();
        readonly List<int> _ucgen = new List<int>();

        public static PistAgi Kur(Pist p, Varliklar v)
        {
            var a = new GameObject("Pist").AddComponent<PistAgi>();
            SolmaAyarla(Ayarlar.SolmaBas, Ayarlar.SolmaSon);
            a.Yol(p, v);
            a.Oklar(p, v);
            a.Bayraklar(p, v);
            a.IsikKemerleri(p, v);
            a._kemer = KemerKur(p.Orta[0], p.YawS(0f), v, a.transform);
            a._boy = p.Boy;
            Shader.SetGlobalTexture(Gorunur, Texture2D.whiteTexture);
            a.Kalk(p.Boy + 1f);
            return a;
        }

        /// <summary>Pist başlangıçtan ileri doğru yerden kalkar. Verilen metreye kadar olan bölüm ayaktadır.</summary>
        public void Kalk(float metre)
        {
            _kalkMetre = metre;
            Shader.SetGlobalVector(Kalkis, new Vector4(metre, _boy));
            _kemer.localScale = new Vector3(1f, Mathf.Clamp(metre * 1.5f, 0.001f, 1f), 1f);
            for (int i = 0; i < _isikKemer.Count; i++)
            {
                var k = _isikKemer[i];
                float o = Mathf.Clamp((metre - k.s) * 1.4f, 0.001f, 1f);
                k.t.localScale = new Vector3(1f, o, 1f);
            }
        }

        void Update()
        {
            _kemer.localScale = new Vector3(1f, Mathf.Clamp(_kalkMetre * 1.5f, 0.001f, 1f), 1f) * Mathf.Max(0.001f, KesitGorunur != null ? KesitGorunur(0f) : 1f);
            if (_isikKemer.Count == 0) return;
            float ritim = Shader.GetGlobalFloat(RitimId);
            float t = Time.time;
            for (int i = 0; i < _isikKemer.Count; i++)
            {
                var k = _isikKemer[i];
                float faz = Mathf.Repeat(k.s * 0.45f - t * (1.5f + ritim * 0.6f), 1f);
                float dalga = Mathf.Pow(Mathf.Clamp01(Mathf.Sin(faz * Mathf.PI)), 2.5f);
                float gor = Mathf.Clamp01((_kalkMetre - k.s) * 1.5f) * (KesitGorunur != null ? KesitGorunur(k.s) : 1f);
                Color c = Color.Lerp(i % 2 == 0 ? Ayarlar.KenarTasi : Ayarlar.Altin, Color.white, dalga * 0.35f);
                c.a = Mathf.Lerp(0.68f, 0.96f, dalga) * gor;
                k.mat.SetColor("_Renk", c);
            }
        }

        public static void SolmaAyarla(float bas, float son) => Shader.SetGlobalVector(Solma, new Vector4(bas, son));

        void Yol(Pist p, Varliklar v)
        {
            const float y = Ayarlar.PistYarim, t = Ayarlar.TasEn, h = Ayarlar.TasBoy;
            Color yol = Ayarlar.Yol; yol.a = 0.96f;
            Color golgeIc = new Color(0f, 0f, 0f, 0.30f), golgeDis = new Color(0f, 0f, 0f, 0f);
            if (p.Duz != null) DonusAlanlari(p, yol, golgeIc, golgeDis);
            for (int i = 0; i < p.N; i++) if (Cizilir(p, i)) Dilim(p, i, -y, y, 0.001f, 0.001f, yol, 1f);
            for (int i = 0; i < p.N; i++) if (Cizilir(p, i) && i % 10 < 4) Dilim(p, i, -0.008f, 0.008f, 0.003f, 0.003f, Ayarlar.OrtaCizgi);
            for (int i = 0; i < p.N; i++)
            {
                if (!Cizilir(p, i)) continue;
                Color c = i / Ayarlar.TasAdim % 2 == 0 ? Ayarlar.KenarTasi : Ayarlar.KenarTasi2, koyu = c * 0.72f;
                koyu.a = 1f;
                foreach (int yan in new[] { -1, 1 })
                {
                    Dilim(p, i, yan * y, yan * y, 0.001f, h, koyu);
                    Dilim(p, i, yan * y, yan * (y + t), h, h, c);
                    // Kenar taşlarının dışına yumuşak zemin temas gölgesi eteği (5 cm)
                    DilimGecis(p, i, yan * (y + t), yan * (y + t + 0.055f), 0.0015f, 0.0015f, golgeIc, golgeDis);
                }
            }
            Bitir("Yol", v, null, 1f);
        }

        /// <summary>Yolun yuvarlağa doğru genişlemeye başladığı yer, dönüş yerinden metre.</summary>
        static float AgizBas { get { const float f = Ayarlar.DuzAgiz, y = Ayarlar.PistYarim, r = Ayarlar.DuzAlan; return Mathf.Sqrt((r + f) * (r + f) - (y + f) * (y + f)); } }

        /// <summary>Düz pistte yalnız gidiş kolu çizilir, dönüş aynı yolun üstündedir. Genişleyen uçlar ayrı çizilir.</summary>
        static bool Cizilir(Pist p, int i)
        {
            if (p.Duz == null) return true;
            float x = p.Duz.EnYakin(p.OrtaS((i + 0.5f) * p.Adim), 0f, 999f);
            return p.Duz.Parca((i + 0.5f) * p.Adim) == 0 && x > AgizBas - p.Adim * 0.5f && x < p.Duz.Uzun - AgizBas + p.Adim * 0.5f;
        }

        /// <summary>Düz pistin iki ucu: yol köşesiz genişleyip yuvarlak bir dönüş alanı olur. Kenar taşı ve kenar çizgisi hiç kesilmeden çevresini dolaşır.</summary>
        void DonusAlanlari(Pist p, Color yol, Color golgeIc, Color golgeDis)
        {
            const float r = Ayarlar.DuzAlan, y = Ayarlar.PistYarim, f = Ayarlar.DuzAgiz, t = Ayarlar.TasEn, h = Ayarlar.TasBoy, k = Ayarlar.ArabaIleri;
            float bas = AgizBas, tegetU = bas * r / (r + f);
            // u: dönüş yerinden yola doğru uzaklık. Yolun o yerdeki yarı eni
            float En(float u) => u >= bas ? y : u > tegetU ? y + f - Mathf.Sqrt(Mathf.Max(0f, f * f - (bas - u) * (bas - u))) : Mathf.Sqrt(Mathf.Max(0f, r * r - u * u));
            for (int uc = 0; uc < 2; uc++)
            {
                bool b = uc == 0; var d = p.Duz;
                Vector2 Yer(float u, float yan) { float x = b ? d.Uzun - u : u; var g = d.Yon(x); return d.Yer(x) + new Vector2(g.y, -g.x) * yan; }
                float S(float u) { float x = (b ? d.Uzun - u : u) - Ayarlar.DuzKapi; return x >= 0f ? x : p.Boy + x; }
                Vector3 V(Vector2 q, float yuk) => new Vector3(q.x, yuk, q.y);

                // yüzey: enine şeritler. Uca doğru sıklaşır, kenar yuvarlak kalır
                const int dilim = 64; var us = new float[dilim + 1];
                for (int i = 0; i <= dilim; i++) { float o = i / (float)dilim; us[i] = o < 0.4f ? Mathf.Lerp(bas, tegetU, o / 0.4f) : r * Mathf.Cos(Mathf.Lerp(Mathf.Acos(tegetU / r), Mathf.PI, (o - 0.4f) / 0.6f)); }
                for (int i = 0; i < dilim; i++)
                {
                    float u0 = us[i], u1 = us[i + 1], e0 = En(u0), e1 = En(u1);
                    if (b) Dortgen(V(Yer(u0, -e0), 0.001f), V(Yer(u0, e0), 0.001f), V(Yer(u1, -e1), 0.001f), V(Yer(u1, e1), 0.001f), yol, S(u0), S(u1), 0f);
                    else Dortgen(V(Yer(u1, -e1), 0.001f), V(Yer(u1, e1), 0.001f), V(Yer(u0, -e0), 0.001f), V(Yer(u0, e0), 0.001f), yol, S(u1), S(u0), 0f);
                }

                // kenar: soldan başlayıp ucu dolaşır, sağdan yola döner. 5 cm aralıkla bölünür ki kırmızı beyaz sıra yoldakiyle aynı olsun
                var ham = new List<(float u, float yan)>();
                for (int i = 0; i <= dilim; i++) ham.Add((us[i], -En(us[i])));
                for (int i = dilim - 1; i >= 0; i--) ham.Add((us[i], En(us[i])));
                var kenar = new List<(Vector2 q, float s)>(); float kalan = 0f, top = 0f;
                for (int i = 1; i < ham.Count; i++) top += Vector2.Distance(Yer(ham[i - 1].u, ham[i - 1].yan), Yer(ham[i].u, ham[i].yan));
                int n = Mathf.Max(8, Mathf.RoundToInt(top / Ayarlar.PistAdim / 4f) * 4); float adim = top / n;
                kenar.Add((Yer(ham[0].u, ham[0].yan), S(ham[0].u)));
                for (int i = 1; i < ham.Count; i++)
                {
                    Vector2 q0 = Yer(ham[i - 1].u, ham[i - 1].yan), q1 = Yer(ham[i].u, ham[i].yan); float m = Vector2.Distance(q0, q1), g = adim - kalan;
                    for (; g <= m; g += adim) kenar.Add((Vector2.Lerp(q0, q1, g / Mathf.Max(1e-6f, m)), S(ham[i].u)));
                    kalan = m - (g - adim);
                }
                if (kenar.Count <= n) kenar.Add((Yer(ham[ham.Count - 1].u, ham[ham.Count - 1].yan), S(ham[ham.Count - 1].u)));
                float disa = b ? 1f : -1f;
                Vector2 Dis(int i) { var g = (kenar[Mathf.Min(kenar.Count - 1, i + 1)].q - kenar[Mathf.Max(0, i - 1)].q).normalized; return new Vector2(-g.y, g.x) * disa; }
                for (int i = 0; i + 1 < kenar.Count; i++)
                {
                    Vector2 q0 = kenar[i].q, q1 = kenar[i + 1].q, d0 = Dis(i), d1 = Dis(i + 1); float s = kenar[i].s;
                    Color c = i / Ayarlar.TasAdim % 2 == 0 ? Ayarlar.KenarTasi : Ayarlar.KenarTasi2, koyu = c * 0.72f; koyu.a = 1f;
                    void Serit(float ic, float dis, float yIc, float yDis, Color renk) => Dortgen(V(q0 + d0 * ic, yIc), V(q0 + d0 * dis, yDis), V(q1 + d1 * ic, yIc), V(q1 + d1 * dis, yDis), renk, s, s);
                    Serit(0f, 0f, 0.001f, h, koyu);
                    Serit(0f, t, h, h, c);
                    int v0 = _v.Count; Serit(t, t + 0.055f, 0.0015f, 0.0015f, golgeIc); _c[v0 + 1] = golgeDis; _c[v0 + 3] = golgeDis;
                    Serit(-y * 0.08f, -y * 0.16f, 0.002f, 0.002f, Ayarlar.OrtaCizgi);      // yolun beyaz kenar çizgisi
                }

                // arabanın dönerken izlediği yay: tek yumuşak çizgi, ucunda ok
                Vector2 o2 = b ? d.B : d.A, on = b ? d.Yon(d.Uzun) : -d.Yon(0f), sag = new Vector2(on.y, -on.x); float so = S(0f);
                Vector3 N(float derece, float uzak) { float a = derece * Mathf.Deg2Rad; return V(o2 + (on * Mathf.Cos(a) + sag * Mathf.Sin(a)) * uzak, 0.003f); }
                for (int j = 0; j < 7; j++)
                {
                    float a0 = 4f + j * 24f, a1 = a0 + 11f;
                    Dortgen(N(a0, k - 0.008f), N(a0, k + 0.008f), N(a1, k - 0.008f), N(a1, k + 0.008f), Ayarlar.OrtaCizgi, so, so);
                }
                foreach (float a in new[] { 90f })
                    Dortgen(N(a - 6f, k - 0.05f), N(a - 6f, k + 0.05f), N(a + 8f, k), N(a + 8f, k), Ayarlar.OrtaCizgi, so, so);
            }
        }

        void DilimGecis(Pist p, int i, float ic, float dis, float yIc, float yDis, Color cIc, Color cDis)
        {
            int j = p.Sar(i + 1);
            int n = _v.Count;
            Color32 r1 = cIc, r2 = cDis;
            float s0 = i * p.Adim, s1 = (i + 1) * p.Adim;
            _v.Add(Uc(p, i, ic, yIc)); _v.Add(Uc(p, i, dis, yDis)); _v.Add(Uc(p, j, ic, yIc)); _v.Add(Uc(p, j, dis, yDis));
            _c.Add(r1); _c.Add(r2); _c.Add(r1); _c.Add(r2);
            _uv.Add(new Vector2(0.5f, 0f)); _uv.Add(new Vector2(0.5f, 0f)); _uv.Add(new Vector2(0.5f, 1f)); _uv.Add(new Vector2(0.5f, 1f));
            _yol.Add(new Vector2(s0, 0f)); _yol.Add(new Vector2(s0, 0f)); _yol.Add(new Vector2(s1, 0f)); _yol.Add(new Vector2(s1, 0f));
            _ucgen.Add(n); _ucgen.Add(n + 2); _ucgen.Add(n + 1); _ucgen.Add(n + 1); _ucgen.Add(n + 2); _ucgen.Add(n + 3);
        }

        /// <summary>i ile i+1 arasında, iki yan konum arasındaki dörtgen.</summary>
        void Dilim(Pist p, int i, float ic, float dis, float yIc, float yDis, Color c, float yolBayrak = 0f)
        {
            int j = p.Sar(i + 1);
            Dortgen(Uc(p, i, ic, yIc), Uc(p, i, dis, yDis), Uc(p, j, ic, yIc), Uc(p, j, dis, yDis), c, i * p.Adim, (i + 1) * p.Adim, yolBayrak);
        }

        static Vector3 Uc(Pist p, int i, float d, float y) { var q = p.Orta[i] + p.Normal[i] * d; return new Vector3(q.x, y, q.y); }

        void Dortgen(Vector3 a, Vector3 b, Vector3 c, Vector3 d, Color renk, float s0, float s1, float yolBayrak = 0f)
        {
            int n = _v.Count; Color32 r = renk;
            _v.Add(a); _v.Add(b); _v.Add(c); _v.Add(d);
            for (int k = 0; k < 4; k++) { _c.Add(r); _uv.Add(new Vector2(k & 1, k >> 1)); _yol.Add(new Vector2(k < 2 ? s0 : s1, yolBayrak)); }
            _ucgen.Add(n); _ucgen.Add(n + 2); _ucgen.Add(n + 1); _ucgen.Add(n + 1); _ucgen.Add(n + 2); _ucgen.Add(n + 3);
        }

        void Bitir(string ad, Varliklar v, Texture2D doku, float dalga, bool tekYuz = false)
        {
            var m = new Mesh { name = ad, indexFormat = UnityEngine.Rendering.IndexFormat.UInt32 };
            m.SetVertices(_v); m.SetColors(_c); m.SetUVs(0, _uv); m.SetUVs(1, _yol); m.SetTriangles(_ucgen, 0);
            _v.Clear(); _c.Clear(); _uv.Clear(); _yol.Clear(); _ucgen.Clear();
            var g = new GameObject(ad, typeof(MeshFilter), typeof(MeshRenderer));
            g.transform.SetParent(transform, false);
            g.GetComponent<MeshFilter>().sharedMesh = m;
            var mat = new Material(v.pist);
            if (doku != null) mat.SetTexture("_BaseMap", doku);
            if (dalga <= 0f) mat.renderQueue = v.pist.renderQueue + 5;      // dik duranlar yoldan sonra çizilir
            mat.SetFloat("_Dalga", dalga);
            if (tekYuz) mat.SetFloat("_Yuz", (float)UnityEngine.Rendering.CullMode.Back);
            g.GetComponent<MeshRenderer>().sharedMaterial = mat;
        }

        void Oklar(Pist p, Varliklar v)
        {
            float son = -1f;
            const float b = Ayarlar.OkBoy * 0.5f;
            for (int i = 0; i < p.N; i++)
            {
                float s = i * p.Adim;
                if (p.Duz != null && (p.Duz.Parca(s) != 0 || Vector2.Distance(p.Orta[i], p.Duz.A) < 0.65f || Vector2.Distance(p.Orta[i], p.Duz.B) < 0.65f)) continue;
                if (p.Yaricap[i] >= Ayarlar.OkYaricap || (son >= 0f && s - son < Ayarlar.OkAralik)) continue;
                son = s;
                int yon = p.Yon[i];
                var yer = p.Orta[i] - p.Normal[i] * (yon * (Ayarlar.PistYarim + 0.12f));     // virajın dışında
                var bakis = (yer - p.OrtaS(s - 0.8f)).normalized;                            // yaklaşan sürücüye dönük
                var sag = new Vector2(bakis.y, -bakis.x) * (b * yon);                        // sola dönüşte ok aynalanır
                int ilk = _ucgen.Count;
                Dortgen(new Vector3(yer.x - sag.x, 0.12f - b, yer.y - sag.y), new Vector3(yer.x + sag.x, 0.12f - b, yer.y + sag.y),
                    new Vector3(yer.x - sag.x, 0.12f + b, yer.y - sag.y), new Vector3(yer.x + sag.x, 0.12f + b, yer.y + sag.y), Color.white, s, s);
                if (yon < 0) _ucgen.Reverse(ilk, 6);      // aynalanınca yüzü ters döner
            }
            if (_v.Count > 0) Bitir("Oklar", v, OkDokusu(), 0f, true);      // arkadan bakınca ters yönü gösteriyordu
        }

        /// <summary>Yol kenarından sık geçen küçük bayraklar: hız hissini en çok bu verir.</summary>
        void Bayraklar(Pist p, Varliklar v)
        {
            Color[] renk = { Ayarlar.KenarTasi, Ayarlar.Altin, Color.white };
            int n = Mathf.FloorToInt(p.Boy / Ayarlar.BayrakAralik), sira = 0;
            const float h = Ayarlar.BayrakBoy, e = 0.003f;
            for (int k = 0; k < n; k++)
            {
                float s = (k + 0.5f) * p.Boy / n;
                int i = p.Sar(Mathf.RoundToInt(s / p.Adim));
                if (p.Duz != null && (p.Duz.Parca(s) != 0 || Vector2.Distance(p.Orta[i], p.Duz.A) < 0.65f || Vector2.Distance(p.Orta[i], p.Duz.B) < 0.65f)) continue;
                foreach (int yan in new[] { -1, 1 })
                {
                    if (p.Yaricap[i] < Ayarlar.OkYaricap && yan == -p.Yon[i]) continue;      // orada viraj oku var
                    var yer = p.Orta[i] + p.Normal[i] * (yan * Ayarlar.BayrakYan);
                    if (Vector2.Distance(yer, p.Orta[p.EnYakin(yer)]) < Ayarlar.BayrakKolArasi) continue;
                    Vector2 d = p.Normal[i] * yan, t = p.Teget[i];
                    foreach (var y in new[] { d * e, t * e })
                        Dortgen(new Vector3(yer.x - y.x, 0f, yer.y - y.y), new Vector3(yer.x + y.x, 0f, yer.y + y.y), new Vector3(yer.x - y.x, h, yer.y - y.y), new Vector3(yer.x + y.x, h, yer.y + y.y), Ayarlar.Renk(0xE9ECF2), s, s);
                    var uc = new Vector3(yer.x + d.x * 0.065f, h - 0.025f, yer.y + d.y * 0.065f);
                    Dortgen(new Vector3(yer.x, h - 0.05f, yer.y), uc, new Vector3(yer.x, h, yer.y), uc, renk[sira++ % 3], s, s);
                }
            }
            if (_v.Count > 0) Bitir("Bayraklar", v, null, 0f);
        }

        /// <summary>Pist boyunca sıralı akan neon enerji kemerleri.</summary>
        void IsikKemerleri(Pist p, Varliklar v)
        {
            const int dilim = 20;
            const float xYari = 0.34f, yuk = 0.34f, en = 0.015f;
            var verts = new List<Vector3>((dilim + 1) * 2);
            var cols = new List<Color>((dilim + 1) * 2);
            var uvs = new List<Vector2>((dilim + 1) * 2);
            var tris = new List<int>(dilim * 6);
            for (int i = 0; i <= dilim; i++)
            {
                float u = i / (float)dilim;
                float a = u * Mathf.PI;
                Vector3 merkez = new Vector3(Mathf.Cos(a) * xYari, Mathf.Sin(a) * yuk, 0f);
                verts.Add(merkez + Vector3.back * (en * 0.5f));
                verts.Add(merkez + Vector3.forward * (en * 0.5f));
                cols.Add(Color.white); cols.Add(Color.white);
                uvs.Add(new Vector2(u, 0f)); uvs.Add(new Vector2(u, 1f));
                if (i == dilim) break;
                int q = i * 2;
                tris.Add(q); tris.Add(q + 1); tris.Add(q + 2);
                tris.Add(q + 2); tris.Add(q + 1); tris.Add(q + 3);
            }
            var mesh = new Mesh { name = "NeonKemerMesh" };
            mesh.SetVertices(verts); mesh.SetColors(cols); mesh.SetUVs(0, uvs); mesh.SetTriangles(tris, 0);

            int adet = Mathf.Max(2, Mathf.FloorToInt(p.Boy / 2.4f));
            for (int i = 0; i < adet; i++)
            {
                float s = (i + 0.5f) * (p.Boy / adet);
                if (p.Duz != null)
                {
                    float kol = p.Duz.KolAralik(true).son - 0.8f;      // kemerler yalnız gidiş kolunda, uçlara girmez
                    adet = Mathf.Max(1, Mathf.FloorToInt(kol / 1.2f)); if (i >= adet) break;
                    s = Mathf.Lerp(0.55f, kol, (i + 0.5f) / adet);
                }
                else if (s < 0.85f || s > p.Boy - 0.85f) continue;
                var mat = new Material(v.parcacik) { renderQueue = 3003 };
                mat.SetColor("_Renk", new Color(Ayarlar.Nitro.r, Ayarlar.Nitro.g, Ayarlar.Nitro.b, 0.35f));
                var yer = p.OrtaS(s);
                var go = Bicim.Nesne("IsikKemer_" + i, transform, mesh, mat);
                go.transform.SetPositionAndRotation(new Vector3(yer.x, 0f, yer.y), Quaternion.Euler(0f, p.YawS(s), 0f));
                _isikKemer.Add((go.transform, mat, s));
            }
        }

        /// <summary>Damalı kemer: başlangıç çizgisi ve keşif turunun kapısı. Üstünde dönen altın elmas, F1 ışıkları ve flamalar.</summary>
        public static Transform KemerKur(Vector2 yer, float yaw, Varliklar v, Transform ust)
        {
            var kok = new GameObject("Kemer").transform;
            kok.SetParent(ust, false);
            kok.SetPositionAndRotation(new Vector3(yer.x, 0f, yer.y), Quaternion.Euler(0f, yaw, 0f));
            const float x = Ayarlar.PistYarim + Ayarlar.TasEn + 0.03f, h = Ayarlar.KemerBoy;
            var elmasMesh = Bicim.Dondur(new[] { new Vector2(0.001f, -0.048f), new Vector2(0.030f, 0f), new Vector2(0.001f, 0.048f) }, 6);
            var halkaMesh = Bicim.Dondur(new[] { new Vector2(0.036f, -0.007f), new Vector2(0.048f, -0.007f), new Vector2(0.048f, 0.007f), new Vector2(0.036f, 0.007f) }, 16);
            var altinMat = Bicim.Toon(v, Ayarlar.Altin);
            altinMat.SetFloat("_KonturKalinlik", 0.0012f);
            var cyanMat = Bicim.Toon(v, Ayarlar.Nitro);
            cyanMat.SetFloat("_KonturKalinlik", 0.0010f);
            var flamaListe = new List<Transform>();
            foreach (int yan in new[] { -1, 1 })
            {
                Parca(kok, PrimitiveType.Cylinder, v, Ayarlar.KenarTasi, null, new Vector3(yan * x, h * 0.5f, 0f), new Vector3(0.032f, h * 0.5f, 0.032f));
                var tepe = new GameObject("KemerTepe").transform;
                tepe.SetParent(kok, false);
                tepe.localPosition = new Vector3(yan * x, h + 0.038f, 0f);
                Bicim.Nesne("Elmas", tepe, elmasMesh, altinMat);
                Bicim.Nesne("Halka", tepe, halkaMesh, cyanMat).transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
                tepe.gameObject.AddComponent<YavasDon>();

                var flama = new GameObject("KemerFlama").transform;
                flama.SetParent(kok, false);
                flama.localPosition = new Vector3(yan * (x + 0.02f), h - 0.02f, 0f);
                Parca(flama, PrimitiveType.Cube, v, yan < 0 ? Ayarlar.Nitro : Ayarlar.Altin, null, new Vector3(yan * 0.048f, 0.02f, 0f), new Vector3(0.088f, 0.046f, 0.008f));
                flamaListe.Add(flama);
            }
            Parca(kok, PrimitiveType.Cube, v, Color.white, DamaDokusu(), new Vector3(0f, 0.325f, 0f), new Vector3(x * 2f, 0.085f, 0.008f));

            // 3 adet F1 başlangıç ışığı
            var isikMat = new Material[3];
            float[] lx = { -0.11f, 0f, 0.11f };
            for (int i = 0; i < 3; i++)
            {
                var lGo = Parca(kok, PrimitiveType.Sphere, v, Ayarlar.Nitro, null, new Vector3(lx[i], 0.27f, 0.01f), Vector3.one * 0.038f);
                var lm = lGo.GetComponent<Renderer>().sharedMaterial;
                lm.SetFloat("_KonturKalinlik", 0.0008f);
                isikMat[i] = lm;
            }
            var g = kok.gameObject.AddComponent<GantryCanli>();
            g.Isiklar = isikMat;
            g.Flamalar = flamaListe.ToArray();
            return kok;
        }

        sealed class GantryCanli : MonoBehaviour
        {
            public Material[] Isiklar;
            public Transform[] Flamalar;
            void Update()
            {
                float t = Time.time;
                if (Isiklar != null)
                {
                    for (int i = 0; i < Isiklar.Length; i++)
                    {
                        if (Isiklar[i] == null) continue;
                        float dalga = Mathf.Sin(t * 5.2f - i * 1.15f) * 0.5f + 0.5f;
                        Isiklar[i].SetColor("_Renk", Color.Lerp(Ayarlar.Nitro, Ayarlar.Altin, dalga));
                        Isiklar[i].SetFloat("_Parlama", 0.18f + dalga * 0.55f);
                    }
                }
                if (Flamalar != null)
                {
                    for (int i = 0; i < Flamalar.Length; i++)
                        if (Flamalar[i] != null)
                            Flamalar[i].localRotation = Quaternion.Euler(0f, Mathf.Sin(t * 6.5f + i * 1.7f) * 18f, Mathf.Sin(t * 8.2f + i * 1.3f) * 10f);
                }
            }
        }

        sealed class YavasDon : MonoBehaviour
        {
            void Update() => transform.Rotate(Vector3.up, 110f * Time.deltaTime, Space.World);
        }

        public static GameObject Parca(Transform ust, PrimitiveType tur, Varliklar v, Color renk, Texture2D doku, Vector3 yer, Vector3 olcek)
        {
            var g = GameObject.CreatePrimitive(tur);
            Destroy(g.GetComponent<Collider>());
            g.transform.SetParent(ust, false);
            g.transform.localPosition = yer; g.transform.localScale = olcek;
            var m = new Material(v.toon);
            m.SetColor("_Renk", renk);
            if (doku != null) m.SetTexture("_BaseMap", doku);
            g.GetComponent<Renderer>().sharedMaterial = m;
            return g;
        }

        static Texture2D DamaDokusu()
        {
            var t = new Texture2D(16, 3, TextureFormat.RGBA32, false) { filterMode = FilterMode.Point, wrapMode = TextureWrapMode.Clamp };
            for (int x = 0; x < 16; x++) for (int y = 0; y < 3; y++) t.SetPixel(x, y, (x + y) % 2 == 0 ? Color.white : Ayarlar.Kontur);
            t.Apply();
            return t;
        }

        /// <summary>Yuvarlak köşeli beyaz kare üstünde sağa bakan kırmızı ok.</summary>
        static Texture2D OkDokusu()
        {
            const int b = 128;
            var t = new Texture2D(b, b, TextureFormat.RGBA32, true) { wrapMode = TextureWrapMode.Clamp };
            for (int y = 0; y < b; y++)
                for (int x = 0; x < b; x++)
                {
                    var q = new Vector2(x + 0.5f, y + 0.5f);
                    var k = new Vector2(Mathf.Max(0f, Mathf.Abs(q.x - 64f) - 38f), Mathf.Max(0f, Mathf.Abs(q.y - 64f) - 38f));
                    float ok = Mathf.Min(Uzaklik(q, new Vector2(46, 30), new Vector2(84, 64)), Uzaklik(q, new Vector2(84, 64), new Vector2(46, 98)));
                    Color c = Color.Lerp(Color.white, Ayarlar.AnaDugme, Mathf.Clamp01(13.5f - ok));
                    c.a = Mathf.Clamp01(22.5f - k.magnitude);
                    t.SetPixel(x, y, c);
                }
            t.Apply();
            return t;
        }

        static float Uzaklik(Vector2 p, Vector2 a, Vector2 b)
        {
            var d = b - a;
            return Vector2.Distance(p, a + d * Mathf.Clamp01(Vector2.Dot(p - a, d) / d.sqrMagnitude));
        }
    }
}
