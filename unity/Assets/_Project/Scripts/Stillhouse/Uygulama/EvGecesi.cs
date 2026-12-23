using UnityEngine;

namespace ARaki.Stillhouse
{
    /// <summary>
    /// Evin o geceki hâli gözle de görülür: fırtınada şimşek odayı bir an gösterir, sokaktan geçen arabanın farı duvarda
    /// kayar, uzaktan geçen tren robotu titretir, cereyan mumun alevini ve havadaki tozu yana yatırır. Yalnız karanlığı
    /// kaldırır, kamera görüntüsüne parlaklık eklemez. Varlık ortadayken başlamaz.
    /// </summary>
    public sealed partial class TurOyunu
    {
        static readonly int EvIsigiId = Shader.PropertyToID("_ARakiEvIsigi");

        /// <summary>Simülasyon evi aynı ışığı kendi lambalarıyla kurar: şimşek, araba farının yönü (dünya, derece) ve gücü.</summary>
        public float Simsek01 { get; private set; }
        public float ArabaYonu { get; private set; }
        public float Araba01 { get; private set; }

        float _simsekT = -1f, _simsekGuc, _gokBekle = -1f, _gokSes;
        float _arabaT = -1f, _arabaBas, _arabaYon;
        float _trenT = -1f;
        int _trenVurus;

        void EvGecesiSifirla()
        {
            _simsekT = _gokBekle = _arabaT = _trenT = -1f;
            Simsek01 = Araba01 = 0f;
            YerAleti.Esinti = Vector3.zero;
            Shader.SetGlobalVector(EvIsigiId, Vector4.zero);
        }

        /// <summary>Gerçek şimşek gibi: hızla çakar, bir an söner, ikinci kez daha zayıf çakıp yumuşakça kaybolur.</summary>
        static float SimsekEgrisi(float t)
        {
            if (t < 0f || t > 0.62f) return 0f;
            if (t < 0.03f) return t / 0.03f;
            if (t < 0.09f) return 1f;
            if (t < 0.15f) return Mathf.Lerp(1f, 0.25f, (t - 0.09f) / 0.06f);
            if (t < 0.20f) return Mathf.Lerp(0.25f, 0.85f, (t - 0.15f) / 0.05f);
            if (t < 0.26f) return 0.85f;
            float k = 1f - (t - 0.26f) / 0.36f;
            return 0.85f * k * k;
        }

        void SimsekCak()
        {
            _simsekT = 0f;
            _simsekGuc = 0.42f + (float)_rng.NextDouble() * 0.18f;
            _gokBekle = 0.5f + (float)_rng.NextDouble() * 1.1f;          // yakın gök hemen, uzak gök geç ve kısık gürler
            _gokSes = Mathf.Lerp(0.68f, 0.46f, (_gokBekle - 0.5f) / 1.1f);
        }

        void ArabaGec()
        {
            EvSesiCal("sart_araba", 0.42f);
            var k = Camera.main;
            _arabaBas = k != null ? k.transform.eulerAngles.y : Kaynak.Yaw;
            _arabaYon = _rng.NextDouble() < 0.5 ? -1f : 1f;
            _arabaT = 0f;
        }

        void TrenGec()
        {
            EvSesiCal("sart_tren", 0.50f);
            _trenT = 0f;
            _trenVurus = 0;
        }

        /// <summary>Geliştirici denemesi: iş dosyasını beklemeden şimşek, araba ya da tren.</summary>
        public void DenemeEvIsigi(OrtamSarti s)
        {
            if (s == OrtamSarti.Firtina) SimsekCak();
            else if (s == OrtamSarti.Sokak) ArabaGec();
            else if (s == OrtamSarti.Tren) TrenGec();
        }

        void EvIsigiGuncelle(float dt)
        {
            if (_simsekT >= 0f)
            {
                _simsekT += dt;
                Simsek01 = SimsekEgrisi(_simsekT) * _simsekGuc;
                if (_simsekT > 0.62f) { _simsekT = -1f; Simsek01 = 0f; }
            }
            if (_gokBekle > 0f && (_gokBekle -= dt) <= 0f) EvSesiCal("sart_gok", _gokSes);

            // Geçen araba: sesin en yakın olduğu 2,2. saniyenin iki yanında ışık duvarda bir uçtan öbürüne kayar
            float guc = 0f, x = 0.5f;
            if (_arabaT >= 0f)
            {
                _arabaT += dt;
                float t = (_arabaT - 1.1f) / 2.2f;
                if (t > 1f) _arabaT = -1f;
                else if (t > 0f)
                {
                    ArabaYonu = _arabaBas + _arabaYon * Mathf.Lerp(-58f, 58f, Mathf.SmoothStep(0f, 1f, t));
                    guc = 0.30f * Mathf.Sin(Mathf.PI * t);
                }
            }
            Araba01 = guc;
            var kam = Camera.main;
            if (guc > 0f && kam != null)
            {
                float fark = Mathf.DeltaAngle(kam.transform.eulerAngles.y, ArabaYonu);
                if (Mathf.Abs(fark) < 80f) x = 0.5f + 0.5f * Mathf.Tan(fark * Mathf.Deg2Rad) / (Mathf.Tan(kam.fieldOfView * 0.5f * Mathf.Deg2Rad) * kam.aspect);
                else guc = 0f;   // ışık arkadaki duvarda
            }

            if (_trenT >= 0f)
            {
                _trenT += dt;
                float d = (_trenT - 3.9f) / 1.5f;
                Sarsinti = Mathf.Max(Sarsinti, 0.10f * Mathf.Exp(-d * d));   // 0,15'i geçmez: üstü farı titretir
                if (_trenVurus < 3 && _trenT > 3.0f + _trenVurus * 0.9f) { _trenVurus++; Titresim?.Invoke(0.16f, 0.04f, 0.24f); }
                if (_trenT > 7f) _trenT = -1f;
            }

            bool cereyan = Ayar?.Dosya != null && Ayar.Dosya.Ortam == OrtamSarti.Cereyan;
            var esinti = cereyan ? new Vector3(0.16f, 0f, 0.05f) * (0.6f + 0.4f * Mathf.PerlinNoise(Time.time * 0.35f, 2f)) : Vector3.zero;
            YerAleti.Esinti = esinti;
            if (_efekt != null) _efekt.Esinti = esinti;

            Shader.SetGlobalVector(EvIsigiId, new Vector4(Simsek01, guc, x, 0.16f));
        }
    }
}
