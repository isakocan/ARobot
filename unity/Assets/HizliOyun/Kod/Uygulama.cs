using System;
using System.Collections.Generic;
using System.IO;
using ARaki.AR;
using ARaki.Robot;
using ARaki.Stillhouse;
using ARaki.Video;
using UnityEngine;
using UnityEngine.InputSystem;

namespace HizliOyun
{
    public enum Ekran { Ana, Kesif, Ad, Yaris, Sonuc, Yakala, Odul, Garaj, Ekip, Ayar, Gosteri, Wifi, Baglan, Serbest }

    /// <summary>
    /// Uygulamanın girişi ve durum makinesi: Ana → (pist yoksa keşif) → Ad → Yarış → Sonuç → Ödül → Ana.
    /// Robot nesnesi sahnede kapalı durur (RealRobotLink açılınca robotu kendisi arar), yalnız ekip menüsü ya da deneme açar.
    /// Önce çalışır: kamera, CanliOnKamera derinlik karesinin yerini saklamadan önce yerine konur.
    /// </summary>
    [DefaultExecutionOrder(-50)]
    public sealed partial class Uygulama : MonoBehaviour
    {
        public Varliklar varliklar;
        public Camera kamera;
        public Renderer arkaPlan;
        public DerinlikGorunurlukSistemi derinlik;
        public KameraUyumu uyum;
        public MidasDerinlik midas;
        public RealRobotLink link;
        public RobotVideo video;
        public Renderer kure;

        ISurusKaynagi _kaynak;
        SanalRobot _sanal;
        RobotSurus _robot;
        Transform _oda;
        Kayitlar _kayit;
        DonusTablosu _donus;
        Kisi _kisi;

        Pist _pist;
        PistAgi _pistAgi;
        Gorunurluk _gorunur;
        YarisOyunu _vitrin, _oyun;
        PistNesneleri _nesneler;
        float _kalk = 99f;

        Kesif _kesif;
        KesifGorsel _kesifGorsel;
        int _isaretSayisi;
        bool _kesifSonuYaris;

        Govde _govde;
        Araba[] _araba;
        Efekt _efekt;
        Hud _hud;
        Ekranlar _ekranlar;
        Karartma _karartma;
        IsaretSahnesi _isaretSahnesi;
        readonly BakisKontrol _bakis = new BakisKontrol();
        Girdi _girdi;
        Func<Girdi> _deneme;      // denemede insan yerine oynayan
        Ekran _ekran;
        int _pozNo = -1;
        bool _sicra, _yakalaSecildi, _ilkAna = true;
        readonly Goz _goz = new Goz();
        readonly AkisOlcer _akisOlcer = new AkisOlcer();
        static readonly int AkisAdi = Shader.PropertyToID("_HizliAkis");
        float _gorus = Ayarlar.KameraGorus, _gorusHiz, _bitisYas, _tozAra, _akis, _akisParlak, _bos, _redYas;

        /// <summary>Telefon Wi-Fi'ı güç tasarrufuna alınca robotun görüntüsü takılıyor: düşük gecikme kilidi alınır.</summary>
        static void WifiUyanik()
        {
#if UNITY_ANDROID && !UNITY_EDITOR
            try
            {
                using var oyuncu = new AndroidJavaClass("com.unity3d.player.UnityPlayer");
                using var etkinlik = oyuncu.GetStatic<AndroidJavaObject>("currentActivity");
                using var wifi = etkinlik.Call<AndroidJavaObject>("getApplicationContext").Call<AndroidJavaObject>("getSystemService", "wifi");
                _wifiKilit = wifi.Call<AndroidJavaObject>("createWifiLock", 4, "HizliOyun");      // WIFI_MODE_FULL_LOW_LATENCY
                _wifiKilit.Call("setReferenceCounted", false); _wifiKilit.Call("acquire");
                Debug.Log("[HizliOyun] wifi kilidi " + _wifiKilit.Call<bool>("isHeld"));
            }
            catch (System.Exception e) { Debug.LogWarning("[HizliOyun] wifi kilidi alınamadı: " + e.Message); }
#endif
        }
        static AndroidJavaObject _wifiKilit;

        void Start()
        {
            Screen.sleepTimeout = SleepTimeout.NeverSleep; WifiUyanik(); AgBasla();
            Application.runInBackground = true;
            QualitySettings.vSyncCount = Application.isMobilePlatform ? 0 : 1;
            Application.targetFrameRate = 60;
            if (Application.isBatchMode) AudioListener.volume = 0f;      // penceresiz denemede ses çıkmasın
            string klasor = Ayar.Ortam("SHOT_DIR"), mod = Ayar.Ortam("SHOT_MOD");
            if (!string.IsNullOrEmpty(klasor) && (mod == "olc" || mod == "denge")) { if (mod == "olc") Deneme.Olc(klasor); else Deneme.Denge(klasor); Application.Quit(); return; }

            Ayarlar.TemaSec(PlayerPrefs.GetInt("hizli_gece", 0) == 1);
            Ayarlar.TercihleriYukle();
            _bakis.SensorleriAc();
            arkaPlan.sharedMaterial = new Material(varliklar.arka);
            _kayit = new Kayitlar(string.IsNullOrEmpty(klasor) ? Path.Combine(Application.persistentDataPath, "hizli") : Path.Combine(klasor, "kayit"));
            var son = _kayit.SonOynayanlar(1); if (son.Count > 0) _kisi = _kayit.Varsa(son[0]);      // adı ve garajı hazır gelir
            _donus = _kayit.Donus();
            _efekt = new Efekt(varliklar, kamera); _fisek = new HavaiFisek(_efekt, kamera);
            _isaretSahnesi = IsaretSahnesi.Kur(varliklar);
            BasmaTepkisi.Ses = () => _efekt.Ver(Olay.Dugme);
            _karartma = Karartma.Kur();
            _ekranlar = Ekranlar.Kur(varliklar);
            KaynakKur(!string.IsNullOrEmpty(Ayar.Ortam("ROBOT")) || string.IsNullOrEmpty(klasor));      // açılışta hep gerçek robot aranır, ekip menüsünden sanala geçilir
            if (mod == "cekim") CekimBaslat(klasor);
            else if (!string.IsNullOrEmpty(klasor)) DenemeBaslat(klasor, mod, Ayar.Ortam("SHOT_TEK") ?? "");
            else if (_robot != null && Ayar.Ortam("OTOTUR") == "1") KayitlaDeneme();
            else AnaGoster();
        }

