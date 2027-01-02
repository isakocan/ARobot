using System;
using UnityEngine;

namespace HizliOyun
{
    /// <summary>
    /// Telefon titreşimi. Her olayın kendi ritmi var (kullanıcı, 26 Ara: "uygun yerlerde titreşim"). Güçlü ritim sürerken zayıfı onu kesmez.
    /// Titreşim oyun türünde istenir: dokunma türünde Samsung'un kısık dokunma ayarına takılıyor ve hiç hissedilmiyordu.
    /// </summary>
    public static class Titresim
    {
        public sealed class Ritim
        {
            public readonly long[] Sure; public readonly int[] Guc; public readonly int Onem; public readonly float Toplam;
            /// <param name="p">süre (ms), güç (0-255) çiftleri. Güç 0 ara demek.</param>
            public Ritim(int onem, params int[] p)
            {
                Onem = onem; Sure = new long[p.Length / 2]; Guc = new int[p.Length / 2];
                for (int i = 0; i < Sure.Length; i++) { Sure[i] = p[i * 2]; Guc[i] = p[i * 2 + 1]; Toplam += p[i * 2] * 0.001f; }
            }
        }

        public static readonly Ritim
            Dokunus = new Ritim(1, 12, 110), Fener = new Ritim(1, 14, 90), Cikti = new Ritim(1, 16, 70), Kilit = new Ritim(1, 12, 90), Kenar = new Ritim(1, 16, 100),
            Tik = new Ritim(2, 28, 170), Doldu = new Ritim(2, 18, 150), Carpisma = new Ritim(2, 45, 210), Atis = new Ritim(2, 10, 90, 18, 200), Kacti = new Ritim(2, 70, 70),
            Kivilcim = new Ritim(2, 22, 150, 26, 0, 30, 220), Gecti = new Ritim(3, 24, 150, 45, 0, 45, 230), Serit = new Ritim(3, 30, 90, 30, 150, 60, 220),
            Nitro = new Ritim(3, 30, 70, 30, 120, 40, 180, 130, 255), Halka = new Ritim(3, 22, 110, 35, 0, 22, 170, 35, 0, 60, 255), Kule = new Ritim(3, 25, 60, 25, 110, 25, 160, 25, 210, 60, 255),
            Tur = new Ritim(3, 40, 180, 60, 0, 40, 180), Yakalandi = new Ritim(3, 30, 140, 40, 0, 75, 255), Isaret = new Ritim(3, 20, 130, 45, 0, 40, 210),
            Mukemmel = new Ritim(4, 25, 150, 30, 0, 25, 200, 30, 0, 130, 255), Engel = new Ritim(4, 130, 255, 45, 0, 80, 150), Basla = new Ritim(4, 220, 255), Hazir = new Ritim(4, 40, 90, 40, 150, 40, 210, 160, 255),
            Durdu = new Ritim(5, 110, 200, 80, 0, 110, 200), Bulundu = new Ritim(5, 25, 130, 45, 0, 60, 230), Bitis = new Ritim(5, 90, 200, 60, 0, 90, 220, 60, 0, 280, 255);

        static readonly Ritim Motor = new Ritim(0, 260, 42);
        static float _bitis; static int _onem;

        public static void Cal(Ritim r)
        {
            float simdi = Time.unscaledTime;
            if (!Ayarlar.TitresimAcik || (simdi < _bitis && r.Onem < _onem)) return;
            _bitis = simdi + r.Toplam; _onem = r.Onem;
            Gonder(r);
        }

        /// <summary>Nitro sürerken elde hafif bir uğultu. Her karede çağrılır, başka ritim varsa susar.</summary>
        public static void Surdur(bool acik) { if (acik && Time.unscaledTime >= _bitis - 0.02f) { _bitis = 0f; Cal(Motor); } }

#if UNITY_ANDROID && !UNITY_EDITOR
        static AndroidJavaObject _titretici, _oz; static AndroidJavaClass _etki; static bool _denendi;

        static void Gonder(Ritim r)
        {
            try
            {
                if (!_denendi)
                {
                    _denendi = true;
                    using var up = new AndroidJavaClass("com.unity3d.player.UnityPlayer");
                    using var act = up.GetStatic<AndroidJavaObject>("currentActivity");
                    _titretici = act.Call<AndroidJavaObject>("getSystemService", "vibrator");
                    _etki = new AndroidJavaClass("android.os.VibrationEffect");
                    using var yap = new AndroidJavaObject("android.media.AudioAttributes$Builder");
                    using var y1 = yap.Call<AndroidJavaObject>("setUsage", 14);               // USAGE_GAME
                    using var y2 = y1.Call<AndroidJavaObject>("setContentType", 4);           // CONTENT_TYPE_SONIFICATION
                    _oz = y2.Call<AndroidJavaObject>("build");
                }
                if (_titretici == null || _oz == null) return;
                using var e = _etki.CallStatic<AndroidJavaObject>("createWaveform", r.Sure, r.Guc, -1);
                _titretici.Call("vibrate", e, _oz);
            }
            catch (Exception h) { if (_titretici != null) Debug.LogWarning("[HizliOyun] titresim yok: " + h.Message); _titretici = null; }
        }
#else
        static void Gonder(Ritim r) { }
#endif
    }
}
