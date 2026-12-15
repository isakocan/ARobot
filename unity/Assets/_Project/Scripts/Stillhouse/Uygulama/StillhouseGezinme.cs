using System.Collections.Generic;
using UnityEngine;

namespace ARaki.Stillhouse
{
    /// <summary>
    /// Kumandayla menülerde gezinme. Tıklanabilir her şey zaten Tik(r)'ten geçtiği için her kare Tik'e gelen
    /// dikdörtgenler "seçilebilir" listesine yazılır. D-pad / sol çubuk seçimi o yöndeki en yakın tuşa taşır,
    /// A seçili tuşa basar, seçili tuşun çevresine kehribar çerçeve çizilir. Ses kaydırıcısında sağ/sol değeri değiştirir.
    /// Kaydırılan listelerde seçim aşağı inince liste kendiliğinden kayar, sağ çubuk her listeyi ve yazıyı kaydırır.
    /// Turda (pencere açık değilken) ve tanıtımda kapalıdır: orada tuşlar doğrudan oyunu yönetir.
    /// Ekrana dokunulunca ya da fareyle tıklanınca çerçeve gizlenir, kumandaya yeniden basılınca döner.
    /// </summary>
    public sealed partial class StillhouseUygulama
    {
        struct OdakAday
        {
            public Rect R;
            public int Oncelik;     // 2: birincil tuş (ilk seçilen), 0: sıradan, -1: KAPAT (en son seçilen)
            public bool Kaydirici;
        }

        List<OdakAday> _odakOnceki = new List<OdakAday>();
        List<OdakAday> _odakSimdi = new List<OdakAday>();
        Rect _odak;
        bool _odakVar;
        bool _padKullaniliyor;      // son girdi kumandadan mı (turda tuş harfleri için)
        bool _padGezinme;           // son girdi kumandadan mı: çerçeve yalnız o zaman görünür
        bool _odakBas;              // bu kare A basıldı: seçili tuşa tıklanacak
        int _odakYatay;             // seçili kaydırıcıda bu kare sağ (+1) / sol (-1)
        (int, int) _gezBaglam = (-1, -1);

        bool GezinmeKapsami => _katman != Katman.Yok || (_ekran != Ekran.Tur && _ekran != Ekran.Tanitim);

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
                // İlk basış yalnız seçimi gösterir, yanlışlıkla bir şeye basılmasın
                if (yon != Vector2Int.zero || a) _padGezinme = true;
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
            if (sec >= 0) _odak = _odakOnceki[sec].R;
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

        /// <summary>Seçili tuşta A basılı tutuluyor mu (basılı görünüm için).</summary>
        bool OdakBasili(Rect r) =>
            _padGezinme && _odakVar && _alanId == "" && GezinmeKapsami && OyunGirdisi.KullanBasili && AyniRect(r, _odak);

        /// <summary>Seçili kaydırıcıda bu kare sağ/sol: -1, 0, +1.</summary>
        int OdakKaydiriciAdimi(Rect r) => _odakYatay != 0 && _odakVar && AyniRect(r, _odak) ? _odakYatay : 0;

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
            if (odakIcinde && !cubuk) _odak.y -= fark; // seçili tuş içerikle birlikte kayar
        }

        /// <summary>OnGUI sonunda çağrılır: seçimi bu karenin tuşlarına oturtur ve çerçeveyi çizer.</summary>
        void GezinmeBitir()
        {
            var baglam = ((int)_ekran, (int)_katman);
            if (baglam != _gezBaglam) { _gezBaglam = baglam; _odakVar = false; }
            if (!GezinmeKapsami || _odakSimdi.Count == 0) { _odakVar = false; return; }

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

            if (!_padGezinme || _alanId != "") return;
            if (_odak.width * _odak.height > W * H * 0.5f) return; // ekranı kaplayan "dokun, geç" alanına çerçeve çizilmez
            float nabiz = 0.65f + 0.35f * Mathf.Sin(Time.unscaledTime * 5f);
            var dis = new Rect(_odak.x - 6f, _odak.y - 6f, _odak.width + 12f, _odak.height + 12f);
            Cerceve(dis, new Color(Kehribar.r, Kehribar.g, Kehribar.b, nabiz), 16f, 3f);
        }
    }
}
