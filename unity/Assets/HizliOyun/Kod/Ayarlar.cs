using UnityEngine;

namespace HizliOyun
{
    /// <summary>Bütün oyun sayıları burada. Başka dosyada çıplak sayı yazılmaz.</summary>
    public static class Ayarlar
    {
        public const string UygulamaAdi = "Mini Pist";

        // Görünüm (Oyuncak pist)
        public static Color Yol, KenarTasi, KenarTasi2, OrtaCizgi, AnaDugme, Nitro, HayaletRengi;      // temaya göre, aşağıda
        public static readonly Color Altin = Renk(0xFFC21A), Kontur = Renk(0x1A1D2B);
        public const float ArabaOlcek = 0.088f, YaratikBoyu = 0.22f;

        // Pist çıkarma (tools/hizli_oyun/pist_dene.py ile aynı)
        public const float PistAdim = 0.05f, PistSapma = 0.28f, PistRmin = 0.55f, PistKapanma = 0.65f, PistEnKisa = 5f, PistEnAz = 4.2f, PistEnUzun = 25f, PistSonGauss = 3f;
        public const float PistKolArasi = 0.60f, PistKolYolu = 1.5f;   // yol boyunca 1,5 m'den uzak iki kol en az 60 cm ayrı olmalı
        public const float IsaretPay = 0.55f, IsaretEnAz = 0.45f, IsaretUc = 0.72f;   // pistin ortası işarete en az bu kadar uzak olur (kenarla işaret arasında ~26 cm kalır). IsaretUc: düz pistin ucu, araba orada daire çizdiği için daha açık (kullanıcı, 27 Ara: "işarete çok yakın pist oluşturmaya izin vermesin")
        public const int PistYumusatma = 600;
        public const float TurKatsayi = 1.15f;
        // Düz pist (gidip aynı çizgiden dönülen dar yer)
        public const float DuzEnKisa = 1.1f, DuzKolArasi = 0.60f, DuzDonusYolu = 0.5f, DuzSapma = 0.20f, DuzKapi = 0.45f;   // en az 1,1 m gidiş, kapı A ucundan 45 cm ileride
        public const float DuzUcHiz = 0.24f, DuzUcYavas = 0.40f, DuzUcErken = 0.09f, DuzUcFren = 0.70f, DuzDonusBitis = 25f, DuzUcYaricap = 0.45f, DuzAlan = 0.58f, DuzAgiz = 0.5f, DuzUcDonus = 1.35f, DuzUcRakip = 0.54f;   // DuzAlan: dönüş yuvarlağının yarıçapı, araba (yarıçap ArabaIleri) kenar taşına değmeden döner. DuzAgiz: yol yuvarlağa bu yarıçapla genişler. Dönüş yaklaşık 2 saniye

        public enum KameraModu { NetDogal = 0, CanliKontrast = 1, Ham = 2 }
        public enum JiroModu { Kapali = 0, Bak = 1, Direksiyon = 2 }
        public enum ZorlukModu { Kolay = 0, Orta = 1, Zor = 2 }

        // 360 bakış, jiroskop ve zorluk ayarları (PlayerPrefs kalıcı)
        public static readonly float[] HassasiyetDegerleri = { 0.70f, 1.00f, 1.45f, 1.90f };
        public static readonly string[] HassasiyetAdlari = { "Yavaş", "Orta", "Hızlı", "En hızlı" };
        public static KameraModu Kamera { get; private set; } = KameraModu.Ham;      // görüntüye efekt konmaz (kullanıcı, 25 Ara)
        public static JiroModu Jiro { get; private set; } = JiroModu.Kapali;
        public static ZorlukModu Zorluk { get; private set; } = ZorlukModu.Orta;
        public static float TurboCarpan => Zorluk == ZorlukModu.Kolay ? 0.87f : Zorluk == ZorlukModu.Orta ? 0.96f : 1.07f;
        public static float FistikCarpan => Zorluk == ZorlukModu.Kolay ? 0.82f : Zorluk == ZorlukModu.Orta ? 0.91f : 1.00f;
        public static float DengeCarpan => Zorluk == ZorlukModu.Kolay ? 0.16f : Zorluk == ZorlukModu.Orta ? 0.11f : 0.06f;
        public static float DengeBekle => Zorluk == ZorlukModu.Kolay ? 0.30f : Zorluk == ZorlukModu.Orta ? 0.20f : 0.06f;
        public static int JiroHizIndex { get; private set; } = 1;
        public static int DokunHizIndex { get; private set; } = 1;
        public static bool JiroTers { get; private set; }
        public static bool SpikerAcik { get; private set; } = true;
        /// <summary>Yazılar (Dil.cs) ve spiker İngilizce.</summary>
        public static bool Ingilizce { get; private set; }
        public static float JiroCarpan => HassasiyetDegerleri[Mathf.Clamp(JiroHizIndex, 0, HassasiyetDegerleri.Length - 1)];
        public const float JiroEnCok = 110f, JiroOrta = 4f;      // sürerken bakış en çok bu kadar yana döner, orta bu sürede tutuşa uyar
        public static float DokunCarpan => HassasiyetDegerleri[Mathf.Clamp(DokunHizIndex, 0, HassasiyetDegerleri.Length - 1)];

