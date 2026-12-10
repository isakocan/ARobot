using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using UnityEngine;

namespace ARaki.AR
{
    /// <summary>
    /// Kayıt test sahnesinin düzeni (sade): iki yaratık önceden hesaplanmış yollarda yürür, durur, yine yürür ve
    /// sonunda gerçek bir eşyanın içine girip erir (tools/unity_aktar/sahne_yolu.py -> Data/sahne_yolu.json).
    /// Yerde iki eşya durur. Ekranın altında robotun önü görünür. Açılışta yükleniyor ekranı, köşede okunur durum
    /// satırı ve düğmeler (durdur/oynat, kutular, fener) vardır. Kutular açıkken her nesnenin sınır kutusu ve yere
    /// değdiği nokta çizilir.
    /// ARAKI_SHOT_DIR varsa seçili karelerin ekran görüntüsünü alıp çıkar, ARAKI_OLCUM varsa sabitlik CSV'si yazar.
    /// </summary>
    public sealed class KayitSahnesiDuzeni : MonoBehaviour
    {
        [Serializable]
        public sealed class Yerlesim
        {
            public string ad;
            public GameObject model;
            public float boyM = 0.25f;
            public float havadaM;
            public AudioClip ses;
            [Range(0f, 1f)] public float saydamlik = 1f;
            public string yuruKlibi;
        }

        [Serializable]
        sealed class YolVerisi
        {
            public float fps;
            public YaratikYolu[] yaratiklar;
            public EsyaYeri[] esyalar;
        }

        [Serializable]
        sealed class YaratikYolu
        {
            public string ad;
            public int bas;
            public float[] x, z, yaw, hiz;
            public int[] durum;
        }

        [Serializable]
        sealed class EsyaYeri
        {
            public float x, z;
        }

        sealed class Aktor
        {
            public YaratikYolu yol;
            public Transform kok;
            public ModelGorunum gorunum;
            public DerinlikliARObjesi obje;
            public int ilkEri = int.MaxValue;
            public int belirSon;
        }

        [SerializeField] KayitOynatici oynatici;
        [SerializeField] DerinlikGorunurlukSistemi derinlik;
        [SerializeField] TextAsset sahneYolu;
        [SerializeField] List<Yerlesim> yaratiklar = new List<Yerlesim>();
        [SerializeField] List<Yerlesim> esyalar = new List<Yerlesim>();
        [SerializeField] GameObject robotModel;
        [SerializeField] float robotEnM = 0.20f;
        [Tooltip("Robot modelinin bu yükseklikten (m) yukarısı çizilmez (direk ve kamera kubbesi kameranın dibinde)")]
        [SerializeField] float robotKesM = 0.10f;
        [Tooltip("Robot önü ekranın alttan en çok bu kadarını kaplar")]
        [SerializeField, Range(0.05f, 0.3f)] float robotEkranOran = 0.12f;
        [SerializeField] Shader hayaletShader;
        [SerializeField] Shader golgeShader;
        [SerializeField] Shader kutuShader;
        [SerializeField] AudioClip ortamDongu;
        [SerializeField] AudioClip motorDongu;
        [SerializeField] bool durumSatiri = true;

        readonly List<Aktor> _aktorler = new List<Aktor>();
        readonly List<int> _koyulanKareler = new List<int>();
        readonly List<GameObject> _esyaKokleri = new List<GameObject>();
        AudioSource _motor;
        Vector3 _oncekiKonum;
        float _motorHiz;
        GUIStyle _stil, _dugme, _baslik, _kucuk;
        bool _yukleniyor = true;
        string _yuklemeDurumu = "Kayıt açılıyor";
        float _yuklemeIlerleme;
        float _fps, _fpsSaat;
        int _fpsKare;
        float _enKotuKareMs;
        int _gcOnceki;
        float _yolFps = 15f;

        public IReadOnlyList<int> KoyulanKareler => _koyulanKareler;

        void Awake()
        {
            ModelGorunum.HayaletShader = hayaletShader;
            ModelGorunum.GolgeShader = golgeShader;
        }

