using UnityEngine;

namespace HizliOyun
{
    /// <summary>
    /// Oyuncunun gözü. Robotun pozu saniyede 15 kez gelir, göz ekranın her karesinde akar.
    /// Hız yalnız ölçülen son dört pozdan bulunur, motor komutu hiç kullanılmaz.
    /// Bakış robotun burnuna değil pistin yönüne bağlıdır: robotun yalpası ve yerinde dönüşü ekrana geçmez.
    /// </summary>
    public sealed class Goz
    {
        public float KonumSure = Ayarlar.GozKonum, BakisSure = Ayarlar.GozBakis, Ileri = Ayarlar.GozIleri, YanPay = Ayarlar.GozYan, EnCok = Ayarlar.GozAyrilma, EnCokSurdur = 0.10f, HizEnCok = 0.6f, DonusEnCok = 120f;

        readonly (float t, Vector2 yer, float yaw)[] _g = new (float, Vector2, float)[4];
        int _n;
        float _yonGec, _t, _donus, _robotHiz, _bakisHiz;
        Vector2 _hiz, _yerHiz;

        /// <summary>Kameranın şu anki yeri (x, z).</summary>
        public Vector2 Konum { get; private set; }
        /// <summary>Kameranın baktığı yön, derece.</summary>
        public float Yaw { get; private set; }
        /// <summary>Robotun yumuşatılmış burun yönü, derece. Gövde ekranda buna göre döner.</summary>
        public float RobotYaw { get; private set; }

        /// <summary>Video çekiminde göz plandaki yere doğrudan konur.</summary>
        public void Koy(Vector2 yer, float yaw, float robotYaw) { Konum = yer; Yaw = yaw; RobotYaw = robotYaw; }

        public void Sifirla() { _n = 0; _hiz = _yerHiz = Vector2.zero; _donus = _robotHiz = _bakisHiz = 0f; }

        /// <summary>Yeni ölçülen poz. Her pozda bir kez çağrılır.</summary>
        public void Poz(Vector2 yer, float yaw)
        {
            if (_n > 0) yaw = _g[0].yaw + Mathf.DeltaAngle(_g[0].yaw, yaw);
            for (int i = 3; i > 0; i--) _g[i] = _g[i - 1];
            _g[0] = (_t, yer, yaw);
            _n = Mathf.Min(4, _n + 1);
            if (_n == 1) { Konum = yer; RobotYaw = Yaw = yaw; return; }
            int e = _n - 1;
            float d = Mathf.Max(0.05f, _g[0].t - _g[e].t);
            // işaret değişince konum birkaç santim atlar, bu atlama hız sanılmasın
            _hiz = Vector2.ClampMagnitude((yer - _g[e].yer) / d, HizEnCok);
            _donus = Mathf.Clamp((yaw - _g[e].yaw) / d, -DonusEnCok, DonusEnCok);
        }

        /// <param name="pist">null ise (keşif turu) bakış robotun yumuşatılmış yönüdür</param>
        /// <param name="s">robotun pistteki yeri</param>
        /// <param name="yan">robotun pistteki yan yeri</param>
        /// <param name="yon">keşifte oyuncunun çubukla çevirdiği yön: ekran robotu beklemeden o yöne bakar</param>
        /// <param name="ekYaw">yakalama oyununda yaratığa dönüş, derece</param>
        public void Guncelle(float dt, Pist pist, float s, float yan, float ekYaw = 0f, float? yon = null)
        {
            _t += dt;
            if (_n == 0 || dt <= 0f) return;
            float yas = Mathf.Min(_t - _g[0].t, EnCokSurdur);
            Konum = Vector2.SmoothDamp(Konum, _g[0].yer + _hiz * yas, ref _yerHiz, KonumSure, 99f, dt);
            RobotYaw = Mathf.SmoothDamp(RobotYaw, _g[0].yaw + _donus * yas, ref _robotHiz, KonumSure, 9999f, dt);
            float hedef = RobotYaw;
            if (pist != null)
            {
                s += Vector2.Dot(Konum - _g[0].yer, pist.Teget[pist.Sar(Mathf.FloorToInt(s / pist.Adim))]);   // göz pozun biraz ilerisindedir
                var ile = pist.Yer(s + Ileri, yan * YanPay) - Konum;
                hedef += Mathf.Clamp(Mathf.DeltaAngle(RobotYaw, Mathf.Atan2(ile.x, ile.y) * Mathf.Rad2Deg) + ekYaw, -EnCok, EnCok);
            }
            if (pist == null && yon.HasValue) hedef = yon.Value;
            _yonGec = Mathf.MoveTowards(_yonGec, pist == null && yon.HasValue ? 1f : 0f, dt * 2f);      // GAZ bırakılınca bakış robota yumuşak döner
            Yaw = Mathf.SmoothDamp(Yaw, Yaw + Mathf.DeltaAngle(Yaw, hedef), ref _bakisHiz, Mathf.Lerp(BakisSure, 0.09f, _yonGec), 9999f, dt);
        }
    }
}
