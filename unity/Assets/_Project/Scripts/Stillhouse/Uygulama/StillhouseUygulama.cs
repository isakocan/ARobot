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
        enum Sekme { Isler, Posta, Kitap, Raporlar, Tedarik, Belge }
        enum Katman { Yok, Defter, Menu, Kapi, Wifi, Ayarlar, Onay, EgitimSonu }
        enum KaynakModu { Robot, Simulasyon, Kayit }

        Ekran _ekran = Ekran.Baglanti;
        Sekme? _acikOge;                 // null = 3B ofis masası tamamen açık
        Katman _katman = Katman.Yok;
        KaynakModu _mod = KaynakModu.Simulasyon;
        bool _robotlu;
        IOyunKaynagi _kaynak;
        CanliOnKamera _canli;
        SimulasyonEv _simEv;
        SimulasyonKaynagi _simKaynak;
        RobotOnu _robotOnu;
        OfisSahnesi _ofis;
        ArucoKonumlayici _aruco;
        ArucoKonumlayici _simAruco;
        RobotCameraMount _kameraMontaj;
        float _logEgimYan = 999f, _logEgimIleri = 999f;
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
        int _tanitimSahne;
        float _tanitimSahneZaman;
        bool _tasmaHikayeModu;
        KaynakModu _alistirmaOncekiMod = KaynakModu.Simulasyon;
        Ekran _alistirmaDonusEkrani = Ekran.Ofis;
        bool _egitimAktif, _alistirmaOncekiRobotlu;
        bool _otoIzleme;
        float _otoSure;
        int _otoAdim;
        float _otoOncekiYaw;
        Vector2 _otoJoy;
        int _ofisEgitimAdim;             // 0: Bilgisayara bak, 1: Ekipman seç, 2: Hazırlıkta gönder, 3: Bitti
        string _agGecisHedef = "";
        float _agGecisAraZaman = -1f;
        bool _sifreGoster;
        readonly Dictionary<string, string> _kaydedilenAglar = new Dictionary<string, string>();
        bool _demoWifiKurulum;           // sadece otomatik ekran görüntüsü doğrulamasında kurulum görünümü
        TurKaydi _kayit;                 // her turda kendiliğinden (görüntü yalnız PC'de ve istenirse)
        float _kayitZaman, _sonSunum, _isiZaman, _enUzunBosluk;
        volatile int _hataSayisi;
        int _bosluk150, _bosluk300, _takilma, _pozSicrama, _olayOkunan;
        YaratikAktor.Hal _kayitYaratikHal;
        readonly List<float> _kareSureleri = new List<float>(4096);
        Vector2 _denemeOncekiPoz;
        float _denemeOncekiYaw;
        bool _denemeOncekiVar;

        // Kayıttaki işaretler (oda_15fps): 0 Kapı, 2 Sinyal Kulesi.
        static readonly (string ad, float x, float z, float aci, bool kapi)[] Isaretler =
        {
            ("Kapı", 0f, 0f, 0f, true),
            ("Sinyal Kulesi", 2.494f, 2.1f, -1.5638f, false),
        };

        void Awake()
        {
            AudioListener.volume = PlayerPrefs.GetFloat("stillhouse_ses", 0.85f);
            StillhouseGorsel.V = varliklar;
            ModelGorunum.HayaletShader = varliklar.hayalet;
            ModelGorunum.GolgeShader = varliklar.golge;
            _aruco = new ArucoKonumlayici("stillhouse_oda.json", kaliciKayit: false);
            _aruco.HaritaDegisti += isr => KuleHaritadanGuncelle(KaynakModu.Robot, isr);
            _aruco.IsaretKilitlendi += id => KuleSinyalAnimasyonu(KaynakModu.Robot, id);
            _aruco.EgimKalibreEdildi += (yan, ileri) =>
            {
                if (_kameraMontaj == null) _kameraMontaj = FindFirstObjectByType<ARaki.Video.RobotCameraMount>();
                if (_kameraMontaj != null) _kameraMontaj.DinamikEgimAyarla(yan, ileri);
                if (_kayit != null && (Mathf.Abs(yan - _logEgimYan) > 0.15f || Mathf.Abs(ileri - _logEgimIleri) > 0.15f))
                {
                    _logEgimYan = yan;
                    _logEgimIleri = ileri;
                    DenemeLogOlay("egim", string.Format(System.Globalization.CultureInfo.InvariantCulture,
                        "\"yan\":{0:0.00},\"ileri\":{1:0.00}", yan, ileri));
                }
            };
            _simAruco = new ArucoKonumlayici("stillhouse_sim_ev6.json");
            _simAruco.HaritaDegisti += isr => KuleHaritadanGuncelle(KaynakModu.Simulasyon, isr);
            _simAruco.IsaretKilitlendi += id => KuleSinyalAnimasyonu(KaynakModu.Simulasyon, id);
            KuleGorseli.PozGuvenKaynagi = () => _mod == KaynakModu.Robot && _aruco != null ? _aruco.PozGuveni01 : 1f;
            // Robotun yeri ilk kez bulunana kadar kule ve Kapı çizilmez, yoksa varsayılan yerde havada durur
            KuleGorseli.IsaretYasiKaynagi = id => _mod != KaynakModu.Robot || _aruco == null ? 0f : !_aruco.KonumKilitli ? 999f : !_aruco.YerelAktif ? 0f : _aruco.IsaretYasi(id);
            if (video != null)
            {
                video.ArkaKareIsleyici = _aruco.ArkaKareIsle;
                video.KareSunuldu += VideoKaresiSunuldu;
            }
            if (tur != null)
            {
                tur.HaptikGuclu += () => Titret(HaptikTip.Guclu);
                tur.Titresim += (agir, ince, sure) => Titret(agir, ince, sure);
                tur.FotoCekildi += FotoKareYakala;
                StartCoroutine(KasetDongusu());
            }
        }

        /// <summary>Saha kaseti kare sonunda yazar: ekrandaki arayüz kayda girmez.</summary>
        IEnumerator KasetDongusu()
        {
            var son = new WaitForEndOfFrame();
            while (true)
            {
                yield return son;
                if (_ekran == Ekran.Tur && kamera != null && tur != null && tur.Aktif) tur.Kaset?.Guncelle(kamera, tur.KasetYazsin, Time.deltaTime);
            }
        }

        /// <summary>Fotoğraf çekildiği anda kameranın temiz (arayüzsüz, flaşla aydınlanmış) görüntüsünü defter albümüne kaydeder.</summary>
        void FotoKareYakala(TurOyunu.FotoKaydi kayit)
        {
            if (kayit == null || kamera == null) return;
            StartCoroutine(FotoKareYakalaSonra(kayit));
        }

        IEnumerator FotoKareYakalaSonra(TurOyunu.FotoKaydi kayit)
        {
            // Flaş robotun gerçek LED'idir: ışığın kameradan geçip ekrana ulaşması birkaç video karesi sürer
            if (_mod == KaynakModu.Robot && tur.Robot != null && !tur.Robot.FarAcik) yield return new WaitForSecondsRealtime(0.28f);
            yield return new WaitForEndOfFrame();
            if (kayit == null || kamera == null) yield break;
            // Ekranın en-boyunda, ekrandan bağımsız yüksek çözünürlükte çizilir, sonra varlığı kadraja alan 3:2 baskı kesilir
            int fh = Application.isMobilePlatform ? 840 : 960;
            int tw = Mathf.Max(fh * 3 / 2, Mathf.RoundToInt(fh * (float)Screen.width / Mathf.Max(1, Screen.height) / 2f) * 2), fw = fh * 3 / 2;
            float merkez = 0.5f;
            if (tur.Aktor != null && tur.Aktor.Gorunur)
            {
                var v = kamera.WorldToViewportPoint(new Vector3(tur.Aktor.Konum2.x, 0.15f, tur.Aktor.Konum2.y));
                if (v.z > 0f) merkez = Mathf.Lerp(0.5f, Mathf.Clamp01(v.x), 0.75f);
            }
            float en = (float)fw / tw, sol = Mathf.Clamp(merkez - en * 0.5f, 0f, 1f - en);
            var eskiHedef = kamera.targetTexture;
            var eskiAktif = RenderTexture.active;
            var rt = RenderTexture.GetTemporary(tw, fh, 24, RenderTextureFormat.ARGB32, RenderTextureReadWrite.Default, 4);
            var kes = RenderTexture.GetTemporary(fw, fh, 0, RenderTextureFormat.ARGB32);
            try
            {
                // Flaş her yeri aydınlatır, fotoğrafta robotun burnu ve kancası görünmez
                _robotOnu?.Gizle(true);
                _simEv?.Flas(true);
                derinlik?.FlasIsigi();
                kamera.targetTexture = rt;
                kamera.Render();
                Graphics.Blit(rt, kes, new Vector2(en, 1f), new Vector2(sol, 0f));
                RenderTexture.active = kes;
                var tex = new Texture2D(fw, fh, TextureFormat.RGB24, true) { wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Trilinear };
                tex.ReadPixels(new Rect(0, 0, fw, fh), 0, 0);
                tex.Apply(true, false);
                kayit.Doku = tex;
                PolaroidGoster(kayit);
            }
            catch (Exception e) { Debug.LogWarning("[Foto] kare yakalanamadı: " + e.Message); }
            finally
            {
                kamera.targetTexture = eskiHedef;
                RenderTexture.active = eskiAktif;
                RenderTexture.ReleaseTemporary(rt);
                RenderTexture.ReleaseTemporary(kes);
                _robotOnu?.Gizle(false);
                _simEv?.Flas(false);
                derinlik?.IsikGonder();
            }
        }

        /// <summary>Yeni kare ekrana kondu: aynı karenin pozu da aynı anda kameraya verilir (görüntü ile AR hiç ayrışmaz).</summary>
        void VideoKaresiSunuldu(object sonuc)
        {
            if (_mod != KaynakModu.Robot || _aruco == null)
            {
                ARaki.AR.DerinlikliARObjesi.SinyalGuveni = 1f;
                return;
            }
            KayitSunum();
            if (_aruco.SonucUygula(sonuc) && _ekran == Ekran.Tur && _canli != null)
            {
                _canli.KonumAyarla(_aruco.Konum, _aruco.YawDerece);
                ARaki.AR.DerinlikliARObjesi.SinyalGuveni = _aruco.KonumKilitli ? _aruco.PozGuveni01 : 0f;
            }
        }

        void OnDestroy()
        {
            OyunGirdisi.TitresimiDurdur();
            DenemeLogKapat();
            if (video != null)
            {
                video.ArkaKareIsleyici = null;
                video.KareSunuldu -= VideoKaresiSunuldu;
            }
            if (_klavyeAbone && UnityEngine.InputSystem.Keyboard.current != null) UnityEngine.InputSystem.Keyboard.current.onTextInput -= KlavyeYazi;
            _klavyeAbone = false;
        }

        void KuleSinyalAnimasyonu(KaynakModu kaynakMod, int id)
        {
            if (_mod != kaynakMod || _ekran != Ekran.Tur) return;
            string ad = id == 0 ? "Kapı" : $"Sinyal Kulesi #{id}";
            var k = tur?.Kuleler?.Find(x => x.Ad == ad);
            if (k != null) tur.KuleBaglandi(k);   // ışık, ses, buzzer ve titreşim birlikte (TurHissi)
        }

        /// <summary>Start bitti mi. Robot açılış sırasında bulunursa oyuna giriş bunu bekler: yoksa saha kamerası gizliyken
        /// _kameraMaske 0 olarak saklanır ve tur boyunca 3B sahne simsiyah kalır.</summary>
        bool _kurulumBitti;

        IEnumerator Start()
        {
            Screen.sleepTimeout = SleepTimeout.NeverSleep;
            Application.runInBackground = true;
            Application.targetFrameRate = int.TryParse(Ayar.Oku("fps", ""), out int hedefFps) ? hedefFps : Application.isMobilePlatform ? 30 : 60;
            CizimOlceginiAyarla();
            _kameraMaske = kamera.cullingMask;
            _aramaBaslangic = Time.unscaledTime;
            Epostalar.Dagit();
            _kitap = SahaKitabi.Sayfalar(varliklar.sahaKitabi);
            if (oynatici != null) { oynatici.Klavye = false; oynatici.Oynuyor = false; }
            // Hem canlı robot hem 3B Simülasyon Ev modunda MiDaS derinliği doğrudan derinlik sistemine akar!
            if (midas != null)
                midas.DerinlikHazir += (z, w, h) =>
                {
                    if ((_mod == KaynakModu.Robot || _mod == KaynakModu.Simulasyon) && _ekran == Ekran.Tur)
                    {
                        // Derinlik, çekildiği karenin pozu ve en-boyuyla işlenir
                        derinlik?.DerinlikKaresiIsle(z, w, h, midas.SonPoz, midas.SonEnBoy, midas.SonSinir);
                    }
                };
            yield return null;   // KayitOynatici.Start kaydı yüklesin
            _kayitVar = oynatici != null && oynatici.Hazir;
            if (_kayitVar) { oynatici.DisHiz = 0f; oynatici.KareGoster(0); }
            _simEv = new GameObject("SimulasyonEv").AddComponent<SimulasyonEv>();
            _simEv.Kur(varliklar, kamera, midas);
            KuleleriKur(KaynakModu.Simulasyon);
            yield return null;
            _robotOnu = new GameObject("RobotOnuYonetici").AddComponent<RobotOnu>();
            _robotOnu.Kur(kamera, 0);
            // _kameraMaske'yi RobotOnu Tılsım HUD katmanını çıkardıktan sonra kaydet!
            _kameraMaske = kamera.cullingMask;
            _ofis = new GameObject("OfisSahnesi").AddComponent<OfisSahnesi>();
            _ofis.Kur(varliklar, kamera);
            _ofis.ModAyarla(OfisSahnesi.KameraModu.Baglanti, "", 0f, Ilerleme.V.TasmaOldu, true);
            SahneGizle(true);
            ses?.OrtamAyarla(false);
            ses?.OfisMuzigiAyarla(true, Ilerleme.V.TasmaOldu);
            _otomatik = OtoTurDenemesi || !string.IsNullOrEmpty(Ayar.Ortam("SHOT_DIR"));
            if (OtoTurDenemesi) StartCoroutine(OtoTur());
            else if (_otomatik) StartCoroutine(EkranGoruntuleri(Ayar.Ortam("SHOT_DIR")));
            _kurulumBitti = true;
        }

        void CizimOlceginiAyarla()
        {
            if (!Application.isMobilePlatform) return;
            if (UnityEngine.Rendering.GraphicsSettings.currentRenderPipeline is UnityEngine.Rendering.Universal.UniversalRenderPipelineAsset urp)
                urp.renderScale = 1f;
        }

        void KuleleriKur(KaynakModu mod)
        {
            if (_kuleKok != null) Destroy(_kuleKok.gameObject);
            _kuleKok = new GameObject("Kuleler").transform;
            tur.Kuleler.Clear();
            if (mod == KaynakModu.Robot && _aruco != null)
            {
                foreach (var isr in _aruco.Isaretler) KuleEkleVeyaGuncelle(isr, false);
                return;
            }
            if (mod == KaynakModu.Simulasyon && _simAruco != null)
            {
                // Gerçek robottaki gibi yalnız ArUco ile keşfedilen/kayıtlı işaretler kuleye dönüşür!
                foreach (var isr in _simAruco.Isaretler) KuleEkleVeyaGuncelle(isr, false);
                return;
            }
            foreach (var (ad, x, z, aci, kapi) in Isaretler)
            {
                var n = new Vector2(Mathf.Sin(aci), Mathf.Cos(aci));
                var k = new Kule { Ad = ad, Konum = new Vector2(x, z), Normal = n, Kapi = kapi };
                k.Gorsel = KuleGorseli.Yap(_kuleKok, ad, kapi);
                k.Gorsel.transform.SetPositionAndRotation(new Vector3(x, 0f, z), Quaternion.LookRotation(new Vector3(n.x, 0f, n.y)));
                k.Gorsel.YukseklikAyarla(0.28f);
                tur.Kuleler.Add(k);
            }
        }

        void KuleHaritadanGuncelle(KaynakModu kaynakMod, ArucoKonumlayici.IsaretKaydi isr)
        {
            if (_mod != kaynakMod) return;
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
                mevcut.Gorsel.IsaretId = isr.id;
                if (!kapi && tur.Aktif && tur.Ayar != null && tur.Ayar.KuleKurulum) mevcut.Gorsel.Parlama = 0.45f;
                tur.Kuleler.Add(mevcut);
                if (!kapi) tur.YeniKuleKesfedildi(mevcut);
                if (!kapi && !Ilerleme.V.OdaKuruldu) { Ilerleme.V.OdaKuruldu = true; Ilerleme.Kaydet(); }
                if (bildir && _ekran != Ekran.Tur) Toast($"{ad} oda haritasına eklendi.");   // turda bağlanma anı kendini anlatır
            }
            else
            {
                var yeniYer = new Vector2(isr.x, isr.z);
                tur.KuleKaydi(mevcut, yeniYer - mevcut.Konum);
                mevcut.Konum = yeniYer;
                mevcut.Normal = n;
            }
            float arucoY = isr.y > 0.02f ? isr.y : 0.24f;
            if (!tur.Aktif || mevcut.Gorsel.transform.position == Vector3.zero) mevcut.GorselYerlestir(0f, false);   // tur sürerken çizim yumuşak yaklaşır (Update)
            mevcut.Gorsel.YukseklikAyarla(arucoY);
            if (_kayit != null)
                DenemeLogOlay("kule", string.Format(System.Globalization.CultureInfo.InvariantCulture,
                    "\"id\":{0},\"x\":{1:0.000},\"y\":{2:0.000},\"z\":{3:0.000},\"aci\":{4:0.0},\"gozlem\":{5}",
                    isr.id, isr.x, arucoY, isr.z, isr.aci * Mathf.Rad2Deg, isr.gozlem));
        }

        /// <summary>Tur dışında saha kamerası kapanır, 3B ofis sahnesi açılır (pil ve net görüntü).</summary>
        void SahneGizle(bool gizle)
        {
            bool sim = !gizle && _mod == KaynakModu.Simulasyon;
            if (kamera != null)
            {
                kamera.enabled = !gizle;
                kamera.cullingMask = gizle ? 0 : _kameraMaske;
                if (sim)
                {
                    kamera.clearFlags = CameraClearFlags.SolidColor;
                    kamera.backgroundColor = new Color(0.03f, 0.04f, 0.05f, 1f);
                }
            }
            if (_simEv != null) _simEv.gameObject.SetActive(sim);
            if (arkaPlan != null) arkaPlan.gameObject.SetActive(!gizle && !sim);
            if (_ofis != null) _ofis.Etkin = gizle;
            if (_canli != null) _canli.Etkin = !gizle && _mod == KaynakModu.Robot;
            if (_kayitVar) oynatici.enabled = !gizle && _mod == KaynakModu.Kayit;
        }

        // ------------------------------------------------------------ bağlantı & giriş
        bool RobotBagli => link != null && link.IsConnected && !link.Demo;
        bool RobotGoruntu => RobotBagli && video != null && video.HasFrame;

        void RobotlaOyna()
        {
            _robotlu = true;
            _mod = KaynakModu.Robot;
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

        void SimulasyonlaOyna()
        {
            _robotlu = false;
            _mod = KaynakModu.Simulasyon;
            _otoGecisEngel = false;
            if (_kayitVar) { oynatici.DisHiz = 0f; oynatici.enabled = false; }
            OyunaGir();
        }

        void RobotsuzOyna()
        {
            if (!_kayitVar) return;
            _robotlu = false;
            _mod = KaynakModu.Kayit;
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
            _tasmaHikayeModu = false;
            _ekran = Ekran.Tanitim;
            _katman = Katman.Yok;
            _acikOge = null;
            _hazirlik = false;
            _tanitimSahne = 0;
            _tanitimSahneZaman = Time.unscaledTime;
            SahneGizle(true);
            _ofis?.ModAyarla(OfisSahnesi.KameraModu.Tanitim, "", 0f, Ilerleme.V.TasmaOldu, true);
            ses?.OrtamAyarla(false);
            ses?.OfisMuzigiAyarla(true, Ilerleme.V.TasmaOldu);
        }

        void TasmaHikayesiBaslat()
        {
            _tasmaHikayeModu = true;
            _ekran = Ekran.Tanitim;
            _katman = Katman.Yok;
            _acikOge = null;
            _hazirlik = false;
            _tanitimSahne = 0;
            _tanitimSahneZaman = Time.unscaledTime;
            SahneGizle(true);
            _ofis?.ModAyarla(OfisSahnesi.KameraModu.Tanitim, "", 0f, true, true);
            ses?.OrtamAyarla(false);
            ses?.OfisMuzigiAyarla(true, true);
            ses?.TasmaUyariCal();
        }

        void TanitimiBitir()
        {
            bool alistirmaBaslat = false;
            if (_tasmaHikayeModu)
            {
                _tasmaHikayeModu = false;
                if (!Ilerleme.V.TasmaHikayeGoruldu)
                {
                    Ilerleme.V.TasmaHikayeGoruldu = true;
                    Ilerleme.Kaydet();
                }
            }
            else
            {
                if (!Ilerleme.V.TanitimIzlendi)
                {
                    Ilerleme.V.TanitimIzlendi = true;
                    Ilerleme.Kaydet();
                }
                if (!Ilerleme.V.AlistirmaBitti && !_otomatik)
                    alistirmaBaslat = true;
            }
            if (alistirmaBaslat) { SahaEgitimiBaslat(Ekran.Ofis); return; }
            OfiseGec();
        }

        void SahaEgitimiBaslat(Ekran donusEkrani)
        {
            _alistirmaOncekiMod = _mod;
            _alistirmaOncekiRobotlu = _robotlu;
            _alistirmaDonusEkrani = donusEkrani;
            _egitimAktif = true;
            _mod = KaynakModu.Simulasyon;
            _robotlu = false;
            var ayar = new TurAyari
            {
                SahaEgitimi = true,
                Asama = OyunAsamasi.Tespit,
                Zorluk = 1,
                Sabit = YaratikId.Karakoncolos,
            };
            // Yalnız mumla girilir: ötekiler portaldan alınır, oyuncu değiş tokuşu da öğrenir
            _yukleme[0] = Slot.Tur(TurAleti.Mum);
            _yukleme[1] = _yukleme[2] = default;
            _defterSekme = 0;
            _egCizgi = 0f;
            TuruBaslat(ayar);
        }

        void AlistirmayiBitir(bool tamamlandi)
        {
            _egitimAktif = false;
            DenemeLogKapat();
            tur.Iptal();
            if (!Ilerleme.V.AlistirmaBitti || tamamlandi)
            {
                Ilerleme.V.AlistirmaBitti = true;
                Ilerleme.Kaydet();
            }
            _mod = _alistirmaOncekiMod;
            _robotlu = _alistirmaOncekiRobotlu;
            if (_mod == KaynakModu.Robot && _canli != null) _canli.ArkaPlanaBagla();
            KuleleriKur(_mod);
            if (_alistirmaDonusEkrani == Ekran.Baglanti) BaglantiyaDon();
            else OfiseGec();
            Toast(tamamlandi
                ? "Saha eğitimi tamamlandı. Artık saha görevlerine hazırsın."
                : "Eğitim geçildi. Ofisteki ? tuşundan istediğin zaman tekrar açabilirsin.");
        }

        void OfiseGec()
        {
            if (Ilerleme.V.TasmaOldu && !Ilerleme.V.TasmaHikayeGoruldu && !_otomatik)
            {
                TasmaHikayesiBaslat();
                return;
            }
            _ekran = Ilerleme.SonSecimBekliyor ? Ekran.Son : Ekran.Ofis;
            _katman = Katman.Yok;
            _acikOge = null;
            _hazirlik = false;
            SahneGizle(true);
            _ofis?.ModAyarla(OfisSahnesi.KameraModu.Ofis, "", 0f, Ilerleme.V.TasmaOldu);
            _ofis?.PanoGuncelle();
            _ofis?.GunlukDuzen(Ilerleme.V.IsNo, Ilerleme.V.TasmaOldu);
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
            ses?.OrtamAyarla(false);
            ses?.OfisMuzigiAyarla(true, Ilerleme.V.TasmaOldu);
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
            var a = new TurAyari { Asama = Ilerleme.Asama, Dosya = IsDosyasi.Al(v.IsNo) };
            // Saha eğitimindeki soğuk varlığın tersi: aynı mum bu kez harlar, oyuncu öğrendiğini başka bir türde dener
            if (!v.EgitimBitti) { a.Egitim = true; a.Asama = OyunAsamasi.Tespit; a.Sabit = YaratikId.Ifrit; return a; }
            if (Ilerleme.SonIsHazir) { a.SonIs = true; a.Dosya = null; a.Asama = OyunAsamasi.Tasma; a.Zorluk = 4; return a; }
            a.Zorluk = a.Asama == OyunAsamasi.Sonsuz ? v.SonsuzZorluk : Mathf.Clamp(1 + Ilerleme.Seviye / 2, 1, 4);
            // Yakalama aşamasından sonra tüm standart işler muhafazaya açık: isteyen yakalar, isteyen yalnız tespitle döner
            a.YakalamaIsi = a.Asama >= OyunAsamasi.Yakalama;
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

        void KuleKurulumuBaslat()
        {
            var ayar = new TurAyari { KuleKurulum = true, Asama = Ilerleme.Asama };
            for (int i = 0; i < 3; i++) ayar.Yukleme[i] = default;
            TuruBaslat(ayar);
        }

        void TuruBaslat(TurAyari ozelAyar = null)
        {
            if (_mod == KaynakModu.Robot && !RobotBagli) { Toast("Robot bağlı değil. Bağlantı ekranından kontrol et."); return; }
            if (_mod == KaynakModu.Robot && !_otomatik && (_aruco == null || !_aruco.KapiGorunuyor))
            {
                ses?.DonanimUyariCal();
                Onayla("Kapı (0 nolu ArUco) görünmüyor", "Görevi başlatmak için robotun 0 numaralı Kapı işaretini görmesi gerekir. Robotu 0 nolu işaretin önüne koyup tekrar dene.", "TAMAM", () => { });
                return;
            }
            _otoIzleme = false;
            _seciliSlot = 0;
            _seciliDoluydu = true;
            var ayar = ozelAyar ?? _isAyari ?? SiradakiIs();
            if (!ayar.KuleKurulum)
                for (int i = 0; i < 3; i++) ayar.Yukleme[i] = _yukleme[i];
            ARaki.AR.DerinlikliARObjesi.SinyalGuveni = 1f;
            if (_mod == KaynakModu.Robot)
            {
                _aruco?.TurHaritasiniSifirla();
                FindFirstObjectByType<ARaki.Video.RobotCameraMount>()?.VarsayilanEgim();
            }
            KuleleriKur(_mod);
            _simKaynak = null;
            if (_mod == KaynakModu.Robot)
            {
                _aruco?.OturumSifirla();
                if (_canli != null) { _canli.BakisYaw = 0f; _canli.BakisPitch = 0f; }
                _kaynak = new RobotKaynagi(link, _canli, derinlik, _aruco);
                tur.Link = link;
                tur.Ev = null;
                tur.Derinlik = derinlik;
            }
            else if (_mod == KaynakModu.Simulasyon)
            {
                _simAruco?.OturumSifirla();
                _simKaynak = new SimulasyonKaynagi(_simEv, kamera, derinlik, _simAruco);
                _kaynak = _simKaynak;
                tur.Link = null;
                tur.Ev = _simEv;
                tur.Derinlik = derinlik;
            }
            else
            {
                oynatici.enabled = true;
                oynatici.KareGoster(0);
                _kaynak = new KayitKaynagi(oynatici);
                tur.Link = null;
                tur.Ev = null;
                tur.Derinlik = derinlik;
            }
            derinlik?.HaritayiSifirla();
            tur.Kaynak = _kaynak;
            tur.Ses = ses;
            tur.Cekirdek = cekirdek;
            SahneGizle(false);
            ses?.OfisMuzigiAyarla(false);
            ses?.OrtamAyarla(true);
            tur.Baslat(ayar);
            if (_mod == KaynakModu.Simulasyon && !ayar.SahaEgitimi) tur.Robot.FarAcik = true;
            SahaAcilisi(ayar);
            _ekran = Ekran.Tur;
            _katman = Katman.Yok;
            _acikOge = null;
            _hazirlik = false;
            tur.Buzzer("EF_ACILIS");
            DenemeLogBaslat();
        }

        void DenemeLogBaslat()
        {
            DenemeLogKapat();
            try
            {
                string yer = Ayar.Ortam("KAYIT_YERI");
                bool robot = _mod == KaynakModu.Robot;
                // Simülasyon turları proje klasörünü doldurmasın, uygulamanın kendi klasöründe dursun
                if (string.IsNullOrEmpty(yer) && !robot && !Application.isMobilePlatform)
                    yer = Path.Combine(Application.persistentDataPath, "turlar", "son_simulasyon");
                float aralik = float.TryParse(Ayar.Ortam("EKRAN_ARALIK"), System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out float ar) ? ar : 0.25f;
                _kayit = new TurKaydi(robot && Ilerleme.GoruntuKaydi, string.IsNullOrEmpty(yer) ? null : yer, aralik, 1280);
                if (video != null && robot) video.PaketGeldi = _kayit.Paket;
                if (_kayit.Goruntulu)
                {
                    StartCoroutine(EkranKaydi(_kayit));
                    Toast("Turun videosu bu bilgisayara kaydediliyor.");
                }
                Application.logMessageReceivedThreaded += KayitHata;
                _kayitZaman = _isiZaman = _enUzunKare = _enUzunBosluk = 0f;
                _sonSunum = -1f;
                _bosluk150 = _bosluk300 = _takilma = _pozSicrama = _olayOkunan = 0;
                _hataSayisi = 0;
                _kayitYaratikHal = YaratikAktor.Hal.Gizli;
                _kareSureleri.Clear();
                _denemeOncekiVar = false;
                DenemeSatir(string.Format(System.Globalization.CultureInfo.InvariantCulture,
                    "{{\"olay\":\"basla\",\"zaman\":\"{0}\",\"mod\":\"{1}\",\"yerel\":{2},\"seviye\":{3},\"yaratik\":\"{4}\",\"cihaz\":\"{5}\",\"surum\":\"{6}\",\"gun\":\"{7}\",\"gelistirmeler\":\"{8}\"}}",
                    DateTime.Now.ToString("HH:mm:ss"), _mod, (_aruco != null && _aruco.YerelAktif) ? 1 : 0, Ilerleme.Seviye, tur.Yaratik?.Ad ?? "",
                    Kacis(SystemInfo.deviceModel), Application.version, DateTime.Now.ToString("yyyy-MM-dd"), Kacis(string.Join(" ", Ilerleme.V.Yukseltmeler))));
            }
            catch (Exception e) { Debug.LogWarning("[Tur kaydı] açılamadı: " + e.Message); _kayit = null; }
        }

        static string Kacis(string s) => (s ?? "").Replace("\\", "/").Replace("\"", "'").Replace("\n", " ").Replace("\r", "").Replace("\t", " ");

        void KayitHata(string mesaj, string iz, LogType tip)
        {
            // Kaydın kendi uyarısı (disk dolması gibi) ve tekrar eden hata seli günlüğü şişirmesin
            if (tip == LogType.Log || mesaj.StartsWith("[Tur kaydı]") || _hataSayisi >= 200) return;
            var k = _kayit;
            if (k == null) return;
            _hataSayisi++;
            string ilk = (iz ?? "").Split('\n')[0];
            k.Olay(string.Format(System.Globalization.CultureInfo.InvariantCulture, "{{\"olay\":\"hata\",\"ms\":{0:0},\"tip\":\"{1}\",\"mesaj\":\"{2}\",\"yer\":\"{3}\"}}", k.Ms, tip, Kacis(mesaj), Kacis(ilk)));
        }

        /// <summary>Takılma hissinin kaynağı buradan okunur: robottan yeni görüntü ne kadar geç geldi.</summary>
        void KayitSunum()
        {
            if (_kayit == null || _katman != Katman.Yok) { _sonSunum = -1f; return; }
            float simdi = Time.unscaledTime;
            if (_sonSunum > 0f)
            {
                float b = simdi - _sonSunum;
                _enUzunBosluk = Mathf.Max(_enUzunBosluk, b);
                if (b > 0.15f)
                {
                    _bosluk150++;
                    if (b > 0.30f) _bosluk300++;
                    DenemeLogOlay("goruntu_boslugu", string.Format(System.Globalization.CultureInfo.InvariantCulture,
                        "\"sure_ms\":{0:0},\"dbm\":{1},\"rtt\":{2:0},\"birikme\":{3:0},\"kareMs\":{4:0}", b * 1000f, link?.Status?.sinyal ?? 0, link != null ? link.RoundTripMs : -1, video != null ? video.BirikmeMs : -1f, Time.unscaledDeltaTime * 1000f));
                }
            }
            _sonSunum = simdi;
        }

        /// <summary>Oyun içi olaylar (rapora giden satırlar), yaratığın hâl değişimleri ve oyunun kendi takılmaları.</summary>
        void KayitOyunOlaylari()
        {
            var inv = System.Globalization.CultureInfo.InvariantCulture;
            var ol = tur.OlayKaydi;
            if (_olayOkunan > ol.Count) _olayOkunan = 0;
            for (; _olayOkunan < ol.Count; _olayOkunan++) DenemeLogOlay("oyun", "\"ne\":\"" + Kacis(ol[_olayOkunan]) + "\"");
            if (tur.Aktor != null && tur.Aktor.Durum != _kayitYaratikHal)
            {
                DenemeLogOlay("yaratik", string.Format(inv, "\"onceki\":\"{0}\",\"simdi\":\"{1}\",\"mesafe\":{2:0.00},\"hasar\":{3},\"pil\":{4:0.00}", _kayitYaratikHal, tur.Aktor.Durum, tur.Aktor.Mesafe, tur.Robot.Hasar, tur.Robot.Batarya));
                _kayitYaratikHal = tur.Aktor.Durum;
            }
            // Kayıtla yer denemesi (AROBOT_BELIR_DENE=1): yaratık her saniye yeniden belirir, yerleri günlüğe yazılır
            if (_belirDene && tur.Aktor != null && Time.unscaledTime > _belirZaman)
            {
                _belirZaman = Time.unscaledTime + 1f;
                bool oldu = tur.HerYerdenBelir(tur.Kaynak.Konum, false);
                var f = tur.Aktor.Konum2 - tur.Kaynak.Konum;
                DenemeLogOlay("belir", string.Format(inv, "\"oldu\":{0},\"x\":{1:0.000},\"z\":{2:0.000},\"aci\":{3:0},\"uzak\":{4:0.00}", oldu ? 1 : 0, tur.Aktor.Konum2.x, tur.Aktor.Konum2.y, Mathf.DeltaAngle(tur.Kaynak.Yaw, Mathf.Atan2(f.x, f.y) * Mathf.Rad2Deg), f.magnitude));
                if (oldu) _belirYerleri.Add(tur.Aktor.Konum2);
            }
            float dt = Time.unscaledDeltaTime;
            if (_kareSureleri.Count < 200000) _kareSureleri.Add(dt);
            if (dt > 0.05f)
            {
                _takilma++;
                DenemeLogOlay("takilma", string.Format(inv, "\"kareMs\":{0:0},\"katman\":\"{1}\",\"derinlikMs\":{2:0}", dt * 1000f, _katman, midas != null ? midas.SonSureMs : 0f));
            }
            if (Application.platform == RuntimePlatform.Android && Time.unscaledTime - _isiZaman > 15f)
            {
                _isiZaman = Time.unscaledTime;
                DenemeLogOlay("telefon", string.Format(inv, "\"isiDurumu\":{0},\"pil\":{1:0.00},\"derinlikMs\":{2:0}", TelefonIsiDurumu(), SystemInfo.batteryLevel, midas != null ? midas.SonSureMs : 0f));
            }
        }

        /// <summary>Android ısı durumu: 0 normal, 1 hafif, 2 orta, 3 ve üstü telefon kendini yavaşlatıyor. Okunamazsa -1.</summary>
        static int TelefonIsiDurumu()
        {
#if UNITY_ANDROID && !UNITY_EDITOR
            try
            {
                using var up = new AndroidJavaClass("com.unity3d.player.UnityPlayer");
                using var ak = up.GetStatic<AndroidJavaObject>("currentActivity");
                using var pm = ak.Call<AndroidJavaObject>("getSystemService", "power");
                return pm.Call<int>("getCurrentThermalStatus");
            }
            catch (Exception) { }
#endif
            return -1;
        }

        readonly bool _belirDene = Ayar.Ortam("BELIR_DENE") == "1";
        readonly List<Vector2> _belirYerleri = new List<Vector2>();
        float _belirZaman;

        void KayitOzet()
        {
            if (_belirYerleri.Count > 0 && derinlik != null && derinlik.Harita != null)
            {
                // Turun sonundaki haritaya göre: belirdiği yer sonradan duvar ya da mobilya mı çıktı
                int engel = 0, yakin = 0;
                foreach (var b in _belirYerleri)
                {
                    if (derinlik.Harita.KesinEngel(b.x, b.y)) engel++;
                    if (derinlik.Harita.EnYakinEngelMesafesi(b.x, b.y, 0.3f) < 0.10f) yakin++;
                }
                DenemeLogOlay("belir_ozet", $"\"toplam\":{_belirYerleri.Count},\"engelde\":{engel},\"engele10cm\":{yakin}");
            }
            if (_kayit == null || _kareSureleri.Count == 0) return;
            _kareSureleri.Sort();
            float Y(float o) => _kareSureleri[Mathf.Clamp((int)(o * _kareSureleri.Count), 0, _kareSureleri.Count - 1)] * 1000f;
            DenemeLogOlay("ozet", string.Format(System.Globalization.CultureInfo.InvariantCulture,
                "\"kareMedyanMs\":{0:0.0},\"kareP95Ms\":{1:0.0},\"kareEnUzunMs\":{2:0},\"takilma50\":{3},\"bosluk150\":{4},\"bosluk300\":{5},\"enUzunBoslukMs\":{6:0},\"pozSicrama\":{7},\"hasar\":{8},\"pil\":{9:0.00}",
                Y(0.5f), Y(0.95f), Y(1f), _takilma, _bosluk150, _bosluk300, _enUzunBosluk * 1000f, _pozSicrama, tur.Robot != null ? tur.Robot.Hasar : 0, tur.Robot != null ? tur.Robot.Batarya : 0f));
        }

        IEnumerator EkranKaydi(TurKaydi k)
        {
            var son = new WaitForEndOfFrame();
            while (_kayit == k)
            {
                yield return son;
                if (_kayit != k) yield break;
                k.EkranAdim(video != null ? video.KareNo : -1);
            }
        }

        void DenemeSatir(string s)
        {
            _kayit?.Olay(s);
        }

        void DenemeLogOlay(string olay, string ekstraJson)
        {
            if (_kayit == null) return;
            try
            {
                var inv = System.Globalization.CultureInfo.InvariantCulture;
                DenemeSatir(string.Format(inv, "{{\"olay\":\"{0}\",\"t\":{1:0.00},\"ms\":{3:0},{2}}}", olay, tur != null ? tur.TurSuresi : 0f, ekstraJson, _kayit.Ms));
            }
            catch (Exception) { }
        }

        float _enUzunKare;
        void DenemeLogAdim()
        {
            if (_kayit == null || _kaynak == null) return;
            KayitOyunOlaylari();

            var p = _kaynak.Konum;
            float yaw = _kaynak.Yaw;
            if (_denemeOncekiVar)
            {
                float dp = Vector2.Distance(p, _denemeOncekiPoz);
                float dy = Mathf.Abs(Mathf.DeltaAngle(yaw, _denemeOncekiYaw));
                if (dp > 0.15f || dy > 12f)
                {
                    var invS = System.Globalization.CultureInfo.InvariantCulture;
                    _pozSicrama++;
                    DenemeLogOlay("poz_sicrama", string.Format(invS,
                        "\"dp_cm\":{0:0.0},\"dy_deg\":{1:0.0},\"x\":{2:0.00},\"z\":{3:0.00},\"yaw\":{4:0.0}",
                        dp * 100f, dy, p.x, p.y, yaw));
                }
            }
            _denemeOncekiPoz = p;
            _denemeOncekiYaw = yaw;
            _denemeOncekiVar = true;

            if (_kayit.DurumZamani())
            {
                var m = link?.Status?.motor;
                _kayit.Durum(m?.sol ?? 0, m?.sag ?? 0, video != null ? video.KareNo : -1, p, yaw, _aruco != null ? _aruco.PozGuveni01 : 0f,
                    video != null ? video.BirikmeMs : -1f, link != null ? link.RoundTripMs : -1, link?.Status?.sinyal ?? 0, video != null ? video.Fps : 0f);
            }

            _enUzunKare = Mathf.Max(_enUzunKare, Time.unscaledDeltaTime);
            if (Time.unscaledTime - _kayitZaman < 0.25f) return;
            _kayitZaman = Time.unscaledTime;
            try
            {
                var inv = System.Globalization.CultureInfo.InvariantCulture;
                var ar = _mod == KaynakModu.Simulasyon ? _simAruco : _aruco;
                var mot = link?.Status?.motor;
                DenemeSatir(string.Format(inv,
                    "{{\"olay\":\"kare\",\"t\":{0:0.00},\"x\":{1:0.000},\"z\":{2:0.000},\"yaw\":{3:0.0},\"yerel\":{4},\"ms\":{5:0.0},\"kapi\":{6},\"gb\":{7},\"gt\":{8},\"yas\":{9:0.00},\"fps\":{10:0.0},\"rtt\":{11:0},\"dbm\":{12},\"ml\":{13},\"mr\":{14},\"kule\":{15},\"fren\":{16},\"koy\":{17},\"koyEski\":{18},\"yar\":{19},\"kareMs\":{20:0}}}",
                    tur.TurSuresi, p.x, p.y, yaw,
                    (ar != null && ar.YerelAktif) ? 1 : 0,
                    ar != null ? ar.SonIslemMs : 0f,
                    (ar != null && ar.KapiGorunuyor) ? 1 : 0,
                    ar != null ? ar.GorenBilinen : 0,
                    ar != null ? ar.GorenToplam : 0,
                    ar != null ? ar.SonGozlemYasi : 99f,
                    video != null ? video.Fps : 0f,
                    link != null ? link.RoundTripMs : -1,
                    link?.Status != null ? link.Status.sinyal : 0,
                    mot != null ? mot.sol : 0,
                    mot != null ? mot.sag : 0,
                    tur.Kuleler.Count,
                    (derinlik != null && derinlik.CarpismaFreniAktif) ? 1 : 0,
                    tur.Aktif && tur.KoymaYeri(out _) ? 1 : 0,
                    derinlik != null && derinlik.EsyaBirakilabilirMi(new Vector3(p.x + Mathf.Sin(yaw * Mathf.Deg2Rad) * 0.72f, 0f, p.y + Mathf.Cos(yaw * Mathf.Deg2Rad) * 0.72f)) ? 1 : 0,
                    tur.Aktor != null && tur.Aktor.Gorunur ? 1 : 0, _enUzunKare * 1000f));
                _enUzunKare = 0f;
            }
            catch (Exception) { }
        }

        void DenemeLogKapat()
        {
            if (_kayit == null) return;
            Application.logMessageReceivedThreaded -= KayitHata;
            if (video != null) video.PaketGeldi = null;
            KayitOzet();
            var k = _kayit;
            _kayit = null;
            k.Dispose();
            _denemeOncekiVar = false;
        }

        void TuruBitir()
        {
            if (_egitimAktif) { EgitimHesabiniAc(); return; }
            var r = tur.Bitir();
            if (_kayit != null && r != null) { KayitOyunOlaylari(); DenemeLogOlay("rapor", "\"veri\":" + JsonUtility.ToJson(r)); }
            DenemeLogKapat();
            CrtBaslat(false);
            RaporGoster(r);
        }

        void RaporGoster(KayitliRapor r, bool arsiv = false)
        {
            _gosterilenRapor = r;
            _raporBaslangic = Time.unscaledTime - (arsiv ? 999f : 0f);   // arşivden açılan fiş yeniden yazılmaz
            _raporKaydir = 0f;
            _raporTakip = true;
            _buyukFoto = _buyukKlip = -1;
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
            if (_egitimAktif) { AlistirmayiBitir(false); return; }
            DenemeLogKapat();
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
            if (_aruco != null)
            {
                var mot = link?.Status?.motor;
                _aruco.RobotDuruyor = mot == null || (mot.sol == 0 && mot.sag == 0);
            }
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
            if (_kurulumBitti && bagli && _ekran == Ekran.Baglanti && _katman == Katman.Yok && !_otomatik)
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
                float oran = Mathf.Clamp01(_tanitimSahne / (float)Mathf.Max(1, TanitimSahneleri.Length - 1));
                _ofis?.ModAyarla(OfisSahnesi.KameraModu.Tanitim, "", oran, Ilerleme.V.TasmaOldu);
            }

            if (_agGecisAraZaman > 0f && Time.unscaledTime >= _agGecisAraZaman)
            {
                _agGecisAraZaman = -1f;
                link?.FindRobot();
            }

            if (_egHesapAcik && _katman != Katman.EgitimSonu) { _egHesapAcik = false; AlistirmayiBitir(true); return; }
            if (_ekran == Ekran.Tur)
            {
                // Robot bozulduysa tur orada biter: kısa çöküşten sonra rapor yazılır
                if (tur.BozulmaSuresi > 0f)
                {
                    _katman = Katman.Yok;
                    if (tur.BozulmaSuresi > 3.4f) { TuruBitir(); return; }
                }
                int istenen = tur.IstenenSlot;
                if (istenen >= 0) _seciliSlot = istenen;
                // Eldeki eşya bitince sıradaki dolu yuvaya geçilir. Oyuncu boş yuvayı kendi seçtiyse kanca boş kalır.
                bool seciliDolu = _seciliSlot >= 0 && _seciliSlot < 3 && tur.Slotlar[_seciliSlot].Dolu;
                if (!seciliDolu && _seciliDoluydu)
                    for (int i = 0; i < 3; i++) if (tur.Slotlar[i].Dolu) { _seciliSlot = i; seciliDolu = true; break; }
                _seciliDoluydu = seciliDolu;
                int kancaSlot = tur.SeciliYakalama >= 0 && tur.Slotlar[tur.SeciliYakalama].Dolu ? tur.SeciliYakalama : _seciliSlot;
                float bYaw = _mod == KaynakModu.Robot && _canli != null ? _canli.BakisYaw : (_mod == KaynakModu.Simulasyon && _simKaynak != null ? _simKaynak.BakisYaw : 0f);
                float bPitch = _mod == KaynakModu.Robot && _canli != null ? _canli.BakisPitch : (_mod == KaynakModu.Simulasyon && _simKaynak != null ? _simKaynak.BakisPitch : 0f);
                _robotOnu?.BakisGuncelle(bYaw, bPitch);
                _robotOnu?.GovdeTitreGuncelle(tur.Hiz01, tur.Sarsinti);
                _robotOnu?.RafVeKancaGuncelle(tur.Slotlar, kancaSlot, tur.YakalamaDolum, tur.YakalamaTehlike);
                var tilsimDurum = tur.Guvende ? TilsimDurum.Saklan
                    : (tur.Parazit01 > 0.45f || tur.Kuleler.Exists(k => k.Kirik)) ? TilsimDurum.Parazit
                    : (tur.Aktor != null && tur.Aktor.Tehlikeli) ? TilsimDurum.Tehlike
                    : TilsimDurum.Normal;
                _robotOnu?.TilsimGuncelle(_demoTilsim ?? tur.Tilsim01, tur.Hiz01, _katman == Katman.Yok, _demoTilsimDurum ?? tilsimDurum, tur.TilsimNabzi);
                tur.KapiAcik = _katman == Katman.Kapi;
                tur.DefterAcik = _katman == Katman.Defter;
                tur.EgitimGirdi = _padKullaniliyor ? 0 : MobilGorunum ? 1 : 2;
                if (_simKaynak != null) _simKaynak.Sarsinti01 = tur.Sarsinti;
                if (_mod == KaynakModu.Simulasyon && _simEv != null)
                {
                    tur.OrtamRuhHali(out var sisRenk, out float sisYog, out float tehlike01);
                    _simEv.FarGuncelle(tur.Robot.FarAcik, Ilerleme.Var("far"), tur.FarTitreme01, sisRenk, sisYog, tehlike01);
                    _simEv.EvIsigi(tur.Simsek01, tur.ArabaYonu, tur.Araba01);
                }
                if (_otoIzleme && _mod == KaynakModu.Kayit && _katman == Katman.Yok)
                {
                    OtoIzlemeGuncelle(Time.deltaTime);
                }
                if (_robotlu && !bagli && tur.Aktif) tur.Sur(Vector2.zero);
                DenemeLogAdim();
            }
            else
            {
                _robotOnu?.TilsimGuncelle(0f, 0f, false);
                if (bagli && _aruco != null) _aruco.Guncelle(link.Status, Time.deltaTime);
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
            if (durdu) { tur.Sur(Vector2.zero); _kaynak?.Durdur(); OyunGirdisi.TitresimiDurdur(); Ilerleme.Kaydet(); }
        }

        void OnApplicationQuit()
        {
            _kaynak?.Durdur();
            DenemeLogKapat();
            Ilerleme.Kaydet();
        }

        // ------------------------------------------------------------ ekran görüntüsü (PC doğrulaması)
        /// <summary>Geliştirici denemesi (ARAKI_OTOTUR=1): robota (ya da tools/sahte_robot.py'ye) bağlanınca turu kendi başlatır, mum koyar, kaydeder.</summary>
        static bool OtoTurDenemesi => Ilerleme.DenemeKaydi && Ayar.Ortam("OTOTUR") == "1";

        IEnumerator OtoTur()
        {
            while (!RobotBagli || video == null || !video.HasFrame) yield return null;
            _katman = Katman.Yok;
            int seviye = int.TryParse(Ayar.Ortam("SEVIYE"), out int sv) ? sv : 3;
            Ilerleme.TestSeviyesiSec(seviye, seviye >= 6, false);
            RobotlaOyna();
            yield return null;
            _ofisEgitimAdim = 3;
            _isAyari = SiradakiIs();
            _yukleme[0] = Slot.Tur(TurAleti.Mum);
            _yukleme[1] = Slot.Tur(TurAleti.Diyapazon);
            _yukleme[2] = Slot.Tur(TurAleti.Tuz);
            TuruBaslat();
            int adim = 0;
            while (_ekran == Ekran.Tur)
            {
                if (!tur.Robot.FarAcik && tur.TurSuresi > 2f && Ayar.Ortam("FAR") != "0") tur.FarDegistir();
                if (adim < 3 && tur.TurSuresi > 12f + adim * 14f) { tur.SlotKullan(adim); adim++; }
                yield return new WaitForSeconds(0.5f);
            }
        }

        /// <summary>
        /// Geliştirici denemesi (SHOT_MOD=yaratik): simülasyon evinde her yaratığı çağırır, kovalama / vuruş / kaçınma / yanlış alet
        /// sonuçlarını yaratik.txt'ye yazar ve ekran görüntüsü alır.
        /// </summary>
        IEnumerator YaratikDenemesi(string klasor, Func<string, int, IEnumerator> cek)
        {
            var yaz = new StreamWriter(Path.Combine(klasor, "yaratik.txt"), false) { AutoFlush = true };
            _robotlu = false;
            _mod = KaynakModu.Simulasyon;
            var inv = System.Globalization.CultureInfo.InvariantCulture;
            IEnumerator Basla(YaratikId id, YakalamaAleti alet)
            {
                _demoJoy = null; _demoBas = false;
                if (tur.Aktif) tur.Iptal();
                Ilerleme.TestSeviyesiSec(3, false, false);
                _ofisEgitimAdim = 3;
                _yukleme[0] = Slot.Yak(alet);
                _yukleme[1] = Slot.Tur(TurAleti.Mum);
                _yukleme[2] = Slot.Tur(TurAleti.Tuz);
                TuruBaslat(new TurAyari { Asama = OyunAsamasi.Yakalama, Zorluk = 2, Sabit = id, YakalamaIsi = true });
                tur.Robot.FarAcik = false;
                _seciliSlot = 1;
                _demoJoy = new Vector2(0f, 1f);
                for (float t = 0f; t < 4.5f; t += Time.deltaTime) yield return null;
                _demoJoy = null;
                yield return new WaitForSeconds(0.4f);
                tur.DenemeKuleBulundu();
            }
            bool Cagir(bool saldir)
            {
                var p = _simKaynak.Konum;
                float r = _simKaynak.Yaw * Mathf.Deg2Rad;
                for (int i = 0; i < 8; i++)
                    if (tur.Aktor.Belir(p, _simKaynak.Yaw, p + new Vector2(Mathf.Sin(r), Mathf.Cos(r)) * 1.2f, saldir)) return true;
                return false;
            }
            // Kısa deneme (~40 sn): SHOT_TEK=Dullahan yalnız o yaratığı, boş kancayı ve yanan mumu çeker
            if (Enum.TryParse(Ayar.Ortam("SHOT_TEK"), out YaratikId tek))
            {
                yield return Basla(tek, StillhouseKatalog.Getir(tek).YakalamaAleti);
                tur.YakalamaSifirla();
                _seciliSlot = -1;
                tur.FarDegistir();
                yield return cek("bos_kanca", 30);
                Cagir(false);
                for (int i = 0; i < 4; i++) { yield return new WaitForSeconds(1.2f); yield return cek("gezerken_" + i, 0); }
                Cagir(true);
                for (int i = 0; i < 12; i++) { yield return new WaitForSeconds(0.5f); yield return cek("saldirirken_" + i.ToString("00"), 0); }
                tur.Aktor.GeriCekil(0f, false);
                tur.SlotKullan(1);
                yield return new WaitForSeconds(1f);
                _demoJoy = new Vector2(0f, -0.4f);
                yield return new WaitForSeconds(1f);
                _demoJoy = null;
                yield return cek("mum", 4);
                yaz.WriteLine("BITTI");
                yaz.Dispose();
                Ilerleme.GercekKaydaDon();
                Application.Quit();
                yield break;
            }
            for (int n = Ayar.Ortam("SHOT_OLUM") == "1" ? 10 : 0; n < 10; n++)
            {
                var id = (YaratikId)n;
                var dogru = StillhouseKatalog.Getir(id).YakalamaAleti;
                var yanlis = dogru == YakalamaAleti.CamFanus ? YakalamaAleti.Termos : YakalamaAleti.CamFanus;
                // 1) Saklı hâl, sonra oyuncu kaçmazsa (0) ve vuruş anında geri kaçarsa (1)
                for (int kac = 0; kac < 2; kac++)
                {
                    yield return Basla(id, dogru);
                    if (kac == 0)
                    {
                        bool ok = Cagir(false);
                        yield return new WaitForSeconds(0.8f);
                        yield return cek($"{n:00}_{id}_1sakli", 2);
                        tur.FarDegistir();
                        yield return new WaitForSeconds(0.3f);
                        yield return cek($"{n:00}_{id}_2farli", 2);
                        tur.FarDegistir();
                        if (!ok) yaz.WriteLine($"{id}: belirmedi");
                    }
                    Cagir(true);
                    float t = 0f, vurus = -1f, enYakin = 9f;
                    int hasar0 = tur.Robot.Hasar;
                    float pil0 = tur.Robot.Batarya;
                    var onceki = tur.Aktor.Durum;
                    string iz = onceki.ToString();
                    bool resim = false;
                    while (t < 14f)
                    {
                        // Hareket isteyen türlerde robot yavaşça sürülür, Kikimora'da durulur
                        bool yuru = id == YaratikId.Dullahan || id == YaratikId.Gremlin;
                        var d = tur.Aktor.Durum;
                        _demoJoy = kac == 1 && d == YaratikAktor.Hal.Vuruyor ? new Vector2(0f, -1f) : yuru && d == YaratikAktor.Hal.Yaklasiyor && tur.Aktor.Mesafe > 0.8f ? new Vector2(0f, 0.3f) : (Vector2?)null;
                        if (d != onceki) { iz += string.Format(inv, " -{0:0.0}s({1:0.00}m)-> {2}", t, tur.Aktor.Mesafe, d); onceki = d; }
                        if (d == YaratikAktor.Hal.Vuruyor && vurus < 0f) vurus = t;
                        if (kac == 0 && !resim && vurus >= 0f && t > vurus + 0.45f) { resim = true; yield return cek($"{n:00}_{id}_3vurus", 0); }
                        enYakin = Mathf.Min(enYakin, tur.Aktor.Mesafe);
                        if (d == YaratikAktor.Hal.Gizli && t > 1f) break;
                        t += Time.deltaTime;
                        yield return null;
                    }
                    _demoJoy = null;
                    yaz.WriteLine(string.Format(inv, "{0} {1}: hasar {2}, pil {3:0.00}->{4:0.00}, en yakin {5:0.00} m | {6}", id, kac == 0 ? "DURUYOR" : "KACIYOR", tur.Robot.Hasar - hasar0, pil0, tur.Robot.Batarya, enYakin, iz));
                }
                // 2) Yanlış alet: 6 sn basılı tut, alet düşmeli ama o an hasar olmamalı
                yield return Basla(id, yanlis);
                Cagir(false);
                yield return new WaitForSeconds(0.3f);
                _seciliSlot = 0;
                tur.SlotKullan(0);
                int h0 = tur.Robot.Hasar;
                float g = 0f, dusme = -1f, ilkHasar = -1f;
                _demoBas = true;
                while (g < 14f)
                {
                    if (dusme < 0f && tur.Yerdekiler.Exists(y => y.Dustu)) { dusme = g; _demoBas = false; }
                    if (dusme >= 0f && g > dusme + 0.9f && g < dusme + 1f) { yield return cek($"{n:00}_{id}_4dustu", 0); g = dusme + 1f; }
                    if (ilkHasar < 0f && tur.Robot.Hasar > h0) ilkHasar = g;
                    g += Time.deltaTime;
                    yield return null;
                }
                _demoBas = false;
                // Düşen alete yavaşça sürülür ve AL tuşuyla geri alınır
                bool alindi = false;
                for (float s = 0f; s < 5f && !alindi; s += Time.deltaTime)
                {
                    _demoJoy = tur.BaglamTusu == "AL" ? (Vector2?)null : new Vector2(0f, 0.35f);
                    if (tur.BaglamTusu == "AL") tur.BaglamTusunaBas();
                    yield return null;
                    alindi = tur.Slotlar[0].Dolu;
                }
                _demoJoy = null;
                yaz.WriteLine(string.Format(inv, "{0} YANLIS ALET: alet {1:0.0}. sn dustu, ilk hasar {2:0.0}. sn, toplam hasar {3}, tus '{4}', geri alindi {5}", id, dusme, ilkHasar, tur.Robot.Hasar - h0, tur.BaglamTusu, alindi));
            }
            // 3) Ölüm: robot sürülemez, rapor kendiliğinden açılır
            yield return Basla(YaratikId.Barghest, YakalamaAleti.CamFanus);
            foreach (var parca in new[] { "batarya", "far", "tampon" }) if (!Ilerleme.Var(parca)) Ilerleme.V.Yukseltmeler.Add(parca);   // yalnız deneme kaydı
            tur.FotografCek();
            yield return new WaitForSeconds(1f);
            tur.SlotKullan(2);
            yield return new WaitForSeconds(0.5f);
            tur.Robot.HasarAl(9);
            yield return null;
            var olum = _simKaynak.Konum;
            _demoJoy = new Vector2(0f, 1f);
            yield return new WaitForSeconds(1.5f);
            yield return cek("90_baglanti_koptu", 2);
            float yol = Vector2.Distance(olum, _simKaynak.Konum);
            for (float t = 0f; t < 6f && _ekran == Ekran.Tur; t += Time.deltaTime) yield return null;
            _demoJoy = null;
            yaz.WriteLine(string.Format(inv, "OLUM: bozulduktan sonra yol {0:0.00} m, ekran {1}", yol, _ekran));
            yield return new WaitForSeconds(2.2f);
            yield return cek("91_rapor_yazilirken", 2);
            _raporBaslangic -= 999f;
            yield return null;
            yield return null;
            _raporTakip = false;
            _raporKaydir = 99999f;
            yield return cek("92_rapor_fotograf", 4);
            OfiseGec();
            OfisOgesiAc(Sekme.Tedarik, true);
            yield return cek("93_market_robot", 10);
            _marketEkipman = true;
            yield return cek("94_market_ekipman", 6);
            OfisOgesiKapat(true);
            _katman = Katman.Ayarlar;
            yield return cek("95_ayarlar", 6);
            yaz.WriteLine("BITTI");
            yaz.Dispose();
            Ilerleme.GercekKaydaDon();
            Application.Quit();
        }

        float? _demoTilsim;
        TilsimDurum? _demoTilsimDurum;

        /// <summary>
        /// Geliştirici denemesi (SHOT_MOD=huylar, ~2,5 dk): türlerin kendine özgü huylarını ve uyanık olaylarını simülasyon evinde kurar,
        /// ölçülen sonucu huylar.txt'ye yazar, görüntülerini çeker. Madalyonun bütün hâllerini de sırayla gösterir.
        /// </summary>
        IEnumerator HuyDenemesi(string klasor, Func<string, int, IEnumerator> cek)
        {
            var yaz = new StreamWriter(Path.Combine(klasor, "huylar.txt"), false) { AutoFlush = true };
            var inv = System.Globalization.CultureInfo.InvariantCulture;
            _robotlu = false;
            _mod = KaynakModu.Simulasyon;
            IEnumerator Basla(YaratikId id, TurAleti ikinci)
            {
                _demoJoy = null; _demoBas = false;
                if (tur.Aktif) tur.Iptal();
                Ilerleme.TestSeviyesiSec(3, false, false);
                _ofisEgitimAdim = 3;
                _yukleme[0] = Slot.Yak(StillhouseKatalog.Getir(id).YakalamaAleti);
                _yukleme[1] = Slot.Tur(ikinci);
                _yukleme[2] = Slot.Tur(TurAleti.Mum);
                TuruBaslat(new TurAyari { Asama = OyunAsamasi.Yakalama, Zorluk = 2, Sabit = id, YakalamaIsi = true });
                tur.Robot.FarAcik = false;
                _seciliSlot = 1;
                _demoJoy = new Vector2(0f, 1f);
                for (float t = 0f; t < 4.0f; t += Time.deltaTime) yield return null;
                _demoJoy = null;
                yield return new WaitForSeconds(0.3f);
                tur.DenemeKuleBulundu();
            }
            bool Cagir(float uzak)
            {
                var p = _simKaynak.Konum;
                float r = _simKaynak.Yaw * Mathf.Deg2Rad;
                for (int i = 0; i < 12; i++)
                    if (tur.Aktor.Belir(p, _simKaynak.Yaw, p + new Vector2(Mathf.Sin(r), Mathf.Cos(r)) * uzak, false)) return true;
                return false;
            }
            void Not(string s) => yaz.WriteLine(s);

            // Madalyonun hâlleri
            yield return Basla(YaratikId.Wisp, TurAleti.Ampul);
            var haller = new (string ad, float t, TilsimDurum d)[] { ("sakin", 0f, TilsimDurum.Normal), ("uzak", 0.38f, TilsimDurum.Normal), ("orta", 0.62f, TilsimDurum.Normal), ("yakin", 0.95f, TilsimDurum.Normal), ("tehlike", 1f, TilsimDurum.Tehlike), ("saklan", 0.3f, TilsimDurum.Saklan), ("parazit", 0.5f, TilsimDurum.Parazit) };
            foreach (var h in haller)
            {
                _demoTilsim = h.t; _demoTilsimDurum = h.d;
                yield return new WaitForSeconds(0.7f);
                yield return cek("madalyon_" + h.ad, 0);
            }
            _demoTilsim = null; _demoTilsimDurum = null;

            // Ampul: sönük, tepki anında, patladıktan sonra
            tur.SlotKullan(1);
            yield return new WaitForSeconds(0.6f);
            _demoJoy = new Vector2(0f, -0.5f);
            yield return new WaitForSeconds(0.8f);
            _demoJoy = null;
            tur.FarDegistir();
            yield return new WaitForSeconds(0.4f);
            yield return cek("ampul_1sonuk", 2);
            var ampul = tur.Yerdekiler.Find(y => y.Tur == TurAleti.Ampul);
            if (ampul != null)
            {
                ampul.Ampul(1f, false);
                yield return new WaitForSeconds(0.25f);
                yield return cek("ampul_2yaniyor", 0);
                ampul.Ampul(1f, true);
                yield return new WaitForSeconds(4f);
                yield return cek("ampul_3patladi", 0);
            }

            // Ifrit: far kapalıyken uzaktan soluk kor, far açılınca söner. Sonra alev duvarı
            yield return Basla(YaratikId.Ifrit, TurAleti.Tuz);
            float enCok = 0f;
            for (float t = 0f; t < 5f; t += Time.deltaTime) { enCok = Mathf.Max(enCok, tur.Aktor.YemGucu); yield return null; }
            {
                var f = tur.Aktor.YemKonumu - _simKaynak.Konum;
                Not(string.Format(inv, "Ifrit: far kapali kor gucu {0:0.00}, uzaklik {1:0.00} m, bakisa aci {2:0}", enCok, f.magnitude, Mathf.DeltaAngle(_simKaynak.Yaw, Mathf.Atan2(f.x, f.y) * Mathf.Rad2Deg)));
                // Kor kadraja girsin diye robot ona döner
                for (float t = 0f; t < 5f; t += Time.deltaTime)
                {
                    f = tur.Aktor.YemKonumu - _simKaynak.Konum;
                    float a = Mathf.DeltaAngle(_simKaynak.Yaw, Mathf.Atan2(f.x, f.y) * Mathf.Rad2Deg);
                    if (Mathf.Abs(a) < 8f) break;
                    _demoJoy = new Vector2(Mathf.Sign(a) * 0.5f, 0f);
                    yield return null;
                }
                _demoJoy = null;
                yield return new WaitForSeconds(0.3f);
                yield return cek("ifrit_kor", 2);
                tur.FarDegistir();
                yield return new WaitForSeconds(2f);
                Not(string.Format(inv, "Ifrit: far acikken kor gucu {0:0.00}", tur.Aktor.YemGucu));
            }
            tur.DenemeOlay();
            yield return new WaitForSeconds(1f);
            yield return cek("ifrit_alev_duvari_1farli", 0);
            tur.FarDegistir();
            yield return new WaitForSeconds(0.8f);
            yield return cek("ifrit_alev_duvari_2farsiz", 0);

            // Kobold: tuzun başına gidip oyalanır
            yield return Basla(YaratikId.Kobold, TurAleti.Tuz);
            tur.SlotKullan(1);
            yield return new WaitForSeconds(0.4f);
            _demoJoy = new Vector2(0f, -0.6f);
            yield return new WaitForSeconds(1.8f);
            _demoJoy = null;
            tur.FarDegistir();
            bool cikti = Cagir(1.6f);
            float basinda = 0f, ilk = -1f;
            bool cekildi = false;
            for (float t = 0f; t < 18f; t += Time.deltaTime)
            {
                if (tur.Aktor.TuzBasinda) { if (ilk < 0f) ilk = t; basinda += Time.deltaTime; }
                if (!cekildi && basinda > 1.2f) { cekildi = true; yield return cek("kobold_tuz_basinda", 0); }
                yield return null;
            }
            Not(string.Format(inv, "Kobold: belirdi {0}, tuza {1:0.0}. sn vardi, basinda {2:0.0} sn kaldi", cikti, ilk, basinda));

            // Barghest: sakin dönemde görünmez, görününce hemen saldırır
            yield return Basla(YaratikId.Barghest, TurAleti.Tuz);
            bool erken = false;
            for (float t = 0f; t < 6f; t += Time.deltaTime) { erken |= tur.Aktor.Durum != YaratikAktor.Hal.Gizli; yield return null; }
            cikti = Cagir(1.7f);
            float gorundu = -1f, saldirdi = -1f;
            for (float t = 0f; t < 8f && saldirdi < 0f; t += Time.deltaTime)
            {
                if (gorundu < 0f && tur.Aktor.Gorunur) gorundu = t;
                if (tur.Aktor.Durum == YaratikAktor.Hal.Yaklasiyor) saldirdi = t;
                yield return null;
            }
            Not(string.Format(inv, "Barghest: sakin donemde gorundu {0}, belirdi {1}, gorunme {2:0.0}. sn, saldiri {3:0.0}. sn", erken, cikti, gorundu, saldirdi));

            // Kikimora: robot hareket ederken kıpırdamaz, durunca yaklaşır
            yield return Basla(YaratikId.Kikimora, TurAleti.Tuz);
            cikti = Cagir(1.9f);
            yield return new WaitForSeconds(0.8f);
            var a0 = tur.Aktor.Konum2;
            _demoJoy = new Vector2(0.45f, 0f);
            yield return new WaitForSeconds(0.5f);
            var a1 = tur.Aktor.Konum2;
            yield return new WaitForSeconds(1.5f);
            var a2 = tur.Aktor.Konum2;
            _demoJoy = new Vector2(-0.45f, 0f);
            yield return new WaitForSeconds(2f);
            _demoJoy = null;
            yield return new WaitForSeconds(0.3f);
            float m0 = tur.Aktor.Mesafe;
            var a3 = tur.Aktor.Konum2;
            yield return cek("kikimora_1robot_durdu", 0);
            yield return new WaitForSeconds(2.2f);
            yield return cek("kikimora_2yaklasti", 0);
            Not(string.Format(inv, "Kikimora: belirdi {0}, robot hareketliyken yol {1:0.000} m, robot dururken yol {2:0.00} m, mesafe {3:0.00} -> {4:0.00}, hal {5}", cikti, Vector2.Distance(a1, a2), Vector2.Distance(a3, tur.Aktor.Konum2), m0, tur.Aktor.Mesafe, tur.Aktor.Durum));

            // Dullahan: plağa kaydederken görüntü kararır. Sonra yerdeki kesik baş
            yield return Basla(YaratikId.Dullahan, TurAleti.Tuz);
            cikti = Cagir(1.5f);
            yield return new WaitForSeconds(1.5f);
            _seciliSlot = 0;
            tur.SlotKullan(0);
            yield return cek("dullahan_1gramofon_hazir", 6);
            _demoBas = true;
            float karar = 0f;
            for (int i = 0; i < 4; i++)
            {
                for (float t = 0f; t < 0.4f; t += Time.deltaTime) { karar = Mathf.Max(karar, tur.KayitKarartma01); yield return null; }
                yield return cek("dullahan_2kayit_" + i, 0);
            }
            _demoBas = false;
            Not(string.Format(inv, "Dullahan: belirdi {0}, kayitta en cok kararma {1:0.00}, dolum {2:0.00}", cikti, karar, tur.YakalamaDolum));
            yield return Basla(YaratikId.Dullahan, TurAleti.Tuz);
            tur.FarDegistir();
            tur.DenemeOlay();
            yield return new WaitForSeconds(1f);
            yield return cek("dullahan_3kesik_bas", 0);

            // Kalan uyanık olayların ekranı
            foreach (var id in new[] { YaratikId.Karakoncolos, YaratikId.Gremlin, YaratikId.Changeling, YaratikId.Lampad, YaratikId.Kikimora, YaratikId.Wisp })
            {
                yield return Basla(id, TurAleti.Tuz);
                tur.FarDegistir();
                if (id == YaratikId.Lampad || id == YaratikId.Changeling) Cagir(1.5f);
                tur.DenemeOlay();
                yield return new WaitForSeconds(id == YaratikId.Kikimora ? 7f : 1.2f);
                yield return cek("olay_" + id, 0);
            }
            Not("BITTI");
            yaz.Dispose();
            Ilerleme.GercekKaydaDon();
            Application.Quit();
        }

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
            if (Ayar.Ortam("SHOT_MOD") == "huylar") { yield return HuyDenemesi(klasor, Cek); yield break; }
            if (Ayar.Ortam("SHOT_MOD") == "yaratik") { yield return YaratikDenemesi(klasor, Cek); yield break; }
            if (Ayar.Ortam("SHOT_MOD") == "egitim") { yield return EgitimDenemesi(klasor, Cek); yield break; }
            if (Ayar.Ortam("SHOT_MOD") == "yeni")
            {
                // 1) Bağlantı ekranı
                _aramaBaslangic = Time.unscaledTime - 10f;
                _ofis?.ModAyarla(OfisSahnesi.KameraModu.Baglanti, "", 0f, false, true);
                yield return Cek("01_baglanti_yeni", 16);

                // 2) Ayarlar katmanı
                OfiseGec();
                _ofis?.ModAyarla(OfisSahnesi.KameraModu.Ofis, "", 0f, false, true);
                _katman = Katman.Ayarlar;
                yield return Cek("05_ayarlar_yeni", 10);

                // 3) Ofis ekranı + alt "Masa 8'e hoş geldin" şeridi + 3B haplar
                _katman = Katman.Yok;
                Ilerleme.V.EgitimBitti = false;
                _ofisEgitimAdim = 0;
                _ofis?.ModAyarla(OfisSahnesi.KameraModu.Ofis, "", 0f, false, true);
                yield return Cek("06_ofis_mobil", 12);

                // 7) Bilgisayar CRT hazırlık sekmesi
                HazirligaGec();
                yield return Cek("07_bilgisayar_mobil", 10);

                // 8) Açılış hikâyesi slayt 1
                OfisOgesiKapat(true);
                TanitimiBaslat();
                yield return Cek("08_tanitim_mobil", 12);

                Debug.Log("[Stillhouse] yeni mobil önizleme görüntüleri hazır: " + klasor);
                Application.Quit();
                yield break;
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

            // 3) Sinematik tanıtım (hikâye sahnesi 2)
            _robotlu = false;
            _mod = KaynakModu.Simulasyon;
            _ekran = Ekran.Tanitim;
            _tanitimSahne = 1;
            _tanitimSahneZaman = Time.unscaledTime - 2f;
            _ofis?.ModAyarla(OfisSahnesi.KameraModu.Tanitim, "", 0.25f, false, true);
            yield return Cek("03_tanitim", 10);

            // 4) Gerçek 3B Ofis (sol üstte Seviye+Bakiye, sağ üstte sadece Ayarlar, Ofis Eğitimi!)
            OfiseGec();
            _ofis?.ModAyarla(OfisSahnesi.KameraModu.Ofis, "", 0f, false, true);
            foreach (int t in new[] { 0, 3, 4, 7 }) Ilerleme.V.Raporlar.Add(new KayitliRapor { GercekTur = t, Teshis = t, Dogru = true, Yakalama = t == 3 ? 1 : 0, Adres = "", Tarih = "", SirketNotu = "" });
            _ofis?.PanoGuncelle();
            yield return Cek("04_ofis_3b", 12);
            Ilerleme.V.Raporlar.RemoveAll(r => r.Adres == "");
            _ofis?.GunlukDuzen(7, true);   // başka bir gün ve Taşma'dan sonrası: eşyalar az oynar, poster yamuk
            yield return Cek("04b_ofis_baska_gun", 8);
            _ofis?.GunlukDuzen(1, false);

            // 5) 3B Ofis: Bilgisayar (Ödeme tablosuz, kule kurulumu seçenekli CRT terminal)
            OfisOgesiAc(Sekme.Isler, true);
            yield return Cek("05_ofis_bilgisayar", 10);

            // 5b) Ricası olan ileri bir iş dosyası: ev fotoğrafı, müşterinin sözü, rica kutusu
            Ilerleme.V.EgitimBitti = true;
            for (int n = 3; n < 60; n++)
                if (IsDosyasi.Al(n).Rica != Rica.Yok) { Ilerleme.V.IsNo = n; break; }
            OfisOgesiAc(Sekme.Isler, true);
            yield return Cek("05b_is_dosyasi", 10);
            Ilerleme.V.IsNo = 1;
            Ilerleme.V.EgitimBitti = false;

            // 6) 3B Ofis: Market (2x4 = 8 parça)
            OfisOgesiAc(Sekme.Tedarik, true);
            yield return Cek("06_ofis_market", 10);
            _marketEkipman = true;
            yield return Cek("06b_ofis_ekipman", 10);
            _marketEkipman = false;

            // 7) 3B Ofis: Saha Kitabı (fotoğrafsız & ikonsuz gerçek kitap tipografisi + belirgin baskın enerji)
            OfisOgesiAc(Sekme.Kitap, true);
            yield return Cek("07_ofis_kitap", 10);
            Ilerleme.V.Op7Yakinlik = 1;
            Ilerleme.V.Gelen.Add("op7_yok");
            _kitapSayfa = 8;
            yield return Cek("07b_kitap_elyazisi", 10);
            _kitapSayfa = 0;
            Ilerleme.V.Op7Yakinlik = 0;
            Ilerleme.V.Gelen.Remove("op7_yok");
            OfisOgesiAc(Sekme.Posta, true);
            yield return Cek("07c_posta", 10);
            foreach (var ek in new[] { "yemekhane", "cizim", "bekci", "op7_foto" }) Ilerleme.V.Gelen.Add(ek);
            _okunanPosta = "op7_foto";
            yield return Cek("07d_posta_fotograf", 10);
            _okunanPosta = "bekci";
            Ilerleme.V.Cevaplanan.Add("bekci");
            Ilerleme.V.CevapKaydi.Add("bekci|1");
            yield return Cek("07e_posta_yanit", 10);

            // Rapor dolabının ikinci çekmecesi: robotun altına takılıp gelen eşyalar
            foreach (int es in new[] { 0, 2, 3, 5, 6, 7 }) Ilerleme.V.Esyalar.Add(es);
            Ilerleme.V.CevapKaydi.Add("esya_2|0");
            _raporEsya = true;
            OfisOgesiAc(Sekme.Raporlar, true);
            yield return Cek("07f_bulunan_esyalar", 10);
            _raporEsya = false;

            // 8) 3B Ofis: Çalışan Belgesi (çizgilere tam hizalı)
            OfisOgesiAc(Sekme.Belge, true);
            yield return Cek("08_ofis_belge", 10);

            // 9) Ayarlar katmanı (ses kaydırıcı çubuğu + hikâyeli açıklamalar)
            OfisOgesiKapat(true);
            _katman = Katman.Ayarlar;
            yield return Cek("09_ayarlar", 8);
            _katman = Katman.Yok;

            // 10) Hazırlık
            HazirligaGec();
            yield return Cek("10_hazirlik", 8);

            // 11) Tur: 3B Simülasyon Ev + yeni kompakt sol üst HUD + canlı Telsiz frekans barı + saçılmış Tuz + küçük Mum
            TuruBaslat();
            yield return new WaitForSecondsRealtime(3.1f);
            yield return Cek("11a_dosya_karti", 1);
            yield return new WaitForSecondsRealtime(2.6f);
            for (int f = 0; f < 14; f++) { _simKaynak?.Sur(0.85f, 0.25f, 0.65f); yield return null; }
            _simKaynak?.Sur(0f, 0f, 0f);
            if (tur.Slotlar[0].Dolu) { _seciliSlot = 0; tur.SlotKullan(0); } // Mum yerde
            if (tur.Slotlar[1].Dolu) _seciliSlot = 1; // Slot 1 (Diyapazon) elde seçili kalsın!
            yield return Cek("11_tur_yeni_hud", 16);

            // 11b) Fotoğraf baskısı ve darbede çatlayan cam
            tur.OtoYaratikGoster();
            yield return new WaitForSecondsRealtime(1.2f);
            tur.FotografCek();
            yield return new WaitForSecondsRealtime(1.1f);
            yield return Cek("11b_foto_baskisi", 1);
            yield return new WaitForSecondsRealtime(2.5f);
            tur.OtoYaratikGoster();
            yield return new WaitForSecondsRealtime(1.6f);
            tur.DenemeDarbe();
            yield return new WaitForSecondsRealtime(0.35f);
            yield return Cek("11c_cam_catlagi", 1);

            // 11d-11e) Evin gecesi: şimşeğin tepesini yakalamak için zaman bir an yavaşlatılır
            yield return new WaitForSecondsRealtime(6.5f);
            tur.DenemeEvIsigi(OrtamSarti.Firtina);
            Time.timeScale = 0.05f;
            yield return new WaitForSecondsRealtime(1.1f);
            yield return Cek("11d_simsek", 1);
            Time.timeScale = 1f;
            yield return new WaitForSecondsRealtime(3f);
            tur.DenemeEvIsigi(OrtamSarti.Sokak);
            yield return new WaitForSecondsRealtime(1.8f);
            yield return Cek("11e_araba_1", 1);
            yield return new WaitForSecondsRealtime(0.5f);
            yield return Cek("11e_araba_2", 1);

            // 12) Teşhis Defteri
            tur.DefterIsaret(Enerji.Isi);
            _katman = Katman.Defter;
            yield return Cek("12_yeni_defter", 8);
            _katman = Katman.Yok;

            // 13) Kapı Portalı (ekipman değiştirme ekranı)
            _katman = Katman.Kapi;
            yield return Cek("13_kapi_portal", 8);
            _katman = Katman.Yok;

            // 14) Daktilo Fişi Rapor Ekranı
            FotoArsivi.KitabaYapistir(8, tur.Fotograflar);
            TuruBitir();
            _raporBaslangic -= 999f;
            yield return new WaitForSecondsRealtime(1f);   // ekran kapanış geçişi (0,75 sn) bitsin
            yield return Cek("14_rapor_fisi", 10);
            _raporKaydir = 99999f;
            yield return Cek("14b_rapor_kaset", 20);

            // 15) Oyuncunun karesi kitaptaki sayfaya yapışmış, yanında el yazısı
            OfiseGec();
            Ilerleme.V.Op7Yakinlik = 1;
            Ilerleme.V.Gelen.Add("op7_yok");
            OfisOgesiAc(Sekme.Kitap, true);
            _kitapSayfa = 8;
            yield return new WaitForSecondsRealtime(1f);
            yield return Cek("15_kitap_fotografi", 12);

            Debug.Log("[Stillhouse] yeni tasarım görüntüleri hazır: " + klasor);
            Application.Quit();
        }

        void OtoIzlemeBaslat(bool acik)
        {
            _otoIzleme = acik;
            _otoSure = 0f;
            _otoAdim = 0;
            _otoJoy = Vector2.zero;
            if (_kaynak != null) _otoOncekiYaw = _kaynak.Yaw;
            if (acik) Toast("Oto-Tur izleme başladı. İstediğin an kontrolü alabilirsin.");
        }

        void OtoIzlemeGuncelle(float dt)
        {
            if (_kaynak == null || tur == null) return;
            _otoSure += dt;
            float dyaw = Mathf.DeltaAngle(_otoOncekiYaw, _kaynak.Yaw);
            _otoOncekiYaw = _kaynak.Yaw;
            float hedefX = Mathf.Clamp(dyaw * 0.45f, -0.75f, 0.75f);
            float hedefY = (_otoSure > 3.2f && _otoSure < 4.5f) || (_otoSure > 7.2f && _otoSure < 8.4f) ? 0.15f : 0.90f;
            _otoJoy = Vector2.Lerp(_otoJoy, new Vector2(hedefX, hedefY), 1f - Mathf.Exp(-6f * dt));

            // 1) 3.8 sn: Mumu seç ve yere bırak (gerçekçi boyutta 3B mum yerde görünsün)
            if (_otoAdim == 0 && _otoSure >= 3.8f)
            {
                _otoAdim = 1;
                if (tur.Slotlar[0].Dolu) { _seciliSlot = 0; tur.SlotKullan(0); }
            }
            // 2) 7.6 sn: Tuzu seç ve yere dök
            else if (_otoAdim == 1 && _otoSure >= 7.6f)
            {
                _otoAdim = 2;
                int ti = Array.FindIndex(tur.Slotlar, s => s.Dolu);
                if (ti >= 0) { _seciliSlot = ti; tur.SlotKullan(ti); }
            }
            // 3) 9.8 sn: 3B yaratığı koridorda belirgin biçimde göster!
            else if (_otoAdim == 2 && _otoSure >= 9.8f)
            {
                _otoAdim = 3;
                tur.OtoYaratikGoster();
            }
            // 4) 17 sn: Bir kez daha yaratık veya fotoğraf aksiyonu
            else if (_otoAdim == 3 && _otoSure >= 17.0f)
            {
                _otoAdim = 4;
                tur.FotografCek();
            }
        }
    }
}
