using System.IO;
using System.Linq;
using ARaki.AR;
using ARaki.Robot;
using ARaki.Stillhouse;
using ARaki.Video;
using UnityEditor;
using UnityEditor.Build.Reporting;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering.Universal;

namespace ARaki.EditorTools
{
    /// <summary>
    /// Stillhouse ana uygulamasının sahne kurucusu ve derleme komutları:
    ///   Sahne:   Assets/_Project/Scenes/Stillhouse.unity
    ///   Windows: build/Stillhouse/Stillhouse.exe (ARAKI_SHOT_DIR ile otomatik ekran görüntüsü doğrulaması)
    ///   Android: build/Stillhouse.apk (Stillhouse, com.bitirme.stillhouse, IL2CPP ARM64)
    /// Komut satırı:
    ///   Unity -batchmode -quit -projectPath unity -executeMethod ARaki.EditorTools.StillhouseSahneKurucu.Kur
    ///   Unity -batchmode -quit -projectPath unity -executeMethod ARaki.EditorTools.StillhouseSahneKurucu.Windows
    ///   Unity -batchmode -quit -projectPath unity -executeMethod ARaki.EditorTools.StillhouseSahneKurucu.Android
    /// </summary>
    public static class StillhouseSahneKurucu
    {
        const string SahneYolu = "Assets/_Project/Scenes/Stillhouse.unity";
        const string Modeller = "Assets/_Project/Art/Modeller/";
        const string Sesler = "Assets/_Project/Audio/Stillhouse/";
        const string IkonKlasoru = "Assets/_Project/UI/Stillhouse/Ikonlar/";
        const string PortreKlasoru = "Assets/_Project/UI/Stillhouse/Portreler/";
        const string FontKlasoru = "Assets/_Project/UI/Fonts/";
        const string ArkaPlanMat = "Assets/_Project/Art/Materials/KayitArkaPlan.mat";
        const string WikiHedef = "Assets/_Project/Data/oyun_wiki.txt";

        // YaratikId sırasıyla (0..9)
        static readonly (string model, string ses)[] Yaratiklar =
        {
            ("Karakoncolos", "karakoncolos_nefes"),
            ("Kobold",       "kobold_kikirdama"),
            ("Gremlin",      "gremlin_mekanik_tirmik"),
            ("Ifrit",        "ifrit_alev_harlama"),
            ("Barghest",     "barghest_uluma"),
            ("Changeling",   "changeling_fisilti"),
            ("Lampad",       "lampad_ezgi"),
            ("Dullahan",     "dullahan_nal_uzak"),
            ("Kikimora",     "kikimora_tikirtilar"),
            ("Wisp",         "wisp_titresim"),
        };

        // TurAleti sırasıyla (0..4): Tuz, Diyapazon, Mum, Prizma, Ampul
        static readonly string[] TurAletleri = { "tuz", "diyapazon", "mum", "prizma", "ampul" };

        // YakalamaAleti sırasıyla (0..4): CamFanus, Gramofon, Termos, Ayna, LeydenSisesi
        static readonly string[] YakalamaAletleri = { "fanus", "gramofon", "termos", "ayna", "leyden" };

        // StillhouseVarliklar.ofisModelleri sırasıyla
        static readonly string[] OfisModelleri = { "bitki", "kupa", "posta_kutusu", "saat", "tilsim", "termometre" };

        static string BuildKoku => Path.GetFullPath(Path.Combine(Application.dataPath, "..", "..", "build"));

