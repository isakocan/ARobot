using UnityEngine;
using UnityEngine.InputSystem;

namespace HizliOyun
{
    /// <summary>
    /// 360° serbest kamera bakışı (jiroskop, dokunmatik sürükleme, sağ çubuk ve klavye). Yalnız sağa sola döner.
    /// Aşağı bakışı kesinlikle engeller ve yan/arka açılarda ufuk korumasını yükseltip
    /// gerçek robot gövdesinin kadraja girmesini tamamen önler.
    /// </summary>
    public sealed class BakisKontrol
    {
        float _ekYaw;
        float _hedefYaw;
        float _yawHiz;
        bool _merkezliyor;
        Vector2 _eskiSagFare;
        bool _sagFareBasili;
        bool _sensorAcildi;
        float _bakmaYas;

        /// <summary>Sürüş yönüne göre yatay ek bakış açısı (-180..+180 derece).</summary>
        public float EkYaw => _ekYaw;
        /// <summary>Oyuncu sürüş yönünden belirgin şekilde yana/arkaya mı bakıyor?</summary>
        public bool BakisSapmis => Mathf.Abs(_ekYaw) > 12f;

        /// <summary>Telefon jiroskop ve yerçekimi sensörlerini etkinleştirir.</summary>
        public void SensorleriAc()
        {
            if (_sensorAcildi) return;
            _sensorAcildi = true;
            try
            {
                if (UnityEngine.InputSystem.Gyroscope.current != null && !UnityEngine.InputSystem.Gyroscope.current.enabled)
                    InputSystem.EnableDevice(UnityEngine.InputSystem.Gyroscope.current);
                if (GravitySensor.current != null && !GravitySensor.current.enabled)
                    InputSystem.EnableDevice(GravitySensor.current);
            }
            catch { }
            // Android'in varsayılan sensör hızı düşüktür, bakış basamak basamak dönmesin
            try { if (UnityEngine.InputSystem.Gyroscope.current != null) UnityEngine.InputSystem.Gyroscope.current.samplingFrequency = 100f; } catch { }
            try { if (GravitySensor.current != null) GravitySensor.current.samplingFrequency = 50f; } catch { }
        }

        /// <summary>Bakışı keskin sıçrama olmadan ileriye (0, 0) toplar.</summary>
        public void Merkezle()
        {
            _merkezliyor = true;
            _hedefYaw = _jiroYaw = 0f;
        }

        /// <summary>Hemen sıfırlar (ekran geçişlerinde).</summary>
        public void Sifirla()
        {
            _ekYaw = _hedefYaw = _jiroYaw = 0f;
            _yawHiz = 0f;
            _merkezliyor = false;
            _sagFareBasili = false;
        }

        /// <summary>Deneme veya Yakala botu için doğrudan bakış açısı verir.</summary>
        public void Ayarla(float ekYaw)
        {
            _merkezliyor = false; _jiroYaw = 0f;
            _hedefYaw = _ekYaw = Mathf.DeltaAngle(0f, ekYaw);
        }

        float _jiroYaw;
        /// <summary>
        /// Telefon ne kadar dönerse bakış o kadar döner, geri gelince bakış da ortaya gelir. Telefon durunca orta yavaşça yeni tutuşa uyar:
        /// GAZ basılıyken ön hep kendiliğinden geri gelir, dururken çok daha yavaş.
        /// </summary>
        void JiroEkle(float hiz, bool gaz, float dt, bool serbest = false)
        {
            float h = Mathf.Sign(hiz) * Mathf.Max(0f, Mathf.Abs(hiz) - 1.2f);      // duran telefonun gürültüsü
            _jiroYaw += h * Ayarlar.JiroCarpan * (Ayarlar.JiroTers ? -1f : 1f) * dt;
            if (serbest) { _jiroYaw = Mathf.DeltaAngle(0f, _jiroYaw); if (Mathf.Abs(hiz) > 15f) _bakmaYas = 0f; return; }      // safaride bütün çevre, ortaya dönüş aşağıda
            _jiroYaw = Mathf.Clamp(_jiroYaw, -Ayarlar.JiroEnCok, Ayarlar.JiroEnCok);
            if (Mathf.Abs(hiz) < 15f) _jiroYaw *= Mathf.Exp(-dt / (gaz ? Ayarlar.JiroOrta : Ayarlar.JiroOrta * 4f));
        }

        /// <summary>Denemede telefonun dönüş hızı (derece/sn) elle verilir.</summary>
        public void JiroDene(float hiz, bool gaz, float dt, bool serbest = false) { _jiroDeniyor = true; JiroEkle(hiz, gaz, dt, serbest); }
        bool _jiroDeniyor;

