using UnityEngine;

namespace ARaki.Stillhouse
{
    /// <summary>
    /// Stillhouse tam ses ve müzik yöneticisi (50 WAV klip):
    /// - Saha: ortam döngüsü, yaklaşmaya bağlı tılsım uğultusu, hızla perdesi yükselen robot motoru,
    ///   elektrik paraziti, ağır çekim (0.25x) perde düşüşü, çarpışma freni ve 10 yaratığın tamamı.
    /// - Ofis: Lumon tarzı soğuk kurumsal fon müziği (Taşma'dan sonra bozuk kaset sürümü),
    ///   floresan uğultusu, daktilo/damga ve e-posta bildirimleri.
    /// Klipler: unity/Assets/_Project/Audio/Stillhouse/*.wav
    /// </summary>
    public sealed class StillhouseSesKontrol : MonoBehaviour
    {
        [Header("Baglantilar")]
        [SerializeField] StillhouseOyunYonetici yonetici;
        [SerializeField] AudioSource efektKaynak;
        [SerializeField] AudioSource ortamKaynak;
        [SerializeField] AudioSource tilsimKaynak;
        [SerializeField] AudioSource parazitKaynak;
        [SerializeField] AudioSource motorKaynak;
        [SerializeField] AudioSource ofisMuzikKaynak;
        AudioSource telsizArkaKaynak;
        AudioSource perdeEfektKaynak;

        [Header("Ofis Muzigi ve Ortam")]
        [SerializeField] AudioClip muzikOfisNormalDongu;
        [SerializeField] AudioClip muzikOfisTasmaDongu;
        [SerializeField] AudioClip ofisFloresanDongu;
        [SerializeField] AudioClip ortamStillhouseDongu;
        [SerializeField] AudioClip motorRobotDongu;
        [SerializeField] AudioClip elektrikParazitDongu;

        [Header("Robot, Arayuz ve Ofis Efektleri")]
        [SerializeField] AudioClip farAc;
        [SerializeField] AudioClip farKapat;
        [SerializeField] AudioClip vitesDegis;
        [SerializeField] AudioClip agirCekimGir;
        [SerializeField] AudioClip agirCekimCik;
        [SerializeField] AudioClip cemberSec;
        [SerializeField] AudioClip defterSayfa;
        [SerializeField] AudioClip fotografDeklansor;
        [SerializeField] AudioClip raporDaktiloTus;
        [SerializeField] AudioClip raporDamga;
        [SerializeField] AudioClip epostaBildirim;
        [SerializeField] AudioClip portalAcilis;
        [SerializeField] AudioClip kuleSaklan;
        [SerializeField] AudioClip kuleTamirDongu;
        [SerializeField] AudioClip donanimUyariBip;
        [SerializeField] AudioClip frenUyari;
        [SerializeField] AudioClip bataryaDusuk;
        [SerializeField] AudioClip telsizCizirtiKisa;
        [SerializeField] AudioClip hasarCarpisma;
        [SerializeField] AudioClip tasmaUyari;

        [Header("Alet ve Yakalama")]
        [SerializeField] AudioClip tilsimUgultu;
        [SerializeField] AudioClip termometreSogukUyari;
        [SerializeField] AudioClip diyapazonTini;
        [SerializeField] AudioClip tuzDokme;
        [SerializeField] AudioClip mumSonme;
        [SerializeField] AudioClip ampulPatlama;
        [SerializeField] AudioClip prizmaIsikYansima;
        [SerializeField] AudioClip termosKapak;
        [SerializeField] AudioClip fanusKapanma;
        [SerializeField] AudioClip gramofonKayitDongu;
        [SerializeField] AudioClip aynaParlama;
        [SerializeField] AudioClip leydenSarjDongu;
        [SerializeField] AudioClip yakalamaBasarili;
        [SerializeField] AudioClip yakalamaBasarisiz;

