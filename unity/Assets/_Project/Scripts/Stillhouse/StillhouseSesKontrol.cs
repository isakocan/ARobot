using UnityEngine;

namespace ARaki.Stillhouse
{
    /// <summary>
    /// Stillhouse ses yöneticisi: ortam döngüsü, yaklaşma şiddetine göre tılsım uğultusu,
    /// elektrik paraziti, ağır çekim perde düşüşü (0.25x) ve tek seferlik alet/arayüz sesleri.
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

        [Header("Robot ve Arayuz")]
        [SerializeField] AudioClip farAc;
        [SerializeField] AudioClip farKapat;
        [SerializeField] AudioClip vitesDegis;
        [SerializeField] AudioClip agirCekimGir;
        [SerializeField] AudioClip agirCekimCik;
        [SerializeField] AudioClip cemberSec;
        [SerializeField] AudioClip defterSayfa;
        [SerializeField] AudioClip fotografDeklansor;

        [Header("Alet ve Sensor")]
        [SerializeField] AudioClip tilsimUgultu;
        [SerializeField] AudioClip termometreSogukUyari;
        [SerializeField] AudioClip diyapazonTini;
        [SerializeField] AudioClip tuzDokme;
        [SerializeField] AudioClip mumSonme;
        [SerializeField] AudioClip termosKapak;
        [SerializeField] AudioClip yakalamaBasarili;

        [Header("Yaratik ve Atmosfer")]
        [SerializeField] AudioClip ortamStillhouseDongu;
        [SerializeField] AudioClip karakoncolosNefes;
        [SerializeField] AudioClip dullahanNalUzak;
        [SerializeField] AudioClip elektrikParazitDongu;
        [SerializeField] AudioClip hasarCarpisma;
        [SerializeField] AudioClip tasmaUyari;

        [Header("Denge")]
        [SerializeField, Range(0f, 1f)] float ortamSes = 0.55f;
        [SerializeField, Range(0f, 1f)] float maksTilsimSes = 0.72f;
        [SerializeField, Range(0f, 1f)] float maksParazitSes = 0.50f;
        [SerializeField, Range(0.4f, 1f)] float agirCekimPerde = 0.68f;

        float hedefTilsim;
        float hedefParazit;
        float hedefPerde = 1.0f;

        void Awake()
        {
            if (efektKaynak == null) efektKaynak = KaynakEkle("Efekt", false);
            if (ortamKaynak == null) ortamKaynak = KaynakEkle("Ortam", true);
            if (tilsimKaynak == null) tilsimKaynak = KaynakEkle("Tilsim", true);
            if (parazitKaynak == null) parazitKaynak = KaynakEkle("Parazit", true);
        }

        void OnEnable()
        {
            if (yonetici != null)
                yonetici.AgirCekimDegisti += AgirCekimDegisti;

            DonguBaslat(ortamKaynak, ortamStillhouseDongu, ortamSes);
            DonguBaslat(tilsimKaynak, tilsimUgultu, 0f);
            DonguBaslat(parazitKaynak, elektrikParazitDongu, 0f);
        }

        void OnDisable()
        {
            if (yonetici != null)
                yonetici.AgirCekimDegisti -= AgirCekimDegisti;
        }

        void Update()
        {
            float k = 1f - Mathf.Exp(-6f * Time.unscaledDeltaTime);
            if (tilsimKaynak != null)
                tilsimKaynak.volume = Mathf.Lerp(tilsimKaynak.volume, hedefTilsim * maksTilsimSes, k);
            if (parazitKaynak != null)
                parazitKaynak.volume = Mathf.Lerp(parazitKaynak.volume, hedefParazit * maksParazitSes, k);
            if (ortamKaynak != null)
                ortamKaynak.pitch = Mathf.Lerp(ortamKaynak.pitch, hedefPerde, k);
            if (tilsimKaynak != null)
                tilsimKaynak.pitch = Mathf.Lerp(tilsimKaynak.pitch, hedefPerde, k);
        }

        public void CevreSiddetiGuncelle(float tilsimYakinlik01, float elektrikParazit01)
        {
            hedefTilsim = Mathf.Clamp01(tilsimYakinlik01);
            hedefParazit = Mathf.Clamp01(elektrikParazit01);
        }

        void AgirCekimDegisti(bool acik)
        {
            hedefPerde = acik ? agirCekimPerde : 1.0f;
            TekCal(acik ? agirCekimGir : agirCekimCik, 0.85f);
        }

        public void FarDegisti(bool acik) => TekCal(acik ? farAc : farKapat, 0.9f);
        public void VitesDegisti() => TekCal(vitesDegis, 0.75f);
        public void CemberSecildi() => TekCal(cemberSec, 0.7f);
        public void DefterAcildi() => TekCal(defterSayfa, 0.8f);
        public void FotografCekildi() => TekCal(fotografDeklansor, 0.9f);
        public void SogukUyariCal() => TekCal(termometreSogukUyari, 0.75f);
        public void DiyapazonCal() => TekCal(diyapazonTini, 0.85f);
        public void TuzDokuldu() => TekCal(tuzDokme, 0.8f);
        public void MumSondu() => TekCal(mumSonme, 0.85f);
        public void TermosKapandi() => TekCal(termosKapak, 0.9f);
        public void YakalamaBasariliCal() => TekCal(yakalamaBasarili, 0.9f);
        public void KarakoncolosNefesCal() => TekCal(karakoncolosNefes, 0.9f);
        public void DullahanNalCal() => TekCal(dullahanNalUzak, 0.85f);
        public void HasarCal() => TekCal(hasarCarpisma, 0.95f);
        public void TasmaUyariCal() => TekCal(tasmaUyari, 0.9f);

        void TekCal(AudioClip klip, float ses = 1f)
        {
            if (efektKaynak == null || klip == null) return;
            efektKaynak.PlayOneShot(klip, ses);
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
