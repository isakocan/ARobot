using UnityEngine;

namespace HizliOyun
{
    /// <summary>
    /// Safari yaratık görseli:
    /// - 3B model, kişiliğe özel dönen AR zemin habitat halkası (Okabe-Ito uyumlu yüksek kontrast)
    /// - Hacim koruyan Squash & Stretch + kalkan kırılma / yakalamada nesne-içi kısa donma ve beyaz flaş
    /// - Nişan alınınca daralan halka: küçükken (altın) atılan top mükemmel sayılır
    /// - Yakalanınca zıplayıp dönerek yıldızlara karışır
    /// </summary>
    public sealed class AvGorsel : MonoBehaviour
    {
        public Av Av;
        YaratikModeli _model;
        Transform _golge, _habitat, _halka, _kalkan, _kalkanHalka1, _kalkanHalka2, _ejderTac, _ejderSutun, _sokHalka;
        Material _halkaMat, _habitatMat, _kalkanMat, _sokMat;
        float _ezil, _ezilHiz, _flas, _donmaSure, _sokYas = 0f;
        static Texture2D _halkaDoku, _ejderSutunDoku;
        static readonly Texture2D[] _habitatDokulari = new Texture2D[4];
        static Mesh _dik, _yatay, _teknikHalkaMesh, _sokMesh, _ejderSutunMesh;

        public Vector3 Merkez { get; private set; }

