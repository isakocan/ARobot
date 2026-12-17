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

        // ID 0 (Kapı) tam (0, 0, açı=0) başlangıç referansı + 5 ayrı oda/koridor Sinyal Kulesi (toplam 6 ArUco!)
        public static readonly DuvarAruco[] DuvarIsaretleri =
        {
            new DuvarAruco(0, "Kapı",             0.00f,  0.00f,    0f, true),
            new DuvarAruco(1, "Sinyal Kulesi #1", -4.48f, 2.75f,   90f, false), // Salon (batı duvarı)
            new DuvarAruco(2, "Sinyal Kulesi #2",  4.48f, 2.75f,  -90f, false), // Mutfak (doğu duvarı)
            new DuvarAruco(3, "Sinyal Kulesi #3",  0.00f, 7.38f,  180f, false), // Kuzey Koridoru (uç duvar)
            new DuvarAruco(4, "Sinyal Kulesi #4", -4.48f, 5.95f,   90f, false), // Çalışma Odası (batı duvarı)
            new DuvarAruco(5, "Sinyal Kulesi #5",  4.48f, 5.95f,  -90f, false), // Yatak Odası (doğu duvarı)
        };

        readonly List<Rect> _engeller = new List<Rect>();
        readonly List<Rect> _duvarGorusEngeli = new List<Rect>();
        readonly List<(Light l, float baz)> _odaIsiklari = new List<(Light, float)>();
        Light _farIsik, _aydinlikOdaIsik, _arabaIsik;
        bool _farAcikti;
        Transform _kam;

        // Gerçek MiDaS + Görsel Odometri beslemesi için yalnız fiziksel evi gören kamera (AR objelerini görmez)
        Camera _derinlikKam;
        RenderTexture _derinlikRt, _voRt;
        MidasDerinlik _midas;
        bool _voOkuyor;
        float _sonMidasZaman = -1f;
        Pose _derinlikPoz = Pose.identity;
        public Action<NativeArray<byte>, float> VoKaresiGeldi;

        const float MinX = -4.22f, MaxX = 4.22f, MinZ = 0.25f, MaxZ = 7.12f;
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
            var kumas = Mat(new Color(0.16f, 0.19f, 0.22f), 0.08f);
            var mutfakTas = Mat(new Color(0.24f, 0.25f, 0.24f), 0.30f);
            var supurgelik = Mat(new Color(0.10f, 0.08f, 0.07f), 0.22f);
            var pirinc = Mat(new Color(0.65f, 0.50f, 0.26f), 0.55f, 0.65f);

            // 6 ArUco'lu çok odalı ev (9.2m x 7.6m: Giriş Holü, Salon, Mutfak, Kuzey Koridoru, Çalışma Odası, Yatak Odası)
            Kutu("Zemin", new Vector3(0f, -0.05f, 3.68f), new Vector3(9.25f, 0.1f, 7.65f), zemin);
            Kutu("Tavan", new Vector3(0f, 2.65f, 3.68f), new Vector3(9.25f, 0.1f, 7.65f), tavan);

            // Dış duvarlar (Güney iç yüz z = -0.04, Kuzey z = 7.40, Batı x = -4.50, Doğu x = +4.50)
            Kutu("DuvarGuney", new Vector3(0f, 1.3f, -0.10f), new Vector3(9.25f, 2.7f, 0.12f), duvar);
            Kutu("DuvarKuzey", new Vector3(0f, 1.3f, 7.46f),  new Vector3(9.25f, 2.7f, 0.12f), duvar);
            Kutu("DuvarBati",  new Vector3(-4.56f, 1.3f, 3.68f), new Vector3(0.12f, 2.7f, 7.65f), duvar);
            Kutu("DuvarDogu",  new Vector3(4.56f,  1.3f, 3.68f), new Vector3(0.12f, 2.7f, 7.65f), duvar);

            // Süpürgelikler
            Kutu("SupGuney", new Vector3(0f, 0.06f, -0.02f), new Vector3(9.0f, 0.12f, 0.03f), supurgelik);
            Kutu("SupKuzey", new Vector3(0f, 0.06f, 7.39f),  new Vector3(9.0f, 0.12f, 0.03f), supurgelik);
            Kutu("SupBati",  new Vector3(-4.49f, 0.06f, 3.68f), new Vector3(0.03f, 0.12f, 7.44f), supurgelik);
            Kutu("SupDogu",  new Vector3(4.49f,  0.06f, 3.68f), new Vector3(0.03f, 0.12f, 7.44f), supurgelik);

            // Orta yatay bölme duvarı (z = 3.65, ortada 1.90m genişliğinde ana koridor geçişi)
            DuvarEngel("MidBolmeSol", new Vector3(-2.725f, 1.3f, 3.65f), new Vector3(3.55f, 2.7f, 0.14f), duvar);
            DuvarEngel("MidBolmeSag", new Vector3(2.725f,  1.3f, 3.65f), new Vector3(3.55f, 2.7f, 0.14f), duvar);
            Kutu("MidUst", new Vector3(0f, 2.28f, 3.65f), new Vector3(1.92f, 0.74f, 0.16f), duvar);

            // Güney oda duvarları (Salon batıda x = -1.45, Mutfak doğuda x = +1.45, her birinde 1.75m geniş kapı)
            DuvarEngel("SalonDuvarG", new Vector3(-1.45f, 1.3f, 0.38f), new Vector3(0.14f, 2.7f, 0.84f), duvar);
            DuvarEngel("SalonDuvarK", new Vector3(-1.45f, 1.3f, 3.10f), new Vector3(0.14f, 2.7f, 1.10f), duvar);
            Kutu("SalonKapiUst", new Vector3(-1.45f, 2.28f, 1.675f), new Vector3(0.16f, 0.74f, 1.78f), duvar);

            DuvarEngel("MutfakDuvarG", new Vector3(1.45f, 1.3f, 0.38f), new Vector3(0.14f, 2.7f, 0.84f), duvar);
            DuvarEngel("MutfakDuvarK", new Vector3(1.45f, 1.3f, 3.10f), new Vector3(0.14f, 2.7f, 1.10f), duvar);
            Kutu("MutfakKapiUst", new Vector3(1.45f, 2.28f, 1.675f), new Vector3(0.16f, 0.74f, 1.78f), duvar);

            // Kuzey oda duvarları (Çalışma Odası x = -1.35, Yatak Odası x = +1.35, her birinde 1.75m geniş kapı)
            DuvarEngel("CalismaDuvarG", new Vector3(-1.35f, 1.3f, 4.05f), new Vector3(0.14f, 2.7f, 0.80f), duvar);
            DuvarEngel("CalismaDuvarK", new Vector3(-1.35f, 1.3f, 6.80f), new Vector3(0.14f, 2.7f, 1.20f), duvar);
            Kutu("CalismaKapiUst", new Vector3(-1.35f, 2.28f, 5.325f), new Vector3(0.16f, 0.74f, 1.78f), duvar);

            DuvarEngel("YatakDuvarG", new Vector3(1.35f, 1.3f, 4.05f), new Vector3(0.14f, 2.7f, 0.80f), duvar);
            DuvarEngel("YatakDuvarK", new Vector3(1.35f, 1.3f, 6.80f), new Vector3(0.14f, 2.7f, 1.20f), duvar);
            Kutu("YatakKapiUst", new Vector3(1.35f, 2.28f, 5.325f), new Vector3(0.16f, 0.74f, 1.78f), duvar);

            // Koridor yolluğu (ince halı: 4 mm kalınlık — tuz izi her zaman üstünde net görünür)
            Kutu("KoridorHali", new Vector3(0f, 0.002f, 3.60f), new Vector3(1.15f, 0.004f, 5.4f), Mat(new Color(0.20f, 0.13f, 0.12f), 0.06f));

            // 1) Salon dekorları (güney-batı)
            Kutu("SalonHali", new Vector3(-3.00f, 0.002f, 1.85f), new Vector3(2.1f, 0.004f, 1.8f), hali);
            Mobilya("Koltuk", new Vector3(-3.95f, 0.34f, 1.05f), new Vector3(0.85f, 0.68f, 1.55f), koltuk);
            Mobilya("Sehpa",  new Vector3(-2.75f, 0.19f, 1.15f), new Vector3(0.55f, 0.38f, 0.85f), ahsap);

            // 2) Mutfak dekorları (güney-doğu)
            Mobilya("Tezgah",     new Vector3(4.05f, 0.45f, 0.95f), new Vector3(0.70f, 0.90f, 1.75f), mutfakTas);
            Mobilya("MutfakMasa", new Vector3(2.75f, 0.38f, 1.20f), new Vector3(0.75f, 0.76f, 0.75f), ahsap);

            // 3) Çalışma Odası dekorları (kuzey-batı)
            Kutu("CalismaHali", new Vector3(-2.95f, 0.002f, 5.45f), new Vector3(1.9f, 0.004f, 1.6f), Mat(new Color(0.14f, 0.18f, 0.17f), 0.06f));
            Mobilya("CalismaMasa", new Vector3(-2.85f, 0.38f, 6.90f), new Vector3(1.25f, 0.76f, 0.62f), ahsap);
            Mobilya("Kitaplik",    new Vector3(-4.15f, 0.82f, 4.40f), new Vector3(0.46f, 1.64f, 1.10f), ahsap);

            // 4) Yatak Odası dekorları (kuzey-doğu)
            Kutu("YatakHali", new Vector3(2.95f, 0.004f, 5.65f), new Vector3(1.9f, 0.008f, 1.6f), Mat(new Color(0.17f, 0.15f, 0.19f), 0.06f));
            Mobilya("Yatak",   new Vector3(3.55f, 0.28f, 4.55f), new Vector3(1.45f, 0.56f, 1.20f), kumas);
            Mobilya("Komodin", new Vector3(2.35f, 0.26f, 7.05f), new Vector3(0.55f, 0.52f, 0.45f), ahsap);
            Kutu("LambaDirek", new Vector3(4.20f, 0.72f, 7.10f), new Vector3(0.04f, 1.44f, 0.04f), pirinc);

            // 6 adet gerçek 18x18 cm duvar ArUco kâğıdı (ID 0 Kapı + ID 1..5 Sinyal Kulesi)
            foreach (var isr in DuvarIsaretleri)
            {
                ArucoKagidiKoy(isr, unlit);
                if (!isr.Kapi)
                {
                    var n = new Vector2(Mathf.Sin(isr.AciRad), Mathf.Cos(isr.AciRad));
                    float kx = isr.X + n.x * 0.22f;
                    float kz = isr.Z + n.y * 0.22f;
                    _engeller.Add(new Rect(kx - 0.22f, kz - 0.22f, 0.44f, 0.44f));
                }
            }

            // Her odada ayrı loş atmosfer ışığı (gerilimde kısılıp titrer)
            OdaIsigiEkle("HolLoş",     new Vector3(0f,     2.35f, 1.70f), new Color(0.52f, 0.62f, 0.72f), 0.95f, 5.5f);
            OdaIsigiEkle("SalonLoş",   new Vector3(-3.00f, 2.35f, 1.85f), new Color(0.64f, 0.58f, 0.48f), 1.05f, 6.0f);
            OdaIsigiEkle("MutfakLoş",  new Vector3(3.00f,  2.35f, 1.85f), new Color(0.58f, 0.66f, 0.64f), 1.00f, 6.0f);
            OdaIsigiEkle("KoridorLoş", new Vector3(0f,     2.35f, 5.65f), new Color(0.50f, 0.56f, 0.64f), 0.85f, 5.5f);
            OdaIsigiEkle("CalismaLoş", new Vector3(-2.95f, 2.35f, 5.55f), new Color(0.66f, 0.56f, 0.44f), 0.98f, 6.0f);
            OdaIsigiEkle("YatakLoş",   new Vector3(2.95f,  2.35f, 5.55f), new Color(0.56f, 0.52f, 0.64f), 0.92f, 6.0f);
            Isik("KapiLoş", new Vector3(0f, 1.1f, 0.45f), new Color(0.45f, 0.66f, 0.85f), 0.78f, 3.0f);

            // Robotun canlı SpotLight farı
            var farGo = new GameObject("SimulasyonFar");
            farGo.transform.SetParent(transform, false);
            _farIsik = farGo.AddComponent<Light>();
            _farIsik.type = LightType.Spot;
            _farIsik.color = new Color(1f, 0.90f, 0.72f);
            _farIsik.intensity = 3.4f;
            _farIsik.range = 9.5f;
            _farIsik.spotAngle = 58f;
            _farIsik.innerSpotAngle = 28f;
            _farIsik.shadows = LightShadows.None;

            // Gerçek evdeki gibi: oyuncu karanlık+fener görürken MiDaS/VO kamerası aydınlık odayı görür!
            _aydinlikOdaIsik = Isik("AydinlikDerinlikIsik", new Vector3(0f, 2.55f, 3.60f), Color.white, 5.2f, 18f);
            _aydinlikOdaIsik.enabled = false;
            UnityEngine.Rendering.RenderPipelineManager.beginCameraRendering += KameraOncesiIsik;
            UnityEngine.Rendering.RenderPipelineManager.endCameraRendering += KameraSonrasiIsik;

            // MiDaS derinlik + Görsel Odometri için yalnız fiziksel evi (katman 29) gören gizli kamera
            DerinlikKamerasiKur();

            gameObject.SetActive(false);
        }

        void KameraOncesiIsik(UnityEngine.Rendering.ScriptableRenderContext ctx, Camera cam)
        {
            if (cam == _derinlikKam && _aydinlikOdaIsik != null) _aydinlikOdaIsik.enabled = true;
            // Derinlik kamerası fara bakmaz: ışık lekesinin kenarını engel sanıyordu
            if (cam == _derinlikKam && _farIsik != null) { _farAcikti = _farIsik.enabled; _farIsik.enabled = false; }
        }

        void KameraSonrasiIsik(UnityEngine.Rendering.ScriptableRenderContext ctx, Camera cam)
        {
            if (cam == _derinlikKam && _aydinlikOdaIsik != null) _aydinlikOdaIsik.enabled = false;
            if (cam == _derinlikKam && _farIsik != null) _farIsik.enabled = _farAcikti;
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
            // Dokuda bir önceki karede çizilen görüntü durur, derinlik onun pozuyla işlenir
            _derinlikPoz = new Pose(_derinlikKam.transform.position, _derinlikKam.transform.rotation);
            // Gerçek 360° robotta ön derinlik penceresi HER ZAMAN robotun fiziksel ön eksenine bakar (kullanıcı aşağı/yana bakınca eğilmez!)
            _derinlikKam.transform.SetPositionAndRotation(
                new Vector3(gercekKonum.x, CanliOnKamera.KameraYukseklik, gercekKonum.y),
                Quaternion.Euler(CanliOnKamera.Egim, gercekYawDeg, 0f));

            float simdi = Time.unscaledTime;
            if (_midas != null && _midas.Hazir && !_midas.Mesgul && simdi - _sonMidasZaman > 0.09f)
            {
                _sonMidasZaman = simdi;
                _midas.GorunenIsaretler.Clear();
                foreach (var m in DuvarIsaretleri)
                {
                    var fark = new Vector2(gercekKonum.x - m.X, gercekKonum.y - m.Z);
                    if (fark.magnitude < 2.6f && Vector2.Dot(fark.normalized, new Vector2(Mathf.Sin(m.AciRad), Mathf.Cos(m.AciRad))) > 0.45f
                        && GoruyorMu(gercekKonum, new Vector2(m.X, m.Z)))
                        _midas.GorunenIsaretler.Add(new Vector3(m.X, 0.24f, m.Z));
                }
                _midas.Isle(_derinlikRt, _derinlikPoz);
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

                // Dururken sıfır gürültü (kule altında saklanırken ileri-geri kaymaz!), hareketliyken hafif gerçekçi sensör gürültüsü
                float g = duruyor ? 0f : 0.010f;
                float nX = g > 0f ? ((float)rng.NextDouble() - 0.5f) * 2f * g : 0f;
                float nZ = g > 0f ? ((float)rng.NextDouble() - 0.5f) * 2f * g : 0f;
                float nA = duruyor ? 0f : ((float)rng.NextDouble() - 0.5f) * 0.014f;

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
            // 6 benzersiz 4x4 ArUco yüksek kontrastlı ikili matris + siyah çerçeve + beyaz kâğıt kenarı (8x8 hücre)
            int[,] desen = id switch
            {
                0 => new[,] { { 1, 0, 1, 1 }, { 0, 1, 0, 1 }, { 0, 0, 1, 1 }, { 0, 0, 1, 0 } },
                1 => new[,] { { 0, 0, 0, 0 }, { 1, 1, 1, 1 }, { 1, 0, 0, 1 }, { 1, 0, 1, 0 } },
                2 => new[,] { { 0, 0, 1, 1 }, { 0, 0, 1, 1 }, { 0, 0, 1, 0 }, { 1, 1, 0, 1 } },
                3 => new[,] { { 1, 1, 0, 0 }, { 1, 0, 1, 0 }, { 0, 1, 1, 0 }, { 1, 0, 0, 1 } },
                4 => new[,] { { 0, 1, 0, 1 }, { 1, 0, 0, 1 }, { 1, 1, 0, 0 }, { 0, 1, 1, 1 } },
                _ => new[,] { { 1, 0, 0, 1 }, { 0, 1, 1, 0 }, { 1, 0, 1, 1 }, { 0, 1, 0, 0 } },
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

        bool _flasOnce;
        /// <summary>Fotoğraf flaşı: tek karelik çizimde far geniş ve açıktır.</summary>
        public void Flas(bool acik)
        {
            if (_farIsik == null || !gameObject.activeInHierarchy) return;
            if (acik) { _flasOnce = _farIsik.enabled; _farIsik.enabled = true; _farIsik.spotAngle = 130f; _farIsik.innerSpotAngle = 100f; _farIsik.intensity = 15f; }
            else _farIsik.enabled = _flasOnce;
        }

        public void FarGuncelle(bool acik, bool gucluFar, float titreme01 = 0f, Color? ortamTon = null, float sisYogunluk = 0.22f, float tehlike01 = 0f)
        {
            if (_farIsik == null || _kam == null) return;
            _farIsik.enabled = acik;
            float baz = gucluFar ? 17f : 14f;
            _farIsik.spotAngle = gucluFar ? 86f : 66f;
            _farIsik.innerSpotAngle = gucluFar ? 60f : 42f;
            float tit = titreme01 > 0.02f
                ? Mathf.Lerp(1f, Mathf.PerlinNoise(Time.unscaledTime * 22f, 3.7f) > 0.32f ? 0.92f : 0.18f, titreme01)
                : 1f;
            _farIsik.intensity = baz * tit;
            _farIsik.range = gucluFar ? 15f : 10f;
            _farIsik.transform.SetPositionAndRotation(_kam.position + _kam.forward * 0.06f, _kam.rotation);

            // Karanlık atmosfer sisi ve gerilimde hafifçe kısılıp soğuyan oda ışıkları
            RenderSettings.fog = true;
            RenderSettings.fogMode = FogMode.ExponentialSquared;
            Color hedefSis = ortamTon ?? new Color(0.028f, 0.036f, 0.044f, 1f);
            RenderSettings.fogColor = Color.Lerp(RenderSettings.fogColor, hedefSis, 1f - Mathf.Exp(-3f * Time.unscaledDeltaTime));
            RenderSettings.fogDensity = Mathf.Lerp(RenderSettings.fogDensity, Mathf.Clamp(sisYogunluk, 0.14f, 0.44f), 1f - Mathf.Exp(-3f * Time.unscaledDeltaTime));
            float odaKisma = Mathf.Lerp(0.30f, 0.18f, Mathf.Clamp01(tehlike01)); // farsız oynanmayacak kadar karanlık
            float odaTit = titreme01 > 0.35f ? Mathf.Lerp(1f, tit, 0.45f) : 1f;
            for (int i = 0; i < _odaIsiklari.Count; i++)
                if (_odaIsiklari[i].l != null) _odaIsiklari[i].l.intensity = _odaIsiklari[i].baz * odaKisma * odaTit;
        }

        /// <summary>Şimşek odayı bir an aydınlatır, sokaktan geçen arabanın farı duvarda kayar. FarGuncelle'den sonra çağrılır.</summary>
        public void EvIsigi(float simsek01, float arabaYonu, float araba01)
        {
            if (_kam == null) return;
            if (simsek01 > 0.01f)
                foreach (var (l, baz) in _odaIsiklari)
                    if (l != null) l.intensity = Mathf.Max(l.intensity, baz * 7f * simsek01);
            if (_arabaIsik == null)
            {
                _arabaIsik = Isik("ArabaFari", Vector3.zero, new Color(1f, 0.93f, 0.80f), 0f, 9f);
                _arabaIsik.type = LightType.Spot;
                _arabaIsik.spotAngle = 36f;
                _arabaIsik.innerSpotAngle = 14f;
            }
            _arabaIsik.enabled = araba01 > 0.01f;
            if (!_arabaIsik.enabled) return;
            _arabaIsik.intensity = 70f * araba01;
            _arabaIsik.transform.SetPositionAndRotation(_kam.position + Vector3.up * 0.25f, Quaternion.Euler(-9f, arabaYonu, 0f));
        }

        void OdaIsigiEkle(string ad, Vector3 pos, Color renk, float guc, float menzil)
        {
            _odaIsiklari.Add((Isik(ad, pos, renk, guc, menzil), guc));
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
            UnityEngine.Rendering.RenderPipelineManager.beginCameraRendering -= KameraOncesiIsik;
            UnityEngine.Rendering.RenderPipelineManager.endCameraRendering -= KameraSonrasiIsik;
            if (_derinlikRt != null) _derinlikRt.Release();
            if (_voRt != null) _voRt.Release();
        }
    }
}