        [MenuItem("ARaki/Sahne/Stillhouse")]
        public static void Kur()
        {
            RobotSceneBuilder.WriteFirmwareData();
            H264EklentileriniAyarla();
            TextAsset wiki = WikiKopyala();

            PlayerSettings.insecureHttpOption = InsecureHttpOption.AlwaysAllowed;
            PlayerSettings.Android.forceInternetPermission = true;

            var sahne = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            RenderSettings.fog = false;
            RenderSettings.skybox = null;

            // Ana kamera + URP ayarı (mobil performans için gölge ve post-process kapalı)
            var kamGo = new GameObject("AnaKamera") { tag = "MainCamera" };
            var kam = kamGo.AddComponent<Camera>();
            kam.clearFlags = CameraClearFlags.SolidColor;
            kam.backgroundColor = Color.black;
            kam.nearClipPlane = 0.02f;
            kam.farClipPlane = 20f;
            kamGo.AddComponent<AudioListener>();
            var kamUrp = kamGo.AddComponent<UniversalAdditionalCameraData>();
            kamUrp.renderPostProcessing = false;
            kamUrp.renderShadows = false;

            // Ön kamera arka plan düzlemi (fener / karanlık shader'ı)
            var arka = GameObject.CreatePrimitive(PrimitiveType.Quad);
            arka.name = "KameraGoruntusu";
            Object.DestroyImmediate(arka.GetComponent<Collider>());
            var arkaR = arka.GetComponent<MeshRenderer>();
            arkaR.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            arkaR.receiveShadows = false;
            arkaR.sharedMaterial = ArkaPlanMalzemesi();

            // Derinlik, örtme, fener ve açık zemin haritası
            var derinlikGo = new GameObject("DerinlikSistemi");
            var derinlik = derinlikGo.AddComponent<DerinlikGorunurlukSistemi>();
            var so = new SerializedObject(derinlik);
            so.FindProperty("kameraTransform").objectReferenceValue = kam.transform;
            so.FindProperty("kameraYukseklikM").floatValue = CanliOnKamera.KameraYukseklik;
            so.FindProperty("kameraEgimDerece").floatValue = CanliOnKamera.Egim;
            so.FindProperty("yatayFovDerece").floatValue = CanliOnKamera.YatayFov;
            so.ApplyModifiedPropertiesWithoutUndo();

            // Robotsuz oyun için kayıt oynatıcı + canlı MiDaS derinlik modeli + kamera uyumu
            var oynaticiGo = new GameObject("KayitOynatici");
            var oynatici = oynaticiGo.AddComponent<KayitOynatici>();
            var uyum = oynaticiGo.AddComponent<KameraUyumu>();
            MidasDerinlik midas = null;
            var midasModel = KayitSahnesiKurucu.MidasHazirla();
            if (midasModel != null)
            {
                midas = oynaticiGo.AddComponent<MidasDerinlik>();
                midas.Ayarla(midasModel, CanliOnKamera.YatayFov, CanliOnKamera.Egim, CanliOnKamera.KameraYukseklik);
            }
            so = new SerializedObject(oynatici);
            so.FindProperty("kamera").objectReferenceValue = kam;
            so.FindProperty("arkaPlan").objectReferenceValue = arkaR;
            so.FindProperty("derinlikSistemi").objectReferenceValue = derinlik;
            so.FindProperty("kameraUyumu").objectReferenceValue = uyum;
            so.FindProperty("canliDerinlik").objectReferenceValue = midas;
            so.ApplyModifiedPropertiesWithoutUndo();

            // Gerçek robot bağlantısı: UDP + H.264 çift balık gözü küresi + kamera kalibrasyonu
            var kureMat = SceneBuilder.LoadOrCreateMaterial("Robot360", "ARaki/DualFisheye");
            var kureGo = new GameObject("Panorama", typeof(MeshFilter), typeof(MeshRenderer));
            var kureR = kureGo.GetComponent<MeshRenderer>();
            kureR.sharedMaterial = kureMat;
            kureR.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            kureR.receiveShadows = false;

            var robotGo = new GameObject("Robot", typeof(AudioSource));
            var buzzer = robotGo.AddComponent<BuzzerSynth>();
            var link = robotGo.AddComponent<RealRobotLink>();
            SceneBuilder.SetRef(link, "buzzer", buzzer);
            var video = robotGo.AddComponent<RobotVideo>();
            SceneBuilder.SetRef(video, "yuvShader", ShaderBul("ARaki/YuvToRgb"));
            SceneBuilder.SetRef(video, "robot", link);
            SceneBuilder.SetRef(video, "target", kureR);
            var mount = robotGo.AddComponent<RobotCameraMount>();
            SceneBuilder.SetRef(mount, "robot", link);
            SceneBuilder.SetRef(mount, "sphere", kureR);

            // Stillhouse çekirdek, 50 ses klibi, tur mantığı ve uygulama arayüzü
            var oyunGo = new GameObject("Stillhouse");
            var cekirdek = oyunGo.AddComponent<StillhouseOyunYonetici>();
            var ses = oyunGo.AddComponent<StillhouseSesKontrol>();
            SesleriDoldur(ses, cekirdek);
            var tur = oyunGo.AddComponent<TurOyunu>();
            var uygulama = oyunGo.AddComponent<StillhouseUygulama>();

            so = new SerializedObject(uygulama);
            so.FindProperty("kamera").objectReferenceValue = kam;
            so.FindProperty("arkaPlan").objectReferenceValue = arkaR;
            so.FindProperty("derinlik").objectReferenceValue = derinlik;
            so.FindProperty("oynatici").objectReferenceValue = oynatici;
            so.FindProperty("uyum").objectReferenceValue = uyum;
            so.FindProperty("midas").objectReferenceValue = midas;
            so.FindProperty("link").objectReferenceValue = link;
            so.FindProperty("video").objectReferenceValue = video;
            so.FindProperty("kure").objectReferenceValue = kureR;
            so.FindProperty("cekirdek").objectReferenceValue = cekirdek;
            so.FindProperty("ses").objectReferenceValue = ses;
            so.FindProperty("tur").objectReferenceValue = tur;
            VarliklariDoldur(so.FindProperty("varliklar"), wiki);
            so.ApplyModifiedPropertiesWithoutUndo();

            Directory.CreateDirectory(Path.GetDirectoryName(SahneYolu)!);
            EditorSceneManager.SaveScene(sahne, SahneYolu);

            var sahneler = EditorBuildSettings.scenes.ToList();
            if (!sahneler.Any(s => s.path == SahneYolu))
                sahneler.Insert(0, new EditorBuildSettingsScene(SahneYolu, true));
            EditorBuildSettings.scenes = sahneler.ToArray();
            AssetDatabase.SaveAssets();
            Debug.Log("[StillhouseSahneKurucu] sahne hazır: " + SahneYolu);
        }