        public static AvGorsel Kur(Varliklar v, Av a)
        {
            var g = new GameObject("Av_" + a.Tur.Model).AddComponent<AvGorsel>();
            g.Av = a;
            float boy = a.Tur.Kisilik == AvKisilik.Ejder ? Ayarlar.YaratikBoyu * 1.45f : a.Tur.Kisilik == AvKisilik.Kalkanli ? Ayarlar.YaratikBoyu * 1.18f : Ayarlar.YaratikBoyu;
            g._model = YaratikModeli.Kur(v, a.Tur.Model, g.transform, boy);
            g._golge = Bicim.Golge(v, g.transform, 0.22f, 0.22f);

            if (_halkaDoku == null)
            {
                const int b = 256;
                _halkaDoku = new Texture2D(b, b, TextureFormat.RGBA32, true) { wrapMode = TextureWrapMode.Clamp };
                for (int y = 0; y < b; y++) for (int x = 0; x < b; x++)
                {
                    float r = new Vector2(x - 127.5f, y - 127.5f).magnitude;
                    _halkaDoku.SetPixel(x, y, new Color(1, 1, 1, Mathf.Clamp01(126f - r) * Mathf.Clamp01(r - 108f)));
                }
                _halkaDoku.Apply();
                _dik = new Mesh
                {
                    vertices = new[] { new Vector3(-0.5f, -0.5f), new Vector3(0.5f, -0.5f), new Vector3(-0.5f, 0.5f), new Vector3(0.5f, 0.5f) },
                    uv = new[] { Vector2.zero, Vector2.right, Vector2.up, Vector2.one }, triangles = new[] { 0, 2, 1, 1, 2, 3 },
                    colors = new[] { Color.white, Color.white, Color.white, Color.white },
                };
                _yatay = Bicim.Kare();
            }

            // Kişiliğe özel dönen AR zemin habitat halkası (Okabe-Ito uyumlu çift kodlama)
            int ki = (int)a.Tur.Kisilik;
            if (_habitatDokulari[ki] == null) _habitatDokulari[ki] = HabitatDokusu(a.Tur.Kisilik);
            g._habitatMat = new Material(v.parcacik) { renderQueue = 2997 };
            g._habitatMat.SetTexture("_BaseMap", _habitatDokulari[ki]);
            g._habitatMat.SetColor("_Renk", HabitatRenk(a.Tur.Kisilik));
            g._habitat = Bicim.Nesne("HabitatHalkasi", g.transform, _yatay, g._habitatMat).transform;
            g._habitat.localPosition = new Vector3(0f, 0.007f, 0f);
            float hCap = a.Tur.Kisilik == AvKisilik.Ejder ? 0.50f : 0.36f;
            g._habitat.localScale = new Vector3(hCap, 1f, hCap);

            // Nişan halkası
            g._halkaMat = new Material(v.parcacik) { renderQueue = 3020 };
            g._halkaMat.SetTexture("_BaseMap", _halkaDoku);
            g._halkaMat.SetColor("_Renk", Ayarlar.Nitro);
            g._halka = Bicim.Nesne("NisanHalka", g.transform, _dik, g._halkaMat).transform;

            // Kalkan küresi (Kalkanli kişilik)
            g._kalkanMat = new Material(v.hayalet);
            g._kalkanMat.SetColor("_Renk", Ayarlar.Nitro);
            g._kalkanMat.SetFloat("_Alfa", 0.52f);
            var kk = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            Destroy(kk.GetComponent<Collider>());
            kk.transform.SetParent(g.transform, false);
            kk.transform.localScale = Vector3.one * (boy * 1.45f);
            kk.GetComponent<Renderer>().sharedMaterial = g._kalkanMat;
            g._kalkan = kk.transform;
            g._kalkan.gameObject.SetActive(a.Kalkanli);

            // Kalkanlı yaratıklarda çift çapraz dönen teknoloji halkaları
            if (_teknikHalkaMesh == null)
                _teknikHalkaMesh = Bicim.Dondur(new[] { new Vector2(0.145f, -0.008f), new Vector2(0.160f, -0.008f), new Vector2(0.160f, 0.008f), new Vector2(0.145f, 0.008f) }, 24);
            if (a.Kalkanli)
            {
                var thMat = Bicim.Toon(v, Ayarlar.Nitro);
                thMat.SetFloat("_KonturKalinlik", 0.0008f);
                g._kalkanHalka1 = Bicim.Nesne("KalkanHalka1", g.transform, _teknikHalkaMesh, thMat).transform;
                g._kalkanHalka2 = Bicim.Nesne("KalkanHalka2", g.transform, _teknikHalkaMesh, Bicim.Toon(v, Ayarlar.Altin)).transform;
            }

            // Altın Ejder: dönen taç halkası + göğe yükselen altın ışık sütunu
            if (a.Tur.Kisilik == AvKisilik.Ejder)
            {
                if (_ejderSutunMesh == null)
                    _ejderSutunMesh = Bicim.Dondur(new[] { new Vector2(0.12f, 0.02f), new Vector2(0.20f, 0.95f) }, 16);
                if (_ejderSutunDoku == null)
                {
                    _ejderSutunDoku = new Texture2D(4, 32, TextureFormat.RGBA32, true) { wrapMode = TextureWrapMode.Clamp };
                    for (int py = 0; py < 32; py++)
                    {
                        float vv = py / 31f;
                        float aa = Mathf.Sin(Mathf.Clamp01(vv * 3f) * Mathf.PI * 0.5f) * Mathf.Pow(1f - vv, 1.8f);
                        for (int px = 0; px < 4; px++) _ejderSutunDoku.SetPixel(px, py, new Color(1f, 1f, 1f, aa));
                    }
                    _ejderSutunDoku.Apply();
                }
                var esMat = new Material(v.parcacik) { renderQueue = 2998 };
                esMat.SetTexture("_BaseMap", _ejderSutunDoku);
                esMat.SetColor("_Renk", new Color(Ayarlar.Altin.r, Ayarlar.Altin.g, Ayarlar.Altin.b, 0.28f));
                g._ejderSutun = Bicim.Nesne("EjderSutun", g.transform, _ejderSutunMesh, esMat).transform;
                var tacMat = Bicim.Toon(v, Ayarlar.Altin);
                tacMat.SetFloat("_Parlama", 0.35f);
                g._ejderTac = Bicim.Nesne("EjderTac", g.transform, _teknikHalkaMesh, tacMat).transform;
                g._ejderTac.localScale = Vector3.one * 0.85f;
            }

            // Çıkış ve vuruş anında genişleyen 3B şok dalgası halkası
            if (_sokMesh == null)
                _sokMesh = Bicim.Dondur(new[] { new Vector2(0.75f, 0.01f), new Vector2(1.0f, 0.01f), new Vector2(1.0f, 0.025f), new Vector2(0.75f, 0.025f) }, 28);
            g._sokMat = new Material(v.parcacik) { renderQueue = 3008 };
            g._sokMat.SetColor("_Renk", a.Tur.Kisilik == AvKisilik.Ejder ? Ayarlar.Altin : Ayarlar.Nitro);
            g._sokHalka = Bicim.Nesne("SokHalka", g.transform, _sokMesh, g._sokMat).transform;
            g._sokYas = 0f;

            g.transform.position = new Vector3(a.Yer.x, 0f, a.Yer.y);
            g._ezilHiz = 4.5f;
            return g;
        }

