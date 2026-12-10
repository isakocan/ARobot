using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using ARaki.AR;
using ARaki.Net;
using ARaki.Robot;
using ARaki.Video;
using UnityEngine;

namespace ARaki.Stillhouse
{
    /// <summary>
    /// Stillhouse uygulamasının akışı: robota bağlanma (ya da robotsuz oyun), ofis (iş, posta, saha kitabı, raporlar,
    /// tedarik, robot standı, çalışan belgesi), hazırlık, tur, rapor ve son seçim. Robotu kapatma da buradan.
    /// Çizim StillhouseArayuz.cs (aynı sınıfın ikinci yarısı).
    /// </summary>
    public sealed partial class StillhouseUygulama : MonoBehaviour
    {
        [SerializeField] StillhouseVarliklar varliklar = new StillhouseVarliklar();
        [SerializeField] Camera kamera;
        [SerializeField] Renderer arkaPlan;
        [SerializeField] DerinlikGorunurlukSistemi derinlik;
        [SerializeField] KayitOynatici oynatici;
        [SerializeField] KameraUyumu uyum;
        [SerializeField] MidasDerinlik midas;
        [SerializeField] RealRobotLink link;
        [SerializeField] RobotVideo video;
        [SerializeField] Renderer kure;
        [SerializeField] StillhouseOyunYonetici cekirdek;
        [SerializeField] StillhouseSesKontrol ses;
        [SerializeField] TurOyunu tur;

        enum Ekran { Baglanti, Ofis, Tur, Rapor, Son }
        enum Sekme { Isler, Posta, Kitap, Raporlar, Tedarik, Robot, Belge }
        enum Katman { Yok, Defter, Menu, Kapi, Wifi, Onay, Adres }

        Ekran _ekran = Ekran.Baglanti;
        Sekme _sekme = Sekme.Isler;
        Katman _katman = Katman.Yok;
        bool _robotlu;
        IOyunKaynagi _kaynak;
        CanliOnKamera _canli;
        RobotOnu _robotOnu;
        ArucoKonumlayici _aruco;
        Transform _kuleKok;
        readonly RobotPanelClient _panel = new RobotPanelClient();
        string _panelMesaj = "";
        int _kameraMaske;
        bool _kayitVar;
        bool _hazirlik;                  // İşler sekmesinde yükleme ekranı
        TurAyari _isAyari;
        readonly Slot[] _yukleme = new Slot[3];
        KayitliRapor _gosterilenRapor;
        float _raporBaslangic;
        Action _onayEylem;
        string _onayBaslik = "", _onayMetin = "", _onayTus = "";
        List<SahaKitabi.Sayfa> _kitap;
        bool _otomatik;
        string _robotKapatildi = "";
        bool _oncekiBagli;
        bool _kurulumAcildi;
        string _agGecisHedef = "";
        float _agGecisAraZaman = -1f;
        bool _sifreGoster;

        // Kayıttaki işaretler (oda_15fps): 0 Kapı, 2 Sinyal Kulesi. Robotla ArUco gelene kadar aynı yerleşim
        // robotun başladığı yere göre kurulur.
        static readonly (string ad, float x, float z, float aci, bool kapi)[] Isaretler =
        {
            ("Kapı", 0f, 0f, 0f, true),
            ("Sinyal Kulesi", 2.494f, 2.1f, -1.5638f, false),
        };

        void Awake()
        {
            StillhouseGorsel.V = varliklar;
            ModelGorunum.HayaletShader = varliklar.hayalet;
            ModelGorunum.GolgeShader = varliklar.golge;
            _aruco = new ArucoKonumlayici();
            _aruco.HaritaDegisti += KuleHaritadanGuncelle;
        }

