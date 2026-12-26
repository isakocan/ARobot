using UnityEngine;

namespace HizliOyun
{
    /// <summary>Altın, fırlayan koni, yağ lekesi, hız şeridi, hava enerji halkası ve 360° festival balonları.</summary>
    public sealed class PistNesneleri : MonoBehaviour
    {
        struct UcanKoni { public Transform T; public Vector3 Baz, Yer, Hiz; public Vector3 DonHiz; public bool Uctu; }
        struct HavaHalka { public Transform Kok, Doner, Portal, Elmaslar; public Material Mat, PortalMat; public float S, Patla; }
        struct Balon { public Transform Kok; public Vector3 Merkez; public float Ac, Yaricap, Yukseklik, Faz; public YaratikModeli Pilot; }
        struct FanPod { public Transform Kok; public Vector3 Yer; public YaratikModeli[] Fans; public Vector3[] FanYer; public float Cosku; public bool CoskuVerdin; }
        struct Cark { public Transform Rotor; public Vector3 Yer; public float Hiz, Faz; }

        YarisOyunu _y;
        Transform[] _altin, _golge, _engel, _serit;
        Material[] _seritMat;
        Material _altinMat;
        UcanKoni[] _koni;
        HavaHalka[] _halka;
        Balon[] _balon;
        FanPod[] _fanPods;
        Cark[] _carklar;
        float[] _boy;
        /// <summary>Pist yerden kalkarken nereye kadar nesne var (m). Altınlar sırayla düşer.</summary>
        public float Acilis = 999f;
        /// <summary>Pist kesitinin görünürlüğü, 0..1. Boşsa hep 1.</summary>
        public System.Func<float, float> Gorunur;
        /// <summary>Pistin yanındaki nesnenin görünürlüğü, 0..1. Boşsa hep 1.</summary>
        public System.Func<Vector3, float> YerGorunur;