        // ================================================================ kaynak: sanal ya da gerçek robot
        void KaynakKur(bool robotlu)
        {
            DunyaTemizle(); PistSil();
            TurKaydiKapat();
            if (_robot != null) { _robot.Kapat(); _robot = null; }
            if (_oda != null) Destroy(_oda.gameObject);
            _sanal = null; _efekt.Robot = null;
            _goz.Sifirla(); _pozNo = -1;
            arkaPlan.gameObject.SetActive(robotlu); derinlik.gameObject.SetActive(robotlu); uyum.gameObject.SetActive(robotlu); link.gameObject.SetActive(robotlu);
            _kayit.Sanal = !robotlu;
            var kayitli = _kayit.PistOku();
            var pist = kayitli == null ? null : kayitli.kol != null && kayitli.kol.Count > 8 ? DuzPist.Kur(kayitli.kol) : new Pist(kayitli.noktalar.ToArray());
            if (robotlu)
            {
                kamera.backgroundColor = Color.black;
                _robot = new RobotSurus(varliklar, link, video, kure, kamera, arkaPlan, uyum, midas, derinlik, _goz);
                _kaynak = _robot; _efekt.Robot = _robot;
                _robot.KokIste(kayitli != null ? kayitli.kok : -1);      // kayıtlı pist hangi işarete göre çizildiyse konum ondan başlar
                TurKaydiAc();
            }
            else SanalKur(pist, Vector2.zero, new Vector2(1.9f, 1.5f), new Vector2(-1.3f, -1f), 0f);
            if (pist != null) PistKur(pist, false);
        }

        void SanalKur(Pist pist, Vector2 orta, Vector2 yarim, Vector2 yer, float yaw)
        {
            kamera.backgroundColor = Ayarlar.Renk(0xC9CDD3);
            if (pist != null)
            {
                Vector2 a = pist.Orta[0], b = a;
                foreach (var p in pist.Orta) { a = Vector2.Min(a, p); b = Vector2.Max(b, p); }
                orta = (a + b) * 0.5f; yarim = (b - a) * 0.5f; yer = pist.Orta[0]; yaw = pist.YawS(0f);
            }
            if (_oda != null) Destroy(_oda.gameObject);
            _oda = SanalOda.Kur(varliklar, orta, yarim);
            if (!Enum.TryParse(Ayar.Ortam("SANAL"), true, out SanalRobot.Tip tip)) tip = SanalRobot.Tip.Orta;
            _sanal = new SanalRobot(tip, 0.3f) { Oda = SanalOda.Olcu(orta, yarim) };      // gerçek konum süzülmüş gelir
            _sanal.Isaretler.Clear();
            _sanal.Isaretler.AddRange(SanalOda.IsaretYerleri(orta, yarim));
            _sanal.Yerlestir(yer, yaw);
            _kaynak = _sanal; _goz.Sifirla(); _pozNo = -1;
            _isaretSahnesi?.Temizle();
        }

        // ================================================================ pist
        void PistSil()
        {
            if (_pistAgi != null) Destroy(_pistAgi.gameObject);
            if (_nesneler != null) Destroy(_nesneler.gameObject);
            _pistAgi = null; _nesneler = null; _pist = null; _vitrin = null; _gorunur = null;
        }

        void PistKur(Pist p, bool kalkarak)
        {
            PistSil();
            _pist = p;
            _pistAgi = PistAgi.Kur(p, varliklar);
            if (_robot != null) { _gorunur = new Gorunurluk(p); _pistAgi.KesitGorunur = _gorunur.Deger; }
            _vitrin = new YarisOyunu(p, _kaynak, _donus);
            NesneKur(_vitrin);
            _kalk = kalkarak ? 0f : 99f;
        }

        void NesneKur(YarisOyunu y)
        {
            if (_nesneler != null) Destroy(_nesneler.gameObject);
            _nesneler = PistNesneleri.Kur(y, varliklar);
            if (_gorunur != null) { _nesneler.Gorunur = _gorunur.Deger; _nesneler.YerGorunur = _gorunur.Deger; }
        }

        /// <summary>Yarış ya da yakalamadan kalan her şeyi kaldırır, pist kalır.</summary>
        void DunyaTemizle()
        {
            if (_hud != null) { _hud.Kumanda.Sil(); _hud = null; }
            if (_govde != null) Destroy(_govde.gameObject);
            if (_araba != null) foreach (var a in _araba) if (a != null) Destroy(a.gameObject);
            if (_kesifGorsel != null) _kesifGorsel.Sil();
            if (_oyunAyar) { _oyunAyar = false; _ekranlar.Kapat(); }
            _oyunAyarIste = _oyunAyarKapat = false;
            YakalaTemizle(); SerbestTemizle(); AyarTemizle(); GosteriTemizle();
            _govde = null; _araba = null; _kesifGorsel = null; _kesif = null; _oyun = null;
            _efekt.Ses.Motor(false, 0f, false, 0f);
        }

        // ================================================================ ekranlar
        void Gec(Action yap) => _karartma.Gec(yap);

        void Ac(Ekran e) { _ekran = e; _bos = 0f; }

        void AnaGoster()
        {
            DunyaTemizle();
            if (_vitrin != null) NesneKur(_vitrin);
            Ac(Ekran.Ana); _kose = 0f;
            _bakis.Sifirla();
            _isaretSahnesi?.ModAyarla(SahneModu.Yaris);
            Ayarlar.ArkaAyarla(false);
            _efekt.Ses.Muzik(varliklar.muzikMenu, Ayarlar.MuzikSes);
            var skor = _pist != null ? _kayit.Skorlar(_pist.Id, YarisOyunu.TurHesapla(_pist), 3) : new List<(string, float)>();
            _ekranlar.Ana(_pist != null, skor, _robot != null ? () => _robot.Durum : (Func<string>)null, () => AdSec(false), () => { if (_pist != null) AdSec(true); else Gec(() => KesifBaslat(true, true)); },      // safari de pistte: pist yoksa önce o çizilir
                 () => Gec(() => KesifBaslat(true)), _kisi != null ? () => Gec(() => GarajGoster(AnaGoster)) : null,
                () => true, () => { _ekipNot = ""; if (_robot != null && !link.IsConnected) _ayarSekme = 2; Gec(EkipGoster); },      // robot yoksa bağlanma sekmesi açılır. AYARLAR hep görünür
                en => { Ayarlar.DilSec(en); AnaGoster(); }, () => AdSec(false, true));
        }

        bool _yeniOyuncu;      // gösteri ekranından dönünce başkası gelmiş olabilir: ad boş gelir

        void AdSec(bool yakala, bool serbest = false) => Gec(() =>
        {
            _yakalaSecildi = yakala; DunyaTemizle();
            AdCiz(serbest, _yeniOyuncu || _kisi == null || _kayit.Varsa(_kisi.ad) == null ? "" : _kisi.ad, new Takili());
        });

        void AdCiz(bool serbest, string ilkAd, Takili taslak)
        {
            Ac(Ekran.Ad);
            _ekranlar.Ad(ilkAd, taslak, _kayit.SonOynayanlar(3), _kayit.Varsa, (ad, t) => Gec(() =>
            {
                _kisi = _kayit.Bul(ad); _kisi.takili = t; _kisi.son = DateTimeOffset.UtcNow.ToUnixTimeSeconds(); _yeniOyuncu = false;
                _kayit.KisileriYaz();
                if (serbest) SerbestBaslat(); else if (_yakalaSecildi) YakalaBaslat(); else YarisBaslat();
            }), (ad, t) => Gec(() =>
            {
                // kayıtlı olmayan oyuncu garaja taslakla girer, adı BAŞLA'ya basınca kaydolur
                _kisi = _kayit.Varsa(ad) ?? new Kisi { ad = ad.Trim() == "" ? "Misafir" : ad, takili = t };
                _garajYuva = 1; var kim = _kisi; _yeniOyuncu = false;
                GarajGoster(() => AdCiz(serbest, ad, kim.takili));
            }), () => Gec(AnaGoster));
        }