        // Sürüş yardımı
        public const float HizNormal = 0.31f, HizTakviye = 0.065f, HizNitro = 0.44f, AltinHiz = 0.02f, HizYavas = 0.22f, HizEnAz = 0.14f, TekerEnCok = 0.44f;   // gerçek robotun hızı: normal %70, hızlandırıcı +%15, nitro +%15, ikisi birden %100 (kullanıcı, 26 Ara). Safaride hızlandırıcı yok, nitro doğrudan %100
        public const float IleriTaban = 0.22f, IleriHiz = 0.35f, VirajBakis = 0.50f, VirajYaricap = 0.50f;
        public const float YerindeAci = 55f, YerindeBirak = 28f, YerindeDonus = 1.0f, DonusEnCok = 1.3f, DonusEnAzHiz = 0.16f;
        public const float SeritHiz = 0.24f, CubukHiz = 0.42f, SeritEnCok = 0.17f, SeritOnde = 0.28f;   // çubuk robotun şeridini saniyede 24 cm kaydırır (38 gerçek robotta çok sertti, 25 Ara). Robot ekrandaki arabanın şeridine ~1,5 sn sonra gelir (26 Ara gece kaydı). İleriye nişan aldırmak denendi: en çok 0,5 sn kazandırdı ama iyi oynayanın turunu 3-7 sn uzattı, konmadı
        public const float DonusK = 3.5f, DonusE = 0.25f;   // yedi gerçek kayıttan ölçüldü
        public const float KayipYan = 0.50f, KayipSure = 1f;

        // Oyuncunun arabası ve kamera
        public const float ArabaIleri = 0.44f;   // arabanın yerdeki uzaklığı: çizim, altın, çizgi ve düz pistin dönüşü hep buna göre (26 Ara: çizim 44, kural 36 cm sayıyordu)
        public const float GovdeOlcek = 0.045f;
        public const float GovdeBuyut = 1.6f, GovdeKirma = 24f, GovdeViraj = 0.18f, GovdeUcYan = 68f;      // araba pistin üstünde gerçek yerinde. GovdeViraj: burun yolun bu kadar ilerisine bakar, virajı alıyor görünür. GovdeKirma: şerit değiştirirken en çok bu kadar döner, GovdeUcYan: düz pistin ucunda yayı çizerken
        public const float KameraGorus = 88f;
        public const float GozKonum = 0.12f, GozBakis = 0.30f, GozIleri = 0.60f, GozYan = 0.7f, GozAyrilma = 35f;   // Goz.cs, 35 büyütülmez: fren burnu da görmeli
        public const float GovdeDonusPay = 0.6f, GovdeDonusEnCok = 18f, GovdeCubukBurun = 24f;      // keşif ve serbest sürüşte burun çubuğun yanına döner (eskiden robotun gecikmesi yüzünden ters yana dönüyordu)

        // Keşif turu
        public const float KapiUzak = 0.60f, KesifHiz = 0.34f, KesifDarHiz = 0.20f, KesifDonus = 0.9f, KesifDonusIvme = 5f, KesifCubuk = 50f, KesifYonEnCok = 45f, KesifYonGuc = 2f, KesifGecikme = 0.24f, KapiCekim = 1.8f;   // yavaş ve yön tutan sürüş (26 Ara)
        public const float KayitAralik = 1f / 15f;      // hayalet kaydı

