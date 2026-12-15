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
        public int Yakalama;          // 0 yok, 1 yakalandı, 2 bırakıldı, 3 başarısız, 4 yakalandı ama robot dönemedi
        public bool Bozuldu;
        public int Foto;
        public int Portal;
        public int Kazanc, Gider, Net, Tp;
        public int[] Isaretler = new int[5];
        public List<string> Denemeler = new List<string>();
        public List<string> Olaylar = new List<string>();
        public string SirketNotu;
        /// <summary>Sarf ve geri getirilmeyen ekipman satırları ("2 x TUZ|8" biçiminde: ad|tutar).</summary>
        public List<string> Sarf = new List<string>();
        public int SarfGideri;
        /// <summary>O turda çekilen kareler: dosya adı ve altındaki not, aynı sırayla.</summary>
        public List<string> FotoDosya = new List<string>();
        public List<string> FotoNot = new List<string>();
    }

    [Serializable]
    public sealed class IlerlemeVerisi
    {
        public int Para = 120;
        public int TP;
        public int IsNo = 1;
        public bool EgitimBitti;
        public bool OdaKuruldu;
        public bool TanitimIzlendi;
        public bool AlistirmaBitti;
        public bool TasmaOldu;
        public bool TasmaHikayeGoruldu;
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
        /// <summary>Otomatik deneme turu (AROBOT_OTOTUR=1) ve ekran görüntüsü denemesi: oyuncunun gerçek ilerleme kaydına dokunmaz.</summary>
        public static readonly bool DenemeKaydi = !Application.isMobilePlatform && (ARaki.AR.Ayar.Ortam("OTOTUR") == "1" || !string.IsNullOrEmpty(ARaki.AR.Ayar.Ortam("SHOT_DIR")));
        static string Yol => Path.Combine(Application.persistentDataPath, DenemeKaydi ? "stillhouse_ototur.json" : "stillhouse_kayit.json");
        static string YedekYol => Path.Combine(Application.persistentDataPath, DenemeKaydi ? "stillhouse_ototur_yedek.json" : "stillhouse_kayit_yedek.json");
        public static bool TestModunda => File.Exists(YedekYol);
        /// <summary>
        /// Görüntü kaydı (yalnız PC): turun videosunu da saklar, oyunun kuralını değiştirmez. Günlük her turda zaten tutulur.
        /// Eski "deneme modu" anahtarı pili dolduruyor ve saldırıları kapatıyordu, o anahtar artık okunmaz (15 Ara).
        /// </summary>
        public static bool GoruntuKaydi
        {
            get => DenemeKaydi ? ARaki.AR.Ayar.Ortam("DENEME") != "0" : PlayerPrefs.GetInt("stillhouse_goruntu_kaydi", 0) == 1;
            set { PlayerPrefs.SetInt("stillhouse_goruntu_kaydi", value ? 1 : 0); PlayerPrefs.Save(); }
        }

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

        public static void Sifirla()
        {
            try { if (File.Exists(YedekYol)) File.Delete(YedekYol); } catch (Exception) { }
            _v = new IlerlemeVerisi();
            Kaydet();
        }

        /// <summary>Gerçek kaydı yedekleyip istenen seviye/aşamaya anında geçer; tek tıkla eski kayda dönülebilir.</summary>
        public static void TestSeviyesiSec(int seviye, bool tasmaOldu, bool sonsuz, bool egitim = false)
        {
            var mevcut = V;
            if (!File.Exists(YedekYol))
            {
                try { File.WriteAllText(YedekYol, JsonUtility.ToJson(mevcut)); }
                catch (Exception e) { Debug.LogWarning("[Ilerleme] yedek alınamadı: " + e.Message); }
            }
            int s = Mathf.Clamp(seviye, 1, 12);
            var yeni = new IlerlemeVerisi
            {
                TP = (s - 1) * SeviyeTp,
                IsNo = Mathf.Max(1, s),
                Para = s >= 6 ? 600 : (s >= 2 ? 320 : 120),
                EgitimBitti = !egitim,
                OdaKuruldu = true,
                TanitimIzlendi = true,
                TasmaOldu = tasmaOldu,
                TasmaHikayeGoruldu = tasmaOldu,
                SonIsYapildi = sonsuz,
                Son = sonsuz ? 1 : 0,
                RobotAdresi = mevcut.RobotAdresi,
                RobotOnu = mevcut.RobotOnu,
                GorunusRengi = mevcut.GorunusRengi,
            };
            if (s >= 4) { yeni.Yukseltmeler.Add("tuz_kese"); yeni.Yukseltmeler.Add("far"); }
            if (s >= 6) { yeni.Yukseltmeler.Add("batarya"); yeni.Yukseltmeler.Add("kapak"); }
            _v = yeni;
            Kaydet();
            Epostalar.Dagit();
        }

        /// <summary>Test modundan çıkıp yedeklenen gerçek oyuncu kaydına geri döner.</summary>
        public static bool GercekKaydaDon()
        {
            if (!File.Exists(YedekYol)) return false;
            try
            {
                var eski = JsonUtility.FromJson<IlerlemeVerisi>(File.ReadAllText(YedekYol));
                if (eski == null) return false;
                _v = eski;
                Kaydet();
                File.Delete(YedekYol);
                return true;
            }
            catch (Exception e)
            {
                Debug.LogWarning("[Ilerleme] gerçek kayıt geri yüklenemedi: " + e.Message);
                return false;
            }
        }

        public const int SeviyeTp = 100;
        public static int Seviye => 1 + V.TP / SeviyeTp;
        public static float SeviyeIlerleme => (V.TP % SeviyeTp) / (float)SeviyeTp;
        public const int YakalamaSeviyesi = 2, TasmaSeviyesi = 6, SonIsSeviyesi = 9;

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
        public static int PortalUcreti => V.TasmaOldu ? 0 : 20;
        /// <summary>Yalnız kayıtla tekrar denemelerinde (AROBOT_OLUMSUZ=1): uzun ölçüm turu yarıda bitmesin.</summary>
        public static bool Olumsuz => DenemeKaydi && ARaki.AR.Ayar.Ortam("OLUMSUZ") == "1";

        // Sarf ve kayıp bedelleri (15 Ara): tuz döküldükçe, mum ve ampul bitince, geri getirilmeyen alet tur sonunda kesilir
        public static int TurFiyati(TurAleti a) => a switch { TurAleti.Tuz => 4, TurAleti.Mum => 8, TurAleti.Ampul => 12, TurAleti.Diyapazon => 20, _ => 25 };
        public static int YakalamaFiyati(YakalamaAleti a) => a switch
        {
            YakalamaAleti.CamFanus => 35, YakalamaAleti.Gramofon => 50, YakalamaAleti.Termos => 40, YakalamaAleti.Ayna => 35, _ => 45
        };
        public static int SlotFiyati(Slot s) => !s.Dolu ? 0 : s.Yakalama ? YakalamaFiyati((YakalamaAleti)s.Alet) : s.Alet == (int)TurAleti.Tuz ? 0 : TurFiyati((TurAleti)s.Alet);

        /// <summary>Yakalama aletinin kurma mekanizması yükseltmesi (alet başına ayrı).</summary>
        public static string AletYukseltme(YakalamaAleti a) => a switch
        {
            YakalamaAleti.CamFanus => "hiz_fanus", YakalamaAleti.Gramofon => "hiz_gramofon", YakalamaAleti.Termos => "hiz_termos", YakalamaAleti.Ayna => "hiz_ayna", _ => "hiz_leyden"
        };
        public static float AletHizi(YakalamaAleti a) => Var(AletYukseltme(a)) ? 1.35f : 1f;

        public static int SigortaPrimi => Mathf.Min(95, 35 + V.Bozulma * 15);

        /// <summary>Robota takılan parçaların market fiyatı (id, SK). Bozulan robotun sigorta payı da buradan çıkar.</summary>
        public static readonly Dictionary<string, int> ParcaFiyati = new Dictionary<string, int>
        {
            { "batarya", 120 }, { "sessiz", 90 }, { "far", 80 }, { "tampon", 110 }, { "kapak", 140 }, { "lens", 100 }, { "tuz_kese", 60 }, { "anten", 130 }
        };
        /// <summary>Robot bozulunca bu parça için sigortaya eklenen pay: fiyatının dörtte biri. Parça oyuncuda kalır.</summary>
        public static int ParcaSigortasi(string id) => ParcaFiyati.TryGetValue(id, out int f) ? Mathf.RoundToInt(f * 0.25f) : 0;
        public static int DonanimSigortasi(out int adet)
        {
            int toplam = 0;
            adet = 0;
            foreach (var id in ParcaFiyati.Keys) if (Var(id)) { toplam += ParcaSigortasi(id); adet++; }
            return toplam;
        }

        static readonly string[] Adresler = { "41 Hollis Lane", "9 Marrow Court", "17 Ashgrove Road", "3 Wren Terrace", "41 Hollis Lane", "22 Pell Street", "9 Marrow Court", "41 Hollis Lane" };
        static readonly string[] VakaAdlari =
        {
            "Soğuk Koridor",
            "Gece Yarısı Tıkırtısı",
            "Kırık Floresan",
            "Bodrumdaki Yankı",
            "Üçüncü Ziyaret",
            "Sönen Şömine",
            "Kule Paraziti",
            "Ana Kule Kalibrasyonu",
        };
        public static string Adres(int isNo) => Adresler[(Mathf.Max(1, isNo) - 1) % Adresler.Length];
        public static string VakaAdi(int isNo) => VakaAdlari[(Mathf.Max(1, isNo) - 1) % VakaAdlari.Length];
    }

    public sealed class Eposta
    {
        public string Id, Kimden, Konu, Metin;
        public string[] Cevaplar;      // Operatör 7'ye iki seçenekli kısa yanıt (ilki yakınlık verir)
        public Func<IlerlemeVerisi, bool> Kosul;
    }

    /// <summary>
    /// Hikâye e-postaları (tamamen Türkçe). Şirket soğuk ve kurumsal yazar, Operatör 7 küçük harfle ve samimi.
    /// </summary>
    public static class Epostalar
    {
        static int Seviye(IlerlemeVerisi v) => 1 + v.TP / Ilerleme.SeviyeTp;

        public static readonly List<Eposta> Hepsi = new List<Eposta>
        {
            new Eposta { Id = "hosgeldin", Kimden = "Stillhouse İnsan Kaynakları", Konu = "Stillhouse Inc.'e Hoş Geldiniz",
                Metin = "Aramıza hoş geldiniz, Saha Operatörü.\n\nSaha robotunuz ilk ev görevleriniz için kalibre edildi. Bağlantının kesilmemesi için her eve sinyal kuleleri yerleştirildi. Kulelerin yerini değiştirmeyin.\n\nİlk göreviniz rehberli bir tespit çalışmasıdır. Bilgisayar ekranındaki adımları takip edin.\n\nStillhouse Inc. — Sessiz evler. Berrak zihinler.",
                Kosul = v => true },
            new Eposta { Id = "op7_1", Kimden = "operatör 7", Konu = "selam",
                Metin = "selam. 8 numaralı masadaki yeni operatör sensin değil mi\n\ndördüncü kattaki kahve makinesi bozuk para yutuyor. asansörün yanındakini kullan.\n\nbir şey soracağım. seni de aynı eve iki kez gönderdiler mi hiç",
                Cevaplar = new[] { "Henüz değil. Neden?", "Meşgulüm, sonra." }, Kosul = v => v.IsNo >= 2 },
            new Eposta { Id = "ekipman", Kimden = "Stillhouse Tedarik", Konu = "Ekipman Sorumluluğu",
                Metin = "Sahada tüketilen ve Kapı'dan geri getirilmeyen ekipmanın bedeli, görev sonunda hesabınızdan düşülür. Dökümü tur raporunuzda bulabilirsiniz.\n\nRobot bataryası yaklaşık sekiz dakikalık kesintisiz sürüşe yeter. Durduğunuzda daha yavaş tükenir. Bataryası biten robot ve üzerindekiler geri alınmaz. Kaybedilen robotun sigorta payı, üzerine takılan her parçayla artar.\n\nYerde bıraktığınız ekipmanı kimin aldığı bu departmanın konusu değildir.",
                Kosul = v => v.IsNo >= 2 },
            new Eposta { Id = "performans_1", Kimden = "Stillhouse Performans Ofisi", Konu = "Performans Değerlendirmesi",
                Metin = "Bu dönemdeki tespit doğruluğunuz kabul edilebilir sınırlar içindedir.\n\nDoğruluğunu koruyan operatörler yakalama görevleri için yetkilendirilir.",
                Kosul = v => v.IsNo >= 3 },
            new Eposta { Id = "yakalama_izni", Kimden = "Stillhouse Operasyon", Konu = "Yakalama Yetkisi Onaylandı",
                Metin = "Tebrikler. Artık yakalama sözleşmeleri için yetkilisiniz.\n\nYakalama aletleri portal üzerinden verilir. Yakalanan örnekler teslim edildiğinde B Deposuna aktarılır.\n\nSahada yakalamadan vazgeçebilirsiniz, tespit ücreti yine ödenir.",
                Kosul = v => Seviye(v) >= Ilerleme.YakalamaSeviyesi },
            new Eposta { Id = "op7_2", Kimden = "operatör 7", Konu = "hollis lane",
                Metin = "41 hollis lane. bu ay üçüncü kez.\n\naynı ev. her seferinde içinde başka bir şey var. ev temiz diyorlar.\n\nsinyal kulelerine hiç yakından baktın mı",
                Cevaplar = new[] { "Bana da Hollis Lane geldi.", "İşine bak bence." }, Kosul = v => Seviye(v) >= Ilerleme.YakalamaSeviyesi && v.IsNo >= 4 },
            new Eposta { Id = "kota", Kimden = "Stillhouse Operasyon", Konu = "Haftalık Kota",
                Metin = "Haftalık hedef: 3 yakalama.\n\nKota uyumu üç ayda bir incelenir. Beklentileri karşılayacağınıza güveniyoruz.",
                Kosul = v => Seviye(v) >= Ilerleme.YakalamaSeviyesi + 1 },
            new Eposta { Id = "op7_yok", Kimden = "Stillhouse İdari İşler", Konu = "7 Numaralı Masa",
                Metin = "7 numaralı çalışma masası yeniden tahsis edilmiştir.\n\nMasada bırakılan kişisel eşyalar beş iş günü sonunda imha edilecektir.",
                Kosul = v => Seviye(v) >= Ilerleme.YakalamaSeviyesi + 2 },
            new Eposta { Id = "bakim_kilavuzu", Kimden = "Stillhouse Arşiv", Konu = "Kule Bakım Kılavuzu (s. 14)",
                Metin = "KULE BAKIMI — BÖLÜM 4.2\n\nÇıkış gücü her zaman [ 3 ] altında tutulmalıdır.\nToplama döngüleri sırasında ________ aşmayın.\n\n(Sayfa kenarlarında el yazısı notlar var. 3 rakamı iki kez daire içine alınmış.)",
                Kosul = v => Seviye(v) >= Ilerleme.TasmaSeviyesi - 1 },
            new Eposta { Id = "tasma_sonrasi", Kimden = "Stillhouse Operasyon", Konu = "Planlanmamış Çevresel Dalgalanma",
                Metin = "Son ölçümler planlanmamış bir çevresel dalgalanma göstermektedir.\n\nNormal operasyonlara devam edin. İkinci bir duyuruya kadar portal ücretleri alınmayacaktır.\n\nHasarlı kuleleri uygun olduğunda onarın.",
                Kosul = v => v.TasmaOldu },
            new Eposta { Id = "depo_b", Kimden = "Stillhouse Operasyon", Konu = "B Deposu Doluluk Bildirimi",
                Metin = "B Deposu doluluk oranı: %31.\n\nGeçen ay aynı tarihte: %94.\n\nAradaki fark planlı sevkiyattan kaynaklanmaktadır. Sevkiyat adresleri operatörlerle paylaşılmaz.",
                Kosul = v => v.TasmaOldu && Seviye(v) >= Ilerleme.TasmaSeviyesi + 1 },
            new Eposta { Id = "son_is", Kimden = "Stillhouse Operasyon", Konu = "Rutin Kalibrasyon",
                Metin = "Ana kule için rutin kalibrasyon planlanmıştır.\n\nLütfen bir sonraki görevinizde ilgilenin.",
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
            if (id == "bilinmeyen") return new Eposta { Id = id, Kimden = "(bilinmeyen gönderen)", Konu = "", Metin = "oradaki kahve hâlâ berbat mı" };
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
            m.Append(v.Merhamet >= 3 ? "Kayıtlarınızda yakalanmadan bırakılan örnekler görünüyor. Bunun sadakat değil, muhakeme meselesi olduğuna inanıyoruz.\n\n"
                                     : "Kayıtlarınız örnek niteliğinde. Yönetim bağlılığınızı dikkate aldı.\n\n");
            if (v.HizliTamir > v.YavasTamir && v.HizliTamir > 0) m.Append("Son kriz sırasındaki hızlı müdahalenize özellikle değer veriyoruz.\n\n");
            m.Append(v.UyanikYakalanan >= v.UyanikKacilan ? "Aktif örnekler konusunda uzman bir operatör olarak " : "Dikkatli ve güvenilir bir operatör olarak ");
            m.Append("size Kule Operasyonları'nda yeni bir görev teklif ediyoruz. Kendi biriminizden doğrudan kule yönetimini üstleneceksiniz.\n\nBu görev maaş artışı ve özel bir ofis içerir.\n\nLütfen kararınızı bilgisayarınızdan onaylayın.");
            return new Eposta { Id = "teklif", Kimden = "Stillhouse Yönetim", Konu = "Yeni Görev Teklifi", Metin = m.ToString() };
        }

        public static string SirketNotu(OyunAsamasi a, bool dogru, bool bozuldu = false, bool teshisVar = true)
        {
            if (bozuldu) return "Saha birimi geri dönmedi. Yeni birim kaydınıza işlenmiştir.";
            if (!teshisVar) return "Teşhis bildirilmedi. Boş raporlar ücretlendirilmez.";
            if (a >= OyunAsamasi.Tasma) return dogru ? "Operasyonlar normal şekilde sürüyor." : "Düzensizlikler bekleniyor. Devam edin.";
            if (a == OyunAsamasi.Yakalama) return dogru ? "Örnek değeri kaydedildi." : "Doğruluk hedefin altında. Saha Kitabı'nı inceleyin.";
            return dogru ? "Performans kabul edilebilir sınırlar içinde." : "Tespit hatası kaydedildi.";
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
