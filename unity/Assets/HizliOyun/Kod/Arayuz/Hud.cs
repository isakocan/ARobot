using System.Globalization;
using UnityEngine;
using UnityEngine.UI;

namespace HizliOyun
{
    /// <summary>Yarış ekranı: sıra, tur, süre, altın ve arabaların adları. Yazılar telefonda 1 birim = 0,1 mm sayılarak büyütüldü.</summary>
    public sealed class Hud : MonoBehaviour
    {
        static readonly Vector2 SolUst = new Vector2(0, 1), SagUst = Vector2.one, OrtaUst = new Vector2(0.5f, 1), SolAlt = Vector2.zero, Orta = Parca.Orta;
        public static readonly CultureInfo Tr = new CultureInfo("tr-TR");

        Varliklar _v;
        Camera _kam;
        RectTransform _oyun;
        Text _sira, _siraSon, _tur, _sure, _giris, _altin;
        Image _cizgi, _altinSimge;
        GameObject _girisHap; bool _aynaVar;
        /// <summary>Dikiz aynası üst ortadadır: süre ve giriş yazısı onun altına iner.</summary>
        public void AynaAltina(bool var)
        {
            if (var == _aynaVar) return; _aynaVar = var; var y = new Vector2(0f, var ? -145f : 145f);
            ((RectTransform)_sure.transform).anchoredPosition += y; ((RectTransform)_oyun.Find("SureHap")).anchoredPosition += y; ((RectTransform)_girisHap.transform).anchoredPosition += y;
        }
        (RectTransform kok, Text yazi)[] _etiket;
        readonly (RectTransform r, float yas, Vector2 bas)[] _ucan = new (RectTransform, float, Vector2)[8];
        readonly (Vector3 yer, float z, int i)[] _etiketAktif = new (Vector3, float, int)[8];
        readonly Vector2[] _etiketEkran = new Vector2[8];
        int _ucanSira;
        Material _cizgiMat;
        float _altinZipla, _mavi, _cizgiGuc, _siraZipla;
        bool _cubukOgrendi;
        int _eskiSira;

        public Kumanda Kumanda { get; private set; }

        public static Hud Kur(Varliklar v, Camera kam, YarisOyunu y)
        {
            var k = Kumanda.Kur(v, true);
            var h = k.gameObject.AddComponent<Hud>();
            h._v = v; h._kam = kam; h.Kumanda = k; h._oyun = k.Oyun;
            h.Yap(y);
            return h;
        }

        static Color EtiketRengi(bool hayalet, bool canli) => canli ? new Color(0.91f, 0.36f, 0.08f, 0.94f) : hayalet ? new Color(0.28f, 0.34f, 0.78f, 0.92f) : new Color(0.12f, 0.55f, 0.22f, 0.9f);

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
                var boy = new Vector2(Mathf.Max(132f, 48f + y.Herkes[i].Ad.Length * 20f), 48f);
                var r = Parca.Bos(tuval, "Etiket", SolAlt, Vector2.zero, boy);
                r.pivot = new Vector2(0.5f, 0f);
                r.SetSiblingIndex(1);
                bool canli = y.Herkes[i] is AgYarisci;
                bool hayalet = !canli && i >= y.Rakipler.Length;
                Parca.Resim(r, Parca.Hap, EtiketRengi(hayalet, canli), Orta, Vector2.zero, boy);
                _etiket[i] = (r, Parca.Yazi(r, k, 32, y.Herkes[i].Ad, TextAnchor.MiddleCenter, Orta, Vector2.zero, boy, 0));
                r.gameObject.SetActive(false);
            }

            _sira = Parca.Yazi(_oyun, b, 92, "1", TextAnchor.MiddleLeft, SolUst, new Vector2(36, -14), new Vector2(70, 100), 5);
            _siraSon = Parca.Yazi(_oyun, b, 34, "/" + (cok + 1), TextAnchor.MiddleLeft, SolUst, new Vector2(104, -38), new Vector2(80, 50));
            Parca.Resim(_oyun, Parca.Hap, Ayarlar.HapRengi, SolUst, new Vector2(28, -113), new Vector2(190, 44));
            _tur = Parca.Yazi(_oyun, k, 32, "", TextAnchor.MiddleLeft, SolUst, new Vector2(40, -114), new Vector2(240, 42), 2);
            Parca.Resim(_oyun, Parca.Hap, Ayarlar.HapRengi, OrtaUst, new Vector2(0, -15), new Vector2(196, 58)).name = "SureHap";  Parca.Resim(_oyun, Parca.Hap, Ayarlar.HapRengi, SagUst, new Vector2(-30, -15), new Vector2(156, 58)).name = "AltinHap";
            _sure = Parca.Yazi(_oyun, b, 46, "0:00,0", TextAnchor.MiddleCenter, OrtaUst, new Vector2(0, -14), new Vector2(240, 60));
            var gh = Parca.Resim(_oyun, Parca.Hap, Ayarlar.HapRengi, OrtaUst, new Vector2(0, -84), new Vector2(650, 54));
            _girisHap = gh.gameObject; _girisHap.SetActive(false);
            _giris = Parca.Yazi(gh.transform, k, 29, "", TextAnchor.MiddleCenter, Orta, Vector2.zero, new Vector2(640, 54), 0);

            _altin = Parca.Yazi(_oyun, b, 40, "0", TextAnchor.MiddleLeft, SagUst, new Vector2(-44, -18), new Vector2(84, 52));
            _altinSimge = Altin(_oyun, SagUst, new Vector2(-134, -24), 40);
            for (int i = 0; i < _ucan.Length; i++) { var a = Altin(tuval, SolAlt, Vector2.zero, 30); a.rectTransform.pivot = Orta; a.gameObject.SetActive(false); _ucan[i] = (a.rectTransform, 9f, Vector2.zero); }
        }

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
            if (_girisHap.activeSelf != (y.Yanas != null)) _girisHap.SetActive(y.Yanas != null);
            if (y.Yanas != null) GirisYazi(_giris, y.Yanas);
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

            CubukIpucu(y, g);
            Kumanda.Guncelle(g, y.Depo, y.Duraklama, y.Durum == YarisDurumu.Yaris || y.Durum == YarisDurumu.Donus, dt);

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
                var d = arabalar[i].transform.position + Vector3.up * (arabalar[i].Yuk + Ayarlar.EtiketYukseklik + (i >= y.Rakipler.Length ? 0.05f : 0f));
                var p = _kam.WorldToScreenPoint(d);
                bool g = gosterMi(i) && p.z > 0.2f && p.x > 0f && p.x < Screen.width && p.y > 0f && p.y < Screen.height;
                if (e.kok.gameObject.activeSelf != g) e.kok.gameObject.SetActive(g);
                if (!g) continue;
                _etiketEkran[i] = new Vector2(p.x, p.y);
                e.kok.localScale = Vector3.one * Mathf.Clamp(1.1f / p.z, 0.8f, 1f);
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
            float esikX = 168f * olcek, esikY = 56f * olcek;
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

        public static string Sure(float sn)
        {
            int onda = Mathf.Max(0, Mathf.FloorToInt(sn * 10f));
            return $"{onda / 600}:{onda / 10 % 60:00},{onda % 10}";
        }
    }
}
