using System;
using System.Collections.Generic;
using UnityEngine;

namespace ARaki.Stillhouse
{
    public struct TepkiSonucu
    {
        public TurAleti Alet;
        public Enerji Enerji;
        public TepkiTipi Tip;
        /// <summary>0..1 arası tepki gücü (baskın enerji ipucu, Changeling'de yanıltıcı olabilir).</summary>
        public float Guc;
        public string AyrıntıNotu;
    }

    /// <summary>
    /// Belirsizlik dengesi kurallarıyla çalışan tür aleti tepki motoru:
    /// 1. Robot alete çok yakınsa tepki gelmez (geri çekil ve izle).
    /// 2. Sahte tepki aynı yerde tekrar etmez (doğrulama = tekrar dene).
    /// 3. Şans koruması: gerçek enerji bölgede en geç N denemede kesin tepki verir.
    /// 4. Yaratığa özel yanıltmalar kurala bağlıdır (Changeling, Ifrit, Wisp, Gremlin, Kobold).
    /// </summary>
    public sealed class AletTepkiSistemi
    {
        readonly YaratikVerisi yaratik;
        readonly int sansKorumasiLimiti;
        readonly float bazGercekOlasilik;
        readonly float bazSahteOlasilik;
        readonly System.Random rng;
        readonly TurAleti? ortamAleti;
        int ortamHakki = 2;

        readonly int[] bolgeDenemeSayaci = new int[5];
        readonly Dictionary<TurAleti, List<Vector2>> sahteYapilanYerler = new Dictionary<TurAleti, List<Vector2>>();
        readonly List<TepkiSonucu> turKaydi = new List<TepkiSonucu>();

        public float GeriCekilmeMesafesi { get; set; } = 0.75f;
        public float AyniYerYaricapi { get; set; } = 0.55f;
        public IReadOnlyList<TepkiSonucu> TurKaydi => turKaydi;

        /// <param name="ortam">O geceki ev hâlinin (fırtına, cereyan, tren…) boşuna kıpırdatabileceği alet. Müşteri ifadesinde sezdirilir.</param>
        public AletTepkiSistemi(YaratikId tur, int zorluk = 1, int? tohum = null, bool egitim = false, TurAleti? ortam = null)
        {
            ortamAleti = ortam;
            yaratik = StillhouseKatalog.Getir(tur);
            zorluk = Mathf.Clamp(zorluk, 1, 3);
            sansKorumasiLimiti = egitim ? 2 : zorluk <= 1 ? 2 : zorluk == 2 ? 3 : 4; // eğitimde 2, rahatta 2, normalde 3, zorda 4 denemede kesin tepki
            bazGercekOlasilik = egitim ? 0.85f : zorluk <= 1 ? 0.74f : zorluk == 2 ? 0.66f : 0.56f;
            bazSahteOlasilik = egitim ? 0f : zorluk <= 1 ? 0.06f : zorluk == 2 ? 0.10f : 0.15f;
            rng = tohum.HasValue ? new System.Random(tohum.Value) : new System.Random();
        }