        IEnumerator Start()
        {
            string klasor = Environment.GetEnvironmentVariable("ARAKI_SHOT_DIR");
            string olcum = Environment.GetEnvironmentVariable("ARAKI_OLCUM");
            bool otomatik = !string.IsNullOrEmpty(klasor) || !string.IsNullOrEmpty(olcum);
            Screen.sleepTimeout = SleepTimeout.NeverSleep;
            // Çizim hızı (deneme için değiştirilebilir: Ayar "fps"). Kamera kaydı 15 fps, yaratıklar çizim hızında akar.
            Application.targetFrameRate = int.TryParse(Ayar.Oku("fps", "30"), out int hedefFps) ? hedefFps : 30;
            yield return null; // KayitOynatici.Start kaydı yüklesin
            if (oynatici == null || !oynatici.Hazir)
            {
                if (otomatik) Cik(1);
                _yuklemeDurumu = oynatici != null ? oynatici.Hata : "Kayıt oynatıcı yok";
                yield break;
            }
            oynatici.Oynuyor = false;
            CizimOlceginiAyarla();

            _yuklemeDurumu = "Yaratıklar hazırlanıyor";
            _yuklemeIlerleme = 0.2f;
            yield return null;
            SahneyiKur();
            if (!string.IsNullOrEmpty(Environment.GetEnvironmentVariable("ARAKI_KUP"))) KupTestiKoy();
            yield return null; // ModelGorunum.Start (ölçekleme, yürüme ölçümü) çalışsın
            foreach (var e in _esyaKokleri)
                if (e.TryGetComponent<DerinlikliARObjesi>(out var ob)) ob.EsyayaGirinceErisin = false; // eşya kendi yerinde erimesin
            RobotOnunuKur();

            // Isınma: yaratıklar görünürken birkaç kare çiz (gölgelendiriciler ilk kullanımda derlenir, takılma
            // oyun sırasında değil şimdi, yükleniyor ekranının arkasında olsun)
            _yuklemeDurumu = "Görüntü hazırlanıyor";
            _yuklemeIlerleme = 0.45f;
            foreach (int k in new[] { 250, 450, 0 })
            {
                oynatici.KareGoster(k);
                for (int i = 0; i < 3; i++) yield return null;
            }

            // Derinlik modeli (telefonda LiteRT GPU) ayrı iş parçacığında yüklenir, ekran donmaz
            var midas = oynatici.CanliDerinlik;
            if (midas != null && !otomatik)
            {
                _yuklemeDurumu = "Derinlik modeli yükleniyor";
                float t0 = Time.realtimeSinceStartup;
                while (!midas.Hazir && Time.realtimeSinceStartup - t0 < 15f && midas.Motor != "yok")
                {
                    _yuklemeIlerleme = 0.5f + 0.45f * Mathf.Clamp01((Time.realtimeSinceStartup - t0) / 4f);
                    yield return null;
                }
            }
            _yuklemeIlerleme = 1f;
            _yuklemeDurumu = "Hazır";
            if (ortamDongu != null) DonguKaynagi(ortamDongu, 0.5f);
            if (motorDongu != null) _motor = DonguKaynagi(motorDongu, 0f);
            yield return null;
            _yukleniyor = false;

            if (!string.IsNullOrEmpty(olcum)) StartCoroutine(SabitlikOlcumu(olcum));
            else if (!string.IsNullOrEmpty(klasor)) StartCoroutine(EkranGoruntuleri(klasor));
            else oynatici.Oynuyor = true;
        }

        /// <summary>
        /// Telefonda 3B çizim, kamera görüntüsünün çözünürlüğüne yakın yapılır (640x380 kayıt, ekran 2400x1080):
        /// nesneler görüntüden keskin durmaz, GPU yükü de yarıya iner. Editörde varlık dosyası değişmesin diye dokunulmaz.
        /// </summary>
        void CizimOlceginiAyarla()
        {
            if (Application.isEditor) return;
            if (UnityEngine.Rendering.GraphicsSettings.currentRenderPipeline is UnityEngine.Rendering.Universal.UniversalRenderPipelineAsset urp)
                urp.renderScale = Mathf.Clamp(380f * 1.7f / Mathf.Max(1, Screen.height), 0.5f, 1f);
        }

        AudioSource DonguKaynagi(AudioClip klip, float ses)
        {
            var k = gameObject.AddComponent<AudioSource>();
            k.clip = klip;
            k.loop = true;
            k.volume = ses;
            k.spatialBlend = 0f;
            k.Play();
            return k;
        }