        // Pist görünümü
        public const float PistYarim = 0.29f, TasEn = 0.045f, TasBoy = 0.022f, OkBoy = 0.125f, OkYaricap = 0.70f, OkAralik = 0.19f, KemerBoy = 0.36f;
        public const int TasAdim = 2;        // 10 cm'de bir renk değişir, sık şerit hızlı görünür
        public const float SolmaBas = 90f, SolmaSon = 100f;   // uzaklık yolu soldurmaz (kullanıcı, 25 Ara), gizlemeye Gorunurluk karar verir

        // Hız hissi: yolda oyuncuya akan ışık
        public const float AkisHiz = 0.5f, AkisNitro = 1.6f, AkisParlak = 0.10f, AkisNitroParlak = 0.28f;

        public const float ElleHiz = 0.22f, ElleDonus = 1.1f, ElleDonusEnAz = 0.55f;   // işaret kaybolunca elle: ileri m/sn, yerinde dönüş rad/sn
        public const float SerbestHiz = 0.32f, SerbestNitro = 0.42f, SerbestDolma = 0.09f, SerbestYayil = 1.55f;   // serbest sürüş: m/sn, nitronun kendi dolması (1/sn), çimenin arabanın çevresinde açıldığı yarıçap
        public const int KuralSurumu = 4;   // hız, altın, engel ya da nitro sayısı değişince artır: eski hayaletler gösterilmez
        // Yarış kuralları (docs/hizli-oyun/1-tasarim.md)
        public const float YarisHedef = 85f, YarisUst = 150f, GeriSayim = 3f, RoketPencere = 0.6f, RoketSure = 1.4f;
        public const int TurEnAz = 2, TurEnCok = 6;
        public const float SeritYan = 0.15f;                         // sol, orta, sağ şerit
        public const int AltinDizi = 7;
        public const float AltinAralik = 0.16f, AltinDiziAralik = 2.4f, AltinYari = 0.09f, AltinYana = 0.08f, AltinYukseklik = 0.055f, AltinYaricap = 0.027f;
        public const float EngelAralik = 2.4f, EngelBoyuna = 0.09f, EngelYana = 0.09f, EngelBasBosluk = 0.9f, EngelSure = 1.8f, EngelBagisik = 1.5f;
        public const int EngelAltin = 3, AltinDolu = 5;   // 5 altında en hızlı, çarpınca sıfırlanır
        public const float NitroAltin = 0.12f, NitroEnAz = 0.25f, NitroTuketim = 0.30f, SeritNitro = 2.6f, SeritBoy = 0.34f, SeritEn = 0.17f;
        public const float YengecSure = 7f, YengecYan = 0.17f, RakipDalgin = 0.22f;      // yengecin gidip gelmesi (sn), rakibin engele çarpma olasılığı
        public const float BaslaYan = 0.16f, BaslaAci = 18f;      // geri sayım ancak robot pistin ortasına bu kadar yakın ve düzken başlar
        public const float KivilcimYaricap = 0.70f, KivilcimCubuk = 0.5f, KivilcimDolma = 0.65f, KivilcimSuperDolma = 1.25f, KivilcimNitro = 1.0f, KivilcimSuperNitro = 1.6f, KivilcimAra = 0.25f;
        /// <summary>İşaret ZayifPozYasi kadar görünmezse robot yavaşlar, KorDur kadar görünmezse oyun ve süre durur, pist gizlenir (kullanıcı, 26 Ara: "kötü oynatacağına oynatmasın").</summary>
        public const float ZayifPozYasi = 1.5f, KorDur = 4f, KorDevam = 0.6f;
        public const float BitisHiz = 0.22f, ZayifPozHiz = 0.16f, OnKapaliSure = 1f;

        // Rakipler
        public const float RakipIleri = 0.34f, RakipYan = 0.17f, VerimIlk = 0.87f, VerimEnAz = 0.5f, VerimEnCok = 1.05f, VerimSure = 5f;
        public const float DengeUzak = 1.0f, DengeGecis = 0.6f, DengeGuc = 0.12f, DengeSonYol = 5f;
        public const float TurboKisilik = 0.96f, FistikKisilik = 0.91f;

