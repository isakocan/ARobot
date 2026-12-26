using System.Collections.Generic;
using UnityEngine;

namespace HizliOyun
{
    public enum KesifDurumu { Kapi, GeriSayim, Surus, Hazir, Red }

    /// <summary>
    /// Keşif turu: pist yokken ilk oyuncu odada bir tur atar, geçtiği yol pist olur. Robot yalnız GAZ basılıyken hareket eder.
    /// Ekran bilmez, zamanı dışarıdan alır.
    /// </summary>
    public sealed class Kesif
    {
        readonly ISurusKaynagi _k;
        readonly DonusTablosu _tablo;
        int _pozNo = -1;
        float _sure, _enYakin, _durma, _onKapali;
        bool _basladi, _yerlesti, _secildi, _uzaklas;
        int _araBas;

        public KesifDurumu Durum { get; private set; }
        public Vector2 KapiYer { get; private set; }
        public float KapiYaw { get; private set; }
        public readonly List<Vector2> Yol = new List<Vector2>();
        public float Boy { get; private set; }
        public bool KapiyaDon => Durum == KesifDurumu.Surus && (Boy >= Ayarlar.PistEnKisa || GeriDonuyor);
        /// <summary>Oyuncu gittiği yoldan geri geliyor: tek çizgi düz pist olacak.</summary>
        public bool GeriDonuyor { get; private set; }
        public string Duraklama { get; private set; }
        public string Hata { get; private set; } = "";
        /// <summary>Kapıya dönüldü ama pist olmadı: çizilen yol silinmez, oyuncu sürmeye devam eder.</summary>
        public int Uyari { get; private set; }
        public Pist Pist { get; private set; }
        public int GeriSayi => Mathf.CeilToInt(_sure);
        public float DurumYasi { get; private set; }

        public Kesif(ISurusKaynagi k, DonusTablosu tablo) { _k = k; _tablo = tablo; _k.KesifBasla(); Bastan(); }
        /// <summary>Kapının yeri belli mi (konum geldi mi).</summary>
        public bool KapiVar => _yerlesti;
        /// <summary>Kapı robotun önünde onunla gezer, oyuncu başlangıç yerini seçiyor.</summary>
        public bool SecimBekliyor => Durum == KesifDurumu.Kapi && _yerlesti && !_secildi;
        /// <summary>Kapı o anki yerine oturur, geri sayım başlar.</summary>
        public void BuradanBasla() { if (SecimBekliyor && _k.KonumVar) _secildi = true; }

        void Gec(KesifDurumu d) { Durum = d; DurumYasi = 0f; }

        /// <summary>Her şey baştan: öğrenilen işaretler de silinir (işaretler az ya da yanlış okunduysa).</summary>
        public void TamBastan() { _k.KesifBasla(); _pozNo = -1; Bastan(); }

        /// <summary>Kapıyı robotun önüne yeniden kurar.</summary>
        public void Bastan()
        {
            Yerles();
            Yol.Clear(); Boy = 0f; GeriDonuyor = false; _basladi = false; _secildi = false; _enYakin = float.MaxValue; _durma = 0f; Pist = null; _uzaklas = false; _araBas = 0; Hata = ""; Uyari = 0; SurusSifirla();
            _sure = Ayarlar.GeriSayim;
            Gec(KesifDurumu.Kapi);
        }

        void Yerles()
        {
            _yerlesti = _k.KonumVar;
            float a = _k.YawDerece * Mathf.Deg2Rad;
            KapiYaw = _k.YawDerece;
            KapiYer = _k.Konum + new Vector2(Mathf.Sin(a), Mathf.Cos(a)) * Ayarlar.KapiUzak;
        }

