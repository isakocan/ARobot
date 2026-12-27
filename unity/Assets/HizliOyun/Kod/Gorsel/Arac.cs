using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace HizliOyun
{
    /// <summary>
    /// Garajdaki arabalar: hangi gövde, hangi boya, sürücü nerede oturur. Takili.araba bu listenin sırasıdır, sona eklenir (eski kayıtlar bozulmasın).
    /// Hepsi üstü açık, sürücü koltukta oturur (kullanıcı, 27 Ara: "yaratıklar tam arabanın üstünde oturuyor, havada durmuyor"). Modeller tools/hizli_oyun/araba.
    /// </summary>
    public static class Arac
    {
        const int Motor = 4;
        public const float En = 1.72f;      // her gövdenin eni, araba biriminde
        // gövde: 0 spor, 1 arazi, 2 formula, 3 klasik, 4 motosiklet (doku ile boyanır)
        static readonly (int govde, Color renk, float yansi, string boya)[] Liste =
        {
            (0, new Color(0.92f, 0.07f, 0.05f), 0.62f, ""), (1, new Color(0.13f, 0.66f, 0.17f), 0.50f, ""), (2, new Color(0.42f, 0.16f, 0.92f), 0.60f, ""), (3, new Color(1f, 0.66f, 0.04f), 0.55f, ""), (Motor, Color.white, 0f, ""),
            (3, new Color(1f, 0.34f, 0.62f), 0.55f, ""), (0, new Color(0.62f, 0.86f, 1f), 0.75f, ""), (2, new Color(0.035f, 0.05f, 0.13f), 0.85f, ""), (Motor, Color.white, 0f, "gecemotoru"), (3, new Color(1f, 0.62f, 0.12f), 1f, ""),
        };
        // sürücünün ayakları ve boyu, sağ egzozun ağzı (araba biriminde, y yukarı, z ileri)
        static readonly Vector3[] KoltukYeri = { new Vector3(0f, 0.50f, -0.22f), new Vector3(0f, 0.56f, -0.26f), new Vector3(0f, 0.46f, -0.30f), new Vector3(0f, 0.54f, -0.34f), new Vector3(0f, 0.84f, -0.58f) };
        static readonly float[] SurucuBoyu = { 0.74f, 0.74f, 0.72f, 0.74f, 0.92f };
        static readonly Vector3[] EgzozYeri = { new Vector3(0.163f, 0.325f, -1.66f), new Vector3(0.24f, 0.44f, -1.46f), new Vector3(0.10f, 0.42f, -1.70f), new Vector3(0.42f, 0.21f, -1.72f), new Vector3(0.20f, 0.36f, -1.30f) };

        static int No(int araba) => Mathf.Clamp(araba, 0, Liste.Length - 1);
        public static int Govde(int araba) => Liste[No(araba)].govde;
        public static Color Renk(int araba) => Govde(araba) == Motor ? new Color(0.92f, 0.07f, 0.05f) : Liste[No(araba)].renk;
        public static float Yansi(int araba) => Govde(araba) == Motor ? 0.6f : Liste[No(araba)].yansi;
        public static Vector3 Koltuk(int araba) => KoltukYeri[Govde(araba)];
        public static float SurucuBoy(int araba) => SurucuBoyu[Govde(araba)];
        public static Vector3 Egzoz(int araba) => EgzozYeri[Govde(araba)];

        /// <summary>Arabayı kurar. Gövde "body", tekerler "wheel-front-left" gibi adlanır ve kendi ortasından döner.</summary>
        /// <param name="boyalar">bu arabanın parlak malzemeleri, araba silinince silinir</param>
        public static GameObject Kur(Varliklar v, int araba, Transform ust, List<Material> boyalar)
        {
            var (govde, renk, yansi, boya) = Liste[No(araba)];
            if (govde == Motor)
            {
                var doku = boya == "" ? v.aracDokusu : System.Array.Find(v.aracBoyalari, d => d != null && d.name == "colormap-" + boya);
                return v.Kur(v.araclar[Motor], doku != null ? doku : v.aracDokusu, ust);
            }
            return Kur(v, govde, renk, yansi, ust, boyalar);
        }

        /// <summary>Direksiyon başı görüşünde hep aynı alçak kaput görünür, rengi seçilen arabanındır.</summary>
        public static GameObject KurSpor(Varliklar v, int araba, Transform ust, List<Material> boyalar) => Kur(v, 0, Renk(araba), Yansi(araba), ust, boyalar);

        static GameObject Kur(Varliklar v, int govde, Color renk, float yansi, Transform ust, List<Material> boyalar)
        {
            var ornek = govde < v.govdeler.Length && v.govdeler[govde] != null ? v.govdeler[govde] : v.govdeler[0];
            var kok = new GameObject("Arac").transform; var body = new GameObject("body").transform; body.SetParent(kok, false);
            var m = Object.Instantiate(ornek, body).transform;
            if (govde == 0 || govde == 2) m.localRotation = Quaternion.Euler(0f, 180f, 0f) * m.localRotation;
            var cizim = m.GetComponentsInChildren<Renderer>(); var olcu = cizim[0].bounds; foreach (var r in cizim) olcu.Encapsulate(r.bounds);
            m.localScale *= En / olcu.size.x;
            var mal = new Dictionary<string, Material>();
            foreach (var r in cizim)
            {
                var l = r.sharedMaterials; for (int i = 0; i < l.Length; i++) l[i] = Malzeme(l[i] != null ? l[i].name.ToLowerInvariant() : "koyu", renk, yansi, mal);
                r.sharedMaterials = l; r.shadowCastingMode = ShadowCastingMode.Off;
                if (!r.name.StartsWith("wheel-", System.StringComparison.Ordinal)) continue;
                var p = new GameObject(r.name).transform; p.SetParent(kok, false); p.localPosition = r.bounds.center; r.name = "Teker"; r.transform.SetParent(p, true);
            }
            boyalar.AddRange(mal.Values);
            kok.SetParent(ust, false); return kok.gameObject;
        }

        static readonly string[] Adlar = { "boya", "ikinci", "cam", "jant", "stop", "far", "deri" };
        static Material Malzeme(string ad, Color renk, float yansi, Dictionary<string, Material> l)
        {
            string tur = "koyu"; foreach (var a in Adlar) if (ad.StartsWith(a, System.StringComparison.Ordinal)) tur = a;
            if (l.TryGetValue(tur, out var m)) return m;
            return l[tur] = tur switch
            {
                "boya" => DunyaOrtak.Boya(renk, yansi),
                "ikinci" => DunyaOrtak.Boya(new Color(0.94f, 0.94f, 0.92f), 0.35f),
                "cam" => DunyaOrtak.Boya(new Color(0.05f, 0.06f, 0.08f), 0.95f),
                "jant" => DunyaOrtak.Boya(new Color(0.75f, 0.77f, 0.80f), 0.75f),
                "stop" => DunyaOrtak.Boya(new Color(1f, 0.10f, 0.06f), 0.1f, 1.8f),
                "far" => DunyaOrtak.Boya(new Color(0.90f, 0.97f, 1f), 0.1f, 1.6f),
                "deri" => DunyaOrtak.Boya(new Color(0.42f, 0.17f, 0.07f), 0.15f),
                _ => DunyaOrtak.Boya(new Color(0.12f, 0.12f, 0.13f), 0.22f),
            };
        }

        /// <summary>Islak yolda arabanın baş aşağı görüntüsü. Yalnız parlak parçalar yansır.</summary>
        public static void AynaKur(Transform arac, List<Material> boyalar)
        {
            var es = new Dictionary<Material, Material>(); foreach (var b in boyalar.ToArray()) { var a = DunyaOrtak.Ayna(b); es[b] = a; boyalar.Add(a); }
            foreach (var r in arac.GetComponentsInChildren<MeshRenderer>(true))
            {
                var l = r.sharedMaterials; if (l.Length == 0 || l[0] == null || !es.ContainsKey(l[0])) continue;
                for (int i = 0; i < l.Length; i++) l[i] = es.TryGetValue(l[i], out var a) ? a : l[i];
                var g = Bicim.Nesne("Yansima", r.transform, r.GetComponent<MeshFilter>().sharedMesh, l[0]); g.GetComponent<Renderer>().sharedMaterials = l;
            }
        }

        // ---------------------------------------------------------------- egzoz alevi
        static Mesh _alevAg;
        /// <summary>İki egzozun alevi. Boyu ve rengi <see cref="AlevCiz"/> ile değişir.</summary>
        public static Transform[] AlevKur(Varliklar v, Transform ust, int araba, out Material mat)
        {
            if (_alevAg == null) _alevAg = Bicim.Dondur(new[] { new Vector2(0.80f, 0f), new Vector2(1f, 0.10f), new Vector2(0.86f, 0.32f), new Vector2(0.52f, 0.66f), new Vector2(0.02f, 1f) }, 14);
            mat = new Material(v.dunyaAlev); var l = new Transform[2]; var e = Egzoz(araba);
            for (int i = 0; i < 2; i++)
            {
                l[i] = Bicim.Nesne("Alev", ust, _alevAg, mat).transform;
                l[i].localPosition = new Vector3(i == 0 ? -e.x : e.x, e.y, e.z); l[i].localRotation = Quaternion.Euler(-90f, 0f, 0f);
            }
            return l;
        }

        static readonly Color SariDis = new Color(1f, 0.38f, 0.06f), SariIc = new Color(1f, 0.85f, 0.4f), MaviDis = new Color(0.22f, 0.34f, 1f), MaviIc = new Color(0.70f, 0.95f, 1f);
        /// <param name="guc">0 rölanti, 0,16 gaz, 1 nitro (mavi ve uzun)</param>
        public static void AlevCiz(Transform[] alev, Material mat, float guc)
        {
            float mavi = Mathf.InverseLerp(0.16f, 0.5f, guc), tit = 0.88f + 0.16f * Mathf.Sin(Time.time * 61f) + 0.08f * Mathf.Sin(Time.time * 97f), en = 0.17f * (0.8f + 0.35f * guc);
            mat.SetColor("_Renk", Color.Lerp(SariDis, MaviDis, mavi)); mat.SetColor("_Ic", Color.Lerp(SariIc, MaviIc, mavi)); mat.SetFloat("_Guc", Mathf.Lerp(0.9f, 1.7f, guc));
            foreach (var a in alev) a.localScale = new Vector3(en, Mathf.Lerp(0.35f, 2.5f, guc) * tit, en);
        }

        /// <summary>Rampadaki yükseklik ve takla: araba kendi ortasının çevresinde döner.</summary>
        public static void Ucur(Transform ic, float yuk, float burun, float takla)
        {
            if (yuk <= 0f && takla == 0f) return;
            ic.position += Vector3.up * yuk; var mer = ic.up * 0.035f; ic.rotation *= Quaternion.Euler(burun, 0f, takla); ic.position += mer - ic.up * 0.035f;
        }

        static Texture2D _isikDoku;
        /// <summary>Arabanın altındaki neon ışığın rengi. Kapalıysa saydam.</summary>
        public static Color Neon(string id)
        {
            switch (id)
            {
                case "mavi": return Ayarlar.Renk(0x2FA8FF);
                case "pembe": return Ayarlar.Renk(0xFF4FB0);
                case "yesil": return Ayarlar.Renk(0x45F06A);
                case "mor": return Ayarlar.Renk(0xA45BFF);
                case "altin": return Ayarlar.Renk(0xFFC021);
                case "gokkusagi": return Color.HSVToRGB(Mathf.Repeat(Time.time * 0.22f, 1f), 0.72f, 1f);
                default: return Color.clear;
            }
        }

        /// <summary>Yere vuran yumuşak ışık: ortası dolu, kenarı söner.</summary>
        public static Texture2D IsikDokusu()
        {
            if (_isikDoku != null) return _isikDoku;
            const int b = 96;
            _isikDoku = new Texture2D(b, b, TextureFormat.RGBA32, true) { wrapMode = TextureWrapMode.Clamp };
            for (int y = 0; y < b; y++)
                for (int x = 0; x < b; x++)
                {
                    float r = new Vector2((x - 47.5f) / 47.5f, (y - 47.5f) / 47.5f).magnitude, u = Mathf.Clamp01(1f - r);
                    _isikDoku.SetPixel(x, y, new Color(1f, 1f, 1f, u * u * (3f - 2f * u)));
                }
            _isikDoku.Apply();
            return _isikDoku;
        }
    }
}
