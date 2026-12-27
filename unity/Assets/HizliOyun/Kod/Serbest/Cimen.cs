using System;
using System.Collections.Generic;
using UnityEngine;

namespace HizliOyun
{
    /// <summary>
    /// Serbest sürüşte zeminde büyüyen çimen. 10 cm'lik hücreler yalnız açık zeminde ya da robotun geçtiği yerde yeşerir ve bir daha silinmez.
    /// Önünde gerçek eşya kalan hücre gizlenir: kanıt yalnız biriken oda haritasından gelir ve ~1 sn sürmelidir (docs/2-ar-sabitlik.md 2.5b).
    /// </summary>
    public sealed class Cimen : MonoBehaviour
    {
        public const int N = 128;
        public const float Hucre = 0.10f;
        const int YaprakYari = 18, YaprakSay = 6;      // kameranın önünde 3,6 m'lik karede 3B yaprak
        static readonly int DokuAdi = Shader.PropertyToID("_HizliCimen"), KoseAdi = Shader.PropertyToID("_HizliCimenKose"), TabanAdi = Shader.PropertyToID("_HizliCimenTaban"), ArabaAdi = Shader.PropertyToID("_HizliCimenAraba");

        Texture2D _t;
        readonly byte[] _b = new byte[N * N * 2];
        readonly bool[] _ekili = new bool[N * N], _yol = new bool[N * N], _kapali = new bool[N * N], _gizli = new bool[N * N];
        readonly float[] _kapandi = new float[N * N], _boy = new float[N * N], _gor = new float[N * N], _kanit = new float[N * N], _bakis = new float[N * N];
        readonly List<int> _liste = new List<int>();
        Vector2 _kose;
        int _sira;
        Transform _yaprak;

        /// <summary>Verilen noktanın zemini: 1 açık, -1 dolu, 0 bilinmiyor.</summary>
        public Func<Vector2, int> Zemin;
        /// <summary>Kesin duvar mı. Boşsa (sanal oda) hiçbir şey gizlenmez.</summary>
        public Func<Vector2, bool> Duvar;
        public int Alan => _liste.Count;
        /// <summary>Hücrenin çim boyu, 0..1 (yol kenarında kısa). Boşsa hep 1.</summary>
        public Func<Vector2, float> HucreBoy; float[] _ust;
        /// <summary>Yarışta çayır pistle birlikte görünür: hücrenin görünürlüğü, 0..1. Boşsa hücre kendi önündeki duvara bakar.</summary>
        public Func<int, float> HucreGor; float[] _gizT;
        public Vector2 Kose => _kose;
        public int No(Vector2 p) => Sira(p);
        public Vector2 Yer(int i) => Orta(i);
        public bool Ekili(int i) => _ekili[i];
        /// <summary>Yalnız ölçüm: gizlenip 3 sn içinde geri gelen hücre sayısı ve o an 2 m içinde gizli olan.</summary>
        public int YanipSonen { get; private set; }
        public int YakinGizli(Vector2 k, out int hepsi) { int g = 0; hepsi = 0; foreach (int i in _liste) if (Vector2.Distance(Orta(i), k) < 2f) { hepsi++; if (_gor[i] < 0.5f) g++; } return g; }

        public static Cimen Kur(Varliklar v, Transform ust, Vector2 orta, int sira = 2985)
        {
            var c = new GameObject("Cimen").AddComponent<Cimen>();
            c.transform.SetParent(ust, false);
            c._kose = orta - Vector2.one * (N * Hucre * 0.5f);
            c._t = new Texture2D(N, N, TextureFormat.RG16, false, true) { wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear };
            var y = Bicim.Nesne("Yer", c.transform, Bicim.Kare(), new Material(v.cimen) { renderQueue = sira });
            y.transform.position = new Vector3(orta.x, 0.001f, orta.y); y.transform.localScale = new Vector3(N * Hucre, 1f, N * Hucre);
            c._yaprak = Bicim.Nesne("Yaprak", c.transform, YaprakAgi(), new Material(v.cimenYaprak)).transform;
            Shader.SetGlobalVector(KoseAdi, new Vector4(c._kose.x, c._kose.y, 1f / (N * Hucre), Hucre));
            c.Yaz();
            return c;
        }