        [MenuItem("ARaki/Derle/Stillhouse: Windows")]
        public static void Windows()
        {
            Kur();
            string cikti = Path.Combine(BuildKoku, "Stillhouse", "Stillhouse.exe");
            string eskiUrun = PlayerSettings.productName;
            try
            {
                PlayerSettings.productName = "Stillhouse";
                PlayerSettings.fullScreenMode = FullScreenMode.Windowed;
                PlayerSettings.defaultScreenWidth = 1600;
                PlayerSettings.defaultScreenHeight = 900;
                PlayerSettings.resizableWindow = true;
                PlayerSettings.SetScriptingBackend(UnityEditor.Build.NamedBuildTarget.Standalone, ScriptingImplementation.Mono2x);
                Derle(BuildTarget.StandaloneWindows64, cikti);
            }
            finally
            {
                PlayerSettings.productName = eskiUrun;
            }
        }

        [MenuItem("ARaki/Derle/Stillhouse: Android")]
        public static void Android()
        {
            Kur();
            string cikti = Path.Combine(BuildKoku, "Stillhouse.apk");
            var nt = UnityEditor.Build.NamedBuildTarget.Android;
            string eskiUrun = PlayerSettings.productName;
            string eskiKimlik = PlayerSettings.GetApplicationIdentifier(nt);
            var eskiYon = PlayerSettings.defaultInterfaceOrientation;
            try
            {
                PlayerSettings.productName = "Stillhouse";
                PlayerSettings.SetApplicationIdentifier(nt, "com.bitirme.stillhouse");
                PlayerSettings.SetScriptingBackend(nt, ScriptingImplementation.IL2CPP);
                PlayerSettings.Android.targetArchitectures = AndroidArchitecture.ARM64;
                PlayerSettings.defaultInterfaceOrientation = UIOrientation.LandscapeLeft;
                PlayerSettings.Android.forceInternetPermission = true;
                PlayerSettings.insecureHttpOption = InsecureHttpOption.AlwaysAllowed;
                EditorUserBuildSettings.buildAppBundle = false;
                Derle(BuildTarget.Android, cikti);
            }
            finally
            {
                PlayerSettings.productName = eskiUrun;
                PlayerSettings.SetApplicationIdentifier(nt, eskiKimlik);
                PlayerSettings.defaultInterfaceOrientation = eskiYon;
            }
        }