        // ================================================================ keşif turu
        /// <param name="yarisla">pist çıkınca aynı kişi hemen yarışır (ekip çizerse ana ekrana döner)</param>
        void KesifBaslat(bool yarisla, bool safari = false)
        {
            _ekranlar.Kapat(); DunyaTemizle(); PistSil();
            Ac(Ekran.Kesif);
            _kesifSonuYaris = yarisla; _yakalaSecildi = safari;
            _bakis.Sifirla();
            _isaretSahnesi?.ModAyarla(SahneModu.Kesif);
            _kesif = new Kesif(_kaynak, _donus);
            _kesifGorsel = KesifGorsel.Kur(_kesif, varliklar, kamera);
            _kesifGorsel.Kumanda.MerkezleBas = () => _bakis.Merkezle();
            _kesifGorsel.BastanBas = KesifTamBastan;
            _kesifGorsel.Kumanda.AyarKur(-30f, OyunAyarIste);
            _govde = Govde.Kur(varliklar, kamera, new Takili());
            _isaretSayisi = 1; _redYas = 0f; _tik = 4; _kesifUyari = 0;
            _efekt.Ses.Muzik(varliklar.muzikMenu, Ayarlar.MuzikKisik);
        }

        int _tik, _kesifUyari;
        KesifDurumu _kesifEski;

        /// <summary>Keşif baştan: işaretler de yeniden öğrenilir.</summary>
        void KesifTamBastan() { _kesif.TamBastan(); _kesifGorsel.Sifirla(); _tik = 4; _isaretSayisi = 1; _kesifGorsel.Kumanda.Mesaj("Baştan", 1f, Color.white, 0.5f); }

        void KesifGuncelle(float dt)
        {
            if (_kesif.SecimBekliyor && _deneme != null && _kesif.DurumYasi > 2f) _kesif.BuradanBasla();      // denemede kendiliğinden
            var gp = Gamepad.current;
            if (gp != null && gp.buttonNorth.wasPressedThisFrame && _kesif.Durum != KesifDurumu.Hazir) { KesifTamBastan(); return; }      // Y: baştan
            if (_kesif.SecimBekliyor && Gamepad.current != null && Gamepad.current.buttonSouth.wasPressedThisFrame) _kesif.BuradanBasla();
            _kesif.Guncelle(dt, _girdi);
            var k = _kesifGorsel.Kumanda;
            if (_kesif.Durum == KesifDurumu.GeriSayim && _kesif.GeriSayi < _tik && _kesif.GeriSayi > 0)
            {
                _tik = _kesif.GeriSayi;
                k.Mesaj(_tik.ToString(), 0.95f, Color.white, 1.5f);
                _efekt.Ver(Olay.Tik);
                _efekt.Anons(_tik == 3 ? "uc" : _tik == 2 ? "iki" : "bir", true);
            }
            if (_kesif.Durum == KesifDurumu.Surus)
            {
                int n = _kaynak.Isaretler.Count;
                if (n > _isaretSayisi) { k.Mesaj($"İşaret {_kaynak.Isaretler[n - 1].id} bulundu", 1.1f, Color.white, 0.4f); _efekt.Ver(Olay.Isaret); }
                _isaretSayisi = Mathf.Max(1, n);
            }
            if (_kesif.Uyari != _kesifUyari)
            {
                _kesifUyari = _kesif.Uyari;
                if (_kesifUyari > 0) { k.Mesaj(_kesif.Hata + ", sürmeye devam et", 3f, Color.white, 0.4f); _efekt.Ver(Olay.Kacti, kamera.transform.position + kamera.transform.forward * 0.5f); }
            }
            if (_kesif.Durum != _kesifEski)
            {
                _kesifEski = _kesif.Durum;
                if (_kesif.Durum == KesifDurumu.Surus) { k.Mesaj("BAŞLA!", 0.9f, Ayarlar.Altin); _efekt.Ver(Olay.Basla); _efekt.Anons("basla", true); }
                if (_kesif.Durum == KesifDurumu.Red) { k.Mesaj(_kesif.Hata, 2.6f, Color.white, 0.5f); _efekt.Ver(Olay.Kacti, kamera.transform.position + kamera.transform.forward * 0.5f); _redYas = 0f; }
                if (_kesif.Durum == KesifDurumu.Hazir)
                {
                    _kayit.PistYaz(_kesif.Pist, new List<IsaretYeri>(_kaynak.Isaretler), _robot != null ? Mathf.Max(0, _robot.Kok) : 0);
                    PistKur(_kesif.Pist, true);
                    k.OyunGoster(false);
                    k.Mesaj("PİST HAZIR", 2f, Ayarlar.Altin);
                    _efekt.Ver(Olay.PistHazir);
                    _efekt.Anons("pist_hazir", true);
                    _redYas = 0f;
                }
            }
            if (_kesif.Durum == KesifDurumu.Red && (_redYas += dt) > 2.8f) { _kesifGorsel.Sifirla(); _kesif.Bastan(); _tik = 4; }
            if (_kesif.Durum == KesifDurumu.Hazir && (_redYas += dt) > 2.6f && !_karartma.Suruyor) { if (_kesifSonuYaris) AdSec(_yakalaSecildi); else Gec(AnaGoster); }
        }

        // ================================================================ yarış
        static readonly Takili TurboTakili = new Takili { araba = 1, surucu = "Panda" }, FistikTakili = new Takili { araba = 3, surucu = "Mushroom" };

        void YarisBaslat()
        {
            _ekranlar.Kapat(); DunyaTemizle();
            Ac(Ekran.Yaris);
            Ayarlar.ArkaAyarla(false);
            if (_kisi.takili.sapka == "tac" && !Rekortmen) _kisi.takili.sapka = "";      // taç yalnız rekor sahibinde
            var kosular = new List<(Kosu, string)>();
            foreach (var h in _kayit.Hayaletler(_pist.Id, YarisOyunu.TurHesapla(_pist))) kosular.Add((h, h.ad));
            _oyun = new YarisOyunu(_pist, _kaynak, _donus, kosular, _tekDizilis ? 0 : DenemeTohum > 0 ? DenemeTohum : UnityEngine.Random.Range(1, 100000));
            _oyun.Oldu += OlayGeldi;
            NesneKur(_oyun);
            _araba = new Araba[_oyun.Herkes.Length];
            for (int i = 0; i < _araba.Length; i++)
            {
                bool h = i >= _oyun.Rakipler.Length;
                _araba[i] = Araba.Kur(varliklar, h ? _oyun.Hayaletler[i - _oyun.Rakipler.Length].Kayit.takili : i == 0 ? TurboTakili : FistikTakili);
                if (h) _araba[i].HayaletYap(varliklar); else _araba[i].GecisKur(varliklar);
            }
            _govde = Govde.Kur(varliklar, kamera, _kisi.takili);
            _giris = GirisGorsel.Kur(varliklar, _pist); _guc = GucGorsel.Kur(varliklar, _kisi.takili.top);
            _hud = Hud.Kur(varliklar, kamera, _oyun, _kisi.takili.top);
            _hud.Kumanda.MerkezleBas = () => _bakis.Merkezle();
            _hud.Kumanda.AyarKur(-162f, OyunAyarIste);
            _hud.CekilisTik = () => _efekt.Ses.Cal("switch14", 0.30f, 1.3f, 0.05f);
            _bakis.Sifirla();
            _isaretSahnesi?.ModAyarla(SahneModu.Yaris);
            if (_kisi.yaris > 0) _hud.IpucuKapat();
            _efekt.Korna = _kisi.takili.korna;
            _efekt.Ses.Muzik(varliklar.muzikYaris, Ayarlar.MuzikKisik);
            _bitisYas = 0f;
        }

