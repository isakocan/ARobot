using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.Controls;

namespace ARaki.Stillhouse
{
    /// <summary>
    /// Kumanda (Xbox düzeni) okuması tek yerde. PC'de de Android'de de Bluetooth kumandayla çalışır.
    ///
    /// Tuş eşlemesi:
    ///   R2 gaz (ileri), L2 geri: ne kadar basılırsa o kadar hız. İkisi birden basılıysa robot durur.
    ///   Sol çubuk: yalnız sağa/sola dönüş, ne kadar itilirse o kadar keskin.
    ///   Sağ çubuk: 360° etrafa bakma. B ya da sağ çubuğa basmak (R3): bakışı ortaya döndür.
    ///   A: KULLAN / bağlam tuşu (tamir ve yakalamada basılı tut). B: pencere açıksa onu kapatır.
    ///   X: Far. Y: Foto. LB / RB: önceki / sonraki eşya yuvası. D-pad ← ↑ →: 1. / 2. / 3. yuva.
    ///   Back (iki kare): Defter. Start (üç çizgi): Menü.
    ///
    /// Menülerde (StillhouseGezinme.cs): D-pad ya da sol çubuk seçili tuşu gezdirir, A basar, B kapatır,
    ///   sağ çubuk uzun yazıları kaydırır, Defter'de LB / RB sekme değiştirir, ses çubuğunda sağ/sol sesi ayarlar.
    ///
    /// Güvenlik: kumanda yoksa ya da Bluetooth koparsa her şey sıfır / false döner, robot durur.
    /// Ölü bölgeler çubuğun ortaya tam dönmemesinden (kayma) gelen küçük hareketleri sıfır sayar.
    /// </summary>
    public static class OyunGirdisi
    {
        // ---- ayarlanabilir değerler (denemede gerekirse yalnız bunlar değişir)
        /// <summary>Sol çubuk dönüşünde bunun altı sıfır sayılır (0..1).</summary>
        public const float DonusOluBolge = 0.10f;
        /// <summary>Sağ çubuk bakışında bunun altı sıfır sayılır (0..1).</summary>
        public const float BakisOluBolge = 0.12f;
        /// <summary>R2 / L2 tetiklerinde bunun altı sıfır sayılır (0..1).</summary>
        public const float TetikOluBolge = 0.05f;
        /// <summary>1 = düz orantı. Büyüdükçe çubuğun ortasında daha ince dönüş, uçta yine tam dönüş.</summary>
        public const float DonusEgrisi = 1.3f;
        /// <summary>Sağ çubuk tam itilince saniyede kaç derece sağa/sola bakılır.</summary>
        public const float BakisYawHizi = 150f;
        /// <summary>Sağ çubuk tam itilince saniyede kaç derece yukarı/aşağı bakılır.</summary>
        public const float BakisPitchHizi = 90f;

        /// <summary>Sağ çubukta küçük itişte ince, sonuna kadar itişte hızlı bakış.</summary>
        public const float BakisEgrisi = 1.5f;

        static Gamepad Pad => Gamepad.current;

        /// <summary>Bu kare kumandanın herhangi bir tuşu ya da çubuğu kullanıldı mı?</summary>
        public static bool Oynandi => Pad != null && (Surus() != Vector2.zero || Bakis() != Vector2.zero || KullanBasti || KapatBasti || FarBasti || FotoBasti || DefterBasti || MenuBasti || YuvaAdimi != 0 || YuvaSecimi >= 0);

        /// <summary>Bir kumanda bağlı mı?</summary>
        public static bool Bagli => Gamepad.current != null;

        /// <summary>Ölü bölgeyi çıkarıp kalan aralığı yeniden 0..1'e yayar, işareti korur.</summary>
        static float Olcekle(float v, float olu, float egri = 1f)
        {
            float a = Mathf.Abs(v);
            if (a <= olu) return 0f;
            return Mathf.Sign(v) * Mathf.Pow(Mathf.Clamp01((a - olu) / (1f - olu)), egri);
        }

        /// <summary>
        /// Sürüş: x = dönüş (-1 sol, +1 sağ), y = ileri (+) / geri (-).
        /// Değerler kumandadan ham okunur, ölü bölgeyi yalnız biz uygularız (Unity'nin varsayılanı daha geniş).
        /// </summary>
        public static Vector2 Surus()
        {
            var p = Pad;
            if (p == null) return Vector2.zero;
            float gaz = Olcekle(p.rightTrigger.ReadUnprocessedValue(), TetikOluBolge);
            float geri = Olcekle(p.leftTrigger.ReadUnprocessedValue(), TetikOluBolge);
            if (gaz > 0f && geri > 0f) return Vector2.zero; // iki tetik birden: dur
            float donus = Olcekle(p.leftStick.ReadUnprocessedValue().x, DonusOluBolge, DonusEgrisi);
            return new Vector2(Mathf.Clamp(donus, -1f, 1f), Mathf.Clamp(gaz - geri, -1f, 1f));
        }

