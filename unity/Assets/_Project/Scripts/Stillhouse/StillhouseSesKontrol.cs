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
        AudioSource ofisFloresanKaynak;
        AudioSource telsizArkaKaynak;
        AudioSource perdeEfektKaynak;
        AudioSource yonluEfektKaynak;
        AudioSource eylemDonguKaynak;
        AudioSource kalpKaynak;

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

        [Header("Ek Korku ve Etkilesim Efektleri")]
        [SerializeField] AudioClip yaratikBelirme;
        [SerializeField] AudioClip yaratikSaldiriUyari;
        [SerializeField] AudioClip kalpAtisiDongu;
        [SerializeField] AudioClip aletBirak;
        [SerializeField] AudioClip aletAl;
        [SerializeField] AudioClip evGicirti;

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
        float hedefOrtamBastir;
        float hedefTehlike;
        bool _ofisTasma;
        bool _ofisAcik;
        bool _ortamAcik;
        AudioSource[] _yonluHavuz;
        int _yonluIdx;
        float hedefEylemSes;
        float hedefEylemPerde = 1f;

        void Awake()
        {
            if (efektKaynak == null) efektKaynak = KaynakEkle("Efekt", false);
            if (ortamKaynak == null) ortamKaynak = KaynakEkle("Ortam", true);
            if (tilsimKaynak == null) tilsimKaynak = KaynakEkle("Tilsim", true);
            if (parazitKaynak == null) parazitKaynak = KaynakEkle("Parazit", true);
            if (motorKaynak == null) motorKaynak = KaynakEkle("Motor", true);
            if (ofisMuzikKaynak == null) ofisMuzikKaynak = KaynakEkle("OfisMuzik", true);
            if (ofisFloresanKaynak == null) ofisFloresanKaynak = KaynakEkle("OfisFloresan", true);
            if (telsizArkaKaynak == null) telsizArkaKaynak = KaynakEkle("TelsizArka", true);
            if (perdeEfektKaynak == null) perdeEfektKaynak = KaynakEkle("PerdeEfekt", false);
            if (yonluEfektKaynak == null) yonluEfektKaynak = KaynakEkle("YonluEfekt", false);
            if (eylemDonguKaynak == null) eylemDonguKaynak = KaynakEkle("EylemDongu", true);
            if (kalpKaynak == null) kalpKaynak = KaynakEkle("KalpAtisi", true);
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
            if (kalpAtisiDongu != null) DonguBaslat(kalpKaynak, kalpAtisiDongu, 0f);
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
            float dt = Time.unscaledDeltaTime;
            float k = 1f - Mathf.Exp(-6f * dt);
            if (ortamKaynak != null)
            {
                // Yalnız saha aktifken çalar; Rapor ve Bağlantı ekranlarında tekrar yükselmez!
                float hedefOrtam = (_ortamAcik && !_ofisAcik) ? ortamSes * (1f - hedefOrtamBastir) : 0f;
                ortamKaynak.volume = Mathf.Lerp(ortamKaynak.volume, hedefOrtam, 1f - Mathf.Exp(-3.5f * dt));
                ortamKaynak.pitch = Mathf.Lerp(ortamKaynak.pitch, Mathf.Lerp(1.0f, 0.88f, hedefTehlike), k);
            }
            if (ofisFloresanKaynak != null && _ofisAcik)
            {
                float tit = _ofisTasma ? (Mathf.PerlinNoise(Time.unscaledTime * 11f, 0.2f) > 0.32f ? 1f : 0.22f) : 1f;
                ofisFloresanKaynak.volume = Mathf.Lerp(ofisFloresanKaynak.volume, (_ofisTasma ? 0.22f : 0.11f) * tit, k);
            }
            if (tilsimKaynak != null)
                tilsimKaynak.volume = Mathf.Lerp(tilsimKaynak.volume, hedefTilsim * maksTilsimSes, k);
            if (parazitKaynak != null)
                parazitKaynak.volume = Mathf.Lerp(parazitKaynak.volume, hedefParazit * maksParazitSes, k);
            if (telsizArkaKaynak != null)
                telsizArkaKaynak.volume = Mathf.Lerp(telsizArkaKaynak.volume, hedefTelsiz, k);
            if (eylemDonguKaynak != null)
            {
                eylemDonguKaynak.volume = Mathf.Lerp(eylemDonguKaynak.volume, hedefEylemSes, 1f - Mathf.Exp(-10f * dt));
                eylemDonguKaynak.pitch = Mathf.Lerp(eylemDonguKaynak.pitch, hedefEylemPerde, k);
                if (hedefEylemSes <= 0.005f && eylemDonguKaynak.volume < 0.01f && eylemDonguKaynak.isPlaying)
                    eylemDonguKaynak.Stop();
            }
            if (kalpKaynak != null && kalpAtisiDongu != null)
            {
                // Yalnız yüksek tehlikede veya son canda boğuk kalp atışı yükselir
                float kalpYogunluk = _ofisAcik ? 0f : Mathf.InverseLerp(0.32f, 0.95f, hedefTehlike);
                kalpKaynak.volume = Mathf.Lerp(kalpKaynak.volume, kalpYogunluk * 0.44f, 1f - Mathf.Exp(-4.5f * dt));
                kalpKaynak.pitch = Mathf.Lerp(kalpKaynak.pitch, Mathf.Lerp(0.94f, 1.26f, kalpYogunluk), k);
            }
            if (motorKaynak != null)
            {
                float hedefSes = hedefMotorHiz > 0.02f ? Mathf.Lerp(0.25f, 1.0f, hedefMotorHiz) * maksMotorSes : 0f;
                float motorPerde = Mathf.Lerp(0.75f, 1.45f, hedefMotorHiz);
                motorKaynak.volume = Mathf.Lerp(motorKaynak.volume, hedefSes, k);
                motorKaynak.pitch = Mathf.Lerp(motorKaynak.pitch, motorPerde, k);
            }
        }

        /// <summary>Ofis sahnesinde Lumon tarzı fon müziğini ve floresan uğultusunu açar; sürüşte (acik=false) kapatır.</summary>
        public void OfisMuzigiAyarla(bool acik, bool tasmaSonrasi = false)
        {
            _ofisAcik = acik;
            _ofisTasma = tasmaSonrasi;
            if (ofisMuzikKaynak != null)
            {
                if (!acik) ofisMuzikKaynak.Stop();
                else
                {
                    var klip = tasmaSonrasi ? muzikOfisTasmaDongu : muzikOfisNormalDongu;
                    if (klip != null && (ofisMuzikKaynak.clip != klip || !ofisMuzikKaynak.isPlaying))
                        DonguBaslat(ofisMuzikKaynak, klip, ofisMuzikSes);
                }
            }
            if (ofisFloresanKaynak != null)
            {
                if (!acik) ofisFloresanKaynak.Stop();
                else if (ofisFloresanDongu != null && !ofisFloresanKaynak.isPlaying)
                    DonguBaslat(ofisFloresanKaynak, ofisFloresanDongu, tasmaSonrasi ? 0.22f : 0.11f);
            }
        }

        /// <summary>Stillhouse ortam uğultusu: sahada açık, ofiste/raporda kapalı.</summary>
        public void OrtamAyarla(bool acik)
        {
            _ortamAcik = acik;
            if (ortamKaynak == null) return;
            ortamKaynak.volume = acik ? ortamSes : 0f;
            if (!acik)
            {
                hedefTilsim = hedefParazit = hedefMotorHiz = hedefTelsiz = hedefOrtamBastir = hedefTehlike = hedefEylemSes = 0f;
                if (eylemDonguKaynak != null && eylemDonguKaynak.isPlaying) eylemDonguKaynak.Stop();
                if (kalpKaynak != null) kalpKaynak.volume = 0f;
            }
        }

        public void CevreSiddetiGuncelle(float tilsimYakinlik01, float elektrikParazit01, float motorHiz01 = 0f, bool telsizAcik = false, float telsizSeviye01 = 0f, float ortamBastir01 = 0f, float tehlike01 = 0f)
        {
            hedefTilsim = Mathf.Clamp01(tilsimYakinlik01);
            hedefParazit = Mathf.Clamp01(elektrikParazit01);
            hedefMotorHiz = Mathf.Clamp01(motorHiz01);
            hedefTelsiz = telsizAcik ? Mathf.Lerp(0.065f, 0.22f, Mathf.Clamp01(telsizSeviye01)) : 0f;
            hedefOrtamBastir = Mathf.Clamp01(ortamBastir01);
            hedefTehlike = Mathf.Clamp01(tehlike01);
        }

        /// <summary>Yakalama (gramofon/leyden) veya kule tamiri sırasında sürekli gerilim sesi çalar (0=kapalı, 1=gramofon, 2=şarj/yakalama, 3=tamir).</summary>
        public void EylemDongusuAyarla(int tur, float yogunluk01 = 0f, float ilerleme01 = 0f)
        {
            if (eylemDonguKaynak == null) return;
            if (tur <= 0 || yogunluk01 <= 0.01f)
            {
                hedefEylemSes = 0f;
                return;
            }
            AudioClip klip = tur == 1 ? gramofonKayitDongu : tur == 2 ? leydenSarjDongu : kuleTamirDongu;
            if (klip == null) { hedefEylemSes = 0f; return; }
            if (eylemDonguKaynak.clip != klip || !eylemDonguKaynak.isPlaying)
                DonguBaslat(eylemDonguKaynak, klip, 0.02f);
            hedefEylemSes = Mathf.Clamp01(yogunluk01) * (tur == 3 ? 0.42f : 0.50f);
            hedefEylemPerde = tur == 3 ? Mathf.Lerp(0.92f, 1.18f, ilerleme01) : Mathf.Lerp(0.86f, 1.44f, ilerleme01);
        }

        void AletCemberiDegisti(bool acik)
        {
            TekCal(cemberSec, acik ? 0.65f : 0.45f);
        }

        public void YaratikSesiCal(YaratikId tur, float ses = 0.88f, float pan = 0f, bool arkada = false)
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
            float dogalPerde = Random.Range(0.94f, 1.06f) * (arkada ? 0.91f : 1.0f);
            YonluCal(klip, ses, dogalPerde, pan, arkada);
        }

        public void YaratikBelirdi(bool saldiri, float pan = 0f, bool arkada = false)
        {
            AudioClip klip = saldiri ? yaratikSaldiriUyari : yaratikBelirme;
            YonluCal(klip, saldiri ? 0.86f : 0.62f, Random.Range(0.95f, 1.05f), pan, arkada);
        }

        public void AletBirakildi() => TekCal(aletBirak != null ? aletBirak : cemberSec, 0.85f);
        public void AletAlindi() => TekCal(aletAl != null ? aletAl : cemberSec, 0.85f);
        public void EvGicirtisiCal(float pan) => YonluCal(evGicirti, 0.36f, Random.Range(0.90f, 1.08f), pan, false);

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
        public void DiyapazonCal(float perde = 1f, float ses = 0.85f, float pan = 0f, bool arkada = false) => YonluCal(diyapazonTini, ses, perde, pan, arkada);
        public void TuzDokuldu(float ses = 0.8f) => TekCal(tuzDokme, ses);
        public void TuzIziCal(float pan = 0f, bool arkada = false) => YonluCal(tuzDokme, 0.44f, 1.22f, pan, arkada);
        public void MumHarladi(float pan = 0f, bool arkada = false) => YonluCal(ifritAlevHarlama, 0.48f, 1.18f, pan, arkada);
        public void MumSondu(float pan = 0f, bool arkada = false) => YonluCal(mumSonme, 0.85f, 1f, pan, arkada);
        public void AmpulTitredi(float ses = 0.52f, float pan = 0f, bool arkada = false) => YonluCal(telsizCizirtiKisa, ses, 1.35f, pan, arkada);
        public void AmpulPatladi(float pan = 0f, bool arkada = false) => YonluCal(ampulPatlama, 0.92f, 1f, pan, arkada);
        public void PrizmaYansidi(float ses = 0.8f, float pan = 0f, bool arkada = false) => YonluCal(prizmaIsikYansima, ses, 1f, pan, arkada);
        public void TermosKapandi() => TekCal(termosKapak, 0.9f);
        public void FanusKapandi() => TekCal(fanusKapanma, 0.9f);
        public void AynaParladi() => TekCal(aynaParlama, 0.85f);
        public void KapatmaPenceresiCal() => PerdeliCal(cemberSec, 1.38f, 0.85f);
        public void YakalamaBasariliCal() => TekCal(yakalamaBasarili, 0.9f);
        public void YakalamaBasarisizCal() => TekCal(yakalamaBasarisiz, 0.9f);
        public void HasarCal() => TekCal(hasarCarpisma, 0.95f);
        public void TasmaUyariCal() => TekCal(tasmaUyari, 0.9f);

        void YonluCal(AudioClip klip, float ses, float perde, float pan, bool arkada)
        {
            if (klip == null) return;
            float simdi = Time.unscaledTime;
            if (_sonCal.TryGetValue(klip, out float once) && simdi - once < 0.14f) return;
            _sonCal[klip] = simdi;
            // 4 kaynaklı havuz: arka arkaya çalan yönlü sesler birbirinin pan/perdesini bozmaz
            if (_yonluHavuz == null)
            {
                _yonluHavuz = new AudioSource[4];
                _yonluHavuz[0] = yonluEfektKaynak != null ? yonluEfektKaynak : gameObject.AddComponent<AudioSource>();
                for (int i = 1; i < _yonluHavuz.Length; i++)
                {
                    var s = gameObject.AddComponent<AudioSource>();
                    s.playOnAwake = false;
                    s.spatialBlend = 0f;
                    _yonluHavuz[i] = s;
                }
            }
            var src = _yonluHavuz[_yonluIdx];
            _yonluIdx = (_yonluIdx + 1) % _yonluHavuz.Length;
            if (src == null) return;
            src.panStereo = Mathf.Clamp(pan, -0.88f, 0.88f);
            src.pitch = Mathf.Clamp(perde * (arkada ? 0.93f : 1f), 0.55f, 1.75f);
            src.PlayOneShot(klip, ses * (arkada ? 0.68f : 0.84f));
        }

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
