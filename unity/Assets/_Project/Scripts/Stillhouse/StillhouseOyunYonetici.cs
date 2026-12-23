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

        public YaratikVerisi AktifYaratik { get; private set; }
        public RobotDurumu Robot { get; private set; }
        public DefterMantigi Defter { get; private set; }
        public AletTepkiSistemi Tepkiler { get; private set; }
        public YakalamaSistemi Yakalama { get; private set; }
        public Vector2 BolgeMerkezi { get; private set; }
        public bool UyanikTur { get; private set; }
        public bool AletCemberiAcik { get; private set; }

        public event Action<TepkiSonucu> AletTepkiVerdi;
        public event Action<TurRaporu> TurBitti;
        public event Action<bool> AletCemberiDegisti;

        void Awake()
        {
            YeniTurBaslat(Vector2.zero);
        }

        void OnDisable()
        {
            if (AletCemberiAcik) AletCemberiAyarla(false);
        }

        /// <summary>ALETLER çemberini gerçek zamanlı açar/kapatır (ağır çekim yok, oyun 1.0x akmaya devam eder).</summary>
        public void AletCemberiAyarla(bool acik)
        {
            if (AletCemberiAcik == acik) return;
            AletCemberiAcik = acik;
            AletCemberiDegisti?.Invoke(acik);
        }

        public OyunAsamasi Asama => asama;
        public float BolgeYaricapi => bolgeYaricapi;
        bool _egitim;
        TurAleti? _ortamAleti;
        bool _yalitimliKapak;

        /// <summary>Uygulama turu kurarken çağırır: aşama, zorluk ve (eğitim için) sabit yaratık.</summary>
        public void Ayarla(OyunAsamasi a, int z, YaratikId? sabit, float yaricap, bool egitim = false, bool yalitimliKapak = false, bool uyanik = false, TurAleti? ortam = null)
        {
            _ortamAleti = ortam;
            asama = a;
            zorluk = Mathf.Clamp(z, 1, 5);
            rastgeleYaratik = !sabit.HasValue;
            if (sabit.HasValue) sabitYaratik = sabit.Value;
            bolgeYaricapi = yaricap;
            _egitim = egitim;
            _yalitimliKapak = yalitimliKapak;
            UyanikTur = uyanik;
        }

        /// <summary>Taşma anında yakalama sistemi mevcut ilerlemeyi ve kancayı bozmadan uyanık kurallara geçer.</summary>
        public void Uyandir()
        {
            asama = OyunAsamasi.Tasma;
            UyanikTur = true;
            if (Yakalama != null) Yakalama.Uyandir();
            else Yakalama = new YakalamaSistemi(AktifYaratik.Id, true, _yalitimliKapak, zorluk);
        }

        public void BolgeGuncelle(Vector2 bolgeMerkezi) => BolgeMerkezi = bolgeMerkezi;

        public void YeniTurBaslat(Vector2 bolgeMerkezi, int? tohum = null, YaratikId? haricTut = null)
        {
            var rng = tohum.HasValue ? new System.Random(tohum.Value) : new System.Random(Guid.NewGuid().GetHashCode());
            YaratikId tur;
            if (rastgeleYaratik)
            {
                int sec = rng.Next(0, 10);
                if (haricTut.HasValue && sec == (int)haricTut.Value) sec = (sec + 1 + rng.Next(0, 9)) % 10;
                tur = (YaratikId)sec;
            }
            else tur = sabitYaratik;

            AktifYaratik = StillhouseKatalog.Getir(tur);
            BolgeMerkezi = bolgeMerkezi;
            Robot = new RobotDurumu();
            Defter = new DefterMantigi();
            Tepkiler = new AletTepkiSistemi(tur, zorluk, tohum, _egitim, _ortamAleti);
            Yakalama = new YakalamaSistemi(tur, UyanikTur, _yalitimliKapak, zorluk);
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
            var etki = Yakalama.Guncelle(girdi);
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
