using UnityEngine;

namespace ARaki.Stillhouse
{
    /// <summary>
    /// StillhouseYapayKaranlik.shader parametrelerini oyun durumuna (far, guclu far yukseltmesi,
    /// batarya/bozulma, sicaklik bugusu, elektrik paraziti) yumusak gecislerle baglar.
    /// </summary>
    public sealed class StillhouseFarKontrol : MonoBehaviour
    {
        static readonly int IdKaranlik = Shader.PropertyToID("_Karanlik");
        static readonly int IdFarAcik = Shader.PropertyToID("_FarAcik");
        static readonly int IdFarMenzil = Shader.PropertyToID("_FarMenzil");
        static readonly int IdFarSiddet = Shader.PropertyToID("_FarSiddet");
        static readonly int IdBugu = Shader.PropertyToID("_Bugu");
        static readonly int IdParazit = Shader.PropertyToID("_Parazit");

        [Header("Baglantilar")]
        [SerializeField] StillhouseOyunYonetici yonetici;
        [SerializeField] Material karanlikMalzemesi;

        [Header("Far Ayarlari")]
        [SerializeField, Range(0f, 1f)] float temelKaranlik = 0.92f;
        [SerializeField] float normalMenzil = 2.8f;
        [SerializeField] float gucluFarMenzil = 4.2f;
        [SerializeField] float normalSiddet = 1.65f;
        [SerializeField] float gucluFarSiddet = 2.15f;
        [SerializeField] float gecisHizi = 8.0f;

        float anlikFar;
        float anlikParazit;
        float anlikBugu;
        float disParazit;
        float disSicaklikC = 19f;

        public void CevreVerisiGuncelle(float sicaklikC, float elektrikParazit)
        {
            disSicaklikC = sicaklikC;
            disParazit = Mathf.Clamp01(elektrikParazit);
        }

        void Update()
        {
            if (karanlikMalzemesi == null) return;

            var robot = yonetici != null ? yonetici.Robot : null;
            bool farIstegi = robot != null && robot.FarAcik && !robot.Bozuldu;
            bool guclu = robot != null && robot.GucluFar;
            float dt = Time.unscaledDeltaTime;

            // Batarya %15 altindayken far hafifce titrer
            float hedefFar = farIstegi ? 1f : 0f;
            if (farIstegi && robot.Batarya < 0.15f)
            {
                float titreme = Mathf.PerlinNoise(Time.unscaledTime * 19f, 0.3f);
                if (titreme < 0.25f) hedefFar *= 0.35f;
            }

            // 10 C altinda kenarlarda soguk bugu baslar, 2 C altinda belirginlesir
            float hedefBugu = Mathf.InverseLerp(10f, 1.5f, disSicaklikC);
            float hedefParazit = disParazit;
            if (robot != null && robot.Bozuldu) hedefParazit = Mathf.Max(hedefParazit, 0.65f);

            float k = 1f - Mathf.Exp(-gecisHizi * dt);
            anlikFar = Mathf.Lerp(anlikFar, hedefFar, k);
            anlikBugu = Mathf.Lerp(anlikBugu, hedefBugu, k);
            anlikParazit = Mathf.Lerp(anlikParazit, hedefParazit, k);

            karanlikMalzemesi.SetFloat(IdKaranlik, temelKaranlik);
            karanlikMalzemesi.SetFloat(IdFarAcik, anlikFar);
            karanlikMalzemesi.SetFloat(IdFarMenzil, guclu ? gucluFarMenzil : normalMenzil);
            karanlikMalzemesi.SetFloat(IdFarSiddet, guclu ? gucluFarSiddet : normalSiddet);
            karanlikMalzemesi.SetFloat(IdBugu, anlikBugu);
            karanlikMalzemesi.SetFloat(IdParazit, anlikParazit);
        }
    }
}