        [Header("10 Yaratik Ses Imzalari")]
        [SerializeField] AudioClip karakoncolosNefes;
        [SerializeField] AudioClip koboldKikirdama;
        [SerializeField] AudioClip gremlinMekanikTirmik;
        [SerializeField] AudioClip ifritAlevHarlama;
        [SerializeField] AudioClip barghestUluma;
        [SerializeField] AudioClip changelingFisilti;
        [SerializeField] AudioClip lampadEzgi;
        [SerializeField] AudioClip dullahanNalUzak;
        [SerializeField] AudioClip kikimoraTikirtilar;
        [SerializeField] AudioClip wispTitresim;

        [Header("Denge")]
        [SerializeField, Range(0f, 1f)] float ortamSes = 0.42f;
        [SerializeField, Range(0f, 1f)] float ofisMuzikSes = 0.34f;
        [SerializeField, Range(0f, 1f)] float maksMotorSes = 0.24f;
        [SerializeField, Range(0f, 1f)] float maksTilsimSes = 0.56f;
        [SerializeField, Range(0f, 1f)] float maksParazitSes = 0.38f;

        readonly System.Collections.Generic.Dictionary<AudioClip, float> _sonCal = new System.Collections.Generic.Dictionary<AudioClip, float>();

        float hedefTilsim;
        float hedefParazit;
        float hedefMotorHiz;
        float hedefTelsiz;

        void Awake()
        {
            if (efektKaynak == null) efektKaynak = KaynakEkle("Efekt", false);
            if (ortamKaynak == null) ortamKaynak = KaynakEkle("Ortam", true);
            if (tilsimKaynak == null) tilsimKaynak = KaynakEkle("Tilsim", true);
            if (parazitKaynak == null) parazitKaynak = KaynakEkle("Parazit", true);
            if (motorKaynak == null) motorKaynak = KaynakEkle("Motor", true);
            if (ofisMuzikKaynak == null) ofisMuzikKaynak = KaynakEkle("OfisMuzik", true);
            if (telsizArkaKaynak == null) telsizArkaKaynak = KaynakEkle("TelsizArka", true);
            if (perdeEfektKaynak == null) perdeEfektKaynak = KaynakEkle("PerdeEfekt", false);
        }

        static AudioClip TelsizArkaKlipUret()
        {
            const int sr = 22050;
            const int n = sr * 4;
            var data = new float[n];
            var rng = new System.Random(1978);
            float lp1 = 0f, lp2 = 0f, hp = 0f, prev = 0f;
            for (int i = 0; i < n; i++)
            {
                float t = i / (float)sr;
                float raw = ((float)rng.NextDouble() * 2f - 1f) * 0.25f;
                // Çok hafif sıcak analog taşıyıcı uğultusu + yumuşak bant sınırlı radyo nefesi
                raw += 0.045f * Mathf.Sin(2f * Mathf.PI * 112f * t);
                raw *= 0.88f + 0.12f * Mathf.Sin(2f * Mathf.PI * 0.75f * t);
                lp1 += 0.14f * (raw - lp1);
                lp2 += 0.14f * (lp1 - lp2);
                hp = 0.95f * (hp + lp2 - prev);
                prev = lp2;
                data[i] = Mathf.Clamp(hp * 0.85f, -0.4f, 0.4f);
            }
            // Kusursuz döngü için ilk/son 800 örnekte yumuşak geçiş
            for (int i = 0; i < 800; i++)
            {
                float w = i / 800f;
                data[i] = Mathf.Lerp(data[n - 800 + i], data[i], w);
            }
            var c = AudioClip.Create("TelsizArkaHiss", n, 1, sr, false);
            c.SetData(data, 0);
            return c;
        }

        void OnEnable()
        {
            if (yonetici != null)
                yonetici.AletCemberiDegisti += AletCemberiDegisti;

            DonguBaslat(ortamKaynak, ortamStillhouseDongu, ortamSes);
            DonguBaslat(tilsimKaynak, tilsimUgultu, 0f);
            DonguBaslat(parazitKaynak, elektrikParazitDongu, 0f);
            DonguBaslat(motorKaynak, motorRobotDongu, 0f);
            if (telsizArkaKaynak != null && telsizArkaKaynak.clip == null)
                DonguBaslat(telsizArkaKaynak, TelsizArkaKlipUret(), 0f);
        }

        void OnDisable()
        {
            if (yonetici != null)
                yonetici.AletCemberiDegisti -= AletCemberiDegisti;
        }