        void OlayGeldi(Olay o, float deger)
        {
            var yer = kamera.transform.position + kamera.transform.forward * 0.42f; yer.y = 0.05f;
            var k = _hud.Kumanda;
            if (o == Olay.Altin) { yer = _nesneler.AltinYeri((int)deger); if (_cekim == null) _hud.AltinUcur(yer); }
            else if (o == Olay.Engel)
            {
                yer = _nesneler.EngelYeri((int)deger);
                Vector3 sag = kamera.transform.right;
                _nesneler.EngelVur((int)deger, sag * (UnityEngine.Random.value < 0.5f ? -1f : 1f) + kamera.transform.forward * 0.4f);
            }
            else if (o == Olay.KalkanKorudu || o == Olay.RakipKaydi) { yer = _nesneler.EngelYeri((int)deger); _nesneler.EngelVur((int)deger, kamera.transform.right * (UnityEngine.Random.value < 0.5f ? -1f : 1f) + kamera.transform.forward * 0.4f); }
            else if (o == Olay.Kutu) yer = _nesneler.KutuYeri((int)deger);
            else if (o == Olay.YagmurAltin) { yer = _nesneler.YagmurYeri((int)deger); _hud.AltinUcur(yer); }
            else if (o == Olay.RakipVuruldu) yer = _araba[(int)deger].transform.position;
            else if (o == Olay.GucGeldi && _govde != null) yer = _govde.transform.position + Vector3.up * 0.05f;
            else if (o == Olay.TopAtildi && _govde != null) { var ar = _araba[(int)deger].transform; _guc.TopAt(_govde.transform.position + Vector3.up * 0.13f, () => ar.position); }
            else if (o == Olay.HalkaKapi)
            {
                yer = _nesneler.HalkaYeri((int)deger);
                _nesneler.HalkaPatlat((int)deger);
                _govde?.Varil();
            }
            else if (o == Olay.Gecti) { var t = _oyun.Herkes[(int)deger]; var q = _pist.Yer(t.S, t.D); yer = new Vector3(q.x, 0.05f, q.y); }
            _efekt.Ver(o, yer, deger);
            switch (o)
            {
                case Olay.Tik:
                    k.Mesaj(((int)deger).ToString(), 0.95f, Color.white, 1.5f);
                    int s = (int)deger;
                    if (s >= 1 && s <= 3) _efekt.Anons(s == 3 ? "uc" : s == 2 ? "iki" : "bir", true);
                    break;
                case Olay.Basla:
                    k.Mesaj("BAŞLA!", 0.9f, Ayarlar.Altin);
                    _efekt.Ses.Muzik(varliklar.muzikYaris, Ayarlar.MuzikSes);
                    _efekt.Anons("basla", true); Dalga(1f);
                    break;
                case Olay.HizSeridi: Dalga(0.8f); break;
                case Olay.Kutu: _govde?.SurucuTepki("Jump", 0.6f); break;
                case Olay.GucGeldi:
                    var gt = (GucTuru)(int)deger;
                    k.Mesaj(gt == GucTuru.Miknatis ? "MIKNATIS!" : gt == GucTuru.Kalkan ? "KALKAN!" : gt == GucTuru.Turbo ? "TURBO!" : gt == GucTuru.Top ? "TOP ATILDI!" : "ALTIN YAĞMURU!", 0.95f, gt == GucTuru.Miknatis ? Ayarlar.Renk(0xFF7A80) : gt == GucTuru.Kalkan ? Ayarlar.Nitro : Ayarlar.Altin, 0.6f);
                    _govde?.VurguEzil(0.2f); _govde?.SurucuTepki("Dance", 0.9f); Dalga(0.8f); if (gt == GucTuru.Yagmur) _fisek.At(2);
                    break;
                case Olay.RakipVuruldu: k.Mesaj("TAM İSABET!", 0.9f, Ayarlar.Altin, 0.6f); _govde?.SurucuTepki("Dance", 0.9f); break;
                case Olay.KalkanKorudu: k.Mesaj("KALKAN KORUDU!", 0.8f, Ayarlar.Nitro, 0.55f); _govde?.SurucuTepki("Yes", 0.7f); break;
                case Olay.Altin:
                    _govde?.SurucuTepki("Yes", 0.48f);
                    if (_oyun.Altin % 3 == 0 || _oyun.Altin == 1) _govde?.TepkiGoster("altin", 0.72f);
                    break;
                case Olay.Roket:
                    k.Mesaj("ROKET KALKIŞ!", 1f, Ayarlar.Nitro, 0.7f);
                    _govde?.VurguEzil(0.24f);
                    _govde?.SurucuTepki("Dance", 0.9f);
                    _govde?.TepkiGoster("nitro", 0.95f);
                    _efekt.Anons("roket", true);
                    break;
                case Olay.Nitro:
                    Dalga(0.8f); _govde?.VurguEzil(0.14f);
                    _govde?.SurucuTepki("Dance", 0.85f);
                    _govde?.TepkiGoster("nitro", 0.85f);
                    break;
                case Olay.SuperKivilcim:
                    k.Mesaj("SÜPER DRİFT!", 0.75f, Ayarlar.Renk(0xC65BFF), 0.55f);
                    _govde?.VurguEzil(0.18f);
                    _govde?.SurucuTepki("Jump", 0.65f);
                    _govde?.TepkiGoster("nitro", 0.80f);
                    _efekt.Anons("super_drift", false, 5.2f);
                    break;
                case Olay.KivilcimNitro:
                    k.Mesaj(deger > 1.5f ? "SÜPER TURBO!" : "KIVILCIM!", 0.7f, deger > 1.5f ? Ayarlar.Renk(0xC65BFF) : Ayarlar.Kivilcim, 0.55f);
                    _govde?.VurguEzil(deger > 1.5f ? 0.22f : 0.14f);
                    _govde?.SurucuTepki("Jump", 0.6f);
                    _govde?.TepkiGoster("nitro", 0.78f);
                    break;
                case Olay.HalkaKapi:
                    k.Mesaj("HAVA HALKASI!", 0.8f, Ayarlar.Altin, 0.58f);
                    _govde?.VurguEzil(0.26f);
                    _govde?.SurucuTepki("Jump", 0.75f);
                    _govde?.TepkiGoster("altin", 0.88f);
                    break;
                case Olay.KuleSarj:
                    k.Mesaj("+NİTRO ŞARJ!", 0.75f, Ayarlar.Nitro, 0.55f);
                    _govde?.VurguEzil(0.20f);
                    _govde?.SurucuTepki("Jump", 0.7f);
                    _govde?.TepkiGoster("nitro", 0.85f);
                    break;
                case Olay.Engel:
                    _govde.SurucuTepki("HitRecieve", 1.2f);
                    _govde.TepkiGoster("hata", 1.0f);
                    _govde.Sars(0.5f);
                    _govde.VurguEzil(-0.26f);
                    break;
                case Olay.Gecti:
                    k.Mesaj(_oyun.Herkes[(int)deger].Ad.ToUpper(Hud.Tr) + " GEÇİLDİ", 0.9f, Color.white, 0.55f);
                    _govde?.SurucuTepki("Jump", 0.75f);
                    _govde?.TepkiGoster(_oyun.Sira == 1 ? "lider" : "altin", 1.0f);
                    _efekt.Anons(_oyun.Sira == 1 ? "lider" : "gecis", false, 5.2f);
                    break;
                case Olay.Tur:
                    k.Mesaj("TUR " + (int)deger, 1f, Color.white); Dalga(1f);
                    _efekt.Parca.KonfetiSac(new Vector3(_pist.Orta[0].x, 0.36f, _pist.Orta[0].y), 24);
                    break;
                case Olay.SonTur:
                    k.Mesaj("SON TUR", 1.2f, Ayarlar.Altin); Dalga(1f); _fisek.At(3);
                    _efekt.Parca.KonfetiSac(new Vector3(_pist.Orta[0].x, 0.38f, _pist.Orta[0].y), 32);
                    _efekt.Ses.Muzik(varliklar.muzikYaris, Ayarlar.MuzikSes, 1.08f);
                    _efekt.Anons("son_tur", true);
                    break;
                case Olay.Bitis:
                    k.Mesaj(deger < 1.5f ? "KAZANDIN!" : "BİTTİ!", 1.5f, Ayarlar.Altin);
                    YarisKaydet(); Dalga(1f); _fisek.At(deger < 1.5f || _sonRekor ? 12 : deger < 3.5f ? 6 : 3);
                    _efekt.Anons(_sonRekor ? "rekor" : deger < 1.5f ? "sampiyon" : "bitis", true);
                    break;
            }
        }

