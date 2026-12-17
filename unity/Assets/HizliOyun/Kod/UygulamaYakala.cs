using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;

namespace HizliOyun
{
    /// <summary>Yakalama oyunu ve ısınma turu.</summary>
    public sealed partial class Uygulama
    {
        YakalaOyunu _yakala;
        YakalaEkrani _yakalaEkran;
        readonly List<AvGorsel> _av = new List<AvGorsel>();
        float _yakalaBakis, _yakalaBakisHiz, _yakalaSon;
        Action _isinmaBitti;

        OtoPilot YakalaOto => _yakala?.Oto;
        float YakalaBakis => _yakalaBakis;
        Kumanda YakalaKumandasi => _yakalaEkran != null ? _yakalaEkran.Kumanda : null;

        void YakalaTemizle()
        {
            if (_yakalaEkran != null) _yakalaEkran.Kumanda.Sil();
            foreach (var a in _av) if (a != null) Destroy(a.gameObject);
            _av.Clear(); _yakala = null; _yakalaEkran = null; _yakalaBakis = 0f;
        }

        void YakalaBaslat()
        {
            _ekranlar.Kapat(); DunyaTemizle();
            if (_nesneler != null) { Destroy(_nesneler.gameObject); _nesneler = null; }      // altın ve engel yok, yalnız yol
            Ac(Ekran.Yakala);
            Ayarlar.ArkaAyarla(true);
            _yakala = new YakalaOyunu(_pist, _kaynak, _donus);
            if (_robot != null) _yakala.Acik = q => derinlik.CanliDerinlikAcikMi(new Vector3(q.x, 0f, q.y), 0.14f);
            _yakala.Oldu += AvOlayi;
            _yakalaEkran = YakalaEkrani.Kur(varliklar, false);
            _govde = Govde.Kur(varliklar, kamera, _kisi.takili);
            _efekt.Korna = _kisi.takili.korna;
            _efekt.Ses.Muzik(varliklar.muzikYakala, Ayarlar.MuzikKisik);
            _yakalaSon = 0f;
        }

        /// <summary>Ekip için yavaş tek tur: robot pisti gezer, işaretler yeniden öğrenilir.</summary>
        void IsinmaBaslat(Action bitti)
        {
            _ekranlar.Kapat(); DunyaTemizle();
            Ac(Ekran.Yakala);
            if (_nesneler != null) { Destroy(_nesneler.gameObject); _nesneler = null; }
            _yakala = new YakalaOyunu(_pist, _kaynak, _donus, true);
            _yakalaEkran = YakalaEkrani.Kur(varliklar, true);
            _govde = Govde.Kur(varliklar, kamera, new Takili());
            _isinmaBitti = bitti; _yakalaSon = 0f;
        }

        void AvOlayi(Olay o, Av a, int deger)
        {
            if (o == Olay.YaratikCikti) _av.Add(AvGorsel.Kur(varliklar, a));
            var k = _yakalaEkran.Kumanda;
            Vector3 yer = kamera.transform.position + kamera.transform.forward * 0.5f;
            if (a != null) { var q = _pist.Yer(a.S, a.D); yer = new Vector3(q.x, a.Y + (o == Olay.YaratikCikti ? 0.03f : 0.11f), q.y); }
            _efekt.Ver(o, yer, o == Olay.Bitis ? 2f : deger);
            var e = kamera.WorldToScreenPoint(yer);
            switch (o)
            {
                case Olay.Tik: k.Mesaj(deger.ToString(), 0.95f, Color.white, 1.5f); break;
                case Olay.Basla: k.Mesaj("YAKALA!", 0.9f, Ayarlar.Altin); _efekt.Ses.Muzik(varliklar.muzikYakala, Ayarlar.MuzikSes); break;
                case Olay.SonTur: k.Mesaj("ÇILGIN 15 SANİYE", 1.3f, Ayarlar.Altin, 0.7f); _efekt.Ses.Muzik(varliklar.muzikYakala, Ayarlar.MuzikSes, 1.1f); break;
                case Olay.Yakalandi: _yakalaEkran.Ucan("+" + deger, e, Ayarlar.Altin); break;
                case Olay.Mukemmel: _yakalaEkran.Ucan("MÜKEMMEL +" + deger, e, Ayarlar.RakipRengi); break;
                case Olay.Kacti: if (a.Durum != AvDurumu.Gidiyor) _yakalaEkran.Ucan("KAÇTI", e, Color.white); break;
                case Olay.Carpisma: _yakalaEkran.Ucan("BİR DAHA!", e, Color.white); break;
                case Olay.Bitis: k.Mesaj("SÜRE DOLDU", 1.5f, Ayarlar.Altin, 0.8f); break;
            }
        }

