using System.Collections.Generic;
using UnityEngine;

namespace ARaki.Stillhouse
{
    /// <summary>
    /// Kumandayla menülerde gezinme. Tıklanabilir her şey zaten Tik(r)'ten geçtiği için her kare Tik'e gelen
    /// dikdörtgenler "seçilebilir" listesine yazılır. D-pad / sol çubuk seçimi o yöndeki en yakın tuşa taşır,
    /// A seçili tuşa basar, B bir adım geri gider. Seçili yer ışıyan kalın bir çerçeveyle gösterilir, çerçeve tuştan tuşa kayar.
    /// Her ekran en son neyin seçili olduğunu hatırlar. Ekranın köşesinde o an işe yarayan tuşlar yazar.
    /// Kaydırılan listelerde seçim aşağı inince liste kendiliğinden kayar, sağ çubuk her listeyi ve yazıyı kaydırır.
    /// Turda (pencere açık değilken) ve tanıtımda kapalıdır: orada tuşlar doğrudan oyunu yönetir.
    /// Ekrana dokunulunca ya da fareyle tıklanınca çerçeve gizlenir, kumandaya yeniden basılınca döner.
    /// </summary>
    public sealed partial class StillhouseUygulama
    {
        struct OdakAday
        {
            public Rect R;
            public int Oncelik;     // 2: birincil tuş (ilk seçilen), 0: sıradan, -1: KAPAT / GERİ (en son seçilen)
            public bool Kaydirici;
        }

        List<OdakAday> _odakOnceki = new List<OdakAday>();
        List<OdakAday> _odakSimdi = new List<OdakAday>();
        readonly Dictionary<int, Rect> _odakHafiza = new Dictionary<int, Rect>();
        Rect _odak, _odakCizim;
        bool _odakVar;
        bool _padKullaniliyor;      // son girdi kumandadan mı (turda tuş harfleri için)
        bool _padGezinme;           // son girdi kumandadan mı: çerçeve yalnız o zaman görünür
        bool _odakBas;              // bu kare A basıldı: seçili tuşa tıklanacak
        int _odakYatay;             // seçili kaydırıcıda bu kare sağ (+1) / sol (-1)
        int _gezBaglam = -1;
        float _odakAni = -9f;       // seçim en son ne zaman değişti
        bool _odakCerceveli;

        bool GezinmeKapsami => _katman != Katman.Yok || (_ekran != Ekran.Tur && _ekran != Ekran.Tanitim);

        /// <summary>Aynı ekran içindeki alt sayfalar da ayrı bağlamdır: geri dönünce seçim kaldığı yerde bulunur.</summary>
        int GezinmeBaglami() => (int)_ekran * 100000 + (int)_katman * 10000 + (_acikOge.HasValue ? (int)_acikOge.Value + 1 : 0) * 100
            + (_hazirlik ? 10 : 0) + (_bilgiAlet.HasValue ? 20 : 0) + (_buyukFoto >= 0 || _buyukKlip >= 0 ? 40 : 0) + (_katman == Katman.Defter ? _defterSekme : 0);

        static bool AyniRect(Rect a, Rect b) =>
            Mathf.Abs(a.x - b.x) < 1f && Mathf.Abs(a.y - b.y) < 1f &&
            Mathf.Abs(a.width - b.width) < 1f && Mathf.Abs(a.height - b.height) < 1f;

        int OdakIndeksi(List<OdakAday> l)
        {
            for (int i = 0; i < l.Count; i++) if (AyniRect(l[i].R, _odak)) return i;
            return -1;
        }

        /// <summary>OnGUI başında (Repaint) çağrılır: kumandanın bu kareki yön ve A basışını okur.</summary>
        void GezinmeBasla()
        {
            var t = _odakOnceki; _odakOnceki = _odakSimdi; _odakSimdi = t; _odakSimdi.Clear();
            _odakBas = false;
            _odakYatay = 0;
            if (_isaretciler.Count > 0) _padGezinme = _padKullaniliyor = false; // dokunuş ya da fare: çerçeveyi gizle
            else if (!OyunGirdisi.Bagli) _padKullaniliyor = false;
            else if (OyunGirdisi.Oynandi) _padKullaniliyor = true;

            bool kapsam = GezinmeKapsami && _alanId == "" && OyunGirdisi.Bagli;
            if (!kapsam) return;
            var yon = OyunGirdisi.GezinmeYonu();
            bool a = OyunGirdisi.KullanBasti;
            if (!_padGezinme)
            {
                // Turdan kumandayla gelindiyse seçim hemen görünür. Dokunuştan kumandaya geçerken ilk basış yalnız seçimi gösterir
                if (yon != Vector2Int.zero || a || _padKullaniliyor) _padGezinme = _padKullaniliyor = true;
                return;
            }
            if (!_odakVar) return;
            if (yon != Vector2Int.zero)
            {
                int i = OdakIndeksi(_odakOnceki);
                if (i >= 0 && _odakOnceki[i].Kaydirici && yon.y == 0) _odakYatay = yon.x;
                else OdakTasi(yon);
            }
            if (a) _odakBas = true;
        }

