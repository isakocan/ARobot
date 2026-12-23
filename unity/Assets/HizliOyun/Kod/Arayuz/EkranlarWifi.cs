using System;
using System.Collections.Generic;
using ARaki.Net;
using UnityEngine;
using UnityEngine.UI;

namespace HizliOyun
{
    /// <summary>Robotun hangi Wi-Fi ağına bağlanacağı. Robotun kendi panelinden (port 80) okunur ve yazılır.</summary>
    public sealed partial class Ekranlar
    {
        bool _sifreAcik;
        string _sifre = "", _secAg = "";

        void SifreHarf(char c)
        {
            if (c == '\b') { if (_sifre.Length > 0) _sifre = _sifre.Substring(0, _sifre.Length - 1); }
            else if (c >= ' ' && _sifre.Length < 63) _sifre += c;
        }

        PanelStatus.Network[] _wifiAglar;
        /// <summary>Deneme: listeden ağ seçip şifre yazılmış gibi.</summary>
        public void WifiSec(int i, string sifre) { if (_wifiAglar != null && i < _wifiAglar.Length) { _secAg = _wifiAglar[i].ssid; _sifre = sifre; } }

        static bool SifreIster(PanelStatus.Network a) => !a.kayitli && !string.IsNullOrEmpty(a.guvenlik) && a.guvenlik != "--";