        public static PistNesneleri Kur(YarisOyunu y, Varliklar v)
        {
            var p = new GameObject("PistNesneleri").AddComponent<PistNesneleri>();
            p._y = y;
            const float r = Ayarlar.AltinYaricap, h = r * 0.22f;
            var altin = Bicim.Dondur(new[] { new Vector2(0, -h * 0.6f), new Vector2(r * 0.72f, -h * 0.6f), new Vector2(r * 0.8f, -h), new Vector2(r * 0.94f, -h), new Vector2(r, -h * 0.4f),
                new Vector2(r, h * 0.4f), new Vector2(r * 0.94f, h), new Vector2(r * 0.8f, h), new Vector2(r * 0.72f, h * 0.6f), new Vector2(0, h * 0.6f) }, 24);
            var sari = Bicim.Toon(v, Ayarlar.Altin);
            sari.SetFloat("_KonturKalinlik", 0.0010f);      // kenardan bakınca siyah yırtılma olmasın
            sari.SetFloat("_Parlama", 0.08f);
            p._altinMat = sari;
            var icDisk = Bicim.Dondur(new[] { new Vector2(0, -h * 0.68f), new Vector2(r * 0.46f, -h * 0.68f), new Vector2(r * 0.46f, h * 0.68f), new Vector2(0, h * 0.68f) }, 12);
            var acikSari = Bicim.Toon(v, Ayarlar.Renk(0xFFF099));
            acikSari.SetFloat("_KonturKalinlik", 0f);
            int n = y.Altinlar.Length;
            p._altin = new Transform[n]; p._golge = new Transform[n]; p._boy = new float[n];
            for (int i = 0; i < n; i++)
            {
                var go = Bicim.Nesne("Altin", p.transform, altin, sari);
                Bicim.Nesne("ParlakIc", go.transform, icDisk, acikSari);
                p._altin[i] = go.transform;
                p._altin[i].position = Yer(y.Pist, y.Altinlar[i], Ayarlar.AltinYukseklik);
                p._golge[i] = Bicim.Golge(v, p.transform, 0.06f, 0.06f);
                p._golge[i].position = Yer(y.Pist, y.Altinlar[i], 0.004f);
            }
            p._engel = new Transform[y.Engeller.Length];
            p._koni = new UcanKoni[y.Engeller.Length];
            for (int i = 0; i < p._engel.Length; i++)
            {
                p._engel[i] = y.EngelKoni(i) ? Koni(v, p.transform, y, i) : Yag(v, p.transform, y, i);
                p._koni[i].T = p._engel[i];
                p._koni[i].Baz = p._engel[i].position;
            }
            var ok = SeritDokusu();
            var rayDoku = RayDokusu();
            var rayAg = new Mesh
            {
                vertices = new[] { new Vector3(-0.5f, 0f, 0f), new Vector3(0.5f, 0f, 0f), new Vector3(-0.5f, 1f, 0f), new Vector3(0.5f, 1f, 0f) },
                uv = new[] { Vector2.zero, Vector2.right, Vector2.up, Vector2.one },
                normals = new[] { Vector3.up, Vector3.up, Vector3.up, Vector3.up },
                colors = new[] { Color.white, Color.white, Color.white, Color.white },
                triangles = new[] { 0, 2, 1, 1, 2, 3 },
            };
            p._serit = new Transform[y.Seritler.Length];
            p._seritMat = new Material[y.Seritler.Length];
            int no = 0;
            foreach (var s in y.Seritler)
            {
                var go = Yerde(v, p.transform, ok, "HizSeridi", 1);
                var t = go.transform;
                t.SetPositionAndRotation(Yer(y.Pist, s, 0.004f), Quaternion.Euler(0f, y.Pist.YawS(s.s), 0f));
                t.localScale = new Vector3(Ayarlar.SeritEn, 1f, Ayarlar.SeritBoy);
                // İki yanda yukarı doğru parlayan ince neon enerji rayları
                var rayMat = new Material(v.parcacik) { renderQueue = 3003 };
                rayMat.SetTexture("_BaseMap", rayDoku);
                rayMat.SetColor("_Renk", new Color(Ayarlar.Nitro.r, Ayarlar.Nitro.g, Ayarlar.Nitro.b, 0.65f));
                foreach (int yan in new[] { -1, 1 })
                {
                    var ray = Bicim.Nesne("SeritRay", t, rayAg, rayMat).transform;
                    ray.localPosition = new Vector3(yan * 0.49f, 0f, 0f);
                    ray.localRotation = Quaternion.Euler(0f, 90f, 0f);
                    ray.localScale = new Vector3(1f, 0.036f, 1f);
                }
                p._seritMat[no] = go.GetComponent<Renderer>().sharedMaterial;
                p._serit[no++] = t;
            }

            // Hava enerji halka kapıları (3 adet): dönen iç portal + yörüngede 3 altın elmas
            p._halka = new HavaHalka[y.HalkaKapilar.Length];
            var halkaAg = Bicim.Dondur(new[] { new Vector2(0.088f, -0.011f), new Vector2(0.112f, -0.011f), new Vector2(0.112f, 0.011f), new Vector2(0.088f, 0.011f) }, 24);
            var portalDoku = PortalDiskDokusu();
            var portalAg = new Mesh
            {
                vertices = new[] { new Vector3(-0.085f, -0.085f), new Vector3(0.085f, -0.085f), new Vector3(-0.085f, 0.085f), new Vector3(0.085f, 0.085f) },
                uv = new[] { Vector2.zero, Vector2.right, Vector2.up, Vector2.one },
                colors = new[] { Color.white, Color.white, Color.white, Color.white },
                triangles = new[] { 0, 2, 1, 1, 2, 3 },
            };
            var miniElmas = Bicim.Dondur(new[] { new Vector2(0.001f, -0.018f), new Vector2(0.011f, 0f), new Vector2(0.001f, 0.018f) }, 5);
            var miniElmasMat = Bicim.Toon(v, Ayarlar.Altin);
            miniElmasMat.SetFloat("_KonturKalinlik", 0.0006f);
            for (int i = 0; i < p._halka.Length; i++)
            {
                var hk = y.HalkaKapilar[i];
                var kok = new GameObject("HavaHalka_" + i).transform;
                kok.SetParent(p.transform, false);
                kok.SetPositionAndRotation(Yer(y.Pist, hk, 0.145f), Quaternion.Euler(0f, y.Pist.YawS(hk.s), 0f));
                var mat = Bicim.Toon(v, Ayarlar.Nitro);
                mat.SetFloat("_KonturKalinlik", 0.0012f);
                var don = new GameObject("H").transform;
                don.SetParent(kok, false);
                Bicim.Nesne("Cember", don, halkaAg, mat).transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
                var icHalkaAg = Bicim.Dondur(new[] { new Vector2(0.074f, -0.007f), new Vector2(0.083f, -0.007f), new Vector2(0.083f, 0.007f), new Vector2(0.074f, 0.007f) }, 24);
                var sariHalka = Bicim.Toon(v, Ayarlar.Altin);
                sariHalka.SetFloat("_KonturKalinlik", 0.0010f);
                Bicim.Nesne("IcCember", don, icHalkaAg, sariHalka).transform.localRotation = Quaternion.Euler(90f, 0f, 0f);

                var pMat = new Material(v.parcacik) { renderQueue = 3004 };
                pMat.SetTexture("_BaseMap", portalDoku);
                pMat.SetColor("_Renk", new Color(Ayarlar.Nitro.r, Ayarlar.Nitro.g, Ayarlar.Nitro.b, 0.50f));
                var portal = Bicim.Nesne("PortalDisk", kok, portalAg, pMat).transform;

                var elmaslar = new GameObject("ElmasYorunge").transform;
                elmaslar.SetParent(kok, false);
                for (int d = 0; d < 3; d++)
                {
                    float a = d * Mathf.PI * 2f / 3f;
                    var el = Bicim.Nesne("Elmas_" + d, elmaslar, miniElmas, miniElmasMat).transform;
                    el.localPosition = new Vector3(Mathf.Cos(a) * 0.128f, Mathf.Sin(a) * 0.128f, 0f);
                }
                p._halka[i] = new HavaHalka { Kok = kok, Doner = don, Portal = portal, Elmaslar = elmaslar, Mat = mat, PortalMat = pMat, S = hk.s };
            }

            // 360° Festival Hava Balonları (yukarı ve yanlara bakınca yaşayan oda!)
            p._balon = BalonlarKur(y.Pist, v, p.transform);
            p._fanPods = FanPodlarKur(y.Pist, v, p.transform);
            p._carklar = CarklarKur(y.Pist, v, p.transform);
            return p;
        }

