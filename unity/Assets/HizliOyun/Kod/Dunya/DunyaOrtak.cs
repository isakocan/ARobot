using System.Collections.Generic;
using System.Threading.Tasks;
using UnityEngine;
using UnityEngine.Rendering;

namespace HizliOyun
{
    /// <summary>Son turun dünyası. Sırası oyuncunun yarış sayısından gelir: ilk yarış hep gece şehri.</summary>
    public enum DunyaTuru { Sehir, Uzay, Deniz, Lav }

    /// <summary>Çayırın ve son turun dünyalarının ortak malzemeleri, ağları ve gürültü dokusu.</summary>
    public static class DunyaOrtak
    {
        static Varliklar _v; static Mesh _kup, _top, _dik; static Task<Color32[]> _is; static Texture2D _gur;
        static readonly int GurAdi = Shader.PropertyToID("_DunyaGur");

        public static void Kur(Varliklar v) { _v = v; if (_gur == null && _is == null) _is = Task.Run(Gurultu); }

        /// <summary>Gürültü dokusu arka planda hazırlanır, bitince bir kez yüklenir.</summary>
        public static void Guncelle()
        {
            if (_is == null || !_is.IsCompleted) return;
            _gur = new Texture2D(256, 256, TextureFormat.RGBA32, true, true) { name = "DunyaGurultu", wrapMode = TextureWrapMode.Repeat, filterMode = FilterMode.Trilinear };
            _gur.SetPixels32(_is.Result); _gur.Apply(true, true); _is = null; Shader.SetGlobalTexture(GurAdi, _gur);
        }

        /// <summary>r: 32 hücreli gürültü, g: katmanlı gürültü, b: levha çatlağına uzaklık, a: levhanın numarası. Hepsi döşenir.</summary>
        static Color32[] Gurultu()
        {
            const int B = 256; var r = new System.Random(4711); var c = new Color32[B * B];
            float[] Sayi(int n) { var a = new float[n * n]; for (int i = 0; i < a.Length; i++) a[i] = (float)r.NextDouble(); return a; }
            var k = new[] { Sayi(32), Sayi(8), Sayi(16), Sayi(32), Sayi(64) }; var boy = new[] { 32, 8, 16, 32, 64 }; var nx = Sayi(8); var ny = Sayi(8); var no = Sayi(8);
            float Oku(int q, float x, float y)
            {
                int n = boy[q]; x *= n / (float)B; y *= n / (float)B; int a = (int)x, b = (int)y; float u = x - a, w = y - b; u *= u * (3f - 2f * u); w *= w * (3f - 2f * w); int a1 = (a + 1) % n, b1 = (b + 1) % n; var d = k[q];
                return Mathf.Lerp(Mathf.Lerp(d[b * n + a], d[b * n + a1], u), Mathf.Lerp(d[b1 * n + a], d[b1 * n + a1], u), w);
            }
            for (int y = 0; y < B; y++)
                for (int x = 0; x < B; x++)
                {
                    float f = 0f, g = 0.5f; for (int q = 1; q < 5; q++, g *= 0.5f) f += g * Oku(q, x, y);
                    float hx = x / 32f, hy = y / 32f, d1 = 9f, d2 = 9f, en = 0f; int cx = (int)hx, cy = (int)hy;
                    for (int j = -1; j <= 1; j++) for (int i = -1; i <= 1; i++)
                        {
                            int s = (cy + j + 8) % 8 * 8 + (cx + i + 8) % 8; float ux = cx + i + 0.1f + 0.8f * nx[s] - hx, uy = cy + j + 0.1f + 0.8f * ny[s] - hy, u = Mathf.Sqrt(ux * ux + uy * uy);
                            if (u < d1) { d2 = d1; d1 = u; en = no[s]; } else if (u < d2) d2 = u;
                        }
                    c[y * B + x] = new Color(Oku(0, x, y), f, Mathf.Clamp01(d2 - d1), en);
                }
            return c;
        }

        // ---------------------------------------------------------------- malzeme
        /// <summary>Yerine otururken hafifçe taşan büyüme, 0..1.</summary>
        public static float Tasan(float u) { u = Mathf.Clamp01(u) - 1f; return 1f + 2.2f * u * u * u + 1.2f * u * u; }

        public static Material Boya(Color renk, float yansi, float isik = 0f)
        {
            var m = new Material(_v.dunyaBoya); m.SetColor("_Renk", renk); m.SetFloat("_Yansi", yansi); m.SetFloat("_Isik", isik); return m;
        }

