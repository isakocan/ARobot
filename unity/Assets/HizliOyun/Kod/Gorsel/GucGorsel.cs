using System.Collections.Generic;
using UnityEngine;

namespace HizliOyun
{
    /// <summary>Sürpriz kutusundan çıkan güçlerin simgeleri. Hepsi kodla çizilir.</summary>
    public static class GucSimge
    {
        static readonly Dictionary<string, Sprite> _s = new Dictionary<string, Sprite>();
        static float Cizgi(Vector2 p, Vector2 a, Vector2 b) { var d = b - a; return Vector2.Distance(p, a + d * Mathf.Clamp01(Vector2.Dot(p - a, d) / d.sqrMagnitude)); }

        /// <summary>128'lik karede soru işaretine uzaklık (içerisi eksi).</summary>
        public static float Soru(Vector2 p)
        {
            var o = new Vector2(64f, 80f); var f = p - o; float a = Mathf.Atan2(f.y, f.x) * Mathf.Rad2Deg;      // yay: soldan üstten sağ alta
            float yay = a >= -50f && a <= 180f || a < -170f ? Mathf.Abs(f.magnitude - 17f) : Mathf.Min(Vector2.Distance(p, o + new Vector2(-17f, 0f)), Vector2.Distance(p, o + new Vector2(10.9f, -13f)));
            float sap = Mathf.Min(Cizgi(p, o + new Vector2(10.9f, -13f), new Vector2(64f, 57f)), Cizgi(p, new Vector2(64f, 57f), new Vector2(64f, 49f)));
            return Mathf.Min(Mathf.Min(yay, sap) - 6.8f, Vector2.Distance(p, new Vector2(64f, 32f)) - 8f);
        }

        public static Sprite Al(GucTuru g, string top)
        {
            string ad = g == GucTuru.Top ? "top_" + top : g.ToString();
            if (_s.TryGetValue(ad, out var s) && s != null) return s;
            const int b = 128, k = 2; var c = new Color[b * b]; var tur = TopTuru.Bul(top);
            for (int y = 0; y < b; y++)
                for (int x = 0; x < b; x++)
                {
                    Color t = Color.clear; float al = 0f;
                    for (int i = 0; i < k * k; i++) { var q = Nokta(g, new Vector2(x + (i % k + 0.5f) / k, y + (i / k + 0.5f) / k), tur); t += new Color(q.r * q.a, q.g * q.a, q.b * q.a, 0f); al += q.a; }
                    c[y * b + x] = al > 0f ? new Color(t.r / al, t.g / al, t.b / al, al / (k * k)) : new Color(1f, 1f, 1f, 0f);
                }
            var d = new Texture2D(b, b, TextureFormat.RGBA32, true) { wrapMode = TextureWrapMode.Clamp }; d.SetPixels(c); d.Apply();
            return _s[ad] = Sprite.Create(d, new Rect(0, 0, b, b), Parca.Orta, 100f, 0, SpriteMeshType.FullRect);
        }

