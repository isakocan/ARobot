using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using Random = UnityEngine.Random;

namespace HizliOyun
{
    /// <summary>
    /// Yarışta ve safaride pistin çevresindeki çayır: başlangıçta arabadan halka halka yayılır, kenarı düzensizdir, gerisi gerçek oda kalır.
    /// Engel olduğu kesin değilse zemindir. Yoldan o yere bakınca önünde kesin eşya varsa boş bırakılır (kullanıcı, 27 Ara: "bazı sahnelerde çim tam çizilmemiş").
    /// Yol nerede görünüyorsa çevresi de orada görünür, bir kez yeşeren yer silinmez (docs/2-ar-sabitlik.md 2.5b).
    /// </summary>
    public sealed class Cayir
    {
        const int N = Cimen.N; const float Kenar = 1.35f; const int EnCokBitki = 90;
        static readonly int YolAdi = Shader.PropertyToID("_DunyaYol");
        readonly Pist _p; readonly Cimen _c; readonly Transform _kok; readonly Varliklar _v; readonly Material _bitkiMat; readonly Texture2D _yol;
        readonly float[] _uz = new float[N * N], _sor = new float[N * N]; readonly int[] _en = new int[N * N]; readonly bool[] _ic = new bool[N * N], _kapali = new bool[N * N];
        readonly Func<Vector2, bool> _engel; readonly Func<Vector2, int> _zemin;
        readonly int[] _aday; float[] _uzaklik; int _i, _b; readonly List<int> _bekle = new List<int>(); readonly List<Vector2> _ekili = new List<Vector2>();
        sealed class Bitki { public Vector2 q; public GameObject m; public float z, boy, yas; public Transform t; }
        readonly List<Bitki> _bitki = new List<Bitki>(); int _dikili;
        bool _basladi; float _yas;

        /// <summary>Yeşermiş yerler.</summary>
        public List<Vector2> Ekili => _ekili;
        public int YanipSonen => _c.YanipSonen;
        public float Alan => _c.Alan * Cimen.Hucre * Cimen.Hucre;
        public float Gor(Vector2 q) => _c.Gor(q);

        /// <param name="engel">orada gerçek eşya olduğu kesin mi</param>
        /// <param name="zemin">1 açık, -1 dolu, 0 bilinmiyor</param>
        /// <param name="gorunur">pist kesitinin görünürlüğü, sanal odada null</param>
        public Cayir(Varliklar v, Pist p, Transform kok, Func<Vector2, bool> engel, Func<Vector2, int> zemin, Func<float, float> gorunur)
        {
            _v = v; _p = p; _kok = kok; _engel = engel; _zemin = zemin;
            Vector2 a = p.Orta[0], b = a, orta = Vector2.zero; foreach (var o in p.Orta) { a = Vector2.Min(a, o); b = Vector2.Max(b, o); orta += o / p.N; }
            a -= Vector2.one * Kenar; b += Vector2.one * Kenar;
            var kose = orta - Vector2.one * (N * Cimen.Hucre * 0.5f); var bant = new bool[N * N]; var renk = new byte[N * N];
            for (int i = 0; i < N * N; i++)
            {
                _uz[i] = 99f; renk[i] = 255; var q = kose + new Vector2(i % N + 0.5f, i / N + 0.5f) * Cimen.Hucre; if (q.x < a.x || q.y < a.y || q.x > b.x || q.y > b.y) continue;
                float e = 9999f; for (int j = 0; j < p.N; j++) { float u = (p.Orta[j] - q).sqrMagnitude; if (u < e) { e = u; _en[i] = j; } }
                _uz[i] = Mathf.Sqrt(e); _ic[i] = Icinde(q); renk[i] = (byte)(Mathf.Clamp01(_uz[i] / 0.64f) * 255f);
                bant[i] = _ic[i] || _uz[i] <= 0.90f + 0.36f * Mathf.PerlinNoise(q.x * 1.1f + 40f, q.y * 1.1f + 40f);
            }
            var aday = new List<int>();
            for (int z = 1; z < N - 1; z++)
                for (int x = 1; x < N - 1; x++)
                {
                    int i = z * N + x; if (!bant[i]) continue; bool dolu = true;
                    if (_uz[i] > 0.42f) for (int k = -1; k <= 1; k++) for (int m = -1; m <= 1; m++) dolu &= bant[i + k * N + m];
                    if (dolu) aday.Add(i);
                }
            _aday = aday.ToArray();
            _yol = new Texture2D(N, N, TextureFormat.R8, false, true) { name = "DunyaYol", wrapMode = TextureWrapMode.Clamp }; _yol.LoadRawTextureData(renk); _yol.Apply(false); Shader.SetGlobalTexture(YolAdi, _yol);
            _c = Cimen.Kur(v, kok, orta, 2970);
            _c.HucreGor = i => gorunur == null ? 1f : gorunur(_en[i] * p.Adim);
            _c.HucreBoy = q => Uz(q) < Ayarlar.PistYarim + 0.09f ? 0.52f : 1f;
            _bitkiMat = new Material(v.toon); _bitkiMat.SetTexture("_BaseMap", v.parkDokusu); _bitkiMat.SetFloat("_Doygunluk", 1.08f); _bitkiMat.SetFloat("_KonturKalinlik", 0.0016f);
        }

