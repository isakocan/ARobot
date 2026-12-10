using System;
using System.Collections.Generic;
using System.IO;
using UnityEngine;

namespace ARaki.Stillhouse
{
    [Serializable]
    public sealed class KayitliRapor
    {
        public int IsNo;
        public string Adres;
        public string Tarih;
        public int Asama;
        public int GercekTur;
        public int Teshis = -1;
        public bool Dogru;
        public bool YakalamaIsi;
        public int Yakalama;          // 0 yok, 1 yakalandı, 2 bırakıldı, 3 başarısız
        public bool Bozuldu;
        public int Foto;
        public int Portal;
        public int Kazanc, Gider, Net, Tp;
        public int[] Isaretler = new int[5];
        public List<string> Denemeler = new List<string>();
        public List<string> Olaylar = new List<string>();
        public string SirketNotu;
    }

    [Serializable]
    public sealed class IlerlemeVerisi
    {
        public int Para = 150;
        public int TP;
        public int IsNo = 1;
        public bool EgitimBitti;
        public bool TanitimIzlendi;
        public bool TasmaOldu;
        public bool SonIsYapildi;
        public int Son;               // 0 yok, 1 kabul, 2 istifa
        public int SonsuzZorluk = 2;
        // Davranış bayrakları (sonu değiştirmez, tonu değiştirir)
        public int Merhamet;
        public int Op7Yakinlik;
        public int ToplamFoto;
        public int HizliTamir;
        public int YavasTamir;
        public int UyanikYakalanan;
        public int UyanikKacilan;
        public int Bozulma;
        public int HaftalikYakalama;
        public List<string> Gelen = new List<string>();
        public List<string> Okunan = new List<string>();
        public List<string> Cevaplanan = new List<string>();
        public List<string> Yukseltmeler = new List<string>();
        public List<KayitliRapor> Raporlar = new List<KayitliRapor>();
        public int RobotOnu = 0;      // 0 kaput, 1 gizli, 2 kanca ucu
        public int GorunusRengi;
        public string RobotAdresi = "";
    }

    /// <summary>Oyuncunun ilerlemesi (para, TP, seviye, aşama, e-postalar, raporlar). Telefonda kalıcı JSON.</summary>
    public static class Ilerleme
    {
        static IlerlemeVerisi _v;
        static string Yol => Path.Combine(Application.persistentDataPath, "stillhouse_kayit.json");

        public static IlerlemeVerisi V
        {
            get
            {
                if (_v != null) return _v;
                try { if (File.Exists(Yol)) _v = JsonUtility.FromJson<IlerlemeVerisi>(File.ReadAllText(Yol)); }
                catch (Exception e) { Debug.LogWarning("[Ilerleme] okunamadı: " + e.Message); }
                if (_v == null) _v = new IlerlemeVerisi();
                return _v;
            }
        }

        public static void Kaydet()
        {
            try { File.WriteAllText(Yol, JsonUtility.ToJson(V)); }
            catch (Exception e) { Debug.LogWarning("[Ilerleme] yazılamadı: " + e.Message); }
        }

        public static void Sifirla() { _v = new IlerlemeVerisi(); Kaydet(); }

        public const int SeviyeTp = 100;
        public static int Seviye => 1 + V.TP / SeviyeTp;
        public static float SeviyeIlerleme => (V.TP % SeviyeTp) / (float)SeviyeTp;
        public const int YakalamaSeviyesi = 3, TasmaSeviyesi = 6, SonIsSeviyesi = 8;

        public static OyunAsamasi Asama
        {
            get
            {
                if (V.Son != 0) return OyunAsamasi.Sonsuz;
                if (Seviye >= TasmaSeviyesi) return OyunAsamasi.Tasma;
                if (Seviye >= YakalamaSeviyesi) return OyunAsamasi.Yakalama;
                return OyunAsamasi.Tespit;
            }
        }

        public static bool SonIsHazir => V.TasmaOldu && Seviye >= SonIsSeviyesi && !V.SonIsYapildi && V.Son == 0;
        public static bool SonSecimBekliyor => V.SonIsYapildi && V.Son == 0;
        public static bool Var(string y) => V.Yukseltmeler.Contains(y);
        public static int PortalUcreti => Asama >= OyunAsamasi.Tasma ? 0 : 25;
        public static int SigortaPrimi => 40 + V.Bozulma * 15;

        static readonly string[] Adresler = { "41 Hollis Lane", "9 Marrow Court", "17 Ashgrove Road", "3 Wren Terrace", "41 Hollis Lane", "22 Pell Street", "9 Marrow Court", "41 Hollis Lane" };
        public static string Adres(int isNo) => Adresler[(isNo - 1) % Adresler.Length];
    }