        public TepkiSonucu Dene(
            TurAleti alet,
            Vector2 aletKonumu,
            Vector2 robotKonumu,
            bool bolgeIcinde,
            bool farAcik)
        {
            var enerji = StillhouseKatalog.AletEnerjisi(alet);

            // 1. Geri çekilme kuralı: robot aletin dibindeyse yaratık yaklaşmaz
            if (Vector2.Distance(aletKonumu, robotKonumu) < GeriCekilmeMesafesi)
            {
                return Kaydet(new TepkiSonucu
                {
                    Alet = alet, Enerji = enerji, Tip = TepkiTipi.RobotCokYakin,
                    Guc = 0f, AyrıntıNotu = "Robot alete cok yakin"
                });
            }

            // Prizma far ister
            if (alet == TurAleti.Prizma && !farAcik)
            {
                return Kaydet(new TepkiSonucu
                {
                    Alet = alet, Enerji = enerji, Tip = TepkiTipi.TepkiYok,
                    Guc = 0f, AyrıntıNotu = "Prizma icin far acik olmali"
                });
            }

            bool gercekEnerji = yaratik.EnerjiVarMi(enerji);

            // 2. Bölge içinde gerçek enerji kontrolü + şans koruması
            if (bolgeIcinde && gercekEnerji)
            {
                int idx = (int)enerji;
                bolgeDenemeSayaci[idx]++;

                // Wisp: far açıkken kaçtığı için Prizma tepkisi zayıf ve daha seyrek çıkar
                float olasilik = bazGercekOlasilik;
                if (yaratik.Id == YaratikId.Wisp && alet == TurAleti.Prizma)
                    olasilik *= 0.45f;

                bool sansKorumasiTetiklendi = bolgeDenemeSayaci[idx] >= sansKorumasiLimiti;
                if (sansKorumasiTetiklendi || rng.NextDouble() < olasilik)
                {
                    bolgeDenemeSayaci[idx] = 0;
                    float guc = TepkiGucuHesapla(enerji, alet);
                    return Kaydet(new TepkiSonucu
                    {
                        Alet = alet, Enerji = enerji, Tip = TepkiTipi.GercekTepki,
                        Guc = guc, AyrıntıNotu = TepkiAciklamasi(alet)
                    });
                }

                return Kaydet(new TepkiSonucu
                {
                    Alet = alet, Enerji = enerji, Tip = TepkiTipi.TepkiYok, Guc = 0f
                });
            }

            // 3. Yaratığa özel hikâye tabanlı yanıltma: rastgele her alette çıkmaz, yalnız o yaratığın
            //    doğasına uyan tek yanıltıcı alette (ve aynı yerde en fazla bir kez) görülür!
            if (bolgeIcinde && YaniltmaAletiMi(yaratik.Id, alet) && !AyniYerdeSahteOlduMu(alet, aletKonumu) && rng.NextDouble() < bazSahteOlasilik * 1.45f)
            {
                SahteKonumEkle(alet, aletKonumu);
                return Kaydet(new TepkiSonucu
                {
                    Alet = alet, Enerji = enerji, Tip = TepkiTipi.SahteTepki,
                    Guc = 0.24f + (float)rng.NextDouble() * 0.14f,
                    AyrıntıNotu = YaniltmaAciklamasi(yaratik.Id, alet)
                });
            }

            // 4. Ortam şartı: evin o geceki hâli tek bir aleti, bölge dışında da, tur boyunca en çok iki kez zayıfça kıpırdatır
            if (!gercekEnerji && ortamAleti == alet && ortamHakki > 0 && !AyniYerdeSahteOlduMu(alet, aletKonumu) && rng.NextDouble() < 0.34)
            {
                ortamHakki--;
                SahteKonumEkle(alet, aletKonumu);
                return Kaydet(new TepkiSonucu
                {
                    Alet = alet, Enerji = enerji, Tip = TepkiTipi.SahteTepki,
                    Guc = 0.22f + (float)rng.NextDouble() * 0.12f, AyrıntıNotu = "Ortam sarti"
                });
            }

            return Kaydet(new TepkiSonucu
            {
                Alet = alet, Enerji = enerji, Tip = TepkiTipi.TepkiYok, Guc = 0f
            });
        }

        /// <summary>
        /// Termometre okuması (normal ev 18..26°C).
        /// Ifrit ısısını gizler (normal gösterir), Gremlin anlamsız değerler gösterir.
        /// </summary>
        public float TermometreOku(bool bolgeIcinde)
        {
            float baz = 21.5f + ((float)rng.NextDouble() - 0.5f) * 3.0f;
            if (!bolgeIcinde) return baz;

            if (yaratik.Id == YaratikId.Ifrit)
                return baz; // Isısını saklar, yalnız mum ele verir

            if (yaratik.Id == YaratikId.Gremlin)
                return 8f + (float)rng.NextDouble() * 30f; // Anlamsız zıplayan değerler

            if (yaratik.Isi == IsiYonu.Soguk)
                return 3f + (float)rng.NextDouble() * 6.5f; // < 10°C

            if (yaratik.Isi == IsiYonu.Sicak)
                return 31f + (float)rng.NextDouble() * 9f;

            return baz;
        }