        public void Wifi(Func<PanelStatus> durum, Func<string> mesaj, Func<bool> taraniyor, Action tara, Action<string, string> baglan, Action geri)
        {
            var k = Yeni("WifiEkrani", 0.72f);
            _sifre = ""; _secAg = ""; _sifreAcik = true;
            Yaz(k, true, 54, "ROBOTUN WI-FI'I", TextAnchor.MiddleLeft, Orta, new Vector2(-370, 290), new Vector2(660, 74), 4);
            var taraD = Parca.Dugme(k, _v.buyukYazi, "AĞLARI TARA", Ayarlar.KoyuDugme, Orta, new Vector2(300, 290), new Vector2(300, 80), tara).GetComponentInChildren<Text>();
            Parca.Dugme(k, _v.buyukYazi, "GERİ", Ayarlar.AnaDugme, Orta, new Vector2(605, 290), new Vector2(240, 80), geri);
            var ust = Yaz(k, false, 30, "", TextAnchor.MiddleLeft, Orta, new Vector2(-50, 212), new Vector2(1300, 44));

            var sag = Kutu(k, Ayarlar.Panel, Orta, new Vector2(400, -30), new Vector2(660, 440), 30f);
            var agAd = Yaz(sag.transform, true, 40, "", TextAnchor.MiddleLeft, Orta, new Vector2(0, 168), new Vector2(580, 60), 3);
            var aciklama = Yaz(sag.transform, false, 26, "", TextAnchor.UpperLeft, Orta, new Vector2(0, 76), new Vector2(580, 110));
            aciklama.horizontalOverflow = HorizontalWrapMode.Wrap;
            var kutu = Kutu(sag.transform, new Color(1f, 1f, 1f, 0.12f), Orta, new Vector2(0, -20), new Vector2(580, 76), 20f);
            var sifreYazi = Yaz(kutu.transform, false, 32, "", TextAnchor.MiddleLeft, Orta, Vector2.zero, new Vector2(540, 60));
            Basilir(kutu, () => { if (TouchScreenKeyboard.isSupported) _tus = TouchScreenKeyboard.Open(_sifre, TouchScreenKeyboardType.Default, false, false, true, false, "Wi-Fi şifresi", 63); });
            bool onay = false;
            var bd = Dugme(sag.transform, "BAĞLAN", Ayarlar.AnaDugme, new Vector2(0, -150), new Vector2(580, 100), null);
            var bdYazi = bd.GetComponentInChildren<Text>();
            var alt = Yaz(k, false, 26, "", TextAnchor.MiddleLeft, OrtaAlt, new Vector2(0, 40), new Vector2(1450, 60));
            alt.horizontalOverflow = HorizontalWrapMode.Wrap;

            Transform satirlar = null; string son = null;
            PanelStatus.Network Secili() { var st = durum(); return st?.aglar == null || _secAg == "" ? null : Array.Find(st.aglar, a => a.ssid == _secAg); }

            bd.GetComponentInChildren<BasmaTepkisi>().Basildi = () =>
            {
                var a = Secili(); if (a == null) return;
                if (SifreIster(a) && _sifre.Length < 8) return;
                if (!onay) { onay = true; return; }
                onay = false; baglan(a.ssid, SifreIster(a) ? _sifre : "");
            };

            _her = _ =>
            {
                var st = durum();
                if (_tus != null) { if (_tus.text != _sifre) _sifre = _tus.text; if (_tus.status != TouchScreenKeyboard.Status.Visible) _tus = null; }
                // liste yalnız içerik değişince yeniden kurulur, yoksa gamepad seçimi her yenilemede kaybolur
                string anahtar = st == null ? "" : _secAg + "|" + st.mod + "|" + st.ag + "|" + string.Join(",", Array.ConvertAll(st.aglar ?? Array.Empty<PanelStatus.Network>(), a => a.ssid + a.kayitli + a.sinyal / 10));
                if (anahtar != son)
                {
                    son = anahtar;
                    if (satirlar != null) Destroy(satirlar.gameObject);
                    satirlar = Parca.Bos(k, "Satirlar", Orta, Vector2.zero, Vector2.zero);
                    var l = _wifiAglar = st?.aglar ?? Array.Empty<PanelStatus.Network>();
                    for (int i = 0; i < Mathf.Min(l.Length, 6); i++)
                    {
                        var a = l[i]; bool bagliAg = st.mod != "kurulum" && st.ag == a.ssid;
                        var s = Kutu(satirlar, a.ssid == _secAg ? Ayarlar.KoyuDugme : Satir, Orta, new Vector2(-330, 150 - i * 74), new Vector2(740, 64), 24f);
                        Yaz(s.transform, false, 30, a.ssid, TextAnchor.MiddleLeft, Orta, new Vector2(-90, 0), new Vector2(520, 50));
                        Yaz(s.transform, false, 24, bagliAg ? "Bağlı" : a.kayitli ? "Kayıtlı" : $"%{a.sinyal}", TextAnchor.MiddleRight, Orta, new Vector2(270, 0), new Vector2(160, 50)).color = bagliAg ? Ayarlar.Renk(0x5BE38F) : Soluk;
                        string ad = a.ssid;
                        Basilir(s, () => { _secAg = ad; _sifre = ""; onay = false; });
                    }
                    if (st != null && l.Length == 0) Yaz(satirlar, false, 28, "Robot yakında Wi-Fi görmüyor. AĞLARI TARA'ya bas.", TextAnchor.MiddleLeft, Orta, new Vector2(-330, 150), new Vector2(740, 60)).color = Soluk;
                }
                Parca.Yaz(taraD, taraniyor() ? "TARANIYOR" : "AĞLARI TARA");
                Parca.Yaz(ust, st == null ? "Robotun ağ bilgisi okunuyor"
                    : st.mod == "kurulum" ? $"Robot kendi kurulum ağında ({st.kurulum_agi}). Soldan bir ağ seç."
                    : st.mod == "baglaniyor" ? $"Robot '{st.son_deneme}' ağına bağlanıyor"
                    : $"Robot '{st.ag}' ağında" + (st.frekans <= 0 ? "" : st.frekans < 3000 ? ", 2,4 GHz" : ", 5 GHz. Robot 2,4 GHz ağda daha uzağa çeker, 2,4 GHz ağ seç"));
                var sec = Secili();
                bool sifreli = sec != null && SifreIster(sec), olur = sec != null && !sec.kurumsal;
                Parca.Yaz(agAd, sec == null ? "Bir ağ seç" : sec.ssid);
                Parca.Yaz(aciklama, sec == null ? "Robot seçtiğin ağa geçer. Bu cihazı da aynı ağa bağla, oyun robotu kendisi bulur."
                    : sec.kurumsal ? "Bu ağ kullanıcı adı istiyor. Ev ya da telefon ağı seç."
                    : sifreli ? "Şifreyi yaz, sonra BAĞLAN'a bas." : "Bu ağ şifre istemiyor. BAĞLAN'a bas.");
                kutu.gameObject.SetActive(olur && sifreli);
                bd.gameObject.SetActive(olur);
                bool imlec = Mathf.Repeat(Time.unscaledTime, 1f) < 0.5f;
                Parca.Yaz(sifreYazi, _sifre == "" ? (imlec ? "|" : "") + "Şifre" : new string('•', _sifre.Length) + (imlec ? "|" : ""));
                sifreYazi.color = _sifre == "" ? Soluk : Color.white;
                Parca.Yaz(bdYazi, onay ? "EMİN MİSİN? YENİDEN BAS" : sifreli && _sifre.Length < 8 ? "ŞİFRE EN AZ 8 HARF" : "BAĞLAN");
                string m = mesaj(); if (string.IsNullOrEmpty(m) && !string.IsNullOrEmpty(st?.son_hata)) m = st.son_hata;
                Parca.Yaz(alt, m ?? "");
            };
        }
    }
}