        /// <summary>Seçimi verilen yöndeki en uygun tuşa taşır (önceki karenin tuş listesinden).</summary>
        void OdakTasi(Vector2Int yon)
        {
            var d = new Vector2(yon.x, -yon.y); // ekranda y aşağı doğru artar
            var m = _odak.center;
            float enIyi = float.MaxValue;
            int sec = -1;
            for (int i = 0; i < _odakOnceki.Count; i++)
            {
                var r = _odakOnceki[i].R;
                if (AyniRect(r, _odak)) continue;
                var v = r.center - m;
                float ileri = Vector2.Dot(v, d);
                if (ileri <= 4f) continue;
                // Aynı sıra / sütundaki tuşlar (kenarları örtüşen) yan kayma cezası almaz
                bool ortusur = yon.x == 0
                    ? r.xMax > _odak.x && r.x < _odak.xMax
                    : r.yMax > _odak.y && r.y < _odak.yMax;
                float yan = ortusur ? 0f : Mathf.Abs(v.x * d.y - v.y * d.x);
                float skor = ileri + yan * 2.5f;
                if (skor < enIyi) { enIyi = skor; sec = i; }
            }
            if (sec >= 0) OdakSec(_odakOnceki[sec].R);
            else _odakAni = Time.unscaledTime - 0.06f;   // o yönde bir şey yok: çerçeve hafifçe titreşir, yer değiştirmez
        }

        void OdakSec(Rect r)
        {
            _odak = r;
            _odakAni = Time.unscaledTime;
            ses?.GezinmeTiki();
            Titret(HaptikTip.Tik);
        }

        /// <summary>Tik'ten çağrılır: dikdörtgeni seçilebilir yapar. A basıldıysa ve seçili olan buysa true.</summary>
        bool OdakKaydet(Rect r, bool kaydirici = false)
        {
            if (!GezinmeKapsami) return false;
            _odakSimdi.Add(new OdakAday { R = r, Kaydirici = kaydirici });
            if (_odakBas && _odakVar && AyniRect(r, _odak)) { _odakBas = false; return true; }
            return false;
        }

        /// <summary>Az önce kaydedilen tuşun önceliğini değiştirir (pencere açılınca ilk hangisi seçilsin).</summary>
        void OdakOnceligi(Rect r, int oncelik)
        {
            for (int i = _odakSimdi.Count - 1; i >= 0; i--)
                if (AyniRect(_odakSimdi[i].R, r))
                {
                    var a = _odakSimdi[i];
                    a.Oncelik = oncelik;
                    _odakSimdi[i] = a;
                    return;
                }
        }

        /// <summary>Kumandayla gezerken seçili olan bu mu. Listelerde seçim gezdikçe içerik de açılır, A'ya basmak gerekmez.</summary>
        bool OdakBurada(Rect r) => _padGezinme && _odakVar && _girdi && _alanId == "" && GezinmeKapsami && AyniRect(r, _odak);

        /// <summary>Seçili tuşta A basılı tutuluyor mu (basılı görünüm için).</summary>
        bool OdakBasili(Rect r) => OdakBurada(r) && OyunGirdisi.KullanBasili;

        /// <summary>Seçili kaydırıcıda bu kare sağ/sol: -1, 0, +1.</summary>
        int OdakKaydiriciAdimi(Rect r) => _odakYatay != 0 && _odakVar && AyniRect(r, _odak) ? _odakYatay : 0;

        /// <summary>LB / RB ile sekme ya da sayfa değiştirme: pencerede yazı alanı açık değilse -1, 0, +1.</summary>
        int PadSekme() => _girdi && _alanId == "" && GezinmeKapsami ? OyunGirdisi.YuvaAdimi : 0;

