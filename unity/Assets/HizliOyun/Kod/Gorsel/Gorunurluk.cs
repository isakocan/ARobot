using System;
using System.IO;
using ARaki.AR;
using UnityEngine;

namespace HizliOyun
{
    /// <summary>Pistin dolap ya da duvar arkasında kalan kesitlerini gizler, uzaklık tek başına gizlemez. Her 5 cm'lik kesit saniyede 10 kez sorulur.
    /// Yakında (2,5 m) anlık derinlik yeter. Ötesinde derinlik çok yanıldığı için tur boyunca biriken oda haritasına bakılır: robotla kesit arasında
    /// duvar biliniyorsa gizli, arası açık zemin biliniyorsa her uzaklıkta görünür. Arası hiç görülmediyse 4 m'ye kadar derinliğe güvenilir, ötesi çizilmez.
    /// Ekrandaki kesit ancak yeni cevap üst üste geldiyse değişir (yakında 0,2 sn, 4 m ve ötesinde 0,8 sn), kadraja yeni giren ilk cevabı hemen alır.</summary>
    public sealed class Gorunurluk
    {
        const float Yakin = 2.5f, DikBas = 1.2f, BilinmezSon = 4f, Adim = 0.04f, EnUzunBilinmez = 0.40f, Koridor = Ayarlar.PistYarim;
        static readonly int Ad = Shader.PropertyToID("_HizliGorunur");
        readonly Pist _p;
        readonly float[] _hedef, _simdi;
        readonly byte[] _itiraz, _cevap;      // üst üste kaç kez tersini söyledi, son cevap (0 kapalı, 1 açık, 2 sorulmadı)
        readonly byte[] _b;
        readonly float[] _sorulma;            // en son ne zaman kadrajdaydı
        readonly char[] _neden;
        readonly Texture2D _t;
        float _ara;

        /// <summary>Yalnız denemede: her soruda kesitlerin eski kuralla cevabı, yeni cevabı ve ekrandaki hâli yazılır.</summary>
        public static StreamWriter Dokum;

        public Gorunurluk(Pist p)
        {
            _p = p; _hedef = new float[p.N]; _simdi = new float[p.N]; _b = new byte[p.N]; _itiraz = new byte[p.N]; _cevap = new byte[p.N]; _sorulma = new float[p.N]; _neden = new char[p.N];
            for (int i = 0; i < p.N; i++) { _hedef[i] = _simdi[i] = 1f; _sorulma[i] = -99f; }
            _t = new Texture2D(p.N, 1, TextureFormat.R8, false, true) { wrapMode = TextureWrapMode.Repeat, filterMode = FilterMode.Bilinear };
        }

        public float Deger(float s) => _simdi[_p.Sar(Mathf.FloorToInt(s / _p.Adim))];
        /// <summary>Pistin yanında duran nesne, en yakın kesitle birlikte görünür.</summary>
        public float Deger(Vector3 yer) => _simdi[_p.EnYakin(new Vector2(yer.x, yer.z))];

        public void Guncelle(DerinlikGorunurlukSistemi d, MidasDerinlik midas, Camera kam, float dt)
        {
            if ((_ara -= dt) <= 0f)
            {
                _ara = 0.1f;
                var k = kam.transform.position;
                Dokum?.Write(FormattableString.Invariant($"\n{Time.unscaledTime:0.00} {k.x:0.000} {k.z:0.000} {kam.transform.eulerAngles.y:0.0} "));
                for (int i = 0; i < _p.N; i++)
                {
                    _cevap[i] = 2; _neden[i] = '.';
                    var q = new Vector3(_p.Orta[i].x, 0f, _p.Orta[i].y);
                    float u = Vector2.Distance(new Vector2(k.x, k.z), _p.Orta[i]);
                    if (u < Ayarlar.GorunurYakin) { _hedef[i] = 1f; _itiraz[i] = 0; continue; }
                    var e = kam.WorldToViewportPoint(q);
                    if (e.z <= 0f || e.x < 0f || e.x > 1f || e.y < 0f || e.y > 1f) continue;       // görmediği yerde son bildiği kalır
                    _cevap[i] = (byte)(Acik(d, midas, k, q, u, out _neden[i]) ? 1 : 0);
                }
                for (int i = 0; i < _p.N; i++)
                {
                    if (_cevap[i] == 2) continue;
                    byte a = _cevap[_p.Sar(i - 1)], c = _cevap[_p.Sar(i + 1)];
                    float yeni = a != 2 && a == c ? a : _cevap[i];
                    bool yeniGirdi = Time.unscaledTime - _sorulma[i] > 0.35f;
                    _sorulma[i] = Time.unscaledTime;
                    if (yeniGirdi) { _hedef[i] = _simdi[i] = yeni; _itiraz[i] = 0; continue; }      // ekranda değildi, eski cevabı beklemesin
                    if (yeni == _hedef[i]) { _itiraz[i] = 0; continue; }
                    float u = Vector2.Distance(new Vector2(k.x, k.z), _p.Orta[i]);
                    if (++_itiraz[i] < Mathf.RoundToInt(Mathf.Lerp(2f, 8f, Mathf.InverseLerp(1.5f, 4f, u)))) continue;
                    _hedef[i] = yeni; _itiraz[i] = 0;
                }
                if (Dokum != null)
                {
                    for (int i = 0; i < _p.N; i++)
                        Dokum.Write(_cevap[i] == 2 ? '.' : (char)('a' + (d.CanliDerinlikAcikMi(new Vector3(_p.Orta[i].x, 0f, _p.Orta[i].y), 0.14f) ? 4 : 0) + _cevap[i] * 2 + (int)_hedef[i]));
                    Dokum.Write(' '); Dokum.Write(_neden);
                }
            }
            for (int i = 0; i < _p.N; i++) { _simdi[i] = Mathf.MoveTowards(_simdi[i], _hedef[i], dt / Ayarlar.GorunurSure); _b[i] = (byte)(_simdi[i] * 255f); }
            _t.LoadRawTextureData(_b); _t.Apply(false);
            Shader.SetGlobalTexture(Ad, _t);
        }