        /// <summary>Her kare güncellenir. Hiçbir oyun olayı kamerayı sallamaz.</summary>
        /// <param name="serbest">safari: robot durur, bütün çevreye bakılır, klavyede A/D ve kolda sol çubuk da çevirir</param>
        /// <param name="tut">ekranda av var: bakış kendiliğinden öne dönmez</param>
        /// <param name="cevir">safaride sol çubuk ya da A/D, -1..1</param>
        public void Guncelle(float dt, Vector2 dokunDeltaPx, bool gazBasili, bool serbest = false, bool tut = false, float cevir = 0f)
        {
            if (dt <= 0f) return;
            if (!_sensorAcildi && Ayarlar.Jiro != Ayarlar.JiroModu.Kapali) SensorleriAc();

            bool hareket = false;
            float dokunCarpan = Ayarlar.DokunCarpan;

            // 1) Dokunmatik sürükleme (ekranın kontroller dışı alanı)
            if (dokunDeltaPx.sqrMagnitude > 0.01f)
            {
                _hedefYaw = Mathf.DeltaAngle(0f, _hedefYaw + dokunDeltaPx.x / Mathf.Max(320f, Screen.width) * 185f * dokunCarpan);
                hareket = true;
            }

            // 2) PC sağ fare tuşuyla 360° bakış
            var mouse = Mouse.current;
            if (mouse != null)
            {
                if (mouse.rightButton.isPressed)
                {
                    var pos = mouse.position.ReadValue();
                    if (_sagFareBasili)
                    {
                        var d = pos - _eskiSagFare;
                        if (d.sqrMagnitude > 0.01f)
                        {
                            _hedefYaw = Mathf.DeltaAngle(0f, _hedefYaw + d.x / Mathf.Max(320f, Screen.width) * 185f * dokunCarpan);
                            hareket = true;
                        }
                    }
                    _eskiSagFare = pos;
                    _sagFareBasili = true;
                }
                else _sagFareBasili = false;
            }

            // 3) Jiroskop yalnız sağa sola: telefonun yerçekimi ekseni etrafında dönüşü. Öne arkaya eğmek hiçbir şeyi değiştirmez (kullanıcı, 26 Ara)
            if (Ayarlar.Jiro != Ayarlar.JiroModu.Kapali)
            {
                var gyro = UnityEngine.InputSystem.Gyroscope.current;
                if (gyro != null && gyro.enabled)
                {
                    Vector3 uGrav = Vector3.up;
                    var grav = GravitySensor.current;
                    if (grav != null && grav.enabled)
                    {
                        Vector3 g = -grav.gravity.ReadValue();
                        if (g.sqrMagnitude > 0.2f) uGrav = g.normalized;
                    }
                    JiroEkle(-Vector3.Dot(gyro.angularVelocity.ReadValue(), uGrav) * Mathf.Rad2Deg, gazBasili, dt, serbest);
                }
            }
            else if (!_jiroDeniyor) _jiroYaw = Mathf.MoveTowards(_jiroYaw, 0f, 120f * dt);

            // 4) Gamepad sağ çubuk (R3: merkezle)
            var pad = Gamepad.current;
            if (pad != null)
            {
                var v = pad.rightStick.ReadUnprocessedValue();
                float m = v.magnitude;
                if (m > 0.12f)
                {
                    var olc = v / m * Mathf.Pow(Mathf.Clamp01((m - 0.12f) / 0.88f), 1.5f);
                    _hedefYaw = Mathf.DeltaAngle(0f, _hedefYaw + olc.x * 165f * dt);
                    hareket = true;
                }
                if (pad.rightStickButton.wasPressedThisFrame) Merkezle();
            }

            // 5) Klavye Q/E ve R/C merkezle
            var kb = Keyboard.current;
            if (kb != null)
            {
                float q = (kb.eKey.isPressed ? 1f : 0f) - (kb.qKey.isPressed ? 1f : 0f);
                if (Mathf.Abs(q) > 0.01f)
                {
                    _hedefYaw = Mathf.DeltaAngle(0f, _hedefYaw + q * 135f * dt);
                    hareket = true;
                }
                if (kb.rKey.wasPressedThisFrame || kb.cKey.wasPressedThisFrame) Merkezle();
            }

            if (serbest && Mathf.Abs(cevir) > 0.12f)
            {
                _hedefYaw = Mathf.DeltaAngle(0f, _hedefYaw + cevir * 135f * dt);
                hareket = true;
            }

            if (hareket) _merkezliyor = false;

            // Etrafa bakmayı bırakınca kamera kendiliğinden öne döner (gazda hemen, dururken 2,5 sn, safaride ekranda av kalmayınca)
            _bakmaYas = hareket || tut ? 0f : _bakmaYas + dt;
            if (serbest && _bakmaYas > 2.5f) _jiroYaw *= Mathf.Exp(-dt * 2f);
            if (_bakmaYas > (gazBasili ? 0.35f : 2.5f)) _hedefYaw = Mathf.LerpAngle(_hedefYaw, 0f, dt * (serbest ? 2f : 3f));

            float yumusak = _merkezliyor ? 0.18f : 0.055f;
            _ekYaw = Mathf.SmoothDampAngle(_ekYaw, Mathf.DeltaAngle(0f, _hedefYaw + _jiroYaw), ref _yawHiz, yumusak, 720f, dt);

            if (_merkezliyor && Mathf.Abs(_ekYaw) < 0.4f)
            {
                _ekYaw = 0f;
                _merkezliyor = false;
            }
        }

        /// <summary>
        /// Gerçek robot gövdesinin hiçbir açıda veya ekran oranında kadraja girmemesi için
        /// dinamik ufuk korumalı kamera eğimi (pozitif = aşağı).
        /// Önde şasi kenarı -32.1°, yanlarda -27.9°, arkada batarya/kablo -21.5° aşağıdadır.
        /// </summary>
        public float ToplamEgim(float dikeyFovDerece) => EgimIcin(_ekYaw, dikeyFovDerece);
        public static float EgimIcin(float ekYaw, float dikeyFovDerece)
        {
            // yanda neredeyse öndeki kadar aşağı bakar (araba ve pist yerde görünsün), yalnız arkadaki batarya için kalkar
            float aci = Mathf.Abs(Mathf.DeltaAngle(0f, ekYaw)), alt = Mathf.Lerp(28.5f, 25.5f, Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(20f, 70f, aci)));
            alt = Mathf.Lerp(alt, 18.8f, Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(95f, 145f, aci)));
            return Mathf.Min(ARaki.Stillhouse.CanliOnKamera.Egim, alt - dikeyFovDerece * 0.5f);
        }
    }
}
