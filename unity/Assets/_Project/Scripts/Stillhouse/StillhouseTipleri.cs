namespace ARaki.Stillhouse
{
    public enum Enerji
    {
        Madde = 0,
        Ses = 1,
        Isi = 2,
        Isik = 3,
        Elektrik = 4
    }

    public enum IsiYonu
    {
        Yok = 0,
        Soguk = 1,
        Sicak = 2
    }

    public enum VarlikTipi
    {
        Bedenli = 0,
        Ruhsal = 1
    }

    public enum TurAleti
    {
        Tuz = 0,
        Diyapazon = 1,
        Mum = 2,
        Prizma = 3,
        Ampul = 4
    }

    public enum YakalamaAleti
    {
        CamFanus = 0,
        Gramofon = 1,
        Termos = 2,
        Ayna = 3,
        LeydenSisesi = 4
    }

    public enum Vites
    {
        Duruyor = 0,
        Yavas = 1,
        Normal = 2,
        Hizli = 3
    }

    public enum DefterIsareti
    {
        Bos = 0,
        Var = 1,
        Yok = 2
    }

    public enum OyunAsamasi
    {
        Tespit = 1,
        Yakalama = 2,
        Tasma = 3,
        Sonsuz = 4
    }

    public enum YaratikId
    {
        Karakoncolos = 0,
        Kobold = 1,
        Gremlin = 2,
        Ifrit = 3,
        Barghest = 4,
        Changeling = 5,
        Lampad = 6,
        Dullahan = 7,
        Kikimora = 8,
        Wisp = 9
    }

    public enum TepkiTipi
    {
        TepkiYok = 0,
        GercekTepki = 1,
        SahteTepki = 2,
        RobotCokYakin = 3
    }

    public enum YakalamaDurumu
    {
        HazirDegil = 0,
        Hazir = 1,
        Aktif = 2,
        KapatmaPenceresi = 3,
        Yakalandi = 4,
        Basarisiz = 5
    }
}