        float _kayip, _zaman, _donus;
        public void Guncelle(float dt, Girdi g)
        {
            _k.Guncelle(dt);
            DurumYasi += dt; _zaman += dt;
            _onKapali = _k.OnKapali ? _onKapali + dt : 0f;
            Duraklama = !_k.Hazir ? "Robot bağlantısı zayıf" : !_k.KonumVar ? _k.IsaretIpucu : _onKapali > Ayarlar.OnKapaliSure ? "Önün kapalı, yana dön" : null;
            bool kopuk = !_k.Hazir || !_k.KonumVar;
            if (!kopuk)
            {
                if (!_yerlesti) { Yerles(); DurumYasi = 0f; }
                if (Durum == KesifDurumu.Kapi && !_secildi) Yerles();       // kapı oyuncu seçene kadar robotun önünde gezer
                else if (Durum == KesifDurumu.Kapi) Gec(KesifDurumu.GeriSayim);
                else if (Durum == KesifDurumu.GeriSayim && (_sure -= dt) <= 0f) Gec(KesifDurumu.Surus);
            }
            if (_k.KonumVar && _k.PozNo != _pozNo) { _pozNo = _k.PozNo; _tablo.Izle(_zaman, _k.YawDerece, _donus); if (Durum == KesifDurumu.Surus) Isle(); }
            if (Durum == KesifDurumu.Surus) _durma = g.Gaz ? 0f : _durma + dt;
            if (KapiyaDon && !_uzaklas && _durma > 1f && Vector2.Distance(_k.Konum, Yol[0]) < Ayarlar.PistKapanma) Kapat();

            _kayip = _k.KonumVar ? _k.KonumYasi : _kayip + dt;
            if (_k.Hazir && _kayip > ElleSurus.Bekle && g.Gaz) { SurusSifirla(); ElleSurus.Sur(_k, g.Cubuk); return; }      // işareti bulana kadar elle çevir
            bool surer = Durum == KesifDurumu.Surus || (Durum == KesifDurumu.Kapi && !_secildi);
            if (kopuk || !g.Gaz || !surer) { SurusSifirla(); _k.Durdur(); return; }
            _donus = Mathf.MoveTowards(_donus, DonusIste(Mathf.Clamp(g.Cubuk, -1f, 1f), dt), Ayarlar.KesifDonusIvme * dt);
            _verilen.Enqueue((_zaman, _donus * dt));
            float v = Mathf.Lerp(Ayarlar.KesifHiz, Ayarlar.KesifDarHiz, Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.1f, 0.9f, Mathf.Abs(_donus) / Ayarlar.KesifDonus)));
            if (_k.OnKapali) v = 0f;
            float d = _tablo.Fark(_donus), sol = v + d * 0.5f, sag = v - d * 0.5f, f = Mathf.Max(0f, Mathf.Max(sol, sag) - Ayarlar.TekerEnCok);
            _k.Teker(sol - f, sag - f);
        }

        readonly Queue<(float t, float a)> _verilen = new Queue<(float, float)>();
        /// <summary>Oyuncunun çubukla çevirdiği yön (derece). Ekran buna bakar, robot buna döner.</summary>
        public float Yon { get; private set; }
        public bool YonVar { get; private set; }
        void SurusSifirla() { _donus = 0f; YonVar = false; _verilen.Clear(); }

        /// <summary>
        /// Çubuk yönü çevirir, ekran o an döner (360 derece görüntü her yöne çevrilebilir), robot o yöne kendisi yetişir ve çubuk bırakılınca yönü tutar.
        /// Görüntü ~0,24 sn geç geldiği için yoldaki dönüş de hesaba katılır. Eskiden bırakınca 20-44 derece daha dönüyordu (25 Ara telefon kaydı).
        /// Kapıya yaklaşınca elini çeken oyuncuyu kapıya götürür.
        /// </summary>
        float DonusIste(float c, float dt)
        {
            while (_verilen.Count > 0 && _zaman - _verilen.Peek().t > Ayarlar.KesifGecikme) _verilen.Dequeue();
            float yolda = 0f; foreach (var q in _verilen) yolda += q.a;
            float simdi = _k.YawDerece + yolda * Mathf.Rad2Deg;
            if (!YonVar) { YonVar = true; Yon = simdi; }
            if (Mathf.Abs(c) > 0.06f) Yon += c * Ayarlar.KesifCubuk * dt;
            else if (KapiyaDon && !_uzaklas)
            {
                var f = Yol[0] - _k.Konum; float a = Mathf.Atan2(f.x, f.y) * Mathf.Rad2Deg;
                if (f.magnitude < Ayarlar.KapiCekim && f.magnitude > 0.25f && Mathf.Abs(Mathf.DeltaAngle(Yon, a)) < 75f) Yon = Mathf.MoveTowardsAngle(Yon, a, 40f * dt);
            }
            float e = Mathf.Clamp(Mathf.DeltaAngle(simdi, Yon), -Ayarlar.KesifYonEnCok, Ayarlar.KesifYonEnCok);
            Yon = simdi + e;
            return Mathf.Abs(e) < 1.5f ? 0f : Mathf.Clamp(e * Mathf.Deg2Rad * Ayarlar.KesifYonGuc, -Ayarlar.KesifDonus, Ayarlar.KesifDonus);
        }

        void Isle()
        {
            var p = _k.Konum;
            if (!_basladi)
            {
                // Yol kapının altından başlar: çizgi kapının olduğu yer olur
                float a = KapiYaw * Mathf.Deg2Rad;
                if (Vector2.Dot(p - KapiYer, new Vector2(Mathf.Sin(a), Mathf.Cos(a))) < -0.03f && Vector2.Distance(p, KapiYer) < 1f) return;
                _basladi = true; Yol.Add(p);
                return;
            }
            float m = Vector2.Distance(p, Yol[Yol.Count - 1]);
            if (m < Ayarlar.PistAdim) return;
            Yol.Add(p); Boy += m;
            GeriDonuyor = DuzPist.GeriDonuyor(Yol);
            if (Boy < Ayarlar.PistEnKisa && !GeriDonuyor) return;
            float u = Vector2.Distance(p, Yol[0]);
            if (_uzaklas) { if (u > Ayarlar.PistKapanma + 0.1f) _uzaklas = false; else return; }
            if (u < Ayarlar.PistKapanma) _enYakin = Mathf.Min(_enYakin, u);
            if (_enYakin < Ayarlar.PistKapanma && u > _enYakin + 0.08f) Kapat();       // en yakın yeri geçti
            else if (Boy > Ayarlar.PistEnUzun + 3f) Reddet("Yol çok uzadı, kapıya dön");
        }

        void Kapat()
        {
            var p = PistCikarici.Cikar(Yol, out string hata, _araBas);
            if (p == null) { Hata = hata; Uyari++; _uzaklas = true; _enYakin = float.MaxValue; _araBas = Yol.Count; return; }
            Pist = p; Gec(KesifDurumu.Hazir);
        }

        void Reddet(string hata) { Hata = hata; Gec(KesifDurumu.Red); }
    }

    /// <summary>Denemede keşif turunu insan gibi çizer: verilen kapalı yolu çubukla izler.</summary>
    public sealed class KesifOyuncusu
    {
        readonly List<Vector2> _yol; int _i;
        public KesifOyuncusu(List<Vector2> yol) { _yol = yol; }

        public Girdi Karar(ISurusKaynagi k, Kesif kesif = null)
        {
            int n = _yol.Count, en = _i; float e = float.MaxValue;
            for (int j = 0; j < 60; j++) { float m = (_yol[(_i + j) % n] - k.Konum).sqrMagnitude; if (m < e) { e = m; en = _i + j; } }
            _i = en;
            var f = _yol[(en + 18) % n] - k.Konum;        // ~35 cm ileri
            float a = Mathf.DeltaAngle(kesif != null && kesif.YonVar ? kesif.Yon : k.YawDerece, Mathf.Atan2(f.x, f.y) * Mathf.Rad2Deg);
            return new Girdi { Gaz = true, Cubuk = Mathf.Clamp(a / 35f, -1f, 1f) };
        }

        /// <summary>Robotun kapının gerisinde duracağı yer ve yön.</summary>
        public static (Vector2 yer, float yaw) Baslangic(List<Vector2> yol)
        {
            var d = (yol[10] - yol[0]).normalized;
            return (yol[0] - d * Ayarlar.KapiUzak, Mathf.Atan2(d.x, d.y) * Mathf.Rad2Deg);
        }
    }
}