        static void Derle(BuildTarget hedef, string cikti)
        {
            Directory.CreateDirectory(Path.GetDirectoryName(cikti)!);
            var rapor = BuildPipeline.BuildPlayer(new BuildPlayerOptions
            {
                scenes = new[] { SahneYolu },
                locationPathName = cikti,
                target = hedef,
                options = BuildOptions.None,
            });
            var s = rapor.summary;
            Debug.Log($"[StillhouseSahneKurucu] {hedef}: {s.result}, {s.totalSize / (1024 * 1024)} MB, {s.totalTime.TotalSeconds:0} sn -> {cikti}");
            if (s.result != BuildResult.Succeeded && Application.isBatchMode) EditorApplication.Exit(1);
        }

        static void VarliklariDoldur(SerializedProperty v, TextAsset wiki)
        {
            DiziDoldur(v.FindPropertyRelative("yaratikModelleri"), Yaratiklar.Select(y => (Object)Model("Yaratiklar/" + y.model)).ToArray());
            DiziDoldur(v.FindPropertyRelative("yaratikSesleri"), Yaratiklar.Select(y => (Object)Ses(y.ses)).ToArray());
            DiziDoldur(v.FindPropertyRelative("yaratikPortreleri"), Yaratiklar.Select(y => (Object)PortreDoku(PortreKlasoru + y.model + ".png")).ToArray());
            DiziDoldur(v.FindPropertyRelative("turAletiModelleri"), TurAletleri.Select(a => (Object)Model("Esyalar/" + a)).ToArray());
            DiziDoldur(v.FindPropertyRelative("yakalamaModelleri"), YakalamaAletleri.Select(a => (Object)Model("Esyalar/" + a)).ToArray());
            v.FindPropertyRelative("robotModel").objectReferenceValue = Model("Esyalar/robot");
            v.FindPropertyRelative("kapiModel").objectReferenceValue = Model("Ofis/kapi");
            v.FindPropertyRelative("kuleModel").objectReferenceValue = Model("Ofis/kule");
            DiziDoldur(v.FindPropertyRelative("ofisModelleri"), OfisModelleri.Select(a => (Object)Model("Esyalar/" + a)).ToArray());
            v.FindPropertyRelative("ofisMasa").objectReferenceValue = Model("Ofis/masa");
            v.FindPropertyRelative("ofisBilgisayar").objectReferenceValue = Model("Ofis/bilgisayar");
            v.FindPropertyRelative("ofisDolap").objectReferenceValue = Model("Ofis/dosya_dolabi");
            v.FindPropertyRelative("ofisStand").objectReferenceValue = Model("Ofis/robot_standi");
            v.FindPropertyRelative("ofisKitap").objectReferenceValue = Model("Ofis/saha_kitabi");
            v.FindPropertyRelative("ofisKatalog").objectReferenceValue = Model("Ofis/katalog");
            v.FindPropertyRelative("ofisBelge").objectReferenceValue = Model("Ofis/belge");
            v.FindPropertyRelative("ofisPosterModel").objectReferenceValue = Model("Ofis/poster");
            v.FindPropertyRelative("ofisFloresan").objectReferenceValue = Model("Ofis/floresan");
            v.FindPropertyRelative("ofisSandalye").objectReferenceValue = Model("Ofis/sandalye");
            v.FindPropertyRelative("poster").objectReferenceValue = Doku("Assets/_Project/UI/Stillhouse/stillhouse_poster.png");
            v.FindPropertyRelative("crtCerceve").objectReferenceValue = Doku("Assets/_Project/UI/Stillhouse/crt_cerceve.png");
            v.FindPropertyRelative("acikDefter").objectReferenceValue = Doku("Assets/_Project/UI/Stillhouse/acik_defter.png");
            v.FindPropertyRelative("personelKarti").objectReferenceValue = Doku("Assets/_Project/UI/Stillhouse/personel_karti.png");
            DiziDoldur(v.FindPropertyRelative("ikonlar"), StillhouseUygulama.IkonAdlari.Select(a => (Object)Doku(IkonKlasoru + a + ".png")).ToArray());
            v.FindPropertyRelative("baslikFont").objectReferenceValue = FontAl(FontKlasoru + "Rajdhani-Bold.ttf");
            v.FindPropertyRelative("govdeFont").objectReferenceValue = FontAl(FontKlasoru + "Rajdhani-Medium.ttf");
            v.FindPropertyRelative("monoFont").objectReferenceValue = FontAl(FontKlasoru + "ShareTechMono-Regular.ttf");
            v.FindPropertyRelative("hayalet").objectReferenceValue = ShaderBul("ARaki/HayaletCozulme");
            v.FindPropertyRelative("golge").objectReferenceValue = ShaderBul("ARaki/TemasGolgesi");
            v.FindPropertyRelative("yama").objectReferenceValue = ShaderBul("ARaki/DuvarYama");
            v.FindPropertyRelative("efekt").objectReferenceValue = ShaderBul("ARaki/StillhouseEfekt");
            v.FindPropertyRelative("kutu").objectReferenceValue = ShaderBul("ARaki/KutuCizgi");
            v.FindPropertyRelative("lit").objectReferenceValue = ShaderBul("Universal Render Pipeline/Lit");
            v.FindPropertyRelative("sahaKitabi").objectReferenceValue = wiki;
            // Tılsım HUD madalyonu
            v.FindPropertyRelative("tilsimHudModel").objectReferenceValue = Model("Esyalar/tilsim_madalyon");
            v.FindPropertyRelative("tilsimMalzeme").objectReferenceValue = TilsimMalzemesi();
            v.FindPropertyRelative("tilsimHale").objectReferenceValue = TilsimDoku(TilsimYolu + "_hale.png", TextureImporterType.Default, false);
            v.FindPropertyRelative("tilsimIsi").objectReferenceValue = TilsimDoku(TilsimYolu + "_isi.png", TextureImporterType.Default, false);
            v.FindPropertyRelative("tilsimKenar").objectReferenceValue = AssetDatabase.LoadAssetAtPath<TextAsset>(TilsimYolu + "_kenar.json");
            v.FindPropertyRelative("tilsimEfekt").objectReferenceValue = ShaderBul("ARaki/TilsimEfekt");
        }

