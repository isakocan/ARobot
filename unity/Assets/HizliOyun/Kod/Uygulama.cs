using System;
using System.Collections;
using System.IO;
using ARaki.AR;
using ARaki.Robot;
using ARaki.Stillhouse;
using ARaki.Video;
using UnityEngine;
using UnityEngine.InputSystem;

namespace HizliOyun
{
    /// <summary>
    /// Uygulamanın girişi. 1. aşama: sanal robot kendi pistinde, oyuncu GAZ (Boşluk ya da W) ve A/D ile.
    /// Robot nesnesi sahnede kapalı durur (RealRobotLink açılınca robotu kendisi arar), 6. aşamada ekip menüsü açar.
    /// </summary>
    public sealed class Uygulama : MonoBehaviour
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
        Pist _pist;
        OtoPilot _oto;
        Transform _araba;
        int _pozNo = -1;
        float _sonPoz, _cubuk, _arabaYan, _arabaYanHiz, _bakis, _bakisHiz;
        bool _gaz, _deneme;
        float _enKenar;                  // denemede arabanın orta noktasının ekranda en uç yeri (1 = kenar)

        void Start()
        {
            Screen.sleepTimeout = SleepTimeout.NeverSleep;
            Application.runInBackground = true;
            Application.targetFrameRate = 60;
            string klasor = Ayar.Ortam("SHOT_DIR");
            if (!string.IsNullOrEmpty(klasor) && Ayar.Ortam("SHOT_MOD") == "olc") { Deneme.Olc(klasor); Application.Quit(); return; }

            // Robotsuz: kamera görüntüsü ve derinlik kapalı, oda çizimdir
            arkaPlan.gameObject.SetActive(false);
            derinlik.gameObject.SetActive(false);
            uyum.gameObject.SetActive(false);
            kamera.backgroundColor = Ayarlar.Renk(0xC9CDD3);

            int sekil = int.TryParse(Ayar.Ortam("SHOT_TEK"), out int s) ? Mathf.Clamp(s, 0, Deneme.Sekiller.Length - 1) : 0;
            _pist = PistCikarici.Cikar(Deneme.CizTuru(Deneme.Sekiller[sekil].kose, false), out string hata);
            if (_pist == null) { Debug.LogError("[HizliOyun] pist yok: " + hata); return; }
            SanalOda.Kur(varliklar, PistOrtasi(out var yarim), yarim);
            PistAgi.Kur(_pist, varliklar);

            if (!Enum.TryParse(Ayar.Ortam("SANAL"), true, out SanalRobot.Tip tip)) tip = SanalRobot.Tip.Kotu;
            var robot = new SanalRobot(tip, 0.15f);      // gerçek konum süzülmüş gelir, ham gürültü görüntüyü titretir
            robot.Yerlestir(_pist.Orta[0], _pist.YawS(0f));
            _kaynak = robot;
            _oto = new OtoPilot(_pist, new DonusTablosu());
            _oto.Basla(robot.Konum);

            _araba = varliklar.Kur(varliklar.araclar[0], varliklar.aracDokusu, null).transform;
            _araba.localScale = Vector3.one * Ayarlar.ArabaOlcek;
            PozUygula();
            if (!string.IsNullOrEmpty(klasor)) { _deneme = true; StartCoroutine(Goruntule(klasor)); }
        }

        Vector2 PistOrtasi(out Vector2 yarim)
        {
            Vector2 a = _pist.Orta[0], b = a;
            foreach (var p in _pist.Orta) { a = Vector2.Min(a, p); b = Vector2.Max(b, p); }
            yarim = (b - a) * 0.5f;
            return (a + b) * 0.5f;
        }

        void Update()
        {
            if (_oto == null) return;
            float dt = Time.deltaTime;
            if (!_deneme) GirdiOku();
            _arabaYan = Mathf.SmoothDamp(_arabaYan, _cubuk * Ayarlar.ArabaYan, ref _arabaYanHiz, Ayarlar.ArabaYumusatma * 0.5f, float.MaxValue, dt);
            _kaynak.Guncelle(dt);
            if (_kaynak.PozNo != _pozNo)
            {
                _pozNo = _kaynak.PozNo;
                float serit = Mathf.Clamp(_arabaYan * Ayarlar.SeritPayi, -Ayarlar.SeritEnCok, Ayarlar.SeritEnCok);
                _oto.Guncelle(_kaynak.Konum, _kaynak.YawDerece, Ayarlar.HizNormal, serit, Time.time - _sonPoz);
                _sonPoz = Time.time;
                PozUygula();
            }
            if (_gaz && _kaynak.KonumVar) _kaynak.Teker(_oto.Sol, _oto.Sag); else _kaynak.Durdur();
            ArabaYerlestir();
            Bak(dt);
            if (_deneme) _enKenar = Mathf.Max(_enKenar, Mathf.Abs(kamera.WorldToViewportPoint(_araba.position).x * 2f - 1f));
        }

