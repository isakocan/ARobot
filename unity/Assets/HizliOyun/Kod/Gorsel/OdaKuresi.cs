using System.Collections.Generic;
using UnityEngine;

namespace HizliOyun
{
    /// <summary>
    /// Misafir cihazda ev sahibinin gönderdiği 360° gerçek oda karelerini gösterir.
    /// İki katmanlı optik merkezli sekizyüzlü küre ile en yakın iki kare arasında yumuşak geçiş yapar.
    /// Yakın duvarları büken sabit silindir izdüşümü yerine saf yön küresi ve 8 yuvalı LRU doku önbelleği kullanır.
    /// </summary>
    public sealed class OdaKuresi
    {
        const int EnCokKare = 36, EnCokDoku = 8;
        const float TekrarUzaklik = 0.35f;
        static readonly int SaydamId = Shader.PropertyToID("_Saydam");

        sealed class Kare
        {
            public Vector2 yer;
            public float yaw;
            public byte[] jpg;
            public Texture2D doku;
            public int sonKullanim;
        }

        readonly List<Kare> _kareler = new List<Kare>();
        readonly GameObject _kokA, _kokB;
        readonly Material _matA, _matB;
        readonly Mesh _agA, _agB;
        int _aktifA = -1, _aktifB = -1, _tick;

        public bool Var => _kareler.Count > 0;
        public int Adet => _kareler.Count;

        public OdaKuresi(Varliklar v)
        {
            _agA = SekizYuzKureAgi(64, 8.5f);
            _agB = SekizYuzKureAgi(64, 8.0f);
            _matA = new Material(v.arka) { name = "MisafirOdaA", renderQueue = 1000 };
            _matB = new Material(v.arka) { name = "MisafirOdaB", renderQueue = 1001 };
            _matA.SetFloat(SaydamId, 1f);
            _matB.SetFloat(SaydamId, 0f);
            _kokA = Bicim.Nesne("OdaKuresiA", null, _agA, _matA);
            _kokB = Bicim.Nesne("OdaKuresiB", null, _agB, _matB);
            _kokA.SetActive(false);
            _kokB.SetActive(false);
        }

        public void KareEkle(Vector2 yer, float yaw, byte[] jpg)
        {
            if (jpg == null || jpg.Length < 64) return;
            for (int i = 0; i < _kareler.Count; i++)
            {
                if (Vector2.Distance(_kareler[i].yer, yer) < TekrarUzaklik)
                {
                    if (_kareler[i].doku != null) { Object.Destroy(_kareler[i].doku); _kareler[i].doku = null; }
                    _kareler[i].yer = yer;
                    _kareler[i].yaw = yaw;
                    _kareler[i].jpg = jpg;
                    if (_aktifA == i) _aktifA = -1;
                    if (_aktifB == i) _aktifB = -1;
                    return;
                }
            }
            if (_kareler.Count >= EnCokKare)
            {
                int sil = 0;
                for (int i = 1; i < _kareler.Count; i++)
                    if (_kareler[i].sonKullanim < _kareler[sil].sonKullanim) sil = i;
                if (_kareler[sil].doku != null) Object.Destroy(_kareler[sil].doku);
                _kareler.RemoveAt(sil);
                _aktifA = -1;
                _aktifB = -1;
            }
            _kareler.Add(new Kare { yer = yer, yaw = yaw, jpg = jpg, sonKullanim = ++_tick });
        }

        Texture2D DokuGetir(int idx)
        {
            var k = _kareler[idx];
            k.sonKullanim = ++_tick;
            if (k.doku != null) return k.doku;

            int yuklu = 0, enEski = -1, enEskiTick = int.MaxValue;
            for (int i = 0; i < _kareler.Count; i++)
            {
                if (_kareler[i].doku == null) continue;
                yuklu++;
                if (i != _aktifA && i != _aktifB && _kareler[i].sonKullanim < enEskiTick)
                {
                    enEskiTick = _kareler[i].sonKullanim;
                    enEski = i;
                }
            }
            if (yuklu >= EnCokDoku && enEski >= 0)
            {
                Object.Destroy(_kareler[enEski].doku);
                _kareler[enEski].doku = null;
            }

            var doku = new Texture2D(2, 2, TextureFormat.RGB24, false)
            {
                wrapMode = TextureWrapMode.Clamp,
                filterMode = FilterMode.Bilinear,
                anisoLevel = 4
            };
            if (!doku.LoadImage(k.jpg, true)) { Object.Destroy(doku); return null; }
            k.doku = doku;
            return doku;
        }