        const string TilsimYolu = Modeller + "Esyalar/tilsim_madalyon";

        /// <summary>Tılsım madalyonunun URP Lit malzemesi: albedo + normal + ışıma haritası, alfa kesimli.
        /// Anahtar kelimeler burada (editörde) açılır ki derlemede shader varyantları atılmasın.</summary>
        static Material TilsimMalzemesi()
        {
            string yol = TilsimYolu + ".mat";
            var m = AssetDatabase.LoadAssetAtPath<Material>(yol);
            if (m == null)
            {
                m = new Material(Shader.Find("Universal Render Pipeline/Lit")) { name = "tilsim_madalyon" };
                AssetDatabase.CreateAsset(m, yol);
            }
            m.SetTexture("_BaseMap", TilsimDoku(TilsimYolu + "_albedo.png", TextureImporterType.Default, true));
            m.SetColor("_BaseColor", Color.white);
            m.SetFloat("_AlphaClip", 1f);
            m.SetFloat("_Cutoff", 0.5f);
            m.EnableKeyword("_ALPHATEST_ON");
            m.renderQueue = (int)UnityEngine.Rendering.RenderQueue.AlphaTest;
            m.SetTexture("_BumpMap", TilsimDoku(TilsimYolu + "_normal.png", TextureImporterType.NormalMap, false));
            m.SetFloat("_BumpScale", 1f);
            m.EnableKeyword("_NORMALMAP");
            m.SetTexture("_EmissionMap", TilsimDoku(TilsimYolu + "_isima.png", TextureImporterType.Default, true));
            m.SetColor("_EmissionColor", new Color(0.02f, 0.04f, 0.06f));
            m.EnableKeyword("_EMISSION");
            m.globalIlluminationFlags = MaterialGlobalIlluminationFlags.RealtimeEmissive;
            m.SetFloat("_Metallic", 0.6f);      // HUD'da yansıyacak ortam az: tam metal kararır
            m.SetFloat("_Smoothness", 0.55f);
            EditorUtility.SetDirty(m);
            return m;
        }