        void SahneyiKur()
        {
            if (sahneYolu == null) { Debug.LogError("[KayitSahnesiDuzeni] sahne_yolu.json yok"); return; }
            var veri = JsonUtility.FromJson<YolVerisi>(sahneYolu.text);
            _yolFps = veri.fps > 0 ? veri.fps : 15f;
            foreach (var y in veri.yaratiklar)
            {
                var yer = yaratiklar.Find(a => a.ad == y.ad);
                if (yer == null || yer.model == null) { Debug.LogWarning("[KayitSahnesiDuzeni] model yok: " + y.ad); continue; }
                var kok = Olustur(yer, new Vector3(y.x[0], 0f, y.z[0]), y.yaw[0]);
                var akt = new Aktor { yol = y, kok = kok.transform, gorunum = kok.GetComponent<ModelGorunum>() };
                for (int i = 0; i < y.durum.Length; i++)
                {
                    if (y.durum[i] == 3 && akt.ilkEri == int.MaxValue) akt.ilkEri = i;
                    if (y.durum[i] == 4) akt.belirSon = i;
                }
                _aktorler.Add(akt);
                _koyulanKareler.Add(y.bas + 40);
            }
            for (int i = 0; i < veri.esyalar.Length && i < esyalar.Count; i++)
            {
                var e = veri.esyalar[i];
                _esyaKokleri.Add(Olustur(esyalar[i], new Vector3(e.x, 0f, e.z), 35f + 110f * i));
            }
            Debug.Log($"[KayitSahnesiDuzeni] {_aktorler.Count} yaratık, {veri.esyalar.Length} eşya");
        }

        GameObject Olustur(Yerlesim y, Vector3 konum, float yonYaw)
        {
            var kok = new GameObject(string.IsNullOrEmpty(y.ad) ? y.model.name : y.ad);
            kok.transform.SetParent(transform, false);
            kok.transform.SetPositionAndRotation(konum, Quaternion.Euler(0f, yonYaw, 0f));
            Instantiate(y.model, kok.transform, false);
            var g = kok.AddComponent<ModelGorunum>(); // DerinlikliARObjesi'ni gölgeyi ekledikten sonra kendisi ekler
            g.Ayarla(y.boyM, y.havadaM, y.ses, y.saydamlik, y.yuruKlibi);
            if (kutuShader != null) KutuGosterici.Kur(kok.transform, y.havadaM > 0f ? new Color(1f, 0.6f, 0.2f) : new Color(0.25f, 1f, 0.55f), kutuShader);
            return kok;
        }