        // Yarış görünümü
        public const float NitroGorus = 92f, GorusSure = 0.25f, Yatma = 14f, YatmaSure = 0.10f, OnTeker = 30f, BurunAci = 4f, SurucuBoy = 0.075f, TaklaZipla = 0.06f;
        public const float KoniBoy = 0.095f, EtiketYukseklik = 0.15f, RakipSolmaUzak = 0.44f, RakipSolmaYakin = 0.33f, HayaletGuc = 0.6f;   // oyuncunun hizasından geride kalan araba görünmez, ekranı kapatmaz
        public static readonly Color HapRengi = new Color(0f, 0f, 0f, 0.56f), RakipRengi = Renk(0x36C24B), Yildiz = Renk(0xFFF1D6), Kivilcim = Renk(0xFF9A2E), SeritMavi = Renk(0x3FA2FF);

        // Yakala (Kristal Safari, 60 sn)
        public const float YakalaSure = 60f, CilginSure = 15f, NisanAci = 20f, NisanBirak = 26f;      // safaride: bakışın ortasına bu kadar yakın yaratık hedef olur, bundan uzaklaşınca bırakılır
        public const float AtisMenzil = 4.2f, HalkaMukemmel = 0.42f, HalkaKacis = 0.78f;      // halka oranları: altındaysa mükemmel, üstündeyse çevikler kaçar
        public const float AvOmur = 14f, AvYanYer = 0.42f, EjderOmur = 14f;
        public const float YakalaNitro = 0.34f;      // yakalanan her yaratık nitroyu bu kadar doldurur, üç yaratıkta dolar
        public const float HalkaSure = 1.1f, AtisAra = 0.45f, UcanYan = 0.70f, YuruyenYan = 0.24f, AvBakis = 25f;

        // Görünürlük ve ses
        public const float GorunurYakin = 0.6f, GorunurSure = 0.25f, MotorSes = 0.22f, MuzikSes = 0.35f, MuzikKisik = 0.15f;
        public const float Sicrama = 0.40f;       // konum bundan çok atlarsa ekran kararıp yeni yerde açılır

        // Ekran
        public const float GecisSure = 0.25f, SonucBekle = 25f, AnaBekle = 40f, IsaretFark = 0.15f;
        public const int AdHarf = 10, AltinPara = 10;
        public static readonly int[] SiraOdul = { 100, 60, 30, 0, 0 };
        public static readonly Color Panel = new Color(0.043f, 0.071f, 0.141f, 0.96f), KoyuDugme = Renk(0x2A3654), KartMavi = Renk(0x2B50D8), KartYesil = Renk(0x1E9E5A), KartTuruncu = Renk(0xE8702A);
        public const float EkranEn = 1600f, EkranBoy = 720f;

        public const float ArkaNet = 1f;       // tools/bitirme_videosu/arka.py yöntemi, yumuşak büyütmeyi (CiftMercek) karşılayacak kadar güçlü
        static int _arkaId, _arka2Id, _tonId;
        static void ShaderIdHazirla() { if (_arkaId == 0) { _arkaId = Shader.PropertyToID("_HizliArka"); _arka2Id = Shader.PropertyToID("_HizliArka2"); _tonId = Shader.PropertyToID("_HizliTon"); } }
        public static bool Gece { get; private set; }
        static float _doygun, _parlak;

        static Ayarlar() => Renkler(false);

        /// <summary>PlayerPrefs üzerinden kullanıcı tercihlerini okur (yalnız Unity çalışma zamanında çağrılır).</summary>
        public static void TercihleriYukle()
        {
            Kamera = (KameraModu)Mathf.Clamp(PlayerPrefs.GetInt("hizli_kamera2", (int)KameraModu.Ham), 0, 2);
            Jiro = (JiroModu)Mathf.Clamp(PlayerPrefs.GetInt("hizli_jiroskop", 0), 0, 2); Direksiyonda = PlayerPrefs.GetInt("hizli_gorus", 0) == 1;
            JiroHizIndex = Mathf.Clamp(PlayerPrefs.GetInt("hizli_jiro_hiz", 1), 0, HassasiyetDegerleri.Length - 1);
            DokunHizIndex = Mathf.Clamp(PlayerPrefs.GetInt("hizli_dokun_hiz", 1), 0, 2);
            JiroTers = PlayerPrefs.GetInt("hizli_jiro_ters", 0) == 1;
            SpikerAcik = PlayerPrefs.GetInt("hizli_spiker_v3", 1) == 1;
            SesDuzey = Mathf.Clamp(PlayerPrefs.GetInt("hizli_ses", 2), 0, 2); MuzikAcik = PlayerPrefs.GetInt("hizli_muzik", 1) == 1; SesUygula();
            TitresimAcik = PlayerPrefs.GetInt("hizli_titresim", 1) == 1; KayitAcik = PlayerPrefs.GetInt("hizli_kayit", 1) == 1;
            Ingilizce = PlayerPrefs.GetInt("hizli_ingilizce", 0) == 1;
            Zorluk = (ZorlukModu)Mathf.Clamp(PlayerPrefs.GetInt("hizli_zorluk", (int)ZorlukModu.Orta), 0, 2);
            ArkaAyarla(false);
        }

