using System;
using System.Collections.Generic;
using UnityEngine;

namespace ARaki.Stillhouse
{
    /// <summary>Evin o geceki hâli. Hangi aletin kendi kendine oynayabileceğini belirler, varlıkla ilgisi yoktur.</summary>
    public enum OrtamSarti { Sakin, Firtina, Cereyan, Tren, Doseme, Sokak }

    /// <summary>Varlığın o geceki ruh hâli: sakinse geç, sinirliyse çabuk huzursuzlanır.</summary>
    public enum RuhHali { Olagan, Sakin, Sinirli }

    /// <summary>Müşterinin küçük ricası. Tutulursa ödenir, tutulmazsa ceza yoktur.</summary>
    public enum Rica { Yok, Album, Sessiz, AzFar, PortalYok, TuzYok, MumYok, ButunKuleler }

    /// <summary>
    /// Bir işin dosyası: adres, müşteri, evin ve varlığın o geceki hâli, müşterinin ricası. Kaydın tohumundan ve iş
    /// numarasından üretilir: dosya yeniden açılınca aynıdır, her kayıtta başkadır. Müşterinin sözleri evin ve varlığın
    /// hâlini sezdirir, türünü asla ele vermez.
    /// </summary>
    public sealed class IsDosyasi
    {
        /// <summary>Ricanın sınırları: hızlı viteste ve farı açık geçebilecek toplam süre (sn).</summary>
        public const float SessizSinir = 2f, FarSinir = 60f;

        public int IsNo, EvFoto;
        public string Adres, Vaka, Musteri;
        /// <summary>Müşterinin sözleri, cümle cümle (Dil.Birlestir ile gösterilir).</summary>
        public string[] Ifade;
        public OrtamSarti Ortam;
        public RuhHali Ruh;
        public Rica Rica;

        public string RicaMetni => RicaBilgi[(int)Rica].metin;
        public string RicaKisa => RicaBilgi[(int)Rica].kisa;
        public int RicaUcreti => RicaBilgi[(int)Rica].ucret;

        public TurAleti? YaniltanAlet => Ortam switch
        {
            OrtamSarti.Firtina => TurAleti.Ampul,
            OrtamSarti.Cereyan => TurAleti.Mum,
            OrtamSarti.Tren => TurAleti.Diyapazon,
            OrtamSarti.Doseme => TurAleti.Tuz,
            OrtamSarti.Sokak => TurAleti.Prizma,
            _ => (TurAleti?)null,
        };

        const string Hollis = "41 Hollis Lane";
        // Adres, ev fotoğrafı, müşteri. Hollis Lane'de her gidişte başka kiracı oturur
        static readonly (string adres, int foto, string musteri)[] Evler =
        {
            (Hollis, 9, ""),
            ("9 Marrow Court", 5, "Bayan Ardith Vance"),
            ("17 Ashgrove Road", 1, "Bay ve Bayan Colby"),
            ("3 Wren Terrace", 0, "Bay Nils Harrow"),
            ("22 Pell Street", 4, "Bay Osric Dunn, terzi"),
            ("55 Quarry Hill", 8, "Bayan Ingrid Falk"),
            ("2 Saltmarsh Row", 7, "Kaptan Elias Moor, emekli"),
            ("30 Linden Avenue", 2, "Bayan June Whitlock"),
            ("12 Orchard Farm", 6, "Bay Amos Reed"),
            ("8 Kettle Row", 3, "Bayan Maud Ellery"),
        };
        static readonly string[] Kiracilar = { "Bay Peter Lang", "Bayan Ruth Keller", "Bay ve Bayan Ames", "Bay Leon Marsh", "Bayan Ivy Cole" };
        // Hikâyenin ilk sekiz adresi sabittir (üç kez Hollis Lane), sonrası her kayıtta başka sırayla gelir
        static readonly int[] IlkSira = { 0, 1, 2, 3, 0, 4, 1, 0 };

        static readonly string[] Vakalar =
        {
            "Gece Yarısı Tıkırtısı", "Uzun Koridor", "Tavan Arası", "Boş Beşik", "Üçüncü Ziyaret", "Çekmecedeki Düğmeler", "Kapanmayan Kapı", "Merdiven Altı",
            "Duvar Kâğıdının Altı", "İkinci Tabak", "Alt Kattaki Saat", "Yarım Kalan Mektup", "Sırtı Dönük Sandalye", "Kilitli Oda", "Camdaki Parmak İzi", "Islak Paspas",
        };

