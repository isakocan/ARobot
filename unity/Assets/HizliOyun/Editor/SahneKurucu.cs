using System.IO;
using System.Linq;
using ARaki.AR;
using ARaki.EditorTools;
using ARaki.Robot;
using ARaki.Stillhouse;
using ARaki.Video;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace HizliOyun.EditorTools
{
    /// <summary>Hızlı oyunun sahnesini kurar ve derler (tools/hizli_oyun/derle.sh). Stillhouse'a dokunmaz.</summary>
    public static class SahneKurucu
    {
        public const string Kok = "Assets/HizliOyun/", Varlik = Kok + "Varlik/";
        const string SahneYolu = Kok + "Sahne/HizliOyun.unity";
        const string Kimlik = "com.bitirme.hizlioyun";

        static readonly string[] Araclar = { "vehicle-truck-red", "vehicle-truck-green", "vehicle-truck-purple", "vehicle-truck-yellow", "vehicle-motorcycle" };
        static readonly string[] Sesler =
        {
            "engine.ogg", "skid.ogg", "impact.ogg", "arayuz/click1.wav",
            "dijital/powerUp2.mp3", "dijital/powerUp7.mp3", "dijital/powerUp11.mp3", "dijital/phaserUp3.mp3", "dijital/phaserUp5.mp3", "dijital/phaserDown2.mp3",
            "dijital/lowDown.mp3", "dijital/twoTone2.mp3", "dijital/tone1.mp3", "dijital/threeTone2.mp3",
            "dijital/pepSound1.mp3", "dijital/pepSound2.mp3", "dijital/pepSound3.mp3", "dijital/pepSound4.mp3", "dijital/pepSound5.mp3",
            "dijital/phaseJump2.mp3", "dijital/laser3.mp3", "dijital/laser6.mp3", "dijital/highUp.mp3", "dijital/powerUp10.mp3",
            "fanfar/jingles_HIT05.ogg", "fanfar/jingles_PIZZA07.ogg", "fanfar/jingles_STEEL10.ogg", "fanfar/jingles_SAX07.ogg",
            "arayuz/switch14.wav", "dijital/phaserUp4.mp3", "dijital/phaseJump3.mp3", "dijital/powerUp12.mp3", "dijital/spaceTrash1.mp3",
        };

        [MenuItem("HizliOyun/Sahne kur")]
        public static void Kur()
        {
            AssetDatabase.Refresh();
            RobotSceneBuilder.WriteFirmwareData();
            H264Ayarla();
            var sahne = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            RenderSettings.fog = false;
            RenderSettings.skybox = null;

            var kamGo = new GameObject("AnaKamera") { tag = "MainCamera" };
            var kam = kamGo.AddComponent<Camera>();
            kam.clearFlags = CameraClearFlags.SolidColor;
            kam.backgroundColor = Color.black;
            kam.nearClipPlane = 0.02f;
            kam.farClipPlane = 20f;
            kamGo.AddComponent<AudioListener>();
            var urp = kamGo.AddComponent<UniversalAdditionalCameraData>();
            urp.renderPostProcessing = false;
            urp.renderShadows = false;

            var arka = GameObject.CreatePrimitive(PrimitiveType.Quad);
            arka.name = "KameraGoruntusu";
            Object.DestroyImmediate(arka.GetComponent<Collider>());
            var arkaR = arka.GetComponent<MeshRenderer>();
            arkaR.sharedMaterial = Yukle<Material>("Assets/_Project/Art/Materials/KayitArkaPlan.mat");
            Golgesiz(arkaR);

            var derinlik = new GameObject("DerinlikSistemi").AddComponent<DerinlikGorunurlukSistemi>();
            var so = new SerializedObject(derinlik);
            so.FindProperty("kameraTransform").objectReferenceValue = kam.transform;
            so.FindProperty("kameraYukseklikM").floatValue = CanliOnKamera.KameraYukseklik;
            so.FindProperty("kameraEgimDerece").floatValue = CanliOnKamera.Egim;
            so.FindProperty("yatayFovDerece").floatValue = CanliOnKamera.YatayFov;
            so.ApplyModifiedPropertiesWithoutUndo();

            var goruntu = new GameObject("Goruntu");
            var uyum = goruntu.AddComponent<KameraUyumu>();
            MidasDerinlik midas = null;
            var model = KayitSahnesiKurucu.MidasHazirla();
            if (model != null)
            {
                midas = goruntu.AddComponent<MidasDerinlik>();
                midas.Ayarla(model, CanliOnKamera.YatayFov, CanliOnKamera.Egim, CanliOnKamera.KameraYukseklik);
            }

            // Robot kapalı durur: RealRobotLink açılır açılmaz robotu kendisi arar, bunu yalnız ekip menüsü başlatır
            var robotGo = new GameObject("Robot");
            robotGo.SetActive(false);
            var kureGo = new GameObject("Panorama", typeof(MeshFilter), typeof(MeshRenderer));
            kureGo.transform.SetParent(robotGo.transform, false);
            var kureR = kureGo.GetComponent<MeshRenderer>();
            kureR.sharedMaterial = Yukle<Material>("Assets/_Project/Art/Materials/Robot360.mat");
            Golgesiz(kureR);
            robotGo.AddComponent<AudioSource>();
            var buzzer = robotGo.AddComponent<BuzzerSynth>();
            var link = robotGo.AddComponent<RealRobotLink>();
            Bagla(link, "buzzer", buzzer);
            var video = robotGo.AddComponent<RobotVideo>();
            Bagla(video, "yuvShader", Golge("ARaki/YuvToRgb"));
            Bagla(video, "robot", link);
            Bagla(video, "target", kureR);
            var mount = robotGo.AddComponent<RobotCameraMount>();
            Bagla(mount, "robot", link);
            Bagla(mount, "sphere", kureR);

            var oyunGo = new GameObject("HizliOyun");
            var v = oyunGo.AddComponent<Varliklar>();
            Doldur(v);
            var u = oyunGo.AddComponent<Uygulama>();
            u.varliklar = v; u.kamera = kam; u.arkaPlan = arkaR; u.derinlik = derinlik; u.uyum = uyum;
            u.midas = midas; u.link = link; u.video = video; u.kure = kureR;

            Directory.CreateDirectory(Path.GetDirectoryName(SahneYolu)!);
            EditorSceneManager.SaveScene(sahne, SahneYolu);
            AssetDatabase.SaveAssets();
            Debug.Log("[SahneKurucu] sahne hazır");
        }

        static void Doldur(Varliklar v)
        {
            v.yaratiklar = Directory.GetFiles(Varlik + "Yaratiklar", "*.fbx").Select(y => y.Replace('\\', '/')).OrderBy(y => y, System.StringComparer.Ordinal).Select(yol =>
            {
                string ad = Path.GetFileNameWithoutExtension(yol);
                return new Varliklar.YaratikVarligi
                {
                    ad = ad,
                    model = Yukle<GameObject>(yol),
                    doku = Yukle<Texture2D>($"{Varlik}Yaratiklar/{ad}_Texture.png"),
                    klipler = AssetDatabase.LoadAllAssetsAtPath(yol).OfType<AnimationClip>().Where(k => !k.name.StartsWith("__", System.StringComparison.Ordinal)).ToArray(),
                };
            }).ToArray();
            v.araclar = Araclar.Select(a => Yukle<GameObject>($"{Varlik}Araclar/{a}.glb")).ToArray();
            v.aracDokusu = Yukle<Texture2D>(Varlik + "Araclar/Textures/colormap.png");
            v.aracBoyalari = Directory.GetFiles(Varlik + "Araclar/Textures", "colormap-*.png").Select(y => y.Replace('\\', '/')).OrderBy(y => y, System.StringComparer.Ordinal).Select(Yukle<Texture2D>).ToArray();
            var temelSes = Sesler.Select(s => Yukle<AudioClip>(Varlik + "Ses/" + s));
            string dublajKlasor = Varlik + "Ses/dublaj";
            var dublajSes = Directory.Exists(dublajKlasor)
                ? Directory.GetFiles(dublajKlasor, "*.ogg").Select(y => y.Replace('\\', '/')).OrderBy(y => y, System.StringComparer.Ordinal).Select(Yukle<AudioClip>)
                : Enumerable.Empty<AudioClip>();
            v.sesler = temelSes.Concat(dublajSes).Where(s => s != null).ToArray();
            v.muzikYaris = Yukle<AudioClip>(Varlik + "Muzik/yaris.ogg");
            v.muzikYakala = Yukle<AudioClip>(Varlik + "Muzik/av.mp3");
            v.muzikMenu = Yukle<AudioClip>(Varlik + "Muzik/menu.mp3");
            v.buyukYazi = Yukle<Font>(Varlik + "Font/Kanit-BlackItalic.ttf");
            v.kucukYazi = Yukle<Font>(Varlik + "Font/Kanit-ExtraBold.ttf");
            v.toon = Golge("HizliOyun/Toon");
            v.pist = Golge("HizliOyun/Pist");
            v.parcacik = Golge("HizliOyun/Parcacik");
            v.cizgi = Golge("HizliOyun/Cizgi");
            v.hayalet = Golge("HizliOyun/Hayalet");
            v.arka = Golge("HizliOyun/Arka");
            v.ciftMercek = Golge("HizliOyun/CiftMercek");
            v.cimen = Golge("HizliOyun/Cimen"); v.cimenYaprak = Golge("HizliOyun/CimenYaprak");
            v.dunyaIsik = Golge("HizliOyun/DunyaIsik"); v.dunyaBoya = Golge("HizliOyun/DunyaBoya"); v.dunyaBina = Golge("HizliOyun/DunyaBina"); v.dunyaHale = Golge("HizliOyun/DunyaHale"); v.dunyaZemin = Golge("HizliOyun/DunyaZemin");
            v.dunyaGecit = Golge("HizliOyun/DunyaGecit"); v.dunyaAlev = Golge("HizliOyun/DunyaAlev"); v.dunyaAyna = Golge("HizliOyun/DunyaAyna"); v.dunyaGezegen = Golge("HizliOyun/DunyaGezegen");
            v.govdeler = new[] { "spor", "buggy", "formula", "klasik" }.Select(a => Yukle<GameObject>($"{Kok}Model/{a}.fbx")).ToArray(); v.kokpit = Yukle<GameObject>(Kok + "Model/kokpit.fbx");
            v.park = Directory.GetFiles(Varlik + "Park", "*.fbx").Select(y => y.Replace('\\', '/')).OrderBy(y => y, System.StringComparer.Ordinal).Select(Yukle<GameObject>).ToArray();
            v.parkDokusu = Yukle<Texture2D>(Varlik + "Park/park.png");
            v.temasGolgesi = Golge("ARaki/TemasGolgesi");
        }

        [MenuItem("HizliOyun/Derle: Windows")]
        public static void Windows()
        {
            Kur();
            PlayerSettings.fullScreenMode = FullScreenMode.Windowed;
            PlayerSettings.defaultScreenWidth = 1600;
            PlayerSettings.defaultScreenHeight = 720;
            PlayerSettings.resizableWindow = true;
            PlayerSettings.enableFrameTimingStats = true;
            PlayerSettings.SetScriptingBackend(NamedBuildTarget.Standalone, ScriptingImplementation.Mono2x);
            Derle(BuildTarget.StandaloneWindows64, NamedBuildTarget.Standalone, "HizliOyun/HizliOyun.exe");
        }

        [MenuItem("HizliOyun/Derle: Android")]
        public static void Android()
        {
            Kur();
            PlayerSettings.enableFrameTimingStats = true;
            PlayerSettings.SetScriptingBackend(NamedBuildTarget.Android, ScriptingImplementation.IL2CPP);
            PlayerSettings.Android.targetArchitectures = AndroidArchitecture.ARM64;
            PlayerSettings.Android.forceInternetPermission = true;
            EditorUserBuildSettings.buildAppBundle = false;
            Derle(BuildTarget.Android, NamedBuildTarget.Android, "HizliOyun.apk");
        }

        static void Derle(BuildTarget hedef, NamedBuildTarget nt, string ad)
        {
            string cikti = Path.GetFullPath(Path.Combine(Application.dataPath, "..", "..", "build", ad));
            Directory.CreateDirectory(Path.GetDirectoryName(cikti)!);
            string eskiUrun = PlayerSettings.productName, eskiKimlik = PlayerSettings.GetApplicationIdentifier(nt);
            var eskiYon = PlayerSettings.defaultInterfaceOrientation;
            var eskiSimge = PlayerSettings.GetIcons(nt, IconKind.Application);
            BuildResult sonuc;
            try
            {
                PlayerSettings.productName = Ayarlar.UygulamaAdi;
                PlayerSettings.SetApplicationIdentifier(nt, Kimlik);
                PlayerSettings.defaultInterfaceOrientation = UIOrientation.LandscapeLeft;
                PlayerSettings.insecureHttpOption = InsecureHttpOption.AlwaysAllowed;
                var simge = Yukle<Texture2D>(Varlik + "Simge/simge.png");
                PlayerSettings.SetIcons(nt, Enumerable.Repeat(simge, PlayerSettings.GetIconSizes(nt, IconKind.Application).Length).ToArray(), IconKind.Application);
                var s = BuildPipeline.BuildPlayer(new BuildPlayerOptions { scenes = new[] { SahneYolu }, locationPathName = cikti, target = hedef }).summary;
                sonuc = s.result;
                Debug.Log($"[SahneKurucu] {hedef}: {s.result}, {s.totalSize / (1024 * 1024)} MB, {s.totalTime.TotalSeconds:0} sn -> {cikti}");
            }
            finally
            {
                PlayerSettings.productName = eskiUrun;
                PlayerSettings.SetApplicationIdentifier(nt, eskiKimlik);
                PlayerSettings.defaultInterfaceOrientation = eskiYon;
                PlayerSettings.SetIcons(nt, eskiSimge, IconKind.Application);
            }
            if (sonuc != BuildResult.Succeeded && Application.isBatchMode) EditorApplication.Exit(1);
        }

        static void H264Ayarla()
        {
            void Ayarla(string yol, System.Action<PluginImporter> f)
            {
                if (AssetImporter.GetAtPath(yol) is not PluginImporter imp) { Debug.LogWarning("[SahneKurucu] eklenti yok: " + yol); return; }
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
            foreach (string so in new[] { "libopenh264.so", "libaraki_konum.so" })
                Ayarla("Assets/Plugins/Android/arm64-v8a/" + so, imp =>
                {
                    imp.SetCompatibleWithPlatform(BuildTarget.Android, true);
                    imp.SetPlatformData(BuildTarget.Android, "CPU", "ARM64");
                });
        }

        static void Golgesiz(Renderer r) { r.shadowCastingMode = ShadowCastingMode.Off; r.receiveShadows = false; }

        static void Bagla(Object nesne, string alan, Object deger)
        {
            var so = new SerializedObject(nesne);
            var p = so.FindProperty(alan);
            if (p == null) { Debug.LogError($"[SahneKurucu] alan yok: {nesne.GetType().Name}.{alan}"); return; }
            p.objectReferenceValue = deger;
            so.ApplyModifiedPropertiesWithoutUndo();
        }

        static T Yukle<T>(string yol) where T : Object
        {
            var o = AssetDatabase.LoadAssetAtPath<T>(yol);
            if (o == null) Debug.LogError("[SahneKurucu] varlık yok: " + yol);
            return o;
        }

        static Shader Golge(string ad)
        {
            var s = Shader.Find(ad);
            if (s == null) Debug.LogError("[SahneKurucu] gölgelendirici yok: " + ad);
            return s;
        }
    }
}
