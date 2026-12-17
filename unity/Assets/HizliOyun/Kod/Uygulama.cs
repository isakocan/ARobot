using System.Collections;
using System.IO;
using ARaki.AR;
using ARaki.Robot;
using ARaki.Video;
using UnityEngine;
using UnityEngine.Animations;
using UnityEngine.Playables;
using UnityEngine.UI;

namespace HizliOyun
{
    /// <summary>
    /// Uygulamanın girişi. 0. aşama: varlıkların derlemede doğru geldiğini gösteren açılış sahnesi.
    /// Robot nesnesi sahnede kapalı durur (RealRobotLink açılınca robotu kendisi arar), 6. aşamada ekip menüsü açar.
    /// </summary>
    public sealed class Uygulama : MonoBehaviour
    {
        public Varliklar varliklar;
        public Camera kamera;
        public Renderer arkaPlan;
        public DerinlikGorunurlukSistemi derinlik;
        public KameraUyumu uyum;
        public MidasDerinlik midas;
        public RealRobotLink link;
        public RobotVideo video;
        public Renderer kure;

        Transform _sergi;

        void Start()
        {
            Screen.sleepTimeout = SleepTimeout.NeverSleep;
            Application.runInBackground = true;
            Application.targetFrameRate = 60;
            arkaPlan.gameObject.SetActive(false);
            kamera.backgroundColor = Ayarlar.Yol;
            kamera.fieldOfView = 34f;
            kamera.transform.SetPositionAndRotation(new Vector3(0f, 0.34f, -1.5f), Quaternion.Euler(9f, 0f, 0f));
            Sergi();
            Yazi();
            string klasor = Ayar.Ortam("SHOT_DIR");
            if (!string.IsNullOrEmpty(klasor)) StartCoroutine(Goruntule(klasor));
        }

        void Sergi()
        {
            _sergi = new GameObject("Sergi").transform;
            for (int i = 0; i < varliklar.araclar.Length; i++)
            {
                var g = varliklar.Kur(varliklar.araclar[i], varliklar.aracDokusu, _sergi);
                g.transform.localScale = Vector3.one * Ayarlar.ArabaOlcek;
                g.transform.SetPositionAndRotation(new Vector3((i - 2) * 0.27f, 0f, -0.15f), Quaternion.Euler(0f, 150f, 0f));
            }
            int n = varliklar.yaratiklar.Length;
            for (int i = 0; i < n; i++)
            {
                var v = varliklar.yaratiklar[i];
                var g = varliklar.Kur(v.model, v.doku, _sergi);
                g.name = v.ad;
                int sira = i / 11;
                Boyla(g, 0.13f, new Vector3((i % 11 - 5) * 0.16f, 0.17f + sira * 0.16f, 0.35f));
                var klip = v.Klip("Dance");
                if (klip == null) { Debug.LogError("klip yok: " + v.ad); continue; }
                if (!g.TryGetComponent<Animator>(out var a)) a = g.AddComponent<Animator>();
                AnimationPlayableUtilities.PlayClip(a, klip, out PlayableGraph graf);
                _graflar.Add(graf);
            }
        }

        readonly System.Collections.Generic.List<PlayableGraph> _graflar = new System.Collections.Generic.List<PlayableGraph>();

        void OnDestroy()
        {
            foreach (var g in _graflar) if (g.IsValid()) g.Destroy();
        }

        /// <summary>Modeli istenen boya getirir, ayağını verilen yere basar, yüzünü kameraya çevirir.</summary>
        static void Boyla(GameObject g, float boy, Vector3 yer)
        {
            g.transform.SetPositionAndRotation(Vector3.zero, Quaternion.identity);
            var k = Kutu(g);
            g.transform.localScale *= boy / Mathf.Max(0.0001f, k.size.y);
            g.transform.rotation = Quaternion.Euler(0f, 180f, 0f);
            k = Kutu(g);
            g.transform.position = yer - new Vector3(k.center.x, k.min.y, k.center.z);
        }

        static Bounds Kutu(GameObject g)
        {
            var rs = g.GetComponentsInChildren<Renderer>();
            var b = rs[0].bounds;
            foreach (var r in rs) b.Encapsulate(r.bounds);
            return b;
        }

        void Yazi()
        {
            var t = new GameObject("Ekran", typeof(Canvas), typeof(CanvasScaler));
            t.GetComponent<Canvas>().renderMode = RenderMode.ScreenSpaceOverlay;
            var s = t.GetComponent<CanvasScaler>();
            s.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            s.referenceResolution = new Vector2(Ayarlar.EkranEn, Ayarlar.EkranBoy);
            s.matchWidthOrHeight = 1f;
            Satir(t.transform, Ayarlar.UygulamaAdi.ToUpper(new System.Globalization.CultureInfo("tr-TR")), varliklar.buyukYazi, 92, 300f);
            Satir(t.transform, "Kurulum denemesi: ğ ş ı İ ç ö ü", varliklar.kucukYazi, 24, 235f);
        }

        static void Satir(Transform ust, string yazi, Font f, int boy, float y)
        {
            var t = new GameObject("Yazi", typeof(Text)).GetComponent<Text>();
            t.transform.SetParent(ust, false);
            t.font = f; t.fontSize = boy; t.text = yazi; t.alignment = TextAnchor.MiddleCenter; t.color = Color.white;
            t.horizontalOverflow = HorizontalWrapMode.Overflow; t.verticalOverflow = VerticalWrapMode.Overflow;
            t.rectTransform.anchoredPosition = new Vector2(0f, y);
        }

        IEnumerator Goruntule(string klasor)
        {
            Directory.CreateDirectory(klasor);
            for (int i = 1; i <= 2; i++)
            {
                yield return new WaitForSecondsRealtime(1.5f);
                ScreenCapture.CaptureScreenshot(Path.Combine(klasor, $"acilis{i}.png"));
            }
            yield return new WaitForSecondsRealtime(1f);
            int bosSes = 0;
            foreach (var s in varliklar.sesler) if (s == null) bosSes++;
            Debug.Log($"[HizliOyun] yaratik {varliklar.yaratiklar.Length}, arac {varliklar.araclar.Length}, ses {varliklar.sesler.Length} (bos {bosSes}), midas {midas != null}, kare {1f / Time.smoothDeltaTime:0}");
            Application.Quit();
        }
    }
}