        IEnumerator Start()
        {
            Screen.sleepTimeout = SleepTimeout.NeverSleep;
            Application.targetFrameRate = 30;
            CizimOlceginiAyarla();
            _kameraMaske = kamera.cullingMask;
            Epostalar.Dagit();
            _kitap = SahaKitabi.Sayfalar(varliklar.sahaKitabi);
            if (oynatici != null) { oynatici.Klavye = false; oynatici.Oynuyor = false; }
            yield return null;   // KayitOynatici.Start kaydı yüklesin, MiDaS aboneliği kurulsun
            _kayitVar = oynatici != null && oynatici.Hazir;
            if (_kayitVar) { oynatici.DisHiz = 0f; oynatici.KareGoster(0); }
            KuleleriKur(false);
            yield return null;
            _robotOnu = new GameObject("RobotOnuYonetici").AddComponent<RobotOnu>();
            _robotOnu.Kur(kamera, Ilerleme.V.RobotOnu);
            SahneGizle(true);
            ses?.OrtamAyarla(false);
            ses?.OfisMuzigiAyarla(true, Ilerleme.V.TasmaOldu);
            _otomatik = !string.IsNullOrEmpty(Environment.GetEnvironmentVariable("ARAKI_SHOT_DIR"));
            if (_otomatik) StartCoroutine(EkranGoruntuleri(Environment.GetEnvironmentVariable("ARAKI_SHOT_DIR")));
        }

        void CizimOlceginiAyarla()
        {
            if (Application.isEditor) return;
            if (UnityEngine.Rendering.GraphicsSettings.currentRenderPipeline is UnityEngine.Rendering.Universal.UniversalRenderPipelineAsset urp)
                urp.renderScale = Mathf.Clamp(380f * 1.7f / Mathf.Max(1, Screen.height), 0.5f, 1f);
        }

        void KuleleriKur(bool robotlu)
        {
            if (_kuleKok != null) Destroy(_kuleKok.gameObject);
            _kuleKok = new GameObject("Kuleler").transform;
            tur.Kuleler.Clear();
            if (robotlu && _aruco != null)
            {
                foreach (var isr in _aruco.Isaretler) KuleEkleVeyaGuncelle(isr, false);
                return;
            }
            foreach (var (ad, x, z, aci, kapi) in Isaretler)
            {
                var n = new Vector2(Mathf.Sin(aci), Mathf.Cos(aci));
                var k = new Kule { Ad = ad, Konum = new Vector2(x, z), Normal = n, Kapi = kapi };
                k.Gorsel = KuleGorseli.Yap(_kuleKok, ad, kapi);
                k.Gorsel.transform.SetPositionAndRotation(new Vector3(x, 0f, z), Quaternion.LookRotation(new Vector3(n.x, 0f, n.y)));
                tur.Kuleler.Add(k);
            }
        }

        void KuleHaritadanGuncelle(ArucoKonumlayici.IsaretKaydi isr)
        {
            if (!_robotlu) return;
            KuleEkleVeyaGuncelle(isr, true);
        }

        void KuleEkleVeyaGuncelle(ArucoKonumlayici.IsaretKaydi isr, bool bildir)
        {
            if (_kuleKok == null) _kuleKok = new GameObject("Kuleler").transform;
            bool kapi = isr.id == 0;
            string ad = kapi ? "Kapı" : $"Sinyal Kulesi #{isr.id}";
            var n = new Vector2(Mathf.Sin(isr.aci), Mathf.Cos(isr.aci));
            var mevcut = tur.Kuleler.Find(x => x.Ad == ad);
            if (mevcut == null)
            {
                mevcut = new Kule { Ad = ad, Konum = new Vector2(isr.x, isr.z), Normal = n, Kapi = kapi };
                mevcut.Gorsel = KuleGorseli.Yap(_kuleKok, ad, kapi);
                tur.Kuleler.Add(mevcut);
                if (bildir) Toast($"{ad} ArUco haritasına eklendi.");
            }
            else
            {
                mevcut.Konum = new Vector2(isr.x, isr.z);
                mevcut.Normal = n;
            }
            mevcut.Gorsel.transform.SetPositionAndRotation(new Vector3(isr.x, 0f, isr.z), Quaternion.LookRotation(new Vector3(n.x, 0f, n.y)));
        }

        /// <summary>Ofiste ve bağlantı ekranında 3B sahne çizilmez, kamera işlenmez (pil ve ısı).</summary>
        void SahneGizle(bool gizle)
        {
            kamera.cullingMask = gizle ? 0 : _kameraMaske;
            if (_canli != null) _canli.Etkin = !gizle;
            if (_kayitVar) oynatici.enabled = !gizle && !_robotlu;
        }

        // ------------------------------------------------------------ bağlantı
        bool RobotBagli => link != null && link.IsConnected && !link.Demo;
        bool RobotGoruntu => RobotBagli && video != null && video.HasFrame;

