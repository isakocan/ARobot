using System.Globalization;
using UnityEngine;
using UnityEngine.UI;

namespace HizliOyun
{
    /// <summary>Yarış ekranı: sıra, tur, süre, fark, altın, harita ve arabaların adları.</summary>
    public sealed class Hud : MonoBehaviour
    {
        static readonly Vector2 SolUst = new Vector2(0, 1), SagUst = Vector2.one, OrtaUst = new Vector2(0.5f, 1), SolAlt = Vector2.zero, Orta = Parca.Orta;
        public static readonly CultureInfo Tr = new CultureInfo("tr-TR");

        Varliklar _v;
        Camera _kam;
        RectTransform _oyun;
        Text _sira, _siraSon, _tur, _sure, _fark, _altin;
        Image _cizgi, _altinSimge;
        GameObject _farkHap;
        RectTransform[] _nokta;
        (RectTransform kok, Text yazi)[] _etiket;
        readonly (RectTransform r, float yas, Vector2 bas)[] _ucan = new (RectTransform, float, Vector2)[8];
        readonly (Vector3 yer, float z, int i)[] _etiketAktif = new (Vector3, float, int)[8];
        readonly Vector2[] _etiketEkran = new Vector2[8];
        int _ucanSira;
        Material _cizgiMat;
        Pist _pist;
        Vector2 _harOrta;
        float _harOlcek, _farkSaat, _altinZipla, _mavi, _cizgiGuc, _siraZipla;
        bool _cubukOgrendi;
        int _eskiSira;

        public Kumanda Kumanda { get; private set; }

        public static Hud Kur(Varliklar v, Camera kam, YarisOyunu y, string top)
        {
            var k = Kumanda.Kur(v, true);
            var h = k.gameObject.AddComponent<Hud>();
            h._v = v; h._kam = kam; h._pist = y.Pist; h.Kumanda = k; h._oyun = k.Oyun; h._top = top;
            h.Yap(y);
            return h;
        }

        static Color EtiketRengi(bool hayalet) => hayalet ? new Color(0.28f, 0.34f, 0.78f, 0.92f) : new Color(0.12f, 0.55f, 0.22f, 0.9f);

        void Yap(YarisOyunu y)
        {
            Font b = _v.buyukYazi, k = _v.kucukYazi;
            var tuval = Kumanda.Tuval.transform;
            _cizgiMat = new Material(_v.cizgi);
            _cizgi = Parca.Resim(tuval, null, Color.white, Orta, Vector2.zero, Vector2.zero);
            Parca.Yay(_cizgi.rectTransform);
            _cizgi.material = _cizgiMat; _cizgi.transform.SetAsFirstSibling();

            int cok = y.Herkes.Length;
            _etiket = new (RectTransform, Text)[cok];
            for (int i = 0; i < cok; i++)
            {
                var boy = new Vector2(Mathf.Max(104f, 40f + y.Herkes[i].Ad.Length * 14f), 34f);
                var r = Parca.Bos(tuval, "Etiket", SolAlt, Vector2.zero, boy);
                r.pivot = new Vector2(0.5f, 0f);
                r.SetSiblingIndex(1);
                Parca.Resim(r, Parca.Hap, EtiketRengi(i >= y.Rakipler.Length), Orta, Vector2.zero, boy);
                _etiket[i] = (r, Parca.Yazi(r, k, 21, y.Herkes[i].Ad, TextAnchor.MiddleCenter, Orta, Vector2.zero, boy, 0));
                r.gameObject.SetActive(false);
            }

            _sira = Parca.Yazi(_oyun, b, 92, "1", TextAnchor.MiddleLeft, SolUst, new Vector2(36, -14), new Vector2(70, 100), 5);
            _siraSon = Parca.Yazi(_oyun, b, 34, "/" + (cok + 1), TextAnchor.MiddleLeft, SolUst, new Vector2(104, -38), new Vector2(80, 50));
            _tur = Parca.Yazi(_oyun, k, 26, "", TextAnchor.MiddleLeft, SolUst, new Vector2(40, -116), new Vector2(200, 34), 2);
            _sure = Parca.Yazi(_oyun, b, 46, "0:00,0", TextAnchor.MiddleCenter, OrtaUst, new Vector2(0, -14), new Vector2(240, 60));
            var fh = Parca.Resim(_oyun, Parca.Hap, Ayarlar.HapRengi, OrtaUst, new Vector2(0, -78), new Vector2(290, 38));
            _farkHap = fh.gameObject; _farkHap.SetActive(false);
            _fark = Parca.Yazi(fh.transform, k, 21, "", TextAnchor.MiddleCenter, Orta, Vector2.zero, new Vector2(290, 38), 0);

            _altin = Parca.Yazi(_oyun, b, 40, "0", TextAnchor.MiddleLeft, SagUst, new Vector2(-205, -20), new Vector2(70, 50));
            _altinSimge = Altin(_oyun, SagUst, new Vector2(-283, -28), 36);
            GucKur();
            Harita(y);
            for (int i = 0; i < _ucan.Length; i++) { var a = Altin(tuval, SolAlt, Vector2.zero, 30); a.rectTransform.pivot = Orta; a.gameObject.SetActive(false); _ucan[i] = (a.rectTransform, 9f, Vector2.zero); }
        }

