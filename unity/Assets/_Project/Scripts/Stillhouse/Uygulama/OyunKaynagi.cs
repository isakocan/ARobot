using System;
using ARaki.AR;
using ARaki.Net;
using ARaki.Robot;
using ARaki.Video;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace ARaki.Stillhouse
{
    /// <summary>
    /// Oyunun gördüğü robot: ön kamera görüntüsü, konum, hız ve sürüş komutu. Arkasında gerçek robot
    /// (Wi-Fi, H.264, motor) ya da robotsuz oyun için kayıt (oda_15fps, joystick'le raylı akar) durur.
    /// Oyun kodu ikisinin farkını bilmez.
    /// </summary>
    public interface IOyunKaynagi
    {
        bool Robotlu { get; }
        /// <summary>Görüntü geliyor ve konum biliniyor.</summary>
        bool Hazir { get; }
        /// <summary>Son kullanıcı için kısa durum ("Robot bağlı", "Robot aranıyor").</summary>
        string Durum { get; }
        Vector2 Konum { get; }
        /// <summary>Robotun baktığı yön (derece, Unity yaw: 0 = +Z).</summary>
        float Yaw { get; }
        /// <summary>Gerçekleşen ileri hız (m/sn, geri giderken eksi).</summary>
        float Hiz { get; }
        /// <summary>Sinyal gücü 0..1 (robotta Wi-Fi'dan, kayıtta hep tam).</summary>
        float Sinyal { get; }
        /// <summary>ileri, donus -1..1. maksHiz vitesin en yüksek hızı (m/sn).</summary>
        void Sur(float ileri, float donus, float maksHiz);
        void Guncelle(float dt);
        void Durdur();
    }

    /// <summary>Robotsuz oyun: kayıt joystick'le ileri/geri akar (robot kaydın yolundan çıkmaz).</summary>
    public sealed class KayitKaynagi : IOyunKaynagi
    {
        readonly KayitOynatici _o;
        float _hiz;
        Vector2 _onceki;
        bool _ilk = true;
        float _istenen;

        public KayitKaynagi(KayitOynatici o)
        {
            _o = o;
            _o.Klavye = false;
            _o.DisHiz = 0f;
            _o.Oynuyor = true;
        }

        public bool Robotlu => false;
        public bool Hazir => _o != null && _o.Hazir;
        public string Durum => Hazir ? "Robotsuz oyun (kayıt)" : (_o != null ? _o.Hata : "Kayıt yok");
        public Vector2 Konum => new Vector2(_o.MevcutPoz.X, _o.MevcutPoz.Z);
        public float Yaw => _o.MevcutPoz.Yaw;
        public float Hiz => _hiz;
        public float Sinyal => 1f;

        public void Sur(float ileri, float donus, float maksHiz)
        {
            // Kayıttaki robot ~0,30 m/sn gidiyor: normal viteste tam itiş kaydı kendi hızında akıtır
            _istenen = ileri * Mathf.Max(maksHiz, 0f) / 0.30f;
        }

        public void Guncelle(float dt)
        {
            if (!Hazir) return;
            float k = 1f - Mathf.Exp(-6f * dt);
            _o.DisHiz = Mathf.Lerp(_o.DisHiz ?? 0f, _istenen, k);
            if (Mathf.Abs(_o.DisHiz.Value) < 0.02f && Mathf.Abs(_istenen) < 0.01f) _o.DisHiz = 0f;
            var p = Konum;
            if (_ilk) { _onceki = p; _ilk = false; }
            float anlik = dt > 0f ? Vector2.Distance(p, _onceki) / dt : 0f;
            if ((p - _onceki).sqrMagnitude > 0.25f) anlik = 0f; // kayıt başa sardı
            _onceki = p;
            _hiz = Mathf.Lerp(_hiz, anlik * Mathf.Sign(_o.DisHiz.Value == 0f ? 1f : _o.DisHiz.Value), 1f - Mathf.Exp(-5f * dt));
            if (_o.DisHiz.Value == 0f) _hiz = Mathf.Lerp(_hiz, 0f, k);
        }

        public void Durdur() { _istenen = 0f; if (_o != null) _o.DisHiz = 0f; }
    }

    /// <summary>
    /// Gerçek robot hattının birebir 3B Simülasyon Ev kaynağı:
    /// Fiziksel robotun 3B evdeki gerçek hareketini sürer, duvarlardaki ArUco kâğıtlarını görüp
    /// gerçek ArucoKonumlayici + GorselOdometri + MidasDerinlik + DerinlikGorunurlukSistemi'ni besler!
    /// Gerçekte nasıl çalışacaksa (kule kilitleme, örtme, ön engel freni) birebir burada görünür.
    /// </summary>
    public sealed class SimulasyonKaynagi : IOyunKaynagi
    {
        readonly SimulasyonEv _ev;
        readonly Camera _kam;
        readonly DerinlikGorunurlukSistemi _derinlik;
        readonly ArucoKonumlayici _aruco;
        readonly GorselOdometri _vo = new GorselOdometri();
        readonly System.Random _rng = new System.Random(1978);

        Vector2 _gercekKonum = new Vector2(0f, 0.65f);
        float _gercekYaw;
        float _hiz;
        float _donusHiz;
        float _istenenIleri, _istenenDonus, _maksHiz = 0.55f;
        float _sonArucoZaman = -1f, _sonVoZaman = -1f;
        int _arucoKare = 1;

        public float BakisYaw;
        public float BakisPitch;
        public float Sarsinti01;

        public SimulasyonKaynagi(SimulasyonEv ev, Camera kam, DerinlikGorunurlukSistemi derinlik, ArucoKonumlayici aruco)
        {
            _ev = ev;
            _kam = kam;
            _derinlik = derinlik;
            _aruco = aruco;
            if (_ev != null) _ev.VoKaresiGeldi = VoIsle;
            if (_kam != null)
            {
                _kam.rect = new Rect(0f, 0f, 1f, 1f);
                _kam.fieldOfView = 62f;
            }
            // İlk karede Kapı (ID 0) gözlemini hemen işle ki başlangıç pozu kilitlensin
            ArucoAdimi(0.05f);
            KamerayiGuncelle();
        }

        void VoIsle(Unity.Collections.NativeArray<byte> rgba, float bakisYaw)
        {
            if (_aruco == null) return;
            bool durgun = Mathf.Abs(_hiz) < 0.02f && Mathf.Abs(_istenenDonus) < 0.03f;
            float simdi = Time.unscaledTime;
            float dt = _sonVoZaman > 0f ? Mathf.Clamp(simdi - _sonVoZaman, 0.03f, 0.5f) : 0.067f;
            _sonVoZaman = simdi;
            // Robot tamamen durgun/saklanırken görsel odometri kare kayması eklemesin (sabit dursun!)
            if (durgun) return;
            if (_vo.KareIsle(rgba, CanliOnKamera.YatayFov, CanliOnKamera.Egim, CanliOnKamera.KameraYukseklik,
                bakisYaw, durgun, out float dfwd, out float dyaw))
            {
                _aruco.GorselOdometriEkle(dfwd, dyaw, durgun, dt);
            }
        }

        public bool Robotlu => false;
        public bool Hazir => _ev != null;
        public string Durum => _aruco != null && _aruco.KonumKilitli
            ? $"Simülasyon Ev · ArUco ({_aruco.GorenBilinen})"
            : "Simülasyon Ev · Kapı ArUco aranıyor";
        public Vector2 Konum => _gercekKonum;
        public float Yaw => _gercekYaw;
        public float Hiz => _hiz;
        public float Sinyal => 1f;

        public void Sur(float ileri, float donus, float maksHiz)
        {
            _istenenIleri = Mathf.Clamp(ileri, -1f, 1f);
            _istenenDonus = Mathf.Clamp(donus, -1f, 1f);
            _maksHiz = Mathf.Max(0.25f, maksHiz * 1.45f);
        }

        public void Guncelle(float dt)
        {
            if (dt <= 0f) return;
            float ileri = _istenenIleri;
            if (_derinlik != null && _derinlik.CarpismaFreniAktif && ileri > 0f) ileri = 0f;

            float hedefDonus = _istenenDonus * 96f;
            _donusHiz = Mathf.Lerp(_donusHiz, hedefDonus, 1f - Mathf.Exp(-12f * dt));
            if (Mathf.Abs(_donusHiz) < 0.25f && Mathf.Abs(hedefDonus) < 0.01f) _donusHiz = 0f;
            _gercekYaw = Mathf.Repeat(_gercekYaw + _donusHiz * dt + 180f, 360f) - 180f;
            float hedefHiz = ileri * _maksHiz;
            _hiz = Mathf.Lerp(_hiz, hedefHiz, 1f - Mathf.Exp(-9f * dt));
            if (Mathf.Abs(_hiz) < 0.005f && Mathf.Abs(hedefHiz) < 0.005f) _hiz = 0f;

            float yr = _gercekYaw * Mathf.Deg2Rad;
            var ileriV = new Vector2(Mathf.Sin(yr), Mathf.Cos(yr));
            var hedef = _gercekKonum + ileriV * (_hiz * dt);
            _gercekKonum = _ev != null ? _ev.CarpismaCoz(_gercekKonum, hedef) : hedef;

            // Gerçek MiDaS derinlik ve Görsel Odometri kamerasını fiziksel ev pozunda çalıştır
            _ev?.DerinlikVeVoGuncelle(_gercekKonum, _gercekYaw, BakisYaw, BakisPitch);

            // 10 Hz gerçek ArUco gözlem adımı
            if (Time.unscaledTime - _sonArucoZaman >= 0.10f)
                ArucoAdimi(dt);
            else if (_aruco != null)
                _aruco.Guncelle(null, dt);

            KamerayiGuncelle();
        }

        void ArucoAdimi(float dt)
        {
            if (_ev == null || _aruco == null) return;
            _sonArucoZaman = Time.unscaledTime;
            bool duruyor = Mathf.Abs(_hiz) < 0.02f && Mathf.Abs(_istenenDonus) < 0.03f;
            var st = _ev.GozlemUret(_gercekKonum, _gercekYaw, duruyor, _arucoKare++, _rng);
            _aruco.Guncelle(st, dt);
        }

        void KamerayiGuncelle()
        {
            if (_kam == null) return;
            var k = Konum;
            float y = Yaw;
            // Sürüşte kamera tamamen sabit ve pürüzsüz; sarsıntı yalnız darbe/saldırı anında
            float t = Time.unscaledTime * 34f;
            float sYaw = Sarsinti01 > 0.01f ? (Mathf.PerlinNoise(t, 1.3f) - 0.5f) * 3.8f * Sarsinti01 : 0f;
            float sPitch = Sarsinti01 > 0.01f ? (Mathf.PerlinNoise(2.7f, t) - 0.5f) * 2.8f * Sarsinti01 : 0f;
            float sRoll = Sarsinti01 > 0.01f ? (Mathf.PerlinNoise(t, 5.1f) - 0.5f) * 3.2f * Sarsinti01 : 0f;
            _kam.transform.SetPositionAndRotation(
                new Vector3(k.x, CanliOnKamera.KameraYukseklik, k.y),
                Quaternion.Euler(CanliOnKamera.Egim + BakisPitch + sPitch, y + BakisYaw + sYaw, sRoll));
            FarYonu.Gonder(_kam, CanliOnKamera.Egim, BakisYaw, BakisPitch);
        }

        public void Durdur()
        {
            _istenenIleri = 0f;
            _istenenDonus = 0f;
            _hiz = 0f;
            _donusHiz = 0f;
            if (_ev != null && _ev.VoKaresiGeldi == VoIsle) _ev.VoKaresiGeldi = null;
        }
    }

    /// <summary>
    /// Gerçek robot: RealRobotLink (UDP motor, buzzer, LED, canlı 360° ArUco) + RobotVideo (H.264 çift balık gözü)
    /// + CanliOnKamera (640x380, 95° ön pencere, derinlik, arka plan) + ArucoKonumlayici.
    /// Motor komutlarından konum tahmini (dead-reckoning) YAPILMAZ: konum yalnız gerçek ArUco gözlemlerinden gelir.
    /// Çarpışma freni derinlikten gelir: öne engel varsa ileri komut gitmez.
    /// </summary>
    public sealed class RobotKaynagi : IOyunKaynagi
    {
        public const float EnYuksekHiz = 0.45f;   // PWM ~125'te ölçülen

        readonly RealRobotLink _link;
        readonly CanliOnKamera _on;
        readonly DerinlikGorunurlukSistemi _derinlik;
        readonly ArucoKonumlayici _aruco;
        readonly GorselOdometri _vo = new GorselOdometri();
        float _ileri, _donus, _maks;
        float _sonVoZaman = -1f;

        public RobotKaynagi(RealRobotLink link, CanliOnKamera on, DerinlikGorunurlukSistemi derinlik, ArucoKonumlayici aruco)
        {
            _link = link;
            _on = on;
            _derinlik = derinlik;
            _aruco = aruco;
            if (_link != null)
            {
                _link.PwmLimit = 1.0f;
                _link.State.ReverseBeep = false;
                _link.State.EngineSound = false;
                _link.State.AutoEffects = false;
            }
            if (_on != null) { _on.VoKaresiGeldi = VoIsle; _on.IsaretleriYaz = IsaretleriYaz; }
        }

        void IsaretleriYaz(System.Collections.Generic.List<Vector3> liste)
        {
            if (_aruco == null) return;
            foreach (var m in _aruco.Isaretler)
                if (_aruco.IsaretYasi(m.id) < 0.30f) liste.Add(new Vector3(m.x, m.y > 0.03f ? m.y : 0.13f, m.z));
        }

        void VoIsle(Unity.Collections.NativeArray<byte> rgba, float bakisYaw)
        {
            if (_aruco == null) return;
            bool durgun = Mathf.Abs(_ileri) < 0.03f && Mathf.Abs(_donus) < 0.03f
                && (_link?.Status?.motor == null || (_link.Status.motor.sol == 0 && _link.Status.motor.sag == 0));
            float simdi = Time.unscaledTime;
            float dt = _sonVoZaman > 0f ? Mathf.Clamp(simdi - _sonVoZaman, 0.03f, 0.5f) : 0.067f;
            _sonVoZaman = simdi;
            // Robot tamamen durgun/saklanırken görsel odometri kare kayması eklemesin (sabit dursun!)
            if (durgun) return;
            if (_vo.KareIsle(rgba, CanliOnKamera.YatayFov, CanliOnKamera.Egim, CanliOnKamera.KameraYukseklik,
                bakisYaw, durgun, out float dfwd, out float dyaw))
            {
                _aruco.GorselOdometriEkle(dfwd, dyaw, durgun, dt);
            }
        }

        public bool Robotlu => true;
        public bool Hazir => _link != null && _link.IsConnected && _on != null && _on.KareVar;
        public string Durum
        {
            get
            {
                if (_link == null) return "Robot bağlantısı yok";
                if (_link.Demo) return "Robotsuz deneme bağlantısı";
                if (!_link.IsConnected) return string.IsNullOrEmpty(_link.SearchText) ? "Robot aranıyor" : Buyuk(_link.SearchText);
                if (_link.IsWeak) return "Robot sinyali zayıf";
                if (_on == null || !_on.KareVar) return "Robot bağlı, kamera açılıyor";
                if (!_aruco.KonumKilitli) return "Robot bağlı, Kapı (ID 0) ArUco bekleniyor";
                return _aruco.GorenBilinen > 0 ? $"Robot bağlı · ArUco ({_aruco.GorenBilinen})" : "Robot bağlı · ArUco kilitli";
            }
        }
        public Vector2 Konum => _aruco.Konum;
        public float Yaw => _aruco.YawDerece;
        public float Hiz => _aruco.Hiz;
        public float Sinyal
        {
            get
            {
                if (_link == null || !_link.IsConnected) return 0f;
                if (_link.IsWeak) return 0.15f;
                int dbm = _link.Status != null ? _link.Status.sinyal : 0;
                // Ev Wi-Fi'ında -60..-70 dBm sıradandır ve görüntü akar: uyarı ve karlanma ancak gerçekten zayıfken (-78 altı) çıksın
                float s = dbm == 0 ? 0.8f : Mathf.InverseLerp(-88f, -68f, dbm);
                float wifi = Mathf.Clamp01(s * (1f - _link.Loss));
                if (_aruco == null || !_aruco.KonumKilitli) return wifi;
                // Kule işareti net görünmüyorsa sinyal hızla düşsün (1,2 sn sonra inmeye başlar, ~9 sn'de zayıf olur)
                float yas = _aruco.SonGozlemYasi;
                float gorusSinyal = yas <= 1.2f ? 1f : Mathf.Lerp(1f, 0.12f, Mathf.InverseLerp(1.2f, 9.5f, yas));
                return Mathf.Min(wifi, Mathf.Min(_aruco.PozGuveni01, gorusSinyal));
            }
        }

        static string Buyuk(string s) => s.Length > 0 ? char.ToUpper(s[0]) + s.Substring(1) : s;

        public void Sur(float ileri, float donus, float maksHiz)
        {
            _ileri = Mathf.Clamp(ileri, -1f, 1f);
            _donus = Mathf.Clamp(donus, -1f, 1f);
            _maks = Mathf.Clamp(maksHiz, 0f, EnYuksekHiz);
        }

        public void Guncelle(float dt)
        {
            float ileri = _ileri;
            if (_derinlik != null && _derinlik.CarpismaFreniAktif && ileri > 0f) ileri = 0f;
            // %100'e orantılı 3 vites (Yavaş %33, Normal %67, Hızlı %100); yerinde dönüşte rolling-shutter koruması (~85°/sn)
            float hizOran = Mathf.Clamp01(_maks / EnYuksekHiz);
            float oran = hizOran <= 0.01f ? 0f : hizOran;
            float donusPay = Mathf.Abs(ileri) < 0.20f ? Mathf.Min(0.75f, 0.54f / Mathf.Max(oran, 0.33f)) : 0.88f;
            float l = Mathf.Clamp(ileri + _donus * donusPay, -1f, 1f) * oran;
            float r = Mathf.Clamp(ileri - _donus * donusPay, -1f, 1f) * oran;
            bool baglanti = _link != null && _link.IsConnected && !_link.IsWeak;
            if (_link != null) _link.SendDrive(baglanti ? new DriveCommand(l, r) : DriveCommand.Stop);

            // Konum yalnız gerçek ArUco gözlemlerinden güncellenir (motor tahmini yok)
            if (_aruco != null && _aruco.YerelAktif && _on != null && _on.VoKaresiGeldi == VoIsle) _on.VoKaresiGeldi = null;
            if (baglanti && _link != null) _aruco.Guncelle(_link.Status, dt);
            _on?.KonumAyarla(_aruco.Konum, _aruco.YawDerece);
        }

        public void Durdur()
        {
            _ileri = _donus = 0f;
            if (_on != null && _on.VoKaresiGeldi == VoIsle) _on.VoKaresiGeldi = null;
            _link?.SendDrive(DriveCommand.Stop);
        }
    }

    /// <summary>
    /// Robotun çift balık gözü karesinden kayıttakiyle aynı ön görüntüyü (640x380, yatay 95°, 4° aşağı) üretir.
    /// Küre ayrı bir katmanda, ayrı bir yakalama kamerasıyla çizilir. Her yeni video karesinde görüntü işlemcide
    /// okunabilir dokuya iner (AsyncGPUReadback), sonra arka plana, kamera uyumuna ve MiDaS'a verilir.
    /// </summary>
    public sealed class CanliOnKamera : MonoBehaviour
    {
        public const int En = 640, Boy = 380;
        public const float YatayFov = 95f, Egim = 4f, KameraYukseklik = 0.1815f;
        const int Katman = 30;

        RobotVideo _video;
        Camera _anaKamera;
        Renderer _arkaPlan;
        KameraUyumu _uyum;
        MidasDerinlik _midas;
        Camera _yakalama;
        RenderTexture _rt, _voRt;
        Texture2D _dokuVo;
        int _rtEn = En, _rtBoy = Boy;
        int _sonKare = -1;
        bool _okunuyor;
        float _sonGelen = -10f;

        /// <summary>Kullanıcının sürükleyerek 360° etrafa bakma açısı (derece).</summary>
        public float BakisYaw { get; set; }
        public float BakisPitch { get; set; }
        public Action<Unity.Collections.NativeArray<byte>, float> VoKaresiGeldi;
        /// <summary>O an görünen işaretlerin dünyadaki yerini yazar (derinliğin ölçeği bunlara bağlanır).</summary>
        public Action<System.Collections.Generic.List<Vector3>> IsaretleriYaz;

        public bool KareVar => (_video != null && _video.HasFrame) || Time.unscaledTime - _sonGelen < 3f;
        /// <summary>Ofiste kapalı: kare işlenmez, derinlik modeli çalışmaz (pil ve ısı).</summary>
        public bool Etkin
        {
            get => _etkin;
            set
            {
                _etkin = value;
                if (_yakalama != null) _yakalama.enabled = _etkin && _video != null && _video.HasFrame;
            }
        }
        bool _etkin = true;
        public Texture2D Doku => _dokuVo;

        public void Kur(RobotVideo video, Renderer kure, Camera anaKamera, Renderer arkaPlan, KameraUyumu uyum, MidasDerinlik midas)
        {
            _video = video;
            _anaKamera = anaKamera;
            _arkaPlan = arkaPlan;
            _uyum = uyum;
            _midas = midas;
            var mf = kure.GetComponent<MeshFilter>();
            if (mf != null && (mf.sharedMesh == null || mf.sharedMesh.name != "EquirectSphere")) mf.sharedMesh = EquirectSphere.Create();
            kure.gameObject.layer = Katman;
            kure.transform.SetParent(transform, false);
            kure.transform.localPosition = Vector3.zero;
            transform.position = new Vector3(0f, -200f, 0f);
            _anaKamera.cullingMask &= ~(1 << Katman);

            // Ekran en-boy oranına göre tam ekran 360° pencere üret (siyah kenar boşluğu kalmaz)
            float ekran = (float)Screen.width / Mathf.Max(1, Screen.height);
            // Ekranın kendi satır sayısında çizilir: yüksek kalite
            _rtBoy = Mathf.Clamp(Screen.height, 480, 1080);
            _rtEn = Mathf.Clamp(Mathf.RoundToInt(_rtBoy * ekran / 4f) * 4, 640, 2560);

            // Unity 6 URP Render Graph için derinlik tamponu (16 bit) şarttır; 0 olursa her kare hata verir
            _rt = new RenderTexture(_rtEn, _rtBoy, 16, RenderTextureFormat.ARGB32)
            {
                name = "CanliOn",
                filterMode = FilterMode.Bilinear,
                wrapMode = TextureWrapMode.Clamp,
            };
            _rt.Create();
            // Küçük 128x72 kopya: ucuz görsel odometri + kamera uyumu için (~9 KB, sıfır ters çevirme)
            _voRt = new RenderTexture(GorselOdometri.Gen, GorselOdometri.Yuk, 0, RenderTextureFormat.ARGB32)
            {
                name = "CanliOnVo",
                filterMode = FilterMode.Bilinear,
                wrapMode = TextureWrapMode.Clamp,
            };
            _voRt.Create();
            _dokuVo = new Texture2D(GorselOdometri.Gen, GorselOdometri.Yuk, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp, name = "CanliOnVoKare" };

            var go = new GameObject("OnKameraYakalama");
            go.transform.SetParent(transform, false);
            go.transform.localRotation = Quaternion.Euler(Egim, 0f, 0f);
            _yakalama = go.AddComponent<Camera>();
            _yakalama.cullingMask = 1 << Katman;
            _yakalama.clearFlags = CameraClearFlags.SolidColor;
            _yakalama.backgroundColor = Color.black;
            _yakalama.nearClipPlane = 0.1f;
            _yakalama.farClipPlane = 200f;
            _yakalama.depth = -10f;  // Ana kameradan önce URP tarafından doğal olarak çizilir
            _yakalama.targetTexture = _rt;
            _yakalama.aspect = (float)_rtEn / _rtBoy;
            _yakalama.fieldOfView = 2f * Mathf.Atan(Mathf.Tan(YatayFov * 0.5f * Mathf.Deg2Rad) * _rtBoy / _rtEn) * Mathf.Rad2Deg;
            var urp = go.AddComponent<UniversalAdditionalCameraData>();
            urp.renderPostProcessing = false;
            urp.renderShadows = false;
            urp.requiresDepthOption = CameraOverrideOption.Off;
            urp.requiresColorOption = CameraOverrideOption.Off;
            _yakalama.enabled = false;

            ArkaPlanaBagla();
        }

        public void ArkaPlanaBagla()
        {
            if (_arkaPlan != null && _rt != null) _arkaPlan.material.SetTexture("_MainTex", _rt);
            Shader.SetGlobalTexture("_ARakiKameraDoku", _rt);
            OnKameraGeometrisi.Uygula(_anaKamera, _arkaPlan, _rtEn, _rtBoy, YatayFov, Egim);
        }

        public void KonumAyarla(Vector2 konum, float yaw)
        {
            if (_yakalama != null)
                _yakalama.transform.localRotation = Quaternion.Euler(Egim + BakisPitch, BakisYaw, 0f);
            if (_anaKamera == null) return;
            _anaKamera.transform.SetPositionAndRotation(
                new Vector3(konum.x, KameraYukseklik, konum.y),
                Quaternion.Euler(Egim + BakisPitch, yaw + BakisYaw, 0f));
            float dikey = _anaKamera.fieldOfView * Mathf.Deg2Rad;
            float ufuk = 0.5f + 0.5f * Mathf.Tan((Egim + BakisPitch) * Mathf.Deg2Rad) / Mathf.Max(0.05f, Mathf.Tan(dikey * 0.5f));
            Shader.SetGlobalFloat("_ARakiUfuk", ufuk);
            FarYonu.Gonder(_anaKamera, Egim, BakisYaw, BakisPitch);
        }

        float _sonVoPitch;
        float _sonUyumZaman = -10f;
        float _sonMidasZaman = -10f;
        Vector2 _sonMidasKonum;
        float _sonMidasYaw;
        bool _midasPozHazir;

        /// <summary>_rt'de duran görüntünün pozu: yakalama kamerası LateUpdate'ten sonra çizdiği için bir önceki karenin pozudur.</summary>
        Pose _cizilenPoz = Pose.identity;
        int _islenecekKare = -1;

        void LateUpdate()
        {
            KareyiDagit();
            if (_anaKamera != null) _cizilenPoz = new Pose(_anaKamera.transform.position, _anaKamera.transform.rotation);
        }

        void KareyiDagit()
        {
            bool hazir = _etkin && _video != null && _yakalama != null && _video.HasFrame;
            if (_yakalama != null && _yakalama.enabled != hazir) _yakalama.enabled = hazir;
            if (!hazir || _okunuyor) return;
            // Yeni video karesi bu Unity karesinde çizilecek: doku ancak bir sonraki karede hazırdır
            int gelen = _video.FramesDecoded;
            bool dokuHazir = _islenecekKare >= 0 && _islenecekKare != _sonKare;
            int hazirKare = _islenecekKare;
            _islenecekKare = gelen;
            if (!dokuHazir) return;
            _sonKare = hazirKare;
            _sonGelen = Time.unscaledTime;
            if (!_rt.IsCreated()) return;

            // 1) Derinlik modeli (docs/1-konum-harita.md 1.5): hareketliyken PC'de ~7, telefonda ~5 Hz, dururken 3 ve 2 Hz.
            //    3 ve 1 Hz'de duvar arkasında kalan eşya saniyelerce görünüyordu.
            if (_midas != null && BakisPitch > -8f && BakisPitch < 16f && _anaKamera != null)
            {
                var kp = new Vector2(_cizilenPoz.position.x, _cizilenPoz.position.z);
                float ky = _cizilenPoz.rotation.eulerAngles.y;
                bool hareketli = !_midasPozHazir || Vector2.Distance(kp, _sonMidasKonum) > 0.015f || Mathf.Abs(Mathf.DeltaAngle(ky, _sonMidasYaw)) > 1.2f;
                bool telefon = Application.isMobilePlatform;
                float aralik = hareketli ? (telefon ? 0.19f : 0.13f) : (telefon ? 0.48f : 0.32f);
                if (!_midasPozHazir || Time.unscaledTime - _sonMidasZaman >= aralik)
                {
                    _midasPozHazir = true;
                    _sonMidasKonum = kp;
                    _sonMidasYaw = ky;
                    _sonMidasZaman = Time.unscaledTime;
                    _midas.GorunenIsaretler.Clear();
                    IsaretleriYaz?.Invoke(_midas.GorunenIsaretler);
                    _midas.Isle(_rt, _cizilenPoz);
                }
            }

            // 2) 128x72 küçük kopya: yerel C++ odometri aktifse yalnız kamera renk uyumu için 3 Hz oku
            if (_voRt == null || !_voRt.IsCreated()) return;
            bool voGerek = VoKaresiGeldi != null;
            if (!voGerek && Time.unscaledTime - _sonUyumZaman < 0.33f) return;
            _sonUyumZaman = Time.unscaledTime;
            bool pitchSabit = Mathf.Abs(BakisPitch) <= 12f && Mathf.Abs(BakisPitch - _sonVoPitch) < 0.8f;
            _sonVoPitch = BakisPitch;
            Graphics.Blit(_rt, _voRt);
            float anlikBakis = BakisYaw;
            _okunuyor = true;
            AsyncGPUReadback.Request(_voRt, 0, TextureFormat.RGBA32, istek =>
            {
                _okunuyor = false;
                if (istek.hasError || _dokuVo == null) return;
                var veri = istek.GetData<byte>();
                if (pitchSabit) VoKaresiGeldi?.Invoke(veri, anlikBakis);
                _dokuVo.LoadRawTextureData(veri);
                _dokuVo.Apply(false);
                _uyum?.KareIsle(_dokuVo);
            });
        }

        void OnDestroy()
        {
            if (_rt != null) _rt.Release();
            if (_voRt != null) _voRt.Release();
            if (_dokuVo != null) Destroy(_dokuVo);
        }
    }

    /// <summary>Ana kamerayı ön görüntü penceresine oturtur (KayitOynatici.KameraAyarla ile aynı kurallar).</summary>
    public static class OnKameraGeometrisi
    {
        public static void Uygula(Camera kamera, Renderer arkaPlan, float en, float boy, float yatayFov, float egim)
        {
            if (kamera == null) return;
            float ekran = (float)Screen.width / Mathf.Max(1, Screen.height);
            float kaynak = en / Mathf.Max(1f, boy);
            float yatay = yatayFov * Mathf.Deg2Rad;
            float dikeyKaynak = 2f * Mathf.Atan(Mathf.Tan(yatay * 0.5f) / kaynak);
            // Tam ekran (siyah kenar boşluğu olmadan, en-boy oranını bozmadan)
            float dikey = ekran >= kaynak
                ? 2f * Mathf.Atan(Mathf.Tan(yatay * 0.5f) / ekran)
                : dikeyKaynak;
            kamera.rect = new Rect(0f, 0f, 1f, 1f);
            kamera.aspect = ekran;
            kamera.fieldOfView = dikey * Mathf.Rad2Deg;
            Shader.SetGlobalFloat("_ARakiUfuk", 0.5f + 0.5f * Mathf.Tan(egim * Mathf.Deg2Rad) / Mathf.Tan(dikey * 0.5f));
            if (arkaPlan != null)
            {
                float d = kamera.farClipPlane * 0.9f;
                var t = arkaPlan.transform;
                t.SetParent(kamera.transform, false);
                t.localPosition = new Vector3(0f, 0f, d);
                t.localRotation = Quaternion.identity;
                t.localScale = new Vector3(2f * d * Mathf.Tan(yatay * 0.5f), 2f * d * Mathf.Tan(dikeyKaynak * 0.5f), 1f);
            }
        }
    }
}
