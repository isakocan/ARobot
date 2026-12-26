using System;
using System.IO;
using ARaki.AR;
using UnityEngine;

namespace HizliOyun
{
    /// <summary>
    /// Pist tam ve sabit çizilir (kullanıcı, 26 Ara). Robotun geçtiği yol açık bilindiği için her kesit baştan görünür, yalnız önünde gerçekten duvar ya da
    /// dolap olan gizlenir. Kanıt iki yerden gelir: tur boyunca biriken oda haritası (kadraj dışındaki kesitler için de sorulur, etrafa bakınca hazırdır)
    /// ve son karedeki dik yüzeyler (yalnız 2 m'den ötede). Tek kare hiçbir şeyi silemez: kanıt üst üste ~1 sn sürmeli, 1,5 m içindeki pisti yalnız
    /// haritadaki kesin duvar gizler. Eskiden 2,5 m içinde anlık derinlik karar veriyordu ve robotun önündeki pisti arada siliyordu.
    /// </summary>
    public sealed class Gorunurluk
    {
        const float DikBas = 2f, Yakin = 1.5f, Adim = 0.04f, Koridor = Ayarlar.PistYarim, GizleSure = 1f, GosterSure = 0.4f;
        const int EnKisa = 5;      // bundan kısa delik ya da ada olmaz (kesit, 5 cm)
        static readonly int Ad = Shader.PropertyToID("_HizliGorunur");
        readonly Pist _p;
        readonly float[] _hedef, _simdi, _kanit;      // kanit: 0 açık .. 1 kapalı, yavaş birikir
        readonly byte[] _cevap;               // son cevap (0 kapalı, 1 açık, 2 sorulmadı)
        readonly bool[] _kapali;
        readonly byte[] _b;
        readonly char[] _neden;
        readonly Texture2D _t;
        float _ara;

        /// <summary>Yalnız denemede: her soruda kesitlerin eski kuralla cevabı, yeni cevabı ve ekrandaki hâli yazılır.</summary>
        public static StreamWriter Dokum;

        public Gorunurluk(Pist p)
        {
            _p = p; _hedef = new float[p.N]; _simdi = new float[p.N]; _kanit = new float[p.N]; _b = new byte[p.N]; _cevap = new byte[p.N]; _kapali = new bool[p.N]; _neden = new char[p.N];
            for (int i = 0; i < p.N; i++) _hedef[i] = _simdi[i] = 1f;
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
                    if (u < Ayarlar.GorunurYakin) { _kanit[i] = 0f; _kapali[i] = false; continue; }
                    var e = kam.WorldToViewportPoint(q);
                    bool kadrajda = e.z > 0f && e.x >= 0f && e.x <= 1f && e.y >= 0f && e.y <= 1f;
                    bool duvar = Duvar(d, k, q, u);
                    bool dik = !duvar && kadrajda && u > DikBas && OndeDikYuzey(d, midas, q);
                    _neden[i] = duvar ? 'w' : dik ? 'k' : 'h';
                    if (kadrajda) _cevap[i] = (byte)(duvar || dik ? 0 : 1);
                    else if (!duvar) continue;       // görmediği yerde son bildiği kalır, yalnız harita değiştirebilir
                    _kanit[i] = Mathf.Clamp01(_kanit[i] + (duvar || dik ? 0.1f / GizleSure : -0.1f / GosterSure));
                    if (_kanit[i] >= 1f) _kapali[i] = true; else if (_kanit[i] <= 0f) _kapali[i] = false;
                }
                for (int i = 0; i < _p.N; i++) _hedef[i] = _kapali[i] ? 0f : 1f;
                KisaSil(0f); KisaSil(1f);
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

        /// <summary>Kısa delikler dolar, kısa adalar silinir: pist kesik kesik görünmez.</summary>
        void KisaSil(float deger)
        {
            int bas = 0; while (bas < _p.N && _hedef[bas] == deger) bas++;
            if (bas == _p.N) return;
            for (int i = 1; i <= _p.N;)
            {
                int n = 0; while (i + n <= _p.N && _hedef[_p.Sar(bas + i + n)] == deger) n++;
                if (n > 0 && n < EnKisa) for (int j = 0; j < n; j++) _hedef[_p.Sar(bas + i + j)] = 1f - deger;
                i += n + 1;
            }
        }

        /// <summary>Oda haritasında robotla kesit arasında kesin bir duvar var mı. Pistin üstü duvar olamaz: robot oradan geçti.</summary>
        bool Duvar(DerinlikGorunurlukSistemi d, Vector3 k, Vector3 q, float u)
        {
            float ux = (q.x - k.x) / u, uz = (q.z - k.z) / u;
            int duvar = 0, gerek = u < Yakin ? 4 : 2;
            for (float t = 0.3f; t < u - 0.1f; t += Adim)
            {
                float x = k.x + ux * t, z = k.z + uz * t;
                if (d.Harita.HucreDurumu(x, z) == -1 && d.Harita.KesinEngel(x, z) && !PistUstu(d.Harita, x, z)) { if (++duvar >= gerek) return true; }
                else duvar = 0;
            }
            return false;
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