        // ---------------------------------------------------------------- sürpriz yuvası: hep aynı yerde, boşken soluk soru işareti
        string _top; Image _gucSimge, _gucDolu; GucTuru _gucEski = (GucTuru)(-1); float _gucZipla; int _cekTik = -1;
        static readonly GucTuru[] Cekilenler = { GucTuru.Miknatis, GucTuru.Turbo, GucTuru.Kalkan, GucTuru.Yagmur, GucTuru.Top };
        void GucKur()
        {
            var kok = Parca.Resim(_oyun, Parca.Daire, new Color(0f, 0f, 0f, 0.42f), SolUst, new Vector2(196, -18), Vector2.one * 104f).transform;
            Parca.Resim(kok, Parca.Halka, new Color(1f, 1f, 1f, 0.35f), Orta, Vector2.zero, Vector2.one * 104f);
            _gucDolu = Parca.Resim(kok, KalinHalka(), Ayarlar.Altin, Orta, Vector2.zero, Vector2.one * 104f);
            _gucDolu.type = Image.Type.Filled; _gucDolu.fillMethod = Image.FillMethod.Radial360; _gucDolu.fillOrigin = (int)Image.Origin360.Top; _gucDolu.fillAmount = 0f;
            _gucSimge = Parca.Resim(kok, GucSimge.Al(GucTuru.Yok, _top), Color.white, Orta, Vector2.zero, Vector2.one * 66f);
            foreach (var g in Cekilenler) GucSimge.Al(g, _top);      // ilk kutuda takılma olmasın
        }
        static Sprite _kalinHalka;
        static Sprite KalinHalka()
        {
            if (_kalinHalka != null) return _kalinHalka; const int b = 192; var t = new Texture2D(b, b, TextureFormat.RGBA32, true) { wrapMode = TextureWrapMode.Clamp };
            for (int y = 0; y < b; y++) for (int x = 0; x < b; x++) { float r = new Vector2(x - 95.5f, y - 95.5f).magnitude; t.SetPixel(x, y, new Color(1f, 1f, 1f, Mathf.Clamp01(95f - r) * Mathf.Clamp01(r - 81f))); }
            t.Apply(); return _kalinHalka = Sprite.Create(t, new Rect(0, 0, b, b), Orta, 100f, 0, SpriteMeshType.FullRect);
        }
        void GucGoster(YarisOyunu y, float dt)
        {
            var g = y.GucTur;
            if (y.Cekilis > 0f)
            {
                float u = 1f - y.Cekilis / Ayarlar.CekilisSure; int n = Mathf.FloorToInt((1f - (1f - u) * (1f - u)) * 12f);      // hızlı başlar, yavaşlayıp durur
                g = Cekilenler[n % Cekilenler.Length]; if (n != _cekTik) { _cekTik = n; _gucZipla = 0.45f; CekilisTik?.Invoke(); }
            }
            else _cekTik = -1;
            if (g != _gucEski) { _gucEski = g; _gucSimge.sprite = GucSimge.Al(g, _top); if (y.Cekilis <= 0f && g != GucTuru.Yok) _gucZipla = 1f; }
            _gucZipla = Mathf.MoveTowards(_gucZipla, 0f, dt * 3.5f); _gucSimge.transform.localScale = Vector3.one * (1f + 0.35f * _gucZipla);
            _gucDolu.fillAmount = y.Cekilis > 0f || y.GucTur == GucTuru.Yok ? 0f : y.GucKalan / y.GucSure;
        }
        public System.Action CekilisTik;

