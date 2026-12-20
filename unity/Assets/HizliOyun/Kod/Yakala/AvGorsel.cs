using UnityEngine;

namespace HizliOyun
{
    /// <summary>
    /// Safari yaratık görseli:
    /// - 3B model, kişiliğe özel dönen AR zemin habitat halkası (Okabe-Ito uyumlu yüksek kontrast)
    /// - Hacim koruyan Squash & Stretch + kalkan kırılma / yakalamada nesne-içi kısa donma ve beyaz flaş
    /// - Çift sarmallı 3B Bezier kristal kement ışını (Govde vericisinden yaratığa)
    /// - Yakalanma anında sallanan kristal kapsül
    /// </summary>
    public sealed class AvGorsel : MonoBehaviour
    {
        public Av Av;
        YaratikModeli _model;
        Transform _golge, _habitat, _halka, _kalkan, _kalkanHalka1, _kalkanHalka2, _kapsul, _enerjiKure, _ejderTac, _ejderSutun, _sokHalka;
        Material _halkaMat, _habitatMat, _kalkanMat, _kementMat, _helisMat, _helis2Mat, _enerjiKureMat, _sokMat;
        LineRenderer _kement, _kementHelis, _kementHelis2;
        float _ezil, _ezilHiz, _flas, _donmaSure, _sokYas = 0f;
        static Texture2D _halkaDoku, _ejderSutunDoku;
        static readonly Texture2D[] _habitatDokulari = new Texture2D[4];
        static Mesh _dik, _yatay, _teknikHalkaMesh, _sokMesh, _ejderSutunMesh;
        static readonly Vector3[] _egri = new Vector3[18], _helis = new Vector3[24], _helis2 = new Vector3[24];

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

            // Yakalama ilerleme halkası
            g._halkaMat = new Material(v.parcacik) { renderQueue = 3020 };
            g._halkaMat.SetTexture("_BaseMap", _halkaDoku);
            g._halkaMat.SetColor("_Renk", Ayarlar.Nitro);
            g._halka = Bicim.Nesne("KementHalka", g.transform, _dik, g._halkaMat).transform;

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

            // Yakalanma anında büyüyüp sıkışan saydam enerji küresi
            g._enerjiKureMat = new Material(v.hayalet);
            g._enerjiKureMat.SetColor("_Renk", Ayarlar.Nitro);
            g._enerjiKureMat.SetFloat("_Alfa", 0.0f);
            var ek = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            Destroy(ek.GetComponent<Collider>());
            ek.transform.SetParent(g.transform, false);
            ek.transform.localScale = Vector3.one * (boy * 1.55f);
            ek.GetComponent<Renderer>().sharedMaterial = g._enerjiKureMat;
            g._enerjiKure = ek.transform;
            g._enerjiKure.gameObject.SetActive(false);

            // Turkuaz-Altın Kristal Yakalama Kapsülü
            g._kapsul = new GameObject("KristalKapsul").transform;
            g._kapsul.SetParent(g.transform, false);
            PistAgi.Parca(g._kapsul, PrimitiveType.Sphere, v, Ayarlar.Nitro, null, Vector3.zero, Vector3.one * 0.082f);
            Bicim.Nesne("AltinKusak", g._kapsul, Bicim.Dondur(new[] { new Vector2(0.040f, -0.009f), new Vector2(0.044f, -0.009f), new Vector2(0.044f, 0.009f), new Vector2(0.040f, 0.009f) }, 24), Bicim.Toon(v, Ayarlar.Altin));
            g._kapsul.gameObject.SetActive(false);

            // Üçlü sarmallı 3B Bezier Kristal Kement Işını
            g._kementMat = new Material(v.parcacik) { renderQueue = 3030 };
            g._kementMat.SetColor("_Renk", Ayarlar.Nitro);
            var lrGo = new GameObject("KementIsin");
            lrGo.transform.SetParent(g.transform, false);
            g._kement = lrGo.AddComponent<LineRenderer>();
            g._kement.useWorldSpace = true;
            g._kement.positionCount = _egri.Length;
            g._kement.startWidth = 0.0055f;
            g._kement.endWidth = 0.010f;
            g._kement.material = g._kementMat;
            g._kement.enabled = false;

            g._helisMat = new Material(v.parcacik) { renderQueue = 3031 };
            g._helisMat.SetColor("_Renk", Color.white);
            var hGo = new GameObject("KementHelis");
            hGo.transform.SetParent(g.transform, false);
            g._kementHelis = hGo.AddComponent<LineRenderer>();
            g._kementHelis.useWorldSpace = true;
            g._kementHelis.positionCount = _helis.Length;
            g._kementHelis.startWidth = 0.0028f;
            g._kementHelis.endWidth = 0.0046f;
            g._kementHelis.material = g._helisMat;
            g._kementHelis.enabled = false;

