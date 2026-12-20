using System.Collections.Generic;
using UnityEngine;

namespace HizliOyun
{
    public enum SahneModu { Yaris, Kesif, Yakala }

    /// <summary>
    /// Gerçek ArUco işaret levhalarının üstünü tamamen örten heykelsi, canlı 3B AR mimarisi.
    /// Robot işareti ham videodan okuduğu için bu katman konumu hiç bozmaz.
    /// - Yaris: çift ID'lerde stadyum spotlu seyirci tribünü, tek ID'lerde çift halkalı aero-pilon
    /// - Kesif: holografik radar kalkanlı ışık sütunlu keşif feneri
    /// - Yakala: dönen girdap portallı kristal yaratık yuvası
    /// </summary>
    public sealed class IsaretSahnesi : MonoBehaviour
    {
        static readonly string[] Seyirciler = { "Panda", "Cactus", "Penguin", "Mushroom", "Crab", "Alien", "Pig", "Chicken" };

        sealed class Yapi
        {
            public int Id;
            public SahneModu Mod;
            public Transform Kok, Doner, Halka, Halka2, Girdap, Sutun;
            public YaratikModeli[] Seyirci;
            public Material VurguMat, SutunMat;
            public float Yas, Cosku;
            public Vector2 Yer;
            public float NormalAci;
            public bool CoskuVerdin;
        }

        Varliklar _v;
        readonly Dictionary<int, Yapi> _yapilar = new Dictionary<int, Yapi>();
        SahneModu _mod = SahneModu.Yaris;
        static Texture2D _damaDoku, _girdapDoku, _panoYaris, _panoKesif, _panoYakala, _sutunDoku;
        static Mesh _kristalMesh, _kaideMesh, _isikSutunMesh, _halkaBuyuk, _halkaKucuk, _girdapDisk;

        public static IsaretSahnesi Kur(Varliklar v)
        {
            var s = new GameObject("IsaretSahnesi").AddComponent<IsaretSahnesi>();
            s._v = v;
            AgVeDokuHazirla();
            return s;
        }

        static void AgVeDokuHazirla()
        {
            if (_kristalMesh == null)
            {
                _kristalMesh = Bicim.Dondur(new[]
                {
                    new Vector2(0.001f, -0.058f),
                    new Vector2(0.036f, -0.008f),
                    new Vector2(0.036f, 0.008f),
                    new Vector2(0.001f, 0.058f),
                }, 6);
            }
            if (_kaideMesh == null)
            {
                _kaideMesh = Bicim.Dondur(new[]
                {
                    new Vector2(0.215f, 0f),
                    new Vector2(0.215f, 0.018f),
                    new Vector2(0.195f, 0.042f),
                    new Vector2(0.0f, 0.042f),
                }, 12);
            }
            if (_isikSutunMesh == null)
            {
                _isikSutunMesh = Bicim.Dondur(new[]
                {
                    new Vector2(0.095f, 0.04f),
                    new Vector2(0.165f, 0.85f),
                }, 16);
            }
            if (_halkaBuyuk == null)
                _halkaBuyuk = Bicim.Dondur(new[] { new Vector2(0.118f, -0.014f), new Vector2(0.146f, -0.014f), new Vector2(0.146f, 0.014f), new Vector2(0.118f, 0.014f) }, 24);
            if (_halkaKucuk == null)
                _halkaKucuk = Bicim.Dondur(new[] { new Vector2(0.070f, -0.010f), new Vector2(0.088f, -0.010f), new Vector2(0.088f, 0.010f), new Vector2(0.070f, 0.010f) }, 20);
            if (_girdapDisk == null)
            {
                _girdapDisk = new Mesh
                {
                    vertices = new[] { new Vector3(-0.12f, -0.12f), new Vector3(0.12f, -0.12f), new Vector3(-0.12f, 0.12f), new Vector3(0.12f, 0.12f) },
                    uv = new[] { Vector2.zero, Vector2.right, Vector2.up, Vector2.one },
                    triangles = new[] { 0, 2, 1, 1, 2, 3 },
                    colors = new[] { Color.white, Color.white, Color.white, Color.white },
                };
            }
            if (_damaDoku == null) _damaDoku = Dama();
            if (_girdapDoku == null) _girdapDoku = GirdapDokusu();
            if (_sutunDoku == null) _sutunDoku = SutunDokusu();
            if (_panoYaris == null) _panoYaris = PanoDokusu(0);
            if (_panoKesif == null) _panoKesif = PanoDokusu(1);
            if (_panoYakala == null) _panoYakala = PanoDokusu(2);
        }

