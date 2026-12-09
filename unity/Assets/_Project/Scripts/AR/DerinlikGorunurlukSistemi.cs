using System;
using System.Collections.Generic;
using UnityEngine;

namespace ARaki.AR
{
    /// <summary>
    /// Elimizdeki malzemeye göre (MiDaS-V2 256x256 + düz zemin + SE(2) poz) derinlik tabanlı tüm görsel ve
    /// güvenlik işlerini tek yerde yönetir:
    /// - 4 cm açık zemin haritası ve eşya arkasında bütün hâlde yumuşak erime (0,4 sn, 1,6-2,0 m menzil)
    /// - Bulanık + zamanda yumuşatılmış derinlik dokusu ile titremeyen 3D fener ve yapay karanlık
    /// - Aynı haritadan çarpışma freni ve "buraya eşya bırakılabilir mi" kontrolü
    /// </summary>
    public sealed class DerinlikGorunurlukSistemi : MonoBehaviour
    {
        public static DerinlikGorunurlukSistemi Aktif { get; private set; }

        [Header("Kamera Geometrisi")]
        [SerializeField] Transform kameraTransform;
        [SerializeField] float kameraYukseklikM = 0.18f;
        [SerializeField] float kameraEgimDerece = 0f;
        [SerializeField] float yatayFovDerece = 95f;

        [Header("Yumuşak Erime ve Menzil")]
        [SerializeField, Range(0.2f, 0.9f)] float gizlenmeEsigi = 0.60f;
        [SerializeField, Range(0.1f, 0.6f)] float gorunmeEsigi = 0.30f;
        [SerializeField] int kararTutmaKaresi = 3;
        [SerializeField] float erimeSuresiSn = 0.40f;
        [SerializeField] float esyaGirisBandiM = 0.20f;
        [SerializeField] float menzilSolmaBaslangicM = 1.60f;
        [SerializeField] float menzilYokOlmaM = 2.00f;

        [Header("3D Fener ve Karanlık (Yumuşak MiDaS)")]
        [SerializeField] bool fenerAcik = true;
        [SerializeField, Range(0.05f, 0.6f)] float fenerZamanYumusatma = 0.25f;
        [SerializeField] float sisBaslangicM = 1.45f;
        [SerializeField] float sisBitisM = 2.55f;

        [Header("Çarpışma Freni")]
        [SerializeField] float frenMinMesafeM = 0.28f;
        [SerializeField] float frenMaxMesafeM = 0.58f;
        [SerializeField] float frenYariEnM = 0.16f;
        [SerializeField] int frenOnayKaresi = 2;

        // Yumuşak fener için 64x64 düşük frekanslı derinlik dokusu (hem çok hızlı hem doğal bulanık)
        const int YumusakBoyut = 64;
        readonly float[] _yumusakA = new float[YumusakBoyut * YumusakBoyut];
        readonly float[] _yumusakB = new float[YumusakBoyut * YumusakBoyut];
        readonly float[] _emaDerinlik = new float[YumusakBoyut * YumusakBoyut];
        bool _emaHazir;
        Texture2D _yumusakDoku;

        readonly Dictionary<DerinlikliARObjesi, NesneDurum> _durumlar = new Dictionary<DerinlikliARObjesi, NesneDurum>(16);
        readonly List<DerinlikliARObjesi> _nesneler = new List<DerinlikliARObjesi>(16);

        int _frenSayaci;

        public AcikZeminHaritasi Harita { get; private set; }
        public bool CarpismaFreniAktif { get; private set; }
        public float OnEngelMesafesiM { get; private set; } = 9.9f;
        public bool FenerAcik
        {
            get => fenerAcik;
            set
            {
                fenerAcik = value;
                Shader.SetGlobalFloat(PropFenerAcik, fenerAcik ? 1f : 0f);
            }
        }

        public event Action<bool, float> CarpismaFreniDegisti;

        static readonly int PropYumusakDerinlik = Shader.PropertyToID("_ARakiYumusakDerinlik");
        static readonly int PropFenerAcik = Shader.PropertyToID("_ARakiFenerAcik");
        static readonly int PropSisAralik = Shader.PropertyToID("_ARakiSisAralik");

        sealed class NesneDurum
        {
            public bool Gizli;
            public int Sayac;
            public float Alfa = 1f;
        }

