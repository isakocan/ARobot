using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace HizliOyun
{
    /// <summary>Oyun dışındaki ekranlar: ana, ad, sonuç. Hepsi arkadaki canlı pistin üstünde durur, aynı anda yalnız biri açıktır.</summary>
    public sealed partial class Ekranlar : MonoBehaviour
    {
        static readonly Vector2 Orta = Parca.Orta, SolUst = new Vector2(0, 1), SagUst = Vector2.one, OrtaAlt = new Vector2(0.5f, 0), SolAlt = Vector2.zero, SagAlt = new Vector2(1, 0);
        static readonly Color Soluk = new Color(1f, 1f, 1f, 0.62f), Satir = new Color(1f, 1f, 1f, 0.08f);
        Varliklar _v;
        GameObject _acik;
        Portre _portre;
        Action<float> _her;
        Text _adYazi; string _ad = ""; bool _adAcik; TouchScreenKeyboard _tus; Action _adDegisti, _adTamam;

        public static Ekranlar Kur(Varliklar v)
        {
            var e = new GameObject("Ekranlar").AddComponent<Ekranlar>();
            e._v = v;
            if (Keyboard.current != null) Keyboard.current.onTextInput += e.Harf;
            return e;
        }

        void OnDestroy() { if (Keyboard.current != null) Keyboard.current.onTextInput -= Harf; }

        public void Kapat()
        {
            GpBirak();
            if (_acik != null) { _acik.SetActive(false); Destroy(_acik); _acik = null; }
            if (_portre != null) { Destroy(_portre.gameObject); _portre = null; }
            _her = null; _formHarf = null; _adAcik = _sifreAcik = false;
            if (_tus != null) { _tus.active = false; _tus = null; }
        }

        void Update() { _her?.Invoke(Time.deltaTime); if (_adAcik) AdYaz(); GeriTusu(); GamepadGuncelle(); }

        RectTransform Yeni(string ad, float karartma)
        {
            Kapat();
            var k = Parca.Ekran(ad, 2, out var tuval);
            _acik = tuval.gameObject;
            var p = Parca.Resim(tuval.transform, null, new Color(0.02f, 0.04f, 0.09f, karartma), Orta, Vector2.zero, Vector2.zero);
            Parca.Yay(p.rectTransform); p.transform.SetAsFirstSibling();
            return k;
        }

        Image Kutu(Transform ust, Color renk, Vector2 kose, Vector2 yer, Vector2 boy, float yuvarlak = 34f)
        {
            var i = Parca.Resim(ust, Parca.Hap, renk, kose, yer, boy);
            i.pixelsPerUnitMultiplier = 32f / yuvarlak;
            return i;
        }

        Text Yaz(Transform ust, bool buyuk, int punto, string s, TextAnchor hiza, Vector2 kose, Vector2 yer, Vector2 boy, int golge = 0) =>
            Parca.Yazi(ust, buyuk ? _v.buyukYazi : _v.kucukYazi, punto, s, hiza, kose, yer, boy, golge);

        static void Basilir(Image i, Action f) { i.raycastTarget = true; i.gameObject.AddComponent<BasmaTepkisi>().Basildi = f; i.rectTransform.pivot = Orta; }

        RectTransform Dugme(Transform ust, string s, Color renk, Vector2 yer, Vector2 boy, Action f) => Parca.Dugme(ust, _v.buyukYazi, s, renk, Orta, yer, boy, f);

        // ---------------------------------------------------------------- ana ekran
        public void Ana(bool pistVar, List<(string ad, float sure)> skor, Func<string> durum, Action yaris, Action yakala, Action kesif, Action garaj, Func<bool> robotSorunlu = null, Action robotAyar = null, Action<bool> dil = null, Action serbest = null, Func<OdaBilgisi> bulunanOda = null, Action odaKatil = null)
        {
            var k = Yeni("AnaEkran", 0.38f);
            Yaz(k, true, 92, "MİNİ PİST", TextAnchor.MiddleLeft, SolUst, new Vector2(70, -26), new Vector2(700, 110), 6);
            RectTransform katilBtn = null; Text katilYazi = null;
            if (bulunanOda != null && odaKatil != null)
            {
                katilBtn = Parca.Dugme(k, _v.buyukYazi, "ÇOKLU", Ayarlar.KoyuDugme, SolUst, new Vector2(492, -40), new Vector2(270, 76), odaKatil);
                katilYazi = katilBtn.GetComponentInChildren<Text>();
                if (katilYazi != null)
                {
                    katilYazi.rectTransform.sizeDelta = new Vector2(238, 60);
                    katilYazi.horizontalOverflow = HorizontalWrapMode.Wrap;
                    katilYazi.verticalOverflow = VerticalWrapMode.Truncate;
                    katilYazi.resizeTextForBestFit = true;
                    katilYazi.resizeTextMinSize = 16;
                    katilYazi.resizeTextMaxSize = 26;
                }
            }
            if (durum != null || katilBtn != null)
            {
                var dy = durum != null ? Yaz(k, false, 24, durum(), TextAnchor.MiddleCenter, OrtaAlt, new Vector2(0, 8), new Vector2(900, 30), 2) : null;
                if (dy != null) dy.color = Soluk;
                var katilImg = katilBtn != null ? katilBtn.GetComponentsInChildren<Image>()[1] : null;
                _her = _ =>
                {
                    if (dy != null) Parca.Yaz(dy, durum());
                    if (katilBtn == null) return;
                    var o = bulunanOda(); bool goster = o != null && o.Katilabilir;
                    if (katilImg != null) katilImg.color = goster ? Ayarlar.KartYesil : Ayarlar.KoyuDugme;
                    if (katilYazi != null) Parca.Yaz(katilYazi, goster ? "KATIL · " + o.ad : "ÇOKLU");
                };
            }
            // AYARLAR hem gerçek hem sanal robot modunda sağ üstte her zaman görünür
            if (robotAyar != null)
                Parca.Dugme(k, _v.buyukYazi, "AYARLAR", Ayarlar.KoyuDugme, SagUst, new Vector2(garaj != null ? -385 : -130, -40), new Vector2(240, 76), robotAyar);
            if (dil != null) DilDugmesi(k, new Vector2(robotAyar == null ? -216 : garaj != null ? -731 : -476, -78), dil);
            _portre = Portre.Kur(_v, 3, 400);
            _portre.Araba(0, new Takili());
            var y = _portre.Yaratik(1, "Alien"); y.Oynat("Dance");
            _portre.Bahce(2, "Chicken").Oynat("Walk");
            Kart(k, 0, pistVar ? "YARIŞ" : "PİST KUR", Ayarlar.KartMavi, -486, pistVar ? yaris : kesif, pistVar ? "Rakipleri ve pist rekorunu geç" : "Odada bir tur at, pistin çıksın");
            Kart(k, 1, "SAFARI", Ayarlar.KartYesil, 0, yakala, "Topu at, yakaladığın senin olsun");
            Kart(k, 2, "SERBEST", Ayarlar.KartTuruncu, 486, serbest, "Gez, odan parka dönsün");
            if (!pistVar)
            {
                if (garaj != null) Parca.Dugme(k, _v.buyukYazi, "GARAJ", Ayarlar.KoyuDugme, SagUst, new Vector2(-130, -40), new Vector2(230, 76), garaj);
                return;
            }
            if (garaj != null) Parca.Dugme(k, _v.buyukYazi, "GARAJ", Ayarlar.KoyuDugme, SagUst, new Vector2(-130, -40), new Vector2(230, 76), garaj);

            var s = Kutu(k, Ayarlar.Panel, OrtaAlt, new Vector2(0, 50), new Vector2(1420, 84));
            Yaz(s.transform, false, 26, skor.Count > 0 ? "EN HIZLILAR" : "Henüz kimse yarışmadı. İlk sen ol.", TextAnchor.MiddleLeft, new Vector2(0, 0.5f), new Vector2(40, 0), new Vector2(240, 60)).color = Soluk;
            for (int i = 0; i < skor.Count; i++)
            {
                Yaz(s.transform, false, 30, $"{i + 1}. {skor[i].ad}", TextAnchor.MiddleLeft, new Vector2(0, 0.5f), new Vector2(270 + i * 380, 0), new Vector2(240, 60)).color = i == 0 ? Ayarlar.Altin : Color.white;
                Yaz(s.transform, true, 30, Hud.Sure(skor[i].sure), TextAnchor.MiddleRight, new Vector2(0, 0.5f), new Vector2(450 + i * 380, 0), new Vector2(160, 60));
            }
        }

        /// <summary>TR / EN: seçili olan parlak, ötekine dokununca bütün oyun o dile geçer.</summary>
        /// <param name="yer">düğmenin ortası, sağ üst köşeden</param>
        void DilDugmesi(Transform k, Vector2 yer, Action<bool> sec)
        {
            var boy = new Vector2(172, 76);
            var s = Kutu(k, Ayarlar.KoyuDugme, SagUst, yer, boy, 38f);
            for (int i = 0; i < 2; i++)
            {
                bool secili = (i == 1) == Ayarlar.Ingilizce;
                var b = Kutu(s.transform, secili ? Ayarlar.KartMavi : Color.clear, Orta, new Vector2(i == 0 ? -41 : 41, 0), new Vector2(82, 64), 32f);
                Yaz(b.transform, true, 32, i == 0 ? "TR" : "EN", TextAnchor.MiddleCenter, Orta, Vector2.zero, new Vector2(82, 60), 3).color = secili ? Color.white : Soluk;
            }
            Basilir(s, () => sec(!Ayarlar.Ingilizce));
        }

        void Kart(Transform k, int portre, string ad, Color renk, float x, Action f, string alt = null)
        {
            Kutu(k, new Color(0f, 0f, 0f, 0.35f), Orta, new Vector2(x, 2), new Vector2(462, 380), 44f);
            var i = Kutu(k, renk, Orta, new Vector2(x, 12), new Vector2(462, 380), 44f);
            Basilir(i, f);
            _portre.Resim(i.transform, portre, Orta, new Vector2(0, 58), 300);
            Yaz(i.transform, true, 68, ad, TextAnchor.LowerCenter, OrtaAlt, new Vector2(0, alt != null ? 46 : 22), new Vector2(450, 90), 6);
            if (!string.IsNullOrEmpty(alt))
                Yaz(i.transform, false, 23, alt, TextAnchor.LowerCenter, OrtaAlt, new Vector2(0, 20), new Vector2(450, 34), 2).color = new Color(1, 1, 1, 0.85f);
        }

        // ---------------------------------------------------------------- oyuncu: ad, araba, garaj
        /// <summary>Oyuna giriş. Solda oyuncunun kendi arabası durur, dokununca garaj açılır. Son oynayanlar tek dokunuşla seçilir, ad her oyunda yeniden yazılmaz.</summary>
        /// <param name="bak">bu adla daha önce oynanmışsa o kişi, yoksa null</param>
        /// <param name="taslak">adı kayıtlı olmayan oyuncunun garajda taktıkları</param>
        public void Ad(string ilkAd, Takili taslak, List<string> son, Func<string, Kisi> bak, Action<string, Takili> basla, Action<string, Takili> garaj, Action geri, Action<string, Takili> odaAc = null)
        {
            var k = Yeni("AdEkrani", 0.55f);
            _ad = ilkAd ?? "";
            _portre = Portre.Kur(_v, 1, 512);
            Kutu(k, new Color(0f, 0f, 0f, 0.35f), Orta, new Vector2(-530, 38), new Vector2(420, 500), 44f);
            var kart = Kutu(k, Ayarlar.KartMavi, Orta, new Vector2(-530, 48), new Vector2(420, 500), 44f);
            _portre.Resim(kart.transform, 0, Orta, new Vector2(0, 52), 400);
            var gr = Parca.Resim(kart.transform, Parca.Hap, Color.white, OrtaAlt, new Vector2(0, 30), new Vector2(300, 84));
            Yaz(gr.transform, true, 38, "GARAJ", TextAnchor.MiddleCenter, Orta, Vector2.zero, new Vector2(280, 70), 0).color = Ayarlar.KartMavi;

            const float sagX = 225f, sagEn = 1010f;
            Yaz(k, true, 56, "ADIN NE?", TextAnchor.MiddleLeft, Orta, new Vector2(sagX, 262), new Vector2(sagEn, 74), 4);
            var bilgi = Yaz(k, false, 28, "", TextAnchor.MiddleRight, Orta, new Vector2(sagX - 10, 256), new Vector2(sagEn, 60), 3);
            var alan = Kutu(k, Color.white, Orta, new Vector2(sagX, 168), new Vector2(sagEn, 104), 30f);
            Basilir(alan, KlavyeAc);
            _adYazi = Yaz(alan.transform, false, 54, "", TextAnchor.MiddleLeft, Orta, Vector2.zero, new Vector2(sagEn - 70, 100), 0);
            _adYazi.color = Ayarlar.Kontur;

            var cip = new List<(Image i, string ad)>();
            if (son.Count > 0)
            {
                const float en = 244f, ara = 11.3f;
                for (int i = 0; i <= son.Count; i++)
                {
                    bool yeni = i == son.Count; string ad = yeni ? "" : son[i];
                    var c = Kutu(k, Ayarlar.KoyuDugme, Orta, new Vector2(sagX - sagEn * 0.5f + en * 0.5f + i * (en + ara), 62), new Vector2(en, 76), 38f);
                    Yaz(c.transform, false, yeni ? 24 : 30, yeni ? "Yeni oyuncu" : ad, TextAnchor.MiddleCenter, Orta, Vector2.zero, new Vector2(en - 24, 60), 2);
                    Basilir(c, () => { if (_tus != null) { _tus.active = false; _tus = null; } if (yeni) taslak = new Takili(); _ad = ad; _adDegisti(); if (yeni) KlavyeAc(); });
                    cip.Add((c, ad));
                }
            }

            string cizilen = null; Kisi kisi = null;
            _adDegisti = () =>
            {
                kisi = _ad.Trim() == "" ? null : bak(_ad);
                Parca.Yaz(bilgi, kisi != null && kisi.para > 0 ? $"{kisi.para} paran var" : "");
                foreach (var (c, ad) in cip) c.color = ad != "" && kisi != null && Kayitlar.Anahtar(kisi.ad) == Kayitlar.Anahtar(ad) ? Ayarlar.KartYesil : Ayarlar.KoyuDugme;
                var t = kisi != null ? kisi.takili : taslak; string a = JsonUtility.ToJson(t);
                if (a != cizilen) { cizilen = a; _portre.Araba(0, t); }
            };
            bool basildi = false;
            void Bir(Action<string, Takili> f) { if (basildi) return; basildi = true; f(_ad, kisi != null ? kisi.takili : taslak); }
            _adTamam = () => Bir(basla);
            Basilir(kart, () => Bir(garaj));
            if (odaAc != null)
            {
                Dugme(k, "BAŞLA", Ayarlar.AnaDugme, new Vector2(sagX - 252, -106), new Vector2(484, 164), _adTamam);
                Dugme(k, "ODA AÇ", Ayarlar.KartMavi, new Vector2(sagX + 252, -106), new Vector2(484, 164), () => Bir(odaAc));
            }
            else Dugme(k, "BAŞLA", Ayarlar.AnaDugme, new Vector2(sagX, -106), new Vector2(620, 164), _adTamam);
            Parca.Dugme(k, _v.buyukYazi, "GERİ", Ayarlar.KoyuDugme, SolAlt, new Vector2(60, 34), new Vector2(190, 70), geri);
            _adAcik = true; _adDegisti();
            if (Application.isMobilePlatform && _ad == "" && son.Count == 0 && JsonUtility.ToJson(taslak) == JsonUtility.ToJson(new Takili())) KlavyeAc();      // ilk oyuncu: klavye hazır gelir
        }

        void KlavyeAc()
        {
            if (TouchScreenKeyboard.isSupported) _tus = TouchScreenKeyboard.Open(_ad, TouchScreenKeyboardType.Default, false, false, false, false, Parca.Cevir("Adın"), Ayarlar.AdHarf);
        }

        void Harf(char c)
        {
            if (_formHarf != null) { if (_tus == null) _formHarf(c); return; }
            if (_sifreAcik && _tus == null) { SifreHarf(c); return; }
            if (!_adAcik || _tus != null) return;
            if (c == '\b') { if (_ad.Length > 0) _ad = _ad.Substring(0, _ad.Length - 1); }
            else if (c == '\r' || c == '\n') { _adTamam?.Invoke(); return; }
            else if ((char.IsLetterOrDigit(c) || (c == ' ' && _ad.Length > 0)) && _ad.Length < Ayarlar.AdHarf) _ad += _ad.Length == 0 ? char.ToUpper(c, Hud.Tr) : c;
            else return;
            _adDegisti?.Invoke();
        }

        /// <summary>Deneme: klavyeden yazılmış gibi.</summary>
        public void AdKoy(string ad) { _ad = ad; _adDegisti?.Invoke(); }
        public void AdTamamla() => _adTamam?.Invoke();

        void AdYaz()
        {
            if (_tus != null)
            {
                string t = _tus.text.Length > Ayarlar.AdHarf ? _tus.text.Substring(0, Ayarlar.AdHarf) : _tus.text;
                if (t != _ad) { _ad = t; _adDegisti?.Invoke(); }
                if (_tus.status != TouchScreenKeyboard.Status.Visible) _tus = null;
            }
            bool imlec = Mathf.Repeat(Time.unscaledTime, 1f) < 0.5f;
            Parca.Yaz(_adYazi, _ad + (imlec ? "|" : ""));
        }

        // ---------------------------------------------------------------- yarış sonucu
        public void Sonuc(int sira, List<(string ad, float sn, bool ben, bool hayalet)> l, float sure, float enIyiTur, int altin, int para, bool rekor, Action devam, Takili[] kim = null)
        {
            var k = Yeni("SonucEkrani", 0.5f);
            var sol = Kutu(k, Ayarlar.Panel, Orta, new Vector2(-400, 46), new Vector2(660, 520));
            var ust = new Vector2(0.5f, 1f);
            Yaz(sol.transform, true, 92, sira + ". OLDUN", TextAnchor.MiddleCenter, ust, new Vector2(0, -34), new Vector2(620, 110), 5).color = sira == 1 ? Ayarlar.Altin : Color.white;
            Yaz(sol.transform, false, 30, rekor ? "Pist rekoru senin" : sira == 1 ? "Herkesi geçtin" : "Bir daha dene, yetişirsin", TextAnchor.MiddleCenter, ust, new Vector2(0, -148), new Vector2(620, 40)).color = rekor ? Ayarlar.Altin : Soluk;
            void Kutucuk(int i, string ad, string deger, Color c)
            {
                var b = Kutu(sol.transform, Satir, ust, new Vector2(i % 2 == 0 ? -152 : 152, -216 - i / 2 * 142), new Vector2(288, 126), 24f);
                Yaz(b.transform, false, 24, ad, TextAnchor.MiddleCenter, ust, new Vector2(0, -14), new Vector2(280, 30)).color = Soluk;
                Yaz(b.transform, true, 46, deger, TextAnchor.MiddleCenter, ust, new Vector2(0, -48), new Vector2(280, 60)).color = c;
            }
            Kutucuk(0, "Süre", Hud.Sure(sure), Color.white);
            Kutucuk(1, "En iyi tur", enIyiTur > 0f ? Hud.Sure(enIyiTur) : "yok", Color.white);
            Kutucuk(2, "Altın", altin.ToString(), Ayarlar.Altin);
            Kutucuk(3, "Para", "+" + para, Ayarlar.RakipRengi);

            var sag = Kutu(k, Ayarlar.Panel, Orta, new Vector2(350, 46), new Vector2(760, 520));
            float h = l.Count > 4 ? 92f : 106f, bas = (l.Count - 1) * h * 0.5f;
            if (kim != null) _portre = Portre.Kur(_v, l.Count, 192);
            for (int i = 0; i < l.Count; i++)
            {
                var s = Kutu(sag.transform, l[i].ben ? Ayarlar.AnaDugme : Satir, Orta, new Vector2(0, bas - i * h), new Vector2(700, h - 12f), 24f);
                Yaz(s.transform, true, 40, (i + 1).ToString(), TextAnchor.MiddleCenter, new Vector2(0, 0.5f), new Vector2(18, 0), new Vector2(60, 60));
                Yaz(s.transform, false, 34, l[i].ad, TextAnchor.MiddleLeft, new Vector2(0, 0.5f), new Vector2(kim != null ? 176 : 96, 0), new Vector2(300, 60));
                if (kim != null && kim[i] != null)      // herkesin sürücüsü yanında, ilk üç dans eder
                {
                    _portre.Yaratik(i, kim[i].surucu, kim[i].sapka, kim[i].sapka != "" ? 0.70f : 0.86f).Oynat(i < 3 ? "Dance" : "Idle");
                    _portre.Resim(s.transform, i, new Vector2(0, 0.5f), new Vector2(78, 2), h - 8f);
                }
                if (l[i].hayalet) Yaz(s.transform, false, 22, "kayıt", TextAnchor.MiddleLeft, new Vector2(0, 0.5f), new Vector2(430, 0), new Vector2(100, 60)).color = Soluk;
                Yaz(s.transform, true, 36, Hud.Sure(l[i].sn), TextAnchor.MiddleRight, new Vector2(1, 0.5f), new Vector2(-28, 0), new Vector2(200, 60));
            }
            Dugme(k, "DEVAM", Ayarlar.AnaDugme, new Vector2(0, -284), new Vector2(420, 108), devam);
        }

        // ---------------------------------------------------------------- çok oyunculu oda
        public void Oda(bool sahip, OdaModu mod, int tema, bool pistVar, List<OdaOyuncu> oyuncular, string altBilgi, Action<OdaModu> modSec, Action<int> temaSec, Action baslat, Action geri)
        {
            var k = Yeni("OdaEkrani", 0.55f);
            string baslik = mod == OdaModu.Safari ? "ÇOKLU SAFARI" : mod == OdaModu.Serbest ? "ÇOKLU SERBEST" : "ÇOKLU YARIŞ";
            var bYazi = Yaz(k, true, 54, baslik, TextAnchor.MiddleLeft, SolUst, new Vector2(70, -34), new Vector2(440, 76), 5);
            bYazi.horizontalOverflow = HorizontalWrapMode.Wrap; bYazi.resizeTextForBestFit = true; bYazi.resizeTextMinSize = 30; bYazi.resizeTextMaxSize = 54;
            if (sahip && pistVar && modSec != null)
            {
                var cubuk = Kutu(k, Ayarlar.KoyuDugme, new Vector2(0.5f, 1f), new Vector2(0, -36), new Vector2(540, 64), 32f);
                var modlar = new[] { (OdaModu.Yaris, "YARIŞ", Ayarlar.KartMavi), (OdaModu.Safari, "SAFARI", Ayarlar.KartYesil), (OdaModu.Serbest, "SERBEST", Ayarlar.KartTuruncu) };
                for (int i = 0; i < 3; i++)
                {
                    var (m, ad, renk) = modlar[i];
                    var seg = Kutu(cubuk.transform, m == mod ? renk : Color.clear, Orta, new Vector2((i - 1) * 176f, 0), new Vector2(170, 54), 27f);
                    Yaz(seg.transform, true, 25, ad, TextAnchor.MiddleCenter, Orta, Vector2.zero, new Vector2(162, 50), 2).color = m == mod ? Color.white : Soluk;
                    Basilir(seg, () => modSec(m));
                }
            }
            if (sahip && mod != OdaModu.Yaris && temaSec != null)
            {
                var tc = Kutu(k, Ayarlar.KoyuDugme, new Vector2(0.5f, 1f), new Vector2(0, pistVar ? -108 : -44), new Vector2(590, 48), 24f);
                string[] tad = { "ÇAYIR", "ŞEHİR", "UZAY", "DENİZ", "LAV" };
                for (int i = 0; i < 5; i++)
                {
                    int idx = i;
                    var seg = Kutu(tc.transform, tema == i ? Ayarlar.KartMavi : Color.clear, Orta, new Vector2((i - 2) * 114f, 0), new Vector2(108, 38), 19f);
                    Yaz(seg.transform, true, 20, tad[i], TextAnchor.MiddleCenter, Orta, Vector2.zero, new Vector2(104, 36), 1).color = tema == i ? Color.white : Soluk;
                    Basilir(seg, () => temaSec(idx));
                }
            }
            Yaz(k, false, 30, altBilgi, TextAnchor.MiddleRight, SagUst, new Vector2(-70, -52), new Vector2(360, 48), 3).color = Soluk;
            int n = Mathf.Max(1, oyuncular.Count);
            _portre = Portre.Kur(_v, n, 360);
            const float en = 330f, ara = 24f, boy = 350f;
            float basX = -(4 - 1) * (en + ara) * 0.5f;
            for (int i = 0; i < 4; i++)
            {
                bool dolu = i < oyuncular.Count;
                float x = basX + i * (en + ara);
                var kart = Kutu(k, dolu ? (oyuncular[i].gercekRobot ? Ayarlar.KartMavi : Ayarlar.Panel) : new Color(0.10f, 0.12f, 0.18f, 0.55f), Orta, new Vector2(x, 6), new Vector2(en, boy), 34f);
                if (!dolu)
                {
                    Yaz(kart.transform, false, 24, "Oyuncu bekleniyor", TextAnchor.MiddleCenter, Orta, Vector2.zero, new Vector2(en - 32, 60)).color = new Color(1, 1, 1, 0.35f);
                    continue;
                }
                _portre.Araba(i, oyuncular[i].takili);
                _portre.Resim(kart.transform, i, Orta, new Vector2(0, 40), 240);
                var adY = Yaz(kart.transform, true, 34, oyuncular[i].ad, TextAnchor.MiddleCenter, OrtaAlt, new Vector2(0, 60), new Vector2(en - 24, 46), 3);
                adY.resizeTextForBestFit = true; adY.resizeTextMinSize = 20; adY.resizeTextMaxSize = 34;
                Yaz(kart.transform, false, 22, oyuncular[i].gercekRobot ? "Gerçek robot" : "Sanal araba", TextAnchor.MiddleCenter, OrtaAlt, new Vector2(0, 22), new Vector2(en - 24, 34), 2).color = oyuncular[i].gercekRobot ? Ayarlar.Altin : Soluk;
            }
            if (sahip) Dugme(k, mod == OdaModu.Yaris ? "YARIŞI BAŞLAT" : "BAŞLAT", Ayarlar.AnaDugme, new Vector2(0, -252), new Vector2(460, 104), baslat);
            else Yaz(k, false, 32, "Başlaması bekleniyor", TextAnchor.MiddleCenter, Orta, new Vector2(0, -252), new Vector2(600, 60), 3).color = Soluk;
            Parca.Dugme(k, _v.buyukYazi, "GERİ", Ayarlar.KoyuDugme, SolAlt, new Vector2(60, 34), new Vector2(190, 70), geri);
        }
    }
}