        public void ModAyarla(SahneModu yeni)
        {
            if (_mod == yeni) return;
            _mod = yeni;
            Temizle();
        }

        public void Temizle()
        {
            foreach (var kv in _yapilar) if (kv.Value.Kok != null) Destroy(kv.Value.Kok.gameObject);
            _yapilar.Clear();
        }

        /// <summary>Safari modunda bilinen portal yerlerinden birini döndürür (yoksa false).</summary>
        public bool RastgelePortal(out Vector2 yer, out float aci)
        {
            yer = Vector2.zero; aci = 0f;
            if (_yapilar.Count == 0) return false;
            int sec = Random.Range(0, _yapilar.Count), i = 0;
            foreach (var kv in _yapilar)
            {
                if (i++ == sec)
                {
                    yer = kv.Value.Yer + new Vector2(Mathf.Sin(kv.Value.NormalAci), Mathf.Cos(kv.Value.NormalAci)) * 0.34f;
                    aci = kv.Value.NormalAci;
                    kv.Value.Cosku = 1f;
                    return true;
                }
            }
            return false;
        }

        public void Guncelle(List<IsaretYeri> isaretler, Vector3 kameraYer, bool birinci, Efekt efekt, float dt)
        {
            if (isaretler == null) return;
            for (int i = 0; i < isaretler.Count; i++)
            {
                var isr = isaretler[i];
                if (!_yapilar.TryGetValue(isr.id, out var y) || y.Mod != _mod)
                {
                    if (y != null && y.Kok != null) Destroy(y.Kok.gameObject);
                    y = Olustur(isr);
                    _yapilar[isr.id] = y;
                }
                y.Yer = new Vector2(isr.x, isr.z);
                y.NormalAci = isr.aci;
                var hedefPos = new Vector3(isr.x, 0f, isr.z);
                var hedefRot = Quaternion.Euler(0f, isr.aci * Mathf.Rad2Deg, 0f);
                float k = 1f - Mathf.Exp(-dt * 6f);
                if (y.Yas < 0.01f) y.Kok.SetPositionAndRotation(hedefPos, hedefRot);
                else y.Kok.SetPositionAndRotation(Vector3.Lerp(y.Kok.position, hedefPos, k), Quaternion.Slerp(y.Kok.rotation, hedefRot, k));

                // Yaylanarak yerden yükselme
                y.Yas += dt;
                float u = Mathf.Clamp01(y.Yas / 0.55f);
                float olcek = u >= 1f ? 1f : 1f - Mathf.Pow(2f, -8f * u) * Mathf.Cos(u * Mathf.PI * 2.5f);
                y.Kok.localScale = Vector3.one * Mathf.Max(0.001f, olcek);

                // Yakından geçince tepki (coşku, ışık, yıldız)
                float mesafe = Vector2.Distance(new Vector2(kameraYer.x, kameraYer.z), y.Yer);
                bool yakin = mesafe < 1.25f;
                if (yakin && !y.CoskuVerdin)
                {
                    y.CoskuVerdin = true;
                    y.Cosku = 1f;
                    if (_mod == SahneModu.Yaris && efekt != null)
                        efekt.Parca.Sac(Parcaciklar.YildizBicim, 6, hedefPos + Vector3.up * 0.30f, Vector3.up * 0.48f, 0.38f, Ayarlar.Altin, 0.026f, 0.55f, 1.2f);
                }
                else if (mesafe > 1.7f) y.CoskuVerdin = false;
                y.Cosku = Mathf.MoveTowards(y.Cosku, 0f, dt * 0.9f);

                if (y.Doner != null)
                {
                    y.Doner.Rotate(Vector3.up, (65f + y.Cosku * 180f) * dt, Space.World);
                    float yBaz = _mod == SahneModu.Kesif ? 0.45f : _mod == SahneModu.Yakala ? 0.44f : 0.46f;
                    y.Doner.localPosition = new Vector3(0f, yBaz + Mathf.Sin(Time.time * 3.2f + y.Id) * 0.018f, 0.045f);
                }
                if (y.Halka != null)
                {
                    float hiz = _mod == SahneModu.Yakala ? 75f : 95f;
                    y.Halka.localRotation = Quaternion.Euler(0f, 0f, Time.time * hiz + y.Id * 45f);
                    float nb = 1f + 0.07f * Mathf.Sin(Time.time * 4f + y.Id) + y.Cosku * 0.16f;
                    y.Halka.localScale = Vector3.one * nb;
                }
                if (y.Halka2 != null)
                {
                    y.Halka2.localRotation = Quaternion.Euler(Time.time * 40f, -Time.time * 115f, y.Id * 30f);
                }
                if (y.Girdap != null)
                {
                    y.Girdap.localRotation = Quaternion.Euler(0f, 0f, -Time.time * (105f + y.Cosku * 140f));
                }
                if (y.VurguMat != null)
                    y.VurguMat.SetFloat("_Parlama", Mathf.Clamp01(0.16f + 0.10f * Mathf.Sin(Time.time * 3.5f + y.Id) + y.Cosku * 0.48f));
                if (y.SutunMat != null)
                {
                    Color baz = _mod == SahneModu.Yakala ? Ayarlar.Renk(0x7B5CFF) : _mod == SahneModu.Kesif ? Ayarlar.Nitro : (birinci ? Ayarlar.Altin : Ayarlar.Nitro);
                    baz.a = (0.14f + 0.07f * Mathf.Sin(Time.time * 2.8f + y.Id) + y.Cosku * 0.18f);
                    y.SutunMat.SetColor("_Renk", baz);
                }

                if (y.Seyirci != null)
                {
                    bool dans = birinci || yakin || y.Cosku > 0.1f;
                    for (int s = 0; s < y.Seyirci.Length; s++)
                    {
                        var m = y.Seyirci[s];
                        if (m == null) continue;
                        m.Oynat(dans ? "Dance" : "Idle");
                        float zip = y.Cosku > 0.01f ? Mathf.Abs(Mathf.Sin(Time.time * 12f + s * 1.4f)) * 0.05f * y.Cosku : 0f;
                        m.transform.localPosition = new Vector3((s == 0 ? -0.095f : 0.095f), 0.082f + zip, 0.075f);
                    }
                }
            }
        }