            g._helis2Mat = new Material(v.parcacik) { renderQueue = 3032 };
            g._helis2Mat.SetColor("_Renk", Ayarlar.Altin);
            var hGo2 = new GameObject("KementHelis2");
            hGo2.transform.SetParent(g.transform, false);
            g._kementHelis2 = hGo2.AddComponent<LineRenderer>();
            g._kementHelis2.useWorldSpace = true;
            g._kementHelis2.positionCount = _helis2.Length;
            g._kementHelis2.startWidth = 0.0024f;
            g._kementHelis2.endWidth = 0.0042f;
            g._kementHelis2.material = g._helis2Mat;
            g._kementHelis2.enabled = false;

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

        public void Guncelle(Camera kam, Vector3 vericiYer, float dt)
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
                    boy = 1f - Mathf.Clamp01(Av.DurumYasi / 0.22f);
                    break;
                case AvDurumu.Gidiyor:
                    boy = 1f - Mathf.Clamp01(Av.DurumYasi / 0.35f);
                    break;
            }
            if (Av.Kementte) boy *= 1f + 0.08f * Mathf.Sin(Time.time * 28f);
            float sY = 1f + _ezil;
            float sXZ = 1f / Mathf.Sqrt(Mathf.Max(0.55f, sY));
            transform.position = new Vector3(Av.Yer.x, 0f, Av.Yer.y);
            _model.transform.localPosition = new Vector3(0f, y, 0f);
            _model.transform.localScale = new Vector3(sXZ, sY, sXZ) * Mathf.Max(0.001f, boy);

            foreach (var r in _model.GetComponentsInChildren<Renderer>()) r.sharedMaterial.SetFloat("_Parlama", _flas * 0.85f);

            float yuz = Av.Tur.Kisilik == AvKisilik.Ejder ? Av.EjderAci * Mathf.Rad2Deg + 90f : Mathf.Atan2(k.x - Av.Yer.x, k.z - Av.Yer.y) * Mathf.Rad2Deg;
            float salinZ = Av.Kementte ? Mathf.Sin(Time.time * 32f) * 14f : Mathf.Sin(Time.time * 3.8f + Av.Faz) * 4f;
            float ziplama = !Av.Tur.Ucar && !Av.Kementte && Av.Durum == AvDurumu.Var ? Mathf.Abs(Mathf.Sin(Time.time * (Av.Tur.Kisilik == AvKisilik.Cevik ? 8.5f : 5.2f) + Av.Faz)) * (Av.Tur.Kisilik == AvKisilik.Cevik ? 0.032f : 0.018f) : 0f;
            _model.transform.localPosition = new Vector3(0f, y + ziplama, 0f);
            _model.transform.rotation = Quaternion.Slerp(_model.transform.rotation, Quaternion.Euler(0f, yuz, salinZ), 1f - Mathf.Exp(-dt / 0.10f));
            int canliDilim = Mathf.FloorToInt((Av.Yas + Av.Faz) / 2.2f) % 3;
            string klip = Av.Kementte || Av.SersemSure > 0f ? "HitRecieve"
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
                    float nb = 1f + (Av.Kementte ? 0.12f * Mathf.Sin(Time.time * 18f) : 0.05f * Mathf.Sin(Time.time * 3f + Av.Faz));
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

            // İlerleme halkası
            bool halka = Av.Durum == AvDurumu.Var && (Av.Kementte || Av.Yakalama01 > 0.02f || Av.Kalkanli || Av.SersemSure > 0f);
            _halka.gameObject.SetActive(halka);
            if (halka)
            {
                _halka.SetPositionAndRotation(Merkez, Quaternion.LookRotation(Merkez - k));
                float r = Mathf.Lerp(0.36f, 0.19f, Av.Yakalama01);
                _halka.localScale = Vector3.one * r;
                Color hc = Av.Yakalama01 > 0.65f ? Ayarlar.Altin : Av.Kalkanli ? Ayarlar.Nitro : Av.SersemSure > 0f ? Ayarlar.RakipRengi : Color.white;
                hc.a = Av.Kementte ? 0.78f : 0.42f;
                _halkaMat.SetColor("_Renk", hc);
            }

