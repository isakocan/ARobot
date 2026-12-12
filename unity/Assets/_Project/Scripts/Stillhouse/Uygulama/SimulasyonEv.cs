using System;
using System.Collections.Generic;
using ARaki.AR;
using ARaki.Net;
using Unity.Collections;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace ARaki.Stillhouse
{
    /// <summary>
    /// Gerçek robot hattının birebir 3B Simülasyon Evi (y = 0 dünya düzlemi):
    /// - Duvarlarda gerçek 18x18 cm ArUco işaretleri (ID 0 Kapı, ID 1..2 Sinyal Kuleleri) fiziksel olarak asılıdır.
    /// - Robot bunları 360° görüş hattında (duvar örtmesi dâhil) görüp gerçek ArucoKonumlayici'ye gözlem yollar.
    /// - Ayrı bir fiziksel ev kamerası (yalnız ev katmanı 29, AR objesiz) canlı MiDaS derinlik modelini ve GorselOdometri'yi besler:
    ///   böylece derinlik örtmesi, ön engel freni ve açık zemin kontrolü gerçek robottakiyle birebir çalışır!
    /// </summary>
    public sealed class SimulasyonEv : MonoBehaviour
    {
        public const int EvKatmani = 29;

        public readonly struct DuvarAruco
        {
            public readonly int Id;
            public readonly string Ad;
            public readonly float X, Z, AciRad;
            public readonly bool Kapi;

            public DuvarAruco(int id, string ad, float x, float z, float aciDeg, bool kapi)
            {
                Id = id; Ad = ad; X = x; Z = z; AciRad = aciDeg * Mathf.Deg2Rad; Kapi = kapi;
            }
        }

        // ID 0 (Kapı) tam (0, 0, açı=0) başlangıç referansı — ArucoKonumlayici ile birebir!
        public static readonly DuvarAruco[] DuvarIsaretleri =
        {
            new DuvarAruco(0, "Kapı",             0.00f,  0.00f,    0f, true),
            new DuvarAruco(1, "Sinyal Kulesi #1", 2.25f,  2.15f, -135f, false),
            new DuvarAruco(2, "Sinyal Kulesi #2", -1.95f, 4.35f,   45f, false),
        };

        readonly List<Rect> _engeller = new List<Rect>();
        readonly List<Rect> _duvarGorusEngeli = new List<Rect>();
        Light _farIsik, _salonIsik, _arkaIsik;
        Transform _kam;

        // Gerçek MiDaS + Görsel Odometri beslemesi için yalnız fiziksel evi gören kamera (AR objelerini görmez)
        Camera _derinlikKam;
        RenderTexture _derinlikRt, _voRt;
        MidasDerinlik _midas;
        bool _voOkuyor;
        float _sonMidasZaman = -1f;
        public Action<NativeArray<byte>, float> VoKaresiGeldi;

        const float MinX = -2.80f, MaxX = 2.80f, MinZ = 0.24f, MaxZ = 4.95f;
        const float RobotYaricap = 0.24f;

        public void Kur(StillhouseVarliklar v, Camera anaKamera, MidasDerinlik midas)
        {
            _kam = anaKamera != null ? anaKamera.transform : null;
            _midas = midas;
            var lit = v != null && v.lit != null ? v.lit : Shader.Find("Universal Render Pipeline/Lit");
            var unlit = Shader.Find("Universal Render Pipeline/Unlit") ?? lit;

            Material Mat(Color c, float p = 0.14f, float m = 0f)
            {
                var mat = new Material(lit);
                mat.SetColor("_BaseColor", c);
                mat.SetFloat("_Smoothness", p);
                mat.SetFloat("_Metallic", m);
                return mat;
            }

            var zemin = Mat(new Color(0.16f, 0.13f, 0.10f), 0.22f);
            var hali = Mat(new Color(0.24f, 0.14f, 0.12f), 0.05f);
            var duvar = Mat(new Color(0.18f, 0.21f, 0.19f), 0.08f);
            var tavan = Mat(new Color(0.12f, 0.13f, 0.13f), 0.05f);
            var ahsap = Mat(new Color(0.22f, 0.15f, 0.10f), 0.28f);
            var koltuk = Mat(new Color(0.18f, 0.16f, 0.18f), 0.10f);
            var supurgelik = Mat(new Color(0.10f, 0.08f, 0.07f), 0.22f);
            var pirinc = Mat(new Color(0.65f, 0.50f, 0.26f), 0.55f, 0.65f);

            // Zemin ve tavan (6.2m x 5.6m, Güney duvarı tam z = -0.06 -> ID 0 Kapı (0, 0) üstünde!)
            Kutu("Zemin", new Vector3(0f, -0.05f, 2.55f), new Vector3(6.2f, 0.1f, 5.6f), zemin);
            Kutu("Tavan", new Vector3(0f, 2.65f, 2.55f), new Vector3(6.2f, 0.1f, 5.6f), tavan);

            // Dış duvarlar
            Kutu("DuvarGuney", new Vector3(0f, 1.3f, -0.08f), new Vector3(6.2f, 2.7f, 0.12f), duvar);
            Kutu("DuvarKuzey", new Vector3(0f, 1.3f, 5.30f), new Vector3(6.2f, 2.7f, 0.12f), duvar);
            Kutu("DuvarBati",  new Vector3(-3.08f, 1.3f, 2.60f), new Vector3(0.12f, 2.7f, 5.6f), duvar);
            Kutu("DuvarDogu",  new Vector3(3.08f, 1.3f, 2.60f), new Vector3(0.12f, 2.7f, 5.6f), duvar);

            // Süpürgelikler
            Kutu("SupGuney", new Vector3(0f, 0.06f, -0.01f), new Vector3(6.0f, 0.12f, 0.03f), supurgelik);
            Kutu("SupKuzey", new Vector3(0f, 0.06f, 5.23f), new Vector3(6.0f, 0.12f, 0.03f), supurgelik);
            Kutu("SupBati",  new Vector3(-3.01f, 0.06f, 2.60f), new Vector3(0.03f, 0.12f, 5.4f), supurgelik);
            Kutu("SupDogu",  new Vector3(3.01f, 0.06f, 2.60f), new Vector3(0.03f, 0.12f, 5.4f), supurgelik);

            // Ara bölme duvarı (z = 2.95, ortada 1.60m genişliğinde açık geçiş kapısı!)
            DuvarEngel("BolmeSol", new Vector3(-1.95f, 1.3f, 2.95f), new Vector3(2.30f, 2.7f, 0.14f), duvar);
            DuvarEngel("BolmeSag", new Vector3(1.95f, 1.3f, 2.95f), new Vector3(2.30f, 2.7f, 0.14f), duvar);
            Kutu("KapiUstu", new Vector3(0f, 2.25f, 2.95f), new Vector3(1.62f, 0.80f, 0.16f), duvar);
            Kutu("PervazSol", new Vector3(-0.80f, 0.95f, 2.95f), new Vector3(0.06f, 1.90f, 0.18f), supurgelik);
            Kutu("PervazSag", new Vector3(0.80f, 0.95f, 2.95f), new Vector3(0.06f, 1.90f, 0.18f), supurgelik);

            // Salon dekorları
            Kutu("SalonHali", new Vector3(0f, 0.004f, 1.45f), new Vector3(2.2f, 0.008f, 1.5f), hali);
            Mobilya("Koltuk", new Vector3(-2.35f, 0.34f, 1.45f), new Vector3(0.85f, 0.68f, 1.85f), koltuk);
            Mobilya("Sehpa",  new Vector3(-1.15f, 0.19f, 1.45f), new Vector3(0.55f, 0.38f, 0.92f), ahsap);
            Mobilya("Dolap",  new Vector3(2.55f, 0.52f, 0.70f), new Vector3(0.58f, 1.04f, 1.15f), ahsap);

            // Arka oda dekorları
            Kutu("ArkaHali", new Vector3(0.2f, 0.004f, 4.10f), new Vector3(2.0f, 0.008f, 1.4f), Mat(new Color(0.15f, 0.19f, 0.18f), 0.06f));
            Mobilya("ArkaMasa", new Vector3(2.15f, 0.38f, 4.40f), new Vector3(1.10f, 0.76f, 0.65f), ahsap);
            Mobilya("Kitaplik", new Vector3(-2.65f, 0.78f, 3.60f), new Vector3(0.45f, 1.56f, 1.05f), ahsap);
            Kutu("LambaDirek", new Vector3(2.45f, 0.72f, 4.80f), new Vector3(0.04f, 1.44f, 0.04f), pirinc);

            // Gerçek 18x18 cm duvar ArUco kâğıtları (AR kulesi kilitlenmeden önce duvarda birebir görünür!)
            foreach (var isr in DuvarIsaretleri)
                ArucoKagidiKoy(isr, unlit);

            // Loş ev ışıkları (gerilimde ve yaratık varlığında hafifçe tepki verir)
            _salonIsik = Isik("SalonLoş", new Vector3(0f, 2.35f, 1.45f), new Color(0.56f, 0.63f, 0.70f), 1.15f, 7.2f);
            _arkaIsik = Isik("ArkaOdaLoş", new Vector3(0f, 2.35f, 4.15f), new Color(0.62f, 0.54f, 0.45f), 0.98f, 6.8f);
            Isik("KapiLoş", new Vector3(0f, 1.1f, 0.45f), new Color(0.45f, 0.66f, 0.85f), 0.78f, 3.0f);

            // Robotun canlı SpotLight farı
            var farGo = new GameObject("SimulasyonFar");
            farGo.transform.SetParent(transform, false);
            _farIsik = farGo.AddComponent<Light>();
            _farIsik.type = LightType.Spot;
            _farIsik.color = new Color(1f, 0.90f, 0.72f);
            _farIsik.intensity = 5.5f;
            _farIsik.range = 9.5f;
            _farIsik.spotAngle = 68f;
            _farIsik.innerSpotAngle = 36f;
            _farIsik.shadows = LightShadows.None;

            // MiDaS derinlik + Görsel Odometri için yalnız fiziksel evi (katman 29) gören gizli kamera
            DerinlikKamerasiKur();

            gameObject.SetActive(false);
        }

        void DerinlikKamerasiKur()
        {
            _derinlikRt = new RenderTexture(320, 192, 16, RenderTextureFormat.ARGB32)
            {
                name = "SimEvDerinlik",
                filterMode = FilterMode.Bilinear,
                wrapMode = TextureWrapMode.Clamp,
            };
            _derinlikRt.Create();
            _voRt = new RenderTexture(GorselOdometri.Gen, GorselOdometri.Yuk, 0, RenderTextureFormat.ARGB32)
            {
                name = "SimEvVo",
                filterMode = FilterMode.Bilinear,
                wrapMode = TextureWrapMode.Clamp,
            };
            _voRt.Create();

            var go = new GameObject("SimDerinlikKamera");
            go.transform.SetParent(transform, false);
            _derinlikKam = go.AddComponent<Camera>();
            _derinlikKam.cullingMask = 1 << EvKatmani;
            _derinlikKam.clearFlags = CameraClearFlags.SolidColor;
            _derinlikKam.backgroundColor = new Color(0.03f, 0.04f, 0.05f, 1f);
            _derinlikKam.nearClipPlane = 0.05f;
            _derinlikKam.farClipPlane = 18f;
            _derinlikKam.depth = -12f;
            _derinlikKam.targetTexture = _derinlikRt;
            _derinlikKam.aspect = 320f / 192f;
            _derinlikKam.fieldOfView = 2f * Mathf.Atan(Mathf.Tan(CanliOnKamera.YatayFov * 0.5f * Mathf.Deg2Rad) * 192f / 320f) * Mathf.Rad2Deg;
            var urp = go.AddComponent<UniversalAdditionalCameraData>();
            urp.renderPostProcessing = false;
            urp.renderShadows = false;
            urp.requiresDepthOption = CameraOverrideOption.Off;
            urp.requiresColorOption = CameraOverrideOption.Off;
        }

        public void DerinlikVeVoGuncelle(Vector2 gercekKonum, float gercekYawDeg, float bakisYaw, float bakisPitch)
        {
            if (_derinlikKam == null) return;
            // Gerçek robotun ön kamerası gibi fiziksel evi görür (AR objelerini görmez -> MiDaS gerçek derinlik çıkarır!)
            _derinlikKam.transform.SetPositionAndRotation(
                new Vector3(gercekKonum.x, CanliOnKamera.KameraYukseklik, gercekKonum.y),
                Quaternion.Euler(CanliOnKamera.Egim + bakisPitch, gercekYawDeg + bakisYaw, 0f));

            float simdi = Time.unscaledTime;
            if (_midas != null && _midas.Hazir && !_midas.Mesgul && Mathf.Abs(bakisYaw) < 22f && Mathf.Abs(bakisPitch) < 16f && simdi - _sonMidasZaman > 0.09f)
            {
                _sonMidasZaman = simdi;
                _midas.Isle(_derinlikRt);
            }

            if (!_voOkuyor && VoKaresiGeldi != null && _voRt != null && _voRt.IsCreated())
            {
                Graphics.Blit(_derinlikRt, _voRt);
                float bYaw = bakisYaw;
                _voOkuyor = true;
                AsyncGPUReadback.Request(_voRt, 0, TextureFormat.RGBA32, istek =>
                {
                    _voOkuyor = false;
                    if (istek.hasError) return;
                    VoKaresiGeldi?.Invoke(istek.GetData<byte>(), bYaw);
                });
            }
        }

        /// <summary>
        /// Gerçek 360° ArUco kamerası simülasyonu: duvar örtmesi, yön açısı ve mesafe sınırını uygulayarak
        /// ArucoKonumlayici'nin beklediği gerçek RobotStatus gözlem paketini üretir.
        /// </summary>
        public RobotStatus GozlemUret(Vector2 gercekKonum, float gercekYawDeg, bool duruyor, int kareNo, System.Random rng)
        {
            float theta = gercekYawDeg * Mathf.Deg2Rad;
            float ct = Mathf.Cos(theta), stt = Mathf.Sin(theta);
            var gozlemler = new List<RobotStatus.ArucoGozlem>();

            foreach (var m in DuvarIsaretleri)
            {
                float dx = m.X - gercekKonum.x;
                float dz = m.Z - gercekKonum.y;
                float mesafe = Mathf.Sqrt(dx * dx + dz * dz);
                if (mesafe < 0.25f || mesafe > 5.2f) continue;

                // İşaretin ön yüzü robota dönük mü? (arka yüzünden okunamaz)
                var mNorm = new Vector2(Mathf.Sin(m.AciRad), Mathf.Cos(m.AciRad));
                var isarettenRobota = new Vector2(gercekKonum.x - m.X, gercekKonum.y - m.Z) / mesafe;
                float yuzDot = Vector2.Dot(mNorm, isarettenRobota);
                if (yuzDot < 0.18f) continue;

                // Bölme duvarı görüşü kapatıyor mu?
                if (!GoruyorMu(gercekKonum, new Vector2(m.X, m.Z))) continue;

                // Gerçekçi hafif sensör gürültüsü (dururken ~0.5 cm, hareketliyken ~1.2 cm)
                float g = duruyor ? 0.005f : 0.012f;
                float nX = ((float)rng.NextDouble() - 0.5f) * 2f * g;
                float nZ = ((float)rng.NextDouble() - 0.5f) * 2f * g;
                float nA = ((float)rng.NextDouble() - 0.5f) * (duruyor ? 0.008f : 0.018f);

                float gx = (dx * ct - dz * stt) + nX;
                float gz = (dx * stt + dz * ct) + nZ;
                float gaci = m.AciRad - theta + nA;
                while (gaci > Mathf.PI) gaci -= 2f * Mathf.PI;
                while (gaci < -Mathf.PI) gaci += 2f * Mathf.PI;

                float kenarPx = Mathf.Clamp(92f / Mathf.Max(0.3f, mesafe), 16f, 220f);
                gozlemler.Add(new RobotStatus.ArucoGozlem
                {
                    id = m.Id,
                    x = gx,
                    z = gz,
                    aci = gaci,
                    mesafe = mesafe,
                    kenar_px = kenarPx,
                    belirsiz = mesafe > 2.85f || yuzDot < 0.30f,
                });
            }

            return new RobotStatus
            {
                motor = new RobotStatus.Motor { sol = duruyor ? 0 : 80, sag = duruyor ? 0 : 80 },
                algilama = new RobotStatus.AlgilamaDurumu
                {
                    aruco = gozlemler.ToArray(),
                    aruco_kare = kareNo,
                    aruco_yas_ms = 20,
                },
            };
        }

        bool GoruyorMu(Vector2 a, Vector2 b)
        {
            for (int i = 0; i < _duvarGorusEngeli.Count; i++)
                if (DogruDikdortgenKeser(a, b, _duvarGorusEngeli[i])) return false;
            return true;
        }

        static bool DogruDikdortgenKeser(Vector2 a, Vector2 b, Rect r)
        {
            float t0 = 0f, t1 = 1f;
            Vector2 d = b - a;
            bool Kes(float p, float q)
            {
                if (Mathf.Abs(p) < 1e-6f) return q >= 0f;
                float t = q / p;
                if (p < 0f) { if (t > t1) return false; if (t > t0) t0 = t; }
                else { if (t < t0) return false; if (t < t1) t1 = t; }
                return true;
            }
            return Kes(-d.x, a.x - r.xMin) && Kes(d.x, r.xMax - a.x) && Kes(-d.y, a.y - r.yMin) && Kes(d.y, r.yMax - a.y);
        }

        void ArucoKagidiKoy(DuvarAruco m, Shader unlit)
        {
            var tex = ArucoDokuUret(m.Id);
            var mat = new Material(unlit);
            mat.SetTexture("_BaseMap", tex);
            mat.SetColor("_BaseColor", Color.white);
            var g = Ilkel.Yap(PrimitiveType.Quad, $"DuvarAruco_{m.Id}", transform);
            g.layer = EvKatmani;
            var n = new Vector2(Mathf.Sin(m.AciRad), Mathf.Cos(m.AciRad));
            // 18x18 cm gerçek ArUco kâğıdı (+ beyaz kenar = 22 cm) duvardan 1.5 cm önde
            g.transform.localPosition = new Vector3(m.X + n.x * 0.015f, 0.24f, m.Z + n.y * 0.015f);
            g.transform.localRotation = Quaternion.LookRotation(new Vector3(-n.x, 0f, -n.y), Vector3.up);
            g.transform.localScale = new Vector3(0.22f, 0.22f, 1f);
            var r = g.GetComponent<Renderer>();
            r.sharedMaterial = mat;
            r.shadowCastingMode = ShadowCastingMode.Off;
            r.receiveShadows = false;
        }

        static Texture2D ArucoDokuUret(int id)
        {
            // Gerçek 4x4 ArUco yüksek kontrastlı ikili matris + siyah çerçeve + beyaz kâğıt kenarı (8x8 hücre)
            int[,] desen = id switch
            {
                0 => new[,] { { 1, 0, 1, 1 }, { 0, 1, 0, 1 }, { 0, 0, 1, 1 }, { 0, 0, 1, 0 } },
                1 => new[,] { { 0, 0, 0, 0 }, { 1, 1, 1, 1 }, { 1, 0, 0, 1 }, { 1, 0, 1, 0 } },
                _ => new[,] { { 0, 0, 1, 1 }, { 0, 0, 1, 1 }, { 0, 0, 1, 0 }, { 1, 1, 0, 1 } },
            };
            const int N = 128;
            var t = new Texture2D(N, N, TextureFormat.RGBA32, false) { filterMode = FilterMode.Point, wrapMode = TextureWrapMode.Clamp };
            var px = new Color[N * N];
            for (int y = 0; y < N; y++)
                for (int x = 0; x < N; x++)
                {
                    int cx = x * 8 / N;
                    int cy = 7 - (y * 8 / N);
                    bool beyaz;
                    if (cx == 0 || cx == 7 || cy == 0 || cy == 7) beyaz = true;         // beyaz kâğıt kenarı
                    else if (cx == 1 || cx == 6 || cy == 1 || cy == 6) beyaz = false;   // siyah ArUco çerçevesi
                    else beyaz = desen[cy - 2, cx - 2] == 1;
                    px[y * N + x] = beyaz ? new Color(0.92f, 0.91f, 0.88f) : new Color(0.05f, 0.05f, 0.06f);
                }
            t.SetPixels(px);
            t.Apply();
            return t;
        }

        public void FarGuncelle(bool acik, bool gucluFar, float titreme01 = 0f, Color? ortamTon = null, float sisYogunluk = 0.22f, float tehlike01 = 0f)
        {
            if (_farIsik == null || _kam == null) return;
            _farIsik.enabled = acik;
            float baz = gucluFar ? 8.4f : 5.6f;
            float tit = titreme01 > 0.02f
                ? Mathf.Lerp(1f, Mathf.PerlinNoise(Time.unscaledTime * 22f, 3.7f) > 0.32f ? 0.92f : 0.18f, titreme01)
                : 1f;
            _farIsik.intensity = baz * tit;
            _farIsik.range = gucluFar ? 13.5f : 9.2f;
            _farIsik.transform.SetPositionAndRotation(_kam.position + _kam.forward * 0.06f, _kam.rotation);

            // Karanlık atmosfer sisi ve gerilimde hafifçe kısılıp soğuyan oda ışıkları
            RenderSettings.fog = true;
            RenderSettings.fogMode = FogMode.ExponentialSquared;
            Color hedefSis = ortamTon ?? new Color(0.028f, 0.036f, 0.044f, 1f);
            RenderSettings.fogColor = Color.Lerp(RenderSettings.fogColor, hedefSis, 1f - Mathf.Exp(-3f * Time.unscaledDeltaTime));
            RenderSettings.fogDensity = Mathf.Lerp(RenderSettings.fogDensity, Mathf.Clamp(sisYogunluk, 0.14f, 0.44f), 1f - Mathf.Exp(-3f * Time.unscaledDeltaTime));
            float odaKisma = Mathf.Lerp(1f, 0.58f, Mathf.Clamp01(tehlike01));
            float odaTit = titreme01 > 0.35f ? Mathf.Lerp(1f, tit, 0.45f) : 1f;
            if (_salonIsik != null) _salonIsik.intensity = 1.15f * odaKisma * odaTit;
            if (_arkaIsik != null) _arkaIsik.intensity = 0.98f * odaKisma * odaTit;
        }

        void OnDisable()
        {
            RenderSettings.fog = false;
        }

        public Vector2 CarpismaCoz(Vector2 eski, Vector2 hedef)
        {
            var p = new Vector2(Mathf.Clamp(hedef.x, MinX, MaxX), Mathf.Clamp(hedef.y, MinZ, MaxZ));
            if (!EngeldeMi(p)) return p;
            var px = new Vector2(p.x, eski.y);
            if (!EngeldeMi(px)) return px;
            var pz = new Vector2(eski.x, p.y);
            if (!EngeldeMi(pz)) return pz;
            return eski;
        }

        public bool AcikZeminMi(Vector2 p)
        {
            if (p.x < MinX + 0.1f || p.x > MaxX - 0.1f || p.y < MinZ + 0.1f || p.y > MaxZ - 0.1f) return false;
            return !EngeldeMi(p);
        }

        bool EngeldeMi(Vector2 p)
        {
            for (int i = 0; i < _engeller.Count; i++)
                if (_engeller[i].Contains(p)) return true;
            return false;
        }

        void DuvarEngel(string ad, Vector3 pos, Vector3 olcek, Material m)
        {
            Kutu(ad, pos, olcek, m);
            _engeller.Add(new Rect(pos.x - olcek.x * 0.5f - RobotYaricap, pos.z - olcek.z * 0.5f - RobotYaricap,
                olcek.x + RobotYaricap * 2f, olcek.z + RobotYaricap * 2f));
            _duvarGorusEngeli.Add(new Rect(pos.x - olcek.x * 0.5f, pos.z - olcek.z * 0.5f, olcek.x, olcek.z));
        }

        void Mobilya(string ad, Vector3 pos, Vector3 olcek, Material m)
        {
            Kutu(ad, pos, olcek, m);
            _engeller.Add(new Rect(pos.x - olcek.x * 0.5f - RobotYaricap, pos.z - olcek.z * 0.5f - RobotYaricap,
                olcek.x + RobotYaricap * 2f, olcek.z + RobotYaricap * 2f));
        }

        void Kutu(string ad, Vector3 pos, Vector3 olcek, Material m)
        {
            var g = Ilkel.Yap(PrimitiveType.Cube, ad, transform);
            g.layer = EvKatmani;
            g.transform.localPosition = pos;
            g.transform.localScale = olcek;
            var r = g.GetComponent<Renderer>();
            r.sharedMaterial = m;
            r.shadowCastingMode = ShadowCastingMode.Off;
            r.receiveShadows = false;
        }

        Light Isik(string ad, Vector3 pos, Color renk, float guc, float menzil)
        {
            var go = new GameObject(ad);
            go.transform.SetParent(transform, false);
            go.transform.localPosition = pos;
            var l = go.AddComponent<Light>();
            l.type = LightType.Point;
            l.color = renk;
            l.intensity = guc;
            l.range = menzil;
            l.shadows = LightShadows.None;
            return l;
        }

        void OnDestroy()
        {
            if (_derinlikRt != null) _derinlikRt.Release();
            if (_voRt != null) _voRt.Release();
        }
    }
}