        /// <summary>
        /// Robotun önü ekranın altında (araba kaputu gibi). Robot modeli kameraya bağlı, zemine paralel durur;
        /// öne doğru, ön üst kenarı görüntünün alttan ~%15'ine gelecek kadar kaydırılır.
        /// </summary>
        void RobotOnunuKur()
        {
            var kam = oynatici != null ? Camera.main : null;
            if (robotModel == null || kam == null) return;
            var seviye = new GameObject("RobotOnu").transform;
            seviye.SetParent(kam.transform, false);
            float egim = kam.transform.localEulerAngles.x;
            seviye.localRotation = Quaternion.Euler(-egim, 0f, 0f);
            var robot = Instantiate(robotModel, seviye, false);
            var rendler = robot.GetComponentsInChildren<Renderer>(true);
            // Gerçek robot ~20 cm eninde (sumo şasi), kamera direğin tepesinde
            Vector3 mn, mx;
            Sinirlar(seviye, rendler, out mn, out mx);
            float kamH = kam.transform.position.y;
            if (mx.x - mn.x < 1e-4f) return;
            robot.transform.localScale *= robotEnM / (mx.x - mn.x);
            Sinirlar(seviye, rendler, out mn, out mx);
            // tabanı zemine, ortası kameranın altına
            robot.transform.localPosition += new Vector3(-(mn.x + mx.x) * 0.5f, -kamH - mn.y, -(mn.z + mx.z) * 0.5f);
            Sinirlar(seviye, rendler, out mn, out mx);
            // Gövdenin kapağının hemen üstünden kes: anten ve üstteki parçalar çizilmez, kapak kapalı kalır.
            // (Önceki 10 cm kesim gövdenin ortasından geçiyordu, kutunun içi görünüyordu.)
            float kes = robotKesM;
            foreach (var r in rendler)
            {
                Mesh me = r is SkinnedMeshRenderer smr3 ? smr3.sharedMesh : (r.TryGetComponent<MeshFilter>(out var mf3) ? mf3.sharedMesh : null);
                if (me == null) continue;
                var mats = r.sharedMaterials;
                for (int i = 0; i < me.subMeshCount && i < mats.Length; i++)
                {
                    if (mats[i] == null || !mats[i].name.Contains("Govde")) continue;
                    var b = me.GetSubMesh(i).bounds;
                    for (int c = 0; c < 8; c++)
                    {
                        var k = b.center + Vector3.Scale(b.extents, new Vector3((c & 1) == 0 ? -1 : 1, (c & 2) == 0 ? -1 : 1, (c & 4) == 0 ? -1 : 1));
                        kes = Mathf.Max(kes, seviye.InverseTransformPoint(r.transform.TransformPoint(k)).y + kamH + 0.001f);
                    }
                }
            }
            kes = Mathf.Min(kes, kamH - 0.01f);
            if (kam.nearClipPlane > 0.01f) kam.nearClipPlane = 0.01f;
            // Öne kaydır: robotun görünen en üst noktası (kesme yüksekliğinin altındaki köşeler) ekranın alttan
            // %12'sine gelince dur. Ekranın yalnız altında ince bir kaput şeridi kalır, görüşü kapatmaz.
            // Yalnız çizilecek köşeler (her malzemenin kendi kesim yüksekliğinin altı)
            float kesPirinc = (kes - 0.001f) * (0.300f / 0.3725f);
            var koseler = new List<Vector3>();
            foreach (var r in rendler)
            {
                Mesh me = r is SkinnedMeshRenderer smr2 ? smr2.sharedMesh : (r.TryGetComponent<MeshFilter>(out var mf2) ? mf2.sharedMesh : null);
                if (me == null) continue;
                var vs = me.vertices;
                var mats = r.sharedMaterials;
                for (int sm = 0; sm < me.subMeshCount; sm++)
                {
                    float sinir = sm < mats.Length && mats[sm] != null && mats[sm].name.Contains("Pirinc") ? kesPirinc : kes;
                    foreach (int i in me.GetIndices(sm))
                    {
                        var p = seviye.InverseTransformPoint(r.transform.TransformPoint(vs[i]));
                        if (p.y + kamH <= sinir) koseler.Add(p);
                    }
                }
            }
            // Kaydırmaya göre robotun ekrandaki en üst noktası; hedef orana en yakın kaydırma aranır (ileri ya da geri)
            float EnUst(float kay)
            {
                float u = 0f;
                foreach (var p in koseler)
                {
                    var v = kam.WorldToViewportPoint(seviye.TransformPoint(p + new Vector3(0f, 0f, kay)));
                    if (v.z > 0f) u = Mathf.Max(u, v.y);
                }
                return u;
            }
            float ileri = 0f;
            float yon = EnUst(0f) < robotEkranOran ? 0.005f : -0.005f;
            for (int adim = 0; adim < 80; adim++)
            {
                float u = EnUst(ileri + yon);
                if (yon > 0f ? u > robotEkranOran : u < robotEkranOran) break;
                ileri += yon;
            }
            robot.transform.localPosition += new Vector3(0f, 0f, ileri);
            var sh = hayaletShader != null ? hayaletShader : Shader.Find("ARaki/HayaletCozulme");
            foreach (var r in rendler)
            {
                r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                var eski = r.sharedMaterials;
                var yeni = new Material[eski.Length];
                for (int i = 0; i < eski.Length; i++)
                {
                    var m = new Material(sh) { name = "robot" };
                    if (eski[i] != null)
                    {
                        foreach (var ad in new[] { "baseColorTexture", "_BaseMap", "_MainTex" })
                            if (eski[i].HasProperty(ad) && eski[i].GetTexture(ad) != null) { m.SetTexture("_BaseMap", eski[i].GetTexture(ad)); break; }
                        foreach (var ad in new[] { "baseColorFactor", "_BaseColor", "_Color" })
                            if (eski[i].HasProperty(ad)) { m.SetColor("_BaseColor", eski[i].GetColor(ad)); break; }
                    }
                    // Pirinç parçalar kapağın ortasında anten ve kubbe oluşturuyor, kameranın hemen altında kalıp
                    // ekranın ortasını kapatıyordu: pirinç için kesim kapağın alt sınırına (model ölçüsünde 0,30/0,3725) iner
                    bool pirinc = eski[i] != null && eski[i].name.Contains("Pirinc");
                    m.SetFloat("_KesYukseklik", pirinc ? kesPirinc : kes);
                    // Robot fenerin hemen altında, ekranın kenarında: fener ışığı ve vinyet onu tamamen karartıyordu.
                    // Işığın yalnız bir kısmını alır, kamera rengi ve kumlanması yine uygulanır.
                    m.SetFloat("_FenerEtkisi", 0.35f);
                    m.SetFloat("_RimStrength", 0.25f);
                    yeni[i] = m;
                }
                r.sharedMaterials = yeni;
            }
            Debug.Log($"[KayitSahnesiDuzeni] robot önü: boy {(mx.y - mn.y) * 100f:0} cm, en {(mx.x - mn.x) * 100f:0} cm, {kes * 100f:0} cm üstü kesik, {ileri * 100f:0} cm öne kaydırıldı");
        }