        /// <summary>
        /// Kaydir()'dan çağrılır. Seçili tuş listenin içindeyse onu görünür tutar; değilse sağ çubukla kaydırır.
        /// </summary>
        void GezinmeKaydir(Rect alan, ref float deger, float maks)
        {
            if (!GezinmeKapsami || !OyunGirdisi.Bagli || _alanId != "") return;
            bool odakIcinde = _padGezinme && _odakVar
                && _odak.center.x >= alan.x && _odak.center.x <= alan.xMax
                && _odak.yMax > alan.y && _odak.y < alan.yMax;
            float yeni = deger;
            if (odakIcinde)
            {
                if (_odak.yMax > alan.yMax - 6f) yeni = deger + (_odak.yMax - alan.yMax + 12f);
                else if (_odak.y < alan.y + 6f) yeni = deger + (_odak.y - alan.y - 12f);
            }
            // Sağ çubuk her durumda kaydırır. Seçili tuş listeden çıkarsa seçim içerikle birlikte kayar
            float sy = OyunGirdisi.Bakis().y;
            bool cubuk = sy != 0f;
            if (cubuk) yeni = deger - sy * 1300f * Time.unscaledDeltaTime;
            yeni = Mathf.Clamp(yeni, 0f, maks);
            float fark = yeni - deger;
            if (Mathf.Abs(fark) < 0.01f) return;
            deger = yeni;
            if (odakIcinde && !cubuk) { _odak.y -= fark; _odakCizim.y -= fark; } // seçili tuş içerikle birlikte kayar
        }

        /// <summary>Kumanda B: en üstteki şeyi kapatır. Ofiste açık eşyadan masaya, hazırlıktan çağrıya döner.</summary>
        void PadGeri()
        {
            if (_alanId != "" || !OyunGirdisi.KapatBasti) return;
            if (_katman != Katman.Yok)
            {
                _katman = Katman.Yok;
                _portalSlotHazir = false;
                return;
            }
            if (_ekran == Ekran.Ofis)
            {
                if (_bilgiAlet.HasValue) _bilgiAlet = null;
                else if (_hazirlik) _hazirlik = false;
                else if (_acikOge.HasValue) OfisOgesiKapat();
            }
        }

        /// <summary>OnGUI sonunda çağrılır: seçimi bu karenin tuşlarına oturtur, çerçeveyi ve tuş ipuçlarını çizer.</summary>
        void GezinmeBitir()
        {
            int baglam = GezinmeBaglami();
            if (baglam != _gezBaglam)
            {
                _gezBaglam = baglam;
                _odakVar = _odakHafiza.TryGetValue(baglam, out var eski);
                if (_odakVar) _odak = eski;
                _odakCerceveli = false;
            }
            if (!GezinmeKapsami || _odakSimdi.Count == 0) { _odakVar = _odakCerceveli = false; return; }

            if (_odakVar && OdakIndeksi(_odakSimdi) < 0)
            {
                // Seçili tuş yer değiştirdi ya da kayboldu: en yakınına geç
                float enYakin = float.MaxValue;
                int sec = 0;
                for (int i = 0; i < _odakSimdi.Count; i++)
                {
                    float dd = (_odakSimdi[i].R.center - _odak.center).sqrMagnitude;
                    if (dd < enYakin) { enYakin = dd; sec = i; }
                }
                _odak = _odakSimdi[sec].R;
            }
            if (!_odakVar)
            {
                int sec = 0, enIyi = int.MinValue;
                for (int i = 0; i < _odakSimdi.Count; i++)
                    if (_odakSimdi[i].Oncelik > enIyi) { enIyi = _odakSimdi[i].Oncelik; sec = i; }
                _odak = _odakSimdi[sec].R;
                _odakVar = true;
            }
            _odakHafiza[baglam] = _odak;

            if (!_padGezinme || _alanId != "") { _odakCerceveli = false; return; }
            if (_odak.width * _odak.height <= W * H * 0.5f) OdakCerceveCiz(); // ekranı kaplayan "dokun, geç" alanına çerçeve çizilmez
            PadIpuclariCiz();
        }