        float TepkiGucuHesapla(Enerji enerji, TurAleti alet)
        {
            // Changeling kuralı: en güçlü tepki verdiği enerji HİÇBİR ZAMAN baskın enerjisi (Işık) değildir
            if (yaratik.Id == YaratikId.Changeling)
            {
                return enerji == yaratik.BaskinEnerji
                    ? 0.42f + (float)rng.NextDouble() * 0.12f
                    : 0.85f + (float)rng.NextDouble() * 0.14f;
            }

            // Wisp: Prizma tepkisi far yüzünden hep zayıf
            if (yaratik.Id == YaratikId.Wisp && alet == TurAleti.Prizma)
                return 0.25f + (float)rng.NextDouble() * 0.15f;

            // Normal kural: baskın enerji genelde daha güçlü, ama aralıklar hafifçe örtüşür
            return enerji == yaratik.BaskinEnerji
                ? 0.72f + (float)rng.NextDouble() * 0.25f
                : 0.42f + (float)rng.NextDouble() * 0.34f;
        }

        string TepkiAciklamasi(TurAleti alet) => (yaratik.Id, alet) switch
        {
            (YaratikId.Karakoncolos, TurAleti.Tuz) => "Tuzda kiragi olustu",
            (YaratikId.Karakoncolos, TurAleti.Diyapazon) => "Diyapazon buz tutup boguklasti",
            (YaratikId.Karakoncolos, TurAleti.Mum) => "Mum donarak sondu",
            (YaratikId.Kobold, TurAleti.Tuz) => "Tuzda minik ayak izleri (dagitildi)",
            (YaratikId.Kobold, TurAleti.Diyapazon) => "Diyapazon kikirti gibi kesik titredi",
            (YaratikId.Kobold, TurAleti.Prizma) => "Prizmada kisa kivilcim parladi",
            (YaratikId.Gremlin, TurAleti.Tuz) => "Tuzda tirnak izleri kaldi",
            (YaratikId.Gremlin, TurAleti.Diyapazon) => "Diyapazon metalik tikirdadi",
            (YaratikId.Gremlin, TurAleti.Ampul) => "Ampul siddetle titreyip patladi",
            (YaratikId.Ifrit, TurAleti.Mum) => "Mum alevi yukselip harladi",
            (YaratikId.Ifrit, TurAleti.Prizma) => "Prizmada belirgin turuncu bant cikti",
            (YaratikId.Ifrit, TurAleti.Tuz) => "Tuz isle karardi",
            (YaratikId.Barghest, TurAleti.Tuz) => "Tuzda iri pence izleri cikti",
            (YaratikId.Barghest, TurAleti.Mum) => "Mum harladi",
            (YaratikId.Barghest, TurAleti.Ampul) => "Hirlama ile ampul titredi",
            (YaratikId.Changeling, TurAleti.Prizma) => "Prizma renkleri yerinden kaydi",
            (YaratikId.Changeling, TurAleti.Ampul) => "Ampul sonuk yandi",
            (YaratikId.Changeling, TurAleti.Tuz) => "Tuz izi belirip kayboldu",
            (YaratikId.Lampad, TurAleti.Prizma) => "Prizmada parlak altin bant cikti",
            (YaratikId.Lampad, TurAleti.Diyapazon) => "Diyapazon uzaktaki ezgiyle cinladi",
            (YaratikId.Lampad, TurAleti.Mum) => "Mum hafifce harladi",
            (YaratikId.Dullahan, TurAleti.Diyapazon) => "Diyapazon nal ritmiyle vurus vurus cinladi",
            (YaratikId.Dullahan, TurAleti.Mum) => "Mum sondu",
            (YaratikId.Dullahan, TurAleti.Ampul) => "Uzaktaki ampul titreyip sondu",
            (YaratikId.Kikimora, TurAleti.Diyapazon) => "Diyapazon duzenli tik tik titredi",
            (YaratikId.Kikimora, TurAleti.Prizma) => "Prizmada koyu golge bandi cikti",
            (YaratikId.Kikimora, TurAleti.Ampul) => "Ampul kisa kisa yanip sondu",
            (YaratikId.Wisp, TurAleti.Ampul) => "Ampul kendiliginden yandi",
            (YaratikId.Wisp, TurAleti.Mum) => "Mum sondu",
            (YaratikId.Wisp, TurAleti.Prizma) => "Prizmada soluk zayif mavi bant cikti",
            _ => "Tepki alindi"
        };