        static Balon[] BalonlarKur(Pist pist, Varliklar v, Transform ust)
        {
            Vector2 mn = pist.Orta[0], mx = mn;
            foreach (var o in pist.Orta) { mn = Vector2.Min(mn, o); mx = Vector2.Max(mx, o); }
            Vector2 orta = (mn + mx) * 0.5f;
            float r = Mathf.Max(1.1f, (mx - mn).magnitude * 0.42f);
            Color[] renkler = { Ayarlar.Renk(0xFF5A36), Ayarlar.Nitro, Ayarlar.Altin };
            string[] pilotlar = { "Panda", "Bee", "Penguin" };
            var l = new Balon[3];
            for (int i = 0; i < 3; i++)
            {
                float a = i * Mathf.PI * 2f / 3f + 0.4f;
                float yuk = 0.66f + i * 0.12f;
                Vector3 merkez = new Vector3(orta.x, yuk, orta.y);
                var kok = new GameObject("FestivalBalon_" + i).transform;
                kok.SetParent(ust, false);
                kok.position = new Vector3(orta.x + Mathf.Cos(a) * r, yuk, orta.y + Mathf.Sin(a) * r);
                var kubbe = PistAgi.Parca(kok, PrimitiveType.Sphere, v, renkler[i], null, new Vector3(0f, 0.16f, 0f), new Vector3(0.28f, 0.32f, 0.28f));
                kubbe.GetComponent<Renderer>().sharedMaterial.SetFloat("_KonturKalinlik", 0.002f);
                PistAgi.Parca(kok, PrimitiveType.Cylinder, v, Color.white, null, new Vector3(0f, 0.16f, 0f), new Vector3(0.29f, 0.03f, 0.29f));
                PistAgi.Parca(kok, PrimitiveType.Cube, v, Ayarlar.Renk(0x8C583A), null, new Vector3(0f, -0.05f, 0f), new Vector3(0.095f, 0.075f, 0.095f));
                var sur = YaratikModeli.Kur(v, pilotlar[i], kok, 0.125f);
                sur.transform.localPosition = new Vector3(0f, -0.015f, 0f);
                sur.Oynat("Dance");
                l[i] = new Balon { Kok = kok, Merkez = merkez, Ac = a, Yaricap = r, Yukseklik = yuk, Faz = i * 2.1f, Pilot = sur };
            }
            return l;
        }

