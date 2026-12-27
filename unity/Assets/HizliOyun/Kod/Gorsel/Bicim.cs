using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Animations;
using UnityEngine.Playables;

namespace HizliOyun
{
    /// <summary>Kodla kurulan küçük biçimler: altın, koni, yağ lekesi, temas gölgesi.</summary>
    public static class Bicim
    {
        static Mesh _kare;

        /// <summary>(yarıçap, yükseklik) çizgisini dikey eksende döndürür. Kırık kenar için noktalar ikilenir.</summary>
        public static Mesh Dondur(Vector2[] p, int dilim)
        {
            var v = new List<Vector3>(); var n = new List<Vector3>(); var uv = new List<Vector2>(); var u = new List<int>();
            for (int k = 0; k + 1 < p.Length; k++)
            {
                Vector2 a = p[k], b = p[k + 1], t = (b - a).normalized;
                int bas = v.Count;
                for (int i = 0; i <= dilim; i++)
                {
                    float o = i * Mathf.PI * 2f / dilim, c = Mathf.Cos(o), s = Mathf.Sin(o);
                    var normal = new Vector3(c * t.y, -t.x, s * t.y);
                    v.Add(new Vector3(c * a.x, a.y, s * a.x)); v.Add(new Vector3(c * b.x, b.y, s * b.x));
                    n.Add(normal); n.Add(normal);
                    uv.Add(new Vector2((float)i / dilim, (float)k / (p.Length - 1))); uv.Add(new Vector2((float)i / dilim, (k + 1f) / (p.Length - 1)));
                    if (i == dilim) break;
                    int q = bas + i * 2;
                    u.Add(q); u.Add(q + 1); u.Add(q + 2); u.Add(q + 2); u.Add(q + 1); u.Add(q + 3);
                }
            }
            var m = new Mesh();
            m.SetVertices(v); m.SetNormals(n); m.SetUVs(0, uv); m.SetTriangles(u, 0);
            return m;
        }

        /// <summary>Kenarları yuvarlatılmış birim küp. Her yüz dokunun tamamını gösterir.</summary>
        /// <param name="r">köşe yarıçapı, 0..0.5</param>
        public static Mesh YuvarlakKutu(float r)
        {
            const int n = 9; var v = new List<Vector3>(); var nr = new List<Vector3>(); var uv = new List<Vector2>(); var u = new List<int>(); float ic = 0.5f - r;
            var yon = new[] { Vector3.forward, Vector3.back, Vector3.right, Vector3.left, Vector3.up, Vector3.down };
            foreach (var d in yon)
            {
                var y = Mathf.Abs(d.y) > 0.5f ? Vector3.forward : Vector3.up; var x = Vector3.Cross(y, -d); int bas = v.Count;
                for (int j = 0; j < n; j++)
                    for (int i = 0; i < n; i++)
                    {
                        // köşelerde sık, ortada seyrek noktalar: yuvarlaklık düzgün görünür
                        float K(int k) { float q = k / (n - 1f) * 2f - 1f, w = Mathf.Abs(q); return Mathf.Sign(q) * (w < 0.26f ? w / 0.26f * ic : ic + r * Mathf.Tan((w - 0.26f) / 0.74f * Mathf.PI * 0.25f)); }
                        var p = d * 0.5f + x * K(i) + y * K(j); var c = new Vector3(Mathf.Clamp(p.x, -ic, ic), Mathf.Clamp(p.y, -ic, ic), Mathf.Clamp(p.z, -ic, ic)); var m = (p - c).normalized;
                        v.Add(c + m * r); nr.Add(m); uv.Add(new Vector2(K(i) + 0.5f, K(j) + 0.5f));
                    }
                for (int j = 0; j < n - 1; j++) for (int i = 0; i < n - 1; i++) { int q = bas + j * n + i; u.Add(q); u.Add(q + n); u.Add(q + 1); u.Add(q + 1); u.Add(q + n); u.Add(q + n + 1); }
            }
            var a = new Mesh(); a.SetVertices(v); a.SetNormals(nr); a.SetUVs(0, uv); a.SetTriangles(u, 0); return a;
        }

        public static GameObject Nesne(string ad, Transform ust, Mesh m, Material mat)
        {
            var g = new GameObject(ad, typeof(MeshFilter), typeof(MeshRenderer));
            g.transform.SetParent(ust, false);
            g.GetComponent<MeshFilter>().sharedMesh = m;
            var r = g.GetComponent<MeshRenderer>();
            r.sharedMaterial = mat;
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            return g;
        }

        public static Material Toon(Varliklar v, Color renk)
        {
            var m = new Material(v.toon);
            m.SetColor("_Renk", renk);
            return m;
        }

        /// <summary>Yerde yatan birim kare.</summary>
        public static Mesh Kare()
        {
            if (_kare != null) return _kare;
            _kare = new Mesh
            {
                vertices = new[] { new Vector3(-0.5f, 0, -0.5f), new Vector3(0.5f, 0, -0.5f), new Vector3(-0.5f, 0, 0.5f), new Vector3(0.5f, 0, 0.5f) },
                uv = new[] { Vector2.zero, Vector2.right, Vector2.up, Vector2.one },
                normals = new[] { Vector3.up, Vector3.up, Vector3.up, Vector3.up },
                triangles = new[] { 0, 2, 1, 1, 2, 3 },
            };
            return _kare;
        }

        public static Transform Golge(Varliklar v, Transform ust, float en, float boy)
        {
            var m = new Material(v.temasGolgesi) { renderQueue = 2995 };
            var t = Nesne("Golge", ust, Kare(), m).transform;
            t.localPosition = new Vector3(0f, 0.004f, 0f);
            t.localScale = new Vector3(en, 1f, boy);
            return t;
        }
    }

    /// <summary>Hareketli yaratık: istenen boyda kurulur, kısa adla hareket oynatır.</summary>
    public sealed class YaratikModeli : MonoBehaviour
    {
        Varliklar.YaratikVarligi _v;
        PlayableGraph _graf;
        Animator _an;
        string _simdi;

        public static YaratikModeli Kur(Varliklar v, string ad, Transform ust, float boy)
        {
            var kok = new GameObject(ad).transform;
            var y = kok.gameObject.AddComponent<YaratikModeli>();
            y._v = v.Yaratik(ad);
            var g = v.Kur(y._v.model, y._v.doku, kok);
            var rs = g.GetComponentsInChildren<Renderer>();
            foreach (var r in rs) r.sharedMaterial.SetColor("_Renk", Color.white * 1.4f);
            var b = rs[0].bounds;
            foreach (var r in rs) b.Encapsulate(r.bounds);
            float o = boy / Mathf.Max(1e-4f, b.size.y);
            g.transform.localScale *= o;
            g.transform.localPosition = new Vector3(-b.center.x, -b.min.y, -b.center.z) * o;
            if (!g.TryGetComponent(out y._an)) y._an = g.AddComponent<Animator>();
            kok.SetParent(ust, false);
            y.Oynat("Idle");
            return y;
        }

        public void Oynat(string klip)
        {
            if (_simdi == klip) return;
            _simdi = klip;
            var k = _v.Klip(klip);
            if (k == null) return;
            if (_graf.IsValid()) _graf.Destroy();
            AnimationPlayableUtilities.PlayClip(_an, k, out _graf);
        }

        void OnDestroy() { if (_graf.IsValid()) _graf.Destroy(); }
    }
}
