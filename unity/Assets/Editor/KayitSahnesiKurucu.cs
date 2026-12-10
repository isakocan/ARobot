using System.IO;
using ARaki.AR;
using Unity.InferenceEngine;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace ARaki.EditorTools
{
    /// <summary>
    /// Robotu açmadan test sahnesi (Scenes/KayitTest.unity): oda_15fps kaydı canlı akış gibi oynar, üstünde
    /// iki yaratık (yürür, durur, eşyaya girip erir), iki eşya, robotun önü, derinlikle örtme, fener/karanlık,
    /// kamera uyumu ve sesler çalışır. Yollar: tools/unity_aktar/sahne_yolu.py.
    /// Kayıt önce tools/unity_aktar/kayit_aktar.py ile hazırlanır (varsayılan yer: veri_setleri/unity/oda_15fps).
    /// Komut satırı (ekran görüntüsü alıp çıkar, -quit verme):
    ///   ARAKI_SHOT_DIR=... Unity -batchmode -projectPath unity -executeMethod ARaki.EditorTools.KayitSahnesiKurucu.KurVeCek
    /// </summary>
    public static class KayitSahnesiKurucu
    {
        const string SahneYolu = "Assets/_Project/Scenes/KayitTest.unity";
        const string Modeller = "Assets/_Project/Art/Modeller/";
        const string Sesler = "Assets/_Project/Audio/Stillhouse/";
        const string MalzemeYolu = "Assets/_Project/Art/Materials/KayitArkaPlan.mat";
        const string MidasOnnx = "Assets/_Project/Models/midas_v21_small_256.onnx";
        const string MidasFp16 = "Assets/_Project/Models/midas_v21_small_256_fp16.sentis";

        // Sade sahne: iki yaratık yolunda yürür/durur/eşyaya girip erir (Data/sahne_yolu.json), yerde iki eşya.
        // ad, boy (m), havada (m), ses, saydamlık (1 katı), yürüme klibi
        static readonly (string ad, float boy, float havada, string ses, float saydam, string yuru)[] Yaratiklar =
        {
            ("Barghest", 0.24f, 0f, "barghest_uluma", 0.82f, "Walk"),
            ("Ifrit", 0.38f, 0.05f, "ifrit_alev_harlama", 0.75f, "Glide"),
        };

        // Yerdeki eşyalar (tur aletleri): sahne_yolu.json'daki iki açık zemin noktasına
        static readonly (string ad, float boy)[] Esyalar = { ("mum", 0.13f), ("tuz", 0.11f) };

        const string YolJson = "Assets/_Project/Data/sahne_yolu.json";

        [MenuItem("ARaki/Sahne/Kayıt test sahnesi")]
        public static void Kur()
        {
            var sahne = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);

            var kamGo = new GameObject("KayitKamera") { tag = "MainCamera" };
            var kam = kamGo.AddComponent<Camera>();
            kam.clearFlags = CameraClearFlags.SolidColor;
            kam.backgroundColor = Color.black;
            kam.nearClipPlane = 0.02f;
            kam.farClipPlane = 20f;
            kamGo.AddComponent<AudioListener>();

            var arka = GameObject.CreatePrimitive(PrimitiveType.Quad);
            arka.name = "KameraGoruntusu";
            Object.DestroyImmediate(arka.GetComponent<Collider>());
            var arkaR = arka.GetComponent<MeshRenderer>();
            arkaR.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            arkaR.sharedMaterial = ArkaPlanMalzemesi();

            var sistemGo = new GameObject("DerinlikSistemi");
            var sistem = sistemGo.AddComponent<DerinlikGorunurlukSistemi>();
            var so = new SerializedObject(sistem);
            so.FindProperty("kameraTransform").objectReferenceValue = kam.transform;
            so.FindProperty("kameraYukseklikM").floatValue = 0.1721f;
            so.FindProperty("kameraEgimDerece").floatValue = 4f;
            so.FindProperty("yatayFovDerece").floatValue = 95f;
            so.ApplyModifiedPropertiesWithoutUndo();

            var oynaticiGo = new GameObject("KayitOynatici");
            var oynatici = oynaticiGo.AddComponent<KayitOynatici>();
            so = new SerializedObject(oynatici);
            so.FindProperty("kamera").objectReferenceValue = kam;
            so.FindProperty("arkaPlan").objectReferenceValue = arkaR;
            so.FindProperty("derinlikSistemi").objectReferenceValue = sistem;
            so.FindProperty("kameraUyumu").objectReferenceValue = oynaticiGo.AddComponent<KameraUyumu>();
            var midasModel = MidasHazirla();
            if (midasModel != null)
            {
                var midas = oynaticiGo.AddComponent<MidasDerinlik>();
                midas.Ayarla(midasModel, 95f, 4f, 0.1721f);
                so.FindProperty("canliDerinlik").objectReferenceValue = midas;
            }
            so.ApplyModifiedPropertiesWithoutUndo();

            var duzenGo = new GameObject("SahneDuzeni");
            var duzen = duzenGo.AddComponent<KayitSahnesiDuzeni>();
            so = new SerializedObject(duzen);
            so.FindProperty("oynatici").objectReferenceValue = oynatici;
            so.FindProperty("derinlik").objectReferenceValue = sistem;
            so.FindProperty("ortamDongu").objectReferenceValue = Ses("ortam_stillhouse_dongu");
            so.FindProperty("motorDongu").objectReferenceValue = Ses("motor_robot_dongu");
            so.FindProperty("sahneYolu").objectReferenceValue = AssetDatabase.LoadAssetAtPath<TextAsset>(YolJson);
            so.FindProperty("robotModel").objectReferenceValue = Model("Esyalar/robot");
            so.FindProperty("hayaletShader").objectReferenceValue = Shader.Find("ARaki/HayaletCozulme");
            so.FindProperty("golgeShader").objectReferenceValue = Shader.Find("ARaki/TemasGolgesi");
            so.FindProperty("kutuShader").objectReferenceValue = Shader.Find("ARaki/KutuCizgi");
            var yl = so.FindProperty("yaratiklar");
            yl.arraySize = Yaratiklar.Length;
            for (int i = 0; i < Yaratiklar.Length; i++)
            {
                var (ad, boy, havada, ses, saydam, yuru) = Yaratiklar[i];
                var e = yl.GetArrayElementAtIndex(i);
                Doldur(e, ad, Model("Yaratiklar/" + ad), boy, havada, Ses(ses));
                e.FindPropertyRelative("saydamlik").floatValue = saydam;
                e.FindPropertyRelative("yuruKlibi").stringValue = yuru;
            }
            var el = so.FindProperty("esyalar");
            el.arraySize = Esyalar.Length;
            for (int i = 0; i < Esyalar.Length; i++)
            {
                var e = el.GetArrayElementAtIndex(i);
                Doldur(e, Esyalar[i].ad, Model("Esyalar/" + Esyalar[i].ad), Esyalar[i].boy, 0f, null);
                e.FindPropertyRelative("saydamlik").floatValue = 1f;
            }
            so.ApplyModifiedPropertiesWithoutUndo();

            Directory.CreateDirectory(Path.GetDirectoryName(SahneYolu));
            EditorSceneManager.SaveScene(sahne, SahneYolu);
            Debug.Log("[KayitSahnesiKurucu] kaydedildi: " + SahneYolu);
        }

        /// <summary>Sahneyi kurar ve oynatır, KayitSahnesiDuzeni ekran görüntülerini alıp editörü kapatır.</summary>
        public static void KurVeCek()
        {
            Kur();
            EditorApplication.EnterPlaymode();
        }

        /// <summary>
        /// Telefon için ayrı uygulama (Kayıt Test, com.bitirme.kayittest): build/KayitTest.apk.
        /// Kayıt adb ile /sdcard/Android/data/com.bitirme.kayittest/files/oda_15fps klasörüne atılır.
        /// </summary>
        [MenuItem("ARaki/Derle/Kayıt test: Android")]
        public static void Android()
        {
            if (!File.Exists(SahneYolu)) Kur();
            string cikti = Path.GetFullPath(Path.Combine(Application.dataPath, "..", "..", "build", "KayitTest.apk"));
            var nt = UnityEditor.Build.NamedBuildTarget.Android;
            string urun = PlayerSettings.productName;
            string kimlik = PlayerSettings.GetApplicationIdentifier(nt);
            var yon = PlayerSettings.defaultInterfaceOrientation;
            try
            {
                PlayerSettings.productName = "Kayıt Test";
                PlayerSettings.SetApplicationIdentifier(nt, "com.bitirme.kayittest");
                PlayerSettings.SetScriptingBackend(nt, ScriptingImplementation.IL2CPP);
                PlayerSettings.Android.targetArchitectures = AndroidArchitecture.ARM64;
                PlayerSettings.defaultInterfaceOrientation = UIOrientation.LandscapeLeft;
                EditorUserBuildSettings.buildAppBundle = false;
                Directory.CreateDirectory(Path.GetDirectoryName(cikti));
                var rapor = BuildPipeline.BuildPlayer(new BuildPlayerOptions
                {
                    scenes = new[] { SahneYolu },
                    locationPathName = cikti,
                    target = BuildTarget.Android,
                    options = BuildOptions.None,
                });
                var s = rapor.summary;
                Debug.Log($"[KayitSahnesiKurucu] Android: {s.result}, {s.totalSize / (1024 * 1024)} MB, {s.totalTime.TotalSeconds:0} sn -> {cikti}");
                if (s.result != UnityEditor.Build.Reporting.BuildResult.Succeeded && Application.isBatchMode) EditorApplication.Exit(1);
            }
            finally
            {
                PlayerSettings.productName = urun;
                PlayerSettings.SetApplicationIdentifier(nt, kimlik);
                PlayerSettings.defaultInterfaceOrientation = yon;
            }
        }

        /// <summary>
        /// MiDaS'ı FP16 ağırlıklı .sentis olarak hazırlar (ONNX'in yarı boyu, telefonda FP16 GPU).
        /// ONNX: isl-org/MiDaS v2_1 model-small.onnx, git'e girmez. .sentis git'te durur.
        /// </summary>
        [MenuItem("ARaki/Model/MiDaS FP16 hazırla")]
        public static ModelAsset MidasHazirla()
        {
            var hazir = AssetDatabase.LoadAssetAtPath<ModelAsset>(MidasFp16);
            if (hazir != null) return hazir;
            var onnx = AssetDatabase.LoadAssetAtPath<ModelAsset>(MidasOnnx);
            if (onnx == null)
            {
                Debug.LogWarning("[KayitSahnesiKurucu] MiDaS yok: " + MidasOnnx + " (canlı derinlik kapalı)");
                return null;
            }
            var m = ModelLoader.Load(onnx);
            ModelQuantizer.QuantizeWeights(QuantizationType.Float16, ref m);
            ModelWriter.Save(MidasFp16, m);
            AssetDatabase.ImportAsset(MidasFp16);
            Debug.Log("[KayitSahnesiKurucu] MiDaS FP16 yazıldı: " + MidasFp16);
            return AssetDatabase.LoadAssetAtPath<ModelAsset>(MidasFp16);
        }

        static void Doldur(SerializedProperty e, string ad, GameObject model, float boy, float havada, AudioClip ses)
        {
            e.FindPropertyRelative("ad").stringValue = ad;
            e.FindPropertyRelative("model").objectReferenceValue = model;
            e.FindPropertyRelative("boyM").floatValue = boy;
            e.FindPropertyRelative("havadaM").floatValue = havada;
            e.FindPropertyRelative("ses").objectReferenceValue = ses;
            if (model == null) Debug.LogWarning("[KayitSahnesiKurucu] model yok: " + ad);
        }

        static GameObject Model(string yol) => AssetDatabase.LoadAssetAtPath<GameObject>(Modeller + yol + ".glb");

        static AudioClip Ses(string ad)
        {
            var k = AssetDatabase.LoadAssetAtPath<AudioClip>(Sesler + ad + ".wav");
            if (k == null) Debug.LogWarning("[KayitSahnesiKurucu] ses yok: " + ad);
            return k;
        }

        static Material ArkaPlanMalzemesi()
        {
            var m = AssetDatabase.LoadAssetAtPath<Material>(MalzemeYolu);
            if (m != null) return m;
            m = new Material(Shader.Find("ARaki/FenerKaranlik"));
            AssetDatabase.CreateAsset(m, MalzemeYolu);
            return m;
        }
    }
}