        static void Sinirlar(Transform cerceve, Renderer[] rendler, out Vector3 mn, out Vector3 mx)
        {
            mn = Vector3.one * float.MaxValue;
            mx = Vector3.one * float.MinValue;
            foreach (var r in rendler)
            {
                Mesh m = r is SkinnedMeshRenderer smr ? smr.sharedMesh : (r.TryGetComponent<MeshFilter>(out var mf) ? mf.sharedMesh : null);
                if (m == null) continue;
                foreach (var v in m.vertices)
                {
                    var p = cerceve.InverseTransformPoint(r.transform.TransformPoint(v));
                    mn = Vector3.Min(mn, p);
                    mx = Vector3.Max(mx, p);
                }
            }
        }

        /// <summary>Yaratıkları kayıttaki zamana göre (kesirli, çizim karesi arasında da akıcı) yollarına koyar.</summary>
        void YaratiklariSur()
        {
            float zaman = oynatici.Zaman;
            foreach (var a in _aktorler)
            {
                if (a.obje == null) a.obje = a.kok.GetComponent<DerinlikliARObjesi>();
                var y = a.yol;
                float k = zaman * _yolFps - y.bas;
                int n = y.x.Length;
                if (k < 0f || k > n - 1)
                {
                    if (a.obje != null) a.obje.SenaryoAlfa = 0f;
                    a.gorunum?.HareketAyarla(0f);
                    continue;
                }
                int i = Mathf.Min((int)k, n - 2);
                float f = k - i;
                var p = new Vector3(Mathf.Lerp(y.x[i], y.x[i + 1], f), 0f, Mathf.Lerp(y.z[i], y.z[i + 1], f));
                float yaw = Mathf.LerpAngle(y.yaw[i], y.yaw[i + 1], f);
                a.kok.SetPositionAndRotation(p, Quaternion.Euler(0f, yaw, 0f));
                a.gorunum?.HareketAyarla(Mathf.Lerp(y.hiz[i], y.hiz[i + 1], f));
                float alfa = 1f;
                float dt = 1f / _yolFps;
                if (k <= a.belirSon + 1) alfa = Mathf.Clamp01(k * dt / 0.6f);
                if (k >= a.ilkEri) alfa = 1f - Mathf.Clamp01((k - a.ilkEri) * dt / 0.6f);
                if (a.obje != null) a.obje.SenaryoAlfa = alfa;
            }
        }

