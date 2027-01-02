using System.Collections.Generic;
using UnityEngine;

namespace HizliOyun
{
    /// <summary>
    /// Oyun işaretsizlikten durmuşken elle sürüş: çubuk yerinde döndürür, ortada yavaş ileri gider. Dönüş hızı tabloya göre verilir:
    /// eskiden teker başına 0,15 m/sn isteniyordu, motora %16 güç gidiyor ve robot kızaklı şasiyle zor dönüyordu (kullanıcı, 27 Ara). Tam çubukta artık %47.
    /// </summary>
    public static class ElleSurus
    {
        public static void Sur(ISurusKaynagi k, float cubuk, DonusTablosu tablo)
        {
            float c = Mathf.Clamp(cubuk, -1f, 1f), u = Mathf.Abs(c);
            float v = k.OnKapali ? 0f : Ayarlar.ElleHiz * Mathf.InverseLerp(0.6f, 0.15f, u);
            float d = u < 0.12f ? 0f : tablo.Fark(Mathf.Sign(c) * Mathf.Lerp(Ayarlar.ElleDonusEnAz, Ayarlar.ElleDonus, Mathf.InverseLerp(0.12f, 0.9f, u)));
            k.ElleTeker(v + d * 0.5f, v - d * 0.5f);
        }
    }

    /// <summary>
    /// İşaret uzun süre görünmezse oyunu durdurur (yarış, keşif, safari ve ısınma aynı kuralı kullanır).
    /// Dururken GAZ ve çubuk robotu yavaşça bir işarete götürür, işaret görününce kısa bir an sonra oyun kaldığı yerden sürer.
    /// </summary>
    public sealed class IsaretBekcisi
    {
        float _yas, _devam;
        /// <summary>Oyun işaretsizlikten duruyor (bulunduktan sonraki kısa bekleme dâhil).</summary>
        public bool Durdu { get; private set; }
        /// <summary>İşaret hâlâ görünmüyor: robot elle sürülebilir.</summary>
        public bool Kor { get; private set; }

        public void Guncelle(ISurusKaynagi k, float dt)
        {
            _yas = k.KonumVar ? k.KonumYasi : _yas + dt;
            Kor = _yas > (k.KonumVar ? Ayarlar.KorDur : 1f);
            if (Kor) { Durdu = true; _devam = Ayarlar.KorDevam; }
            else if (Durdu && (_devam -= dt) <= 0f) Durdu = false;
        }

        public string Yazi(ISurusKaynagi k) => !k.KonumVar ? k.IsaretIpucu : Kor ? "Oyun durdu. Robotu bir işarete çevir" : Durdu ? "İşaret bulundu" : null;
    }

    /// <summary>
    /// Pist yokken sürüş (keşif turu ve safari): çubuk yönü çevirir, ekran o an döner (360 derece görüntü her yöne çevrilebilir),
    /// robot o yöne kendisi yetişir ve çubuk bırakılınca yönü tutar. Görüntü ~0,24 sn geç geldiği için yoldaki dönüş de hesaba katılır.
    /// Eskiden bırakınca 20-44 derece daha dönüyordu (25 Ara telefon kaydı).
    /// </summary>
    public sealed class YonSurus
    {
        readonly ISurusKaynagi _k;
        readonly DonusTablosu _tablo;
        readonly Queue<(float t, float a)> _verilen = new Queue<(float, float)>();
        int _pozNo = -1;
        float _zaman, _donus;

        public YonSurus(ISurusKaynagi k, DonusTablosu tablo) { _k = k; _tablo = tablo; }

        /// <summary>Oyuncunun çevirdiği yön (derece). Ekran buna bakar, robot buna döner.</summary>
        public float Yon { get; private set; }
        public bool YonVar { get; private set; }

        /// <summary>Her karede bir kez, sürülse de sürülmese de.</summary>
        public void Izle(float dt)
        {
            _zaman += dt;
            if (!_k.KonumVar || _k.PozNo == _pozNo) return;
            _pozNo = _k.PozNo; _tablo.Izle(_zaman, _k.YawDerece, _donus);
        }

        public void Sifirla() { _donus = 0f; YonVar = false; _verilen.Clear(); }

        /// <summary>
        /// GAZ bırakıldı: robot durur ama oyuncunun baktığı yön kalır, yeniden basınca robot o yöne tamamlar. Eskiden yön siliniyor ve ekran robotun burnuna
        /// geri savruluyordu (27 Ara telefon kaydı: 16 bırakışın çoğunda 10-48 derece, "titreme, yerine oturamama").
        /// </summary>
        public void Birak() { _donus = 0f; }

