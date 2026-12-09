using UnityEngine;

namespace ARaki.Stillhouse
{
    /// <summary>
    /// StillhouseYapayKaranlik.shader parametrelerini oyun durumuna (far, guclu far yukseltmesi,
    /// batarya/bozulma, sicaklik tonu, elektrik paraziti ve korku/elektrik anlarinda kontrollu far
    /// titremesi) yumusak gecislerle baglar. Normal suruste far sabit ve kararli kalir.
    /// </summary>
    public sealed class StillhouseFarKontrol : MonoBehaviour
    {
        static readonly int IdKaranlik = Shader.PropertyToID("_Karanlik");
        static readonly int IdFarAcik = Shader.PropertyToID("_FarAcik");
        static readonly int IdFarMenzil = Shader.PropertyToID("_FarMenzil");
        static readonly int IdFarSiddet = Shader.PropertyToID("_FarSiddet");
        static readonly int IdFarTitreme = Shader.PropertyToID("_FarTitreme");
        static readonly int IdBugu = Shader.PropertyToID("_Bugu");
        static readonly int IdParazit = Shader.PropertyToID("_Parazit");

        [Header("Baglantilar")]
        [SerializeField] StillhouseOyunYonetici yonetici;
        [SerializeField] Material karanlikMalzemesi;

        [Header("Far Ayarlari")]
        [SerializeField, Range(0f, 1f)] float temelKaranlik = 0.94f;
        [SerializeField] float normalMenzil = 3.2f;
        [SerializeField] float gucluFarMenzil = 4.6f;
        [SerializeField] float normalSiddet = 1.02f;
        [SerializeField] float gucluFarSiddet = 1.45f;
        [SerializeField] float gecisHizi = 8.0f;

        float anlikFar;
        float anlikTitreme;
        float anlikParazit;
        float anlikBugu;

        float disParazit;
        float disKorku;
        float disSicaklikC = 19f;
        float anlikTitremeSuresi;

        /// <summary>
        /// Cevre verilerini gunceller. Normal suruste korkuSiddeti = 0 (sabit far);
        /// elektrikli yaratiklar (Gremlin, Kikimora, Dullahan, Barghest, Wisp) yaklastiginda
        /// veya kovalama/saldiri anlarinda 0..1 arasi verilir.
        /// </summary>
        public void CevreVerisiGuncelle(float sicaklikC, float elektrikParazit, float korkuSiddeti = 0f)
        {
            disSicaklikC = sicaklikC;
            disParazit = Mathf.Clamp01(elektrikParazit);
            disKorku = Mathf.Clamp01(korkuSiddeti);
        }

        /// <summary>Ani korku veya elektrik carpmasi aninda kisa sureli far titremesi tetikler.</summary>
        public void KorkuTitremesiTetikle(float sureSn = 1.4f)
        {
            anlikTitremeSuresi = Mathf.Max(anlikTitremeSuresi, sureSn);
        }

        void Update()
        {
            if (karanlikMalzemesi == null) return;

            var robot = yonetici != null ? yonetici.Robot : null;
            bool farIstegi = robot != null && robot.FarAcik && !robot.Bozuldu;
            bool guclu = robot != null && robot.GucluFar;
            float dt = Time.unscaledDeltaTime;

            if (anlikTitremeSuresi > 0f)
                anlikTitremeSuresi = Mathf.Max(0f, anlikTitremeSuresi - dt);

            float hedefFar = farIstegi ? 1f : 0f;
            float hedefBugu = Mathf.InverseLerp(10f, 1.5f, disSicaklikC);
            float hedefParazit = disParazit;
            if (robot != null && robot.Bozuldu) hedefParazit = Mathf.Max(hedefParazit, 0.65f);

            // Far titremesi yalnizca elektrik paraziti, dusuk pil (<%18) veya korku/saldiri aninda devreye girer
            float dusukPilTitreme = (robot != null && robot.Batarya < 0.18f)
                ? Mathf.InverseLerp(0.18f, 0.03f, robot.Batarya) * 0.75f
                : 0f;
            float olayTitreme = anlikTitremeSuresi > 0f ? 0.85f : 0f;
            float hedefTitreme = Mathf.Clamp01(Mathf.Max(disParazit * 0.9f, Mathf.Max(disKorku, Mathf.Max(dusukPilTitreme, olayTitreme))));

            float k = 1f - Mathf.Exp(-gecisHizi * dt);
            anlikFar = Mathf.Lerp(anlikFar, hedefFar, k);
            anlikTitreme = Mathf.Lerp(anlikTitreme, hedefTitreme, k);
            anlikBugu = Mathf.Lerp(anlikBugu, hedefBugu, k);
            anlikParazit = Mathf.Lerp(anlikParazit, hedefParazit, k);

            karanlikMalzemesi.SetFloat(IdKaranlik, temelKaranlik);
            karanlikMalzemesi.SetFloat(IdFarAcik, anlikFar);
            karanlikMalzemesi.SetFloat(IdFarMenzil, guclu ? gucluFarMenzil : normalMenzil);
            karanlikMalzemesi.SetFloat(IdFarSiddet, guclu ? gucluFarSiddet : normalSiddet);
            karanlikMalzemesi.SetFloat(IdFarTitreme, anlikTitreme);
            karanlikMalzemesi.SetFloat(IdBugu, anlikBugu);
            karanlikMalzemesi.SetFloat(IdParazit, anlikParazit);
        }
    }
}