        public static readonly string[] TercihAdlari = { "hizli_kamera2", "hizli_jiroskop", "hizli_gorus", "hizli_jiro_hiz", "hizli_dokun_hiz", "hizli_jiro_ters", "hizli_spiker_v3", "hizli_ses", "hizli_muzik", "hizli_titresim", "hizli_kayit", "hizli_zorluk", "hizli_gece" };
        /// <summary>Bütün ayarlar ilk hâline döner. Dil ve robot bağlantısı kalır.</summary>
        public static void Sifirla() { foreach (string t in TercihAdlari) PlayerPrefs.DeleteKey(t); PlayerPrefs.Save(); Renkler(false); TercihleriYukle(); }

        /// <summary>Denemede: güvenli alan iki yandan bu oranda daralır, çentikli telefon gibi.</summary>
        public static float DenemeCentik;

        public static void ZorlukSec(ZorlukModu z)
        {
            Zorluk = z;
            PlayerPrefs.SetInt("hizli_zorluk", (int)z);
            PlayerPrefs.Save();
        }

        public static void KameraModuSec(KameraModu m)
        {
            Kamera = m;
            PlayerPrefs.SetInt("hizli_kamera2", (int)m);
            PlayerPrefs.Save();
            ArkaAyarla(false);
        }

        /// <summary>Yalnız denemede: seçimi kaydetmeden değiştirir.</summary>
        public static void KameraDene(KameraModu m) { Kamera = m; ArkaAyarla(false); }

        public static void JiroModuSec(JiroModu m)
        {
            Jiro = m;
            PlayerPrefs.SetInt("hizli_jiroskop", (int)m);
            PlayerPrefs.Save();
        }

        /// <summary>Görüş: araba önde ya da direksiyon başında.</summary>
        public static bool Direksiyonda { get; private set; }
        public static void GorusSec(bool direksiyon) { Direksiyonda = direksiyon; PlayerPrefs.SetInt("hizli_gorus", direksiyon ? 1 : 0); PlayerPrefs.Save(); }
        /// <summary>Yalnız denemede: seçimi kaydetmeden değiştirir.</summary>
        public static void GorusDene(bool direksiyon) => Direksiyonda = direksiyon;

        public static void JiroHizSec(int i)
        {
            JiroHizIndex = Mathf.Clamp(i, 0, HassasiyetDegerleri.Length - 1);
            PlayerPrefs.SetInt("hizli_jiro_hiz", JiroHizIndex);
            PlayerPrefs.Save();
        }

        public static void DokunHizSec(int i)
        {
            DokunHizIndex = Mathf.Clamp(i, 0, 2);
            PlayerPrefs.SetInt("hizli_dokun_hiz", DokunHizIndex);
            PlayerPrefs.Save();
        }

        public static void JiroTersSec(bool ters)
        {
            JiroTers = ters;
            PlayerPrefs.SetInt("hizli_jiro_ters", ters ? 1 : 0);
            PlayerPrefs.Save();
        }

        public static void DilSec(bool ingilizce)
        {
            Ingilizce = ingilizce;
            PlayerPrefs.SetInt("hizli_ingilizce", ingilizce ? 1 : 0);
            PlayerPrefs.Save();
        }

        /// <summary>Yalnız denemede: seçimi kaydetmeden değiştirir.</summary>
        public static void DilDene(bool ingilizce) => Ingilizce = ingilizce;