        static readonly string[] Gundelik =
        {
            "Kedi üç gündür mutfağa girmiyor.",
            "Çocuklar bu odada oynamak istemiyor, nedenini söylemiyorlar.",
            "Misafirler geceye kalmadan kalkıyor.",
            "Eşim evi satalım diyor, ben daha perdeleri yeni taktım.",
            "Köpek bütün gece aynı köşeye bakıyor.",
            "Evi üç ay önce aldık, emlakçı bir şey söylememişti.",
            "Sofraya bir tabak fazla koyduğumu fark ettim, nedenini bilmiyorum.",
            "Üç gecedir salonda uyuyoruz.",
            "Annem o odanın kapısını hiç açtırmazdı, şimdi anlıyorum.",
            "Postacı paketleri artık bahçe duvarına bırakıyor.",
            "Kızım yeni arkadaşından söz ediyor, sınıfında öyle biri yok.",
        };

        static readonly string[][] OrtamSozu =
        {
            new[] { "Sakin bir sokaktayız, gece araba bile geçmez.", "Çevrede başka ev yok, gece çıt çıkmaz." },
            new[] { "Bu gece fırtına var, böyle havalarda lambalarımız kendiliğinden titrer.", "Yağmur bastırınca evin elektriği oynar, ona takılmayın." },
            new[] { "Pencere kasaları eski, evin içinde hep bir esinti dolaşır.", "Kapıları kapatsanız da cereyan kesilmez, mumlarımız hiç düzgün yanmaz." },
            new[] { "Arkadan tren geçer, bardaklar raflarda çınlar.", "Demiryolu iki sokak ötede, her geçişte ev titrer." },
            new[] { "Döşeme tahtaları gevşek, yere konan şey yerinde durmaz.", "Salonun tabanı eğridir, bilye bıraksanız yuvarlanır." },
            new[] { "Köşe başındayız, gece boyu araba farları duvarda gezinir.", "Karşıdaki tabelanın ışığı perdeden içeri vurur." },
        };

        static readonly string[][] RuhSozu =
        {
            new[] { "", "Ne zaman olacağı belli olmuyor." },
            new[] { "Günlerdir ortalık durgun, belki de gitti.", "Bizi rahatsız etmiyor, yalnız orada olduğunu biliyoruz." },
            new[] { "Dün gece dolap kapaklarını söktü, lütfen acele edin.", "Son gelen ekibinizden beri daha da kötü." },
        };

        static readonly (string metin, string kisa, int ucret)[] RicaBilgi =
        {
            ("", "", 0),
            ("Gazeteci yeğenim için iki net kare çekerseniz sevinirim.", "İki net fotoğraf çek", 25),
            ("Üst katta bebek uyuyor, robotunuz hızlı gitmesin.", "Hızlı vitese geçme", 25),
            ("Nineme ışık dokunuyor, feneri az yakın lütfen.", "Farı bir dakikadan az yak", 30),
            ("O mavi ışıktan korkuyoruz, içeride bir daha açmayın.", "Portal açma", 35),
            ("Halı yeni yıkandı, yere tuz dökmeyin.", "Tuz dökme", 15),
            ("Geçen yıl yangın atlattık, içeride mum yakmayın.", "Mum yakma", 20),
            ("Her odaya bir göz atın, içimiz rahat etsin.", "Bütün kulelerin yanına git", 25),
        };

        // ------------------------------------------------------------
        static readonly Dictionary<int, IsDosyasi> _bellek = new Dictionary<int, IsDosyasi>();
        static int _bellekTohum;

        public static IsDosyasi Al(int isNo)
        {
            isNo = Mathf.Max(1, isNo);
            var v = Ilerleme.V;
            if (v.Tohum == 0) { v.Tohum = UnityEngine.Random.Range(1, int.MaxValue); Ilerleme.Kaydet(); }
            if (_bellekTohum != v.Tohum) { _bellek.Clear(); _bellekTohum = v.Tohum; }
            if (!_bellek.TryGetValue(isNo, out var d)) _bellek[isNo] = d = Uret(isNo);
            return d;
        }

        /// <summary>Aynı tohum ve tuz hep aynı sırayı verir: dosya her açılışta aynı kalır.</summary>
        public static System.Random Zar(int isNo, int tuz) { unchecked { return new System.Random(Ilerleme.V.Tohum * 486187739 + isNo * 16777619 + tuz * 7919); } }