            // Üçlü sarmallı 3B Bezier Kristal Kement Işını + şişip sıkışan enerji küresi
            bool kementCiz = Av.Durum == AvDurumu.Var && Av.Kementte;
            _kement.enabled = kementCiz;
            _kementHelis.enabled = kementCiz;
            _kementHelis2.enabled = kementCiz;
            if (_enerjiKure != null)
            {
                if (_enerjiKure.gameObject.activeSelf != kementCiz) _enerjiKure.gameObject.SetActive(kementCiz);
                if (kementCiz)
                {
                    float bazBoy = Av.Tur.Kisilik == AvKisilik.Ejder ? Ayarlar.YaratikBoyu * 1.45f : Av.Tur.Kisilik == AvKisilik.Kalkanli ? Ayarlar.YaratikBoyu * 1.18f : Ayarlar.YaratikBoyu;
                    float nabizK = 1f + Mathf.Lerp(0.08f, 0.22f, Av.Yakalama01) * Mathf.Sin(Time.time * Mathf.Lerp(10f, 28f, Av.Yakalama01));
                    float sikis = Mathf.Lerp(1.75f, 1.12f, Av.Yakalama01);
                    _enerjiKure.position = Merkez;
                    _enerjiKure.localScale = Vector3.one * (bazBoy * sikis * nabizK);
                    Color ekc = Color.Lerp(Ayarlar.Nitro, Ayarlar.Altin, Av.Yakalama01);
                    _enerjiKureMat.SetColor("_Renk", ekc);
                    _enerjiKureMat.SetFloat("_Alfa", Mathf.Lerp(0.28f, 0.62f, Av.Yakalama01));
                }
            }
            if (kementCiz)
            {
                Vector3 hedefUc = Merkez + Vector3.down * 0.035f;
                Vector3 orta = Vector3.Lerp(vericiYer, hedefUc, 0.5f);
                float dalga = Mathf.Sin(Time.time * 24f) * 0.042f;
                orta += kam.transform.right * dalga + Vector3.up * (0.055f + Mathf.Cos(Time.time * 18f) * 0.028f);
                for (int i = 0; i < _egri.Length; i++)
                {
                    float t = i / (float)(_egri.Length - 1);
                    float it = 1f - t;
                    _egri[i] = it * it * vericiYer + 2f * it * t * orta + t * t * hedefUc;
                }
                _kement.SetPositions(_egri);

                Vector3 eksen = (hedefUc - vericiYer).normalized;
                Vector3 sag = Vector3.Cross(eksen, Vector3.up).normalized;
                if (sag.sqrMagnitude < 0.01f) sag = kam.transform.right;
                Vector3 yukari = Vector3.Cross(sag, eksen).normalized;
                for (int i = 0; i < _helis.Length; i++)
                {
                    float t = i / (float)(_helis.Length - 1);
                    float it = 1f - t;
                    Vector3 omurga = it * it * vericiYer + 2f * it * t * orta + t * t * hedefUc;
                    float aci = t * Mathf.PI * 6f - Time.time * 14f;
                    float cap = Mathf.Sin(t * Mathf.PI) * 0.032f;
                    _helis[i] = omurga + (sag * Mathf.Cos(aci) + yukari * Mathf.Sin(aci)) * cap;
                    float aci2 = -t * Mathf.PI * 7f + Time.time * 18f;
                    float cap2 = Mathf.Sin(t * Mathf.PI) * 0.044f;
                    _helis2[i] = omurga + (sag * Mathf.Cos(aci2) + yukari * Mathf.Sin(aci2)) * cap2;
                }
                _kementHelis.SetPositions(_helis);
                _kementHelis2.SetPositions(_helis2);

                float nabiz = 0.90f + 0.16f * Mathf.Sin(Time.time * 22f);
                _kement.startWidth = 0.0055f * nabiz;
                _kement.endWidth = 0.010f * nabiz;
                Color kc = Av.Yakalama01 > 0.65f ? Ayarlar.Altin : Ayarlar.Nitro;
                kc.a = 0.84f;
                _kementMat.SetColor("_Renk", kc);
                Color hc2 = Color.Lerp(Color.white, Ayarlar.Altin, Av.Yakalama01);
                hc2.a = 0.78f;
                _helisMat.SetColor("_Renk", hc2);
                Color hc3 = Ayarlar.Altin;
                hc3.a = 0.72f + 0.2f * Mathf.Sin(Time.time * 20f);
                _helis2Mat.SetColor("_Renk", hc3);
            }

            // Yakalanma anında kristal kapsül sallanır
            bool kapsul = Av.Durum == AvDurumu.Yakalandi;
            _kapsul.gameObject.SetActive(kapsul);
            if (kapsul)
            {
                u = Av.DurumYasi;
                _kapsul.position = new Vector3(Av.Yer.x, Mathf.Max(0.045f, Merkez.y - u * u * 2.2f), Av.Yer.y);
                _kapsul.localRotation = Quaternion.Euler(0f, yuz, Mathf.Sin(Mathf.Clamp01((u - 0.12f) / 0.4f) * Mathf.PI * 4f) * 20f);
                _kapsul.localScale = Vector3.one * Mathf.Clamp01((0.65f - u) / 0.12f);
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
