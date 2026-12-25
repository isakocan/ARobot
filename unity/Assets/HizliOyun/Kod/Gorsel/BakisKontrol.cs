using UnityEngine;
using UnityEngine.InputSystem;

namespace HizliOyun
{
    /// <summary>
    /// 360° serbest kamera bakışı (VR tarzı jiroskop, dokunmatik sürükleme, sağ çubuk ve klavye).
    /// Aşağı bakışı kesinlikle engeller ve yan/arka açılarda ufuk korumasını yükseltip
    /// gerçek robot gövdesinin kadraja girmesini tamamen önler.
    /// </summary>
    public sealed class BakisKontrol
    {
        float _ekYaw, _ekPitch;
        float _hedefYaw, _hedefPitch;
        float _yawHiz, _pitchHiz;
        bool _merkezliyor;
        Vector2 _eskiSagFare;
        bool _sagFareBasili;
        bool _sensorAcildi;
        float _bakmaYas;

        /// <summary>Sürüş yönüne göre yatay ek bakış açısı (-180..+180 derece).</summary>
        public float EkYaw => _ekYaw;
        /// <summary>Ufuktan yukarı ek eğim (-22..0 derece). Asla pozitif (aşağı) olmaz.</summary>
        public float EkPitch => _ekPitch;
        /// <summary>Oyuncu sürüş yönünden belirgin şekilde yana/arkaya/yukarıya mı bakıyor?</summary>
        public bool BakisSapmis => Mathf.Abs(_ekYaw) > 12f || Mathf.Abs(_ekPitch) > 5f;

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
            _hedefYaw = 0f;
            _hedefPitch = 0f;
        }

        /// <summary>Hemen sıfırlar (ekran geçişlerinde).</summary>
        public void Sifirla()
        {
            _ekYaw = _ekPitch = _hedefYaw = _hedefPitch = 0f;
            _yawHiz = _pitchHiz = 0f;
            _merkezliyor = false;
            _sagFareBasili = false;
        }

        /// <summary>Deneme veya Yakala botu için doğrudan bakış açısı verir.</summary>
        public void Ayarla(float ekYaw, float ekPitch = 0f)
        {
            _merkezliyor = false;
            _hedefYaw = _ekYaw = Mathf.DeltaAngle(0f, ekYaw);
            _hedefPitch = _ekPitch = Mathf.Clamp(ekPitch, -22f, 0f);
        }