        /// <summary>Kalkan kırılma / yakalama anında kamerayı ve global zamanı dondurmadan nesneye özel vuruş hissi.</summary>
        public void Vurgu(bool mikroDonma, bool flasIzin)
        {
            _ezilHiz = 6.5f;
            _sokYas = 0f;
            if (mikroDonma) _donmaSure = 0.05f;
            if (flasIzin) _flas = 1f;
        }

        /// <param name="nisanda">oyuncunun kilitlendiği yaratık: halka yalnız onda görünür</param>
        public void Guncelle(Camera kam, bool nisanda, float dt)
        {
            if (_donmaSure > 0f) { _donmaSure -= dt; return; }
            _ezilHiz += (-_ezil * 380f - _ezilHiz * 14f) * dt;
            _ezil = Mathf.Clamp(_ezil + _ezilHiz * dt, -0.32f, 0.34f);
            _flas = Mathf.MoveTowards(_flas, 0f, dt * 8.5f);

            var k = kam.transform.position;
            bool kosuyor = Vector2.Distance(Av.Yer, Av.HedefYer) > 0.02f;
            float y = Av.Y + (Av.Tur.Ucar ? Mathf.Sin(Av.Faz * 3.6f) * 0.028f : kosuyor ? Mathf.Abs(Mathf.Sin(Av.Faz * 11f)) * 0.04f : 0f);
            float boy = 1f, u;
            switch (Av.Durum)
            {
                case AvDurumu.Cikiyor:
                    u = Av.DurumYasi / 0.38f;
                    boy = Mathf.Clamp01(u * 1.4f);
                    y += Mathf.Sin(Mathf.Clamp01(u) * Mathf.PI) * 0.14f;
                    break;
                case AvDurumu.Yakalandi:
                    // önce sevinçle büyür, sonra dönerek küçülür, yıldızları Efekt saçar
                    u = Mathf.Clamp01(Av.DurumYasi / 0.38f);
                    boy = u < 0.3f ? 1f + 0.25f * Mathf.Sin(u / 0.3f * Mathf.PI * 0.5f) : 1.25f * (1f - Mathf.Pow((u - 0.3f) / 0.7f, 1.6f));
                    y += 0.16f * Mathf.Sin(u * Mathf.PI * 0.6f);
                    break;
                case AvDurumu.Gidiyor:
                    boy = 1f - Mathf.Clamp01(Av.DurumYasi / 0.35f);
                    break;
            }
            float sY = 1f + _ezil;
            float sXZ = 1f / Mathf.Sqrt(Mathf.Max(0.55f, sY));
            transform.position = new Vector3(Av.Yer.x, 0f, Av.Yer.y);
            _model.transform.localPosition = new Vector3(0f, y, 0f);
            _model.transform.localScale = new Vector3(sXZ, sY, sXZ) * Mathf.Max(0.001f, boy);

            foreach (var r in _model.GetComponentsInChildren<Renderer>()) r.sharedMaterial.SetFloat("_Parlama", _flas * 0.85f);

            float yuz = Av.Durum == AvDurumu.Yakalandi ? Av.DurumYasi * 1500f : Av.Tur.Kisilik == AvKisilik.Ejder ? Av.EjderAci * Mathf.Rad2Deg + 90f : Mathf.Atan2(k.x - Av.Yer.x, k.z - Av.Yer.y) * Mathf.Rad2Deg;
            float salinZ = Av.SersemSure > 0f ? Mathf.Sin(Time.time * 14f) * 11f : Mathf.Sin(Time.time * 3.8f + Av.Faz) * 4f;
            float ziplama = !Av.Tur.Ucar && Av.SersemSure <= 0f && Av.Durum == AvDurumu.Var ? Mathf.Abs(Mathf.Sin(Time.time * (Av.Tur.Kisilik == AvKisilik.Cevik ? 8.5f : 5.2f) + Av.Faz)) * (Av.Tur.Kisilik == AvKisilik.Cevik ? 0.032f : 0.018f) : 0f;
            _model.transform.localPosition = new Vector3(0f, y + ziplama, 0f);
            _model.transform.rotation = Quaternion.Slerp(_model.transform.rotation, Quaternion.Euler(0f, yuz, salinZ), 1f - Mathf.Exp(-dt / 0.10f));
            int canliDilim = Mathf.FloorToInt((Av.Yas + Av.Faz) / 2.2f) % 3;
            string klip = Av.SersemSure > 0f || Av.Durum == AvDurumu.Yakalandi ? "HitRecieve"
                : Av.Tur.Ucar ? "Flying"
                : kosuyor ? "Walk"
                : Av.Tur.Kisilik == AvKisilik.Kalkanli ? (canliDilim == 0 ? "Bite_InPlace" : "Dance")
                : canliDilim == 0 ? "Dance" : canliDilim == 1 ? "Jump" : "Yes";
            _model.Oynat(klip);
            _golge.localScale = Vector3.one * (0.22f * boy * Mathf.Clamp(1f - Av.Y * 0.6f, 0.35f, 1f));

            if (_habitat != null)
            {
                bool habG = Av.Durum <= AvDurumu.Var;
                if (_habitat.gameObject.activeSelf != habG) _habitat.gameObject.SetActive(habG);
                if (habG)
                {
                    float hCap = Av.Tur.Kisilik == AvKisilik.Ejder ? 0.50f : 0.36f;
                    float nb = 1f + 0.05f * Mathf.Sin(Time.time * 3f + Av.Faz);
                    _habitat.localScale = new Vector3(hCap * nb * boy, 1f, hCap * nb * boy);
                    _habitat.Rotate(Vector3.up, (Av.Tur.Kisilik == AvKisilik.Cevik ? 58f : 32f) * dt, Space.World);
                }
            }

            float hBoy = Av.Tur.Kisilik == AvKisilik.Ejder ? 0.16f : 0.11f;
            Merkez = new Vector3(Av.Yer.x, y + hBoy, Av.Yer.y);

            if (_kalkan != null)
            {
                bool g = Av.Kalkanli && Av.Durum == AvDurumu.Var;
                if (_kalkan.gameObject.activeSelf != g) _kalkan.gameObject.SetActive(g);
                if (g)
                {
                    _kalkan.position = Merkez;
                    _kalkan.Rotate(Vector3.up, 70f * dt, Space.World);
                }
                if (_kalkanHalka1 != null)
                {
                    if (_kalkanHalka1.gameObject.activeSelf != g) _kalkanHalka1.gameObject.SetActive(g);
                    if (g) { _kalkanHalka1.position = Merkez; _kalkanHalka1.localRotation = Quaternion.Euler(38f, Time.time * 135f, 18f); }
                }
                if (_kalkanHalka2 != null)
                {
                    if (_kalkanHalka2.gameObject.activeSelf != g) _kalkanHalka2.gameObject.SetActive(g);
                    if (g) { _kalkanHalka2.position = Merkez; _kalkanHalka2.localRotation = Quaternion.Euler(-42f, -Time.time * 115f, -24f); }
                }
            }

            if (_ejderTac != null)
            {
                bool eg = Av.Durum <= AvDurumu.Var;
                if (_ejderTac.gameObject.activeSelf != eg) _ejderTac.gameObject.SetActive(eg);
                if (_ejderSutun != null && _ejderSutun.gameObject.activeSelf != eg) _ejderSutun.gameObject.SetActive(eg);
                if (eg)
                {
                    _ejderTac.position = Merkez + Vector3.up * (0.20f + 0.02f * Mathf.Sin(Time.time * 4f));
                    _ejderTac.localRotation = Quaternion.Euler(14f * Mathf.Sin(Time.time * 2.5f), Time.time * 95f, 0f);
                }
            }

            if (_sokHalka != null && _sokMat != null)
            {
                _sokYas += dt;
                bool sg = _sokYas < 0.42f;
                if (_sokHalka.gameObject.activeSelf != sg) _sokHalka.gameObject.SetActive(sg);
                if (sg)
                {
                    float su = _sokYas / 0.42f;
                    float cap = Mathf.Lerp(0.12f, Av.Tur.Kisilik == AvKisilik.Ejder ? 0.85f : 0.62f, 1f - (1f - su) * (1f - su));
                    _sokHalka.localPosition = new Vector3(0f, 0.01f, 0f);
                    _sokHalka.localScale = new Vector3(cap, 1f, cap);
                    Color sc = Av.Tur.Kisilik == AvKisilik.Ejder ? Ayarlar.Altin : Ayarlar.Nitro;
                    sc.a = (1f - su) * 0.82f;
                    _sokMat.SetColor("_Renk", sc);
                }
            }

            // Nişan halkası: beyazdan altına döndüğü an mükemmel atış anıdır
            bool halka = nisanda && Av.Durum == AvDurumu.Var;
            if (_halka.gameObject.activeSelf != halka) _halka.gameObject.SetActive(halka);
            if (halka)
            {
                _halka.SetPositionAndRotation(Merkez, Quaternion.LookRotation(Merkez - k));
                float h = Av.Halka; bool tam = h < Ayarlar.HalkaMukemmel;
                _halka.localScale = Vector3.one * (Mathf.Lerp(0.17f, 0.40f, h) * (hBoy / 0.11f));
                Color hc = tam ? Ayarlar.Altin : Color.white;
                hc.a = (tam ? 0.95f : 0.62f) * Mathf.Clamp01((1f - h) * 8f);
                _halkaMat.SetColor("_Renk", hc);
            }
        }