        static Color Nokta(GucTuru g, Vector2 p, TopTuru top)
        {
            switch (g)
            {
                case GucTuru.Miknatis:
                {
                    var w = p - new Vector2(64f, 64f); w = new Vector2(w.x * 0.82f + w.y * 0.57f, -w.x * 0.57f + w.y * 0.82f); w.y -= 8f;      // biraz yan yatık
                    float u = w.y > 0f ? Mathf.Abs(w.magnitude - 30f) - 13f : w.y > -46f ? Mathf.Abs(Mathf.Abs(w.x) - 30f) - 13f : 9f;
                    if (u > 4f) return Color.clear; if (u > 0f || w.y < -43f) return Color.white;
                    return w.y < -24f ? Ayarlar.Renk(0xDDE6F2) : Color.Lerp(Ayarlar.Renk(0xE22D3A), Ayarlar.Renk(0xFF7A80), Mathf.Clamp01((4f - Mathf.Abs(u + 9f)) * 0.6f));
                }
                case GucTuru.Kalkan:
                {
                    var w = p - new Vector2(64f, 64f); float r = w.magnitude; if (r > 54f) return Color.clear; if (r > 49f) return Color.white;
                    var c = Color.Lerp(Ayarlar.Renk(0x7FE4FF), Ayarlar.Renk(0x1D8BFF), r / 49f);
                    float kalkan = Mathf.Max(Mathf.Abs(w.x) - 25f, w.y > 0f ? w.y - 28f : new Vector2(w.x * 1.12f, w.y).magnitude - 30f); if (kalkan < 0f) c = kalkan > -5f ? Color.white : w.x < 0f ? Ayarlar.Renk(0xFFFFFF) : Ayarlar.Renk(0xCBEBFF);
                    return c;
                }
                case GucTuru.Turbo:
                {
                    var n = new[] { new Vector2(74, 118), new Vector2(28, 58), new Vector2(58, 58), new Vector2(46, 10), new Vector2(100, 76), new Vector2(68, 76), new Vector2(90, 118) };
                    bool ic = false; float u = 99f; for (int i = 0, j = n.Length - 1; i < n.Length; j = i++) { u = Mathf.Min(u, Cizgi(p, n[i], n[j])); if (n[i].y > p.y != n[j].y > p.y && p.x < (n[j].x - n[i].x) * (p.y - n[i].y) / (n[j].y - n[i].y) + n[i].x) ic = !ic; }
                    return ic && u > 2f ? Color.Lerp(Ayarlar.Renk(0xFF9A1E), Ayarlar.Renk(0xFFE53A), p.y / 118f) : ic || u < 4.5f ? Color.white : Color.clear;
                }
                case GucTuru.Top:
                {
                    var w = (p - new Vector2(64f, 64f)) / 50f; float r = w.sqrMagnitude; if (r > 1.17f) return Color.clear; if (r > 1f) return Color.white;
                    var d = new Vector3(w.x, w.y, -Mathf.Sqrt(1f - r)); var c = top.Renk(Quaternion.Euler(28f, 34f, 12f) * d); float isik = Mathf.Lerp(0.72f, 1.08f, Mathf.Clamp01(0.5f + 0.5f * Vector3.Dot(d, new Vector3(-0.4f, 0.75f, -0.5f)))); return new Color(c.r * isik, c.g * isik, c.b * isik, 1f);
                }
                case GucTuru.Yagmur:
                {
                    foreach (var q in new[] { new Vector3(42f, 42f, 27f), new Vector3(86f, 50f, 27f), new Vector3(62f, 88f, 27f) })
                    {
                        float r = Vector2.Distance(p, q) / q.z; if (r > 1.12f) continue; if (r > 1f) return Color.white;
                        return r > 0.82f ? Ayarlar.Renk(0xF29A00) : r < 0.44f ? Ayarlar.Renk(0xFFF0A0) : Ayarlar.Altin;
                    }
                    return Color.clear;
                }
                default: return new Color(1f, 1f, 1f, Mathf.Clamp01(0.5f - Soru(p)) * 0.55f);
            }
        }
    }

    /// <summary>Oyuncunun gücü dünyada: kalkan balonu, mıknatısın içe çeken halkaları ve öndeki rakibe uçan top.</summary>
    public sealed class GucGorsel : MonoBehaviour
    {
        Transform _balon, _top; readonly Transform[] _halka = new Transform[3]; Material _balonMat, _halkaMat; Varliklar _v; string _topTur; float _balonBoy, _topYas = 9f; Vector3 _topBas, _topSon, _topHiz; bool _topDegdi;
        System.Func<Vector3> _hedef;