        /// <summary>Sağ çubuk: x sağa (+), y yukarı (+). Yuvarlak ölü bölge, sonra 0..1 orantılı.</summary>
        public static Vector2 Bakis()
        {
            var p = Pad;
            if (p == null) return Vector2.zero;
            var v = p.rightStick.ReadUnprocessedValue();
            float m = v.magnitude;
            if (m <= BakisOluBolge) return Vector2.zero;
            return v / m * Mathf.Pow(Mathf.Clamp01((m - BakisOluBolge) / (1f - BakisOluBolge)), BakisEgrisi);
        }

        static bool Bas(ButtonControl b) => b != null && b.wasPressedThisFrame;

        public static bool KullanBasti => Pad != null && Bas(Pad.buttonSouth);
        public static bool KullanBasili => Pad != null && Pad.buttonSouth.isPressed;
        public static bool KapatBasti => Pad != null && Bas(Pad.buttonEast);
        public static bool FarBasti => Pad != null && Bas(Pad.buttonWest);
        public static bool FotoBasti => Pad != null && Bas(Pad.buttonNorth);
        public static bool OrtayaDonBasti => Pad != null && (Bas(Pad.rightStickButton) || Bas(Pad.buttonEast));
        public static bool DefterBasti => Pad != null && Bas(Pad.selectButton);
        public static bool MenuBasti => Pad != null && Bas(Pad.startButton);

        /// <summary>LB = -1 (önceki yuva), RB = +1 (sonraki yuva), yoksa 0.</summary>
        public static int YuvaAdimi
        {
            get
            {
                var p = Pad;
                if (p == null) return 0;
                if (Bas(p.rightShoulder)) return 1;
                if (Bas(p.leftShoulder)) return -1;
                return 0;
            }
        }

        /// <summary>D-pad ← = 0, ↑ = 1, → = 2 (doğrudan yuva seçimi), yoksa -1.</summary>
        public static int YuvaSecimi
        {
            get
            {
                var p = Pad;
                if (p == null) return -1;
                if (Bas(p.dpad.left)) return 0;
                if (Bas(p.dpad.up)) return 1;
                if (Bas(p.dpad.right)) return 2;
                return -1;
            }
        }

        // ---- menüde gezinme (D-pad ya da sol çubuk, basılı tutunca tekrarlar)
        const float GezinmeEsik = 0.5f;      // sol çubuk bu kadar itilince yön sayılır
        const float GezinmeIlkBekleme = 0.35f;
        const float GezinmeTekrar = 0.12f;
        static Vector2Int _gezYon;
        static float _gezSonraki;

        /// <summary>
        /// Menüde bu kare hangi yöne gidilecek: x sağ (+) / sol (-), y yukarı (+) / aşağı (-), yoksa (0,0).
        /// Basılı tutunca kısa bir beklemeden sonra tekrarlar. Her kare yalnız bir kez çağrılmalı.
        /// </summary>
        public static Vector2Int GezinmeYonu()
        {
            var p = Pad;
            if (p == null) { _gezYon = Vector2Int.zero; return Vector2Int.zero; }
            var d = p.dpad.ReadValue();
            var s = p.leftStick.ReadUnprocessedValue();
            if (d.sqrMagnitude < 0.25f) d = s;
            var yon = Vector2Int.zero;
            if (Mathf.Abs(d.x) >= GezinmeEsik || Mathf.Abs(d.y) >= GezinmeEsik)
            {
                if (Mathf.Abs(d.x) > Mathf.Abs(d.y)) yon.x = d.x > 0f ? 1 : -1;
                else yon.y = d.y > 0f ? 1 : -1;
            }
            if (yon == Vector2Int.zero) { _gezYon = yon; return yon; }
            float t = Time.unscaledTime;
            if (yon != _gezYon) { _gezYon = yon; _gezSonraki = t + GezinmeIlkBekleme; return yon; }
            if (t >= _gezSonraki) { _gezSonraki = t + GezinmeTekrar; return yon; }
            return Vector2Int.zero;
        }

        // ---- titreşim (PC'de Xbox kumandada çalışır; Android'de Bluetooth kumandada çoğu zaman desteklenmez, zararsız)
        static float _titresimBitis;
        static bool _titriyor;

        /// <summary>dusuk: sol (ağır) motor, yuksek: sağ (ince) motor, 0..1. sure: saniye.</summary>
        public static void Titret(float dusuk, float yuksek, float sure)
        {
            var p = Pad;
            if (p == null) return;
            p.SetMotorSpeeds(Mathf.Clamp01(dusuk), Mathf.Clamp01(yuksek));
            _titresimBitis = Time.unscaledTime + sure;
            _titriyor = true;
        }

        /// <summary>Her kare bir kez çağrılır: süresi dolan titreşimi durdurur.</summary>
        public static void Guncelle()
        {
            if (_titriyor && Time.unscaledTime >= _titresimBitis) TitresimiDurdur();
        }

        public static void TitresimiDurdur()
        {
            _titriyor = false;
            InputSystem.ResetHaptics();
        }
    }
}
