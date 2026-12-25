using ARaki.AR;
using UnityEngine;

namespace HizliOyun
{
    /// <summary>Pistin dolap ya da duvar arkasında kalan kesitlerini soldurur. Her 5 cm'lik kesit derinlik sistemine saniyede 10 kez sorulur.
    /// Derinlik uzakta güvenilir değildir: kesit ancak yeni cevap üst üste geldiyse değişir (yakında 0,2 sn, 4 m'de 0,8 sn), tek kesitlik delik kapanır. Yol yanıp sönmez.</summary>
    public sealed class Gorunurluk
    {
        static readonly int Ad = Shader.PropertyToID("_HizliGorunur");
        readonly Pist _p;
        readonly float[] _hedef, _simdi;
        readonly byte[] _itiraz, _cevap;      // üst üste kaç kez tersini söyledi, son cevap (2: sorulmadı)
        /// <summary>Denemede ölçülür: derinliğin ham kararı ve ekrandaki karar kaç kez değişti (yakın, 2 m'den uzak), kaç soru soruldu.</summary>
        public static readonly int[] HamDegisim = new int[2], EkranDegisim = new int[2], Soru = new int[2];
        readonly byte[] _onceki;
        readonly byte[] _b;
        readonly Texture2D _t;
        float _ara;

        public Gorunurluk(Pist p)
        {
            _p = p; _hedef = new float[p.N]; _simdi = new float[p.N]; _b = new byte[p.N]; _itiraz = new byte[p.N]; _cevap = new byte[p.N]; _onceki = new byte[p.N];
            for (int i = 0; i < p.N; i++) { _hedef[i] = _simdi[i] = 1f; _onceki[i] = 2; }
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
                    _cevap[i] = 2;
                    var q = new Vector3(_p.Orta[i].x, 0f, _p.Orta[i].y);
                    float u = Vector2.Distance(new Vector2(k.x, k.z), _p.Orta[i]);
                    if (u < Ayarlar.GorunurYakin) { _hedef[i] = 1f; _itiraz[i] = 0; continue; }
                    if (u > Ayarlar.SolmaSon) continue;
                    var e = kam.WorldToViewportPoint(q);
                    if (e.z <= 0f || e.x < 0f || e.x > 1f || e.y < 0f || e.y > 1f) continue;       // görmediği yerde son bildiği kalır
                    _cevap[i] = (byte)(d.CanliDerinlikAcikMi(q, 0.14f) ? 1 : 0);
                    int uzak = u > 2f ? 1 : 0; Soru[uzak]++;
                    if (_onceki[i] != 2 && _onceki[i] != _cevap[i]) HamDegisim[uzak]++;
                    _onceki[i] = _cevap[i];
                }
                for (int i = 0; i < _p.N; i++)
                {
                    if (_cevap[i] == 2) continue;
                    byte a = _cevap[_p.Sar(i - 1)], c = _cevap[_p.Sar(i + 1)];
                    float yeni = a != 2 && a == c ? a : _cevap[i];
                    if (yeni == _hedef[i]) { _itiraz[i] = 0; continue; }
                    float u = Vector2.Distance(new Vector2(k.x, k.z), _p.Orta[i]);
                    if (++_itiraz[i] < Mathf.RoundToInt(Mathf.Lerp(2f, 8f, Mathf.InverseLerp(1.5f, 4f, u)))) continue;
                    _hedef[i] = yeni; _itiraz[i] = 0; EkranDegisim[u > 2f ? 1 : 0]++;
                }
            }
            for (int i = 0; i < _p.N; i++) { _simdi[i] = Mathf.MoveTowards(_simdi[i], _hedef[i], dt / Ayarlar.GorunurSure); _b[i] = (byte)(_simdi[i] * 255f); }
            _t.LoadRawTextureData(_b); _t.Apply(false);
            Shader.SetGlobalTexture(Ad, _t);
        }
    }
}
