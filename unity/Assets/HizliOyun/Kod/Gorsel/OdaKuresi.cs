using System.Collections.Generic;
using ARaki.Stillhouse;
using UnityEngine;

namespace HizliOyun
{
    /// <summary>
    /// Misafir cihazda düz gri duvarlar yerine ev sahibinin gönderdiği 360° gerçek oda karelerini gösterir.
    /// DunyaIsik.shader'daki sekizyüzlü eşlemenin tam tersini kullanır, ek gölgelendirici gerektirmez.
    /// </summary>
    public sealed class OdaKuresi
    {
        sealed class Kare { public Vector2 yer; public float yaw; public Texture2D doku; }
        readonly List<Kare> _kareler = new List<Kare>();
        readonly GameObject _kok;
        readonly Material _mat;
        readonly Mesh _ag;
        int _aktif = -1;

        public bool Var => _kareler.Count > 0;

        public OdaKuresi(Varliklar v)
        {
            _ag = SekizYuzOdaAgi(64, 2.6f, 2.15f, CanliOnKamera.KameraYukseklik);
            _mat = new Material(v.arka) { name = "MisafirOdaKuresi" };
            _kok = Bicim.Nesne("OdaKuresi", null, _ag, _mat);
            _kok.SetActive(false);
        }

        public void KareEkle(Vector2 yer, float yaw, byte[] jpg)
        {
            if (jpg == null || jpg.Length < 64) return;
            var doku = new Texture2D(2, 2, TextureFormat.RGB24, false) { wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear, anisoLevel = 4 };
            if (!doku.LoadImage(jpg, true)) { Object.Destroy(doku); return; }
            for (int i = 0; i < _kareler.Count; i++)
            {
                if (Vector2.Distance(_kareler[i].yer, yer) < 0.6f)
                {
                    Object.Destroy(_kareler[i].doku);
                    _kareler[i] = new Kare { yer = yer, yaw = yaw, doku = doku };
                    if (_aktif == i) _mat.SetTexture("_MainTex", doku);
                    return;
                }
            }
            if (_kareler.Count >= 8)
            {
                Object.Destroy(_kareler[0].doku);
                _kareler.RemoveAt(0);
                _aktif = -1;
            }
            _kareler.Add(new Kare { yer = yer, yaw = yaw, doku = doku });
        }

        public void Guncelle(Camera kam, Vector2 konum)
        {
            if (_kareler.Count == 0 || kam == null) { if (_kok.activeSelf) _kok.SetActive(false); return; }
            int iyi = 0; float en = float.MaxValue;
            for (int i = 0; i < _kareler.Count; i++)
            {
                float d = (_kareler[i].yer - konum).sqrMagnitude;
                if (d < en) { en = d; iyi = i; }
            }
            if (iyi != _aktif) { _aktif = iyi; _mat.SetTexture("_MainTex", _kareler[iyi].doku); }
            Vector2 merkez = konum + Vector2.ClampMagnitude(_kareler[iyi].yer - konum, 2.0f);
            _kok.transform.SetPositionAndRotation(new Vector3(merkez.x, CanliOnKamera.KameraYukseklik, merkez.y), Quaternion.Euler(0f, _kareler[iyi].yaw, 0f));
            if (!_kok.activeSelf) _kok.SetActive(true);
        }

        public void Temizle()
        {
            foreach (var k in _kareler) if (k.doku != null) Object.Destroy(k.doku);
            _kareler.Clear(); _aktif = -1;
            if (_kok != null && _kok.activeSelf) _kok.SetActive(false);
        }

        public void Sil()
        {
            Temizle();
            if (_kok != null) Object.Destroy(_kok);
            if (_mat != null) Object.Destroy(_mat);
            if (_ag != null) Object.Destroy(_ag);
        }

        /// <summary>
        /// DunyaIsik.shader'daki sekizyüzlü eşlemenin birebir ileri ağı:
        /// px = 0, pz = 0 ve |px| + |pz| = 1 kıvrım çizgileri tam kenara düşer, zemin dikişsizdir.
        /// Işınlar oda hacmine (R yarıçap, H tavan, F taban) izdüşürülerek gerçek zemin y=0'a oturur.
        /// </summary>
        static Mesh SekizYuzOdaAgi(int n, float r, float tavan, float taban)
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
                    var dir = new Vector3(rx, ry, rz).normalized;
                    float horiz = Mathf.Sqrt(dir.x * dir.x + dir.z * dir.z);
                    float t = horiz > 1e-4f ? r / horiz : 100f;
                    if (dir.y > 1e-4f) t = Mathf.Min(t, tavan / dir.y);
                    else if (dir.y < -1e-4f) t = Mathf.Min(t, taban / -dir.y);
                    int idx = iy * s + ix;
                    v[idx] = dir * t;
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