        bool _tekDizilis;      // yalnız denemede: iki sürümü aynı dizilişle karşılaştırmak için
        int _sonPara; bool _sonRekor;

        void YarisKaydet()
        {
            int tur = _oyun.TurSayisi;
            var eski = _kayit.Hayaletler(_pist.Id, tur);
            _sonRekor = _oyun.Tamamladi && (eski.Count == 0 || _oyun.Oyuncu.BitisSuresi < eski[0].sure);
            _sonPara = _oyun.ToplananAltin * Ayarlar.AltinPara + Ayarlar.SiraOdul[Mathf.Clamp(_oyun.Sira - 1, 0, 4)];
            _kisi.para += _sonPara; _kisi.yaris++;
            if (_oyun.Tamamladi)
            {
                _oyun.Kayit.ad = _kisi.ad; _oyun.Kayit.takili = _kisi.takili.Kopya();
                _kayit.KosuEkle(_oyun.Kayit);
            }
            _kayit.KisileriYaz();
        }

        void SonucGoster()
        {
            var l = new List<(string, float, bool, bool)> { (_kisi.ad, _oyun.Oyuncu.BitisSuresi, true, false) };
            for (int i = 0; i < _oyun.Herkes.Length; i++)
            {
                bool h = i >= _oyun.Rakipler.Length;
                l.Add((_oyun.Herkes[i].Ad, h ? _oyun.Hayaletler[i - _oyun.Rakipler.Length].Kayit.sure : _oyun.TahminiBitis(_oyun.Herkes[i]), false, h));
            }
            l.Sort((a, b) => a.Item2.CompareTo(b.Item2));
            float iyi = 0f;
            foreach (float t in _oyun.TurSureleri) if (iyi == 0f || t < iyi) iyi = t;
            Ac(Ekran.Sonuc);
            _hud.Kumanda.OyunGoster(false);
            _efekt.Ses.Motor(false, 0f, false, 0f);
            _efekt.Ses.Muzik(varliklar.muzikMenu, Ayarlar.MuzikSes);
            _ekranlar.Sonuc(1 + l.FindIndex(x => x.Item3), l, _oyun.Oyuncu.BitisSuresi, iyi, _oyun.ToplananAltin, _sonPara, _sonRekor, () => Gec(() => OdulGoster(YarisBaslat)), SonucTakili(l));
        }

        /// <summary>Sonuç sırasındaki herkesin arabası ve sürücüsü.</summary>
        Takili[] SonucTakili(List<(string ad, float sn, bool ben, bool hayalet)> l)
        {
            var t = new Takili[l.Count]; var kul = new bool[_oyun.Herkes.Length];
            for (int i = 0; i < t.Length; i++)
            {
                if (l[i].ben) { t[i] = _kisi.takili; continue; }
                for (int j = 0; j < kul.Length; j++)
                {
                    bool h = j >= _oyun.Rakipler.Length; if (kul[j] || h != l[i].hayalet || _oyun.Herkes[j].Ad != l[i].ad) continue;
                    kul[j] = true; t[i] = h ? _oyun.Hayaletler[j - _oyun.Rakipler.Length].Kayit.takili : j == 0 ? TurboTakili : FistikTakili; break;
                }
            }
            return t;
        }

        // ================================================================ her kare
        bool _kor;

        /// <summary>Oyun işaretsizlikten durunca yeri bilinmeyen pist gizlenir, görüntü açık kalır: oyuncu robotu elle bir işarete götürür.</summary>
        void KorUyari(Kumanda k)
        {
            bool kor = _ekran == Ekran.Yaris ? _oyun != null && _oyun.Kor : _ekran == Ekran.Kesif ? _kesif != null && _kesif.Kor : _ekran == Ekran.Serbest ? _serbest != null && _serbest.Kor : _ekran == Ekran.Yakala && _yakala != null && _yakala.Kor;
            k?.PerdeAcik(kor);
            if (kor == _kor) return;
            _kor = kor;
            if (_pistAgi != null) _pistAgi.gameObject.SetActive(!kor && _serbest == null);
            if (_nesneler != null) _nesneler.gameObject.SetActive(!kor && _yakala == null && _serbest == null);      // safaride altın ve engel, serbest sürüşte pist yok
            Titresim.Cal(kor ? Titresim.Durdu : Titresim.Bulundu);
        }

        bool OyunEkrani => _ekran == Ekran.Kesif || _ekran == Ekran.Yaris || _ekran == Ekran.Yakala || _ekran == Ekran.Ayar || _ekran == Ekran.Serbest;