        static IsDosyasi Uret(int isNo)
        {
            var z = Zar(isNo, 1);
            int ev = EvSirasi(isNo);
            var d = new IsDosyasi
            {
                IsNo = isNo,
                Adres = Evler[ev].adres,
                EvFoto = Evler[ev].foto,
                Musteri = ev == 0 ? Kiracilar[HollisKacinci(isNo) % Kiracilar.Length] : Evler[ev].musteri,
                Vaka = Vakalar[isNo <= IlkSira.Length ? isNo - 1 : Siradaki(Vakalar.Length, isNo - 9, 2)],
            };
            // İlk iş sade olsun: yanıltan ev hâli, ruh hâli ve rica ikinci işten sonra gelir
            if (isNo >= 2)
            {
                double o = z.NextDouble();
                d.Ortam = o < 0.30 ? OrtamSarti.Sakin : (OrtamSarti)(1 + Mathf.Min(4, (int)((o - 0.30) / 0.14)));
                double h = z.NextDouble();
                d.Ruh = h < 0.50 ? RuhHali.Olagan : h < 0.75 ? RuhHali.Sakin : RuhHali.Sinirli;
                if (z.NextDouble() >= 0.35) d.Rica = (Rica)(1 + z.Next(RicaBilgi.Length - 1));
            }
            if (Enum.TryParse(ARaki.AR.Ayar.Ortam("ORTAM"), out OrtamSarti zorla)) d.Ortam = zorla;   // yalnız deneme
            var s = new List<string>();
            if (ev == 0) s.Add("Bize evin temiz olduğu söylenmişti.");
            s.Add(Gundelik[Siradaki(Gundelik.Length, isNo - 1, 3)]);
            s.Add(Sec(OrtamSozu[(int)d.Ortam], z));
            string ruh = Sec(RuhSozu[(int)d.Ruh], z);
            if (ruh != "") s.Add(ruh);
            d.Ifade = s.ToArray();
            return d;
        }

        static string Sec(string[] havuz, System.Random z) => havuz[z.Next(havuz.Length)];

        /// <summary>n öğelik havuzun karılmış sırasından kaçıncısı: havuz bitmeden aynı öğe ikinci kez gelmez.</summary>
        static int Siradaki(int n, int kacinci, int tuz)
        {
            var z = Zar(1000 + kacinci / n, tuz);
            var a = new int[n];
            for (int i = 0; i < n; i++) a[i] = i;
            for (int i = n - 1; i > 0; i--) { int j = z.Next(i + 1); (a[i], a[j]) = (a[j], a[i]); }
            return a[kacinci % n];
        }

        /// <summary>Sekizinci işten sonra her dördüncü iş Hollis Lane, aradakiler öteki adreslerin karılmış sırası.</summary>
        static int EvSirasi(int isNo)
        {
            if (isNo <= IlkSira.Length) return IlkSira[isNo - 1];
            if (isNo % 4 == 0) return 0;
            return 1 + Siradaki(Evler.Length - 1, isNo - 9 - (isNo - 9) / 4, 4);
        }

        static int HollisKacinci(int isNo) => isNo < 5 ? 0 : isNo < 8 ? 1 : isNo / 4;
    }

    /// <summary>
    /// Robotun altına takılıp eve gelen küçük eşyalar. Rapor dolabında durur, bir iş sonra sahibi yazar:
    /// geri gönderilebilir ya da saklanabilir.
    /// </summary>
    public static class Esyalar
    {
        public const int IadeUcreti = 20;