        Yapi Olustur(IsaretYeri isr)
        {
            AgVeDokuHazirla();
            var kok = new GameObject($"Isaret_{isr.id}_{_mod}").transform;
            kok.SetParent(transform, false);
            var y = new Yapi { Id = isr.id, Mod = _mod, Kok = kok, Yer = new Vector2(isr.x, isr.z), NormalAci = isr.aci };

            // Eğimli mimari kaide (düz küp yerine torna edilmiş altıgen/çokgen kaide)
            var kaideMat = Bicim.Toon(_v, Ayarlar.Kontur);
            kaideMat.SetFloat("_KonturKalinlik", 0.0014f);
            Bicim.Nesne("Kaide", kok, _kaideMesh, kaideMat).transform.localPosition = new Vector3(0f, 0f, 0.04f);
            Bicim.Golge(_v, kok, 0.48f, 0.30f).localPosition = new Vector3(0f, 0.004f, 0.055f);

            // Arka koruyucu grafik kalkan pano (gerçek 18×18 cm A4 işaretini tamamen kapatır)
            Texture2D panoDoku = _mod == SahneModu.Yakala ? _panoYakala : _mod == SahneModu.Kesif ? _panoKesif : _panoYaris;
            var pano = PistAgi.Parca(kok, PrimitiveType.Cube, _v, Color.white, panoDoku, new Vector3(0f, 0.205f, 0.016f), new Vector3(0.38f, 0.39f, 0.022f));
            pano.GetComponent<Renderer>().sharedMaterial.SetFloat("_KonturKalinlik", 0.0015f);

            // Yarı saydam yükselen ışık sütunu (uzaktan bile canlı AR atmosferi!)
            var sutunMat = new Material(_v.parcacik) { renderQueue = 3002 };
            sutunMat.SetTexture("_BaseMap", _sutunDoku);
            sutunMat.SetColor("_Renk", new Color(Ayarlar.Nitro.r, Ayarlar.Nitro.g, Ayarlar.Nitro.b, 0.16f));
            y.SutunMat = sutunMat;
            var sutun = Bicim.Nesne("IsikSutunu", kok, _isikSutunMesh, sutunMat).transform;
            sutun.localPosition = new Vector3(0f, 0f, 0.045f);
            y.Sutun = sutun;

            if (_mod == SahneModu.Yakala)
            {
                // Safari Kristal Portalı: çift halka + dönen girdap diski + 6 yüzlü yüzen elmas
                var vurgu = Bicim.Toon(_v, Ayarlar.Nitro);
                vurgu.SetFloat("_KonturKalinlik", 0.0012f);
                y.VurguMat = vurgu;

                var halka = new GameObject("PortalHalka").transform;
                halka.SetParent(kok, false);
                halka.localPosition = new Vector3(0f, 0.215f, 0.042f);
                Bicim.Nesne("DisHalka", halka, _halkaBuyuk, vurgu).transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
                y.Halka = halka;

                var altinMat = Bicim.Toon(_v, Ayarlar.Altin);
                altinMat.SetFloat("_KonturKalinlik", 0.0010f);
                var girdapMat = new Material(_v.parcacik) { renderQueue = 3004 };
                girdapMat.SetTexture("_BaseMap", _girdapDoku);
                girdapMat.SetColor("_Renk", Color.white);
                var girdap = Bicim.Nesne("Girdap", kok, _girdapDisk, girdapMat).transform;
                girdap.localPosition = new Vector3(0f, 0.215f, 0.038f);
                y.Girdap = girdap;

                var don = new GameObject("PortalKristal").transform;
                don.SetParent(kok, false);
                don.localPosition = new Vector3(0f, 0.44f, 0.045f);
                Bicim.Nesne("Elmas", don, _kristalMesh, altinMat);
                y.Doner = don;
            }
            else if (_mod == SahneModu.Kesif)
            {
                // Keşif Feneri: parlayan çekirdek + çift halka + yüzen 6 yüzlü kristal
                var vurgu = Bicim.Toon(_v, Ayarlar.Altin);
                vurgu.SetFloat("_KonturKalinlik", 0.0012f);
                y.VurguMat = vurgu;
                var cyanMat = Bicim.Toon(_v, Ayarlar.Nitro);
                cyanMat.SetFloat("_KonturKalinlik", 0.0010f);

                PistAgi.Parca(kok, PrimitiveType.Cylinder, _v, Ayarlar.Altin, null, new Vector3(0f, 0.205f, 0.048f), new Vector3(0.068f, 0.145f, 0.068f)).GetComponent<Renderer>().sharedMaterial = vurgu;
                var h2 = new GameObject("KesifHalka").transform;
                h2.SetParent(kok, false);
                h2.localPosition = new Vector3(0f, 0.21f, 0.048f);
                Bicim.Nesne("H", h2, _halkaKucuk, cyanMat).transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
                y.Halka2 = h2;

                var don = new GameObject("KesifKristal").transform;
                don.SetParent(kok, false);
                don.localPosition = new Vector3(0f, 0.45f, 0.048f);
                Bicim.Nesne("Elmas", don, _kristalMesh, cyanMat);
                y.Doner = don;
            }
            else if (isr.id % 2 == 0)
            {
                // Canlı Seyirci Tribünü: damalı tente + 2 basamak + 2 zıplayan sevimli yaratık + yan flamalar
                PistAgi.Parca(kok, PrimitiveType.Cube, _v, Color.white, _damaDoku, new Vector3(0f, 0.365f, 0.038f), new Vector3(0.40f, 0.052f, 0.058f));
                PistAgi.Parca(kok, PrimitiveType.Cube, _v, Ayarlar.KenarTasi, null, new Vector3(0f, 0.058f, 0.075f), new Vector3(0.36f, 0.042f, 0.12f));
                var s1 = YaratikModeli.Kur(_v, Seyirciler[Mathf.Abs(isr.id * 2) % Seyirciler.Length], kok, 0.165f);
                var s2 = YaratikModeli.Kur(_v, Seyirciler[Mathf.Abs(isr.id * 2 + 1) % Seyirciler.Length], kok, 0.165f);
                s1.transform.localPosition = new Vector3(-0.095f, 0.082f, 0.075f);
                s2.transform.localPosition = new Vector3(0.095f, 0.082f, 0.075f);
                y.Seyirci = new[] { s1, s2 };
                var vurgu = Bicim.Toon(_v, Ayarlar.Altin);
                y.VurguMat = vurgu;
                foreach (int yan in new[] { -1, 1 })
                {
                    PistAgi.Parca(kok, PrimitiveType.Cylinder, _v, Ayarlar.Altin, null, new Vector3(yan * 0.19f, 0.20f, 0.035f), new Vector3(0.022f, 0.20f, 0.022f)).GetComponent<Renderer>().sharedMaterial = vurgu;
                    Bicim.Nesne("TepeElmas", kok, _kristalMesh, vurgu).transform.SetPositionAndRotation(new Vector3(yan * 0.19f, 0.43f, 0.035f), Quaternion.identity);
                    kok.GetChild(kok.childCount - 1).localScale = Vector3.one * 0.45f;
                }
            }
            else
            {
                // Aero Yarış Pilonu: çift zıt dönen jiroskopik enerji halkası + 6 yüzlü altın elmas
                var vurgu = Bicim.Toon(_v, Ayarlar.Nitro);
                vurgu.SetFloat("_KonturKalinlik", 0.0012f);
                y.VurguMat = vurgu;
                var altinMat = Bicim.Toon(_v, Ayarlar.Altin);
                altinMat.SetFloat("_KonturKalinlik", 0.0010f);

                var don = new GameObject("PilonTepesi").transform;
                don.SetParent(kok, false);
                don.localPosition = new Vector3(0f, 0.46f, 0.045f);
                var h1 = new GameObject("PilonHalkaDis").transform;
                h1.SetParent(don, false);
                Bicim.Nesne("H1", h1, _halkaKucuk, vurgu).transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
                var h2 = new GameObject("PilonHalkaIc").transform;
                h2.SetParent(don, false);
                var ic = Bicim.Nesne("H2", h2, _halkaKucuk, altinMat).transform;
                ic.localRotation = Quaternion.Euler(0f, 0f, 90f);
                ic.localScale = Vector3.one * 0.72f;
                Bicim.Nesne("Cekirdek", don, _kristalMesh, altinMat).transform.localScale = Vector3.one * 0.65f;
                y.Doner = don;
                y.Halka = h1;
                y.Halka2 = h2;
            }
            return y;
        }