        /// <summary>Aynı malzemenin ıslak yoldaki baş aşağı görüntüsü.</summary>
        public static Material Ayna(Material m)
        {
            var a = new Material(m) { renderQueue = 2990 }; a.SetFloat("_Ayna", 1f); a.SetFloat("_Kay", (float)BlendMode.One); a.SetFloat("_Hed", (float)BlendMode.OneMinusSrcAlpha); a.SetFloat("_Yuz", (float)CullMode.Front); return a;
        }

        /// <summary>Yumuşak ışık lekesi.</summary>
        public static Material Isilti(Color c, float a, int sira = 2992)
        {
            var m = new Material(_v.parcacik) { renderQueue = sira }; m.SetTexture("_BaseMap", Arac.IsikDokusu()); c.a = a; m.SetColor("_Renk", c); return m;
        }

        // ---------------------------------------------------------------- ağlar
        public static Mesh Kup
        {
            get
            {
                if (_kup != null) return _kup; var v = new List<Vector3>(); var n = new List<Vector3>(); var u = new List<int>();
                foreach (var y in new[] { Vector3.up, Vector3.down, Vector3.left, Vector3.right, Vector3.forward, Vector3.back })
                {
                    var a = Mathf.Abs(y.y) > 0.5f ? Vector3.right : Vector3.up; var b = Vector3.Cross(y, a); int i = v.Count;
                    v.Add((y - a - b) * 0.5f); v.Add((y + a - b) * 0.5f); v.Add((y + a + b) * 0.5f); v.Add((y - a + b) * 0.5f); for (int k = 0; k < 4; k++) n.Add(y); u.AddRange(new[] { i, i + 1, i + 2, i, i + 2, i + 3 });
                }
                _kup = new Mesh { name = "Kup" }; _kup.SetVertices(v); _kup.SetNormals(n); _kup.SetTriangles(u, 0); _kup.RecalculateBounds(); return _kup;
            }
        }

        /// <summary>Çapı 1 olan az üçgenli küre.</summary>
        public static Mesh Top
        {
            get
            {
                if (_top != null) return _top; var p = new Vector2[9]; for (int i = 0; i < 9; i++) { float a = Mathf.PI * (i / 8f - 0.5f); p[i] = new Vector2(Mathf.Max(0.0005f, Mathf.Cos(a) * 0.5f), Mathf.Sin(a) * 0.5f); }
                _top = Bicim.Dondur(p, 16); return _top;
            }
        }

        /// <summary>Tabanı yerde, eni ve boyu 1 olan dik yüzey.</summary>
        public static Mesh Dik => _dik != null ? _dik : _dik = new Mesh { vertices = new[] { new Vector3(-0.5f, 0f), new Vector3(0.5f, 0f), new Vector3(-0.5f, 1f), new Vector3(0.5f, 1f) }, uv = new[] { Vector2.zero, Vector2.right, Vector2.up, Vector2.one }, triangles = new[] { 0, 2, 1, 1, 2, 3 } };

        public static Mesh Yildiz()
        {
            var v = new List<Vector3>(); var u = new List<int>(); const float ka = 0.16f; var n = new Vector3[10];
            for (int i = 0; i < 10; i++) { float a = i * Mathf.PI / 5f, r = i % 2 == 0 ? 0.5f : 0.235f; n[i] = new Vector3(Mathf.Sin(a) * r, Mathf.Cos(a) * r, 0f); }
            void Uc(Vector3 a, Vector3 b, Vector3 c) { int q = v.Count; v.Add(a); v.Add(b); v.Add(c); u.Add(q); u.Add(q + 1); u.Add(q + 2); }
            for (int i = 0; i < 10; i++) { Vector3 a = n[i], b = n[(i + 1) % 10]; Uc(new Vector3(0, 0, -ka), a, b); Uc(new Vector3(0, 0, ka), b, a); }
            var m = new Mesh { vertices = v.ToArray(), triangles = u.ToArray() }; m.RecalculateNormals(); m.RecalculateBounds(); return m;
        }

        public static Mesh Kaya(int tohum, float puruz)
        {
            var m = Object.Instantiate(Top); var v = m.vertices; float o = tohum * 7.3f;
            for (int i = 0; i < v.Length; i++) { var p = v[i] * 3.1f; float h = Mathf.PerlinNoise(p.x + o, p.y + p.z * 1.7f) + 0.5f * Mathf.PerlinNoise(p.z * 2.3f + o, p.x * 2.1f - p.y); v[i] *= 1f + (h - 0.75f) * puruz; }
            m.vertices = v; m.RecalculateNormals(); m.RecalculateBounds(); return m;
        }