        /// <summary>Hücresinin yola uzaklığı.</summary>
        float Uz(Vector2 q) { int i = _c.No(q); return i < 0 ? 99f : _uz[i]; }
        /// <summary>Yolun ortasına tam uzaklık.</summary>
        public float UzTam(Vector2 q) { float e = 9999f; foreach (var o in _p.Orta) e = Mathf.Min(e, (o - q).sqrMagnitude); return Mathf.Sqrt(e); }
        /// <summary>Pistin çevirdiği alanın içinde mi.</summary>
        public bool Ic(Vector2 q) { int i = _c.No(q); return i >= 0 && _ic[i]; }
        bool Icinde(Vector2 q) { bool ic = false; for (int i = 0, j = _p.N - 1; i < _p.N; j = i++) { var a = _p.Orta[i]; var c = _p.Orta[j]; if (a.y > q.y != c.y > q.y && q.x < (c.x - a.x) * (q.y - a.y) / (c.y - a.y) + a.x) ic = !ic; } return ic; }
        /// <summary>Çevresi bu yarıçapta boş mu.</summary>
        public bool Acik(Vector2 q, float r) { for (int i = 0; i < 8; i++) if (_zemin(q + new Vector2(Mathf.Cos(i * 0.785f), Mathf.Sin(i * 0.785f)) * r) < 0) return false; return _zemin(q) >= 0; }

        /// <summary>Yoldan bakınca önünde ya da kendisinde kesin eşya var mı. Cevap iki saniye saklanır.</summary>
        bool Kapali(int i)
        {
            if (_uz[i] < 0.38f) return false;
            if (Time.time < _sor[i]) return _kapali[i];
            _sor[i] = Time.time + 2f; var o = _p.Orta[_en[i]]; var f = _c.Yer(i) - o; float u = f.magnitude; f /= u; int ard = 0; _kapali[i] = false;
            for (float t = 0.34f; t < u + 0.07f; t += 0.04f) if (!_engel(o + f * t)) ard = 0; else if (++ard >= 2) { _kapali[i] = true; break; }
            return _kapali[i];
        }

        bool Dene(int i)
        {
            if (_uz[i] > 0.42f)
            {
                if (_c.Komsu(i) < 2) return false;
                for (int a = -1; a <= 1; a++) for (int b = -1; b <= 1; b++) if (Kapali(i + a * N + b)) return false;
            }
            _c.Ek(i); var q = _c.Yer(i); _ekili.Add(q); BitkiSec(i, q); return true;
        }