        static Texture2D Dama()
        {
            var t = new Texture2D(12, 2, TextureFormat.RGBA32, false) { filterMode = FilterMode.Point, wrapMode = TextureWrapMode.Clamp };
            for (int x = 0; x < 12; x++) for (int y = 0; y < 2; y++)
                t.SetPixel(x, y, (x + y) % 2 == 0 ? Color.white : Ayarlar.Kontur);
            t.Apply();
            return t;
        }

        static Texture2D SutunDokusu()
        {
            var t = new Texture2D(4, 64, TextureFormat.RGBA32, true) { wrapMode = TextureWrapMode.Clamp };
            for (int y = 0; y < 64; y++)
            {
                float v = y / 63f;
                float a = Mathf.Sin(Mathf.Clamp01(v * 2.5f) * Mathf.PI * 0.5f) * Mathf.Pow(1f - v, 1.8f);
                var c = new Color(1f, 1f, 1f, a);
                for (int x = 0; x < 4; x++) t.SetPixel(x, y, c);
            }
            t.Apply();
            return t;
        }

        static Texture2D GirdapDokusu()
        {
            const int b = 128;
            var t = new Texture2D(b, b, TextureFormat.RGBA32, true) { wrapMode = TextureWrapMode.Clamp };
            for (int y = 0; y < b; y++)
            {
                for (int x = 0; x < b; x++)
                {
                    Vector2 q = new Vector2((x - 63.5f) / 63.5f, (y - 63.5f) / 63.5f);
                    float r = q.magnitude;
                    if (r > 1f) { t.SetPixel(x, y, Color.clear); continue; }
                    float ang = Mathf.Atan2(q.y, q.x);
                    float kol = Mathf.Sin(ang * 4f + r * 14f) * 0.5f + 0.5f;
                    Color dis = Color.Lerp(Ayarlar.Renk(0x2B1B66), Ayarlar.Nitro, kol * 0.85f);
                    Color ic = Color.Lerp(Ayarlar.Altin, Color.white, 0.4f);
                    Color c = Color.Lerp(ic, dis, Mathf.SmoothStep(0.05f, 0.78f, r));
                    c.a = Mathf.Clamp01((1f - r) * 3.2f) * (0.65f + 0.35f * kol);
                    t.SetPixel(x, y, c);
                }
            }
            t.Apply();
            return t;
        }

