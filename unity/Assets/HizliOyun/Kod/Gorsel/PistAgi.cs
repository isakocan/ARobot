using System.Collections.Generic;
using UnityEngine;

namespace HizliOyun
{
    /// <summary>Pistin görüntüsü: yol, kenar taşı ve orta çizgi tek ağda, viraj okları ikinci ağda, başlangıç kemeri ayrı nesne.</summary>
    public sealed class PistAgi : MonoBehaviour
    {
        static readonly int Solma = Shader.PropertyToID("_HizliSolma"), Kalkis = Shader.PropertyToID("_HizliKalkis"), Gorunur = Shader.PropertyToID("_HizliGorunur");
        Transform _kemer;
        float _boy;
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
            a._kemer = KemerKur(p.Orta[0], p.YawS(0f), v, a.transform);
            a._boy = p.Boy;
            Shader.SetGlobalTexture(Gorunur, Texture2D.whiteTexture);
            a.Kalk(p.Boy + 1f);
            return a;
        }

        /// <summary>Pist başlangıçtan ileri doğru yerden kalkar. Verilen metreye kadar olan bölüm ayaktadır.</summary>
        public void Kalk(float metre)
        {
            Shader.SetGlobalVector(Kalkis, new Vector4(metre, _boy));
            _kemer.localScale = new Vector3(1f, Mathf.Clamp(metre * 1.5f, 0.001f, 1f), 1f);
        }

        public static void SolmaAyarla(float bas, float son) => Shader.SetGlobalVector(Solma, new Vector4(bas, son));

        void Yol(Pist p, Varliklar v)
        {
            const float y = Ayarlar.PistYarim, t = Ayarlar.TasEn, h = Ayarlar.TasBoy;
            Color yol = Ayarlar.Yol; yol.a = 0.88f;
            Color golgeIc = new Color(0f, 0f, 0f, 0.30f), golgeDis = new Color(0f, 0f, 0f, 0f);
            for (int i = 0; i < p.N; i++) Dilim(p, i, -y, y, 0.001f, 0.001f, yol);
            for (int i = 0; i < p.N; i++) if (i % 10 < 4) Dilim(p, i, -0.008f, 0.008f, 0.003f, 0.003f, Ayarlar.OrtaCizgi);
            for (int i = 0; i < p.N; i++)
            {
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
        void Dilim(Pist p, int i, float ic, float dis, float yIc, float yDis, Color c)
        {
            int j = p.Sar(i + 1);
            Dortgen(Uc(p, i, ic, yIc), Uc(p, i, dis, yDis), Uc(p, j, ic, yIc), Uc(p, j, dis, yDis), c, i * p.Adim, (i + 1) * p.Adim);
        }

        static Vector3 Uc(Pist p, int i, float d, float y) { var q = p.Orta[i] + p.Normal[i] * d; return new Vector3(q.x, y, q.y); }

        void Dortgen(Vector3 a, Vector3 b, Vector3 c, Vector3 d, Color renk, float s0, float s1)
        {
            int n = _v.Count; Color32 r = renk;
            _v.Add(a); _v.Add(b); _v.Add(c); _v.Add(d);
            for (int k = 0; k < 4; k++) { _c.Add(r); _uv.Add(new Vector2(k & 1, k >> 1)); _yol.Add(new Vector2(k < 2 ? s0 : s1, 0f)); }
            _ucgen.Add(n); _ucgen.Add(n + 2); _ucgen.Add(n + 1); _ucgen.Add(n + 1); _ucgen.Add(n + 2); _ucgen.Add(n + 3);
        }

        void Bitir(string ad, Varliklar v, Texture2D doku, float dalga)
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
            g.GetComponent<MeshRenderer>().sharedMaterial = mat;
        }

        void Oklar(Pist p, Varliklar v)
        {
            float son = -1f;
            const float b = Ayarlar.OkBoy * 0.5f;
            for (int i = 0; i < p.N; i++)
            {
                float s = i * p.Adim;
                if (p.Yaricap[i] >= Ayarlar.OkYaricap || (son >= 0f && s - son < Ayarlar.OkAralik)) continue;
                son = s;
                int yon = p.Yon[i];
                var yer = p.Orta[i] - p.Normal[i] * (yon * (Ayarlar.PistYarim + 0.12f));     // virajın dışında
                var bakis = (yer - p.OrtaS(s - 0.8f)).normalized;                            // yaklaşan sürücüye dönük
                var sag = new Vector2(bakis.y, -bakis.x) * (b * yon);                        // sola dönüşte ok aynalanır
                Dortgen(new Vector3(yer.x - sag.x, 0.12f - b, yer.y - sag.y), new Vector3(yer.x + sag.x, 0.12f - b, yer.y + sag.y),
                    new Vector3(yer.x - sag.x, 0.12f + b, yer.y - sag.y), new Vector3(yer.x + sag.x, 0.12f + b, yer.y + sag.y), Color.white, s, s);
            }
            if (_v.Count > 0) Bitir("Oklar", v, OkDokusu(), 0f);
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

        /// <summary>Damalı kemer: başlangıç çizgisi ve keşif turunun kapısı. Üstünde dönen altın elmas ve ışık halkaları.</summary>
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
            foreach (int yan in new[] { -1, 1 })
            {
                Parca(kok, PrimitiveType.Cylinder, v, Ayarlar.KenarTasi, null, new Vector3(yan * x, h * 0.5f, 0f), new Vector3(0.032f, h * 0.5f, 0.032f));
                var tepe = new GameObject("KemerTepe").transform;
                tepe.SetParent(kok, false);
                tepe.localPosition = new Vector3(yan * x, h + 0.038f, 0f);
                Bicim.Nesne("Elmas", tepe, elmasMesh, altinMat);
                Bicim.Nesne("Halka", tepe, halkaMesh, cyanMat).transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
                tepe.gameObject.AddComponent<YavasDon>();
            }
            Parca(kok, PrimitiveType.Cube, v, Color.white, DamaDokusu(), new Vector3(0f, 0.325f, 0f), new Vector3(x * 2f, 0.085f, 0.008f));
            return kok;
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