        void BitkiSec(int i, Vector2 q)
        {
            float z = Random.value, u = _uz[i]; if (z > 0.105f || _bitki.Count >= EnCokBitki) return;
            if (u < (z < 0.072f ? 0.42f : z < 0.082f ? 0.56f : z < 0.091f ? 0.72f : 0.80f)) return;
            string ad = z < 0.072f ? "cicek" + Random.Range(1, 5) : z < 0.082f ? "mantar" : z < 0.091f ? "cali" : z < 0.098f ? "agac1" : "agac2"; var m = Array.Find(_v.park, x => x != null && x.name == ad); if (m == null) return;
            _bitki.Add(new Bitki { q = q, m = m, z = z, boy = Random.Range(1f, 1.4f) * (_ic[i] && z > 0.091f ? 0.6f : 1f) });
        }

        /// <summary>Çayır verilen yerden dışarı doğru yayılmaya başlar.</summary>
        public void Basla(Vector2 yer)
        {
            if (_basladi) return; _basladi = true;
            _uzaklik = new float[_aday.Length]; for (int i = 0; i < _aday.Length; i++) _uzaklik[i] = Vector2.Distance(_c.Yer(_aday[i]), yer);
            Array.Sort(_uzaklik, _aday);
        }

        /// <param name="gecti">son turun dünyası oraya ulaştı mı</param>
        public void Guncelle(Transform kam, Vector2 araba, Vector2 robot, Func<Vector2, bool> gecti, float dt)
        {
            if (_basladi)
            {
                _yas += dt; float r = 0.35f + 1.5f * _yas;
                for (int n = 0; n < 140 && _i < _aday.Length && _uzaklik[_i] <= r; n++, _i++) if (!Dene(_aday[_i])) _bekle.Add(_aday[_i]);
                for (int n = Mathf.Min(60, _bekle.Count); n > 0 && _bekle.Count > 0; n--)
                {
                    if (_b >= _bekle.Count) _b = 0;
                    if (Dene(_bekle[_b])) { _bekle[_b] = _bekle[_bekle.Count - 1]; _bekle.RemoveAt(_bekle.Count - 1); } else _b++;
                }
            }
            for (int i = _bitki.Count - 1; i >= 0; i--)
            {
                var b = _bitki[i]; float u = Vector2.Distance(b.q, robot); bool son = gecti(b.q);
                if (b.t == null)
                {
                    if (son) { _bitki.RemoveAt(i); continue; }
                    if (Vector2.Distance(b.q, araba) > 1.25f && u > 1.15f) continue;
                    if (b.z > 0.082f && !Acik(b.q, 0.16f)) { _bitki.RemoveAt(i); continue; }
                    b.t = UnityEngine.Object.Instantiate(b.m, _kok).transform; b.t.SetPositionAndRotation(new Vector3(b.q.x, 0f, b.q.y), Quaternion.Euler(0f, Random.value * 360f, 0f)); _dikili++;
                    foreach (var r in b.t.GetComponentsInChildren<Renderer>()) { r.sharedMaterial = _bitkiMat; r.shadowCastingMode = ShadowCastingMode.Off; }
                }
                if (son) { b.boy *= Mathf.Exp(-dt * 14f); if (b.boy < 0.03f) { UnityEngine.Object.Destroy(b.t.gameObject); _bitki.RemoveAt(i); continue; } }
                b.yas += dt; float k = b.boy * DunyaOrtak.Tasan(b.yas / 0.6f) * _c.Gor(b.q) * Mathf.InverseLerp(0.27f, 0.42f, u) * Mathf.InverseLerp(2.75f, 2.45f, u); bool var = k > 0.01f;
                if (b.t.gameObject.activeSelf != var) b.t.gameObject.SetActive(var);
                if (var) b.t.localScale = Vector3.one * k;
            }
            _c.Guncelle(kam, araba, dt);
        }

        /// <summary>Son dünya her yeri kaplayınca altta kalan çim çizilmez.</summary>
        public void CimKapat() { foreach (var r in _c.GetComponentsInChildren<Renderer>()) r.enabled = false; }

        public void Sil() { UnityEngine.Object.Destroy(_yol); UnityEngine.Object.Destroy(_bitkiMat); }
    }
}
