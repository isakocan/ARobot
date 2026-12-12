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

        public bool EsyayaGirinceErisin { get => esyayaGirinceErisin; set => esyayaGirinceErisin = value; }
        /// <summary>Duvara sabit Kapı ve Sinyal Kuleleri: duvardan erimez ve 2 m ötesinde silikleşip kaybolmaz.</summary>
        public bool DuvarSabiti { get; set; }
        /// <summary>Sahnenin verdiği görünürlük (belirme / eşyanın içine girip erime / sahnede yok): örtmeyle çarpılır.</summary>
        public float SenaryoAlfa { get; set; } = 1f;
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
            MevcutGorunurluk = Mathf.Clamp01(alfa) * Mathf.Clamp01(SenaryoAlfa);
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