        void RobotlaOyna()
        {
            _robotlu = true;
            if (_canli == null)
            {
                _canli = new GameObject("CanliOnKamera").AddComponent<CanliOnKamera>();
                _canli.Kur(video, kure, kamera, arkaPlan, uyum, midas);
            }
            else
            {
                _canli.ArkaPlanaBagla();
            }
            if (_kayitVar) { oynatici.DisHiz = 0f; oynatici.enabled = false; }
            Ilerleme.V.RobotAdresi = link.Host ?? "";
            Ilerleme.Kaydet();
            OfiseGec();
        }

        void RobotsuzOyna()
        {
            if (!_kayitVar) return;
            _robotlu = false;
            OnKameraGeometrisi.Uygula(kamera, arkaPlan, CanliOnKamera.En, CanliOnKamera.Boy, CanliOnKamera.YatayFov, CanliOnKamera.Egim);
            OfiseGec();
        }

        void OfiseGec()
        {
            _ekran = Ilerleme.SonSecimBekliyor ? Ekran.Son : Ekran.Ofis;
            _katman = Katman.Yok;
            _hazirlik = false;
            SahneGizle(true);
            ses?.OrtamAyarla(false);
            ses?.OfisMuzigiAyarla(true, Ilerleme.V.TasmaOldu);
            int yeni = Epostalar.Dagit();
            if (yeni > 0) ses?.EpostaGeldi();
        }

        void RobotuKapat()
        {
            string host = link != null ? link.Host : null;
            if (string.IsNullOrEmpty(host)) { _robotKapatildi = "Robot bağlı değil."; return; }
            _robotKapatildi = "Kapatma isteği gönderiliyor…";
            StartCoroutine(_panel.Post(host, "/api/guc", "{\"islem\":\"kapat\"}", (ok, hata) =>
            {
                _robotKapatildi = ok ? "Robot kapanıyor. Işıklar sönünce şalteri kapatabilirsin." : hata;
                if (ok && tur.Aktif) tur.Iptal();
                if (ok) { _ekran = Ekran.Baglanti; _robotlu = false; SahneGizle(true); }
            }));
        }

        void WifiYenile()
        {
            if (link != null && !string.IsNullOrEmpty(link.Host)) StartCoroutine(_panel.Refresh(link.Host));
        }

        void RobotuYenidenBaslat()
        {
            string host = link != null ? link.Host : null;
            if (string.IsNullOrEmpty(host)) return;
            _panelMesaj = "Robot yeniden başlatılıyor…";
            StartCoroutine(_panel.Post(host, "/api/guc", RobotPanelClient.Json("islem", "yeniden"), (ok, hata) =>
            {
                _panelMesaj = ok ? "Robot yeniden başlıyor (~1 dk). Açılınca otomatik bağlanacak." : hata;
                if (ok) { _agGecisAraZaman = Time.unscaledTime + 15f; }
            }));
        }

        void KurulumModunaAl()
        {
            string host = link != null ? link.Host : null;
            if (string.IsNullOrEmpty(host)) return;
            _panelMesaj = "Robot kurulum ağına geçiyor…";
            StartCoroutine(_panel.Post(host, "/api/kurulum-modu", "{}", (ok, hata) =>
            {
                string ap = _panel.Status != null && !string.IsNullOrEmpty(_panel.Status.kurulum_agi) ? _panel.Status.kurulum_agi : "Robot-XXXX";
                _panelMesaj = ok ? $"Robot '{ap}' ağını açıyor. Telefonu o ağa bağlayıp dönünce Wi-Fi seçimi açılır." : hata;
                if (ok) { _kurulumAcildi = false; _agGecisAraZaman = Time.unscaledTime + 6f; }
            }));
        }

        static void WifiAyarlariniAc()
        {
#if UNITY_ANDROID && !UNITY_EDITOR
            try
            {
                using (var up = new AndroidJavaClass("com.unity3d.player.UnityPlayer"))
                using (var act = up.GetStatic<AndroidJavaObject>("currentActivity"))
                using (var intent = new AndroidJavaObject("android.content.Intent", "android.settings.WIFI_SETTINGS"))
                    act.Call("startActivity", intent);
            }
            catch (Exception e) { Debug.LogWarning("[Stillhouse] Wi-Fi ayarları açılamadı: " + e.Message); }
#endif
        }