        void Update()
        {
            if (oynatici == null || !oynatici.Hazir) return;
            YaratiklariSur();
            _fpsKare++;
            _fpsSaat += Time.unscaledDeltaTime;
            _enKotuKareMs = Mathf.Max(_enKotuKareMs, Time.unscaledDeltaTime * 1000f);
            if (_fpsSaat >= 2f)
            {
                _fps = _fpsKare / _fpsSaat;
                var m = oynatici.CanliDerinlik;
                string dr = oynatici.CanliKullaniliyor ? $"canlı derinlik {m.Motor} {m.SaniyedeSonuc:0.0}/sn, model {m.ModelSureMs:0} ms, toplam {m.SonSureMs:0} ms" : "derinlik kayıttan";
                int gc = System.GC.CollectionCount(0);
                Debug.Log($"[KayitTest] {_fps:0.0} fps (en kötü kare {_enKotuKareMs:0} ms, çöp toplama {gc - _gcOnceki}), {dr}, {SystemInfo.batteryLevel * 100f:0}% pil, kare {oynatici.Kare}");
                _gcOnceki = gc;
                _enKotuKareMs = 0f;
                _fpsKare = 0;
                _fpsSaat = 0f;
            }
            if (_motor == null) return;
            var pz = oynatici.MevcutPoz;
            var konum = new Vector3(pz.X, 0f, pz.Z);
            float hiz = Time.deltaTime > 0f ? (konum - _oncekiKonum).magnitude / Time.deltaTime : 0f;
            _oncekiKonum = konum;
            _motorHiz = Mathf.Lerp(_motorHiz, Mathf.Clamp01(hiz / 0.45f), 1f - Mathf.Exp(-4f * Time.deltaTime));
            _motor.volume = _motorHiz > 0.03f ? Mathf.Lerp(0.08f, 0.32f, _motorHiz) : 0f;
            _motor.pitch = Mathf.Lerp(0.8f, 1.4f, _motorHiz);
        }

        void Stiller()
        {
            if (_stil != null) return;
            int b = Mathf.Max(16, Screen.height / 30);
            _stil = new GUIStyle(GUI.skin.label) { fontSize = b, normal = { textColor = new Color(0.93f, 0.95f, 0.97f) }, padding = new RectOffset(b / 2, b / 2, b / 4, b / 4) };
            _kucuk = new GUIStyle(_stil) { fontSize = Mathf.RoundToInt(b * 0.8f), normal = { textColor = new Color(0.75f, 0.8f, 0.86f) } };
            _baslik = new GUIStyle(_stil) { fontSize = Mathf.RoundToInt(b * 1.6f), alignment = TextAnchor.MiddleCenter, fontStyle = FontStyle.Bold };
            _dugme = new GUIStyle(GUI.skin.button) { fontSize = b, padding = new RectOffset(b / 2, b / 2, b / 3, b / 3) };
            _dugme.normal.textColor = _dugme.hover.textColor = _dugme.active.textColor = Color.white;
        }

        static void Kutu(Rect r, Color c)
        {
            var eski = GUI.color;
            GUI.color = c;
            GUI.DrawTexture(r, Texture2D.whiteTexture);
            GUI.color = eski;
        }

        void OnGUI()
        {
            Stiller();
            var guv = Screen.safeArea;
            if (_yukleniyor)
            {
                Kutu(new Rect(0, 0, Screen.width, Screen.height), new Color(0.03f, 0.035f, 0.05f, 1f));
                float w = Screen.width * 0.4f, h = Screen.height * 0.012f;
                float cx = Screen.width * 0.5f, cy = Screen.height * 0.5f;
                GUI.Label(new Rect(0, cy - Screen.height * 0.16f, Screen.width, Screen.height * 0.1f), "Hazırlanıyor", _baslik);
                Kutu(new Rect(cx - w * 0.5f, cy, w, h), new Color(1f, 1f, 1f, 0.12f));
                Kutu(new Rect(cx - w * 0.5f, cy, w * _yuklemeIlerleme, h), new Color(0.98f, 0.78f, 0.42f, 0.95f));
                var orta = new GUIStyle(_kucuk) { alignment = TextAnchor.MiddleCenter };
                GUI.Label(new Rect(0, cy + h * 2f, Screen.width, Screen.height * 0.08f), _yuklemeDurumu, orta);
                return;
            }
            if (!durumSatiri || oynatici == null) return;

            // Sol üst: kısa durum (koyu zemin üstünde, her görüntüde okunur)
            var m = oynatici.CanliDerinlik;
            // Ekran ile kamera hızı ayrı: kamera görüntüsü saniyede 15 kez değişir, ekran (yaratıklar) daha sık çizilir
            string derinlikYazi = oynatici.CanliKullaniliyor ? $"derinlik {m.SaniyedeSonuc:0}/sn ({m.ModelSureMs:0} ms)" : "derinlik kayıttan";
            string satir = $"ekran {_fps:0} fps   ·   kamera {oynatici.KameraFps:0} fps   ·   {derinlikYazi}";
            var boyut = _stil.CalcSize(new GUIContent(satir));
            // Telefonda yazı tipinin yedek karakterleri (·) ölçülenden geniş çiziliyor, yazı kesiliyordu: pay bırak
            var r = new Rect(guv.x + 12, Screen.height - guv.yMax + 12, boyut.x + _stil.fontSize * 4f, boyut.y);
            Kutu(r, new Color(0f, 0f, 0f, 0.55f));
            GUI.Label(r, satir, _stil);

            // Sağ üst: düğmeler
            float dh = _dugme.fontSize * 2.2f, dw = _dugme.fontSize * 6.5f, x = guv.xMax - dw - 12, y = Screen.height - guv.yMax + 12;
            if (GUI.Button(new Rect(x, y, dw, dh), oynatici.Oynuyor ? "Durdur" : "Oynat", _dugme)) oynatici.Oynuyor = !oynatici.Oynuyor;
            if (GUI.Button(new Rect(x, y + dh + 8, dw, dh), KutuGosterici.Acik ? "Kutular: açık" : "Kutular", _dugme)) KutuGosterici.Acik = !KutuGosterici.Acik;
            if (derinlik != null && GUI.Button(new Rect(x, y + 2 * (dh + 8), dw, dh), derinlik.FenerAcik ? "Fener: açık" : "Fener: kapalı", _dugme))
                derinlik.FenerAcik = !derinlik.FenerAcik;
        }