    public sealed class Eposta
    {
        public string Id, Kimden, Konu, Metin;
        public string[] Cevaplar;      // Operatör 7'ye iki seçenekli kısa yanıt (ilki yakınlık verir)
        public Func<IlerlemeVerisi, bool> Kosul;
    }

    /// <summary>
    /// Hikâye e-postaları. Şirket soğuk ve kurumsal İngilizce yazar, Operatör 7 küçük harfle. Sırrı doğrudan
    /// söyleyen metin yok (ince anlatım ilkesi). İlk taslak, metinler ayrıca güzelleştirilecek.
    /// </summary>
    public static class Epostalar
    {
        static int Seviye(IlerlemeVerisi v) => 1 + v.TP / Ilerleme.SeviyeTp;

        public static readonly List<Eposta> Hepsi = new List<Eposta>
        {
            new Eposta { Id = "hosgeldin", Kimden = "Stillhouse Human Resources", Konu = "Welcome to Stillhouse",
                Metin = "Welcome aboard, Field Operator.\n\nYour field unit has been calibrated to your household assignments. Signal towers are installed at each property to keep your unit connected. Do not remove or relocate towers.\n\nYour first assignment is a guided detection job. Follow the instructions on your console.\n\nStillhouse Inc. — Quiet homes. Clear minds.",
                Kosul = v => true },
            new Eposta { Id = "op7_1", Kimden = "operator 7", Konu = "hey",
                Metin = "hey. you're the new one at desk 8 right\n\nthe coffee machine on four eats coins. use the one by the lift.\n\nquestion. have you ever been sent to the same house twice",
                Cevaplar = new[] { "Not yet. Why?", "Busy. Later." }, Kosul = v => v.IsNo >= 2 },
            new Eposta { Id = "performans_1", Kimden = "Stillhouse Performance Office", Konu = "Performance Review",
                Metin = "Your detection accuracy for this period is within acceptable parameters.\n\nOperators who maintain accuracy are considered for containment clearance.",
                Kosul = v => v.IsNo >= 3 },
            new Eposta { Id = "yakalama_izni", Kimden = "Stillhouse Operations", Konu = "Containment Clearance Granted",
                Metin = "Congratulations. You are now cleared for containment contracts.\n\nContainment tools are issued through the portal. Contained specimens are transferred to Storage B upon delivery.\n\nYou may decline containment on site. Detection fees still apply.",
                Kosul = v => Seviye(v) >= Ilerleme.YakalamaSeviyesi },
            new Eposta { Id = "op7_2", Kimden = "operator 7", Konu = "hollis lane",
                Metin = "41 hollis lane. third time this month.\n\nsame house. different thing in it every time. they say the house is fine.\n\nyou ever look at the towers up close",
                Cevaplar = new[] { "I got Hollis Lane too.", "Just do the job." }, Kosul = v => Seviye(v) >= Ilerleme.YakalamaSeviyesi && v.IsNo >= 5 },
            new Eposta { Id = "kota", Kimden = "Stillhouse Operations", Konu = "Weekly Quota",
                Metin = "Weekly target: 3 containments.\n\nQuota adherence is reviewed quarterly. We trust you will meet expectations.",
                Kosul = v => Seviye(v) >= Ilerleme.YakalamaSeviyesi + 1 },
            new Eposta { Id = "op7_yok", Kimden = "Stillhouse Facilities", Konu = "Workstation 7",
                Metin = "Workstation 7 has been reassigned.\n\nPersonal items left at the workstation will be disposed of after five business days.",
                Kosul = v => Seviye(v) >= Ilerleme.YakalamaSeviyesi + 2 },
            new Eposta { Id = "bakim_kilavuzu", Kimden = "Stillhouse Archive", Konu = "Tower Maintenance Manual (p. 14)",
                Metin = "TOWER MAINTENANCE — SECTION 4.2\n\nOutput is to be kept below [ 3 ] at all times.\nDo not ~~exceed~~ ________ during collection cycles.\n\n(The page has been scanned with handwriting in the margins. The number 3 is circled twice.)",
                Kosul = v => Seviye(v) >= Ilerleme.TasmaSeviyesi - 1 },
            new Eposta { Id = "tasma_sonrasi", Kimden = "Stillhouse Operations", Konu = "Unscheduled Environmental Fluctuation",
                Metin = "Recent readings reflect an unscheduled environmental fluctuation.\n\nContinue normal operations. Portal fees are waived until further notice.\n\nRepair damaged towers when convenient.",
                Kosul = v => v.TasmaOldu },
            new Eposta { Id = "son_is", Kimden = "Stillhouse Operations", Konu = "Routine Calibration",
                Metin = "A routine calibration of the main tower has been scheduled.\n\nPlease attend to it on your next assignment.",
                Kosul = v => v.TasmaOldu && Seviye(v) >= Ilerleme.SonIsSeviyesi },
        };