        /// <summary>Oyuncu koniye çarpınca koni fiziksel gibi havaya ve yana takla atarak fırlar.</summary>
        public void KoniFirlat(int i, Vector3 itmeYonu)
        {
            if (_koni == null || i < 0 || i >= _koni.Length || !_y.EngelKoni(i)) return;
            Vector3 yon = itmeYonu.sqrMagnitude > 0.01f ? itmeYonu.normalized : Vector3.right;
            _koni[i].Uctu = true;
            _koni[i].Yer = _koni[i].Baz;
            _koni[i].Hiz = yon * 1.15f + Vector3.up * 1.35f;
            _koni[i].DonHiz = new Vector3(540f, 220f, 380f);
        }

        /// <summary>Hava enerji halkasından geçildiğinde parlama ve büyüme efekti.</summary>
        public void HalkaPatlat(int i)
        {
            if (_halka != null && i >= 0 && i < _halka.Length) _halka[i].Patla = 1f;
        }

        public Vector3 EngelYeri(int i) => _engel != null && i >= 0 && i < _engel.Length ? _engel[i].position : Vector3.zero;
        public Vector3 HalkaYeri(int i) => _halka != null && i >= 0 && i < _halka.Length ? _halka[i].Kok.position : Vector3.zero;

        static Vector3 Yer(Pist p, (float s, float d) n, float y) { var q = p.Yer(n.s, n.d); return new Vector3(q.x, y, q.y); }

        static GameObject Yerde(Varliklar v, Transform ust, Texture2D doku, string ad, int sira)
        {
            var m = new Material(v.pist) { renderQueue = v.pist.renderQueue + sira };
            m.SetTexture("_BaseMap", doku); m.SetFloat("_Serbest", 1f);
            return Bicim.Nesne(ad, ust, Bicim.Kare(), m);
        }

        static Transform Koni(Varliklar v, Transform ust, YarisOyunu y, int i)
        {
            const float h = Ayarlar.KoniBoy;
            var kok = new GameObject("Koni").transform;
            kok.SetParent(ust, false);
            kok.position = Yer(y.Pist, y.Engeller[i], 0f);
            Vector2 C(float u, float fazla) => new Vector2(Mathf.Lerp(0.029f, 0.007f, u) + fazla, Mathf.Lerp(0.008f, h, u));
            Bicim.Nesne("Govde", kok, Bicim.Dondur(new[] { new Vector2(0.041f, 0f), new Vector2(0.041f, 0.008f), new Vector2(0.029f, 0.008f), C(1f, 0f), new Vector2(0f, h) }, 20), Bicim.Toon(v, Ayarlar.Renk(0xFF6A1F)));
            Bicim.Nesne("Serit", kok, Bicim.Dondur(new[] { C(0.36f, 0f), C(0.36f, 0.0012f), C(0.64f, 0.0012f), C(0.64f, 0f) }, 20), Bicim.Toon(v, Color.white));
            Bicim.Golge(v, kok, 0.12f, 0.12f);
            return kok;
        }

        static Transform Yag(Varliklar v, Transform ust, YarisOyunu y, int i)
        {
            const int b = 128;
            var d = new Texture2D(b, b, TextureFormat.RGBA32, true) { wrapMode = TextureWrapMode.Clamp };
            for (int py = 0; py < b; py++)
                for (int px = 0; px < b; px++)
                {
                    var q = new Vector2(px - 63.5f, py - 63.5f);
                    float o = Mathf.Atan2(q.y, q.x), r = 50f + 7f * Mathf.Sin(o * 3f + 1f) + 4f * Mathf.Sin(o * 5f);
                    float kenar = Mathf.Clamp01(1f - Mathf.Abs(r - q.magnitude - 9f) / 4f), u = (q.x + q.y) * 0.7f, w = (q.x - q.y) * 0.7f;
                    float cizgi = Mathf.Clamp01(3.5f - Mathf.Abs(u - 10f)) * Mathf.Clamp01(17f - Mathf.Abs(w + 4f)) + Mathf.Clamp01(2.5f - Mathf.Abs(u)) * Mathf.Clamp01(9f - Mathf.Abs(w + 8f));
                    Color c = Color.Lerp(Color.Lerp(Ayarlar.Renk(0x14101F), Color.HSVToRGB(Mathf.Repeat(o / 6.2832f, 1f), 0.55f, 0.9f), kenar * 0.8f), Color.white, cizgi * 0.85f);
                    c.a = Mathf.Clamp01(r - q.magnitude);
                    d.SetPixel(px, py, c);
                }
            d.Apply();
            var t = Yerde(v, ust, d, "Yag", 2).transform;
            t.position = Yer(y.Pist, y.Engeller[i], 0.005f);
            t.localScale = new Vector3(0.17f, 1f, 0.17f);
            return t;
        }