        public static GucGorsel Kur(Varliklar v, string top)
        {
            var g = new GameObject("GucGorsel").AddComponent<GucGorsel>(); g._v = v; g._topTur = top;
            var kare = new Mesh { vertices = new[] { new Vector3(-0.5f, -0.5f), new Vector3(0.5f, -0.5f), new Vector3(-0.5f, 0.5f), new Vector3(0.5f, 0.5f) }, uv = new[] { Vector2.zero, Vector2.right, Vector2.up, Vector2.one }, colors = new[] { Color.white, Color.white, Color.white, Color.white }, triangles = new[] { 0, 2, 1, 1, 2, 3 } };
            g._balonMat = new Material(v.parcacik) { renderQueue = 3020 }; g._balonMat.SetTexture("_BaseMap", BalonDokusu());
            g._balon = Bicim.Nesne("Kalkan", g.transform, kare, g._balonMat).transform; g._balon.gameObject.SetActive(false);
            g._halkaMat = new Material(v.parcacik) { renderQueue = 2996 }; g._halkaMat.SetTexture("_BaseMap", HalkaDokusu());
            for (int i = 0; i < 3; i++) { g._halka[i] = Bicim.Nesne("Cekim", g.transform, kare, new Material(g._halkaMat)).transform; g._halka[i].rotation = Quaternion.Euler(90f, 0f, 0f); g._halka[i].gameObject.SetActive(false); }
            return g;
        }

        static Texture2D BalonDokusu()
        {
            const int b = 192; var t = new Texture2D(b, b, TextureFormat.RGBA32, true) { wrapMode = TextureWrapMode.Clamp };
            for (int y = 0; y < b; y++)
                for (int x = 0; x < b; x++)
                {
                    var q = new Vector2((x + 0.5f) / b * 2f - 1f, (y + 0.5f) / b * 2f - 1f); float r = q.magnitude, kenar = Mathf.Pow(Mathf.Clamp01(r / 0.95f), 5f);
                    var c = Color.Lerp(Ayarlar.Renk(0x58CFFF), Color.HSVToRGB(Mathf.Repeat(Mathf.Atan2(q.y, q.x) / 6.2832f + 0.55f, 1f), 0.35f, 1f), kenar * 0.45f);
                    float a = 0.10f + 0.72f * kenar, isik = Mathf.Clamp01(1.5f - 1.5f * new Vector2((q.x + 0.42f) * 0.8f + (q.y - 0.52f) * 0.6f, 0f).magnitude / 0.24f) * Mathf.Clamp01(1.5f - 1.5f * Mathf.Abs(-(q.x + 0.42f) * 0.6f + (q.y - 0.52f) * 0.8f) / 0.09f);
                    c = Color.Lerp(c, Color.white, isik); a = Mathf.Max(a, isik * 0.9f) * Mathf.Clamp01((0.96f - r) * 40f); c.a = a; t.SetPixel(x, y, c);
                }
            t.Apply(); return t;
        }

        static Texture2D HalkaDokusu()
        {
            const int b = 128; var t = new Texture2D(b, b, TextureFormat.RGBA32, true) { wrapMode = TextureWrapMode.Clamp };
            for (int y = 0; y < b; y++) for (int x = 0; x < b; x++) { float r = new Vector2(x - 63.5f, y - 63.5f).magnitude / 63.5f; t.SetPixel(x, y, new Color(1f, 1f, 1f, Mathf.Clamp01(1f - Mathf.Abs(r - 0.88f) / 0.08f))); }
            t.Apply(); return t;
        }

        /// <summary>Top arabadan çıkar, yay çizip rakibe değer, seker.</summary>
        public void TopAt(Vector3 bas, System.Func<Vector3> hedef) { if (_top == null) _top = Top.Gorsel(_v, transform, bas, 0.085f, _topTur); _top.gameObject.SetActive(true); _topBas = bas; _hedef = hedef; _topYas = 0f; _topDegdi = false; }