        static Mesh YaprakAgi()
        {
            int kare = YaprakYari * 2, n = kare * kare * YaprakSay;
            var v = new Vector3[n * 3]; var uv = new Vector2[n * 3]; var u = new int[n * 3]; int q = 0;
            for (int i = 0; i < kare; i++)
                for (int j = 0; j < kare; j++)
                    for (int k = 0; k < YaprakSay; k++)
                    {
                        v[q] = new Vector3(i, 0f, j); uv[q] = new Vector2(k, -1f);
                        v[q + 1] = new Vector3(i, 0f, j); uv[q + 1] = new Vector2(k, 1f);
                        v[q + 2] = new Vector3(i, 1f, j); uv[q + 2] = new Vector2(k, 0f);
                        for (int z = 0; z < 3; z++, q++) u[q] = q;
                    }
            var m = new Mesh { indexFormat = UnityEngine.Rendering.IndexFormat.UInt32, vertices = v, uv = uv, triangles = u };
            m.bounds = new Bounds(Vector3.zero, Vector3.one * 200f);
            return m;
        }

        int Sira(Vector2 p)
        {
            int x = Mathf.FloorToInt((p.x - _kose.x) / Hucre), z = Mathf.FloorToInt((p.y - _kose.y) / Hucre);
            return x < 1 || z < 1 || x >= N - 1 || z >= N - 1 ? -1 : z * N + x;
        }
        Vector2 Orta(int i) => _kose + new Vector2(i % N + 0.5f, i / N + 0.5f) * Hucre;

        public bool Ekili(Vector2 p) { int i = Sira(p); return i >= 0 && _ekili[i]; }
        /// <summary>Üstündeki nesnenin görünürlüğü, 0..1.</summary>
        public float Gor(Vector2 p) { int i = Sira(p); return i < 0 ? 1f : _ekili[i] ? _gor[i] : 1f; }

        /// <summary>Çevresindeki açık zemini yeşertir. Yeni yeşeren yerleri listeye ekler.</summary>
        /// <param name="gecti">robot buradan geçti: harita ne derse desin açık</param>
        public void Yay(Vector2 p, float yaricap, bool gecti, List<Vector2> yeni)
        {
            int r = Mathf.CeilToInt(yaricap / Hucre), o = Sira(p);
            if (o < 0) return;
            for (int dz = -r; dz <= r; dz++)
                for (int dx = -r; dx <= r; dx++)
                {
                    int x = o % N + dx, z = o / N + dz;
                    if (x < 1 || z < 1 || x >= N - 1 || z >= N - 1) continue;
                    int i = z * N + x; var q = Orta(i);
                    if ((q - p).sqrMagnitude > yaricap * yaricap) continue;
                    if (gecti) _yol[i] = true;
                    if (_ekili[i] || !gecti && !Uygun(i, q, p)) continue;
                    Ek(i); yeni?.Add(q);
                }
        }

        /// <summary>Tek hücreyi yeşertir.</summary>
        public void Ek(int i)
        {
            if (_ekili[i]) return;
            _ekili[i] = true; _gor[i] = 1f; _bakis[i] = Time.time; _liste.Add(i); if (HucreBoy != null) { _ust ??= new float[N * N]; _ust[i] = HucreBoy(Orta(i)); }
        }

        /// <summary>Çevresinde kaç yeşil hücre var, 0..8.</summary>
        public int Komsu(int i) { int n = 0; for (int a = -1; a <= 1; a++) for (int b = -1; b <= 1; b++) if ((a != 0 || b != 0) && _ekili[i + a * N + b]) n++; return n; }

        bool Uygun(int i, Vector2 q, Vector2 robot)
        {
            int z = Zemin(q), n = 0;
            if (Duvar != null)      // gerçek oda: engel olduğu kesin değilse zemindir, robottan o yere bakınca önünde kesin eşya varsa boş kalır (çayırla aynı kural, 27 Ara)
            {
                for (int a = -1; a <= 1; a++) for (int b = -1; b <= 1; b++) if (_ekili[i + a * N + b]) n++;
                if (n < 2) return false;
                for (int a = -1; a <= 1; a++) for (int b = -1; b <= 1; b++) if (Duvar(q + new Vector2(a, b) * 0.10f)) return false;
                var f = q - robot; float u = f.magnitude; f /= Mathf.Max(u, 0.01f); int ard = 0;
                for (float t = 0.3f; t < u; t += 0.04f) { var y = robot + f * t; int j = Sira(y); if (Duvar(y) && (j < 0 || !_yol[j])) { if (++ard >= 2) return false; } else ard = 0; }
                return true;
            }
            if (z < 0) return false;
            for (int a = -1; a <= 1; a++) for (int b = -1; b <= 1; b++) if (_ekili[i + a * N + b]) n++;
            if (n < 2 || z == 0 && n < 5) return false;      // yalnız bitişikten yayılır, kopuk leke olmaz. Haritanın küçük deliği çevresi yeşilse dolar
            for (int a = -1; a <= 1; a++) for (int b = -1; b <= 1; b++) if ((a != 0 || b != 0) && Zemin(q + new Vector2(a, b) * 0.12f) < 0) return false;      // eşyanın dibine ve alçak rafa taşmaz
            return true;
        }