        /// <summary>Başlangıç çizgisine girerken ne yapılacağı.</summary>
        public static void GirisYazi(Text t, Yanasma y) => Parca.Yaz(t, y.Kapali ? "Önün kapalı, robotun önünü aç" : "GAZ'ı basılı tut, robot çizgiye giriyor");

        public static Image Altin(Transform ust, Vector2 kose, Vector2 yer, float boy)
        {
            var a = Parca.Resim(ust, Parca.Daire, Ayarlar.Renk(0xF29A00), kose, yer, Vector2.one * boy);
            Parca.Resim(a.transform, Parca.Daire, Ayarlar.Altin, Orta, Vector2.zero, Vector2.one * (boy * 0.72f));
            return a;
        }

        /// <summary>Toplanan altın yerinden sayaca uçar.</summary>
        public void AltinUcur(Vector3 dunya)
        {
            var p = _kam.WorldToScreenPoint(dunya);
            if (p.z < 0.05f) return;
            _ucanSira = (_ucanSira + 1) % _ucan.Length;
            _ucan[_ucanSira] = (_ucan[_ucanSira].r, 0f, p);
        }

        void Harita(YarisOyunu y)
        {
            const int b = 320;
            Vector2 a = _pist.Orta[0], c = a;
            foreach (var p in _pist.Orta) { a = Vector2.Min(a, p); c = Vector2.Max(c, p); }
            _harOrta = (a + c) * 0.5f;
            _harOlcek = 128f / Mathf.Max(c.x - a.x, c.y - a.y);
            var r = new Color[b * b];
            for (int i = 0; i < r.Length; i++) r[i] = new Color(1, 1, 1, 0);
            for (int i = 0; i < _pist.N * 4; i++)
            {
                var q = (_pist.OrtaS(i * _pist.Adim * 0.25f) - _harOrta) * (_harOlcek * 2f) + Vector2.one * (b * 0.5f);
                for (int py = -11; py <= 11; py++) for (int px = -11; px <= 11; px++)
                {
                    int x = Mathf.RoundToInt(q.x) + px, z = Mathf.RoundToInt(q.y) + py;
                    if (x < 0 || z < 0 || x >= b || z >= b) continue;
                    ref var h = ref r[z * b + x];
                    h.a = Mathf.Max(h.a, Mathf.Clamp01(9.5f - Vector2.Distance(new Vector2(x, z), q)));
                }
            }
            var t = new Texture2D(b, b, TextureFormat.RGBA32, true) { wrapMode = TextureWrapMode.Clamp };
            t.SetPixels(r); t.Apply();
            var harita = Parca.Bos(_oyun, "Harita", SagUst, new Vector2(-30, -16), Vector2.one * 160);
            Parca.Resim(harita, Sprite.Create(t, new Rect(0, 0, b, b), Orta), Color.white, Orta, Vector2.zero, Vector2.one * 160);
            _nokta = new RectTransform[y.Herkes.Length + 1];
            for (int i = _nokta.Length - 1; i >= 0; i--)
            {
                float boy = i == 0 ? 24 : 19;
                var n = Parca.Resim(harita, Parca.Daire, Color.white, Orta, Vector2.zero, Vector2.one * boy);
                Parca.Resim(n.transform, Parca.Daire, i == 0 ? Ayarlar.AnaDugme : i <= y.Rakipler.Length ? Ayarlar.RakipRengi : Ayarlar.HayaletRengi, Orta, Vector2.zero, Vector2.one * (boy - 6));
                _nokta[i] = n.rectTransform;
            }
        }