        public static readonly (string ad, string not, string konu, string posta, string geri, string kalsin, string geriYanit, string kalsinYanit)[] Hepsi =
        {
            ("Köstekli saat", "Hep aynı saatte duruyor. Kurunca bir dakika yürüyor, sonra yerine dönüyor.",
                "Babamın saati", "Babamın köstekli saati yerinde yok. Çalışmaz, yine de evde dursun isteriz. Robotunuza takılmış olabilir mi?",
                "Geri gönderiyorum.", "Öyle bir şey bulmadık.", "Geldi, sağ olun. Yolda biri kurmuş, on üç dakika yürümüş.", "Peki. Gece tık tık sesi duyarsanız bize yazın."),
            ("Etiketli anahtar", "Etiketinde yalnız B harfi var. Ofisteki hiçbir kapıya uymadı.",
                "Kilerin anahtarı", "Kilerin anahtarını bulamıyoruz, etiketinde B yazar. Kileri yıllar önce ördürmüştük, yine de anahtar bizde dursun.",
                "Geri gönderiyorum.", "Öyle bir şey bulmadık.", "Teşekkürler. Duvara çivi çaktık, orada duruyor.", "Sorun değil. Kapı zaten içeriden kilitliydi."),
            ("Müzik kutusu", "Kapağı kapalıyken çalıyor, açınca susuyor.",
                "Müzik kutusu", "Kızımın müzik kutusu kaybolmuş. Doğrusu evimiz ilk kez bu kadar sessiz. Siz bilirsiniz.",
                "Geri gönderiyorum.", "Bizde kalsın.", "Geldi. Kızım çok sevindi, biz biraz daha az.", "İyi yapmışsınız. Kapağını açık tutun."),
            ("Aile fotoğrafı", "Beş kişiler. Altıncının yeri boş, gölgesi duruyor.",
                "Aile fotoğrafımız", "Şöminenin üstündeki aile fotoğrafımız yok. Beşimiz varız orada, hemen tanırsınız.",
                "Geri gönderiyorum.", "Öyle bir şey bulmadık.", "Geldi, teşekkürler. Yalnız bu fotoğrafta altı kişi var.", "Üzüldük. Başka fotoğrafımız yoktu."),
            ("Çocuk ayakkabısı", "Tek. Bağcığı bu sabah bağlanmış gibi.",
                "Bir soru", "Robotunuz bizden bir çocuk ayakkabısı aldıysa bilin ki bizim değil. Bu evde hiç çocuk olmadı.",
                "Geri gönderiyorum.", "Bizde kalsın.", "Kapının önüne koyduk. Sabah yoktu.", "Nasıl isterseniz. Öbür teki hâlâ burada."),
            ("Porselen kuş", "Yönünü değiştiriyor. Kimse değiştirirken görmedi.",
                "Vitrindeki kuş", "Vitrindeki porselen kuş yerinde yok. Hep pencereye bakardı, son günlerde kapıya bakmaya başlamıştı.",
                "Geri gönderiyorum.", "Öyle bir şey bulmadık.", "Yerine koyduk. Şimdi bize bakıyor.", "Demek sonunda çıkmış."),
            ("Mühürlü zarf", "Alıcı: 8 numaralı masa. Damgası senden çok eski.",
                "Bir zarf", "Evi alırken çekmecede mühürlü bir zarf bulmuştuk, robotunuzdan sonra göremedik. Üstünde bizim adımız yoktu zaten.",
                "Geri gönderiyorum.", "Bende kalsın.", "Geri geldi. Açmayacağız.", "Olur. Belli ki size yazılmış."),
            ("Gümüş el aynası", "Aynada oda görünüyor, tutan el görünmüyor.",
                "Annemin aynası", "Annemin el aynası kayıp. Bulursanız lütfen yüzü aşağı gelecek biçimde paketleyin.",
                "Geri gönderiyorum.", "Öyle bir şey bulmadık.", "Geldi. Paketi açarken yüzü yukarıdaydı.", "Peki. Siz de uzun uzun bakmayın."),
            ("Lavanta demeti", "Hâlâ taze kokuyor. Bahçede lavanta yok.",
                "Lavantalar", "Bir demet lavanta eksilmiş, dert değil. Nasıl olsa yarın yenisi gelir. Kim getiriyor, onu bilmiyoruz.",
                "Geri gönderiyorum.", "Bizde kalsın.", "Geldi. Artık iki demetimiz var.", "Güle güle kullanın. Bugün yenisi geldi bile."),
        };

        /// <summary>Tur sonunda robotun altında bir şey var mı: yaklaşık dört işte bir, hiç bulunmamışlardan. Yoksa -1.</summary>
        public static int TurdaBulunan(IlerlemeVerisi v, System.Random zar)
        {
            if (v.IsNo < 2 || zar.NextDouble() >= 0.28) return -1;
            var kalan = new List<int>();
            for (int i = 0; i < Hepsi.Length; i++) if (!v.Esyalar.Contains(i)) kalan.Add(i);
            return kalan.Count == 0 ? -1 : kalan[zar.Next(kalan.Count)];
        }

        public static bool IadeEdildi(int esya) => Epostalar.Cevap("esya_" + esya) == 0;
    }
}