        void Update()
        {
            float k = 1f - Mathf.Exp(-6f * Time.unscaledDeltaTime);
            if (tilsimKaynak != null)
                tilsimKaynak.volume = Mathf.Lerp(tilsimKaynak.volume, hedefTilsim * maksTilsimSes, k);
            if (parazitKaynak != null)
                parazitKaynak.volume = Mathf.Lerp(parazitKaynak.volume, hedefParazit * maksParazitSes, k);
            if (telsizArkaKaynak != null)
                telsizArkaKaynak.volume = Mathf.Lerp(telsizArkaKaynak.volume, hedefTelsiz, k);
            if (motorKaynak != null)
            {
                float hedefSes = hedefMotorHiz > 0.02f ? Mathf.Lerp(0.25f, 1.0f, hedefMotorHiz) * maksMotorSes : 0f;
                float motorPerde = Mathf.Lerp(0.75f, 1.45f, hedefMotorHiz);
                motorKaynak.volume = Mathf.Lerp(motorKaynak.volume, hedefSes, k);
                motorKaynak.pitch = Mathf.Lerp(motorKaynak.pitch, motorPerde, k);
            }
        }

        /// <summary>Ofis sahnesinde Lumon tarzı fon müziğini açar; sürüşte (acik=false) kapatır.</summary>
        public void OfisMuzigiAyarla(bool acik, bool tasmaSonrasi = false)
        {
            if (ofisMuzikKaynak == null) return;
            if (!acik)
            {
                ofisMuzikKaynak.Stop();
                return;
            }
            var klip = tasmaSonrasi ? muzikOfisTasmaDongu : muzikOfisNormalDongu;
            if (klip != null && (ofisMuzikKaynak.clip != klip || !ofisMuzikKaynak.isPlaying))
                DonguBaslat(ofisMuzikKaynak, klip, ofisMuzikSes);
        }

        /// <summary>Stillhouse ortam uğultusu: sahada açık, ofiste kapalı.</summary>
        public void OrtamAyarla(bool acik)
        {
            if (ortamKaynak == null) return;
            ortamKaynak.volume = acik ? ortamSes : 0f;
            if (!acik) { hedefTilsim = hedefParazit = hedefMotorHiz = hedefTelsiz = 0f; }
        }

        public void CevreSiddetiGuncelle(float tilsimYakinlik01, float elektrikParazit01, float motorHiz01 = 0f, bool telsizAcik = false, float telsizSeviye01 = 0f)
        {
            hedefTilsim = Mathf.Clamp01(tilsimYakinlik01);
            hedefParazit = Mathf.Clamp01(elektrikParazit01);
            hedefMotorHiz = Mathf.Clamp01(motorHiz01);
            hedefTelsiz = telsizAcik ? Mathf.Lerp(0.065f, 0.22f, Mathf.Clamp01(telsizSeviye01)) : 0f;
        }

        void AletCemberiDegisti(bool acik)
        {
            TekCal(cemberSec, acik ? 0.65f : 0.45f);
        }

        public void YaratikSesiCal(YaratikId tur, float ses = 0.88f)
        {
            AudioClip klip = tur switch
            {
                YaratikId.Karakoncolos => karakoncolosNefes,
                YaratikId.Kobold => koboldKikirdama,
                YaratikId.Gremlin => gremlinMekanikTirmik,
                YaratikId.Ifrit => ifritAlevHarlama,
                YaratikId.Barghest => barghestUluma,
                YaratikId.Changeling => changelingFisilti,
                YaratikId.Lampad => lampadEzgi,
                YaratikId.Dullahan => dullahanNalUzak,
                YaratikId.Kikimora => kikimoraTikirtilar,
                YaratikId.Wisp => wispTitresim,
                _ => null
            };
            TekCal(klip, ses);
        }