        bool Acik(DerinlikGorunurlukSistemi d, MidasDerinlik midas, Vector3 k, Vector3 q, float u, out char neden)
        {
            neden = 'k';
            if (u > DikBas && OndeDikYuzey(d, midas, q)) return false;
            float ux = (q.x - k.x) / u, uz = (q.z - k.z) / u, bilinmez = 0f, enUzun = 0f;
            int duvar = 0, engel = 0;
            bool supheli = false;
            neden = 'w';
            for (float t = 0.3f; t < u - 0.1f; t += Adim)
            {
                float x = k.x + ux * t, z = k.z + uz * t;
                int h = d.Harita.HucreDurumu(x, z);
                if (h != 1 && PistUstu(d.Harita, x, z)) h = 1;       // robot oradan geçti, duvar olamaz
                if (h == -1 && d.Harita.KesinEngel(x, z)) { if (++duvar >= 2) return false; }
                else duvar = 0;
                if (h == -1) { if (++engel >= 2) supheli = true; } else engel = 0;      // henüz kesinleşmemiş duvar, haritaya açık dedirtmez
                bilinmez = h == 1 ? 0f : bilinmez + Adim;
                enUzun = Mathf.Max(enUzun, bilinmez);
            }
            if (u > Yakin && !supheli && enUzun <= EnUzunBilinmez) { neden = 'h'; return true; }
            if (u > BilinmezSon) { neden = 'u'; return false; }
            neden = 'd';
            return d.CanliDerinlikAcikMi(q, 0.14f);
        }

        bool[] _koridor;      // oda haritasının hücreleri, pistin üstünde kalanlar

        bool PistUstu(AcikZeminHaritasi h, float x, float z)
        {
            if (_koridor == null)
            {
                _koridor = new bool[h.Nx * h.Nz];
                int n = Mathf.CeilToInt(Koridor / h.HucreBoyutu);
                foreach (var o in _p.Orta)
                {
                    int ci = Mathf.FloorToInt((o.y - h.Z0) / h.HucreBoyutu), cj = Mathf.FloorToInt((o.x - h.X0) / h.HucreBoyutu);
                    for (int i = Mathf.Max(0, ci - n); i <= Mathf.Min(h.Nz - 1, ci + n); i++)
                        for (int j = Mathf.Max(0, cj - n); j <= Mathf.Min(h.Nx - 1, cj + n); j++)
                            if ((i - ci) * (i - ci) + (j - cj) * (j - cj) <= n * n) _koridor[i * h.Nx + j] = true;
                }
            }
            int a = Mathf.FloorToInt((z - h.Z0) / h.HucreBoyutu), b = Mathf.FloorToInt((x - h.X0) / h.HucreBoyutu);
            return a >= 0 && a < h.Nz && b >= 0 && b < h.Nx && _koridor[a * h.Nx + b];
        }

        /// <summary>Son karede o yönde zemin, kesitten önce dik bir yüzeyde (duvar, dolap, insan) bitiyor mu.</summary>
        static bool OndeDikYuzey(DerinlikGorunurlukSistemi d, MidasDerinlik midas, Vector3 q)
        {
            var sinir = midas != null ? midas.SonSinir : null; var dik = d.Harita.Dik;
            if (sinir == null || dik.Length != sinir.Length) return false;
            Vector3 l = Quaternion.Inverse(midas.SonPoz.rotation) * (q - midas.SonPoz.position);
            if (l.z < 0.35f) return false;
            int w = sinir.Length, c = (int)(w * 0.5f * (1f + l.x / l.z / Mathf.Tan(47.5f * Mathf.Deg2Rad))), n = 0;
            for (int j = c - 1; j <= c + 1; j++) if (j >= 2 && j < w - 2 && dik[j] && sinir[j] < l.z * 0.92f) n++;
            return n >= 2;
        }
    }
}