        /// <summary>0 kapalı, 1 kısık, 2 normal. Oyunun bütün sesleri.</summary>
        public static int SesDuzey { get; private set; } = 2;
        public static bool MuzikAcik { get; private set; } = true;
        /// <summary>Telefon titreşimi.</summary>
        public static bool TitresimAcik { get; private set; } = true;
        /// <summary>Robotun görüntüsü, ekran ve komutlar kaydedilir. Kapalıyken hiçbir şey yazılmaz.</summary>
        public static bool KayitAcik { get; private set; } = true;
        public static void TitresimSec(bool acik) { TitresimAcik = acik; PlayerPrefs.SetInt("hizli_titresim", acik ? 1 : 0); PlayerPrefs.Save(); }
        public static void KayitSec(bool acik) { KayitAcik = acik; PlayerPrefs.SetInt("hizli_kayit", acik ? 1 : 0); PlayerPrefs.Save(); }
        static void SesUygula() => AudioListener.volume = Application.isBatchMode ? 0f : SesDuzey == 0 ? 0f : SesDuzey == 1 ? 0.35f : 1f;
        public static void SesSec(int duzey) { SesDuzey = duzey; PlayerPrefs.SetInt("hizli_ses", duzey); PlayerPrefs.Save(); SesUygula(); }
        public static void MuzikSec(bool acik) { MuzikAcik = acik; PlayerPrefs.SetInt("hizli_muzik", acik ? 1 : 0); PlayerPrefs.Save(); }

        public static void SpikerSec(bool acik)
        {
            SpikerAcik = acik;
            PlayerPrefs.SetInt("hizli_spiker_v3", acik ? 1 : 0);
            PlayerPrefs.Save();
        }

        static void Renkler(bool gece)
        {
            Gece = gece;
            Yol = Renk(gece ? 0x0A0F24 : 0x1F49D6); KenarTasi = Renk(gece ? 0x25F0E0 : 0xFF5A36); KenarTasi2 = gece ? KenarTasi : Color.white;
            OrtaCizgi = gece ? Renk(0xFF2FA8) : Color.white; AnaDugme = Renk(gece ? 0xFF2FA8 : 0xFF4B3E); Nitro = Renk(gece ? 0x25F0E0 : 0x29C7FF); HayaletRengi = Renk(gece ? 0xAAB8FF : 0x5D6FE0);
            _doygun = gece ? 0.85f : 1.08f; _parlak = gece ? 0.80f : 1.02f;
        }

        /// <summary>Oyuncak ya da gece. Pist ve ekran bundan sonra yeniden kurulur.</summary>
        public static void TemaSec(bool gece) { Renkler(gece); ArkaAyarla(false); }

        /// <summary>Kamera görüntüsünün iyileştirme ayarlarını gölgelendiriciye yollar.</summary>
        public static void ArkaAyarla(bool yakala)
        {
            ShaderIdHazirla();
            if (Kamera == KameraModu.Ham)
            {
                Shader.SetGlobalVector(_arkaId, new Vector4(1.0f, 1.0f, 0.0f, 0.0f));
                Shader.SetGlobalVector(_arka2Id, Vector4.zero);
                Shader.SetGlobalColor(_tonId, Color.white);
                return;
            }
            bool canli = Kamera == KameraModu.CanliKontrast;
            float doy = Gece ? _doygun : (canli ? 1.18f : _doygun);
            float par = Gece ? _parlak : (canli ? 1.05f : _parlak);
            if (yakala && !Gece) { doy = Mathf.Min(1.22f, doy * 1.03f); par = Mathf.Min(1.06f, par * 1.02f); }
            float vin = Gece ? 0.14f : (canli ? 0.10f : 0.07f);
            float cas = canli ? 0.32f : 0f, net = canli ? 0f : ArkaNet;      // Doğal Net: videodaki iki kademeli netlik, Canlı: CAS
            float kontrast = canli ? 0.16f : 0.06f;
            float golge = canli ? 1.0f : 0.85f;
            Shader.SetGlobalVector(_arkaId, new Vector4(doy, par, vin, cas));
            Shader.SetGlobalVector(_arka2Id, new Vector4(1.0f, kontrast, golge, net));
            Shader.SetGlobalColor(_tonId, Gece ? new Color(0.90f, 0.95f, 1.08f) : Color.white);
        }

        public static Color Renk(int rgb) => new Color32((byte)(rgb >> 16), (byte)(rgb >> 8), (byte)rgb, 255);
    }
}