        public void Guncelle(YarisOyunu y, Transform araba, Camera kam, float dt)
        {
            bool calis = y.Durum == YarisDurumu.Yaris;
            _balonBoy = Mathf.MoveTowards(_balonBoy, calis && y.KalkanAcik ? 1f : 0f, dt * (y.KalkanAcik ? 4f : 9f));
            bool acik = _balonBoy > 0.01f; if (_balon.gameObject.activeSelf != acik) _balon.gameObject.SetActive(acik);
            if (acik)
            {
                var m = araba.position + Vector3.up * 0.065f; var bak = m - kam.transform.position; float nabiz = 1f + 0.025f * Mathf.Sin(Time.time * 5f);
                _balon.SetPositionAndRotation(m - bak.normalized * 0.10f, Quaternion.LookRotation(bak)); _balon.localScale = new Vector3(0.27f * nabiz, 0.25f / nabiz, 1f) * Oyuncak.Tas(_balonBoy);
                _balonMat.SetColor("_Renk", new Color(1f, 1f, 1f, y.GucKalan < 2f ? 0.65f + 0.3f * Mathf.Sin(Time.time * 7f) : 0.95f));
            }
            for (int i = 0; i < 3; i++)
            {
                bool c = calis && y.MiknatisAcik; if (_halka[i].gameObject.activeSelf != c) _halka[i].gameObject.SetActive(c); if (!c) continue;
                float u = Mathf.Repeat(Time.time * 0.9f + i / 3f, 1f), boy = Mathf.Lerp(0.62f, 0.16f, u);      // halkalar dışarıdan içeri: "çekiyor"
                _halka[i].position = new Vector3(araba.position.x, 0.007f, araba.position.z); _halka[i].localScale = new Vector3(boy, boy, 1f);
                var r = i % 2 == 0 ? Ayarlar.Renk(0xFF4B55) : Color.white; r.a = Mathf.Sin(u * Mathf.PI) * 0.75f; _halka[i].GetComponent<Renderer>().sharedMaterial.SetColor("_Renk", r);
            }
            if (_topYas > 3f || _top == null) return;
            _topYas += dt; float s = _topYas / Ayarlar.TopUcus;
            if (s < 1f) { _topSon = _hedef() + Vector3.up * 0.07f; _top.position = Vector3.Lerp(_topBas, _topSon, s) + Vector3.up * (0.30f * Mathf.Sin(s * Mathf.PI)); _top.Rotate(kam.transform.right, 720f * dt, Space.World); return; }
            if (!_topDegdi) { _topDegdi = true; _topHiz = (_topBas - _topSon).normalized * 0.35f + Vector3.up * 1.3f + kam.transform.right * Random.Range(-0.5f, 0.5f); }
            _topHiz.y -= 5f * dt; var q = _top.position + _topHiz * dt; if (q.y < 0.043f) { q.y = 0.043f; _topHiz.y = Mathf.Abs(_topHiz.y) * 0.55f; } _top.position = q; _top.Rotate(kam.transform.right, -400f * dt, Space.World);
            float kal = Mathf.Clamp01((1.7f - (_topYas - Ayarlar.TopUcus)) / 0.3f); _top.localScale = Vector3.one * (0.085f * Mathf.Max(0.001f, kal)); if (kal <= 0f) { _top.gameObject.SetActive(false); _top.localScale = Vector3.one * 0.085f; _topYas = 9f; }
        }
    }

    /// <summary>Robot başlangıç çizgisine girerken yerde akan oklar ve parlayan başlangıç kutusu: nereye gidileceği tek bakışta görünür.</summary>
    public sealed class GirisGorsel : MonoBehaviour
    {
        const int Cok = 40; const float Ara = 0.15f;
        readonly Transform[] _ok = new Transform[Cok]; readonly Material[] _okMat = new Material[Cok]; Transform _kutu; Material _kutuMat; readonly List<Vector2> _yol = new List<Vector2>(); float _akis;

        public static GirisGorsel Kur(Varliklar v, Pist p)
        {
            var g = new GameObject("GirisGorsel").AddComponent<GirisGorsel>(); var ok = OkDokusu();
            for (int i = 0; i < Cok; i++) { g._okMat[i] = Yer(v, ok, 3); g._ok[i] = Bicim.Nesne("Ok", g.transform, Bicim.Kare(), g._okMat[i]).transform; g._ok[i].localScale = new Vector3(0.13f, 1f, 0.13f); g._ok[i].gameObject.SetActive(false); }
            g._kutuMat = Yer(v, KutuDokusu(), 3); g._kutu = Bicim.Nesne("BaslangicKutusu", g.transform, Bicim.Kare(), g._kutuMat).transform;
            var q = p.Orta[0] + p.TegetS(0f) * Ayarlar.ArabaIleri; g._kutu.SetPositionAndRotation(new Vector3(q.x, 0.007f, q.y), Quaternion.Euler(0f, p.YawS(0f), 0f)); return g;
        }

