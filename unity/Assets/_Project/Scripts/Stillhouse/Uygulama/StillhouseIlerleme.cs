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
        /// <summary>Hesap dökümü: "ad|tutar" satırları (gelir artı, kesinti eksi). Eski raporlarda boştur.</summary>
        public List<string> Hesap = new List<string>();
        /// <summary>Müşterinin ricası (Rica sırası, 0 yok) ve tutulup tutulmadığı.</summary>
        public int Rica;
        public bool RicaOldu;
        /// <summary>Robotun altına takılıp gelen eşya (Esyalar sırası), yoksa -1.</summary>
        public int Esya = -1;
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
        public int SeciliZorluk = 2;  // 1 Rahat, 2 Normal, 3 Zor
        // Davranış bayrakları (sonu değiştirmez, tonu değiştirir)
        public int Merhamet;
        public int Op7Yakinlik;
        public int ToplamFoto;
        public int HizliTamir;
        public int YavasTamir;
        public int UyanikYakalanan;
        public int UyanikKacilan;
        public int Bozulma;
        public int PrimBasamagi;      // robot kaybı bir basamak artırır, sağ salim dönüş bir basamak düşürür
        public int HaftalikYakalama;
        public List<string> Gelen = new List<string>();
        public List<string> Okunan = new List<string>();
        public List<string> Cevaplanan = new List<string>();
        /// <summary>Verilen yanıtlar: "postaId|0" ya da "postaId|1". Değişen fotoğrafın ilk görüldüğü iş de burada durur.</summary>
        public List<string> CevapKaydi = new List<string>();
        public List<int> Esyalar = new List<int>();   // bulunma sırasıyla
        public int Tohum;             // iş dosyaları ve gündelik yazışmaların sırası bundan çıkar
        public int DagitilanIs;       // gündelik yazışma en son hangi işte dağıtıldı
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
            FotoArsivi.KitabiBosalt();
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
        public static int PortalUcreti => V.TasmaOldu ? 0 : 25;
        public static int AktifZorluk => Mathf.Clamp(V.SeciliZorluk <= 0 ? 2 : V.SeciliZorluk, 1, 3);
        public static string ZorlukAdi(int z) => z <= 1 ? "RAHAT" : z >= 3 ? "ZOR" : "NORMAL";
        public static int KapiTamirUcreti(int darbe) => V.TasmaOldu || darbe <= 0 ? 0 : darbe * 15;
        /// <summary>Yalnız kayıtla tekrar denemelerinde (AROBOT_OLUMSUZ=1): uzun ölçüm turu yarıda bitmesin.</summary>
        public static bool Olumsuz => DenemeKaydi && ARaki.AR.Ayar.Ortam("OLUMSUZ") == "1";

        // Alet bedel referansları (saha sonunda malzeme/kayıp kesintisi yapılmaz)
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

        // Para dengesi (16 Ara): 12 işlik gidiş benzetimiyle seçildi. İyi tespit işi ortalama +110, yakalamalı iş +175…+250,
        // yanlış teşhis hafif eksi, robot kaybı bir işin kazancından pahalı. Acemi ilk işlerde borca batmasın diye prim yarım.
        public const int TeshisUcreti = 110, EgitimUcreti = 75, TemizUcreti = 30, TeslimUcreti = 130, SonIsUcreti = 220;
        public const int DenemeIsSayisi = 5, EnDusukBakiye = -100;
        public static bool DenemeSuresi => V.IsNo <= DenemeIsSayisi;
        public static int SigortaPrimi => Mathf.RoundToInt(Mathf.Min(200, 110 + Mathf.Max(0, V.PrimBasamagi) * 30) * (DenemeSuresi ? 0.5f : 1f));
        /// <summary>Gövde onarımı darbe sayısıyla hızlanarak artar: üçüncü darbeye kadar beklemek pahalıdır.</summary>
        public static int OnarimUcreti(int darbe) => darbe <= 0 ? 0 : darbe == 1 ? 25 : darbe == 2 ? 60 : 110;
        public static int FotoUcreti(bool tehlike) => Var("lens") ? (tehlike ? 60 : 35) : (tehlike ? 35 : 20);

        /// <summary>Varlık yakında ve kadrajın ortasındaysa kareye eklenen ücret.</summary>
        public static int KadrajUcreti => Var("lens") ? 15 : 10;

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

        public static string Adres(int isNo) => IsDosyasi.Al(isNo).Adres;
        public static string VakaAdi(int isNo) => IsDosyasi.Al(isNo).Vaka;
    }

    public sealed class Eposta
    {
        public string Id, Kimden, Konu, Metin;
        public string[] Cevaplar;      // iki seçenekli kısa yanıt (Operatör 7'de ilki yakınlık verir)
        public string[] Karsilik;      // seçilen yanıta gelen kısa karşılık, postanın altında belirir
        public string Foto;            // ekteki fotoğraf (Resources/Gorsel)
        public bool Gundelik;          // hikâyeyi taşımayan yazışma: her işten sonra en çok ikisi, karışık sırayla gelir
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
                Cevaplar = new[] { "Henüz değil. Neden?", "Meşgulüm, sonra." }, Karsilik = new[] { "hiç. gönderirlerse bana yaz", "tabii. sonra" }, Kosul = v => v.IsNo >= 2 },
            new Eposta { Id = "ekipman", Kimden = "Stillhouse Tedarik", Konu = "Ekipman Sorumluluğu",
                Metin = "Sahaya bırakılan aletler için ekstra ücret kesilmez ve malzemeleri geri taşımanız gerekmez.\n\nRobot bataryası sınırlıdır. Durduğunuzda daha yavaş tükenir. Hasar alan robotu Kapı'da onarabilir ya da portal açtığınızda ücretsiz onarım alabilirsiniz. Kaybedilen robotun sigorta payı, üzerine takılan her parçayla artar.",
                Kosul = v => v.IsNo >= 2 },
            new Eposta { Id = "performans_1", Kimden = "Stillhouse Performans Ofisi", Konu = "Performans Değerlendirmesi",
                Metin = "Bu dönemdeki tespit doğruluğunuz kabul edilebilir sınırlar içindedir.\n\nDoğruluğunu koruyan operatörler yakalama görevleri için yetkilendirilir.",
                Kosul = v => v.IsNo >= 3 },
            new Eposta { Id = "yakalama_izni", Kimden = "Stillhouse Operasyon", Konu = "Yakalama Yetkisi Onaylandı",
                Metin = "Tebrikler. Artık yakalama sözleşmeleri için yetkilisiniz.\n\nYakalama aletleri portal üzerinden verilir. Yakalanan örnekler teslim edildiğinde B Deposuna aktarılır.\n\nSahada yakalamadan vazgeçebilirsiniz, tespit ücreti yine ödenir.",
                Kosul = v => Seviye(v) >= Ilerleme.YakalamaSeviyesi },
            new Eposta { Id = "op7_2", Kimden = "operatör 7", Konu = "hollis lane",
                Metin = "41 hollis lane. bu ay üçüncü kez.\n\naynı ev. her seferinde içinde başka bir şey var. ev temiz diyorlar.\n\nsinyal kulelerine hiç yakından baktın mı",
                Cevaplar = new[] { "Bana da Hollis Lane geldi.", "İşine bak bence." }, Karsilik = new[] { "tahmin etmiştim. bir dahakine duvarlara bak, kulelerin arkasına", "bakıyorum zaten. sorun da bu" },
                Kosul = v => Seviye(v) >= Ilerleme.YakalamaSeviyesi && v.IsNo >= 4 },
            new Eposta { Id = "op7_foto", Kimden = "operatör 7", Konu = "ekte", Foto = "posta_ev",
                Metin = "dün gece 41 hollis lane'in önünden geçtim. iş yoktu, öyle geçtim\n\nev boş, elektriği de kesik. üst katın ışığı yanıyordu\n\nfotoğrafı sana yolluyorum, bende durmasın",
                Cevaplar = new[] { "Kim açmış?", "Bana gönderme." }, Karsilik = new[] { "kimse. onu diyorum işte", "haklısın. sildim say" },
                Kosul = v => v.Gelen.Contains("op7_2") && Seviye(v) < Ilerleme.YakalamaSeviyesi + 2 },
            new Eposta { Id = "kota", Kimden = "Stillhouse Operasyon", Konu = "Haftalık Kota",
                Metin = "Haftalık hedef: 3 yakalama.\n\nKota uyumu üç ayda bir incelenir. Beklentileri karşılayacağınıza güveniyoruz.",
                Kosul = v => Seviye(v) >= Ilerleme.YakalamaSeviyesi + 1 },
            new Eposta { Id = "op7_yok", Kimden = "Stillhouse İdari İşler", Konu = "7 Numaralı Masa", Foto = "posta_masa",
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

            // ---- gündelik yazışmalar: bina, komşu masalar, küçük tuhaflıklar (sırası ve zamanı her kayıtta başka)
            new Eposta { Id = "yemekhane", Gundelik = true, Kimden = "Stillhouse İdari İşler", Konu = "Haftalık Yemek Listesi",
                Metin = "Pazartesi: Mercimek çorbası, tavuk sote\nSalı: Kuru fasulye, pilav\nÇarşamba: Yemekhane kapalıdır\nPerşembe: Yemekhane dün kapalıydı. Işığı açık bırakan birim lütfen bildirsin\nCuma: Balık, salata\n\nMasalardaki tuzluklar geçici olarak toplanmıştır.",
                Kosul = v => v.IsNo >= 3 },
            new Eposta { Id = "kahve_1", Gundelik = true, Kimden = "Stillhouse Bina Yönetimi", Konu = "Kahve Makinesi",
                Metin = "Dördüncü kattaki kahve makinesi onarım için kapatılmıştır.\n\nMakinenin yuttuğu bozuk paralar iade edilmeyecektir.",
                Kosul = v => v.IsNo >= 3 },
            new Eposta { Id = "kahve_2", Gundelik = true, Kimden = "Stillhouse Bina Yönetimi", Konu = "Kahve Makinesi (2)",
                Metin = "Dördüncü kattaki kahve makinesi onarılmıştır.\n\nFişi takılı değilken de çalıştığı bildirilmiştir. Bu bir arıza sayılmaz.",
                Kosul = v => v.IsNo >= 6 && v.Gelen.Contains("kahve_1") },
            new Eposta { Id = "kahve_3", Gundelik = true, Kimden = "Stillhouse Bina Yönetimi", Konu = "Kahve Makinesi (3)",
                Metin = "Dördüncü kattaki kahve makinesi kaldırılmıştır.\n\nYerinden hâlâ kahve kokusu gelmesi beklenen bir durumdur.",
                Kosul = v => v.IsNo >= 10 && v.Gelen.Contains("kahve_2") },
            new Eposta { Id = "bitki_1", Gundelik = true, Kimden = "Tilda, Muhasebe", Konu = "Saksı",
                Metin = "Merhaba,\n\nAsansörün yanındaki saksıyı sulayan siz misiniz? Öyleyse teşekkür ederim. Yalnız günde bir kez yeter, toprağı hep ıslak.",
                Cevaplar = new[] { "Ben değilim.", "Evet, benim." }, Karsilik = new[] { "Tuhaf. Herkes öyle diyor.", "Öyle mi? Az önce başkası da evet dedi." },
                Kosul = v => v.IsNo >= 4 },
            new Eposta { Id = "bitki_2", Gundelik = true, Kimden = "Tilda, Muhasebe", Konu = "Saksı, yine",
                Metin = "Kimse üstlenmedi. Cumartesi binada kimse yokken de sulanmış.\n\nNöbetçiye sordum, kata çıkan olmamış. Bitki çok iyi görünüyor ama.",
                Kosul = v => v.IsNo >= 7 && v.Gelen.Contains("bitki_1") },
            new Eposta { Id = "bitki_3", Gundelik = true, Kimden = "Tilda, Muhasebe", Konu = "Saksı hakkında son kez",
                Metin = "Bitki plastikmiş. Bugün fark ettim.\n\nYine de bir yaprak daha açtı.",
                Kosul = v => v.IsNo >= 11 && v.Gelen.Contains("bitki_2") },
            new Eposta { Id = "slogan", Gundelik = true, Kimden = "Stillhouse Pazarlama", Konu = "Slogan Yarışması Sonucu",
                Metin = "Çalışanlar arası slogan yarışması sonuçlanmıştır. Katılan herkese teşekkür ederiz.\n\n\"Siz uyuyun, biz dinleriz\" önerisi hukuk birimince geri çevrilmiştir. Mevcut slogan kullanılmaya devam edecektir.\n\nSessiz evler. Berrak zihinler.",
                Kosul = v => v.IsNo >= 4 },
            new Eposta { Id = "cizim", Gundelik = true, Kimden = "Bayan Ardith Vance", Konu = "Oğlumun resmi", Foto = "posta_cizim",
                Metin = "Merhaba,\n\nOğlum robotunuzu çok sevmiş, resmini yaptı. Size göndermemi istedi.\n\nAltına da şunu yazdırdı: robotu çizdim, arkasındakini de çizdim.",
                Kosul = v => v.IsNo >= 4 },
            new Eposta { Id = "muhasebe_tuz", Gundelik = true, Kimden = "Stillhouse Muhasebe", Konu = "Açıklama Talebi: Tuz",
                Metin = "Masraf dökümünüzde \"tuz, 4 kilo\" kalemi görünmektedir.\n\nBu miktar bir saha görevi için olağan değildir. Kısa bir açıklama bekliyoruz.",
                Cevaplar = new[] { "Yemekhane içindi.", "İş gereği." }, Karsilik = new[] { "Kaydedildi. Yemekhane tuz kullanmıyor.", "Kaydedildi. Hangi iş olduğu sorulmayacaktır." },
                Kosul = v => v.IsNo >= 5 },
            new Eposta { Id = "asansor", Gundelik = true, Kimden = "Stillhouse Bina Yönetimi", Konu = "Asansör",
                Metin = "Asansör bir süredir beşinci katta da durmaktadır.\n\nBinamız dört katlıdır. Lütfen beşinci katta inmeyiniz.",
                Kosul = v => v.IsNo >= 5 },
            new Eposta { Id = "robot_bakim", Gundelik = true, Kimden = "Fenn, Teknik Servis", Konu = "Robotun bakımı", Foto = "posta_robot",
                Metin = "Selam,\n\nRobotunun bakımını yaptım. Tekerlerinden bir saç tokası, kuru nane ve bir süt dişi çıktı.\n\nAtayım mı?",
                Cevaplar = new[] { "Kalsın.", "At." }, Karsilik = new[] { "Kutuya koydum. Kutu sabah boştu, haberin olsun.", "Attım. Dişi iki kez attım." },
                Kosul = v => v.IsNo >= 5 },
            new Eposta { Id = "isg", Gundelik = true, Kimden = "Stillhouse İş Güvenliği", Konu = "Hatırlatma",
                Metin = "Saha dönüşünde ayakkabılarınızı değiştiriniz.\n\nÇalıştığınız adreslerden taş, anahtar ya da fotoğraf almayınız.\n\nEve iş götürmeyiniz. Bunu mecazi söylemiyoruz.",
                Kosul = v => v.IsNo >= 6 },
            new Eposta { Id = "piknik", Gundelik = true, Kimden = "Stillhouse İnsan Kaynakları", Konu = "Piknik Fotoğrafı", Foto = "posta_piknik",
                Metin = "Geçen ayki şirket pikniğinden bir kare ektedir. Güzel bir gündü.\n\nFotoğrafta kendinizi bulamazsanız bize yazınız. Bulursanız yazmanıza gerek yoktur.",
                Kosul = v => v.IsNo >= 5 },
            new Eposta { Id = "tatbikat", Gundelik = true, Kimden = "Stillhouse Bina Yönetimi", Konu = "Yangın Tatbikatı",
                Metin = "Dünkü tatbikat iki dakika kırk saniyede tamamlanmıştır. Katılımınız için teşekkür ederiz.\n\nToplanma alanında sayılan kişi: 214\nBordroda görünen kişi: 213\n\nFazla olan kişinin İnsan Kaynakları'na uğramasını rica ederiz.",
                Kosul = v => v.IsNo >= 7 },
            new Eposta { Id = "koridor", Gundelik = true, Kimden = "Stillhouse Bina Yönetimi", Konu = "Koridor Halısı", Foto = "posta_koridor",
                Metin = "Üçüncü kat koridorunun halısı yenilenmiştir.\n\nEski halıdaki izler yeni halıda da görülürse temizlik birimine haber veriniz. Silmeye çalışmayınız.",
                Kosul = v => v.IsNo >= 8 },
            new Eposta { Id = "yildonumu", Gundelik = true, Kimden = "Stillhouse İnsan Kaynakları", Konu = "Yıldönümünüz Kutlu Olsun",
                Metin = "Şirketimizdeki on birinci yılınızı kutlarız.\n\nBu iletinin size yanlışlıkla ulaştığını düşünüyorsanız bir şey yapmanıza gerek yoktur. Sistem kendini düzeltir.",
                Kosul = v => v.IsNo >= 8 },
            new Eposta { Id = "ilk_bina", Gundelik = true, Kimden = "Stillhouse Arşiv", Konu = "Arşiv Düzeltmesi", Foto = "posta_bina",
                Metin = "Şirketimizin ilk binasının fotoğrafı ektedir. Bina yıllar önce yanmış, yerine bir şey yapılmamıştır.\n\nFotoğrafın arkasında geçen salının tarihi yazılıdır. Tarih düzeltilmiştir.",
                Kosul = v => v.IsNo >= 9 },
            new Eposta { Id = "teknik_2", Gundelik = true, Kimden = "Fenn, Teknik Servis", Konu = "Ses kaydı",
                Metin = "Selam,\n\nRobotun hafızasında bir ses kaydı vardı. Biri \"geç kaldın\" diyor.\n\nSildim, yine geldi. Bu kez saati de söylüyor.",
                Kosul = v => v.IsNo >= 9 && v.Gelen.Contains("robot_bakim") },
            new Eposta { Id = "bekci", Gundelik = true, Kimden = "Gece bekçisi", Konu = "Masanız hakkında",
                Metin = "İyi geceler,\n\nSaat 03.14'te masanızda biri oturuyordu. Selam verdim, almadı. Kartına baktım, sizin kartınızdı.\n\nSiz o saatte evdeydiniz herhalde.",
                Cevaplar = new[] { "Evdeydim.", "Bendim." }, Karsilik = new[] { "Ben de öyle düşündüm. Işığı kapatıp çıktım.", "O zaman neden hiç arkanıza bakmadınız?" },
                Kosul = v => v.IsNo >= 10 },

            // ---- bir olayın ardından gelenler
            new Eposta { Id = "kayip_buro", Kimden = "Stillhouse Kayıp Eşya Bürosu", Konu = "Bulunan Eşyalar",
                Metin = "Sahadan dönen robotların altından zaman zaman eşya çıkmaktadır. Bunlar rapor dolabınızda saklanır.\n\nSahibi yazarsa geri gönderebilir ya da saklayabilirsiniz.\n\nSahibi yazar da eşyayı tanımazsa lütfen ikinci kez sormayınız.",
                Kosul = v => v.Esyalar.Count > 0 },
            new Eposta { Id = "robot_kaybi", Kimden = "Stillhouse Sigorta", Konu = "Kayıp Birim",
                Metin = "Kayıp birim bildiriminiz alınmıştır. Yeni biriminiz standa yerleştirilmiştir.\n\nKayıp birimlerin bir kısmı kendiliğinden dönmektedir. Dönen birimi içeri almayınız, bize haber veriniz.",
                Kosul = v => v.Bozulma >= 1 },
            new Eposta { Id = "kota_tebrik", Kimden = "Stillhouse Operasyon", Konu = "Kota Tamamlandı",
                Metin = "Haftalık hedefinizi tamamladınız. Bu başarı dosyanıza işlenmiştir.\n\nYeni haftalık hedef: 4 yakalama.",
                Kosul = v => v.Gelen.Contains("kota") && v.HaftalikYakalama >= 3 },
        };

        /// <summary>Koşulu tutan yeni e-postaları gelen kutusuna ekler. Yeni gelen sayısını döndürür.</summary>
        public static int Dagit()
        {
            var v = Ilerleme.V;
            int yeni = 0;
            void Ekle(string id) { if (!v.Gelen.Contains(id)) { v.Gelen.Add(id); yeni++; } }
            // Koşullara önce topluca bakılır: aynı gün gelen posta bir sonrakinin koşulunu açmaz
            var hazir = Hepsi.FindAll(e => !v.Gelen.Contains(e.Id) && e.Kosul(v));
            if (v.DagitilanIs != v.IsNo)
            {
                v.DagitilanIs = v.IsNo;
                var zar = IsDosyasi.Zar(v.IsNo, 5);
                var gundelik = hazir.FindAll(e => e.Gundelik);
                for (int hak = 0; hak < 2 && gundelik.Count > 0; hak++)
                {
                    int i = zar.Next(gundelik.Count);
                    Ekle(gundelik[i].Id);
                    gundelik.RemoveAt(i);
                }
                var son = v.Raporlar.Count > 0 ? v.Raporlar[0] : null;
                if (son != null && son.IsNo == v.IsNo - 1 && son.IsNo >= 2 && zar.NextDouble() < 0.5) Ekle("musteri_" + son.IsNo);
                // Robotun altından çıkan eşyanın sahibi bir iş sonra yazar
                foreach (int n in v.Esyalar) { var r = EsyaninRaporu(n); if (r == null || r.IsNo <= v.IsNo - 2) Ekle("esya_" + n); }
            }
            foreach (var e in hazir) if (!e.Gundelik) Ekle(e.Id);
            if (v.SonIsYapildi) Ekle("teklif");
            if (v.Son == 2 && v.Op7Yakinlik >= 2) Ekle("bilinmeyen");
            if (yeni > 0) Ilerleme.Kaydet();
            return yeni;
        }

        /// <summary>Verilen yanıt: 0 ilk seçenek, 1 ikinci, henüz yanıtlanmadıysa -1.</summary>
        public static int Cevap(string id)
        {
            foreach (var c in Ilerleme.V.CevapKaydi) if (c.Length == id.Length + 2 && c.StartsWith(id) && c[id.Length] == '|') return c[c.Length - 1] - '0';
            return -1;
        }

        public static void Cevapla(Eposta e, int secim)
        {
            var v = Ilerleme.V;
            if (v.Cevaplanan.Contains(e.Id)) return;
            v.Cevaplanan.Add(e.Id);
            v.CevapKaydi.Add(e.Id + "|" + secim);
            if (secim == 0 && e.Id.StartsWith("op7")) v.Op7Yakinlik++;
            if (secim == 0 && e.Id.StartsWith("esya_")) v.Para += Esyalar.IadeUcreti;
            Ilerleme.Kaydet();
        }

        /// <summary>Ekteki fotoğraf. Piknik karesi, ilk bakıldığı işten sonra yeniden açılınca artık aynı değildir.</summary>
        public static string EkFoto(Eposta e)
        {
            if (e.Id != "piknik") return e.Foto;
            var v = Ilerleme.V;
            string k = v.CevapKaydi.Find(c => c.StartsWith("piknik_bakis|"));
            if (k == null) { v.CevapKaydi.Add("piknik_bakis|" + v.IsNo); Ilerleme.Kaydet(); return e.Foto; }
            return int.TryParse(k.Substring(13), out int ilk) && v.IsNo > ilk ? e.Foto + "_2" : e.Foto;
        }

        static KayitliRapor EsyaninRaporu(int esya) => Ilerleme.V.Raporlar.Find(r => r.Esya == esya);

        static readonly Dictionary<string, Eposta> _uretilen = new Dictionary<string, Eposta>();

        public static Eposta Getir(string id)
        {
            if (string.IsNullOrEmpty(id)) return null;
            foreach (var e in Hepsi) if (e.Id == id) return e;
            if (id.StartsWith("musteri_") || id.StartsWith("esya_"))
            {
                // Metni tura göre kurulan postalar: bir kez kurulur, dil değişince yeniden
                string anahtar = id + (Dil.Ingilizce ? "|en|" : "|tr|") + Ilerleme.V.Tohum;
                if (_uretilen.TryGetValue(anahtar, out var u)) return u;
                int n = int.TryParse(id.Substring(id.IndexOf('_') + 1), out int s) ? s : -1;
                return _uretilen[anahtar] = id[0] == 'm' ? MusteriPostasi(id, n) : EsyaPostasi(id, n);
            }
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

        // Müşterinin iş sonrası yazısı: sonuca göre ton değişir, türün adı hiç geçmez
        static readonly string[] MusteriYakalandi = { "Dün gece ilk kez deliksiz uyuduk. Ne yaptıysanız teşekkür ederiz.", "Ev şimdi fazla sessiz. Buna da alışırız herhalde.", "Kahvaltıyı yine mutfakta yapıyoruz. Küçük bir şey ama bizim için büyük." };
        static readonly string[] MusteriDogru = { "Adını öğrenmek iyi geldi. Artık neden korktuğumuzu biliyoruz.", "Hâlâ orada, ama en azından ne istediğini biliyoruz. Evi ona göre düzenledik.", "Komşuya da anlattım. O da kendi evinden söz etmeye başladı." };
        static readonly string[] MusteriYanlis = { "Raporunuzda yazan her şeyi yaptık. Hiçbiri işe yaramadı.", "Raporu iki kez okuduk. Bizim evi anlatmıyor gibi.", "Dün gece daha da kötüydü. Yanlış kapıyı mı çaldık acaba?" };
        static readonly string[] MusteriBos = { "Robotunuz geldi, dolaştı, gitti. Ne bulduğunu kimse söylemedi.", "Bize boş bir rapor ulaştı. İmza yerinde bizim imzamız vardı, atmamıştık." };
        static readonly string[] MusteriKayip = { "Robotunuz hâlâ burada. Işığı sönük ama geceleri yer değiştiriyor.", "Robotunuzu kapının önüne koyduk. Sabah yine salondaydı.", "Salonda size ait bir şey kaldı. Kim alacak?" };
        static readonly string[] RicaTuttu = { "Ricamızı da unutmamışsınız, sağ olun.", "Söylediğimize dikkat etmişsiniz, çok teşekkür ederiz." };
        static readonly string[] RicaTutmadi = { "Bir tek ricamız vardı, o da olmamış.", "Rica ettiğimiz şeyi yazılı mı vermeliydik?" };

        static Eposta MusteriPostasi(string id, int isNo)
        {
            var r = Ilerleme.V.Raporlar.Find(x => x.IsNo == isNo);
            var d = IsDosyasi.Al(isNo);
            var z = IsDosyasi.Zar(isNo, 6);
            string Sec(string[] h) => Dil.Cevir(h[z.Next(h.Length)]);
            var e = new Eposta { Id = id, Kimden = d.Musteri, Konu = d.Adres };
            // Hollis Lane'in kiracıları: ikinci gidişten sonra hepsi aynı mektubu yazar
            if (d.Adres == "41 Hollis Lane" && isNo >= 5)
            {
                e.Metin = Dil.Cevir("Taşındığımızda ev temiz dediler. Bu hafta çıkıyoruz.") + "\n\n" + Dil.Cevir("Yeni kiracıya bir şey söylemeyin dediler, size söylüyorum.");
                return e;
            }
            string m = Sec(r == null ? MusteriDogru : r.Bozuldu ? MusteriKayip : r.Yakalama == 1 ? MusteriYakalandi : r.Teshis < 0 ? MusteriBos : r.Dogru ? MusteriDogru : MusteriYanlis);
            if (r != null && r.Rica != 0 && !r.Bozuldu) m += "\n\n" + Sec(r.RicaOldu ? RicaTuttu : RicaTutmadi);
            e.Metin = m;
            return e;
        }

        static Eposta EsyaPostasi(string id, int n)
        {
            if (n < 0 || n >= Esyalar.Hepsi.Length) return null;
            var b = Esyalar.Hepsi[n];
            var r = EsyaninRaporu(n);
            return new Eposta
            {
                Id = id, Kimden = r != null ? IsDosyasi.Al(r.IsNo).Musteri : "Stillhouse Kayıp Eşya Bürosu", Konu = b.konu, Metin = b.posta,
                Cevaplar = new[] { b.geri, b.kalsin }, Karsilik = new[] { b.geriYanit, b.kalsinYanit },
            };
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
            // Aynı not iki iş üst üste gelmez, havuz her kayıtta başka yerden başlar
            string Sec(params string[] h) => h[(Ilerleme.V.IsNo + (Ilerleme.V.Tohum & 0xff)) % h.Length];
            if (bozuldu) return Sec("Saha birimi geri dönmedi. Yeni birim kaydınıza işlenmiştir.", "Birim içeride kaldı. Adres bir süre ziyaret edilmeyecektir.", "Kayıp birim bildirildi. Aramaya çıkılmayacaktır.");
            if (!teshisVar) return Sec("Teşhis bildirilmedi. Boş raporlar ücretlendirilmez.", "Rapor boş geldi. Dosya açık bırakılmıştır.");
            if (a >= OyunAsamasi.Tasma)
                return dogru ? Sec("Operasyonlar normal şekilde sürüyor.", "Ölçümler beklenen aralıkta. Aralık bugün genişletilmiştir.", "Dalgalanma sürmektedir. Endişe edilecek bir durum tanımlanmamıştır.")
                             : Sec("Düzensizlikler bekleniyor. Devam edin.", "Tespit hatası bu dönem için olağandır.");
            if (a == OyunAsamasi.Yakalama)
                return dogru ? Sec("Örnek değeri kaydedildi.", "Kayıt işlendi. Depo bilgilendirildi.", "Adres yeniden kiraya uygundur.")
                             : Sec("Doğruluk hedefin altında. Saha Kitabı'nı inceleyin.", "Etiket ile bulgu uyuşmuyor. Etiket değiştirildi.", "Müşteriye temiz raporu gönderilmiştir.");
            return dogru ? Sec("Performans kabul edilebilir sınırlar içinde.", "Tespit kaydedildi. Adres temiz listesine alındı.", "Rapor eksiksiz. Müşteriye ayrıntı verilmemiştir.")
                         : Sec("Tespit hatası kaydedildi.", "Bulgular örtüşmüyor. Müşteriye temiz raporu gönderilmiştir.", "Teşhis düzeltildi. Bu seferlik ücret kesilmemiştir.");
        }
    }

    /// <summary>Saha Kitabı: docs/oyun-wiki.md'den (sahne kurucusu kopyalar) yaratık sayfalarını ve alet tablosunu okur.</summary>
    public static class SahaKitabi
    {
        public sealed class Sayfa { public string Baslik, Koken, Metin; }
        static List<Sayfa> _sayfalar;
        static bool _ingilizce;

        public static List<Sayfa> Sayfalar(TextAsset kaynak)
        {
            if (_sayfalar != null && _ingilizce == Dil.Ingilizce) return _sayfalar;
            _ingilizce = Dil.Ingilizce;
            if (_ingilizce) kaynak = Resources.Load<TextAsset>("oyun_wiki_en") ?? kaynak;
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
