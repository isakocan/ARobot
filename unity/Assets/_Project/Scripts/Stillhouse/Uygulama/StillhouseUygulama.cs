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
    /// Stillhouse Inc. ana akışı:
    ///   - Açılışta kayıtlı Wi-Fi üzerinden robotu sessizce arar, bulunca beklemeden oyuna girer.
    ///   - İlk açılışta 3B ofiste kısa sinematik tanıtım oynatır (tek dokunuşla geçilebilir).
    ///   - 3B ofiste her eşyaya dokunulunca kamera o eşyaya yaklaşır ve ilgili panel açılır.
    ///   - Çoklu Wi-Fi kaydetme (/api/kaydet) ve onaylı geçiş (/api/baglan) destekler.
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

        enum Ekran { Baglanti, Tanitim, Ofis, Tur, Rapor, Son }
        enum Sekme { Isler, Posta, Kitap, Raporlar, Tedarik, Robot, Belge }
        enum Katman { Yok, Defter, Menu, Kapi, Wifi, Onay }

        Ekran _ekran = Ekran.Baglanti;
        Sekme? _acikOge;                 // null = 3B ofis masası tamamen açık
        Katman _katman = Katman.Yok;
        bool _robotlu;
        IOyunKaynagi _kaynak;
        CanliOnKamera _canli;
        RobotOnu _robotOnu;
        OfisSahnesi _ofis;
        ArucoKonumlayici _aruco;
        Transform _kuleKok;
        readonly RobotPanelClient _panel = new RobotPanelClient();
        string _panelMesaj = "";
        int _kameraMaske;
        bool _kayitVar;
        bool _hazirlik;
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
        bool _otoGecisEngel;             // kullanıcı bilinçli olarak bağlantı ekranına döndüyse tekrar hemen ofise atma
        float _aramaBaslangic;
        float _tanitimBaslangic;
        const float TanitimSuresi = 18f;
        string _agGecisHedef = "";
        float _agGecisAraZaman = -1f;
        bool _sifreGoster;
        readonly Dictionary<string, string> _kaydedilenAglar = new Dictionary<string, string>();
        bool _demoWifiKurulum;           // sadece otomatik ekran görüntüsü doğrulamasında kurulum görünümü

        // Kayıttaki işaretler (oda_15fps): 0 Kapı, 2 Sinyal Kulesi.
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
            _aruco.IsaretKilitlendi += KuleSinyalAnimasyonu;
        }

        void KuleSinyalAnimasyonu(int id)
        {
            if (!_robotlu || _ekran != Ekran.Tur) return;
            string ad = id == 0 ? "Kapı" : $"Sinyal Kulesi #{id}";
            var k = tur?.Kuleler?.Find(x => x.Ad == ad);
            if (k?.Gorsel != null)
            {
                SinyalIsini.Baslat(k.Gorsel.transform);
                ses?.CemberSecildi();
                Toast($"{ad} sinyali kilitlendi.");
            }
        }

        IEnumerator Start()
        {
            Screen.sleepTimeout = SleepTimeout.NeverSleep;
            Application.targetFrameRate = 30;
            CizimOlceginiAyarla();
            _kameraMaske = kamera.cullingMask;
            _aramaBaslangic = Time.unscaledTime;
            Epostalar.Dagit();
            _kitap = SahaKitabi.Sayfalar(varliklar.sahaKitabi);
            if (oynatici != null) { oynatici.Klavye = false; oynatici.Oynuyor = false; }
            // Canlı robot modunda MiDaS derinliği KayitOynatici'dan bağımsız olarak doğrudan sisteme akar
            if (midas != null)
                midas.DerinlikHazir += (z, w, h) =>
                {
                    if (_robotlu && _ekran == Ekran.Tur) derinlik?.DerinlikKaresiIsle(z, w, h);
                };
            yield return null;   // KayitOynatici.Start kaydı yüklesin
            _kayitVar = oynatici != null && oynatici.Hazir;
            if (_kayitVar) { oynatici.DisHiz = 0f; oynatici.KareGoster(0); }
            KuleleriKur(false);
            yield return null;
            _robotOnu = new GameObject("RobotOnuYonetici").AddComponent<RobotOnu>();
            _robotOnu.Kur(kamera, Ilerleme.V.RobotOnu);
            _ofis = new GameObject("OfisSahnesi").AddComponent<OfisSahnesi>();
            _ofis.Kur(varliklar, kamera);
            _ofis.ModAyarla(OfisSahnesi.KameraModu.Baglanti, "", 0f, Ilerleme.V.TasmaOldu, true);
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
                urp.renderScale = Mathf.Clamp(380f * 1.7f / Mathf.Max(1, Screen.height), 0.65f, 1f);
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
                if (bildir) Toast($"{ad} oda haritasına eklendi.");
            }
            else
            {
                mevcut.Konum = new Vector2(isr.x, isr.z);
                mevcut.Normal = n;
            }
            mevcut.Gorsel.transform.SetPositionAndRotation(new Vector3(isr.x, 0f, isr.z), Quaternion.LookRotation(new Vector3(n.x, 0f, n.y)));
        }

        /// <summary>Tur dışında saha kamerası kapanır, 3B ofis sahnesi açılır (pil ve net görüntü).</summary>
        void SahneGizle(bool gizle)
        {
            if (kamera != null)
            {
                kamera.enabled = !gizle;
                kamera.cullingMask = gizle ? 0 : _kameraMaske;
            }
            if (_ofis != null) _ofis.Etkin = gizle;
            if (_canli != null) _canli.Etkin = !gizle;
            if (_kayitVar) oynatici.enabled = !gizle && !_robotlu;
        }

        // ------------------------------------------------------------ bağlantı & giriş
        bool RobotBagli => link != null && link.IsConnected && !link.Demo;
        bool RobotGoruntu => RobotBagli && video != null && video.HasFrame;

        void RobotlaOyna()
        {
            _robotlu = true;
            _otoGecisEngel = false;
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
            OyunaGir();
        }

        void RobotsuzOyna()
        {
            if (!_kayitVar) return;
            _robotlu = false;
            _otoGecisEngel = false;
            OnKameraGeometrisi.Uygula(kamera, arkaPlan, CanliOnKamera.En, CanliOnKamera.Boy, CanliOnKamera.YatayFov, CanliOnKamera.Egim);
            OyunaGir();
        }

        void OyunaGir()
        {
            if (!Ilerleme.V.TanitimIzlendi && !_otomatik)
            {
                TanitimiBaslat();
                return;
            }
            OfiseGec();
        }

        void TanitimiBaslat()
        {
            _ekran = Ekran.Tanitim;
            _katman = Katman.Yok;
            _acikOge = null;
            _hazirlik = false;
            _tanitimBaslangic = Time.unscaledTime;
            SahneGizle(true);
            _ofis?.ModAyarla(OfisSahnesi.KameraModu.Tanitim, "", 0f, Ilerleme.V.TasmaOldu, true);
            ses?.OrtamAyarla(false);
            ses?.OfisMuzigiAyarla(true, Ilerleme.V.TasmaOldu);
        }

        void TanitimiBitir()
        {
            if (!Ilerleme.V.TanitimIzlendi)
            {
                Ilerleme.V.TanitimIzlendi = true;
                Ilerleme.Kaydet();
            }
            OfiseGec();
        }

        void OfiseGec()
        {
            _ekran = Ilerleme.SonSecimBekliyor ? Ekran.Son : Ekran.Ofis;
            _katman = Katman.Yok;
            _acikOge = null;
            _hazirlik = false;
            SahneGizle(true);
            _ofis?.ModAyarla(OfisSahnesi.KameraModu.Ofis, "", 0f, Ilerleme.V.TasmaOldu);
            ses?.OrtamAyarla(false);
            ses?.OfisMuzigiAyarla(true, Ilerleme.V.TasmaOldu);
            int yeni = Epostalar.Dagit();
            if (yeni > 0) ses?.EpostaGeldi();
        }

        void OfisOgesiAc(Sekme s, bool aninda = false)
        {
            _acikOge = s;
            _hazirlik = false;
            _ofis?.ModAyarla(OfisSahnesi.KameraModu.Odak, s.ToString(), 0f, Ilerleme.V.TasmaOldu, aninda);
            ses?.DefterAcildi();
        }

        void OfisOgesiKapat(bool aninda = false)
        {
            _acikOge = null;
            _hazirlik = false;
            _ofis?.ModAyarla(OfisSahnesi.KameraModu.Ofis, "", 0f, Ilerleme.V.TasmaOldu, aninda);
        }

        void BaglantiyaDon()
        {
            _otoGecisEngel = true;
            _ekran = Ekran.Baglanti;
            _katman = Katman.Yok;
            _acikOge = null;
            _aramaBaslangic = Time.unscaledTime;
            SahneGizle(true);
            _ofis?.ModAyarla(OfisSahnesi.KameraModu.Baglanti, "", 0f, Ilerleme.V.TasmaOldu);
        }

        void RobotuKapat()
        {
            string host = link != null ? link.Host : null;
            if (string.IsNullOrEmpty(host)) { _robotKapatildi = "Robot bağlı değil."; return; }
            _robotKapatildi = "Robot kapanıyor…";
            StartCoroutine(_panel.Post(host, "/api/guc", "{\"islem\":\"kapat\"}", (ok, hata) =>
            {
                _robotKapatildi = ok ? "Robot kapanıyor. Işıklar sönünce şalteri kapatabilirsin." : hata;
                if (ok && tur.Aktif) tur.Iptal();
                if (ok) { _robotlu = false; BaglantiyaDon(); }
            }));
        }

        void WifiYenile()
        {
            if (link != null && !string.IsNullOrEmpty(link.Host)) StartCoroutine(_panel.Refresh(link.Host));
        }

        void AgKaydet(string ssid, string sifre)
        {
            if (string.IsNullOrEmpty(ssid)) return;
            _kaydedilenAglar[ssid] = sifre ?? "";
            if (!RobotBagli) { Toast($"'{ssid}' kaydedildi."); return; }
            _panelMesaj = $"'{ssid}' kaydediliyor…";
            StartCoroutine(_panel.Post(link.Host, "/api/kaydet", RobotPanelClientJson(ssid, sifre ?? ""), (ok, hata) =>
            {
                if (ok)
                {
                    _panelMesaj = $"'{ssid}' kaydedildi. İstersen başka bir ağ daha kaydedebilir ya da Bağlan'a basabilirsin.";
                    Toast($"'{ssid}' kaydedildi.");
                    WifiYenile();
                }
                else
                {
                    // Eski robot panelinde /api/kaydet yoksa yerel listede tut, Bağlan sırasında kullan
                    _panelMesaj = $"'{ssid}' bağlanmaya hazır. Bağlan tuşuna basınca robota kaydedilecek.";
                    Toast($"'{ssid}' bağlanmaya hazır.");
                }
            }));
        }

        void AgaBaglan(string ssid, string sifre)
        {
            if (!RobotBagli || string.IsNullOrEmpty(ssid)) return;
            string kullanSifre = !string.IsNullOrEmpty(sifre) ? sifre : (_kaydedilenAglar.TryGetValue(ssid, out var ks) ? ks : "");
            string json = RobotPanelClientJson(ssid, kullanSifre);
            _panelMesaj = $"Robot '{ssid}' ağına geçiyor…";
            _agGecisHedef = ssid;
            _otoGecisEngel = false;
            StartCoroutine(_panel.Post(link.Host, "/api/baglan", json, (ok, hata) =>
            {
                if (ok)
                {
                    _panelMesaj = $"Robot '{ssid}' ağına bağlanıyor. Telefonunu da '{ssid}' ağına bağla, oyun otomatik açılacak.";
                    _agGecisAraZaman = Time.unscaledTime + 6f;
                    _katman = Katman.Yok;
                    Toast($"Robot '{ssid}' ağına geçiyor. Telefonu da aynı ağa bağla.");
                }
                else
                {
                    _panelMesaj = hata;
                    _agGecisHedef = "";
                }
            }));
            _alanId = "";
        }

        void RobotuYenidenBaslat()
        {
            string host = link != null ? link.Host : null;
            if (string.IsNullOrEmpty(host)) return;
            _panelMesaj = "Robot yeniden başlatılıyor…";
            StartCoroutine(_panel.Post(host, "/api/guc", RobotPanelClient.Json("islem", "yeniden"), (ok, hata) =>
            {
                _panelMesaj = ok ? "Robot yeniden başlıyor, açılınca otomatik bağlanacak." : hata;
                if (ok) { _agGecisAraZaman = Time.unscaledTime + 15f; }
            }));
        }

        void KurulumModunaAl()
        {
            string host = link != null ? link.Host : null;
            if (string.IsNullOrEmpty(host)) return;
            _panelMesaj = "Robot kendi kurulum ağına geçiyor…";
            StartCoroutine(_panel.Post(host, "/api/kurulum-modu", "{}", (ok, hata) =>
            {
                string ap = _panel.Status != null && !string.IsNullOrEmpty(_panel.Status.kurulum_agi) ? _panel.Status.kurulum_agi : "Robot-XXXX";
                _panelMesaj = ok ? $"Robot '{ap}' ağını açıyor. Telefonun Wi-Fi ayarlarından seçip geri dön." : hata;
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
            _acikOge = Sekme.Isler;
            _hazirlik = true;
            _ofis?.ModAyarla(OfisSahnesi.KameraModu.Odak, "Isler", 0f, Ilerleme.V.TasmaOldu);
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
            if (_robotlu && !RobotBagli) { Toast("Robot bağlı değil. Bağlantı ekranından kontrol et."); return; }
            var ayar = _isAyari ?? SiradakiIs();
            for (int i = 0; i < 3; i++) ayar.Yukleme[i] = _yukleme[i];
            KuleleriKur(_robotlu);
            if (_robotlu)
            {
                _aruco?.OturumSifirla();
                if (_canli != null) { _canli.BakisYaw = 0f; _canli.BakisPitch = 0f; }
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
            _acikOge = null;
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
            _acikOge = null;
            SahneGizle(true);
            _ofis?.ModAyarla(OfisSahnesi.KameraModu.Ofis, "", 0f, Ilerleme.V.TasmaOldu);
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
                    Toast($"Robot '{_agGecisHedef}' ağına bağlandı.");
                    _agGecisHedef = "";
                    _agGecisAraZaman = -1f;
                }
            }
            if (!bagli && _oncekiBagli) _kurulumAcildi = false;
            _oncekiBagli = bagli;

            // Akıllı açılış: kayıtlı Wi-Fi'da robot bulunduysa beklemeden oyuna gir; kurulum ağındaysa Wi-Fi ekranını aç
            if (bagli && _ekran == Ekran.Baglanti && _katman == Katman.Yok && !_otomatik)
            {
                var st = _panel.Status;
                if (st != null && st.mod == "kurulum")
                {
                    if (!_kurulumAcildi)
                    {
                        _kurulumAcildi = true;
                        _katman = Katman.Wifi;
                    }
                }
                else if (st != null && st.mod == "istemci" && !_otoGecisEngel)
                {
                    RobotlaOyna();
                }
            }

            if (_ekran == Ekran.Tanitim)
            {
                float oran = Mathf.Clamp01((Time.unscaledTime - _tanitimBaslangic) / TanitimSuresi);
                _ofis?.ModAyarla(OfisSahnesi.KameraModu.Tanitim, "", oran, Ilerleme.V.TasmaOldu);
                if (oran >= 1f && !_otomatik) TanitimiBitir();
            }

            if (_agGecisAraZaman > 0f && Time.unscaledTime >= _agGecisAraZaman)
            {
                _agGecisAraZaman = -1f;
                link?.FindRobot();
            }

            if (_ekran == Ekran.Tur)
            {
                // Seçili slot boşaldıysa bir sonraki dolu slota geç
                if (_seciliSlot < 0 || _seciliSlot >= 3 || !tur.Slotlar[_seciliSlot].Dolu)
                {
                    _seciliSlot = -1;
                    for (int i = 0; i < 3; i++) if (tur.Slotlar[i].Dolu) { _seciliSlot = i; break; }
                }
                int kancaSlot = tur.SeciliYakalama >= 0 && tur.Slotlar[tur.SeciliYakalama].Dolu ? tur.SeciliYakalama : _seciliSlot;
                _robotOnu?.BakisGuncelle(_canli != null ? _canli.BakisYaw : 0f, _canli != null ? _canli.BakisPitch : 0f);
                _robotOnu?.RafVeKancaGuncelle(tur.Slotlar, kancaSlot, tur.YakalamaDolum, tur.YakalamaTehlike);
                if (_robotlu && !bagli && tur.Aktif) tur.Sur(Vector2.zero);
            }
            else if (bagli && _aruco != null)
            {
                _aruco.Guncelle(link.Status, Time.deltaTime);
            }

            if ((_katman == Katman.Wifi || (_ekran == Ekran.Baglanti && bagli && _panel.Status == null)) && Time.unscaledTime - _panel.StatusAt > 3f && !_panel.Busy)
                WifiYenile();
        }

        void OnApplicationFocus(bool odak)
        {
            if (odak && !RobotBagli && link != null && !link.Searching && !link.Demo)
            {
                _aramaBaslangic = Time.unscaledTime;
                link.FindRobot();
            }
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
            IEnumerator Cek(string ad, int bekle = 8)
            {
                for (int i = 0; i < bekle; i++) yield return null;
                yield return new WaitForEndOfFrame();
                ScreenCapture.CaptureScreenshot(Path.Combine(klasor, ad + ".png"));
                yield return null;
                yield return null;
            }
            // 1) Açılış (otomatik arama + kurulum teklifi)
            _aramaBaslangic = Time.unscaledTime - 10f;
            _ofis?.ModAyarla(OfisSahnesi.KameraModu.Baglanti, "", 0f, false, true);
            yield return Cek("01_acilis", 16);

            // 2) Wi-Fi Kurulum ekranı önizlemesi
            _demoWifiKurulum = true;
            _katman = Katman.Wifi;
            yield return Cek("02_wifi_kurulum", 10);
            _katman = Katman.Yok;
            _demoWifiKurulum = false;

            // 3) Sinematik tanıtım (orta kare)
            _robotlu = false;
            OnKameraGeometrisi.Uygula(kamera, arkaPlan, CanliOnKamera.En, CanliOnKamera.Boy, CanliOnKamera.YatayFov, CanliOnKamera.Egim);
            _ekran = Ekran.Tanitim;
            _tanitimBaslangic = Time.unscaledTime - 5.2f;
            _ofis?.ModAyarla(OfisSahnesi.KameraModu.Tanitim, "", 0.40f, false, true);
            yield return Cek("03_tanitim", 10);

            // 4) Gerçek 3B Ofis (tam görünüm, sol menü yok!)
            OfiseGec();
            _ofis?.ModAyarla(OfisSahnesi.KameraModu.Ofis, "", 0f, false, true);
            yield return Cek("04_ofis_3b", 12);

            // 5) 3B Ofis: Bilgisayar (CRT görev ekranı)
            OfisOgesiAc(Sekme.Isler, true);
            yield return Cek("05_ofis_bilgisayar", 10);

            // 6) 3B Ofis: Market (3B robot üstünde etkileşimli yükseltmeler!)
            OfisOgesiAc(Sekme.Tedarik, true);
            yield return Cek("06_ofis_market", 10);

            // 7) 3B Ofis: Saha Kitabı (kartlı yeni düzen + 3B hayalet portresi)
            OfisOgesiAc(Sekme.Kitap, true);
            yield return Cek("07_ofis_kitap", 10);

            // 8) 3B Ofis: Çalışan Belgesi (yeni kimlik kartı tasarımı)
            OfisOgesiAc(Sekme.Belge, true);
            yield return Cek("08_ofis_belge", 10);

            // 9) 3B Ofis: Robot Standı
            OfisOgesiAc(Sekme.Robot, true);
            yield return Cek("09_ofis_robot", 10);

            // 10) Hazırlık (10 alet + 3 slot)
            HazirligaGec();
            yield return Cek("10_hazirlik", 8);

            // 11) Tur: Tam ekran 3B Kapı, yeni zarif kaput, envanter çubuğu, ayrı Far/Foto/Telsiz + Termometre
            TuruBaslat();
            yield return Cek("11_tur_yeni_hud", 18);

            // 12) Yeni Defter (renkli enerji kartları + 3B yaratık kataloğu)
            _katman = Katman.Defter;
            yield return Cek("12_yeni_defter", 8);
            _katman = Katman.Yok;

            Debug.Log("[Stillhouse] yeni tasarım görüntüleri hazır: " + klasor);
            Application.Quit();
        }
    }
}