        static Material Yer(Varliklar v, Texture2D d, int sira) { var m = new Material(v.pist) { renderQueue = v.pist.renderQueue + sira }; m.SetTexture("_BaseMap", d); m.SetFloat("_Serbest", 1f); return m; }

        static Texture2D OkDokusu()
        {
            const int b = 128; var t = new Texture2D(b, b, TextureFormat.RGBA32, true) { wrapMode = TextureWrapMode.Clamp, anisoLevel = 8 };
            for (int y = 0; y < b; y++) for (int x = 0; x < b; x++) { float u = Mathf.Abs(x - 63.5f), f = Mathf.Abs(y - (92f - u * 0.85f)) * 0.76f, d = Mathf.Max(f - 13f, u - 48f); t.SetPixel(x, y, d > 0f ? new Color(0.10f, 0.11f, 0.17f, Mathf.Clamp01(5f - d) * 0.8f) : Color.Lerp(Ayarlar.Altin, Color.white, Mathf.Clamp01(-d - 5f) * 0.55f)); }
            t.Apply(); return t;
        }

        static Texture2D KutuDokusu()
        {
            const int b = 192; var t = new Texture2D(b, b, TextureFormat.RGBA32, true) { wrapMode = TextureWrapMode.Clamp, anisoLevel = 8 };
            for (int y = 0; y < b; y++)
                for (int x = 0; x < b; x++)
                {
                    float u = Mathf.Abs(x - 95.5f), w = Mathf.Abs(y - 95.5f), k = new Vector2(Mathf.Max(0f, u - 62f), Mathf.Max(0f, w - 62f)).magnitude - 28f;      // yuvarlak köşeli kare
                    float cizgi = Mathf.Clamp01(5.5f - Mathf.Abs(k + 6f)) * (u > 38f && w > 38f ? 1f : 0f), ic = k < -11f ? 0.20f : 0f; t.SetPixel(x, y, new Color(1f, Mathf.Lerp(0.82f, 1f, cizgi), Mathf.Lerp(0.24f, 0.95f, cizgi), Mathf.Max(cizgi, ic)));
                }
            t.Apply(); return t;
        }

        public void Guncelle(Yanasma y, float dt)
        {
            y.Rota(_yol); _akis = Mathf.Repeat(_akis + dt * 0.22f, Ara);
            int n = 0; float kalan = Ayarlar.ArabaIleri * 0.55f + _akis, gecen = 0f, boy = 0f; for (int i = 1; i < _yol.Count; i++) boy += Vector2.Distance(_yol[i - 1], _yol[i]);
            for (int i = 1; i < _yol.Count && n < Cok; i++)
            {
                var a = _yol[i - 1]; var f = _yol[i] - a; float u = f.magnitude; if (u < 1e-4f) continue; f /= u;
                for (; kalan < u && n < Cok; kalan += Ara, n++)
                {
                    float s = gecen + kalan; var q = a + f * kalan; _ok[n].gameObject.SetActive(true);
                    _ok[n].SetPositionAndRotation(new Vector3(q.x, 0.0065f, q.y), Quaternion.Euler(0f, Mathf.Atan2(f.x, f.y) * Mathf.Rad2Deg, 0f));
                    _okMat[n].SetFloat("_Alfa", Mathf.Clamp01((s - 0.2f) / 0.12f) * Mathf.Clamp01((boy - s - 0.10f) / 0.10f) * Mathf.Lerp(0.95f, 0.45f, s / 3f));
                }
                kalan -= u; gecen += u;
            }
            for (; n < Cok; n++) if (_ok[n].gameObject.activeSelf) _ok[n].gameObject.SetActive(false);
            float nabiz = 0.5f + 0.5f * Mathf.Sin(Time.time * 4f); _kutu.localScale = new Vector3(1f, 0f, 1f) * (0.34f + 0.02f * nabiz) + Vector3.up; _kutuMat.SetFloat("_Alfa", 0.75f + 0.25f * nabiz);
        }
    }
}