        void Update()
        {
            if (_kaynak == null) return;
            float dt = Mathf.Min(Time.deltaTime, 0.05f);
            var kumanda = _hud != null ? _hud.Kumanda : _kesifGorsel != null ? _kesifGorsel.Kumanda : _ayarEkran != null ? _ayarEkran.Kumanda : _serbestEkran != null ? _serbestEkran.Kumanda : YakalaKumandasi;
            OyunAyarGuncelle(kumanda); BaglantiGuncelle(dt);
            _girdi = !OyunEkrani || _oyunAyar || _karartma.Suruyor ? default : _deneme != null ? _deneme() : kumanda != null ? kumanda.Oku() : default;
            if (_ekran == Ekran.Yakala && _yakala != null && !_yakala.Isinma)
            {
                YakalaKumandasi?.SafariElle(_yakala.Kor || _yakala.Yanas != null);      // çizgiye girerken robotu oyuncu GAZ ile yürütür
                if (!_yakala.Kor && _yakala.Yanas == null && !_oyunAyar && !_karartma.Suruyor) { _girdi.Gaz = true; _girdi.Cubuk = 0f; }      // safaride robot kendisi gider (kullanıcı, 26 Ara gece). AYARLAR, bağlantı ve işaret kaybı onu durdurur
            }
            if (_robot != null) _robot.GazBasili = _girdi.Gaz && Application.isFocused;
            if (_girdi.KornaBasti && OyunEkrani && !_karartma.Suruyor)
            {
                _efekt.KornaCal();
                _govde?.SurucuTepki("Jump", 0.55f);
                _govde?.TepkiGoster("korna", 0.72f);
            }
            if (_oyunAyar) { _kaynak.Guncelle(dt); _kaynak.Durdur(); return; }      // ayarlar açık: oyun ve süre durur, robot kıpırdamaz
            KorUyari(kumanda);

            if (_ekran == Ekran.Kesif) KesifGuncelle(dt);
            else if (_oyun != null && (_ekran == Ekran.Yaris || _ekran == Ekran.Sonuc))
            {
                _oyun.Guncelle(dt, _girdi);
                if (_ekran == Ekran.Yaris && _oyun.Durum == YarisDurumu.Bitti && (_bitisYas += dt) > 1.8f) SonucGoster();
            }
            else if (_ekran == Ekran.Yakala) YakalaGuncelle(dt);
            else if (_ekran == Ekran.Serbest && _serbest != null) SerbestGuncelle(dt);
            else if (_ekran == Ekran.Ayar) AyarGuncelle(dt);
            else { _kaynak.Guncelle(dt); _kaynak.Durdur(); }

            KoseBak(dt);
            WifiGuncelle(dt);
            Bekle(dt);
        }

        /// <summary>Kimse dokunmazsa ana ekrana, oradan gösteriye.</summary>
        void Bekle(float dt)
        {
            var p = Pointer.current; var k = Keyboard.current;
            var g = Gamepad.current;
            bool kol = g != null && (g.buttonSouth.isPressed || g.buttonEast.isPressed || g.startButton.isPressed || g.rightTrigger.ReadValue() > 0.3f || g.dpad.ReadValue().sqrMagnitude > 0.25f || g.leftStick.ReadValue().sqrMagnitude > 0.25f);
            if ((p != null && p.press.isPressed) || (k != null && k.anyKey.isPressed) || kol) _bos = 0f;
            if (_deneme != null || OyunEkrani || _karartma.Suruyor) return;
            _bos += dt;
            if ((_ekran == Ekran.Sonuc || _ekran == Ekran.Odul) && _bos > Ayarlar.SonucBekle) Gec(AnaGoster);
            else if ((_ekran == Ekran.Ad || _ekran == Ekran.Garaj) && _bos > 60f) Gec(AnaGoster);
            else if (_ekran == Ekran.Ana && _pist != null && _bos > Ayarlar.AnaBekle) Gec(GosteriBaslat);
        }

        void LateUpdate()
        {
            if (_kaynak == null) return;
            float dt = Mathf.Min(Time.deltaTime, 0.05f);
            if (_kaynak.PozNo != _pozNo && _kaynak.KonumVar) PozGeldi();
            if (_ekran == Ekran.Gosteri) { GosteriCiz(dt); return; }
            Bak(dt);
            TurKaydet(dt);
            if (_kalk < 90f)
            {
                _kalk += dt;
                float yol = _kalk / 0.8f * (_pist.Boy + 1f);
                _pistAgi.Kalk(yol); _nesneler.Acilis = (_kalk - 0.3f) / 1.1f * (_pist.Boy + 4f);
                if (_kalk > 2.5f) { _kalk = 99f; _nesneler.Acilis = 999f; }
            }
            if (_gorunur != null) _gorunur.Guncelle(derinlik, kamera, dt);
            if (_nesneler != null) _nesneler.Guncelle(kamera.transform.position, dt, _efekt);
            if (_isaretSahnesi != null && _ekran != Ekran.Gosteri)
            {
                Vector3 arabaPos = _govde != null ? _govde.transform.position : kamera.transform.position;
                int turNo = _oyun != null ? _oyun.Tur : 0;
                System.Action<int, Vector3> kuleCb = _ekran == Ekran.Yaris && _oyun != null && _oyun.Durum == YarisDurumu.Yaris
                    ? (System.Action<int, Vector3>)((id, _) => _oyun.KuleSarjVer(id))
                    : null;
                _isaretSahnesi.Guncelle(_kaynak.Isaretler, kamera.transform.position, arabaPos, _pistAgi != null ? _pist : null, turNo, _oyun != null && _oyun.Sira == 1, _efekt, kuleCb, dt);
            }
            if (_govde != null)
            {
                OtoPilot oto = _kor || Giren != null ? null : _oyun != null ? _oyun.Oto : YakalaOto; var yan = _oyun != null ? _oyun.Yan : _yakala?.Yan;
                _govde.Konumlandir(_goz, oto != null ? _pist : null, oto != null ? oto.S + Ayarlar.ArabaIleri : 0f, yan?.D ?? 0f, yan?.YanHiz ?? 0f, _oyun != null ? _oyun.OyuncuHizi : _kaynak.Hiz, oto != null && oto.UcDonusu ? oto.UcOran : -1f, dt);
            }

            if (_kesifGorsel != null)
            {
                _kesifGorsel.Guncelle(_girdi, _govde.transform, dt);
                _kesifGorsel.Kumanda.BakisGoster(_bakis.EkYaw);
                float hiz = _girdi.Gaz && _kesif.Durum == KesifDurumu.Surus ? Mathf.Clamp01(_kaynak.Hiz / Ayarlar.KesifHiz) : 0f;
                _govde.Guncelle(_girdi.Cubuk, _kesif.Durum == KesifDurumu.Surus && _girdi.Gaz ? _girdi.Cubuk * Ayarlar.GovdeCubukBurun : 0f, _kaynak.Hiz, false, 0f, dt);
                _efekt.Ses.Motor(_kesif.Durum == KesifDurumu.Surus && !_oyunAyar, hiz * 0.6f, false, 0f);
            }
            if (_oyun != null && _hud != null)
            {
                _govde.Guncelle(_oyun.Cubuk, 0f, _oyun.OyuncuHizi, _oyun.NitroAcik, _oyun.Takla, dt, _oyun.Kivilcim, _oyun.Ruzgar, 1f, _oyun.SeritIsik);
                ArabalariCiz(dt);
                _guc.Guncelle(_oyun, _govde.transform, kamera, dt);
                Izler(dt);
                if (_ekran == Ekran.Yaris && UnityEngine.Random.value < dt * 3.0f)
                {
                    var sp = kamera.transform.position + kamera.transform.forward * UnityEngine.Random.Range(0.9f, 2.4f) + kamera.transform.right * UnityEngine.Random.Range(-1.4f, 1.4f);
                    sp.y = UnityEngine.Random.Range(0.20f, 0.72f);
                    _efekt.Parca.Sac(Parcaciklar.Daire, 1, sp, Vector3.up * 0.08f, 0.05f, UnityEngine.Random.value < 0.5f ? Ayarlar.Altin : Ayarlar.Nitro, 0.018f, 1.2f, 0f);
                }
                _hud.Guncelle(_oyun, _girdi, dt);
                _hud.Kumanda.BakisGoster(_bakis.EkYaw);
                if (_ekran == Ekran.Yaris) _efekt.Ses.Motor(_oyun.Durum >= YarisDurumu.Yaris && !_oyunAyar, Mathf.Clamp01(_oyun.OyuncuHizi / Ayarlar.HizNormal), _oyun.NitroAcik, _oyun.Kivilcim > 0.05f ? 1f : 0f);
            }
            if (_ekran == Ekran.Yakala) YakalaCiz(dt);
            if (_ekran == Ekran.Serbest) SerbestCiz(dt);
            GirisCiz(dt);
            if (!_oyunAyar) _fisek.Guncelle(dt);
            DalgaCiz(dt);
            if (_oyun != null) KenarHissi(_oyun.Durum == YarisDurumu.Yaris && _oyun.Duraklama == null && _oyun.Takla <= 0f, _oyun.Yan, _oyun.Cubuk, _oyun.OyuncuHizi, dt);
            else if (_yakala != null && !_yakala.Isinma) KenarHissi(_yakala.Basladi && !_yakala.Bitti && _yakala.Duraklama == null, _yakala.Yan, _girdi.Gaz ? _girdi.Cubuk : 0f, _kaynak.Hiz, dt);
        }