        static Texture2D SeritDokusu()
        {
            const int en = 96, boy = 192;
            var t = new Texture2D(en, boy, TextureFormat.RGBA32, true) { wrapMode = TextureWrapMode.Repeat };
            for (int y = 0; y < boy; y++)
                for (int x = 0; x < en; x++)
                {
                    float f = Mathf.Repeat(y + Mathf.Abs(x - 47.5f) * 0.55f - 4f, 48f), ok = Mathf.Clamp01(f - 12f) * Mathf.Clamp01(28f - f);
                    if (Mathf.Abs(x - 47.5f) > 36f) ok = 0f;
                    t.SetPixel(x, y, Color.Lerp(Ayarlar.Nitro, Color.white, ok));
                }
            t.Apply();
            return t;
        }

        public Vector3 AltinYeri(int i) => _altin[i].position;

        static FanPod[] FanPodlarKur(Pist pist, Varliklar v, Transform ust)
        {
            string[] seyirciler = { "Panda", "Penguin", "Chicken", "Crab", "Mushroom", "Pig" };
            var liste = new System.Collections.Generic.List<FanPod>();
            const int hedefAdet = 4;
            for (int k = 0; k < hedefAdet; k++)
            {
                float s = (k + 0.5f) * (pist.Boy / hedefAdet);
                if (pist.Duz != null) { if (k > 1) break; s = Mathf.Lerp(0.75f, pist.Duz.KolAralik(true).son - 0.75f, k * 0.8f + 0.1f); }
                else if (s < 1.0f || s > pist.Boy - 1.0f) continue;
                int idx = pist.Sar(Mathf.RoundToInt(s / pist.Adim));
                Vector2 yer = Vector2.zero;
                int secYan = 0;
                float enUzak = -1f;
                foreach (int yan in pist.Duz != null ? new[] { k == 0 ? 1 : -1 } : new[] { -1, 1 })
                {
                    Vector2 aday = pist.Orta[idx] + pist.Normal[idx] * (yan * (Ayarlar.PistYarim + (pist.Duz != null ? 0.20f : 0.28f)));
                    float u = Vector2.Distance(aday, pist.Orta[pist.EnYakin(aday)]);
                    if (u > enUzak) { enUzak = u; yer = aday; secYan = yan; }
                }
                if (enUzak < Ayarlar.PistYarim + 0.14f) continue;
                Vector2 icYon = -pist.Normal[idx] * secYan;
                float yaw = Mathf.Atan2(icYon.x, icYon.y) * Mathf.Rad2Deg;
                var kok = new GameObject("FanPod_" + k).transform;
                kok.SetParent(ust, false);
                kok.SetPositionAndRotation(new Vector3(yer.x, 0f, yer.y), Quaternion.Euler(0f, yaw, 0f));

                PistAgi.Parca(kok, PrimitiveType.Cube, v, k % 2 == 0 ? Ayarlar.KenarTasi : Ayarlar.Nitro, null, new Vector3(0f, 0.032f, 0.055f), new Vector3(0.32f, 0.064f, 0.042f));
                PistAgi.Parca(kok, PrimitiveType.Cube, v, Color.white, null, new Vector3(0f, 0.012f, -0.02f), new Vector3(0.34f, 0.024f, 0.14f));
                var f1 = YaratikModeli.Kur(v, seyirciler[(k * 2) % seyirciler.Length], kok, 0.145f);
                var f2 = YaratikModeli.Kur(v, seyirciler[(k * 2 + 1) % seyirciler.Length], kok, 0.145f);
                var y1 = new Vector3(-0.075f, 0.024f, -0.02f);
                var y2 = new Vector3(0.075f, 0.024f, -0.02f);
                f1.transform.localPosition = y1;
                f2.transform.localPosition = y2;
                liste.Add(new FanPod { Kok = kok, Yer = kok.position, Fans = new[] { f1, f2 }, FanYer = new[] { y1, y2 } });
            }
            return liste.ToArray();
        }