        IEnumerator EkranGoruntuleri(string klasor)
        {
            Directory.CreateDirectory(klasor);
            Time.captureDeltaTime = 1f / 30f;
            oynatici.Oynuyor = false;
            durumSatiri = false;
            bool kutuda = Environment.GetEnvironmentVariable("ARAKI_KUTU") == "1";
            var kam = Camera.main;
            var rt = new RenderTexture(1280, 760, 24, RenderTextureFormat.ARGB32);
            var tex = new Texture2D(rt.width, rt.height, TextureFormat.RGB24, false);
            var hedefler = new List<int>();
            string ek = Environment.GetEnvironmentVariable("ARAKI_SHOT_KARELER");
            if (!string.IsNullOrEmpty(ek))
            {
                foreach (var s in ek.Split(','))
                    if (int.TryParse(s.Trim(), out int k)) hedefler.Add(k);
            }
            else hedefler.AddRange(_koyulanKareler);

            foreach (int hedef in hedefler)
            {
                derinlik?.HaritayiSifirla();
                // hedefe kadar 1 sn kayıt oynar gibi gel: yaratık yürür, harita ve kamera uyumu oturur
                for (int k = Mathf.Max(0, hedef - 15); k <= hedef; k++)
                {
                    oynatici.KareGoster(k);
                    yield return null;
                }
                // kutular istenirse aynı kare iki kez: kutusuz ve kutulu
                foreach (bool kutulu in kutuda ? new[] { false, true } : new[] { false })
                {
                    KutuGosterici.Acik = kutulu;
                    if (kutulu) yield return null; // kutular bu karede güncellensin
                    kam.rect = new Rect(0f, 0f, 1f, 1f);
                    kam.targetTexture = rt;
                    kam.Render();
                    kam.targetTexture = null;
                    RenderTexture.active = rt;
                    tex.ReadPixels(new Rect(0, 0, rt.width, rt.height), 0, 0);
                    tex.Apply();
                    RenderTexture.active = null;
                    string yol = Path.Combine(klasor, $"kayit_{hedef:D4}{(kutulu ? "_kutu" : "")}.png");
                    File.WriteAllBytes(yol, tex.EncodeToPNG());
                    Debug.Log("[KayitSahnesiDuzeni] ekran: " + yol);
                }
                KutuGosterici.Acik = false;
                foreach (var mg in GetComponentsInChildren<ModelGorunum>())
                {
                    var t = mg.TabanOlcCm();
                    var ob = mg.GetComponent<DerinlikliARObjesi>();
                    Debug.Log($"[Taban] kare {hedef} {mg.name}: en alt nokta zeminden {t.x:+0.0;-0.0} cm, ayak-kök {t.y:0.0} cm, görünür {(ob != null ? ob.MevcutGorunurluk : 1f):0.00}, {mg.AnimasyonDurumu}");
                }
                var u = oynatici.KameraUyumu;
                if (u != null) Debug.Log($"[Uyum] kare {hedef}: pozlama {u.Uyum.x:0.00} doygunluk {u.Uyum.y:0.00} kum {u.Uyum.z:0.000} bulanık {u.Uyum.w:0.00} ton {u.Ton}");
            }
            Debug.Log("[KayitSahnesiDuzeni] ekran görüntüleri bitti");
            Cik(0);
        }