        void NoktaKoy(int i, float s) => _nokta[i].anchoredPosition = (_pist.OrtaS(s) - _harOrta) * _harOlcek;

        /// <summary>İlk altın dizisine yaklaşırken bir kez: sağa sola kaydır.</summary>
        void CubukIpucu(YarisOyunu y, Girdi g)
        {
            if (_cubukOgrendi || y.Durum != YarisDurumu.Yaris) return;
            if (Mathf.Abs(g.Cubuk) > 0.3f) { _cubukOgrendi = true; Kumanda.CubukIpucu = false; return; }
            foreach (var (s, d) in y.Altinlar) if (Mathf.Abs(d) > 0.01f && s > y.Oyuncu.S && s - y.Oyuncu.S < 1.2f) { Kumanda.CubukIpucu = true; break; }
        }

        /// <summary>Aynı kişi yeniden oynuyorsa ipuçları çıkmaz.</summary>
        public void IpucuKapat() { _cubukOgrendi = true; Kumanda.Ogrendi = true; }

        public void Guncelle(YarisOyunu y, Girdi g, float dt)
        {
            if (y.Sira != _eskiSira) { _eskiSira = y.Sira; _siraZipla = 1f; }
            Parca.Yaz(_sira, y.Sira.ToString());
            Parca.Yaz(_tur, $"TUR {y.Tur} / {y.TurSayisi}");
            Parca.Yaz(_sure, Sure(y.Durum == YarisDurumu.Bitti ? y.Oyuncu.BitisSuresi : y.Saat));
            _farkSaat -= dt;
            if (_farkSaat <= 0f)
            {
                _farkSaat = 0.5f;
                bool yaris = y.Durum == YarisDurumu.Yaris && y.Saat > 1f;
                _farkHap.SetActive(yaris || y.Durum == YarisDurumu.Donus);
                float en = y.Yanas != null ? 500f : 290f; var hap = (RectTransform)_farkHap.transform; if (hap.sizeDelta.x != en) hap.sizeDelta = new Vector2(en, 38f);
                if (y.Yanas != null) GirisYazi(_fark, y.Yanas);
                else { var (ad, sn) = y.YakinFark(); Parca.Yaz(_fark, $"{ad} {Mathf.Abs(sn).ToString("0.0", Tr)} sn {(sn >= 0f ? "önde" : "geride")}"); }
            }
            string altin = y.Altin.ToString();
            if (_altin.text != altin) { _altin.text = altin; _altinZipla = 1f; }
            _altinZipla = Mathf.MoveTowards(_altinZipla, 0f, dt * 5f); _siraZipla = Mathf.MoveTowards(_siraZipla, 0f, dt * 4f);
            _altin.transform.localScale = _altinSimge.transform.localScale = Vector3.one * (1f + 0.25f * _altinZipla);
            _sira.transform.localScale = Vector3.one * (1f + 0.2f * _siraZipla);
            for (int i = 0; i < _ucan.Length; i++)
            {
                ref var t = ref _ucan[i];
                t.yas += dt / 0.4f;
                bool var = t.yas < 1f;
                if (t.r.gameObject.activeSelf != var) t.r.gameObject.SetActive(var);
                if (!var) continue;
                float u = t.yas * t.yas;
                t.r.position = Vector2.Lerp(t.bas, _altinSimge.transform.position, u);
                t.r.localScale = Vector3.one * Mathf.Lerp(1.3f, 0.7f, u);
            }

            GucGoster(y, dt);
            CubukIpucu(y, g);
            Kumanda.Guncelle(g, y.Depo, y.Duraklama, y.Durum == YarisDurumu.Yaris || y.Durum == YarisDurumu.Donus, dt);
            NoktaKoy(0, y.Oyuncu.S);
            for (int i = 0; i < y.Herkes.Length; i++) NoktaKoy(i + 1, y.Herkes[i].S);

            _cizgiGuc = Mathf.MoveTowards(_cizgiGuc, y.NitroAcik ? 1f : 0f, dt / 0.3f);
            _mavi = Mathf.MoveTowards(_mavi, y.SeritIsik, dt / 0.3f);
            _cizgi.enabled = _cizgiGuc > 0.01f || _mavi > 0.01f;
            _cizgiMat.SetFloat("_Mavi", _mavi);
            _cizgiMat.SetFloat("_Guc", _cizgiGuc);
        }

