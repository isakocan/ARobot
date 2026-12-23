using UnityEngine;

namespace ARaki.AR
{
    /// <summary>
    /// AR nesnelerini o anki kamera görüntüsüne uydurur (dinamik, her ortamda kendini ayarlar).
    /// Her yeni kamera karesinde görüntüden seyrek örnekle (~3.700 piksel, telefonda &lt;0,3 ms) şunlar ölçülür:
    ///   - ortalama parlaklık  -> pozlama (karanlık odada nesne de kararır)
    ///   - ortalama renk       -> beyaz dengesi (sarı ışıkta nesne de sarıya kayar)
    ///   - ortalama doygunluk  -> renk canlılığı (soluk görüntüde nesne de soluklaşır)
    ///   - düz bölgelerdeki piksel farkı -> kumlanma gücü (sensör gürültüsü)
    ///   - kenar keskinliği    -> doku bulanıklığı (bulanık karede nesnenin dokusu da yumuşar)
    /// Değerler zamanda yumuşatılır (titremesin), gölgelendiricilere global olarak gönderilir (ARakiOrtam.hlsl).
    /// </summary>
    public sealed class KameraUyumu : MonoBehaviour
    {
        [SerializeField] float yumusatma = 0.12f;
        [Tooltip("Ölçülen değerin ne kadarı uygulansın (1 = tam uydur)")]
        [SerializeField, Range(0f, 1f)] float guc = 1f;

        static readonly int PropUyum = Shader.PropertyToID("_ARakiKamUyum");
        static readonly int PropTon = Shader.PropertyToID("_ARakiKamTon");
        static readonly int PropKare = Shader.PropertyToID("_ARakiKareNo");

        Vector4 _uyum = new Vector4(1f, 1f, 0.02f, 0f);
        Vector3 _ton = Vector3.one;
        bool _ilk = true;
        readonly float[] _farklar = new float[4096];

        public Vector4 Uyum => _uyum;
        public Vector3 Ton => _ton;

        void OnEnable()
        {
            Shader.SetGlobalVector(PropUyum, _uyum);
            Shader.SetGlobalVector(PropTon, new Vector4(1f, 1f, 1f, 1f));
        }

        void Update()
        {
            Shader.SetGlobalFloat(PropKare, Time.frameCount);
        }

        /// <summary>Yeni kamera karesi (okunabilir RGB24/RGBA32 doku). KayitOynatici her karede çağırır.</summary>
        public void KareIsle(Texture2D doku)
        {
            if (doku == null || !doku.isReadable) return;
            int w = doku.width, h = doku.height;
            int kanal = doku.format == TextureFormat.RGB24 ? 3 : doku.format == TextureFormat.RGBA32 ? 4 : 0;
            if (kanal == 0) return;
            var veri = doku.GetRawTextureData<byte>();
            const int adim = 8;
            double sr = 0, sg = 0, sb = 0, sDoy = 0, sKenar = 0;
            int n = 0, nf = 0;
            for (int y = adim; y < h - adim; y += adim)
            {
                int satir = y * w;
                for (int x = adim; x < w - adim; x += adim)
                {
                    int i = (satir + x) * kanal;
                    float r = veri[i] / 255f, g = veri[i + 1] / 255f, b = veri[i + 2] / 255f;
                    sr += r; sg += g; sb += b;
                    float mx = Mathf.Max(r, Mathf.Max(g, b)), mn = Mathf.Min(r, Mathf.Min(g, b));
                    sDoy += mx - mn;
                    float l = 0.299f * r + 0.587f * g + 0.114f * b;
                    // komşu piksellerle fark: düz bölgede gürültü, kenarda keskinlik
                    float sol = Parlaklik(veri, i - kanal), sag = Parlaklik(veri, i + kanal);
                    float ust = Parlaklik(veri, i - w * kanal), alt = Parlaklik(veri, i + w * kanal);
                    float lap = Mathf.Abs(4f * l - sol - sag - ust - alt) * 0.25f;
                    if (nf < _farklar.Length) _farklar[nf++] = lap;
                    sKenar += Mathf.Abs(sag - sol) + Mathf.Abs(alt - ust);
                    n++;
                }
            }
            if (n == 0) return;
            float mr = (float)(sr / n), mg = (float)(sg / n), mb = (float)(sb / n);
            float ml = 0.299f * mr + 0.587f * mg + 0.114f * mb;
            float doy = (float)(sDoy / n);
            System.Array.Sort(_farklar, 0, nf);
            float gurultu = _farklar[nf / 4];           // en düz %25'lik dilim: sensör gürültüsü
            float keskin = (float)(sKenar / n);         // ortalama kenar gücü

            // Ölçüm -> uyum değerleri (referans: nesne dokuları ~0,42 parlaklık, ~0,20 doygunluk ile boyanmış)
            float pozlama = Mathf.Clamp(ml / 0.42f, 0.40f, 1.35f);
            float doygunluk = Mathf.Clamp(doy / 0.20f, 0.35f, 1.15f);
            float kum = Mathf.Clamp(gurultu * 1.6f, 0.005f, 0.07f);
            float bulanik = Mathf.Clamp((0.06f - keskin) / 0.04f, 0f, 1f) * 1.6f;
            var ton = new Vector3(mr, mg, mb) / Mathf.Max(ml, 1e-3f);
            ton = new Vector3(Mathf.Clamp(ton.x, 0.80f, 1.25f), Mathf.Clamp(ton.y, 0.85f, 1.15f), Mathf.Clamp(ton.z, 0.75f, 1.25f));

            var hedef = new Vector4(Mathf.Lerp(1f, pozlama, guc), Mathf.Lerp(1f, doygunluk, guc), kum * guc, bulanik * guc);
            var hedefTon = Vector3.Lerp(Vector3.one, ton, guc);
            float k = _ilk ? 1f : yumusatma;
            _uyum = Vector4.Lerp(_uyum, hedef, k);
            _ton = Vector3.Lerp(_ton, hedefTon, k);
            _ilk = false;
            Shader.SetGlobalVector(PropUyum, _uyum);
            Shader.SetGlobalVector(PropTon, new Vector4(_ton.x, _ton.y, _ton.z, 1f));
        }

        static float Parlaklik(Unity.Collections.NativeArray<byte> v, int i) =>
            (0.299f * v[i] + 0.587f * v[i + 1] + 0.114f * v[i + 2]) / 255f;

        public void Sifirla() => _ilk = true;
    }
}