        void Awake()
        {
            Aktif = this;
            Harita = new AcikZeminHaritasi();
            _yumusakDoku = new Texture2D(YumusakBoyut, YumusakBoyut, TextureFormat.RFloat, false, true)
            {
                wrapMode = TextureWrapMode.Clamp,
                filterMode = FilterMode.Bilinear,
                name = "ARakiYumusakDerinlik",
            };
            GlobalShaderAyarlariniGonder();
        }

        void OnDestroy()
        {
            if (Aktif == this) Aktif = null;
            if (_yumusakDoku != null) Destroy(_yumusakDoku);
        }

        public void Kaydet(DerinlikliARObjesi nesne)
        {
            if (nesne == null || _durumlar.ContainsKey(nesne)) return;
            _durumlar[nesne] = new NesneDurum();
            _nesneler.Add(nesne);
        }

        public void Cikar(DerinlikliARObjesi nesne)
        {
            if (nesne == null) return;
            if (_durumlar.Remove(nesne)) _nesneler.Remove(nesne);
        }

        public void HaritayiSifirla()
        {
            Harita.Sifirla();
            _emaHazir = false;
            _frenSayaci = 0;
            CarpismaFreniAktif = false;
            OnEngelMesafesiM = 9.9f;
        }

        /// <summary>
        /// Telefonda MiDaS-V2 yeni bir derinlik karesi (metre, üstten alta satır sırası) ürettiğinde çağrılır.
        /// Hareket etmiyorken MiDaS 0 fps çalışabilir, bu fonksiyon yalnız yeni derinlik geldiğinde çağrılır.
        /// </summary>
        public void DerinlikKaresiIsle(float[] derinlikMetre, int genislik, int yukseklik)
        {
            if (derinlikMetre == null || derinlikMetre.Length < genislik * yukseklik) return;

            Transform kam = kameraTransform != null ? kameraTransform : transform;
            Vector3 kamKonum = kam.position;
            Quaternion kamDonus = kam.rotation;

            Harita.KameraHazirla(genislik, yukseklik, kameraYukseklikM, kameraEgimDerece, yatayFovDerece);
            Harita.KareIsle(derinlikMetre, genislik, yukseklik, kamKonum, kamDonus);

            YumusakDerinlikDokusuGuncelle(derinlikMetre, genislik, yukseklik);
            FrenDurumunuGuncelle(kamKonum, kam.forward);
        }

        /// <summary>
        /// Yere alet bırakmadan önce hedefin açık zemin olduğunu sorar.
        /// </summary>
        public bool EsyaBirakilabilirMi(Vector3 hedefKonum)
        {
            return Harita != null && Harita.EsyaBirakilabilirMi(hedefKonum);
        }

        void Update()
        {
            GlobalShaderAyarlariniGonder();
            if (_nesneler.Count == 0) return;

            Transform kam = kameraTransform != null ? kameraTransform : transform;
            Vector3 kamKonum = kam.position;
            float dt = Time.unscaledDeltaTime;
            float maxAdim = erimeSuresiSn > 1e-3f ? dt / erimeSuresiSn : 1f;

            for (int i = 0; i < _nesneler.Count; i++)
            {
                var nesne = _nesneler[i];
                if (nesne == null) continue;
                var st = _durumlar[nesne];

                Vector3 pos = nesne.transform.position;
                float engelOran = Harita.EngelOrani(pos, kamKonum, nesne.IsinYaricapi);

                bool istek = !st.Gizli ? (engelOran > gizlenmeEsigi) : !(engelOran < gorunmeEsigi);
                if (istek != st.Gizli)
                {
                    st.Sayac++;
                    if (st.Sayac >= kararTutmaKaresi)
                    {
                        st.Gizli = istek;
                        st.Sayac = 0;
                    }
                }
                else
                {
                    st.Sayac = 0;
                }

                float hedefAlfa = st.Gizli ? 0f : 1f;
                st.Alfa += Mathf.Clamp(hedefAlfa - st.Alfa, -maxAdim, maxAdim);

                // Yaratık haritadaki dolu eşyaya yaklaşınca son 20 cm'de yumuşakça erir
                float girisAlfa = 1f;
                if (nesne.EsyayaGirinceErisin && esyaGirisBandiM > 1e-3f)
                {
                    float dEngel = Harita.EnYakinEngelMesafesi(pos.x, pos.z, esyaGirisBandiM * 2f);
                    girisAlfa = Mathf.Clamp01(dEngel / esyaGirisBandiM);
                }

                // 1,6 m'den uzaklaşan nesne karanlıkta solar, 2,0 m'de yok olur
                float uzak = Mathf.Sqrt((pos.x - kamKonum.x) * (pos.x - kamKonum.x)
                                      + (pos.z - kamKonum.z) * (pos.z - kamKonum.z));
                float menzilAlfa = Mathf.Clamp01((menzilYokOlmaM - uzak) / Mathf.Max(menzilYokOlmaM - menzilSolmaBaslangicM, 0.05f));

                float sonAlfa = Mathf.Min(st.Alfa, Mathf.Min(girisAlfa, menzilAlfa));
                nesne.GorunurlukUygula(sonAlfa);
            }
        }