        void GirdiOku()
        {
            var k = Keyboard.current;
            if (k == null) return;
            _gaz = k.wKey.isPressed || k.spaceKey.isPressed || k.upArrowKey.isPressed;
            _cubuk = (k.dKey.isPressed || k.rightArrowKey.isPressed ? 1f : 0f) - (k.aKey.isPressed || k.leftArrowKey.isPressed ? 1f : 0f);
        }

        /// <summary>Kamera yalnız yeni pozda oynar, araba aynı anda yeniden yerleşir: ikisi hiç ayrışmaz.</summary>
        void PozUygula()
        {
            kamera.transform.position = new Vector3(_kaynak.Konum.x, CanliOnKamera.KameraYukseklik, _kaynak.Konum.y);
            kamera.fieldOfView = Camera.HorizontalToVerticalFieldOfView(Ayarlar.KameraGorus, kamera.aspect);
            ArabaYerlestir();
            Bak(0f);
        }

        /// <summary>Görüntü viraja doğru kendisi döner. Robotun görüntüsü 360° olduğu için gecikmesizdir.</summary>
        void Bak(float dt)
        {
            float viraj = Mathf.DeltaAngle(_kaynak.YawDerece, _pist.YawS(_oto.S + Ayarlar.BakisIleri));
            float hedef = Mathf.Clamp(_cubuk * Ayarlar.BakisCubuk + viraj * Ayarlar.BakisViraj, -Ayarlar.BakisEnCok, Ayarlar.BakisEnCok);
            if (dt > 0f) _bakis = Mathf.SmoothDamp(_bakis, hedef, ref _bakisHiz, Ayarlar.BakisYumusatma, float.MaxValue, dt);
            var y = _araba.position - kamera.transform.position;
            float araba = Mathf.DeltaAngle(_kaynak.YawDerece, Mathf.Atan2(y.x, y.z) * Mathf.Rad2Deg);
            _bakis = Mathf.Clamp(_bakis, araba - Ayarlar.ArabaKadraj, araba + Ayarlar.ArabaKadraj);
            kamera.transform.rotation = Quaternion.Euler(CanliOnKamera.Egim, _kaynak.YawDerece + _bakis, 0f);
        }

        void ArabaYerlestir()
        {
            float s = _oto.S + Ayarlar.ArabaIleri;
            var q = _pist.Yer(s, _arabaYan);
            _araba.SetPositionAndRotation(new Vector3(q.x, 0f, q.y), Quaternion.Euler(0f, _pist.YawS(s) + _cubuk * Ayarlar.CubukAci, 0f));
        }

        IEnumerator Goruntule(string klasor)
        {
            Directory.CreateDirectory(klasor);
            yield return new WaitForSecondsRealtime(1f);
            ScreenCapture.CaptureScreenshot(Path.Combine(klasor, "p00.png"));
            yield return null;
            _gaz = true;
            float bas = Time.time, sonS = _oto.S;
            for (int i = 1; i <= 8; i++)
            {
                _cubuk = i % 3 - 1;
                yield return new WaitForSeconds(4f);
                ScreenCapture.CaptureScreenshot(Path.Combine(klasor, $"p{i:00}.png"));
                yield return null;
            }
            Debug.Log($"[HizliOyun] {Time.time - bas:0} sn'de {_oto.S - sonS:0.0} m, kare {1f / Time.smoothDeltaTime:0}, araba en kenarda {_enKenar:0.00}");
            float birak = _oto.S;
            _gaz = false;
            yield return new WaitForSeconds(0.7f);
            float durus = _oto.S;
            yield return new WaitForSeconds(1f);
            Debug.Log($"[HizliOyun] gaz birakilinca {(durus - birak) * 100f:0} cm gitti, 0,7 sn sonrasinda {(_oto.S - durus) * 100f:0.0} cm");
            // kuşbakışı bütün pist
            var o = PistOrtasi(out _);
            _oto = null;
            PistAgi.SolmaAyarla(50f, 60f);
            kamera.transform.SetPositionAndRotation(new Vector3(o.x, 2.4f, o.y - 1.4f), Quaternion.Euler(60f, 0f, 0f));
            kamera.fieldOfView = 62f;
            yield return null;
            ScreenCapture.CaptureScreenshot(Path.Combine(klasor, "p99.png"));
            yield return new WaitForSecondsRealtime(0.5f);
            Application.Quit();
        }
    }
}