        public void FarDegisti(bool acik) => TekCal(acik ? farAc : farKapat, 0.9f);
        public void VitesDegisti() => TekCal(vitesDegis, 0.75f);
        public void CemberSecildi() => TekCal(cemberSec, 0.7f);
        public void DefterAcildi() => TekCal(defterSayfa, 0.8f);
        public void FotografCekildi() => TekCal(fotografDeklansor, 0.9f);
        public void DaktiloTusCal() => TekCal(raporDaktiloTus, 0.65f);
        public void RaporDamgaCal() => TekCal(raporDamga, 0.9f);
        public void EpostaGeldi() => TekCal(epostaBildirim, 0.75f);
        public void PortalAcildi() => TekCal(portalAcilis, 0.9f);
        public void KuleyeSaklandi() => TekCal(kuleSaklan, 0.85f);
        public void DonanimUyariCal() => TekCal(donanimUyariBip, 0.7f);
        public void FrenUyarisiCal() => TekCal(frenUyari, 0.8f);
        public void BataryaDusukCal() => TekCal(bataryaDusuk, 0.8f);
        public void TelsizCizirtiCal() => TekCal(telsizCizirtiKisa, 0.52f);
        public void SogukUyariCal() => TekCal(termometreSogukUyari, 0.75f);
        public void DiyapazonCal(float perde = 1f, float ses = 0.85f) => PerdeliCal(diyapazonTini, perde, ses);
        public void TuzDokuldu(float ses = 0.8f) => TekCal(tuzDokme, ses);
        public void TuzIziCal() => PerdeliCal(tuzDokme, 1.22f, 0.42f);
        public void MumHarladi() => PerdeliCal(ifritAlevHarlama, 1.18f, 0.46f);
        public void MumSondu() => TekCal(mumSonme, 0.85f);
        public void AmpulTitredi(float ses = 0.52f) => PerdeliCal(telsizCizirtiKisa, 1.35f, ses);
        public void AmpulPatladi() => TekCal(ampulPatlama, 0.9f);
        public void PrizmaYansidi(float ses = 0.8f) => TekCal(prizmaIsikYansima, ses);
        public void TermosKapandi() => TekCal(termosKapak, 0.9f);
        public void FanusKapandi() => TekCal(fanusKapanma, 0.9f);
        public void AynaParladi() => TekCal(aynaParlama, 0.85f);
        public void KapatmaPenceresiCal() => PerdeliCal(cemberSec, 1.38f, 0.85f);
        public void YakalamaBasariliCal() => TekCal(yakalamaBasarili, 0.9f);
        public void YakalamaBasarisizCal() => TekCal(yakalamaBasarisiz, 0.9f);
        public void HasarCal() => TekCal(hasarCarpisma, 0.95f);
        public void TasmaUyariCal() => TekCal(tasmaUyari, 0.9f);

        void PerdeliCal(AudioClip klip, float perde, float ses = 0.8f)
        {
            var src = perdeEfektKaynak != null ? perdeEfektKaynak : efektKaynak;
            if (src == null || klip == null) return;
            float simdi = Time.unscaledTime;
            if (_sonCal.TryGetValue(klip, out float once) && simdi - once < 0.14f) return;
            _sonCal[klip] = simdi;
            src.pitch = Mathf.Clamp(perde, 0.55f, 1.75f);
            src.PlayOneShot(klip, ses * 0.80f);
        }

        void TekCal(AudioClip klip, float ses = 1f)
        {
            if (efektKaynak == null || klip == null) return;
            // Aynı ses efektinin üst üste binip kulak yormasını önle (en az 180 ms bekle)
            float simdi = Time.unscaledTime;
            if (_sonCal.TryGetValue(klip, out float once) && simdi - once < 0.18f) return;
            _sonCal[klip] = simdi;
            efektKaynak.PlayOneShot(klip, ses * 0.80f);
        }

        static void DonguBaslat(AudioSource kaynak, AudioClip klip, float ses)
        {
            if (kaynak == null || klip == null) return;
            kaynak.clip = klip;
            kaynak.loop = true;
            kaynak.volume = ses;
            if (!kaynak.isPlaying) kaynak.Play();
        }

        AudioSource KaynakEkle(string ad, bool dongu)
        {
            var go = new GameObject($"Ses_{ad}");
            go.transform.SetParent(transform, false);
            var src = go.AddComponent<AudioSource>();
            src.playOnAwake = false;
            src.loop = dongu;
            src.spatialBlend = 0f;
            return src;
        }
    }
}
