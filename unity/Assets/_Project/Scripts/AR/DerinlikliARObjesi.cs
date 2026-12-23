using UnityEngine;

namespace ARaki.AR
{
    /// <summary>
    /// Yaratık veya yere bırakılan eşya prefab'ına eklenir.
    /// DerinlikGorunurlukSistemi tarafından her karede güncellenerek nesneyi ve altındaki temas gölgesini
    /// piksel kesmeden, yumuşak çözülme (_CozulmeAlfa) ile birlikte gizler/gösterir.
    /// </summary>
    public sealed class DerinlikliARObjesi : MonoBehaviour
    {
        [Tooltip("Yaratıklar eşyaya yaklaşınca son 20 cm'de yumuşakça erir. Bırakılan eşyalarda kapatılabilir.")]
        [SerializeField] bool esyayaGirinceErisin = true;
        [SerializeField] float isinYaricapi = 0.10f;
        [SerializeField] Renderer[] govdeRenderlari;
        [SerializeField] Renderer temasGolgesi;

        static readonly int PropCozulmeAlfa = Shader.PropertyToID("_CozulmeAlfa");
        MaterialPropertyBlock _mpb;

        /// <summary>Canlı robot konum sinyali güveni (0..1): sinyal zayıflayınca yerdeki AR öğeleri kayık durmak yerine silikleşir.</summary>
        public static float SinyalGuveni = 1f;
        public bool EsyayaGirinceErisin { get => esyayaGirinceErisin; set => esyayaGirinceErisin = value; }
        /// <summary>Duvara sabit Kapı ve Sinyal Kuleleri: duvardan erimez ve 2 m ötesinde silikleşip kaybolmaz.</summary>
        public bool DuvarSabiti { get; set; }
        /// <summary>Sahnenin verdiği görünürlük (belirme / eşyanın içine girip erime / sahnede yok): örtmeyle çarpılır.</summary>
        public float SenaryoAlfa { get; set; } = 1f;
        /// <summary>Görünme menzilinin katı. Yere bırakılan aletler yaratıklardan daha uzaktan seçilir.</summary>
        public float MenzilCarpani { get; set; } = 1f;
        /// <summary>Açık zemine konmuş alet: derinlik tahmini tek başına silemez, yalnız haritada uzun süre doğrulanmış bir engelin arkasında gizlenir.</summary>
        public bool ZemindeDogrulandi { get; set; }
        public float IsinYaricapi => isinYaricapi;
        public float MevcutGorunurluk { get; private set; } = 1f;

        void Awake()
        {
            _mpb = new MaterialPropertyBlock();
            if (govdeRenderlari == null || govdeRenderlari.Length == 0)
            {
                govdeRenderlari = GetComponentsInChildren<Renderer>(true);
            }
        }

        void OnEnable()
        {
            DerinlikGorunurlukSistemi.Aktif?.Kaydet(this);
        }

        void OnDisable()
        {
            DerinlikGorunurlukSistemi.Aktif?.Cikar(this);
        }

        /// <summary>0 = tamamen erimiş/görünmez, 1 = tam görünür.</summary>
        public void GorunurlukUygula(float alfa)
        {
            float sinyalCarpan = DuvarSabiti ? 1f : Mathf.InverseLerp(0.15f, 0.55f, SinyalGuveni);
            MevcutGorunurluk = Mathf.Clamp01(alfa) * Mathf.Clamp01(SenaryoAlfa) * sinyalCarpan;
            bool ciz = MevcutGorunurluk > 0.005f;

            if (govdeRenderlari != null)
            {
                for (int i = 0; i < govdeRenderlari.Length; i++)
                {
                    var r = govdeRenderlari[i];
                    if (r == null || r == temasGolgesi) continue;
                    r.enabled = ciz;
                    if (!ciz) continue;
                    r.GetPropertyBlock(_mpb);
                    _mpb.SetFloat(PropCozulmeAlfa, MevcutGorunurluk);
                    r.SetPropertyBlock(_mpb);
                }
            }

            if (temasGolgesi != null)
            {
                temasGolgesi.enabled = ciz;
                if (ciz)
                {
                    temasGolgesi.GetPropertyBlock(_mpb);
                    _mpb.SetFloat(PropCozulmeAlfa, MevcutGorunurluk);
                    temasGolgesi.SetPropertyBlock(_mpb);
                }
            }
        }
    }
}
