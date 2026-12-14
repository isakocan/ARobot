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
        [SerializeField] float kameraYukseklikM = 0.1815f;
        [SerializeField] float kameraEgimDerece = 4f;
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
        [SerializeField, Range(0.05f, 0.6f)] float fenerZamanYumusatma = 0.12f;
        [SerializeField] float sisBaslangicM = 1.60f;
        [SerializeField] float sisBitisM = 2.85f;

        [Header("Çarpışma Freni")]
        [SerializeField] float frenMinMesafeM = 0.28f;
        [SerializeField] float frenMaxMesafeM = 0.58f;
        [SerializeField] float frenYariEnM = 0.16f;
        [SerializeField] int frenOnayKaresi = 2;

        // Yumuşak fener için 24x24 çok düşük frekanslı derinlik dokusu (MiDaS gürültü/lekelerini %100 söndürür)
        const int YumusakBoyut = 24;
        readonly float[] _yumusakA = new float[YumusakBoyut * YumusakBoyut];
        readonly float[] _yumusakB = new float[YumusakBoyut * YumusakBoyut];
        readonly float[] _emaDerinlik = new float[YumusakBoyut * YumusakBoyut];
        bool _emaHazir;
        Texture2D _yumusakDoku;

        readonly Dictionary<DerinlikliARObjesi, NesneDurum> _durumlar = new Dictionary<DerinlikliARObjesi, NesneDurum>(16);
        readonly List<DerinlikliARObjesi> _nesneler = new List<DerinlikliARObjesi>(16);

        int _frenSayaci;
        bool _anlikOnEngel;
        float _anlikOnMesafe = 9.9f;
        bool _derinlikGeldi;
        float _enBoy = 128f / 76f;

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

        int _islenenKare;

        public void HaritayiSifirla()
        {
            Harita.Sifirla();
            _emaHazir = false;
            _islenenKare = 0;
            _frenSayaci = 0;
            _anlikOnEngel = false;
            _anlikOnMesafe = 9.9f;
            _derinlikGeldi = false;
            CarpismaFreniAktif = false;
            OnEngelMesafesiM = 9.9f;
        }

        /// <summary>
        /// Telefonda MiDaS-V2 yeni bir derinlik karesi (metre, üstten alta satır sırası) ürettiğinde çağrılır.
        /// </summary>
        /// <param name="cekimPozu">Derinliğin hesaplandığı karenin kamera pozu. Model birkaç kare sonra bittiği için
        /// o anki poz kullanılırsa dönüşte engeller haritada yanlış yere yazılır.</param>
        /// <param name="enBoy">Derinlik karesinin gerçek en-boy oranı (kare 128x76'ya sıkıştırılmıştır).</param>
        public void DerinlikKaresiIsle(float[] derinlikMetre, int genislik, int yukseklik, Pose? cekimPozu = null, float enBoy = 0f)
        {
            if (derinlikMetre == null || derinlikMetre.Length < genislik * yukseklik) return;
            _derinlikGeldi = true;

            Transform kam = kameraTransform != null ? kameraTransform : transform;
            Vector3 kamKonum = cekimPozu.HasValue ? cekimPozu.Value.position : kam.position;
            Quaternion kamDonus = cekimPozu.HasValue ? cekimPozu.Value.rotation : kam.rotation;
            Vector3 kamIleri = kamDonus * Vector3.forward;
            _enBoy = enBoy > 0.1f ? enBoy : (float)genislik / yukseklik;
            // Gerçek kamera yüksekliği ve aşağı eğim açısını (varsayılan 4°) doğrudan kameradan oku
            float gercekH = kamKonum.y > 0.05f ? kamKonum.y : kameraYukseklikM;
            float gercekEgim = -Mathf.Asin(Mathf.Clamp(kamIleri.y, -0.9f, 0.9f)) * Mathf.Rad2Deg;
            kameraYukseklikM = gercekH;
            kameraEgimDerece = gercekEgim;

            Harita.KameraHazirla(genislik, yukseklik, gercekH, gercekEgim, yatayFovDerece, _enBoy);
            Harita.KareIsle(derinlikMetre, genislik, yukseklik, kamKonum, kamDonus);

            _islenenKare++;
            YumusakDerinlikDokusuGuncelle(derinlikMetre, genislik, yukseklik);
            AnlikOnEngelHesapla(derinlikMetre, genislik, yukseklik);
            FrenDurumunuGuncelle(kamKonum, kamIleri);
        }

        /// <summary>
        /// Sadece anlık karenin ön-orta zemin bandına bakar: donmuş harita hücresi yüzünden ileri sürüş asla kilitlenmez.
        /// Robot gerçekten bir engelden dönünce 1-2 kare içinde hemen açılır.
        /// </summary>
        void AnlikOnEngelHesapla(float[] z, int w, int h)
        {
            float f = h * 0.5f * _enBoy / Mathf.Tan(yatayFovDerece * 0.5f * Mathf.Deg2Rad);
            float cy = h * 0.5f;
            float e = kameraEgimDerece * Mathf.Deg2Rad;
            float cosE = Mathf.Cos(e), sinE = Mathf.Sin(e);

            int u0 = Mathf.RoundToInt(w * 0.35f);
            int u1 = Mathf.RoundToInt(w * 0.65f);
            // Alt zemin/halı bandı (0.68..0.86) yerine gerçekten önümüze yükselen duvar/mobilya bandına (0.36..0.64) bak!
            int v0 = Mathf.RoundToInt(h * 0.36f);
            int v1 = Mathf.RoundToInt(h * 0.64f);
            int toplam = 0, engel = 0;
            float enYakin = 9.9f;

            for (int v = v0; v < v1; v += 2)
            {
                float ny = (cy - (v + 0.5f)) / f;
                float dy = cosE * ny - sinE;
                float zf = dy < -0.05f ? kameraYukseklikM / -dy : 3.5f;
                int row = v * w;
                for (int u = u0; u < u1; u += 2)
                {
                    float d = z[row + u];
                    if (float.IsNaN(d) || float.IsInfinity(d) || d <= 0.08f) continue;
                    toplam++;
                    // Gerçek engel: beklenen düz zeminden belirgin biçimde daha yakın (halı/far parlamasına dayanıklı)
                    if (d >= Mathf.Max(0.24f, frenMinMesafeM) && d <= frenMaxMesafeM && d < zf * 0.50f)
                    {
                        engel++;
                        if (d < enYakin) enYakin = d;
                    }
                }
            }
            // İlk 4 ısınma karesinde ölçek oturana kadar sahte engel uyarısı üretme
            _anlikOnEngel = _islenenKare >= 4 && toplam > 10 && ((float)engel / toplam) >= 0.44f;
            _anlikOnMesafe = enYakin;
        }

        /// <summary>
        /// Yere alet bırakmadan önce önünün açık zemin olduğunu doğrular (derinlik henüz gelmediyse ya da anlık ön temizse izin verir).
        /// </summary>
        /// <summary>
        /// Robotun önünde eşyanın konabileceği en uygun açık zemini bulur. Tek noktaya bakmak 14 Ara turunda çok sık
        /// reddediyordu: haritadaki tek yanlış hücre yetiyordu. Önce tam öne, olmazsa yakınına bakılır.
        /// </summary>
        public bool AcikYerBul(Vector3 robot, Vector3 ileri, out Vector3 yer)
        {
            ileri.y = 0f;
            ileri.Normalize();
            var yan = new Vector3(ileri.z, 0f, -ileri.x);
            yer = robot + ileri * 0.72f;
            yer.y = 0f;
            if (!_derinlikGeldi || Harita == null) return true;
            float enIyi = 0.5f;
            bool bulundu = false;
            foreach (float u in KoymaUzak)
                foreach (float s in KoymaYan)
                {
                    var aday = robot + ileri * u + yan * s;
                    float puan = Harita.AcikOran(aday.x, aday.z, 0.09f) - Mathf.Abs(u - 0.72f) * 0.5f - Mathf.Abs(s) * 0.6f;
                    if (puan <= enIyi) continue;
                    enIyi = puan;
                    yer = new Vector3(aday.x, 0f, aday.z);
                    bulundu = true;
                }
            return bulundu;
        }

        static readonly float[] KoymaUzak = { 0.72f, 0.62f, 0.82f, 0.52f, 0.95f };
        static readonly float[] KoymaYan = { 0f, 0.10f, -0.10f, 0.20f, -0.20f };

        public bool EsyaBirakilabilirMi(Vector3 hedefKonum)
        {
            if (!_derinlikGeldi) return true;
            if (_anlikOnEngel && _anlikOnMesafe < 0.56f) return false;
            if (Harita == null) return true;
            int durum = Harita.HucreDurumu(hedefKonum.x, hedefKonum.z);
            return durum != -1;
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

                float girisAlfa = 1f;
                float menzilAlfa = 1f;
                float uzak = Mathf.Sqrt((pos.x - kamKonum.x) * (pos.x - kamKonum.x)
                                      + (pos.z - kamKonum.z) * (pos.z - kamKonum.z));
                if (!nesne.DuvarSabiti)
                {
                    // Yaratık haritadaki dolu eşyaya yaklaşınca son 20 cm'de yumuşakça erir
                    if (nesne.EsyayaGirinceErisin && esyaGirisBandiM > 1e-3f)
                    {
                        float dEngel = Harita.EnYakinEngelMesafesi(pos.x, pos.z, esyaGirisBandiM * 2f);
                        girisAlfa = Mathf.Clamp01(dEngel / esyaGirisBandiM);
                    }
                    // 1,6 m'den uzaklaşan yaratık/alet karanlıkta solar, 2,0 m'de yok olur
                    float mc = nesne.MenzilCarpani;
                    menzilAlfa = Mathf.Clamp01((menzilYokOlmaM * mc - uzak) / Mathf.Max((menzilYokOlmaM - menzilSolmaBaslangicM) * mc, 0.05f));
                }
                else
                {
                    // Kule ve Kapı 3,2 m içinde tam görünür, 4,4 m'de karanlığa karışır
                    menzilAlfa = Mathf.Clamp01((4.4f - uzak) / 1.2f);
                }

                float sonAlfa = nesne.DuvarSabiti ? menzilAlfa : Mathf.Min(st.Alfa, Mathf.Min(girisAlfa, menzilAlfa));
                nesne.GorunurlukUygula(sonAlfa);
            }
        }

        void FrenDurumunuGuncelle(Vector3 kamKonum, Vector3 ileriYon)
        {
            // Anlık görüntüden gelen ön engel kontrolü (eski/donmuş harita hücresi yüzünden takılı kalmaz)
            bool hamFren = _anlikOnEngel;
            OnEngelMesafesiM = _anlikOnMesafe;

            int onay = Mathf.Max(frenOnayKaresi, 4);
            _frenSayaci = hamFren
                ? Mathf.Min(_frenSayaci + 1, onay + 1)
                : 0;

            bool yeniAktif = _frenSayaci >= onay;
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

            // 2) İki geçişli geniş 7-tap kutu bulanıklaştırma (24x24 üzerinde tüm MiDaS beneklerini tamamen düzler)
            for (int gecis = 0; gecis < 2; gecis++)
            {
                for (int y = 0; y < YumusakBoyut; y++)
                {
                    int row = y * YumusakBoyut;
                    for (int x = 0; x < YumusakBoyut; x++)
                    {
                        float s = 0f;
                        for (int dx = -3; dx <= 3; dx++)
                            s += _yumusakA[row + Mathf.Clamp(x + dx, 0, YumusakBoyut - 1)];
                        _yumusakB[row + x] = s / 7f;
                    }
                }
                for (int y = 0; y < YumusakBoyut; y++)
                {
                    for (int x = 0; x < YumusakBoyut; x++)
                    {
                        float s = 0f;
                        for (int dy = -3; dy <= 3; dy++)
                            s += _yumusakB[Mathf.Clamp(y + dy, 0, YumusakBoyut - 1) * YumusakBoyut + x];
                        _yumusakA[y * YumusakBoyut + x] = s / 7f;
                    }
                }
            }
            for (int idx = 0; idx < YumusakBoyut * YumusakBoyut; idx++)
            {
                float bulanik = _yumusakA[idx];
                _emaDerinlik[idx] = _emaHazir
                    ? Mathf.Lerp(_emaDerinlik[idx], bulanik, fenerZamanYumusatma)
                    : bulanik;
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
