using System;
using System.Collections.Generic;

namespace ARaki.Stillhouse
{
    [Serializable]
    public sealed class YaratikVerisi
    {
        public YaratikId Id;
        public string Ad;
        public Enerji[] Enerjiler;
        public Enerji BaskinEnerji;
        public IsiYonu Isi;
        public VarlikTipi Tip;
        public YakalamaAleti YakalamaAleti;
        public string UyanikOlayAdi;
        public string ModelDosyasi;

        public bool EnerjiVarMi(Enerji e)
        {
            for (int i = 0; i < Enerjiler.Length; i++)
                if (Enerjiler[i] == e) return true;
            return false;
        }

        public bool IkincilEnerjiVarMi(Enerji e) => e != BaskinEnerji && EnerjiVarMi(e);
    }

    /// <summary>
    /// Stillhouse Saha Kitabı'ndaki 10 yaratığın kesin enerji, baskın enerji ve yakalama aleti tablosu.
    /// Kaynak: docs/oyun-wiki.md bölüm 9 ve docs/oyun-kararlar.md.
    /// </summary>
    public static class StillhouseKatalog
    {
        static readonly YaratikVerisi[] TumYaratiklar =
        {
            new YaratikVerisi
            {
                Id = YaratikId.Karakoncolos, Ad = "Karakoncolos",
                Enerjiler = new[] { Enerji.Madde, Enerji.Ses, Enerji.Isi },
                BaskinEnerji = Enerji.Isi, Isi = IsiYonu.Soguk, Tip = VarlikTipi.Bedenli,
                YakalamaAleti = YakalamaAleti.Termos, UyanikOlayAdi = "Zemheri",
                ModelDosyasi = "karakoncolos_kod"
            },
            new YaratikVerisi
            {
                Id = YaratikId.Kobold, Ad = "Kobold",
                Enerjiler = new[] { Enerji.Madde, Enerji.Ses, Enerji.Isik },
                BaskinEnerji = Enerji.Madde, Isi = IsiYonu.Yok, Tip = VarlikTipi.Bedenli,
                YakalamaAleti = YakalamaAleti.CamFanus, UyanikOlayAdi = "Hirsizlik",
                ModelDosyasi = "kobold_kod"
            },
            new YaratikVerisi
            {
                Id = YaratikId.Gremlin, Ad = "Gremlin",
                Enerjiler = new[] { Enerji.Madde, Enerji.Ses, Enerji.Elektrik },
                BaskinEnerji = Enerji.Elektrik, Isi = IsiYonu.Yok, Tip = VarlikTipi.Bedenli,
                YakalamaAleti = YakalamaAleti.LeydenSisesi, UyanikOlayAdi = "KorUcus",
                ModelDosyasi = "gremlin_kod"
            },
            new YaratikVerisi
            {
                Id = YaratikId.Ifrit, Ad = "Ifrit",
                Enerjiler = new[] { Enerji.Madde, Enerji.Isi, Enerji.Isik },
                BaskinEnerji = Enerji.Isi, Isi = IsiYonu.Sicak, Tip = VarlikTipi.Ruhsal,
                YakalamaAleti = YakalamaAleti.Termos, UyanikOlayAdi = "AlevDuvari",
                ModelDosyasi = "ifrit_v2_kod"
            },
            new YaratikVerisi
            {
                Id = YaratikId.Barghest, Ad = "Barghest",
                Enerjiler = new[] { Enerji.Madde, Enerji.Isi, Enerji.Elektrik },
                BaskinEnerji = Enerji.Madde, Isi = IsiYonu.Sicak, Tip = VarlikTipi.Bedenli,
                YakalamaAleti = YakalamaAleti.CamFanus, UyanikOlayAdi = "Uluma",
                ModelDosyasi = "barghest_yatay_kod"
            },
            new YaratikVerisi
            {
                Id = YaratikId.Changeling, Ad = "Changeling",
                Enerjiler = new[] { Enerji.Madde, Enerji.Isik, Enerji.Elektrik },
                BaskinEnerji = Enerji.Isik, Isi = IsiYonu.Yok, Tip = VarlikTipi.Bedenli,
                YakalamaAleti = YakalamaAleti.Ayna, UyanikOlayAdi = "Kalabalik",
                ModelDosyasi = "changeling_kod"
            },
            new YaratikVerisi
            {
                Id = YaratikId.Lampad, Ad = "Lampad",
                Enerjiler = new[] { Enerji.Ses, Enerji.Isi, Enerji.Isik },
                BaskinEnerji = Enerji.Isik, Isi = IsiYonu.Sicak, Tip = VarlikTipi.Ruhsal,
                YakalamaAleti = YakalamaAleti.Ayna, UyanikOlayAdi = "GozKamastirma",
                ModelDosyasi = "lampad_kod"
            },
            new YaratikVerisi
            {
                Id = YaratikId.Dullahan, Ad = "Dullahan",
                Enerjiler = new[] { Enerji.Ses, Enerji.Isi, Enerji.Elektrik },
                BaskinEnerji = Enerji.Ses, Isi = IsiYonu.Soguk, Tip = VarlikTipi.Ruhsal,
                YakalamaAleti = YakalamaAleti.Gramofon, UyanikOlayAdi = "KesikBas",
                ModelDosyasi = "dullahan_binmis"
            },
            new YaratikVerisi
            {
                Id = YaratikId.Kikimora, Ad = "Kikimora",
                Enerjiler = new[] { Enerji.Ses, Enerji.Isik, Enerji.Elektrik },
                BaskinEnerji = Enerji.Ses, Isi = IsiYonu.Yok, Tip = VarlikTipi.Ruhsal,
                YakalamaAleti = YakalamaAleti.Gramofon, UyanikOlayAdi = "Kabus",
                ModelDosyasi = "kikimora_kod"
            },
            new YaratikVerisi
            {
                Id = YaratikId.Wisp, Ad = "Wisp",
                Enerjiler = new[] { Enerji.Isi, Enerji.Isik, Enerji.Elektrik },
                BaskinEnerji = Enerji.Elektrik, Isi = IsiYonu.Soguk, Tip = VarlikTipi.Ruhsal,
                YakalamaAleti = YakalamaAleti.LeydenSisesi, UyanikOlayAdi = "Emis",
                ModelDosyasi = "wisp_v2"
            }
        };

        public static IReadOnlyList<YaratikVerisi> Hepsi => TumYaratiklar;

        public static YaratikVerisi Getir(YaratikId id) => TumYaratiklar[(int)id];

        public static Enerji AletEnerjisi(TurAleti alet) => (Enerji)(int)alet;

        public static YakalamaAleti BaskinaGoreAlet(Enerji baskin) => baskin switch
        {
            Enerji.Madde => YakalamaAleti.CamFanus,
            Enerji.Ses => YakalamaAleti.Gramofon,
            Enerji.Isi => YakalamaAleti.Termos,
            Enerji.Isik => YakalamaAleti.Ayna,
            Enerji.Elektrik => YakalamaAleti.LeydenSisesi,
            _ => YakalamaAleti.CamFanus
        };
    }
}