        /// <summary>Yönü oyun verir (başlangıç çizgisine giriş): önce o yöne döner, yöne geldikçe ilerler.</summary>
        public void YonVer(float yon, float dt, float hiz)
        {
            float simdi = Simdi(); if (!YonVar) { YonVar = true; Yon = simdi; }
            Yon = Mathf.MoveTowardsAngle(Yon, yon, 80f * dt); float e = Mathf.Clamp(Mathf.DeltaAngle(simdi, Yon), -Ayarlar.KesifYonEnCok, Ayarlar.KesifYonEnCok); Yon = simdi + e;
            _donus = Mathf.MoveTowards(_donus, Mathf.Abs(e) < 1.5f ? 0f : Mathf.Clamp(e * Mathf.Deg2Rad * Ayarlar.KesifYonGuc, -Ayarlar.KesifDonus, Ayarlar.KesifDonus), Ayarlar.KesifDonusIvme * dt);
            if (_k.KonumYasi > Ayarlar.ZayifPozYasi) hiz = Mathf.Min(hiz, Ayarlar.ZayifPozHiz);
            Ver(hiz * Mathf.InverseLerp(42f, 14f, Mathf.Abs(Mathf.DeltaAngle(simdi, yon))), dt);
        }

        /// <param name="cekim">çubuk ortadayken yavaşça dönülecek yön (keşifte kapı)</param>
        public void Sur(float cubuk, float dt, float hiz, float darHiz, float? cekim = null)
        {
            _donus = Mathf.MoveTowards(_donus, Iste(Mathf.Clamp(cubuk, -1f, 1f), dt, cekim), Ayarlar.KesifDonusIvme * dt);
            float v = _k.KonumYasi > Ayarlar.ZayifPozYasi ? Mathf.Min(hiz, Ayarlar.ZayifPozHiz) : hiz;
            v = Mathf.Lerp(v, Mathf.Min(v, darHiz), Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.1f, 0.9f, Mathf.Abs(_donus) / Ayarlar.KesifDonus)));
            Ver(v, dt);
        }

        void Ver(float v, float dt)
        {
            _verilen.Enqueue((_zaman, _donus * dt));
            if (_k.OnKapali) v = 0f;
            float d = _tablo.Fark(_donus), sol = v + d * 0.5f, sag = v - d * 0.5f, f = Mathf.Max(0f, Mathf.Max(sol, sag) - Ayarlar.TekerEnCok);
            _k.Teker(sol - f, sag - f);
        }

        /// <summary>Robotun yolda olan dönüşü de sayılmış yönü.</summary>
        float Simdi()
        {
            while (_verilen.Count > 0 && _zaman - _verilen.Peek().t > Ayarlar.KesifGecikme) _verilen.Dequeue();
            float yolda = 0f; foreach (var q in _verilen) yolda += q.a;
            return _k.YawDerece + yolda * Mathf.Rad2Deg;
        }

        float Iste(float c, float dt, float? cekim)
        {
            float simdi = Simdi();
            if (!YonVar) { YonVar = true; Yon = simdi; }
            if (Mathf.Abs(c) > 0.06f) Yon += c * Ayarlar.KesifCubuk * dt;
            else if (cekim.HasValue && Mathf.Abs(Mathf.DeltaAngle(Yon, cekim.Value)) < 75f) Yon = Mathf.MoveTowardsAngle(Yon, cekim.Value, 40f * dt);
            float e = Mathf.Clamp(Mathf.DeltaAngle(simdi, Yon), -Ayarlar.KesifYonEnCok, Ayarlar.KesifYonEnCok);
            Yon = simdi + e;
            return Mathf.Abs(e) < 1.5f ? 0f : Mathf.Clamp(e * Mathf.Deg2Rad * Ayarlar.KesifYonGuc, -Ayarlar.KesifDonus, Ayarlar.KesifDonus);
        }
    }

    /// <summary>Görüntü takılınca son komutla dönmeye devam etmez: dönüş 0,2 sn'den sonra söner, 0,5 sn'de robot durur, görüntü gelince sürer.</summary>
    public static class KorSurus
    {
        public static void Uygula(float yas, ref float sol, ref float sag)
        {
            if (yas <= 0.2f) return;
            float v = (sol + sag) * 0.5f * Mathf.Clamp01((0.5f - yas) / 0.15f), f = (sol - sag) * 0.5f * Mathf.Clamp01((0.35f - yas) / 0.15f);
            sol = v + f; sag = v - f;
        }
    }
}