        void FrenDurumunuGuncelle(Vector3 kamKonum, Vector3 ileriYon)
        {
            bool hamFren = Harita.OnFrenKontrol(kamKonum, ileriYon, out float enYakin, frenMinMesafeM, frenMaxMesafeM, frenYariEnM);
            OnEngelMesafesiM = enYakin;

            _frenSayaci = hamFren
                ? Mathf.Min(_frenSayaci + 1, frenOnayKaresi + 2)
                : Mathf.Max(_frenSayaci - 1, 0);

            bool yeniAktif = _frenSayaci >= frenOnayKaresi;
            if (yeniAktif != CarpismaFreniAktif)
            {
                CarpismaFreniAktif = yeniAktif;
                CarpismaFreniDegisti?.Invoke(CarpismaFreniAktif, OnEngelMesafesiM);
            }
        }

        void YumusakDerinlikDokusuGuncelle(float[] z, int w, int h)
        {
            // 1) 64x64'e indir (alt satır Unity UV'de y=0 olsun diye dikey çevirerek)
            for (int y = 0; y < YumusakBoyut; y++)
            {
                int srcY = Mathf.Clamp(h - 1 - Mathf.FloorToInt((y + 0.5f) * h / YumusakBoyut), 0, h - 1);
                int dstRow = y * YumusakBoyut;
                int srcRow = srcY * w;
                for (int x = 0; x < YumusakBoyut; x++)
                {
                    int srcX = Mathf.Clamp(Mathf.FloorToInt((x + 0.5f) * w / YumusakBoyut), 0, w - 1);
                    float d = z[srcRow + srcX];
                    if (float.IsNaN(d) || float.IsInfinity(d) || d <= 0.05f) d = 3.5f;
                    _yumusakA[dstRow + x] = Mathf.Clamp(d, 0.25f, 3.80f);
                }
            }

            // 2) İki geçişli hızlı 5-tap kutu bulanıklaştırma (kenar titremesini tamamen söndürür)
            for (int y = 0; y < YumusakBoyut; y++)
            {
                int row = y * YumusakBoyut;
                for (int x = 0; x < YumusakBoyut; x++)
                {
                    float s = 0f;
                    for (int dx = -2; dx <= 2; dx++)
                    {
                        s += _yumusakA[row + Mathf.Clamp(x + dx, 0, YumusakBoyut - 1)];
                    }
                    _yumusakB[row + x] = s * 0.2f;
                }
            }
            for (int y = 0; y < YumusakBoyut; y++)
            {
                for (int x = 0; x < YumusakBoyut; x++)
                {
                    float s = 0f;
                    for (int dy = -2; dy <= 2; dy++)
                    {
                        s += _yumusakB[Mathf.Clamp(y + dy, 0, YumusakBoyut - 1) * YumusakBoyut + x];
                    }
                    float bulanik = s * 0.2f;
                    int idx = y * YumusakBoyut + x;
                    _emaDerinlik[idx] = _emaHazir
                        ? Mathf.Lerp(_emaDerinlik[idx], bulanik, fenerZamanYumusatma)
                        : bulanik;
                }
            }
            _emaHazir = true;

            _yumusakDoku.SetPixelData(_emaDerinlik, 0);
            _yumusakDoku.Apply(false, false);
            Shader.SetGlobalTexture(PropYumusakDerinlik, _yumusakDoku);
        }

        void GlobalShaderAyarlariniGonder()
        {
            Shader.SetGlobalFloat(PropFenerAcik, fenerAcik ? 1f : 0f);
            Shader.SetGlobalVector(PropSisAralik, new Vector4(sisBaslangicM, sisBitisM, 0f, 0f));
        }
    }
}