        /// <summary>Yeni konum. Çok atladıysa ekran kısa kararır, göz yeni yerde başlar, görüntü savrulmaz.</summary>
        void PozGeldi()
        {
            _pozNo = _kaynak.PozNo;
            if (_sicra) return;
            void Koy() { _goz.Sifirla(); _goz.Poz(_kaynak.Konum, _kaynak.YawDerece); _sicra = false; }
            if (_pozVar && Vector2.Distance(_goz.Konum, _kaynak.Konum) > Ayarlar.Sicrama)
            {
                if (_karartma.Suruyor) Koy(); else { _sicra = true; _karartma.Gec(Koy, 0.1f); }
                return;
            }
            _pozVar = true;
            _goz.Poz(_kaynak.Konum, _kaynak.YawDerece);
        }

        bool _pozVar;

        /// <summary>Kamerayı yalnız göz ve oyuncunun 360° bakışı oynatır. Hiçbir oyun olayı kamerayı sallamaz.</summary>
        void Bak(float dt)
        {
            var giren = Giren; OtoPilot oto = giren != null ? null : _oyun != null ? _oyun.Oto : YakalaOto;
            _goz.Guncelle(dt, oto != null ? _pist : null, oto?.S ?? 0f, oto?.Yan ?? 0f, 0f, _kesif != null && _kesif.YonVar ? _kesif.Yon : _serbest != null && _serbest.YonVar ? _serbest.Yon : giren != null && giren.YonVar ? giren.Yon : (float?)null);
            bool nitro = _oyun != null ? _oyun.NitroAcik : _serbest != null ? _serbest.NitroAcik : _yakala != null && _yakala.NitroAcik;
            Titresim.Surdur(nitro && !_oyunAyar && OyunEkrani && _girdi.Gaz);
            float oyuncuHizi = _oyunAyar ? 0f : _oyun != null ? _oyun.OyuncuHizi : OyunEkrani ? _kaynak.Hiz : 0f;
            _gorus = Mathf.SmoothDamp(_gorus, nitro ? Mathf.Lerp(Ayarlar.KameraGorus, Ayarlar.NitroGorus, _oyun != null && _oyun.Guc < 2 ? 0.6f : 1f) : Ayarlar.KameraGorus, ref _gorusHiz, Ayarlar.GorusSure, float.MaxValue, dt);
            float dikeyFov = Camera.HorizontalToVerticalFieldOfView(_gorus, kamera.aspect);
            kamera.fieldOfView = dikeyFov;

            bool serbestAv = _ekran == Ekran.Yakala && _yakala != null && !_yakala.Isinma;
            if (OyunEkrani && _ekran != Ekran.Ayar) _bakis.Guncelle(dt, _girdi.BakisDelta, _girdi.Gaz, serbestAv, serbestAv && _avEkranda);
            float toplamYaw = _goz.Yaw + _bakis.EkYaw;
            float toplamEgim = _bakis.ToplamEgim(dikeyFov);

            if (_robot != null) _robot.GoruntuyuKaydir(toplamYaw, toplamEgim);
            else kamera.transform.SetPositionAndRotation(new Vector3(_goz.Konum.x, CanliOnKamera.KameraYukseklik, _goz.Konum.y), Quaternion.Euler(toplamEgim, toplamYaw, 0f));

            if (_oyun != null ? _oyun.Durum == YarisDurumu.Yaris : _robot != null && _kaynak.Hiz > 0.1f) _akisOlcer.Ekle(_goz.Konum, _goz.Yaw, Time.unscaledDeltaTime);
            else _akisOlcer.Ekle(_goz.Konum, _goz.Yaw, 0f);      // ara verilince ölçüm baştan başlar

            if (_cekim != null) CekimBak();

            // yolda oyuncuya doğru akan ışık: yol burada biriktirilir, hız değişince sıçramaz
            float hiz = nitro ? Ayarlar.AkisNitro * (_oyun != null && _oyun.Guc < 2 ? 0.75f : 1.15f) : Ayarlar.AkisHiz * Mathf.Clamp01(oyuncuHizi / Ayarlar.HizNormal);
            _akis = Mathf.Repeat(_akis + hiz * dt, Mathf.PI * 2f / 11f * 100f);
            _akisParlak = Mathf.MoveTowards(_akisParlak, nitro ? Ayarlar.AkisNitroParlak : Ayarlar.AkisParlak, dt * 0.4f);
            Shader.SetGlobalVector(AkisAdi, new Vector4(_akis, _akisParlak, oto != null ? oto.Yonu : 1f));
        }