        static Texture2D PanoDokusu(int mod)
        {
            const int b = 128;
            var t = new Texture2D(b, b, TextureFormat.RGBA32, true) { wrapMode = TextureWrapMode.Clamp };
            Color zemin = mod == 2 ? Ayarlar.Renk(0x161B3A) : mod == 1 ? Ayarlar.Renk(0x102E46) : (Ayarlar.Gece ? Ayarlar.Renk(0x0D142B) : Ayarlar.Renk(0x1D3264));
            Color vurgu = mod == 2 ? Ayarlar.Renk(0x7B5CFF) : mod == 1 ? Ayarlar.Nitro : Ayarlar.KenarTasi;
            Color vurgu2 = mod == 0 ? Ayarlar.Altin : Ayarlar.Nitro;
            for (int y = 0; y < b; y++)
            {
                for (int x = 0; x < b; x++)
                {
                    Color c = zemin;
                    // Çerçeve kenarı
                    bool cerceve = x < 6 || x >= b - 6 || y < 6 || y >= b - 6;
                    if (cerceve) c = vurgu2;
                    else if (mod == 0)
                    {
                        // Yarış diyagonal ok şeritleri
                        int band = (x + y) / 14;
                        if (y > 96) c = ((x / 12 + y / 12) % 2 == 0) ? Color.white : Ayarlar.Kontur;
                        else if (band % 3 == 0 && y > 22 && y < 88) c = Color.Lerp(zemin, vurgu, 0.72f);
                    }
                    else if (mod == 1)
                    {
                        // Keşif radar çizgileri
                        float r = new Vector2(x - 63.5f, y - 63.5f).magnitude;
                        if (Mathf.Abs(r - 44f) < 2.5f || Mathf.Abs(r - 26f) < 2.2f) c = Color.Lerp(zemin, vurgu, 0.75f);
                        if (Mathf.Abs(x - 64) < 1.5f || Mathf.Abs(y - 64) < 1.5f) c = Color.Lerp(zemin, vurgu, 0.35f);
                    }
                    else
                    {
                        // Safari kristal rün deseni
                        float r = new Vector2(x - 63.5f, y - 63.5f).magnitude;
                        if (Mathf.Abs(r - 46f) < 3f) c = Color.Lerp(zemin, vurgu2, 0.8f);
                        else if (r < 42f && ((x + y) % 16 < 3 || (x - y + 256) % 16 < 3)) c = Color.Lerp(zemin, vurgu, 0.32f);
                    }
                    t.SetPixel(x, y, c);
                }
            }
            t.Apply();
            return t;
        }
    }
}