        /// <summary>Tılsım dokusunu doğru içe aktarma ayarıyla yükler (normal haritası, sRGB, kenar kıskacı).</summary>
        static Texture2D TilsimDoku(string yol, TextureImporterType tur, bool srgb)
        {
            var imp = AssetImporter.GetAtPath(yol) as TextureImporter;
            if (imp != null)
            {
                bool degisti = false;
                if (imp.textureType != tur) { imp.textureType = tur; degisti = true; }
                if (tur == TextureImporterType.Default && imp.sRGBTexture != srgb) { imp.sRGBTexture = srgb; degisti = true; }
                if (imp.wrapMode != TextureWrapMode.Clamp) { imp.wrapMode = TextureWrapMode.Clamp; degisti = true; }
                if (srgb && !imp.alphaIsTransparency) { imp.alphaIsTransparency = true; degisti = true; }
                if (degisti) imp.SaveAndReimport();
            }
            return Doku(yol);
        }

        static void SesleriDoldur(StillhouseSesKontrol ses, StillhouseOyunYonetici yonetici)
        {
            var so = new SerializedObject(ses);
            so.FindProperty("yonetici").objectReferenceValue = yonetici;
            void Bagla(string alan, string klip) => so.FindProperty(alan).objectReferenceValue = Ses(klip);

            // Ofis müziği ve ortam
            Bagla("muzikOfisNormalDongu", "muzik_ofis_normal_dongu");
            Bagla("muzikOfisTasmaDongu",  "muzik_ofis_tasma_dongu");
            Bagla("ofisFloresanDongu",    "ofis_floresan_dongu");
            Bagla("ortamStillhouseDongu", "ortam_stillhouse_dongu");
            Bagla("motorRobotDongu",      "motor_robot_dongu");
            Bagla("elektrikParazitDongu", "elektrik_parazit_dongu");

            // Robot, arayüz ve ofis efektleri
            Bagla("farAc",             "far_ac");
            Bagla("farKapat",          "far_kapat");
            Bagla("vitesDegis",        "vites_degis");
            Bagla("agirCekimGir",      "agir_cekim_gir");
            Bagla("agirCekimCik",      "agir_cekim_cik");
            Bagla("cemberSec",         "cember_sec");
            Bagla("defterSayfa",       "defter_sayfa");
            Bagla("fotografDeklansor", "fotograf_deklansor");
            Bagla("raporDaktiloTus",   "rapor_daktilo_tus");
            Bagla("raporDamga",        "rapor_damga");
            Bagla("epostaBildirim",    "eposta_bildirim");
            Bagla("portalAcilis",      "portal_acilis");
            Bagla("kuleSaklan",        "kule_saklan");
            Bagla("kuleTamirDongu",    "kule_tamir_dongu");
            Bagla("donanimUyariBip",   "donanim_uyari_bip");
            Bagla("frenUyari",         "fren_uyari");
            Bagla("bataryaDusuk",      "batarya_dusuk");
            Bagla("telsizCizirtiKisa", "telsiz_cizirti_kisa");
            Bagla("hasarCarpisma",     "hasar_carpisma");
            Bagla("tasmaUyari",        "tasma_uyari");

            // Alet ve yakalama
            Bagla("tilsimUgultu",         "tilsim_ugultu");
            Bagla("termometreSogukUyari", "termometre_soguk_uyari");
            Bagla("diyapazonTini",        "diyapazon_tini");
            Bagla("tuzDokme",             "tuz_dokme");
            Bagla("mumSonme",             "mum_sonme");
            Bagla("ampulPatlama",         "ampul_patlama");
            Bagla("prizmaIsikYansima",    "prizma_isik_yansima");
            Bagla("termosKapak",          "termos_kapak");
            Bagla("fanusKapanma",         "fanus_kapanma");
            Bagla("gramofonKayitDongu",   "gramofon_kayit_dongu");
            Bagla("aynaParlama",          "ayna_parlama");
            Bagla("leydenSarjDongu",      "leyden_sarj_dongu");
            Bagla("yakalamaBasarili",     "yakalama_basarili");
            Bagla("yakalamaBasarisiz",    "yakalama_basarisiz");

            // 10 yaratık ses imzası
            Bagla("karakoncolosNefes",    "karakoncolos_nefes");
            Bagla("koboldKikirdama",      "kobold_kikirdama");
            Bagla("gremlinMekanikTirmik", "gremlin_mekanik_tirmik");
            Bagla("ifritAlevHarlama",     "ifrit_alev_harlama");
            Bagla("barghestUluma",        "barghest_uluma");
            Bagla("changelingFisilti",    "changeling_fisilti");
            Bagla("lampadEzgi",           "lampad_ezgi");
            Bagla("dullahanNalUzak",      "dullahan_nal_uzak");
            Bagla("kikimoraTikirtilar",   "kikimora_tikirtilar");
            Bagla("wispTitresim",         "wisp_titresim");

            // Ek korku ve etkileşim efektleri
            Bagla("yaratikBelirme",       "yaratik_belirme");
            Bagla("yaratikSaldiriUyari",  "yaratik_saldiri_uyari");
            Bagla("kalpAtisiDongu",       "kalp_atisi_dongu");
            Bagla("aletBirak",            "alet_birak");
            Bagla("aletAl",               "alet_al");
            Bagla("evGicirti",            "ev_gicirti");

            so.ApplyModifiedPropertiesWithoutUndo();
        }

