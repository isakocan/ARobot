using System.Collections.Generic;
using UnityEngine;

namespace HizliOyun
{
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