        public void Guncelle(Transform kam, Vector2 araba, float dt)
        {
            if (HucreGor != null) { _gizT ??= new float[N * N]; foreach (int i in _liste) { float y = HucreGor(i); if (_gor[i] >= 0.5f && y < 0.5f) _gizT[i] = Time.time; else if (_gor[i] < 0.5f && y >= 0.5f && Time.time - _gizT[i] < 3f) YanipSonen++; _gor[i] = y; } }
            else if (Duvar != null)
            {
                var k = new Vector2(kam.position.x, kam.position.z);
                for (int n = _liste.Count / 12 + 1; n > 0 && _liste.Count > 0; n--) { _sira = (_sira + 1) % _liste.Count; Bak(_liste[_sira], k); }
            }
            foreach (int i in _liste)
            {
                _boy[i] = Mathf.MoveTowards(_boy[i], 1f, dt / 0.55f);
                if (HucreGor == null) _gor[i] = Mathf.MoveTowards(_gor[i], _gizli[i] ? 0f : 1f, dt / Ayarlar.GorunurSure);
            }
            Yaz();
            var ileri = kam.forward; ileri.y = 0f; var o = kam.position + ileri.normalized * 1.25f;
            float bx = Mathf.Floor((o.x - _kose.x) / Hucre) - YaprakYari, bz = Mathf.Floor((o.z - _kose.y) / Hucre) - YaprakYari;
            Shader.SetGlobalVector(TabanAdi, new Vector4(bx, bz, o.x, o.z));
            Shader.SetGlobalVector(ArabaAdi, new Vector4(araba.x, araba.y, 1f, 0f));
        }

        void Yaz()
        {
            foreach (int i in _liste) { _b[i * 2] = (byte)(_boy[i] * (_ust != null ? _ust[i] : 1f) * 255f); _b[i * 2 + 1] = (byte)(_gor[i] * 255f); }
            _t.LoadRawTextureData(_b); _t.Apply(false);
            Shader.SetGlobalTexture(DokuAdi, _t);
        }

        /// <summary>Hücreyle kamera arasında kesin duvar var mı. Robotun geçtiği yer duvar sayılmaz.</summary>
        void Bak(int i, Vector2 k)
        {
            var q = Orta(i); var f = q - k; float u = f.magnitude, sure = Time.time - _bakis[i]; _bakis[i] = Time.time;
            bool duvar = false;
            if (u > Ayarlar.GorunurYakin)
            {
                f /= u; int gerek = u < 1.5f ? 4 : 2;
                int ard = 0; for (float t = 0.3f; t < u && !duvar; t += 0.04f)
                {
                    var p = k + f * t; int j = Sira(p);
                    if (Duvar(p) && (j < 0 || !_yol[j])) duvar = ++ard >= gerek; else ard = 0;
                }
            }
            _kanit[i] = Mathf.Clamp01(_kanit[i] + (duvar ? sure : -sure / 0.8f));
            if (_kanit[i] >= 1f) _kapali[i] = true; else if (_kanit[i] <= 0f) _kapali[i] = false;
            // çevresiyle birlikte karar verir: tek tek hücre yanıp sönmez, kenar topluca açılır ya da kapanır
            int say = 0, hepsi = 0;
            for (int a = -2; a <= 2; a++) for (int b = -2; b <= 2; b++) { int j = i + a * N + b; if (j < 0 || j >= N * N || !_ekili[j]) continue; hepsi++; if (_kapali[j]) say++; }
            if (!_gizli[i] && say > hepsi * 0.62f) { _gizli[i] = true; _kapandi[i] = Time.time; }
            else if (_gizli[i] && say < hepsi * 0.30f) { _gizli[i] = false; if (Time.time - _kapandi[i] < 3f) YanipSonen++; }
        }

        void OnDestroy()
        {
            if (_t != null) Destroy(_t);
            foreach (var r in GetComponentsInChildren<Renderer>(true)) Destroy(r.sharedMaterial);
            if (_yaprak != null) Destroy(_yaprak.GetComponent<MeshFilter>().sharedMesh);
        }
    }
}