        public static Mesh Yelkenli(out Mesh yelken)
        {
            Vector3 A(float x, float y, float z) => new Vector3(x, y, z);
            var v = new List<Vector3>(); var u = new List<int>(); void Uc(Vector3 a, Vector3 b, Vector3 c) { int q = v.Count; v.Add(a); v.Add(b); v.Add(c); u.Add(q); u.Add(q + 1); u.Add(q + 2); }
            void Dort(Vector3 a, Vector3 b, Vector3 c, Vector3 d) { Uc(a, b, c); Uc(a, c, d); }
            Vector3 b0 = A(-.10f, 0, -.42f), b1 = A(.10f, 0, -.42f), b2 = A(0, 0, .34f), t0 = A(-.19f, .17f, -.48f), t1 = A(.19f, .17f, -.48f), o0 = A(-.20f, .17f, .10f), o1 = A(.20f, .17f, .10f), t2 = A(0, .20f, .56f), k0 = A(-.12f, 0, .05f), k1 = A(.12f, 0, .05f);
            Dort(b0, t0, t1, b1); Dort(t0, b0, k0, o0); Dort(b1, t1, o1, k1); Uc(o0, k0, b2); Uc(o0, b2, t2); Uc(k1, o1, b2); Uc(o1, t2, b2); Dort(t0, o0, o1, t1); Uc(o0, t2, o1);
            var g = new Mesh { vertices = v.ToArray(), triangles = u.ToArray() }; g.RecalculateNormals(); g.RecalculateBounds(); v.Clear(); u.Clear();
            Vector3 d = A(0, .20f, .06f), tp = A(0, 1.05f, .04f), ar = A(.10f, .26f, -.44f), on = A(-.06f, .26f, .48f); Uc(d, tp, ar); Uc(d, ar, tp); Uc(d + A(0, .02f, .02f), on, tp * .94f); Uc(d + A(0, .02f, .02f), tp * .94f, on);
            yelken = new Mesh { vertices = v.ToArray(), triangles = u.ToArray() }; yelken.RecalculateNormals(); yelken.RecalculateBounds(); return g;
        }

        /// <summary>Devin çevresindeki köpük ya da kor halkası.</summary>
        public static Texture2D Halka()
        {
            const int b = 192; var t = new Texture2D(b, b, TextureFormat.RGBA32, true) { wrapMode = TextureWrapMode.Clamp }; var c = new Color[b * b];
            for (int y = 0; y < b; y++) for (int x = 0; x < b; x++) { float u = (x - 95.5f) / 95.5f, v = (y - 95.5f) / 95.5f, r = Mathf.Sqrt(u * u + v * v), a = Mathf.Atan2(v, u), k = 0.76f + 0.05f * Mathf.Sin(a * 5f) + 0.035f * Mathf.Sin(a * 9f + 1.3f); c[y * b + x] = new Color(1f, 1f, 1f, Mathf.Clamp01(1f - Mathf.Abs(r - k) / (r < k ? 0.20f : 0.07f)) * Mathf.Clamp01((1f - r) * 12f)); }
            t.SetPixels(c); t.Apply(); return t;
        }
    }

    /// <summary>Parçaları malzemesine göre tek ağda birleştirir: tabela, rampa ve helikopter telefonda birkaç çizimle geçer.</summary>
    public sealed class Yapi
    {
        readonly List<Material> _m = new List<Material>(); readonly List<List<CombineInstance>> _p = new List<List<CombineInstance>>();
        public void Ekle(Mesh ag, Material mat, Vector3 yer, Vector3 olcek, Quaternion don) => Ekle(ag, mat, Matrix4x4.TRS(yer, don, olcek));
        public void Ekle(Mesh ag, Material mat, Vector3 yer, Vector3 olcek) => Ekle(ag, mat, Matrix4x4.TRS(yer, Quaternion.identity, olcek));
        public void Ekle(Mesh ag, Material mat, Matrix4x4 x)
        {
            int i = _m.IndexOf(mat); if (i < 0) { i = _m.Count; _m.Add(mat); _p.Add(new List<CombineInstance>()); }
            _p[i].Add(new CombineInstance { mesh = ag, transform = x });
        }
        public GameObject Bitir(string ad, Transform ust)
        {
            var alt = new CombineInstance[_m.Count];
            for (int i = 0; i < alt.Length; i++) { var g = new Mesh(); g.CombineMeshes(_p[i].ToArray(), true, true); alt[i] = new CombineInstance { mesh = g, transform = Matrix4x4.identity }; }
            var ag = new Mesh { name = ad }; ag.CombineMeshes(alt, false, false); ag.RecalculateBounds(); foreach (var a in alt) Object.Destroy(a.mesh);
            var o = Bicim.Nesne(ad, ust, ag, _m[0]); o.GetComponent<Renderer>().sharedMaterials = _m.ToArray(); return o;
        }
    }
}