        static TextAsset WikiKopyala()
        {
            string kaynak = Path.GetFullPath(Path.Combine(Application.dataPath, "..", "..", "docs", "oyun-wiki.md"));
            string tamHedef = Path.GetFullPath(Path.Combine(Application.dataPath, "..", WikiHedef));
            if (File.Exists(kaynak))
            {
                Directory.CreateDirectory(Path.GetDirectoryName(tamHedef)!);
                File.Copy(kaynak, tamHedef, true);
                AssetDatabase.ImportAsset(WikiHedef);
            }
            else
            {
                Debug.LogWarning("[StillhouseSahneKurucu] wiki bulunamadı: " + kaynak);
            }
            return AssetDatabase.LoadAssetAtPath<TextAsset>(WikiHedef);
        }

        static void H264EklentileriniAyarla()
        {
            void Ayarla(string yol, System.Action<PluginImporter> f)
            {
                var imp = AssetImporter.GetAtPath(yol) as PluginImporter;
                if (imp == null) { Debug.LogWarning("[StillhouseSahneKurucu] eklenti yok: " + yol); return; }
                imp.SetCompatibleWithAnyPlatform(false);
                f(imp);
                imp.SaveAndReimport();
            }
            Ayarla("Assets/Plugins/x86_64/openh264.dll", imp =>
            {
                imp.SetCompatibleWithEditor(true);
                imp.SetEditorData("CPU", "x86_64");
                imp.SetEditorData("OS", "Windows");
                imp.SetCompatibleWithPlatform(BuildTarget.StandaloneWindows64, true);
            });
            Ayarla("Assets/Plugins/Android/arm64-v8a/libopenh264.so", imp =>
            {
                imp.SetCompatibleWithPlatform(BuildTarget.Android, true);
                imp.SetPlatformData(BuildTarget.Android, "CPU", "ARM64");
            });
            Ayarla("Assets/Plugins/Android/arm64-v8a/libaraki_konum.so", imp =>
            {
                imp.SetCompatibleWithPlatform(BuildTarget.Android, true);
                imp.SetPlatformData(BuildTarget.Android, "CPU", "ARM64");
            });
        }