        /// <summary>Etiketleri her karede üst üste binmeden dizer.</summary>
        public void EtiketleriCiz(YarisOyunu y, Araba[] arabalar, System.Func<int, bool> gosterMi)
        {
            float olcek = Mathf.Max(0.5f, Kumanda.Tuval.scaleFactor);
            int say = 0;
            for (int i = 0; i < _etiket.Length && i < arabalar.Length; i++)
            {
                var e = _etiket[i];
                var d = arabalar[i].transform.position + Vector3.up * (Ayarlar.EtiketYukseklik + (i >= y.Rakipler.Length ? 0.05f : 0f));
                var p = _kam.WorldToScreenPoint(d);
                bool g = gosterMi(i) && p.z > 0.2f && p.x > 0f && p.x < Screen.width && p.y > 0f && p.y < Screen.height;
                if (e.kok.gameObject.activeSelf != g) e.kok.gameObject.SetActive(g);
                if (!g) continue;
                _etiketEkran[i] = new Vector2(p.x, p.y);
                e.kok.localScale = Vector3.one * Mathf.Clamp(1.1f / p.z, 0.6f, 1f);
                if (say < _etiketAktif.Length) _etiketAktif[say++] = (d, p.z, i);
            }
            // Yakındakiler önde kalsın, çakışan uzaktaki yukarı kaysın
            for (int a = 0; a < say; a++)
            {
                for (int b = a + 1; b < say; b++)
                {
                    if (_etiketAktif[b].z < _etiketAktif[a].z)
                    {
                        var tmp = _etiketAktif[a]; _etiketAktif[a] = _etiketAktif[b]; _etiketAktif[b] = tmp;
                    }
                }
            }
            float esikX = 100f * olcek, esikY = 38f * olcek;
            for (int a = 0; a < say; a++)
            {
                int ia = _etiketAktif[a].i;
                var posA = _etiketEkran[ia];
                for (int b = 0; b < a; b++)
                {
                    int ib = _etiketAktif[b].i;
                    var posB = _etiketEkran[ib];
                    if (Mathf.Abs(posA.x - posB.x) < esikX && Mathf.Abs(posA.y - posB.y) < esikY)
                        posA.y = posB.y + esikY;
                }
                _etiketEkran[ia] = posA;
                _etiket[ia].kok.position = new Vector3(posA.x, posA.y, 0f);
            }
        }

        /// <summary>Arabanın üstündeki ad. Uzakta küçülür, kadraj dışında görünmez.</summary>
        public void Etiket(int i, Vector3 dunya, bool goster)
        {
            var e = _etiket[i];
            var p = _kam.WorldToScreenPoint(dunya);
            goster &= p.z > 0.2f && p.x > 0f && p.x < Screen.width;
            if (e.kok.gameObject.activeSelf != goster) e.kok.gameObject.SetActive(goster);
            if (!goster) return;
            e.kok.position = new Vector3(p.x, p.y, 0f);
            e.kok.localScale = Vector3.one * Mathf.Clamp(1.1f / p.z, 0.6f, 1f);
        }

        public static string Sure(float sn)
        {
            int onda = Mathf.Max(0, Mathf.FloorToInt(sn * 10f));
            return $"{onda / 600}:{onda / 10 % 60:00},{onda % 10}";
        }
    }
}