        /// <summary>Işıyan seçim çerçevesi: koyu dış kenar (açık kâğıtta da seçilsin), kehribar hale, parlak iç çizgi.</summary>
        void OdakCerceveCiz()
        {
            float t = Time.unscaledTime - _odakAni;
            if (!_odakCerceveli) { _odakCizim = _odak; _odakCerceveli = true; _odakAni = Time.unscaledTime; t = 0f; }
            float k = 1f - Mathf.Exp(-26f * Time.unscaledDeltaTime);
            _odakCizim = new Rect(Mathf.Lerp(_odakCizim.x, _odak.x, k), Mathf.Lerp(_odakCizim.y, _odak.y, k),
                Mathf.Lerp(_odakCizim.width, _odak.width, k), Mathf.Lerp(_odakCizim.height, _odak.height, k));
            float nabiz = 0.5f + 0.5f * Mathf.Sin(Time.unscaledTime * 4.2f);
            float pay = 7f + nabiz * 2.5f + 12f * Mathf.Exp(-t * 11f);
            float kose = Mathf.Min(18f, _odakCizim.height * 0.5f + pay);
            Rect Dis(float e) => new Rect(_odakCizim.x - pay - e, _odakCizim.y - pay - e, _odakCizim.width + (pay + e) * 2f, _odakCizim.height + (pay + e) * 2f);
            for (int i = 4; i >= 1; i--)
                Cerceve(Dis(i * 5f), new Color(Kehribar.r, Kehribar.g, Kehribar.b, (0.26f - i * 0.05f) * (0.7f + 0.3f * nabiz)), kose + i * 5f, 6f);
            Cerceve(Dis(2f), new Color(0.05f, 0.04f, 0.02f, 0.55f), kose + 2f, 8f);
            Cerceve(Dis(0f), new Color(1f, 0.86f, 0.52f, 0.92f + 0.08f * nabiz), kose, 4.5f);
            Kutu(_odakCizim, new Color(1f, 0.82f, 0.45f, 0.07f + 0.05f * nabiz + 0.16f * Mathf.Exp(-t * 9f)), Mathf.Min(14f, _odakCizim.height * 0.5f));
        }

        readonly List<(string harf, string yazi)> _padIpucu = new List<(string, string)>();

        void PadIpuclariCiz()
        {
            _padIpucu.Clear();
            _padIpucu.Add(("A", "Seç"));
            bool ofisBos = _ekran == Ekran.Ofis && _katman == Katman.Yok && !_acikOge.HasValue;
            if (_katman != Katman.Yok || (_ekran == Ekran.Ofis && _acikOge.HasValue) || _buyukFoto >= 0 || _buyukKlip >= 0) _padIpucu.Add(("B", "Geri"));
            if (_katman == Katman.Defter) _padIpucu.Add(("LB RB", "Sekme"));
            else if (_katman == Katman.Yok && _ekran == Ekran.Ofis && _acikOge.HasValue)
            {
                if (_acikOge.Value == Sekme.Tedarik) _padIpucu.Add(("LB RB", "Bölüm"));
                else if (_acikOge.Value == Sekme.Kitap) _padIpucu.Add(("LB RB", "Sayfa"));
                else if (_hazirlik && !_bilgiAlet.HasValue) _padIpucu.Add(("Y", "Alet bilgisi"));
            }
            bool mobil = MobilGorunum;
            float h = mobil ? 50f : 38f, hb = h - 12f;
            int boy = mobil ? 20 : 19;
            float en = 14f;
            foreach (var (harf, yazi) in _padIpucu) en += HarfEni(harf, hb) + 8f + YaziEni(yazi, boy, _govde) + 22f;
            // Boş ofiste altta tanıtım şeridi durur, ipucu üst ortaya geçer
            var r = ofisBos ? new Rect((W - en) * 0.5f, mobil ? 26f : 24f, en, h) : new Rect(W - _sagBosluk - en - 8f, H - h - 8f, en, h);
            Kutu(r, new Color(0.03f, 0.035f, 0.04f, 0.86f), h * 0.5f);
            Cerceve(r, PirincSoluk, h * 0.5f, 1.2f);
            float x = r.x + 14f;
            foreach (var (harf, yazi) in _padIpucu)
            {
                float he = HarfEni(harf, hb);
                var hr = new Rect(x, r.y + 6f, he, hb);
                Kutu(hr, Pirinc, hb * 0.5f);
                Yaz(hr, harf, mobil ? 18 : 17, Celik, TextAnchor.MiddleCenter, _baslik);
                x += he + 8f;
                float ye = YaziEni(yazi, boy, _govde);
                Yaz(new Rect(x, r.y, ye + 10f, h), yazi, boy, Metin, TextAnchor.MiddleLeft, _govde);
                x += ye + 22f;
            }
        }

        static float HarfEni(string harf, float boy) => harf.Length == 1 ? boy : boy + harf.Length * 9f;
    }
}