        /// <summary>Koşulu tutan yeni e-postaları gelen kutusuna ekler. Yeni gelen sayısını döndürür.</summary>
        public static int Dagit()
        {
            var v = Ilerleme.V;
            int yeni = 0;
            foreach (var e in Hepsi)
                if (!v.Gelen.Contains(e.Id) && e.Kosul(v)) { v.Gelen.Add(e.Id); yeni++; }
            if (v.SonIsYapildi && !v.Gelen.Contains("teklif")) { v.Gelen.Add("teklif"); yeni++; }
            if (v.Son == 2 && v.Op7Yakinlik >= 2 && !v.Gelen.Contains("bilinmeyen")) { v.Gelen.Add("bilinmeyen"); yeni++; }
            if (yeni > 0) Ilerleme.Kaydet();
            return yeni;
        }

        public static Eposta Getir(string id)
        {
            foreach (var e in Hepsi) if (e.Id == id) return e;
            if (id == "teklif") return Teklif();
            if (id == "bilinmeyen") return new Eposta { Id = id, Kimden = "(unknown sender)", Konu = "", Metin = "is the coffee there still terrible" };
            return null;
        }

        public static int Okunmamis()
        {
            int n = 0;
            foreach (var g in Ilerleme.V.Gelen) if (!Ilerleme.V.Okunan.Contains(g)) n++;
            return n;
        }

        /// <summary>Son işten sonra gelen teklif: tonu davranış bayraklarına göre değişir.</summary>
        static Eposta Teklif()
        {
            var v = Ilerleme.V;
            var m = new System.Text.StringBuilder();
            m.Append(v.Merhamet >= 3 ? "Your record shows a number of uncontained releases. We are confident this was a matter of judgement, not loyalty.\n\n"
                                     : "Your record is exemplary. Management has taken note of your dedication.\n\n");
            if (v.HizliTamir > v.YavasTamir && v.HizliTamir > 0) m.Append("We particularly value your loyalty during the recent crisis.\n\n");
            m.Append(v.UyanikYakalanan >= v.UyanikKacilan ? "As a specialist in active specimens, " : "As a cautious and reliable operator, ");
            m.Append("you are offered a position in Tower Operations. You will oversee specimen generation directly, from your own unit.\n\nThe position includes a salary increase and a private office.\n\nPlease confirm your decision at your console.");
            return new Eposta { Id = "teklif", Kimden = "Stillhouse Executive Office", Konu = "A New Position", Metin = m.ToString() };
        }

        public static string SirketNotu(OyunAsamasi a, bool dogru)
        {
            if (a >= OyunAsamasi.Tasma) return dogru ? "Operations continue as normal." : "Irregularities are expected. Continue.";
            if (a == OyunAsamasi.Yakalama) return dogru ? "Specimen value noted." : "Accuracy below target. Review the Field Book.";
            return dogru ? "Performance within acceptable parameters." : "Detection error recorded.";
        }
    }

    /// <summary>Saha Kitabı: docs/oyun-wiki.md'den (sahne kurucusu kopyalar) yaratık sayfalarını ve alet tablosunu okur.</summary>
    public static class SahaKitabi
    {
        public sealed class Sayfa { public string Baslik, Koken, Metin; }
        static List<Sayfa> _sayfalar;

        public static List<Sayfa> Sayfalar(TextAsset kaynak)
        {
            if (_sayfalar != null) return _sayfalar;
            _sayfalar = new List<Sayfa>();
            if (kaynak == null) return _sayfalar;
            var satirlar = kaynak.text.Replace("\r", "").Split('\n');
            Sayfa s = null;
            var sb = new System.Text.StringBuilder();
            void Bitir() { if (s != null) { s.Metin = sb.ToString().Trim(); _sayfalar.Add(s); } sb.Clear(); s = null; }
            foreach (var ham in satirlar)
            {
                if (ham.StartsWith("### "))
                {
                    Bitir();
                    string b = ham.Substring(4).Trim();
                    int nokta = b.IndexOf(". ");
                    s = new Sayfa { Baslik = nokta >= 0 ? b.Substring(nokta + 2) : b };
                    continue;
                }
                if (s == null) continue;
                if (ham.StartsWith("## ") || ham.StartsWith("---")) { Bitir(); continue; }
                if (ham.StartsWith("*") && ham.EndsWith("*") && !ham.StartsWith("**")) { s.Koken = ham.Trim('*'); continue; }
                string t = ham.Replace("**", "");
                if (t.StartsWith("- ")) t = "•  " + t.Substring(2);
                sb.Append(t).Append('\n');
            }
            Bitir();
            return _sayfalar;
        }
    }
}
