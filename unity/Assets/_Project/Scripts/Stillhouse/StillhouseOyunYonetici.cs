using System;
using UnityEngine;

namespace ARaki.Stillhouse
{
    public struct TurRaporu
    {
        public YaratikId GercekTur;
        public YaratikId? OyuncuTeshisi;
        public bool TeshisDogru;
        public bool Yakalandi;
        public bool RobotBozuldu;
        public int FotografSayisi;
        public int PortalSayisi;
        public int SigortaKesintisi;
        public int ToplamKanitDenemesi;
    }

    /// <summary>
    /// Stillhouse tur yöneticisi: sahneye bırakıp tek bileşenle tüm tur çekirdeğini
    /// (robot durumu, defter, olasılıklı alet tepkileri, yakalama durum makinesi) çalıştırır.
    /// </summary>
    public sealed class StillhouseOyunYonetici : MonoBehaviour
    {
        [Header("Tur Ayarlari")]
        [SerializeField] OyunAsamasi asama = OyunAsamasi.Yakalama;
        [SerializeField, Range(1, 5)] int zorluk = 1;
        [SerializeField] bool rastgeleYaratik = true;
        [SerializeField] YaratikId sabitYaratik = YaratikId.Karakoncolos;
        [SerializeField] float bolgeYaricapi = 1.8f;
        [SerializeField, Range(0.1f, 0.5f)] float cemberAgirCekimOlcegi = 0.25f;

        public YaratikVerisi AktifYaratik { get; private set; }
        public RobotDurumu Robot { get; private set; }
        public DefterMantigi Defter { get; private set; }
        public AletTepkiSistemi Tepkiler { get; private set; }
        public YakalamaSistemi Yakalama { get; private set; }
        public Vector2 BolgeMerkezi { get; private set; }
        public bool UyanikTur => asama >= OyunAsamasi.Tasma;
        public bool AgirCekimAktif { get; private set; }

        public event Action<TepkiSonucu> AletTepkiVerdi;
        public event Action<TurRaporu> TurBitti;
        public event Action<bool> AgirCekimDegisti;

        void Awake()
        {
            YeniTurBaslat(Vector2.zero);
        }

        void OnDisable()
        {
            if (AgirCekimAktif) AgirCekimAyarla(false);
        }

        /// <summary>ALETLER çemberi basılı tutulunca oyunu ağır çekime alır, bırakınca normale döndürür.</summary>
        public void AgirCekimAyarla(bool acik)
        {
            if (AgirCekimAktif == acik) return;
            AgirCekimAktif = acik;
            Time.timeScale = acik ? cemberAgirCekimOlcegi : 1.0f;
            Time.fixedDeltaTime = 0.02f * Time.timeScale;
            AgirCekimDegisti?.Invoke(acik);
        }

        public void YeniTurBaslat(Vector2 bolgeMerkezi, int? tohum = null)
        {
            var rng = tohum.HasValue ? new System.Random(tohum.Value) : new System.Random();
            var tur = rastgeleYaratik ? (YaratikId)rng.Next(0, 10) : sabitYaratik;

            AktifYaratik = StillhouseKatalog.Getir(tur);
            BolgeMerkezi = bolgeMerkezi;
            Robot = new RobotDurumu();
            Defter = new DefterMantigi();
            Tepkiler = new AletTepkiSistemi(tur, zorluk, tohum);
            Yakalama = new YakalamaSistemi(tur, UyanikTur);
        }

        public void RobotGuncelle(float dt, bool hareketEdiyor)
        {
            Robot?.Guncelle(dt, hareketEdiyor);
        }

        public TepkiSonucu TurAletiDene(TurAleti alet, Vector2 aletKonumu, Vector2 robotKonumu)
        {
            bool bolgede = Vector2.Distance(aletKonumu, BolgeMerkezi) <= bolgeYaricapi;
            var sonuc = Tepkiler.Dene(alet, aletKonumu, robotKonumu, bolgede, Robot.FarAcik);
            AletTepkiVerdi?.Invoke(sonuc);
            return sonuc;
        }

        public float TermometreOku(Vector2 robotKonumu)
        {
            bool bolgede = Vector2.Distance(robotKonumu, BolgeMerkezi) <= bolgeYaricapi;
            return Tepkiler.TermometreOku(bolgede);
        }

        public YakalamaEtkiCiktisi YakalamaGuncelle(YakalamaGirdisi girdi)
        {
            var etki = Yakalama.Guncelle(girdi, out bool hasar);
            if (hasar) Robot.HasarAl(1);
            if (etki.FariZorlaAc) Robot.FarAcik = true;
            return etki;
        }

        public TurRaporu TuruBitir()
        {
            var rapor = new TurRaporu
            {
                GercekTur = AktifYaratik.Id,
                OyuncuTeshisi = Defter.SeciliTeshis,
                TeshisDogru = Defter.TeshisDogruMu(AktifYaratik.Id),
                Yakalandi = Yakalama.Durum == YakalamaDurumu.Yakalandi,
                RobotBozuldu = Robot.Bozuldu,
                FotografSayisi = Robot.CekilenFotografSayisi,
                PortalSayisi = Robot.AcilanPortalSayisi,
                SigortaKesintisi = Robot.OtomatikSigortaKesintisi(),
                ToplamKanitDenemesi = Tepkiler.TurKaydi.Count
            };
            TurBitti?.Invoke(rapor);
            return rapor;
        }
    }
}
