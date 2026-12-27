using System.Collections.Generic;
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
            _ag = KureAgi(24, 16, 8f);
            _mat = new Material(v.arka) { name = "MisafirOdaKuresi" };
            _kok = Bicim.Nesne("OdaKuresi", null, _ag, _mat);
            _kok.SetActive(false);
        }

        public void KareEkle(Vector2 yer, float yaw, byte[] jpg)
        {
            if (jpg == null || jpg.Length < 64) return;
            var doku = new Texture2D(2, 2, TextureFormat.RGB24, false) { wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear };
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
            _kok.transform.SetPositionAndRotation(kam.transform.position, Quaternion.Euler(0f, _kareler[iyi].yaw, 0f));
            if (!_kok.activeSelf) _kok.SetActive(true);
        }

        public void Sil()
        {
            foreach (var k in _kareler) if (k.doku != null) Object.Destroy(k.doku);
            _kareler.Clear(); _aktif = -1;
            if (_kok != null) Object.Destroy(_kok);
            if (_mat != null) Object.Destroy(_mat);
            if (_ag != null) Object.Destroy(_ag);
        }

        static Mesh KureAgi(int en, int boy, float r)
        {
            var v = new List<Vector3>();
            var uv = new List<Vector2>();
            var tri = new List<int>();
            for (int iy = 0; iy <= boy; iy++)
            {
                float phi = (iy / (float)boy - 0.5f) * Mathf.PI;
                float cp = Mathf.Cos(phi), sp = Mathf.Sin(phi);
                for (int ix = 0; ix <= en; ix++)
                {
                    float th = ix / (float)en * Mathf.PI * 2f;
                    var dir = new Vector3(Mathf.Sin(th) * cp, sp, Mathf.Cos(th) * cp);
                    v.Add(dir * r);
                    float sum = Mathf.Abs(dir.x) + Mathf.Abs(dir.y) + Mathf.Abs(dir.z);
                    float ox = dir.x / sum, oz = dir.z / sum;
                    if (dir.y < 0f)
                    {
                        float tx = (1f - Mathf.Abs(oz)) * (ox >= 0f ? 1f : -1f);
                        float tz = (1f - Mathf.Abs(ox)) * (oz >= 0f ? 1f : -1f);
                        ox = tx; oz = tz;
                    }
                    uv.Add(new Vector2(ox * 0.5f + 0.5f, oz * 0.5f + 0.5f));
                }
            }
            int s = en + 1;
            for (int iy = 0; iy < boy; iy++)
                for (int ix = 0; ix < en; ix++)
                {
                    int a = iy * s + ix, b = a + 1, c = a + s, d = c + 1;
                    tri.Add(a); tri.Add(b); tri.Add(d);
                    tri.Add(a); tri.Add(d); tri.Add(c);
                }
            return new Mesh { name = "OdaKuresi", vertices = v.ToArray(), uv = uv.ToArray(), triangles = tri.ToArray() };
        }
    }
}