        void YakalaGuncelle(float dt)
        {
            _yakala.Guncelle(dt, _girdi.Gaz);
            if (!_yakala.Isinma && _deneme == null && !_karartma.Suruyor)
            {
                foreach (var p in _yakalaEkran.Kumanda.Dokunus) Dokun(p);
                if (Gamepad.current != null && Gamepad.current.buttonSouth.wasPressedThisFrame) { var e = EnYakinAv(); if (e != null) At(e); }
            }
            if (!_yakala.Bitti || (_yakalaSon += dt) < (_yakala.Isinma ? 0.2f : 1.8f) || _karartma.Suruyor) return;
            if (_yakala.Isinma) { var f = _isinmaBitti; _isinmaBitti = null; if (f != null) Gec(f); }
            else YakalaSonucu();
        }

        /// <summary>Yaratığın ekrandaki dairesinin 1,4 katı içine dokunmak yeter. Birden çoksa en yakını.</summary>
        void Dokun(Vector2 ekran)
        {
            AvGorsel iyi = null; float en = 1f;
            foreach (var g in _av)
            {
                if (g.Av.Durum > AvDurumu.Var) continue;
                var p = kamera.WorldToScreenPoint(g.Merkez);
                if (p.z < 0.1f) continue;
                float r = Ayarlar.YaratikBoyu * 0.5f / p.z * Screen.height * 0.5f / Mathf.Tan(kamera.fieldOfView * 0.5f * Mathf.Deg2Rad);
                float u = Vector2.Distance(ekran, p) / Mathf.Max(r * 1.4f, Screen.height * 0.05f);
                if (u < en) { en = u; iyi = g; }
            }
            if (iyi != null) At(iyi);
        }

        void At(AvGorsel g) => _yakala.At(g.Av, Vector3.Distance(g.Merkez, kamera.transform.position));

        AvGorsel EnYakinAv()
        {
            AvGorsel iyi = null; float en = float.MaxValue;
            foreach (var g in _av)
            {
                if (g.Av.Durum > AvDurumu.Var) continue;
                float u = g.Av.S - _yakala.Oto.S;
                if (u > -0.1f && u < en) { en = u; iyi = g; }
            }
            return iyi;
        }

        void YakalaCiz(float dt)
        {
            if (_yakala == null) return;
            for (int i = _av.Count - 1; i >= 0; i--)
            {
                var g = _av[i];
                if (g.Av.Durum == AvDurumu.Bitti) { Destroy(g.gameObject); _av.RemoveAt(i); continue; }
                var q = _pist.Yer(g.Av.S, g.Av.D);
                g.Guncelle(_pist, kamera, PistNesneleri.Uzak(new Vector3(q.x, 0f, q.y), kamera.transform.position) * (_gorunur != null ? _gorunur.Deger(g.Av.S) : 1f), dt);
            }
            // bakış en yakın yaratığa yumuşakça döner, en çok 25 derece
            float hedef = 0f; var yakin = EnYakinAv();
            if (yakin != null && !_yakala.Bitti)
            {
                var f = new Vector2(yakin.Merkez.x, yakin.Merkez.z) - _goz.Konum; var y = _pist.Yer(_yakala.Oto.S + Ayarlar.GozIleri, 0f) - _goz.Konum;
                hedef = Mathf.Clamp(Mathf.DeltaAngle(Mathf.Atan2(y.x, y.y) * Mathf.Rad2Deg, Mathf.Atan2(f.x, f.y) * Mathf.Rad2Deg), -Ayarlar.AvBakis, Ayarlar.AvBakis);
            }
            _yakalaBakis = Mathf.SmoothDamp(_yakalaBakis, hedef, ref _yakalaBakisHiz, 0.4f, 60f, dt);
            _govde.Guncelle(0f, Mathf.DeltaAngle(_goz.Yaw, _goz.RobotYaw), _kaynak.Hiz, false, 0f, dt);
            _efekt.Ses.Motor(_yakala.Basladi, Mathf.Clamp01(_kaynak.Hiz / Ayarlar.HizNormal) * 0.6f, false, 0f);
            _yakalaEkran.Guncelle(_yakala, _girdi, _av, kamera, dt);
        }

        void YakalaSonucu()
        {
            Ac(Ekran.Sonuc);
            _kisi.para += _yakala.Para; _kisi.yaris++;
            foreach (var t in _yakala.Yakalananlar) if (!_kisi.yakalanan.Contains(t.Model)) _kisi.yakalanan.Add(t.Model);
            _kayit.YakalaEkle(_kisi.ad, _yakala.Para, _yakala.Yakalananlar.Count);
            _kayit.KisileriYaz();
            _efekt.Ses.Muzik(varliklar.muzikMenu, Ayarlar.MuzikSes);
            var l = new List<AvTuru>(_yakala.Yakalananlar); int para = _yakala.Para;
            DunyaTemizle();
            _ekranlar.YakalaSonuc(l, para, _kayit.YakalaSkorlari(3), _ => _efekt.Ver(Olay.Altin, Vector3.down * 5f), () => Gec(() => OdulGoster(YakalaBaslat)));
        }
    }
}
