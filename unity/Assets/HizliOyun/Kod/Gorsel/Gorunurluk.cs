using ARaki.AR;
using UnityEngine;

namespace HizliOyun
{
    /// <summary>Pistin dolap ya da duvar arkasında kalan kesitlerini soldurur. Her 5 cm'lik kesit derinlik sistemine saniyede 10 kez sorulur, sonuç yumuşatılır.</summary>
    public sealed class Gorunurluk
    {
        static readonly int Ad = Shader.PropertyToID("_HizliGorunur");
        readonly Pist _p;
        readonly float[] _hedef, _simdi;
        readonly byte[] _b;
        readonly Texture2D _t;
        float _ara;

        public Gorunurluk(Pist p)
        {
            _p = p; _hedef = new float[p.N]; _simdi = new float[p.N]; _b = new byte[p.N];
            for (int i = 0; i < p.N; i++) _hedef[i] = _simdi[i] = 1f;
            _t = new Texture2D(p.N, 1, TextureFormat.R8, false, true) { wrapMode = TextureWrapMode.Repeat, filterMode = FilterMode.Bilinear };
        }

        public float Deger(float s) => _simdi[_p.Sar(Mathf.FloorToInt(s / _p.Adim))];

        public void Guncelle(DerinlikGorunurlukSistemi d, Camera kam, float dt)
        {
            if ((_ara -= dt) <= 0f)
            {
                _ara = 0.1f;
                var k = kam.transform.position;
                for (int i = 0; i < _p.N; i++)
                {
                    var q = new Vector3(_p.Orta[i].x, 0f, _p.Orta[i].y);
                    float u = Vector2.Distance(new Vector2(k.x, k.z), _p.Orta[i]);
                    if (u < Ayarlar.GorunurYakin) { _hedef[i] = 1f; continue; }
                    if (u > Ayarlar.SolmaSon) continue;
                    var e = kam.WorldToViewportPoint(q);
                    if (e.z <= 0f || e.x < 0f || e.x > 1f || e.y < 0f || e.y > 1f) continue;       // görmediği yerde son bildiği kalır
                    _hedef[i] = d.CanliDerinlikAcikMi(q, 0.14f) ? 1f : 0f;
                }
            }
            for (int i = 0; i < _p.N; i++) { _simdi[i] = Mathf.MoveTowards(_simdi[i], _hedef[i], dt / Ayarlar.GorunurSure); _b[i] = (byte)(_simdi[i] * 255f); }
            _t.LoadRawTextureData(_b); _t.Apply(false);
            Shader.SetGlobalTexture(Ad, _t);
        }
    }
}
