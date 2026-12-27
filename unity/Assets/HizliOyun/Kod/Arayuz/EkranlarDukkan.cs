using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace HizliOyun
{
    /// <summary>Takılabilen her şey ve fiyatları (docs/hizli-oyun/1-tasarim.md).</summary>
    public sealed class Esya
    {
        public string Yuva, Id, Ad; public int Fiyat;
        public string Anahtar => Yuva + ":" + Id;
        static Esya E(string y, string id, string ad, int f) => new Esya { Yuva = y, Id = id, Ad = ad, Fiyat = f };
        public static readonly string[] Yuvalar = { "araba", "surucu", "iz", "neon", "sapka", "top", "korna" };
        public static readonly string[] YuvaAdlari = { "ARABA", "SÜRÜCÜ", "İZ", "NEON", "ŞAPKA", "TOP", "KORNA" };
        public static readonly string[] AcikSurucu = { "Cactus", "Panda", "Mushroom" };
        public static readonly List<Esya> Hepsi = Liste();

        static List<Esya> Liste()
        {
            var l = new List<Esya>
            {
                E("araba", "0", "Kırmızı", 0), E("araba", "1", "Yeşil", 150), E("araba", "2", "Mor", 150), E("araba", "3", "Sarı", 150), E("araba", "4", "Motosiklet", 400),
                E("araba", "5", "Pembe", 300), E("araba", "6", "Buz", 500), E("araba", "7", "Gece", 800), E("araba", "8", "Gece Motoru", 1000), E("araba", "9", "Altın Araba", 2000),
                E("iz", "duman", "Duman", 0), E("iz", "yildiz", "Yıldız", 100), E("iz", "kalp", "Kalp", 100), E("iz", "konfeti", "Konfeti", 200), E("iz", "gokkusagi", "Gökkuşağı", 250),
                E("iz", "baloncuk", "Baloncuk", 200), E("iz", "kar", "Kar", 250), E("iz", "nota", "Nota", 300), E("iz", "simsek", "Şimşek", 400), E("iz", "alev", "Alev", 500),
                E("neon", "", "Neonsuz", 0), E("neon", "mavi", "Mavi", 200), E("neon", "pembe", "Pembe", 200), E("neon", "yesil", "Yeşil", 200), E("neon", "mor", "Mor", 250), E("neon", "altin", "Sarı", 500), E("neon", "gokkusagi", "Gökkuşağı", 900),
                E("sapka", "", "Şapkasız", 0), E("sapka", "koni", "Koni", 80), E("sapka", "parti", "Parti", 120), E("sapka", "pervane", "Pervane", 200), E("sapka", "kovboy", "Kovboy", 200), E("sapka", "silindir", "Silindir", 250),
                E("sapka", "viking", "Viking", 300), E("sapka", "sihirbaz", "Sihirbaz", 400), E("sapka", "hale", "Hale", 600), E("sapka", "tac", "Taç", 0),
                E("korna", "", "Düz korna", 0), E("korna", "EF_EZGI1", "Ezgi 1", 60), E("korna", "EF_EZGI2", "Ezgi 2", 60), E("korna", "EF_EZGI3", "Ezgi 3", 60), E("korna", "EF_CUCARACHA", "Fiesta", 120),
                E("surucu", "Panda", "Panda", 0),
            };
            foreach (var t in TopTuru.Hepsi) l.Add(E("top", t.Id, t.Ad, t.Fiyat));
            foreach (var t in AvTuru.Hepsi) l.Add(E("surucu", t.Model, t.Ad, 0));
            l.Add(E("surucu", AvTuru.Ejder.Model, AvTuru.Ejder.Ad, 0));
            foreach (var (m, ad, f) in new[] { ("Penguin", "Penguen", 300), ("Bat", "Yarasa", 300), ("Deer", "Geyik", 400), ("Tree", "Fidan", 400), ("Skull", "Kurukafa", 600), ("Ghost", "Hortlak", 600), ("Cthulhu", "Ahtapot", 1000) }) l.Add(E("surucu", m, ad, f));
            return l;
        }

        public bool Acik(Kisi k, bool rekortmen) =>
            Yuva == "surucu" && !Satilir ? Array.IndexOf(AcikSurucu, Id) >= 0 || k.yakalanan.Contains(Id) : Id == "tac" ? rekortmen : Fiyat == 0 || k.acik.Contains(Anahtar);

        public string Kilit => Yuva == "surucu" && !Satilir ? "Safaride\nyakala" : Id == "tac" ? "Rekor kır" : Fiyat.ToString();
        public bool Satilir => Fiyat > 0;

        public bool Takili(Takili t) => Yuva == "araba" ? t.araba.ToString() == Id : Yuva == "surucu" ? t.surucu == Id : Yuva == "iz" ? t.iz == Id : Yuva == "neon" ? t.neon == Id : Yuva == "sapka" ? t.sapka == Id : Yuva == "top" ? TopTuru.Bul(t.top).Id == Id : t.korna == Id;

        public void Tak(Takili t)
        {
            switch (Yuva) { case "araba": t.araba = int.Parse(Id); break; case "surucu": t.surucu = Id; break; case "iz": t.iz = Id; break; case "neon": t.neon = Id; break; case "sapka": t.sapka = Id; break; case "top": t.top = Id; break; default: t.korna = Id; break; }
        }
    }

    /// <summary>Yakalama sonucu, ödül, garaj ve ekip menüsü.</summary>
    public sealed partial class Ekranlar
    {
        static Texture2D _izDoku;

        /// <summary>Eşyanın kart üzerindeki resmi.</summary>
        void EsyaResmi(Transform ust, Esya e, Takili t, int portre, float boy, Vector2 yer)
        {
            if (e.Yuva == "iz")
            {
                if (_izDoku == null) _izDoku = Parcaciklar.Doku();
                int hucre = Efekt.IzBicimi(e.Id);
                for (int i = 0; i < 5; i++)
                {
                    var r = Parca.Bos(ust, "Iz", Orta, yer + new Vector2((i - 2) * boy * 0.19f, (i % 2 == 0 ? -1 : 1) * boy * 0.07f), Vector2.one * boy * (0.18f + i * 0.045f)).gameObject.AddComponent<RawImage>();
                    r.texture = _izDoku; r.raycastTarget = false; r.uvRect = new Rect((float)hucre / Parcaciklar.Hucre, 0f, 1f / Parcaciklar.Hucre, 1f);
                    r.color = e.Id == "gokkusagi" ? Color.HSVToRGB(i / 5f, 0.75f, 1f) : Efekt.IzRengi(e.Id, i);
                }
                return;
            }
            if (e.Yuva == "korna" || ((e.Yuva == "sapka" || e.Yuva == "neon") && e.Id == ""))
            {
                Yaz(ust, true, Mathf.RoundToInt(boy * 0.34f), e.Yuva != "korna" ? "YOK" : e.Id == "" ? "BİP" : e.Id == "EF_EZGI1" ? "DO RE" : e.Id == "EF_EZGI2" ? "Mİ FA" : e.Id == "EF_EZGI3" ? "SOL LA" : "TA TA", TextAnchor.MiddleCenter, Orta, yer, new Vector2(boy * 1.4f, boy), 3);
                return;
            }
            if (e.Yuva == "araba") { var k = t.Kopya(); k.araba = int.Parse(e.Id); _portre.Araba(portre, k, false); }
            else if (e.Yuva == "neon") { var k = t.Kopya(); k.neon = e.Id; _portre.Araba(portre, k, false); }
            else if (e.Yuva == "surucu") _portre.Yaratik(portre, e.Id);
            else if (e.Yuva == "top") _portre.Top(portre, e.Id, 0.92f);
            else { var p = _portre.Parca(portre); var s = Sapka.Kur(_v, e.Id, p, 0.62f); s.transform.localPosition = new Vector3(0f, 0.16f, 0f); s.transform.localRotation = Quaternion.Euler(-12f, 20f, 0f); }
            _portre.Resim(ust, portre, Orta, yer, boy);
        }

        // ---------------------------------------------------------------- yakalama sonucu
        public void YakalaSonuc(List<AvTuru> l, int para, List<YakalaSkoru> skor, int sen, Action<int> ses, Action devam)
        {
            var k = Yeni("YakalaSonuc", 0.55f);
            var tur = new List<AvTuru>(); var adet = new Dictionary<AvTuru, int>();
            foreach (var t in l) { if (!adet.ContainsKey(t)) { adet[t] = 0; tur.Add(t); } adet[t]++; }
            tur.Sort((a, b) => b.Para.CompareTo(a.Para));
            if (tur.Count > 10) tur.RemoveRange(10, tur.Count - 10);
            var sol = Kutu(k, Ayarlar.Panel, Orta, new Vector2(-170, 46), new Vector2(1060, 520));
            Yaz(sol.transform, true, 60, l.Count > 0 ? l.Count + " YARATIK" : "BU SEFER OLMADI", TextAnchor.MiddleLeft, SolUst, new Vector2(44, -26), new Vector2(600, 80), 4);
            Hud.Altin(sol.transform, SagUst, new Vector2(-232, -40), 52);
            var pt = Yaz(sol.transform, true, 60, "0", TextAnchor.MiddleLeft, SagUst, new Vector2(-30, -26), new Vector2(190, 80), 4);
            pt.color = Ayarlar.Altin;
            var kart = new List<RectTransform>();
            if (tur.Count > 0)
            {
                _portre = Portre.Kur(_v, tur.Count, 256);
                int ustSira = tur.Count > 5 ? 5 : tur.Count;
                for (int i = 0; i < tur.Count; i++)
                {
                    int sira = i / 5, say = sira == 0 ? ustSira : tur.Count - 5;
                    float y = tur.Count > 5 ? 52 - sira * 196 : -46;
                    var c = Kutu(sol.transform, Satir, Orta, new Vector2((i % 5 - (say - 1) * 0.5f) * 200f, y), new Vector2(186, 182), 26f);
                    _portre.Yaratik(i, tur[i].Model).Oynat("Dance");
                    _portre.Resim(c.transform, i, Orta, new Vector2(0, 12), 160);
                    Yaz(c.transform, false, 22, tur[i].Ad, TextAnchor.MiddleCenter, OrtaAlt, new Vector2(0, 6), new Vector2(180, 30));
                    if (adet[tur[i]] > 1) Yaz(c.transform, true, 32, "x" + adet[tur[i]], TextAnchor.MiddleRight, SagUst, new Vector2(-12, -4), new Vector2(80, 44), 3).color = Ayarlar.Altin;
                    c.transform.localScale = Vector3.zero; kart.Add(c.rectTransform);
                }
            }
            else Yaz(sol.transform, false, 32, "Etrafa bak, halka küçülünce topu at.", TextAnchor.MiddleCenter, Orta, Vector2.zero, new Vector2(900, 60)).color = Soluk;

            var sag = Kutu(k, Ayarlar.Panel, Orta, new Vector2(550, 46), new Vector2(340, 520));
            Yaz(sag.transform, false, 26, "EN İYİLER", TextAnchor.MiddleCenter, new Vector2(0.5f, 1), new Vector2(0, -34), new Vector2(300, 40)).color = Soluk;
            // ilk dört. Oyuncu daha gerideyse son satırda kendi sırası durur
            for (int r = 0; r < Mathf.Min(4, skor.Count); r++)
            {
                int i = r == 3 && sen > 3 && sen < skor.Count ? sen : r;
                var s = Kutu(sag.transform, i == sen ? Ayarlar.KartYesil : Satir, new Vector2(0.5f, 1), new Vector2(0, -92 - r * 100), new Vector2(296, 84), 22f);
                Yaz(s.transform, false, 28, $"{i + 1}. {skor[i].ad}", TextAnchor.MiddleLeft, new Vector2(0, 0.5f), new Vector2(18, 0), new Vector2(180, 60)).color = i == 0 && i != sen ? Ayarlar.Altin : Color.white;
                Yaz(s.transform, true, 32, skor[i].para.ToString(), TextAnchor.MiddleRight, new Vector2(1, 0.5f), new Vector2(-18, 0), new Vector2(120, 60));
            }
            Dugme(k, "DEVAM", Ayarlar.AnaDugme, new Vector2(0, -284), new Vector2(420, 108), devam);
            float yas = -0.3f; int cikan = 0;
            _her = dt =>
            {
                yas += dt;
                for (int i = 0; i < kart.Count; i++)
                {
                    float u = (yas - i * 0.14f) / 0.28f;
                    if (u > 0f && i >= cikan) { cikan = i + 1; ses(i); }
                    float w = Mathf.Clamp01(u) - 1f;
                    kart[i].localScale = Vector3.one * (u <= 0f ? 0f : 1f + 2.7f * w * w * w + 1.7f * w * w);
                }
                Parca.Yaz(pt, Mathf.RoundToInt(para * Mathf.Clamp01(yas / (0.3f + 0.14f * kart.Count))).ToString());
            };
        }

        // ---------------------------------------------------------------- ödül
        /// <param name="l">en çok üç eşya. Boşsa hepsi alınmıştır, para verilir</param>
        public void Odul(Kisi kisi, List<Esya> l, int para, Action<Esya> sec, Action tekrar, Action siradaki, Action garaj)
        {
            var k = Yeni("OdulEkrani", 0.6f);
            var baslik = Yaz(k, true, 68, l.Count > 0 ? "ÖDÜLÜNÜ SEÇ" : $"HEPSİ SENİN, +{para} PARA", TextAnchor.MiddleCenter, Orta, new Vector2(0, 280), new Vector2(1200, 90), 5);
            var kart = new Image[l.Count]; bool secildi = l.Count == 0;
            var alt = Parca.Bos(k, "Dugmeler", Orta, Vector2.zero, Vector2.zero);
            Dugme(alt, "ANA MENÜ", Ayarlar.KoyuDugme, new Vector2(-430, -276), new Vector2(330, 108), siradaki);
            Dugme(alt, "TEKRAR", Ayarlar.AnaDugme, new Vector2(0, -276), new Vector2(430, 120), tekrar);
            Dugme(alt, "GARAJ", Ayarlar.KoyuDugme, new Vector2(430, -276), new Vector2(330, 108), garaj);
            alt.gameObject.SetActive(secildi);
            if (l.Count > 0) _portre = Portre.Kur(_v, l.Count, 360);
            int secim = -1; float yas = 0f;
            for (int i = 0; i < l.Count; i++)
            {
                int no = i; var e = l[i];
                kart[i] = Kutu(k, Ayarlar.KartMavi, Orta, new Vector2((i - (l.Count - 1) * 0.5f) * 400f, 24), new Vector2(360, 380), 40f);
                EsyaResmi(kart[i].transform, e, kisi.takili, i, e.Yuva == "iz" || e.Yuva == "korna" ? 190 : 270, new Vector2(0, 46));
                Yaz(kart[i].transform, true, 42, e.Ad.ToUpper(Hud.Tr), TextAnchor.MiddleCenter, OrtaAlt, new Vector2(0, 58), new Vector2(340, 56), 4);
                Yaz(kart[i].transform, false, 26, Esya.YuvaAdlari[Array.IndexOf(Esya.Yuvalar, e.Yuva)], TextAnchor.MiddleCenter, OrtaAlt, new Vector2(0, 24), new Vector2(340, 34)).color = Soluk;
                Basilir(kart[i], () =>
                {
                    if (secildi) return;
                    secildi = true; secim = no; sec(e);
                    for (int j = 0; j < kart.Length; j++) kart[j].color = j == no ? Ayarlar.KartYesil : Ayarlar.Renk(0x1B2440);
                    Parca.Yaz(baslik, "SENİN OLDU");
                    alt.gameObject.SetActive(true);
                });
            }
            _odulSec = i => { if (i < kart.Length) kart[i].GetComponent<BasmaTepkisi>().Basildi(); };
            _her = dt =>
            {
                yas += dt;
                for (int i = 0; i < kart.Length; i++)
                {
                    var r = kart[i].rectTransform; float u = Mathf.Clamp01((yas - i * 0.12f) / 0.3f);
                    float hedef = secildi ? (i == secim ? 40f : -8f) : 24f;
                    r.anchoredPosition = new Vector2(r.anchoredPosition.x, Mathf.Lerp(r.anchoredPosition.y, Mathf.Lerp(-600f, hedef, 1f - (1f - u) * (1f - u) * (1f - u)), yas < 1f && !secildi ? 1f : 1f - Mathf.Exp(-dt / 0.08f)));
                }
            };
        }
        Action<int> _odulSec;
        public void OdulSec(int i) => _odulSec?.Invoke(i);

        /// <summary>Garajdan dönünce: bir daha ya da sıradaki oyuncu.</summary>
        public void Secenek(string baslik, Action tekrar, Action siradaki)
        {
            var k = Yeni("Secenek", 0.6f);
            Yaz(k, true, 72, baslik, TextAnchor.MiddleCenter, Orta, new Vector2(0, 110), new Vector2(1200, 100), 5);
            Dugme(k, "ANA MENÜ", Ayarlar.KoyuDugme, new Vector2(-240, -60), new Vector2(420, 130), siradaki);
            Dugme(k, "TEKRAR", Ayarlar.AnaDugme, new Vector2(240, -60), new Vector2(420, 130), tekrar);
        }

        // ---------------------------------------------------------------- garaj
        public void Garaj(Kisi kisi, bool rekortmen, int yuva, string not, Action<Esya> bas, Action<int> yuvaSec, Action geri)
        {
            var k = Yeni("Garaj", 0.62f);
            var l = Esya.Hepsi.FindAll(e => e.Yuva == Esya.Yuvalar[yuva]);
            _portre = Portre.Kur(_v, l.Count + 1, 256);
            Yaz(k, true, 56, kisi.ad.ToUpper(Hud.Tr), TextAnchor.MiddleLeft, Orta, new Vector2(-560, 296), new Vector2(400, 74), 4);
            Hud.Altin(k, Orta, new Vector2(-735, 232), 44);
            Yaz(k, true, 48, kisi.para.ToString(), TextAnchor.MiddleLeft, Orta, new Vector2(-590, 232), new Vector2(230, 60), 4).color = Ayarlar.Altin;

            var sol = Kutu(k, Ayarlar.KartMavi, Orta, new Vector2(-560, -24), new Vector2(400, 430), 40f);
            if (Esya.Yuvalar[yuva] == "top") _portre.Top(l.Count, kisi.takili.top, 0.90f); else _portre.Araba(l.Count, kisi.takili);
            _portre.Resim(sol.transform, l.Count, Orta, new Vector2(0, 10), 390);
            if (!string.IsNullOrEmpty(not)) Yaz(sol.transform, false, 28, not, TextAnchor.MiddleCenter, OrtaAlt, new Vector2(0, 16), new Vector2(390, 40), 3);

            for (int i = 0; i < Esya.Yuvalar.Length; i++)
            {
                int no = i;
                var s = Kutu(k, i == yuva ? Ayarlar.AnaDugme : Ayarlar.KoyuDugme, Orta, new Vector2(-253 + i * 151, 290), new Vector2(143, 72), 30f);
                Yaz(s.transform, true, 24, Esya.YuvaAdlari[i], TextAnchor.MiddleCenter, Orta, Vector2.zero, new Vector2(139, 60), 3);
                Basilir(s, () => yuvaSec(no));
            }
            bool cok = l.Count > 10; int sutun = l.Count > 15 ? 7 : 5;
            float adim = 1060f / sutun, en = adim - 12f, boy = cok ? 152f : 250f;
            for (int i = 0; i < l.Count; i++)
            {
                var e = l[i]; bool acik = e.Acik(kisi, rekortmen), takili = e.Takili(kisi.takili);
                var c = Kutu(k, takili ? Ayarlar.Altin : Ayarlar.KoyuDugme, Orta, new Vector2(-330 + adim * (i % sutun + 0.5f), (cok ? 162 : 70) - i / sutun * (boy + 12)), new Vector2(en, boy), 28f);
                Kutu(c.transform, Ayarlar.Renk(acik ? 0x1B2848 : 0x121828), Orta, Vector2.zero, new Vector2(en - 12, boy - 12), 22f);
                EsyaResmi(c.transform, e, kisi.takili, i, cok ? (e.Satilir && !acik ? 88 : 116) : 150, new Vector2(0, cok ? (e.Satilir && !acik ? 24 : 14) : 34));
                if (!acik && !e.Satilir) Kutu(c.transform, new Color(0.04f, 0.06f, 0.11f, 0.72f), Orta, Vector2.zero, new Vector2(en - 12, boy - 12), 22f);
                var ad = Yaz(c.transform, false, sutun > 5 ? 19 : cok ? 22 : 26, e.Ad, TextAnchor.MiddleCenter, OrtaAlt, new Vector2(0, acik && !cok ? 22 : !cok ? 46 : e.Satilir && !acik ? 34 : 8), new Vector2(en, 32));
                if (!acik)
                {
                    if (e.Satilir)
                    {
                        Hud.Altin(c.transform, OrtaAlt, new Vector2(-34, cok ? 9 : 14), cok ? 24 : 30);
                        Yaz(c.transform, true, cok ? 23 : 28, e.Fiyat.ToString(), TextAnchor.MiddleLeft, OrtaAlt, new Vector2(cok ? 32 : 40, cok ? 3 : 10), new Vector2(90, 38)).color = kisi.para >= e.Fiyat ? Ayarlar.Altin : Soluk;
                    }
                    else { ad.color = Soluk; Yaz(c.transform, false, 20, e.Kilit, TextAnchor.MiddleCenter, Orta, new Vector2(0, 6), new Vector2(en, 30), 3); }
                }
                Basilir(c, () => bas(e));
            }
            Parca.Dugme(k, _v.buyukYazi, "GERİ", Ayarlar.KoyuDugme, SolAlt, new Vector2(60, 26), new Vector2(190, 70), geri);
        }

        // ---------------------------------------------------------------- ayarlar ve ekip menüsü (iki sekme)
        /// <param name="durum">null: alttaki durum yazısı yerine ANA MENÜ (oyunun ortasında)</param>
        public void Ekip(Func<string> durum, int sekme, int sekmeSayisi, Action<int> sekmeSec, List<AyarSatiri> satir, string kapatYazi, Action kapat, Action anaMenu)
        {
            var k = Yeni("EkipMenusu", 0.72f);
            Yaz(k, true, 52, "AYARLAR", TextAnchor.MiddleLeft, Orta, new Vector2(-575, 290), new Vector2(300, 74), 4);
            string[] sekmeler = { "KONTROL", "SES VE GÖRÜNTÜ", "ROBOT VE PİST" };
            for (int i = 0; i < sekmeSayisi; i++)
            {
                int no = i;
                var b = Kutu(k, i == sekme ? Ayarlar.KartMavi : Ayarlar.KoyuDugme, Orta, new Vector2(-268 + i * 292, 290), new Vector2(280, 72), 28f);
                Yaz(b.transform, true, 23, sekmeler[i], TextAnchor.MiddleCenter, Orta, Vector2.zero, new Vector2(272, 64), 2);
                Basilir(b, () => sekmeSec(no));
            }
            for (int i = 0; i < satir.Count; i++)
            {
                var a = satir[i]; var sag = new Vector2(1f, 0.5f);
                var s = Kutu(k, a.Emin ? Ayarlar.Renk(0xB3261E) : a.Acik ? Ayarlar.KoyuDugme : new Color(0.13f, 0.16f, 0.24f, 0.88f), Orta, new Vector2(i % 2 == 0 ? -370 : 370, 174 - i / 2 * 116), new Vector2(710, 96), 30f);
                int n = a.Secenek == null ? 0 : a.Secenek.Length, enUzun = 0;
                if (a.Secenek != null) foreach (var metin in a.Secenek) enUzun = Math.Max(enUzun, Parca.Cevir(metin).Length);
                float en = n == 4 ? 102f : n == 3 ? (enUzun > 9 ? Mathf.Min(144f, enUzun * 11f + 22f) : 122f) : (enUzun > 10 ? Mathf.Min(232f, Mathf.Max(142f, enUzun * 12f + 16f)) : 142f);
                float yuvaEn = n > 0 ? en * n + 10f : 0f, adEn = n > 0 ? Mathf.Max(180f, 710f - yuvaEn - 66f) : 646f;
                var adYazi = Yaz(s.transform, false, 28, a.Ad, TextAnchor.MiddleLeft, new Vector2(0f, 0.5f), new Vector2(32f, 0f), new Vector2(adEn, 64));
                adYazi.color = a.Acik ? Color.white : new Color(1, 1, 1, 0.35f);
                adYazi.resizeTextForBestFit = true; adYazi.resizeTextMinSize = 20; adYazi.resizeTextMaxSize = 28;
                if (a.Secenek == null)
                {
                    if (a.Anahtar)      // aç kapa anahtarı
                    {
                        var ray = Parca.Resim(s.transform, Parca.Hap, a.Secili == 1 ? Ayarlar.KartYesil : new Color(0f, 0f, 0f, 0.42f), sag, new Vector2(-28, 0), new Vector2(104, 54));
                        Parca.Resim(ray.transform, Parca.Daire, a.Secili == 1 ? Color.white : new Color(1f, 1f, 1f, 0.55f), Orta, new Vector2(a.Secili == 1 ? 25 : -25, 0), new Vector2(42, 42));
                    }
                    else if (a.Acik && !a.Emin) { var ok = Parca.Resim(s.transform, Parca.Ok, new Color(1f, 1f, 1f, 0.55f), sag, new Vector2(-44, 0), new Vector2(34, 34)); ok.rectTransform.pivot = Orta; ok.rectTransform.anchoredPosition = new Vector2(-50, 0); ok.transform.localRotation = Quaternion.Euler(0f, 0f, -90f); }
                    if (a.Acik) Basilir(s, a.Bas);
                    continue;
                }
                // bütün seçenekler yan yana, seçili olan dolu
                var yuva = Parca.Resim(s.transform, Parca.Hap, new Color(0f, 0f, 0f, a.Acik ? 0.36f : 0.18f), sag, new Vector2(-20, 0), new Vector2(yuvaEn, 64));
                for (int j = 0; j < n; j++)
                {
                    int no = j; bool sec = j == a.Secili;
                    var b = Parca.Resim(yuva.transform, Parca.Hap, sec ? (a.Acik ? Ayarlar.KartMavi : new Color(1f, 1f, 1f, 0.12f)) : new Color(0f, 0f, 0f, 0f), Orta, new Vector2((j - (n - 1) * 0.5f) * en, 0), new Vector2(en, 54));
                    var secYazi = Yaz(b.transform, false, 22, a.Secenek[j], TextAnchor.MiddleCenter, Orta, Vector2.zero, new Vector2(en - 8f, 50), sec ? 2 : 0);
                    secYazi.color = !a.Acik ? new Color(1f, 1f, 1f, 0.35f) : sec ? Color.white : Soluk;
                    secYazi.resizeTextForBestFit = true; secYazi.resizeTextMinSize = 16; secYazi.resizeTextMaxSize = 22;
                    if (a.Acik) { b.raycastTarget = true; b.gameObject.AddComponent<BasmaTepkisi>().Basildi = () => { if (!sec) a.Sec(no); }; }
                }
            }
            Parca.Dugme(k, _v.buyukYazi, kapatYazi, Ayarlar.AnaDugme, Orta, new Vector2(605, 290), new Vector2(240, 78), kapat);
            if (durum == null) { Dugme(k, "ANA MENÜ", Ayarlar.KoyuDugme, new Vector2(0, -236), new Vector2(420, 96), anaMenu); return; }
            var d = Kutu(k, Ayarlar.Panel, OrtaAlt, new Vector2(0, 34), new Vector2(1450, 118));
            var t = Yaz(d.transform, false, 28, "", TextAnchor.MiddleLeft, Orta, Vector2.zero, new Vector2(1370, 100));
            _her = _ => Parca.Yaz(t, durum());
        }

        // ---------------------------------------------------------------- gösteri
        public void Gosteri(List<(string ad, float sure)> skor, List<YakalaSkoru> yakala, Action bas)
        {
            var k = Yeni("Gosteri", 0f);
            Basilir(_acik.transform.GetChild(0).GetComponent<Image>(), bas);
            Destroy(_acik.transform.GetChild(0).GetComponent<BasmaTepkisi>());      // büyük alan basınca küçülmesin
            _acik.transform.GetChild(0).gameObject.AddComponent<SadeBasma>().Basildi = bas;
            Yaz(k, true, 92, "MİNİ PİST", TextAnchor.MiddleLeft, SolUst, new Vector2(70, -26), new Vector2(700, 110), 6);
            void Liste(string ad, float y, List<(string, string)> l)
            {
                if (l.Count == 0) return;
                var p = Kutu(k, Ayarlar.Panel, SolUst, new Vector2(70, y), new Vector2(400, 66 + l.Count * 52), 28f);
                Yaz(p.transform, false, 24, ad, TextAnchor.MiddleLeft, SolUst, new Vector2(26, -16), new Vector2(340, 34)).color = Soluk;
                for (int i = 0; i < l.Count; i++)
                {
                    Yaz(p.transform, false, 30, $"{i + 1}. {l[i].Item1}", TextAnchor.MiddleLeft, SolUst, new Vector2(26, -54 - i * 52), new Vector2(230, 46)).color = i == 0 ? Ayarlar.Altin : Color.white;
                    Yaz(p.transform, true, 30, l[i].Item2, TextAnchor.MiddleRight, SagUst, new Vector2(-26, -54 - i * 52), new Vector2(140, 46));
                }
            }
            Liste("YARIŞ", -156, skor.ConvertAll(x => (x.ad, Hud.Sure(x.sure))));
            Liste("SAFARI", -156 - (skor.Count > 0 ? 82 + skor.Count * 52 : 0), yakala.ConvertAll(x => (x.ad, x.para.ToString())));
            var bh = Kutu(k, Ayarlar.AnaDugme, OrtaAlt, new Vector2(0, 34), new Vector2(640, 84), 42f);
            var b = Yaz(bh.transform, true, 42, "OYNAMAK İÇİN DOKUN", TextAnchor.MiddleCenter, Orta, Vector2.zero, new Vector2(640, 70), 3);
            _her = _ => { var c = b.color; c.a = 0.7f + 0.3f * Mathf.Sin(Time.time * 2.5f); b.color = c; };
        }
    }

    /// <summary>Ayarlar ekranının bir satırı: seçenekli (hepsi yan yana görünür), aç kapa anahtarı ya da bir iş yapan düğme.</summary>
    public sealed class AyarSatiri
    {
        public string Ad; public bool Acik = true, Anahtar, Emin; public string[] Secenek; public int Secili; public Action<int> Sec; public Action Bas;
        public static AyarSatiri Secmeli(string ad, string[] secenek, int secili, Action<int> sec, bool acik = true) => new AyarSatiri { Ad = ad, Secenek = secenek, Secili = secili, Sec = sec, Acik = acik };
        public static AyarSatiri AcKapa(string ad, bool deger, Action bas) => new AyarSatiri { Ad = ad, Anahtar = true, Secili = deger ? 1 : 0, Bas = bas };
        public static AyarSatiri Is(string ad, bool acik, Action bas, bool emin = false) => new AyarSatiri { Ad = ad, Acik = acik, Bas = bas, Emin = emin };
    }

    /// <summary>Küçülmeden basılan alan.</summary>
    public sealed class SadeBasma : MonoBehaviour, UnityEngine.EventSystems.IPointerClickHandler
    {
        public Action Basildi;
        public void OnPointerClick(UnityEngine.EventSystems.PointerEventData e) => Basildi?.Invoke();
    }
}