        /// <summary>1: bütün görünür, 0: kameraya dayandı. Düz pistte karşıdan gelen araba da ekranı kaplamadan söner.</summary>
        float RakipYakin(int i)
        {
            if (_kor) return 0f;      // yeri bilinmeyen pist gizliyken üstündeki arabalar da gizli
            var p = _araba[i].transform.position; float u = Vector2.Distance(new Vector2(p.x, p.z), _goz.Konum);
            float onde = Mathf.InverseLerp(Ayarlar.RakipSolmaYakin, Ayarlar.RakipSolmaUzak, _oyun.Herkes[i].S - (_oyun.Oyuncu.S - Ayarlar.ArabaIleri));
            onde = Mathf.Max(onde, Mathf.InverseLerp(25f, 55f, Mathf.Abs(Mathf.DeltaAngle(0f, _bakis.EkYaw))));      // etrafına bakan oyuncu yanından geçip geride kalanları da görür
            return Mathf.Min(onde, Mathf.InverseLerp(0.30f, 0.42f, u));
        }

        void ArabalariCiz(float dt)
        {
            for (int i = 0; i < _araba.Length; i++)
            {
                var r = _oyun.Herkes[i]; var h = r as Hayalet;
                float s = r.S;
                _araba[i].Guncelle(_pist.Yer(s, r.D), _pist.YawS(s), 0f, h != null ? h.Hiz : ((Rakip)r).Hiz, h != null && (h.Bit & 1) != 0, h != null ? 0f : ((Rakip)r).Takla, dt);
                var t = _araba[i].transform;
                if (h != null && (h.Bit & 2) != 0) t.rotation *= Quaternion.Euler(0f, Mathf.Repeat(_oyun.Saat * 200f, 360f), 0f);
                float boy = PistNesneleri.Uzak(t.position, kamera.transform.position) * (_gorunur != null ? _gorunur.Deger(s) : 1f);
                t.localScale = Vector3.one * Mathf.Max(0.001f, boy);
                // oyuncunun hizasından geride kalan araba kaybolur, ekranı kapatmaz
                float yakin = RakipYakin(i);
                var gf = _govde.transform.position - t.position; gf.y = 0f;
                _araba[i].Icinden(_oyun.Durum == YarisDurumu.Yaris ? Mathf.InverseLerp(0.36f, 0.22f, gf.magnitude) : 0f, dt);
                _araba[i].Saydam(1f - yakin);
                _araba[i].Surucu.Oynat(h == null && ((Rakip)r).Takla > 0f ? "HitRecieve" : s > _oyun.Oyuncu.S ? "Dance" : "Idle");
                if (h != null && boy > 0.5f && yakin > 0.6f && h.Hiz > 0.05f && h.Kayit.takili.iz != "duman" && UnityEngine.Random.value < dt * 14f) _efekt.Iz(t.position - t.forward * 0.1f + Vector3.up * 0.02f, -t.forward, h.Kayit.takili.iz, false, 0.8f);
            }
            _hud.EtiketleriCiz(_oyun, _araba, i =>
            {
                var r = _oyun.Herkes[i];
                float boy = PistNesneleri.Uzak(_araba[i].transform.position, kamera.transform.position) * (_gorunur != null ? _gorunur.Deger(r.S) : 1f);
                float yakin = RakipYakin(i);
                return boy > 0.5f && yakin > 0.6f && _oyun.Durum == YarisDurumu.Yaris;
            });
        }

        static readonly int DalgaAdi = Shader.PropertyToID("_HizliIsikDalga");
        Vector3 _dalgaYer; float _dalgaYas = 99f, _dalgaGuc;
        /// <summary>Arabadan piste halka halka yayılan ışık: kenar taşları sırayla zıplar.</summary>
        void Dalga(float guc) { if (_govde == null) return; _dalgaYer = _govde.transform.position; _dalgaYas = 0f; _dalgaGuc = guc; }
        void DalgaCiz(float dt)
        {
            _dalgaYas += dt; float g = _dalgaGuc * Mathf.Clamp01(1.9f - _dalgaYas);
            Shader.SetGlobalVector(DalgaAdi, new Vector4(_dalgaYer.x, _dalgaYer.z, 0.15f + _dalgaYas * 2.6f, g));
        }

        float _kenarAra;
        /// <summary>Şeridin sonuna dayanmışken çubuk hâlâ o yanaysa kaldırım taşı hissi: dış tekerden kıvılcım, elde kısa titreşim. "Basıyorum, dönmüyor" sanılmaz.</summary>
        void KenarHissi(bool surus, SeritTutus yan, float cubuk, float hiz, float dt)
        {
            _kenarAra -= dt;
            if (!surus || _oyunAyar || _govde == null || hiz < 0.1f || Mathf.Abs(cubuk) < 0.4f || yan.D * Mathf.Sign(cubuk) < Ayarlar.SeritEnCok - 0.015f || _kenarAra > 0f) return;
            _kenarAra = 0.11f;
            var t = _govde.transform; float y = Mathf.Sign(cubuk);
            _efekt.Parca.Sac(Parcaciklar.YildizBicim, 2, t.position + t.right * (y * 0.075f) - t.forward * 0.05f + Vector3.up * 0.02f, Vector3.up * 0.28f - t.forward * 0.25f, 0.2f, Ayarlar.Kivilcim, 0.018f, 0.3f, 1.6f);
            Titresim.Cal(Titresim.Kenar);
        }

        void Izler(float dt)
        {
            _tozAra -= dt;
            if (_tozAra > 0f || _oyun.OyuncuHizi < 0.08f || _oyunAyar || _ekran != Ekran.Yaris) return;
            _tozAra = _oyun.NitroAcik || _oyun.AltinHizi >= 1f ? 0.022f : 0.045f;
            var t = _govde.transform;
            foreach (int yan in new[] { -1, 1 })
            {
                var teker = t.position - t.forward * 0.09f + t.right * (yan * 0.06f);
                teker.y = 0.015f;
                _efekt.Iz(teker, t.right * yan, _kisi.takili.iz, _oyun.NitroAcik, 1f + 0.6f * Mathf.Clamp01(Mathf.Abs(_oyun.Yan.YanHiz) / 0.25f));
                if (_oyun.SeritIsik > 0f) _efekt.Parca.Sac(Parcaciklar.Daire, 1, t.position + t.right * (yan * 0.085f) + Vector3.up * UnityEngine.Random.Range(0.03f, 0.13f) + t.forward * UnityEngine.Random.Range(-0.05f, 0.10f), -t.forward * 0.55f, 0.05f, UnityEngine.Random.value < 0.3f ? Color.white : Ayarlar.SeritMavi, 0.017f, 0.38f, 0f);
                if (_oyun.Kivilcim > 0.05f) _efekt.Parca.Sac(Parcaciklar.YildizBicim, 1, teker, Vector3.up * 0.35f - t.forward * 0.2f, 0.25f, _oyun.Kivilcim >= 1f ? Ayarlar.Renk(0xC65BFF) : Ayarlar.Kivilcim, 0.02f, 0.35f, 1.6f);
            }
        }

        void OnApplicationPause(bool durdu) { if (!durdu) return; _kaynak?.Durdur(); if (OyunEkrani && _deneme == null) _oyunAyarIste = true; }      // arama gelirse oyun durur, dönünce DEVAM ET der
        void OnApplicationFocus(bool odak) { if (!odak) _kaynak?.Durdur(); }
    }
}