        static void DiziDoldur(SerializedProperty dizi, Object[] ogeler)
        {
            dizi.arraySize = ogeler.Length;
            for (int i = 0; i < ogeler.Length; i++)
                dizi.GetArrayElementAtIndex(i).objectReferenceValue = ogeler[i];
        }

        static GameObject Model(string yol)
        {
            var g = AssetDatabase.LoadAssetAtPath<GameObject>(Modeller + yol + ".glb");
            if (g == null) Debug.LogWarning("[StillhouseSahneKurucu] model yok: " + yol);
            return g;
        }

        static AudioClip Ses(string ad)
        {
            var k = AssetDatabase.LoadAssetAtPath<AudioClip>(Sesler + ad + ".wav");
            if (k == null) Debug.LogWarning("[StillhouseSahneKurucu] ses yok: " + ad);
            return k;
        }

        static Texture2D Doku(string yol)
        {
            var t = AssetDatabase.LoadAssetAtPath<Texture2D>(yol);
            if (t == null) Debug.LogWarning("[StillhouseSahneKurucu] doku yok: " + yol);
            return t;
        }

        static Texture2D PortreDoku(string yol)
        {
            var imp = AssetImporter.GetAtPath(yol) as TextureImporter;
            if (imp != null && (!imp.alphaIsTransparency || imp.mipmapEnabled || imp.textureType != TextureImporterType.GUI))
            {
                imp.textureType = TextureImporterType.GUI;
                imp.alphaIsTransparency = true;
                imp.mipmapEnabled = false;
                imp.maxTextureSize = 512;
                imp.SaveAndReimport();
            }
            return Doku(yol);
        }

        static Font FontAl(string yol)
        {
            var f = AssetDatabase.LoadAssetAtPath<Font>(yol);
            if (f == null) Debug.LogWarning("[StillhouseSahneKurucu] font yok: " + yol);
            return f;
        }

        static Shader ShaderBul(string ad)
        {
            var s = Shader.Find(ad);
            if (s == null) Debug.LogWarning("[StillhouseSahneKurucu] shader yok: " + ad);
            return s;
        }

        static Material ArkaPlanMalzemesi()
        {
            var m = AssetDatabase.LoadAssetAtPath<Material>(ArkaPlanMat);
            if (m != null) return m;
            m = new Material(ShaderBul("ARaki/FenerKaranlik"));
            AssetDatabase.CreateAsset(m, ArkaPlanMat);
            return m;
        }
    }
}