        /// <summary>Her kare güncellenir. Hiçbir oyun olayı kamerayı sallamaz.</summary>
        public void Guncelle(float dt, Vector2 dokunDeltaPx, bool gazBasili, bool elleSerbest)
        {
            if (dt <= 0f) return;
            if (!_sensorAcildi && Ayarlar.Jiro != Ayarlar.JiroModu.Kapali) SensorleriAc();

            bool hareket = false;
            float dokunCarpan = Ayarlar.DokunCarpan;

            // 1) Dokunmatik sürükleme (ekranın kontroller dışı alanı)
            if (dokunDeltaPx.sqrMagnitude > 0.01f)
            {
                _hedefYaw = Mathf.DeltaAngle(0f, _hedefYaw + dokunDeltaPx.x / Mathf.Max(320f, Screen.width) * 185f * dokunCarpan);
                _hedefPitch = Mathf.Clamp(_hedefPitch - dokunDeltaPx.y / Mathf.Max(240f, Screen.height) * 95f * dokunCarpan, -22f, 0f);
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
                            _hedefPitch = Mathf.Clamp(_hedefPitch - d.y / Mathf.Max(240f, Screen.height) * 95f * dokunCarpan, -22f, 0f);
                            hareket = true;
                        }
                    }
                    _eskiSagFare = pos;
                    _sagFareBasili = true;
                }
                else _sagFareBasili = false;
            }

            // 3) VR tarzı jiroskop (dünya dikey ekseni yerçekiminden alınır: tutuş açısına duyarsız)
            float jiroYawHiz = 0f;
            if (Ayarlar.Jiro != Ayarlar.JiroModu.Kapali)
            {
                var gyro = UnityEngine.InputSystem.Gyroscope.current;
                if (gyro != null && gyro.enabled)
                {
                    Vector3 w = gyro.angularVelocity.ReadValue();
                    if (w.magnitude >= 0.025f)
                    {
                        Vector3 uGrav = Vector3.up;
                        var grav = GravitySensor.current;
                        if (grav != null && grav.enabled)
                        {
                            Vector3 g = -grav.gravity.ReadValue();
                            if (g.sqrMagnitude > 0.2f) uGrav = g.normalized;
                        }
                        float carpan = Ayarlar.JiroCarpan;
                        float ters = Ayarlar.JiroTers ? -1f : 1f;
                        jiroYawHiz = -Vector3.Dot(w, uGrav) * Mathf.Rad2Deg * carpan * ters;
                        Vector3 sagEksen = Vector3.right - uGrav * uGrav.x;
                        if (sagEksen.sqrMagnitude > 0.05f) sagEksen.Normalize(); else sagEksen = Vector3.right;
                        float jiroPitchHiz = -Vector3.Dot(w, sagEksen) * Mathf.Rad2Deg * carpan * 0.75f;

                        if (Mathf.Abs(jiroYawHiz) > 1.0f || Mathf.Abs(jiroPitchHiz) > 1.0f)
                        {
                            _hedefYaw = Mathf.DeltaAngle(0f, _hedefYaw + jiroYawHiz * dt);
                            _hedefPitch = Mathf.Clamp(_hedefPitch + jiroPitchHiz * dt, -22f, 0f);
                            hareket = true;
                        }
                    }
                }
            }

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
                    _hedefPitch = Mathf.Clamp(_hedefPitch - olc.y * 85f * dt, -22f, 0f);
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

            if (hareket) _merkezliyor = false;

            // Sürerken oyuncu etrafa bakmayı bırakınca öne süzülür. Bakış yana kayıp kalırsa robot yana bakarak sürülüyordu (25 Ara telefon kaydı)
            _bakmaYas = hareket && (Mathf.Abs(jiroYawHiz) >= 12f || jiroYawHiz == 0f) ? 0f : _bakmaYas + dt;
            if (!elleSerbest && gazBasili && _bakmaYas > 0.35f)
            {
                _hedefYaw = Mathf.LerpAngle(_hedefYaw, 0f, dt * 3f);
                _hedefPitch = Mathf.Lerp(_hedefPitch, 0f, dt * 3f);
            }

            float yumusak = _merkezliyor ? 0.18f : 0.055f;
            _ekYaw = Mathf.SmoothDampAngle(_ekYaw, _hedefYaw, ref _yawHiz, yumusak, 720f, dt);
            _ekPitch = Mathf.Clamp(Mathf.SmoothDamp(_ekPitch, _hedefPitch, ref _pitchHiz, yumusak, 360f, dt), -22f, 0f);

            if (_merkezliyor && Mathf.Abs(_ekYaw) < 0.4f && Mathf.Abs(_ekPitch) < 0.3f)
            {
                _ekYaw = _ekPitch = 0f;
                _merkezliyor = false;
            }
        }

        /// <summary>
        /// Gerçek robot gövdesinin hiçbir açıda veya ekran oranında kadraja girmemesi için
        /// dinamik ufuk korumalı toplam kamera eğimi (pozitif = aşağı, negatif = yukarı).
        /// Önde şasi kenarı -32.1°, yanlarda -27.9°, arkada batarya/kablo -21.5° aşağıdadır.
        /// </summary>
        public float ToplamEgim(float dikeyFovDerece)
        {
            float yariDikey = dikeyFovDerece * 0.5f;
            float onTaban = Mathf.Min(ARaki.Stillhouse.CanliOnKamera.Egim, 28.5f - yariDikey);
            float yanArkaTaban = Mathf.Min(0f, 18.8f - yariDikey);
            float yanPay = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(12f, 38f, Mathf.Abs(_ekYaw)));
            return Mathf.Lerp(onTaban, yanArkaTaban, yanPay) + _ekPitch;
        }
    }
}