        static Cark[] CarklarKur(Pist pist, Varliklar v, Transform ust)
        {
            Color[] renkler = { Ayarlar.KenarTasi, Ayarlar.Altin, Ayarlar.Nitro, Ayarlar.RakipRengi };
            var liste = new System.Collections.Generic.List<Cark>();
            int adet = 4;
            for (int k = 0; k < adet; k++)
            {
                float s = (k + 0.28f) * (pist.Boy / adet);
                if (pist.Duz != null) { if (k > 1) break; s = Mathf.Lerp(0.75f, pist.Duz.KolAralik(true).son - 0.75f, 0.1f + 0.8f * k); }
                int idx = pist.Sar(Mathf.RoundToInt(s / pist.Adim));
                int yan = k % 2 == 0 ? 1 : -1;
                Vector2 yer = pist.Orta[idx] + pist.Normal[idx] * ((pist.Duz != null ? -yan : yan) * (Ayarlar.PistYarim + (pist.Duz != null ? 0.14f : 0.22f)));
                if (Vector2.Distance(yer, pist.Orta[pist.EnYakin(yer)]) < Ayarlar.PistYarim + 0.12f) continue;
                Vector2 icYon = -pist.Normal[idx] * yan;
                float yaw = Mathf.Atan2(icYon.x, icYon.y) * Mathf.Rad2Deg;
                var kok = new GameObject("RuzgarGulu_" + k).transform;
                kok.SetParent(ust, false);
                kok.SetPositionAndRotation(new Vector3(yer.x, 0f, yer.y), Quaternion.Euler(0f, yaw, 0f));
                PistAgi.Parca(kok, PrimitiveType.Cylinder, v, Color.white, null, new Vector3(0f, 0.11f, 0f), new Vector3(0.012f, 0.11f, 0.012f));
                var rotor = new GameObject("Rotor").transform;
                rotor.SetParent(kok, false);
                rotor.localPosition = new Vector3(0f, 0.22f, 0.015f);
                PistAgi.Parca(rotor, PrimitiveType.Sphere, v, Ayarlar.Altin, null, Vector3.zero, Vector3.one * 0.024f);
                for (int b = 0; b < 4; b++)
                {
                    var kanat = PistAgi.Parca(rotor, PrimitiveType.Cube, v, renkler[(b + k) % renkler.Length], null, Vector3.zero, new Vector3(0.024f, 0.068f, 0.005f)).transform;
                    float ang = b * 90f;
                    kanat.localRotation = Quaternion.Euler(14f, 0f, ang);
                    kanat.localPosition = kanat.localRotation * new Vector3(0f, 0.036f, 0f);
                }
                liste.Add(new Cark { Rotor = rotor, Yer = kok.position, Hiz = 190f, Faz = k * 1.4f });
            }
            return liste.ToArray();
        }

        static Texture2D RayDokusu()
        {
            var t = new Texture2D(4, 32, TextureFormat.RGBA32, true) { wrapMode = TextureWrapMode.Clamp };
            for (int y = 0; y < 32; y++)
            {
                float v = y / 31f;
                float a = Mathf.Pow(1f - v, 1.8f);
                var c = new Color(1f, 1f, 1f, a);
                for (int x = 0; x < 4; x++) t.SetPixel(x, y, c);
            }
            t.Apply();
            return t;
        }

        static Texture2D PortalDiskDokusu()
        {
            const int b = 96;
            var t = new Texture2D(b, b, TextureFormat.RGBA32, true) { wrapMode = TextureWrapMode.Clamp };
            for (int y = 0; y < b; y++)
            {
                for (int x = 0; x < b; x++)
                {
                    Vector2 q = new Vector2((x - 47.5f) / 47.5f, (y - 47.5f) / 47.5f);
                    float r = q.magnitude;
                    if (r > 1f) { t.SetPixel(x, y, Color.clear); continue; }
                    float ang = Mathf.Atan2(q.y, q.x);
                    float kol = Mathf.Sin(ang * 3f + r * 12f) * 0.5f + 0.5f;
                    float kenar = Mathf.Clamp01((1f - r) * 3.5f);
                    Color c = Color.Lerp(Color.white, Ayarlar.Nitro, Mathf.Clamp01(r * 1.2f));
                    c.a = kenar * (0.20f + 0.52f * kol) * (0.45f + 0.55f * r);
                    t.SetPixel(x, y, c);
                }
            }
            t.Apply();
            return t;
        }

