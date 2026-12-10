using System;
using ARaki.AR;
using ARaki.Net;
using ARaki.Robot;
using ARaki.Video;
using UnityEngine;
using UnityEngine.Rendering;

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
    /// Gerçek robot: RealRobotLink (UDP motor, buzzer, LED) + RobotVideo (H.264 çift balık gözü) + CanliOnKamera
    /// (ön görüntüyü kayıttaki gibi 640x380, 95° pencereye çevirir, derinliğe ve arka plana verir).
    /// Konum şimdilik komutlardan tahmin edilir (enkoder yok). ArUco ve birleştirici gelince Konum oradan okunacak.
    /// Çarpışma freni derinlikten gelir: öne engel varsa ileri komut gitmez.
    /// </summary>
    public sealed class RobotKaynagi : IOyunKaynagi
    {
        public const float EnYuksekHiz = 0.45f;   // PWM ~125'te ölçülen
        public const float DonusHizi = 110f;      // derece/sn, tam dönüşte (tahmin, ölçülecek)

        readonly RealRobotLink _link;
        readonly CanliOnKamera _on;
        readonly DerinlikGorunurlukSistemi _derinlik;
        Vector2 _konum;
        float _yaw;
        float _hiz;
        float _ileri, _donus, _maks;

        public RobotKaynagi(RealRobotLink link, CanliOnKamera on, DerinlikGorunurlukSistemi derinlik, Vector2 baslangic, float yaw)
        {
            _link = link;
            _on = on;
            _derinlik = derinlik;
            _konum = baslangic;
            _yaw = yaw;
            if (_link != null) _link.PwmLimit = 0.5f;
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
                return "Robot bağlı";
            }
        }
        public Vector2 Konum => _konum;
        public float Yaw => _yaw;
        public float Hiz => _hiz;
        public float Sinyal
        {
            get
            {
                if (_link == null || !_link.IsConnected) return 0f;
                if (_link.IsWeak) return 0.15f;
                int dbm = _link.Status != null ? _link.Status.sinyal : 0;
                float s = dbm == 0 ? 0.8f : Mathf.InverseLerp(-85f, -45f, dbm);
                return Mathf.Clamp01(s * (1f - _link.Loss));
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
            float oran = _maks / EnYuksekHiz;
            float l = Mathf.Clamp(ileri + _donus * 0.7f, -1f, 1f) * oran;
            float r = Mathf.Clamp(ileri - _donus * 0.7f, -1f, 1f) * oran;
            bool baglanti = _link != null && _link.IsConnected && !_link.IsWeak;
            if (_link != null) _link.SendDrive(baglanti ? new DriveCommand(l, r) : DriveCommand.Stop);

            // Konum tahmini (yerine ArUco + birleştirici gelecek). Arduino rampasına benzer gecikmeyle.
            float hedef = baglanti ? (l + r) * 0.5f * EnYuksekHiz : 0f;
            _hiz = Mathf.Lerp(_hiz, hedef, 1f - Mathf.Exp(-5f * dt));
            float donusHizi = baglanti ? (l - r) * 0.5f * DonusHizi : 0f;
            _yaw += donusHizi * dt;
            float yr = _yaw * Mathf.Deg2Rad;
            _konum += new Vector2(Mathf.Sin(yr), Mathf.Cos(yr)) * _hiz * dt;
            _on?.KonumAyarla(_konum, _yaw);
        }

        public void Durdur()
        {
            _ileri = _donus = 0f;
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
        public const float YatayFov = 95f, Egim = 4f, KameraYukseklik = 0.1721f;
        const int Katman = 30;

        RobotVideo _video;
        Camera _anaKamera;
        Renderer _arkaPlan;
        KameraUyumu _uyum;
        MidasDerinlik _midas;
        Camera _yakalama;
        RenderTexture _rt;
        Texture2D _doku;
        int _sonKare = -1;
        bool _okunuyor;
        float _sonGelen = -10f;

        public bool KareVar => Time.unscaledTime - _sonGelen < 3f;
        /// <summary>Ofiste kapalı: kare işlenmez, derinlik modeli çalışmaz (pil ve ısı).</summary>
        public bool Etkin { get; set; } = true;
        public Texture2D Doku => _doku;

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

            _rt = new RenderTexture(En, Boy, 0, RenderTextureFormat.ARGB32) { name = "CanliOn" };
            _doku = new Texture2D(En, Boy, TextureFormat.RGB24, false) { wrapMode = TextureWrapMode.Clamp, name = "CanliOnKare" };
            var go = new GameObject("OnKameraYakalama");
            go.transform.SetParent(transform, false);
            go.transform.localRotation = Quaternion.Euler(Egim, 0f, 0f);
            _yakalama = go.AddComponent<Camera>();
            _yakalama.enabled = false;
            _yakalama.cullingMask = 1 << Katman;
            _yakalama.clearFlags = CameraClearFlags.SolidColor;
            _yakalama.backgroundColor = Color.black;
            _yakalama.nearClipPlane = 0.1f;
            _yakalama.farClipPlane = 200f;
            _yakalama.targetTexture = _rt;
            _yakalama.aspect = (float)En / Boy;
            _yakalama.fieldOfView = 2f * Mathf.Atan(Mathf.Tan(YatayFov * 0.5f * Mathf.Deg2Rad) * Boy / En) * Mathf.Rad2Deg;
            if (_arkaPlan != null) _arkaPlan.material.SetTexture("_MainTex", _doku);
            OnKameraGeometrisi.Uygula(_anaKamera, _arkaPlan, En, Boy, YatayFov, Egim);
        }

        public void KonumAyarla(Vector2 konum, float yaw)
        {
            if (_anaKamera == null) return;
            _anaKamera.transform.SetPositionAndRotation(new Vector3(konum.x, KameraYukseklik, konum.y), Quaternion.Euler(Egim, yaw, 0f));
        }

        void LateUpdate()
        {
            if (!Etkin || _video == null || _yakalama == null || _okunuyor) return;
            if (_video.FramesDecoded == _sonKare || !_video.HasFrame) return;
            _sonKare = _video.FramesDecoded;
            _yakalama.Render();
            _okunuyor = true;
            AsyncGPUReadback.Request(_rt, 0, TextureFormat.RGB24, istek =>
            {
                _okunuyor = false;
                if (istek.hasError || _doku == null) return;
                _doku.LoadRawTextureData(istek.GetData<byte>());
                _doku.Apply(false);
                _sonGelen = Time.unscaledTime;
                _uyum?.KareIsle(_doku);
                _midas?.Isle(_doku);
            });
        }

        void OnDestroy()
        {
            if (_rt != null) _rt.Release();
        }
    }

    /// <summary>Ana kamerayı ön görüntü penceresine oturtur (KayitOynatici.KameraAyarla ile aynı kurallar).</summary>
    public static class OnKameraGeometrisi
    {
        public static void Uygula(Camera kamera, Renderer arkaPlan, float en, float boy, float yatayFov, float egim)
        {
            if (kamera == null) return;
            float yatay = yatayFov * Mathf.Deg2Rad;
            float dikey = 2f * Mathf.Atan(Mathf.Tan(yatay * 0.5f) * boy / en);
            kamera.fieldOfView = dikey * Mathf.Rad2Deg;
            kamera.aspect = en / boy;
            Shader.SetGlobalFloat("_ARakiUfuk", 0.5f + 0.5f * Mathf.Tan(egim * Mathf.Deg2Rad) / Mathf.Tan(dikey * 0.5f));
            float ekran = (float)Screen.width / Mathf.Max(1, Screen.height);
            float hedef = en / boy;
            kamera.rect = ekran > hedef
                ? new Rect((1f - hedef / ekran) * 0.5f, 0f, hedef / ekran, 1f)
                : new Rect(0f, (1f - ekran / hedef) * 0.5f, 1f, ekran / hedef);
            if (arkaPlan != null)
            {
                float d = kamera.farClipPlane * 0.9f;
                var t = arkaPlan.transform;
                t.SetParent(kamera.transform, false);
                t.localPosition = new Vector3(0f, 0f, d);
                t.localRotation = Quaternion.identity;
                t.localScale = new Vector3(2f * d * Mathf.Tan(yatay * 0.5f), 2f * d * Mathf.Tan(dikey * 0.5f), 1f);
            }
        }
    }
}