        static Color HabitatRenk(AvKisilik k) => k switch
        {
            AvKisilik.Uysal => Ayarlar.Renk(0x009E73),    // Okabe-Ito Bluish Green
            AvKisilik.Cevik => Ayarlar.Renk(0xE69F00),    // Okabe-Ito Orange
            AvKisilik.Kalkanli => Ayarlar.Renk(0x56B4E9), // Okabe-Ito Sky Blue
            _ => Ayarlar.Renk(0xF0E442),                  // Okabe-Ito Gold/Yellow
        };

        static Texture2D HabitatDokusu(AvKisilik k)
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
                    float a = 0f;
                    if (k == AvKisilik.Uysal)
                    {
                        a = Mathf.Clamp01(1f - Mathf.Abs(r - 0.80f) / 0.08f) * 0.85f;
                    }
                    else if (k == AvKisilik.Cevik)
                    {
                        float seg = Mathf.Sin(ang * 4f) > -0.15f ? 1f : 0f;
                        a = Mathf.Clamp01(1f - Mathf.Abs(r - 0.82f) / 0.09f) * seg * 0.9f;
                    }
                    else if (k == AvKisilik.Kalkanli)
                    {
                        float h1 = Mathf.Clamp01(1f - Mathf.Abs(r - 0.88f) / 0.07f);
                        float h2 = Mathf.Clamp01(1f - Mathf.Abs(r - 0.64f) / 0.06f) * (Mathf.Sin(ang * 6f) > 0f ? 1f : 0.25f);
                        a = Mathf.Max(h1, h2) * 0.9f;
                    }
                    else
                    {
                        float h = Mathf.Clamp01(1f - Mathf.Abs(r - 0.78f) / 0.09f);
                        float isin = Mathf.Clamp01(Mathf.Pow(Mathf.Max(0f, Mathf.Cos(ang * 8f)), 6f)) * Mathf.Clamp01(1f - Mathf.Abs(r - 0.65f) / 0.30f);
                        a = Mathf.Clamp01(h + isin * 0.85f);
                    }
                    t.SetPixel(x, y, new Color(1f, 1f, 1f, a));
                }
            }
            t.Apply();
            return t;
        }
    }
}
