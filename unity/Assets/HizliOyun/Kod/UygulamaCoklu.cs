using System;
using System.Collections.Generic;
using UnityEngine;

namespace HizliOyun
{
    /// <summary>Yerel ağ çok oyunculu akışı: oda açma, otomatik katılma, sanal misafir geçişi ve canlı konum eşitleme.</summary>
    public sealed partial class Uygulama
    {
        CokluOyun _coklu;
        bool _cokluKatilModu, _cokluMisafirSanal, _cokluOnceRobot;
        int _cokluTohum;
        DunyaTuru _cokluDunya;
        float _cokluGonderAra;
        string _cokluNot = "";
        AgYarisci[] _agRakipler;
        Takili[] _agTakili;

        bool CokluYarista => _coklu != null && _coklu.Yarista && _agRakipler != null && _agRakipler.Length > 0;

        void CokluHazirla()
        {
            _coklu = new CokluOyun(YerelAglar);
            _coklu.ListeDegisti += () => { if (_ekran == Ekran.Oda) OdaGoster(); };
            _coklu.YarisBasla += (tohum, dunya, tur) => CokluYarisBaslat(tohum, (DunyaTuru)dunya);
            _coklu.KonumGeldi += (id, s, d, hiz, nitro, yildiz, takla, ucusT) =>
            {
                if (_oyun == null || !_oyun.Coklu) return;
                foreach (var y in _oyun.Herkes)
                {
                    if (y is AgYarisci ag && ag.Id == id)
                    {
                        ag.PaketAl(s, d, hiz, nitro, yildiz, takla, ucusT, Time.time);
                        break;
                    }
                }
            };
            _coklu.BittiGeldi += (id, sure) =>
            {
                if (_oyun == null || !_oyun.Coklu) return;
                foreach (var y in _oyun.Herkes)
                {
                    if (y is AgYarisci ag && ag.Id == id) { ag.BitisSuresi = sure; break; }
                }
            };
            _coklu.OdayaDonuldu += () =>
            {
                if (_ekran == Ekran.Yaris || _ekran == Ekran.Sonuc || _ekran == Ekran.Oda) Gec(OdaGoster);
            };
            _coklu.Kapandi += sebep =>
            {
                _cokluNot = sebep;
                if (_cokluMisafirSanal) { _cokluMisafirSanal = false; if (_cokluOnceRobot) KaynakKur(true); }
                if (_ekran == Ekran.Oda || _ekran == Ekran.Yaris || _ekran == Ekran.Sonuc) Gec(AnaGoster);
            };
        }

        void CokluGuncelle(float dt)
        {
            if (_coklu == null) return;
            _coklu.RobotSahibiAyarla(_robot != null && link.IsConnected && !_cokluMisafirSanal);
            if (_ekran == Ekran.Ana && !_coklu.Aktif) _coklu.OdaAraGuncelle(dt);
            _coklu.Guncelle(dt);
            if (_coklu.Aktif && _coklu.Yarista && _oyun != null && _oyun.Coklu && (_ekran == Ekran.Yaris || _ekran == Ekran.Sonuc))
            {
                if ((_cokluGonderAra -= dt) <= 0f)
                {
                    _cokluGonderAra = 0.05f;
                    _coklu.KonumGonder(_oyun.Oyuncu.S, _oyun.Oyuncu.D, _oyun.OyuncuHizi, _oyun.NitroAcik, _oyun.Yildiz > 0f, _oyun.Takla, _oyun.UcusT);
                }
            }
        }

        void OdaAcBas()
        {
            if (_pist == null) return;
            _cokluKatilModu = false; _cokluNot = "";
            bool ok = _coklu.OdaAc(_kisi.ad, _kisi.takili, _pist, _robot != null && link.IsConnected);
            if (!ok) { _cokluNot = "Oda açılamadı"; return; }
            OdaGoster();
        }

        void OdayaKatilBas()
        {
            if (_coklu?.BulunanOda == null) return;
            _cokluKatilModu = true; _cokluNot = "";
            AdSec(false);
        }

        void OdayaKatilTamamla()
        {
            var oda = _coklu?.BulunanOda;
            _cokluKatilModu = false;
            if (oda == null) { _cokluNot = "Oda kapandı"; AnaGoster(); return; }
            _cokluOnceRobot = _robot != null;
            _coklu.Katil(oda.ip, oda.tcpPort, oda.udpPort, _kisi.ad, _kisi.takili);
            OdaGoster();
        }

        void OdaGoster()
        {
            DunyaTemizle();
            Ac(Ekran.Oda);
            bool sahip = _coklu != null && _coklu.EvSahibi;
            var liste = _coklu != null ? new List<OdaOyuncu>(_coklu.Oyuncular) : new List<OdaOyuncu>();
            string alt = sahip
                ? (liste.Count < 2 ? "Oyuncu bekleniyor" : $"{liste.Count} / {CokluOyun.EnCokOyuncu}")
                : (liste.Count == 0 ? "Odaya bağlanılıyor" : $"{liste.Count} / {CokluOyun.EnCokOyuncu}");
            _ekranlar.Oda(sahip, liste, alt, () =>
            {
                if (!sahip || liste.Count < 1) return;
                int tohum = UnityEngine.Random.Range(1, 100000);
                var dunya = (DunyaTuru)(_kisi.yaris % 4);
                _coklu.YarisiBaslat(tohum, dunya, YarisOyunu.TurHesapla(_pist));
            }, () => Gec(CokluCik));
        }

        void CokluYarisBaslat(int tohum, DunyaTuru dunya)
        {
            _cokluTohum = tohum; _cokluDunya = dunya;
            if (_coklu.Misafir && _coklu.OdaPisti != null)
            {
                var p = _coklu.OdaPisti;
                if (!_cokluMisafirSanal)
                {
                    _cokluMisafirSanal = true;
                    _kaynak?.Durdur();
                    if (_robot != null) { _robot.Kapat(); _robot = null; }
                    arkaPlan.gameObject.SetActive(false); derinlik.gameObject.SetActive(false); uyum.gameObject.SetActive(false); link.gameObject.SetActive(false);
                }
                SanalKur(p, default, default, p.Orta[0], p.YawS(0f));
                PistKur(p, false);
            }
            var rList = new List<AgYarisci>(); var tList = new List<Takili>();
            float[] yanlar = { -0.15f, 0.15f, 0f }; int yi = 0;
            foreach (var o in _coklu.Oyuncular)
            {
                if (o.id == _coklu.BenId) continue;
                float d = yanlar[yi % yanlar.Length]; yi++;
                rList.Add(new AgYarisci(o.id, o.ad, o.gercekRobot, Ayarlar.ArabaIleri, d));
                tList.Add(o.takili != null ? o.takili.Kopya() : new Takili());
            }
            _agRakipler = rList.ToArray(); _agTakili = tList.ToArray();
            Gec(YarisBaslat);
        }

        void CokluCik()
        {
            _cokluKatilModu = false; _agRakipler = null; _agTakili = null;
            _coklu?.Kapat();
            if (_cokluMisafirSanal)
            {
                _cokluMisafirSanal = false;
                if (_cokluOnceRobot) KaynakKur(true);
            }
            AnaGoster();
        }
    }
}