        // ------------------------------------------------------------ iş
        TurAyari SiradakiIs()
        {
            var v = Ilerleme.V;
            var a = new TurAyari { Asama = Ilerleme.Asama };
            if (!v.EgitimBitti) { a.Egitim = true; a.Asama = OyunAsamasi.Tespit; a.Sabit = YaratikId.Karakoncolos; return a; }
            if (Ilerleme.SonIsHazir) { a.SonIs = true; a.Asama = OyunAsamasi.Tasma; return a; }
            a.Zorluk = a.Asama == OyunAsamasi.Sonsuz ? v.SonsuzZorluk : Mathf.Clamp(1 + Ilerleme.Seviye / 3, 1, 4);
            a.YakalamaIsi = a.Asama >= OyunAsamasi.Yakalama && v.IsNo % 2 == 0;
            return a;
        }

        void HazirligaGec()
        {
            _isAyari = SiradakiIs();
            _hazirlik = true;
            if (_isAyari.Egitim)
            {
                _yukleme[0] = Slot.Tur(TurAleti.Mum);
                _yukleme[1] = Slot.Tur(TurAleti.Tuz);
                _yukleme[2] = default;
            }
            else
            {
                _yukleme[0] = Slot.Tur(TurAleti.Mum);
                _yukleme[1] = Slot.Tur(TurAleti.Diyapazon);
                _yukleme[2] = _isAyari.YakalamaIsi ? default : Slot.Tur(TurAleti.Tuz);
            }
        }

        void YuklemeDegistir(Slot s)
        {
            for (int i = 0; i < 3; i++)
                if (_yukleme[i].Dolu && _yukleme[i].Yakalama == s.Yakalama && _yukleme[i].Alet == s.Alet) { _yukleme[i] = default; return; }
            for (int i = 0; i < 3; i++)
                if (!_yukleme[i].Dolu) { _yukleme[i] = s; ses?.CemberSecildi(); return; }
            ses?.DonanimUyariCal();
        }

        void TuruBaslat()
        {
            if (_robotlu && !RobotBagli) { Toast("Robot bağlı değil. Bağlantı ekranından bağlan ya da robotsuz oyna."); return; }
            var ayar = _isAyari ?? SiradakiIs();
            for (int i = 0; i < 3; i++) ayar.Yukleme[i] = _yukleme[i];
            KuleleriKur(_robotlu);
            if (_robotlu)
            {
                _kaynak = new RobotKaynagi(link, _canli, derinlik, _aruco);
                tur.Link = link;
            }
            else
            {
                oynatici.enabled = true;
                oynatici.KareGoster(0);
                _kaynak = new KayitKaynagi(oynatici);
                tur.Link = null;
            }
            derinlik?.HaritayiSifirla();
            tur.Kaynak = _kaynak;
            tur.Derinlik = derinlik;
            tur.Ses = ses;
            tur.Cekirdek = cekirdek;
            SahneGizle(false);
            ses?.OfisMuzigiAyarla(false);
            ses?.OrtamAyarla(true);
            tur.Baslat(ayar);
            _ekran = Ekran.Tur;
            _katman = Katman.Yok;
            _hazirlik = false;
            if (_robotlu) tur.Buzzer("EF_ZIL");
        }

        void TuruBitir()
        {
            var r = tur.Bitir();
            RaporGoster(r);
        }

        void RaporGoster(KayitliRapor r)
        {
            _gosterilenRapor = r;
            _raporBaslangic = Time.unscaledTime;
            _ekran = Ekran.Rapor;
            _katman = Katman.Yok;
            SahneGizle(true);
            ses?.OrtamAyarla(false);
            _sonDaktilo = 0;
        }

        void TuruBirak()
        {
            tur.Iptal();
            OfiseGec();
        }

        void SonSec(int secim)
        {
            Ilerleme.V.Son = secim;
            Ilerleme.Kaydet();
            Epostalar.Dagit();
            _ekran = Ekran.Son;
        }