        /// <summary>
        /// Mac'teki küp testinin (tools/hareketli_nesne/olc_ve_ciz.py) iki küpünü aynı yere ve boyda koyar:
        /// küp 1 ilk pozun 0,85 m önünde, küp 2 (1,15, 1,55), 26 cm. Unity ile Python'u yan yana karşılaştırmak için.
        /// </summary>
        void KupTestiKoy()
        {
            var p0 = oynatici.Pozlar[0];
            float yr = p0.Yaw * Mathf.Deg2Rad;
            KupKoy("Kup1", new Vector3(p0.X + 0.85f * Mathf.Sin(yr), 0f, p0.Z + 0.85f * Mathf.Cos(yr)), new Color(0.04f, 0.62f, 0.96f));
            KupKoy("Kup2", new Vector3(1.15f, 0f, 1.55f), new Color(0.6f, 0.28f, 0.93f));
        }

        void KupKoy(string ad, Vector3 taban, Color renk)
        {
            var k = Ilkel.Yap(PrimitiveType.Cube, ad);
            k.transform.SetParent(transform, false);
            k.transform.position = taban + Vector3.up * 0.13f;
            k.transform.localScale = Vector3.one * 0.26f;
            var m = new Material(Shader.Find("Universal Render Pipeline/Unlit")) { color = renk };
            m.SetColor("_BaseColor", renk);
            k.GetComponent<Renderer>().sharedMaterial = m;
        }

        /// <summary>
        /// Bütün kaydı telefondaki gibi (kayıt 15 fps, çizim 30 fps) oynatır, her çizim karesinde her yaratığın
        /// ekrandaki taban noktasını, görünürlüğünü ve kameraya uzaklığını CSV'ye yazar, sonra çıkar.
        /// Çözümleme: tools/unity_aktar/sabitlik_olc.py
        /// </summary>
        IEnumerator SabitlikOlcumu(string yol)
        {
            Time.captureDeltaTime = 1f / 30f;
            durumSatiri = false;
            var kam = Camera.main;
            kam.rect = new Rect(0f, 0f, 1f, 1f);
            var nesneler = GetComponentsInChildren<DerinlikliARObjesi>();
            var sb = new System.Text.StringBuilder("cizim,kare,ad,sx,sy,onde,alfa,mesafe,yaw\n");
            oynatici.Oynuyor = false;
            derinlik?.HaritayiSifirla();
            int cizim = 0;
            for (int k = 0; k < oynatici.KareSayisi; k++)
            {
                oynatici.KareGoster(k);
                for (int t = 0; t < 2; t++, cizim++)
                {
                    yield return null;
                    foreach (var o in nesneler)
                    {
                        var kokT = o.transform; // ModelGorunum ile aynı kök nesne (zemindeki taban noktası)
                        Vector3 v = kam.WorldToViewportPoint(kokT.position);
                        float d = Vector2.Distance(new Vector2(kokT.position.x, kokT.position.z), new Vector2(kam.transform.position.x, kam.transform.position.z));
                        sb.Append(cizim).Append(',').Append(k).Append(',').Append(kokT.name).Append(',')
                          .Append((v.x * 1280f).ToString("0.00", System.Globalization.CultureInfo.InvariantCulture)).Append(',')
                          .Append((v.y * 760f).ToString("0.00", System.Globalization.CultureInfo.InvariantCulture)).Append(',')
                          .Append(v.z > 0 ? 1 : 0).Append(',')
                          .Append(o.MevcutGorunurluk.ToString("0.000", System.Globalization.CultureInfo.InvariantCulture)).Append(',')
                          .Append(d.ToString("0.000", System.Globalization.CultureInfo.InvariantCulture)).Append(',')
                          .Append(kokT.eulerAngles.y.ToString("0.0", System.Globalization.CultureInfo.InvariantCulture)).Append('\n');
                    }
                }
            }
            File.WriteAllText(yol, sb.ToString());
            Debug.Log("[KayitSahnesiDuzeni] sabitlik ölçümü yazıldı: " + yol);
            Cik(0);
        }

        static void Cik(int kod)
        {
#if UNITY_EDITOR
            UnityEditor.EditorApplication.Exit(kod);
#else
            Application.Quit(kod);
#endif
        }
    }
}