        public void Guncelle(Vector3 kamera, float dt, Efekt efekt = null)
        {
            float don = Time.time * 150f;
            if (_altinMat != null)
                _altinMat.SetFloat("_Parlama", 0.08f + 0.16f * (0.5f + 0.5f * Mathf.Sin(Time.time * 5.2f)));
            for (int i = 0; i < _altin.Length; i++)
            {
                float s = _y.Altinlar[i].s, gor = Var(s);
                bool goster = _y.AltinVar(i) && gor > 0.3f;
                _boy[i] = Mathf.MoveTowards(_boy[i], goster ? Uzak(_altin[i].position, kamera) : 0f, dt * (goster ? 4f : 12f));
                _altin[i].gameObject.SetActive(_boy[i] > 0.01f);
                _golge[i].gameObject.SetActive(_boy[i] > 0.4f);
                float pirilti = 1f + 0.05f * Mathf.Sin(Time.time * 6.5f + i * 0.8f);
                _altin[i].localScale = Vector3.one * (_boy[i] * pirilti);
                if (Acilis < _y.Pist.Boy + 3f) _altin[i].position = Yer(_y.Pist, _y.Altinlar[i], Ayarlar.AltinYukseklik + 0.35f * (1f - Mathf.Clamp01((Acilis - s) / 1.2f)));
                else _altin[i].position = Yer(_y.Pist, _y.Altinlar[i], Ayarlar.AltinYukseklik + Mathf.Sin(Time.time * 4.5f + i * 0.55f) * 0.015f);
                _altin[i].rotation = Quaternion.Euler(0f, don + i * 24f, 0f) * Quaternion.Euler(90f, 0f, 0f);
            }
            for (int i = 0; i < _engel.Length; i++)
            {
                float g = Var(_y.Engeller[i].s);
                if (i % 2 == 0 && _koni[i].Uctu)
                {
                    ref var k = ref _koni[i];
                    k.Hiz.y -= 4.5f * dt;
                    k.Yer += k.Hiz * dt;
                    if (k.Yer.y < 0.01f) { k.Yer.y = 0.01f; k.Hiz.y = Mathf.Abs(k.Hiz.y) * 0.42f; k.Hiz.x *= 0.65f; k.Hiz.z *= 0.65f; k.DonHiz *= 0.72f; }
                    k.T.position = k.Yer;
                    k.T.Rotate(k.DonHiz * dt, Space.World);
                    if (Vector3.Distance(k.Baz, kamera) > 2.3f) { k.Uctu = false; k.T.position = k.Baz; k.T.rotation = Quaternion.identity; }
                }
                _engel[i].localScale = (i % 2 == 0 ? Vector3.one * Uzak(_engel[i].position, kamera) : new Vector3(0.17f, 1f, 0.17f)) * Mathf.Max(0.001f, g);
            }
            for (int i = 0; i < _serit.Length; i++)
            {
                _serit[i].localScale = new Vector3(Ayarlar.SeritEn, 1f, Ayarlar.SeritBoy) * Mathf.Max(0.001f, Var(_y.Seritler[i].s));
                if (_seritMat != null && _seritMat[i] != null) _seritMat[i].SetTextureOffset("_BaseMap", new Vector2(0f, -Time.time * 2.2f));
            }

            if (_halka != null)
            {
                for (int i = 0; i < _halka.Length; i++)
                {
                    ref var hk = ref _halka[i];
                    float g = Var(hk.S) * Uzak(hk.Kok.position, kamera);
                    hk.Patla = Mathf.MoveTowards(hk.Patla, 0f, dt * 2.2f);
                    hk.Kok.localScale = Vector3.one * Mathf.Max(0.001f, g * (1f + hk.Patla * 0.65f));
                    hk.Doner.Rotate(Vector3.forward, (85f + hk.Patla * 360f) * dt, Space.Self);
                    if (hk.Portal != null)
                    {
                        hk.Portal.Rotate(Vector3.forward, -(130f + hk.Patla * 340f) * dt, Space.Self);
                        Color pc = Color.Lerp(Ayarlar.Nitro, Ayarlar.Altin, hk.Patla * 0.7f);
                        pc.a = 0.34f + 0.14f * Mathf.Sin(Time.time * 4.5f + i) + hk.Patla * 0.40f;
                        hk.PortalMat.SetColor("_Renk", pc);
                    }
                    if (hk.Elmaslar != null) hk.Elmaslar.Rotate(Vector3.forward, (145f + hk.Patla * 260f) * dt, Space.Self);
                    hk.Mat.SetFloat("_Parlama", 0.16f + 0.10f * Mathf.Sin(Time.time * 5f + i) + hk.Patla * 0.65f);
                }
            }
            if (_fanPods != null)
            {
                for (int i = 0; i < _fanPods.Length; i++)
                {
                    ref var fp = ref _fanPods[i];
                    fp.Kok.localScale = Vector3.one * YanVar(fp.Yer);
                    float mesafe = Vector2.Distance(new Vector2(kamera.x, kamera.z), new Vector2(fp.Yer.x, fp.Yer.z));
                    bool yakin = mesafe < 1.15f;
                    if (yakin && !fp.CoskuVerdin)
                    {
                        fp.CoskuVerdin = true;
                        fp.Cosku = 1f;
                        if (efekt != null) efekt.Parca.KonfetiSac(fp.Yer + Vector3.up * 0.18f, 12);
                    }
                    else if (mesafe > 1.65f) fp.CoskuVerdin = false;
                    fp.Cosku = Mathf.MoveTowards(fp.Cosku, 0f, dt * 0.9f);
                    bool coskulu = yakin || fp.Cosku > 0.1f;
                    for (int f = 0; f < fp.Fans.Length; f++)
                    {
                        if (fp.Fans[f] == null) continue;
                        fp.Fans[f].Oynat(coskulu ? "Jump" : (Mathf.FloorToInt(Time.time / 1.9f + i + f) % 2 == 0 ? "Dance" : "Yes"));
                        float zip = Mathf.Abs(Mathf.Sin(Time.time * (coskulu ? 12.5f : 6.4f) + i + f * 1.6f)) * (coskulu ? 0.055f : 0.020f);
                        fp.Fans[f].transform.localPosition = fp.FanYer[f] + Vector3.up * zip;
                    }
                }
            }
            if (_carklar != null)
            {
                for (int i = 0; i < _carklar.Length; i++)
                {
                    ref var ck = ref _carklar[i];
                    ck.Rotor.parent.localScale = Vector3.one * YanVar(ck.Yer);
                    float m = Vector2.Distance(new Vector2(kamera.x, kamera.z), new Vector2(ck.Yer.x, ck.Yer.z));
                    float hedef = m < 1.25f ? 680f : 190f + 50f * Mathf.Sin(Time.time * 1.8f + ck.Faz);
                    ck.Hiz = Mathf.MoveTowards(ck.Hiz, hedef, dt * 650f);
                    ck.Rotor.Rotate(Vector3.forward, ck.Hiz * dt, Space.Self);
                }
            }
            if (_balon != null)
            {
                for (int i = 0; i < _balon.Length; i++)
                {
                    var b = _balon[i];
                    float t = Time.time;
                    float ac = b.Ac + t * 0.16f;
                    b.Kok.position = new Vector3(b.Merkez.x + Mathf.Cos(ac) * b.Yaricap, b.Yukseklik + Mathf.Sin(t * 1.4f + b.Faz) * 0.085f, b.Merkez.z + Mathf.Sin(ac) * b.Yaricap);
                    b.Kok.localScale = Vector3.one * YanVar(b.Kok.position);
                    b.Kok.rotation = Quaternion.Euler(Mathf.Sin(t * 1.3f + b.Faz) * 3f, -ac * Mathf.Rad2Deg, Mathf.Sin(t * 1.1f + b.Faz) * 5.5f);
                    if (b.Pilot != null) b.Pilot.Oynat(Mathf.FloorToInt(t / 2.2f + i) % 2 == 0 ? "Dance" : "Jump");
                }
            }
        }

        float YanVar(Vector3 yer) => Mathf.Max(0.001f, YerGorunur != null ? YerGorunur(yer) : 1f);

        float Var(float s) => s > Acilis ? 0f : Mathf.Clamp01((Acilis - s) / 0.4f) * _y.ParcaVar(s) * (Gorunur != null ? Gorunur(s) : 1f);

        /// <summary>0'dan büyükse bu uzaklıktan (m) ötesi çizilmez. Şimdilik yalnız çekimde kullanılır.</summary>
        public static float UzakSon;

        /// <summary>Uzaklık nesneyi gizlemez, yalnız çekim modunda sınır konabilir.</summary>
        public static float Uzak(Vector3 a, Vector3 b)
        {
            a.y = b.y;
            if (UzakSon > 0f) return Mathf.Clamp01((UzakSon + 0.15f - Vector3.Distance(a, b)) / 0.25f);
            return 1f;
        }
    }
}