        // ------------------------------------------------------------ her kare
        void Update()
        {
            Isaretcileri();
            bool bagli = RobotBagli;
            if (bagli && !_oncekiBagli)
            {
                WifiYenile();
                if (_agGecisHedef != "")
                {
                    Toast($"Robot yeni ağa bağlandı ({link.Host}).");
                    _agGecisHedef = "";
                    _agGecisAraZaman = -1f;
                }
            }
            if (!bagli && _oncekiBagli) _kurulumAcildi = false;
            _oncekiBagli = bagli;

            // Robot kurulum modundaysa (kendi Robot-XXXX ağını açtıysa) Wi-Fi seçimini otomatik öne getir
            if (bagli && _ekran == Ekran.Baglanti && _katman == Katman.Yok && !_kurulumAcildi && _panel.Status?.mod == "kurulum")
            {
                _kurulumAcildi = true;
                _katman = Katman.Wifi;
                Toast("Robot kurulum ağında. Oynamak istediğin Wi-Fi ağını seç.");
            }
            if (_agGecisAraZaman > 0f && Time.unscaledTime >= _agGecisAraZaman)
            {
                _agGecisAraZaman = -1f;
                link?.FindRobot();
            }

            if (_ekran == Ekran.Tur)
            {
                _robotOnu?.KancadakiAlet(tur.SeciliYakalama >= 0 && tur.Slotlar[tur.SeciliYakalama].Dolu ? tur.Slotlar[tur.SeciliYakalama].Alet : -1, tur.YakalamaDolum, tur.YakalamaTehlike);
                if (_robotlu && !bagli && tur.Aktif) tur.Sur(Vector2.zero);
            }
            else if (bagli && _aruco != null)
            {
                // Bağlantı ve ofis ekranında da canlı ArUco durumunu ve oda haritasını güncelle
                _aruco.Guncelle(link.Status, Time.deltaTime);
            }
            if ((_katman == Katman.Wifi || (_ekran == Ekran.Baglanti && bagli && _panel.Status == null)) && Time.unscaledTime - _panel.StatusAt > 3f && !_panel.Busy)
                WifiYenile();
        }

        void OnApplicationFocus(bool odak)
        {
            // Kullanıcı Android Wi-Fi ayarlarından (örn. Robot-XXXX veya ev ağına geçip) dönünce hemen robotu ara
            if (odak && !RobotBagli && link != null && !link.Searching && !link.Demo)
                link.FindRobot();
        }

        void OnApplicationPause(bool durdu)
        {
            if (durdu) { tur.Sur(Vector2.zero); _kaynak?.Durdur(); Ilerleme.Kaydet(); }
        }

        void OnApplicationQuit()
        {
            _kaynak?.Durdur();
            Ilerleme.Kaydet();
        }

        // ------------------------------------------------------------ ekran görüntüsü (PC doğrulaması)
        IEnumerator EkranGoruntuleri(string klasor)
        {
            Directory.CreateDirectory(klasor);
            IEnumerator Cek(string ad, int bekle = 6)
            {
                for (int i = 0; i < bekle; i++) yield return null;
                yield return new WaitForEndOfFrame();
                ScreenCapture.CaptureScreenshot(Path.Combine(klasor, ad + ".png"));
                yield return null;
                yield return null;
            }
            yield return Cek("01_baglanti", 20);
            RobotsuzOyna();
            yield return Cek("02_ofis_isler");
            _sekme = Sekme.Posta; yield return Cek("03_ofis_posta");
            _sekme = Sekme.Kitap; yield return Cek("04_ofis_kitap");
            _sekme = Sekme.Tedarik; yield return Cek("05_ofis_tedarik");
            _sekme = Sekme.Robot; yield return Cek("06_ofis_robot");
            _sekme = Sekme.Belge; yield return Cek("07_ofis_belge");
            _sekme = Sekme.Isler; HazirligaGec(); yield return Cek("08_hazirlik");
            TuruBaslat();
            // Biraz ileri sür
            float t0 = Time.time;
            while (Time.time - t0 < 6f) { tur.Sur(new Vector2(0f, 1f)); yield return null; }
            tur.Sur(Vector2.zero);
            yield return Cek("09_tur_kaput", 20);
            _otoCember = true; yield return Cek("10_tur_cember"); _otoCember = false;
            _katman = Katman.Defter; yield return Cek("11_defter"); _katman = Katman.Yok;
            _robotOnu.ModAyarla(1); yield return Cek("12_tur_gizli");
            _robotOnu.ModAyarla(2); yield return Cek("13_tur_kanca");
            _robotOnu.ModAyarla(0);
            _katman = Katman.Menu; yield return Cek("14_menu"); _katman = Katman.Yok;
            _katman = Katman.Kapi; yield return Cek("15_kapi"); _katman = Katman.Yok;
            TuruBitir();
            for (int i = 0; i < 150; i++) yield return null;
            yield return Cek("16_rapor");
            Debug.Log("[Stillhouse] ekran görüntüleri: " + klasor);
            Application.Quit();
        }
        bool _otoCember;
    }
}
