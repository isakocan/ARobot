using System;
using UnityEngine;
using UnityEngine.UI;

namespace HizliOyun
{
    /// <summary>Robota nasıl bağlanılacağı: üç yol ve ağ adıyla şifre yazılan form.</summary>
    public sealed partial class Ekranlar
    {
        public void Baglan(Func<string> yol, Func<string> durum, Action robot, Action telefon, Action wifi, Action geri)
        {
            var k = Yeni("BaglanEkrani", 0.72f);
            Yaz(k, true, 54, "ROBOTA BAĞLAN", TextAnchor.MiddleLeft, Orta, new Vector2(-392, 290), new Vector2(660, 74), 4);
            Parca.Dugme(k, _v.buyukYazi, "GERİ", Ayarlar.AnaDugme, Orta, new Vector2(605, 290), new Vector2(240, 80), geri);
            (string yol, string ad, string aciklama, Action f)[] l =
            {
                ("robot", "ROBOTUN KENDİ AĞI", "İnternet gerekmez, her yerde çalışır", robot),
                ("telefon", "TELEFONUN İNTERNETİ", "Telefonun Wi-Fi'ı kapalıyken", telefon),
                ("wifi", "EV WI-FI'I", "İkisi de aynı Wi-Fi'da", wifi),
            };
            var kart = new Image[3]; var bagli = new Text[3];
            for (int i = 0; i < 3; i++)
            {
                kart[i] = Kutu(k, Ayarlar.KoyuDugme, Orta, new Vector2((i - 1) * 490, 20), new Vector2(465, 320), 34f);
                Yaz(kart[i].transform, true, 32, l[i].ad, TextAnchor.MiddleCenter, Orta, new Vector2(0, 62), new Vector2(440, 60), 3);
                var a = Yaz(kart[i].transform, false, 26, l[i].aciklama, TextAnchor.UpperCenter, Orta, new Vector2(0, -28), new Vector2(390, 80));
                a.horizontalOverflow = HorizontalWrapMode.Wrap;
                bagli[i] = Yaz(kart[i].transform, false, 26, "Bağlı", TextAnchor.MiddleCenter, Orta, new Vector2(0, -116), new Vector2(390, 40));
                bagli[i].color = Ayarlar.Renk(0x5BE38F);
                Basilir(kart[i], l[i].f);
            }
            var t = AltDurum(k);
            _her = _ =>
            {
                string y = yol();
                for (int i = 0; i < 3; i++) { bagli[i].enabled = y == l[i].yol; kart[i].color = y == l[i].yol ? Ayarlar.KartMavi : Ayarlar.KoyuDugme; }
                Parca.Yaz(t, durum());
            };
        }

        Text AltDurum(Transform k)
        {
            var d = Kutu(k, Ayarlar.Panel, OrtaAlt, new Vector2(0, 34), new Vector2(1450, 100));
            var t = Yaz(d.transform, false, 28, "", TextAnchor.MiddleCenter, Orta, Vector2.zero, new Vector2(1380, 88));
            t.horizontalOverflow = HorizontalWrapMode.Wrap;
            return t;
        }

        /// <summary>Deneme: forma yazılmış gibi.</summary>
        public Action<string, string> FormYaz;

        /// <param name="ad">null: ağ adı sorulmaz</param>
        public void AgFormu(string baslik, string aciklama, string ad, string sifre, string sifreAdi, Func<string> durum, Action<string, string> baglan, Action geri)
        {
            var k = Yeni("AgFormu", 0.72f);
            string[] deger = { ad ?? "", sifre }; string[] bos = { "Paylaşımın adı", sifreAdi };
            int sec = ad == null || ad != "" ? 1 : 0; bool goster = false;
            Yaz(k, true, 54, baslik, TextAnchor.MiddleLeft, Orta, new Vector2(-295, 290), new Vector2(860, 74), 4);
            Parca.Dugme(k, _v.buyukYazi, "GERİ", Ayarlar.AnaDugme, Orta, new Vector2(605, 290), new Vector2(240, 80), geri);
            Yaz(k, false, 28, aciklama, TextAnchor.MiddleLeft, Orta, new Vector2(-25, 208), new Vector2(1400, 50));

            var kutu = new Image[2]; var yazi = new Text[2];
            void Klavye()
            {
                if (!TouchScreenKeyboard.isSupported) return;
                _tus = TouchScreenKeyboard.Open(deger[sec], TouchScreenKeyboardType.Default, false, false, false, false, Parca.Cevir(bos[sec]), 63);
            }
            for (int i = 0; i < 2; i++)
            {
                if (i == 0 && ad == null) continue;
                int no = i;
                kutu[i] = Kutu(k, new Color(1f, 1f, 1f, 0.12f), Orta, new Vector2(-190, ad == null ? 60 : 110 - i * 104), new Vector2(1070, 88), 24f);
                yazi[i] = Yaz(kutu[i].transform, false, 34, "", TextAnchor.MiddleLeft, Orta, new Vector2(0, 0), new Vector2(1000, 70));
                Basilir(kutu[i], () => { sec = no; Klavye(); });
            }
            var goz = Parca.Dugme(k, _v.buyukYazi, "GÖSTER", Ayarlar.KoyuDugme, Orta, new Vector2(545, ad == null ? 60 : 6), new Vector2(360, 88), () => goster = !goster).GetComponentInChildren<Text>();
            var bd = Dugme(k, "BAĞLAN", Ayarlar.AnaDugme, new Vector2(0, -132), new Vector2(560, 110), null);
            var bdYazi = bd.GetComponentInChildren<Text>();
            bd.GetComponentInChildren<BasmaTepkisi>().Basildi = () =>
            {
                deger[0] = deger[0].Trim();
                if (ad != null && deger[0] == "") { sec = 0; Klavye(); return; }
                if (deger[1].Length < 8) { sec = 1; Klavye(); return; }
                baglan(deger[0], deger[1]);
            };
            var t = AltDurum(k);
            _formHarf = c =>
            {
                if (c == '\b') { if (deger[sec].Length > 0) deger[sec] = deger[sec].Substring(0, deger[sec].Length - 1); }
                else if (c == '\t') { if (ad != null) sec = 1 - sec; }
                else if (c >= ' ' && deger[sec].Length < 63) deger[sec] += c;
            };
            FormYaz = (a, s) => { deger[0] = a; deger[1] = s; };
            _her = _ =>
            {
                if (_tus != null) { if (_tus.text != deger[sec]) deger[sec] = _tus.text; if (_tus.status != TouchScreenKeyboard.Status.Visible) _tus = null; }
                bool imlec = Mathf.Repeat(Time.unscaledTime, 1f) < 0.5f;
                for (int i = 0; i < 2; i++)
                {
                    if (kutu[i] == null) continue;
                    string s = i == 1 && !goster ? new string('•', deger[i].Length) : deger[i];
                    yazi[i].text = s == "" && !(sec == i && _tus != null) ? Parca.Cevir(bos[i]) : s + (sec == i && imlec ? "|" : "");
                    yazi[i].color = s == "" ? Soluk : Color.white;
                    kutu[i].color = new Color(1f, 1f, 1f, sec == i ? 0.2f : 0.1f);
                }
                Parca.Yaz(goz, goster ? "GİZLE" : "GÖSTER");
                Parca.Yaz(bdYazi, ad != null && deger[0].Trim() == "" ? "ADI YAZ" : deger[1].Length < 8 ? "ŞİFRE EN AZ 8 HARF" : "BAĞLAN");
                Parca.Yaz(t, durum());
            };
        }

        Action<char> _formHarf;
    }
}