        /// <summary>Her yaratığın folklor/doğasına göre yanıltıcı anlık tepki verebildiği tek alet (sahip olmadığı bir enerji).</summary>
        public static bool YaniltmaAletiMi(YaratikId id, TurAleti alet) => id switch
        {
            YaratikId.Karakoncolos => alet == TurAleti.Ampul,     // dondurucu buğu filamanı anlık titretir
            YaratikId.Kobold => alet == TurAleti.Ampul,           // parlak cam ampulü merakla kurcalar
            YaratikId.Gremlin => alet == TurAleti.Prizma,         // sıçrayan kıvılcım prizmada anlık beyaz parlar
            YaratikId.Ifrit => alet == TurAleti.Diyapazon,        // sıcak metal genleşmesi tek boğuk tınlama yapar
            YaratikId.Barghest => alet == TurAleti.Diyapazon,     // ağır adımlar zemini sarsıp diyapazonu titretir
            YaratikId.Changeling => alet == TurAleti.Mum,         // yanıltıcı esinti mumu ürpertir ama söndürmez
            YaratikId.Lampad => alet == TurAleti.Tuz,             // meşale esintisi tuzu izsiz savurur
            YaratikId.Dullahan => alet == TurAleti.Tuz,           // nal sarsıntısı tuzu iz bırakmadan dağıtır
            YaratikId.Kikimora => alet == TurAleti.Mum,           // hızlı geçiş rüzgârı mumu hafifçe titretir
            YaratikId.Wisp => alet == TurAleti.Diyapazon,         // soğuk elektrik yükü metalde ince cızırtı bırakır
            _ => false
        };

        static string YaniltmaAciklamasi(YaratikId id, TurAleti alet) => id switch
        {
            YaratikId.Karakoncolos => "Yanıltma: soğuk buğu ampulü anlık titretti",
            YaratikId.Kobold => "Yanıltma: Kobold parlak cam ampulü kurcaladı",
            YaratikId.Gremlin => "Yanıltma: kıvılcım prizmada renksiz parladı",
            YaratikId.Ifrit => "Yanıltma: sıcaklık metal diyapazonu anlık çıtlattı",
            YaratikId.Barghest => "Yanıltma: ağır adımlar diyapazonu sarstı",
            YaratikId.Changeling => "Yanıltma: esinti mumu anlık ürpertti",
            YaratikId.Lampad => "Yanıltma: meşale esintisi tuzu izsiz savurdu",
            YaratikId.Dullahan => "Yanıltma: nal sarsıntısı tuzu izsiz dağıttı",
            YaratikId.Kikimora => "Yanıltma: ani geçiş mumu hafifçe titretti",
            YaratikId.Wisp => "Yanıltma: statik yük diyapazonda kısa cızırtı yaptı",
            _ => "Tek seferlik yanıltma"
        };

        bool AyniYerdeSahteOlduMu(TurAleti alet, Vector2 konum)
        {
            if (!sahteYapilanYerler.TryGetValue(alet, out var liste)) return false;
            for (int i = 0; i < liste.Count; i++)
                if (Vector2.Distance(liste[i], konum) < AyniYerYaricapi) return true;
            return false;
        }

        void SahteKonumEkle(TurAleti alet, Vector2 konum)
        {
            if (!sahteYapilanYerler.TryGetValue(alet, out var liste))
            {
                liste = new List<Vector2>();
                sahteYapilanYerler[alet] = liste;
            }
            liste.Add(konum);
        }

        TepkiSonucu Kaydet(TepkiSonucu s)
        {
            if (s.Tip != TepkiTipi.RobotCokYakin)
                turKaydi.Add(s);
            return s;
        }
    }
}
