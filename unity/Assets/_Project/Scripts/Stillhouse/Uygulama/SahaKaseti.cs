using System;
using System.Collections.Generic;
using UnityEngine;

namespace ARaki.Stillhouse
{
    /// <summary>
    /// Robotun kaseti: varlık ortadayken saniyede beş küçük kare döner kayda yazılır, önemli bir an olunca öncesi ve
    /// sonrasıyla 3 saniyelik klip ayrılır. Raporda en çok üç klip döner. Diske yazılmaz.
    /// </summary>
    public sealed class SahaKaseti
    {
        public const int En = 256, Boy = 144;
        const int Kare = 15, KlipSayisi = 3, Satir = KlipSayisi + 1;
        const float Aralik = 0.2f, Sonrasi = 1f;

        public sealed class Klip
        {
            public int Oncelik, Adet;
            public string Ad;
            public float Zaman;
            internal int[] Kareler;
        }

        public readonly List<Klip> Klipler = new List<Klip>();
        public Texture Doku => _atlas;

        readonly Stack<int[]> _bos = new Stack<int[]>();
        int[] _halka;
        int _yaz, _dolu, _no;
        float _saat, _bekle = -1f, _bosta;
        int _istek;
        string _istekAd;
        float _istekZaman;
        double _msToplam;
        RenderTexture _atlas;
        Material _mat;

        public SahaKaseti()
        {
            for (int s = 0; s < Satir; s++)
            {
                var a = new int[Kare];
                for (int i = 0; i < Kare; i++) a[i] = s * Kare + i;
                _bos.Push(a);
            }
            _halka = _bos.Pop();
        }

        /// <summary>Önemli an: bir saniye daha kaydedilir, sonra klip olur. Bekleyen daha önemli an varsa dokunmaz.</summary>
        public void An(int oncelik, string ad, float zaman)
        {
            if (_bekle > 0f && _istek >= oncelik) return;
            if (_bekle <= 0f) _bekle = Sonrasi;
            _istek = oncelik;
            _istekAd = ad;
            _istekZaman = zaman;
        }

        /// <summary>Kare sonunda çağrılır. kaydet: varlık ortada.</summary>
        public void Guncelle(Camera kam, bool kaydet, float dt)
        {
            if (!kaydet && _bekle <= 0f)
            {
                _bosta += dt;
                if (_bosta > 1f) _dolu = 0;   // uzun aradan sonra eski kare yeni klibe karışmaz
                return;
            }
            _bosta = 0f;
            _saat += dt;
            if (_saat >= Aralik) { _saat = 0f; KareAl(kam); }
            if (_bekle > 0f && (_bekle -= dt) <= 0f) KlipYap();
        }

        void KareAl(Camera kam)
        {
            if (kam == null) return;
            if (_atlas == null)
            {
                _atlas = new RenderTexture(En * Kare, Boy * Satir, 0, RenderTextureFormat.ARGB32) { name = "SahaKaseti", useMipMap = false, filterMode = FilterMode.Bilinear };
                _atlas.Create();
                _mat = new Material(Resources.Load<Shader>("KasetKaydi"));
            }
            var ham = RenderTexture.GetTemporary(En, Boy, 16, RenderTextureFormat.ARGB32);
            var kaset = RenderTexture.GetTemporary(En, Boy, 0, RenderTextureFormat.ARGB32);
            var eski = kam.targetTexture;
            double bas = Time.realtimeSinceStartupAsDouble;
            try
            {
                kam.targetTexture = ham;
                kam.Render();
                _mat.SetFloat("_No", ++_no);
                Graphics.Blit(ham, kaset, _mat);
                int s = _halka[_yaz];
                Graphics.CopyTexture(kaset, 0, 0, 0, 0, En, Boy, _atlas, 0, 0, s % Kare * En, s / Kare * Boy);
                _yaz = (_yaz + 1) % Kare;
                _dolu = Mathf.Min(Kare, _dolu + 1);
            }
            catch (Exception e) { Debug.LogWarning("[Kaset] kare alınamadı: " + e.Message); }
            finally
            {
                kam.targetTexture = eski;
                _msToplam += (Time.realtimeSinceStartupAsDouble - bas) * 1000.0;
                RenderTexture.ReleaseTemporary(ham);
                RenderTexture.ReleaseTemporary(kaset);
            }
        }

        void KlipYap()
        {
            if (_dolu < 8) return;
            int[] yeni;
            if (_bos.Count > 0) yeni = _bos.Pop();
            else
            {
                Klip dusen = Klipler[0];
                foreach (var k in Klipler) if (k.Oncelik < dusen.Oncelik || (k.Oncelik == dusen.Oncelik && k.Zaman < dusen.Zaman)) dusen = k;
                if (dusen.Oncelik > _istek) return;
                yeni = dusen.Kareler;
                Klipler.Remove(dusen);
            }
            var sira = new int[Kare];   // en eskiden en yeniye, arkasında yazılmamışlar
            for (int i = 0; i < Kare; i++) sira[i] = _halka[(_yaz + Kare - _dolu + i) % Kare];
            Klipler.Add(new Klip { Oncelik = _istek, Ad = _istekAd, Zaman = _istekZaman, Adet = _dolu, Kareler = sira });
            Klipler.Sort((a, b) => a.Zaman.CompareTo(b.Zaman));
            Debug.Log($"[Kaset] {_istekAd}, {_dolu} kare, kare başına {_msToplam / Mathf.Max(1, _no):0.0} ms");
            _halka = yeni;
            _yaz = _dolu = 0;
        }

        /// <summary>Klibin o anda gösterilecek karesinin dokudaki yeri.</summary>
        public static Rect KareUv(Klip k, float zaman)
        {
            int s = k.Kareler[Mathf.FloorToInt(Mathf.Max(0f, zaman) / Aralik) % k.Adet];
            return new Rect((s % Kare) / (float)Kare, (s / Kare) / (float)Satir, 1f / Kare, 1f / Satir);
        }

        public void Birak()
        {
            Klipler.Clear();
            if (_atlas != null) { _atlas.Release(); UnityEngine.Object.Destroy(_atlas); _atlas = null; }
            if (_mat != null) { UnityEngine.Object.Destroy(_mat); _mat = null; }
        }
    }

    public sealed partial class TurOyunu
    {
        /// <summary>Bu turun kaseti: rapor kapanana, yani bir sonraki tura kadar durur.</summary>
        public SahaKaseti Kaset { get; private set; }
        public bool KasetYazsin => Aktif && !Bitti && ((Aktor != null && Aktor.Gorunur && !Aktor.Kopya) || YakalamaDurum == YakalamaDurumu.Aktif || Tilsim01 > 0.75f);
        bool _ilkTemas;

        void KasetKur()
        {
            Kaset?.Birak();
            Kaset = Ayar.SahaEgitimi || Ayar.KuleKurulum ? null : new SahaKaseti();
            _ilkTemas = false;
        }

        void KasetBak()
        {
            if (_ilkTemas || Aktor == null || !Aktor.Gorunur || Aktor.Kopya || !Aktor.EkranIcinde) return;
            _ilkTemas = true;
            Kaset?.An(2, "İLK TEMAS", TurSuresi);
        }
    }
}