        public void Guncelle(Camera kam, Vector2 konum)
        {
            if (_kareler.Count == 0 || kam == null)
            {
                if (_kokA.activeSelf) _kokA.SetActive(false);
                if (_kokB.activeSelf) _kokB.SetActive(false);
                return;
            }

            int iA = -1, iB = -1;
            float d2A = float.MaxValue, d2B = float.MaxValue;
            for (int i = 0; i < _kareler.Count; i++)
            {
                float d2 = (_kareler[i].yer - konum).sqrMagnitude;
                if (d2 < d2A) { d2B = d2A; iB = iA; d2A = d2; iA = i; }
                else if (d2 < d2B) { d2B = d2; iB = i; }
            }

            float dA = Mathf.Sqrt(d2A);
            float dB = iB >= 0 ? Mathf.Sqrt(d2B) : float.MaxValue;

            if (iA != _aktifA)
            {
                _aktifA = iA;
                var tex = DokuGetir(iA);
                if (tex != null) _matA.SetTexture("_MainTex", tex);
            }
            else _kareler[iA].sonKullanim = ++_tick;

            var pos = kam.transform.position;
            _kokA.transform.SetPositionAndRotation(pos, Quaternion.Euler(0f, _kareler[iA].yaw, 0f));
            _matA.SetFloat(SaydamId, 1f);
            if (!_kokA.activeSelf) _kokA.SetActive(true);

            float wB = (iB >= 0 && dB < 1.8f)
                ? Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.10f, 0.50f, dA / Mathf.Max(dA + dB, 1e-4f))) * 0.5f
                : 0f;

            if (wB > 0.01f && iB >= 0)
            {
                if (iB != _aktifB)
                {
                    _aktifB = iB;
                    var texB = DokuGetir(iB);
                    if (texB != null) _matB.SetTexture("_MainTex", texB);
                }
                else _kareler[iB].sonKullanim = ++_tick;

                _kokB.transform.SetPositionAndRotation(pos, Quaternion.Euler(0f, _kareler[iB].yaw, 0f));
                _matB.SetFloat(SaydamId, wB);
                if (!_kokB.activeSelf) _kokB.SetActive(true);
            }
            else
            {
                if (_kokB.activeSelf) _kokB.SetActive(false);
            }
        }

        public void Temizle()
        {
            foreach (var k in _kareler) if (k.doku != null) Object.Destroy(k.doku);
            _kareler.Clear();
            _aktifA = -1;
            _aktifB = -1;
            if (_kokA != null && _kokA.activeSelf) _kokA.SetActive(false);
            if (_kokB != null && _kokB.activeSelf) _kokB.SetActive(false);
        }

        public void Sil()
        {
            Temizle();
            if (_kokA != null) Object.Destroy(_kokA);
            if (_kokB != null) Object.Destroy(_kokB);
            if (_matA != null) Object.Destroy(_matA);
            if (_matB != null) Object.Destroy(_matB);
            if (_agA != null) Object.Destroy(_agA);
            if (_agB != null) Object.Destroy(_agB);
        }

        /// <summary>DunyaIsik.shader'daki sekizyüzlü eşlemenin dikişsiz ileri birim küresi.</summary>
        static Mesh SekizYuzKureAgi(int n, float r)
        {
            int s = n + 1;
            var v = new Vector3[s * s];
            var uv = new Vector2[s * s];
            var tri = new int[n * n * 6];

            for (int iy = 0; iy <= n; iy++)
            {
                float tv = iy / (float)n;
                float pz = tv * 2f - 1f;
                for (int ix = 0; ix <= n; ix++)
                {
                    float tu = ix / (float)n;
                    float px = tu * 2f - 1f;
                    float rx = px, rz = pz;
                    float ry = 1f - Mathf.Abs(px) - Mathf.Abs(pz);
                    if (ry < 0f)
                    {
                        rx = (1f - Mathf.Abs(pz)) * (px >= 0f ? 1f : -1f);
                        rz = (1f - Mathf.Abs(px)) * (pz >= 0f ? 1f : -1f);
                    }
                    int idx = iy * s + ix;
                    v[idx] = new Vector3(rx, ry, rz).normalized * r;
                    uv[idx] = new Vector2(tu, tv);
                }
            }

            int ti = 0;
            for (int iy = 0; iy < n; iy++)
            {
                float pzc = (iy + 0.5f) / n * 2f - 1f;
                for (int ix = 0; ix < n; ix++)
                {
                    float pxc = (ix + 0.5f) / n * 2f - 1f;
                    int a = iy * s + ix, b = a + 1, c = a + s, d = c + 1;
                    if ((pxc > 0f) == (pzc > 0f))
                    {
                        tri[ti++] = a; tri[ti++] = c; tri[ti++] = b;
                        tri[ti++] = b; tri[ti++] = c; tri[ti++] = d;
                    }
                    else
                    {
                        tri[ti++] = a; tri[ti++] = d; tri[ti++] = b;
                        tri[ti++] = a; tri[ti++] = c; tri[ti++] = d;
                    }
                }
            }

            return new Mesh { name = "OdaKuresi", vertices = v, uv = uv, triangles = tri };
        }
    }
}
