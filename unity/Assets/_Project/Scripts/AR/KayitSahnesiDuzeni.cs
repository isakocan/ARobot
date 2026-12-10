using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using UnityEngine;

namespace ARaki.AR
{
    /// <summary>
    /// Kayıt test sahnesinin düzeni: yaratıkları ve eşyaları robotun kayıtta gerçekten geçtiği yerlere,
    /// işaretle konumun iyi bilindiği anlarda robotun ~0,9 m önüne yerleştirir. Ortam ve motor sesini çalar,
    /// geliştirici için köşede kısa bir durum satırı gösterir.
    /// ARAKI_SHOT_DIR ortam değişkeni varsa yerleştirilen her yaratığın karesinin ekran görüntüsünü alıp çıkar.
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
        }

        [SerializeField] KayitOynatici oynatici;
        [SerializeField] DerinlikGorunurlukSistemi derinlik;
        [SerializeField] List<Yerlesim> yaratiklar = new List<Yerlesim>();
        [SerializeField] List<Yerlesim> esyalar = new List<Yerlesim>();
        [SerializeField] float onMesafeM = 0.9f;
        [SerializeField] float enAzAraM = 0.55f;
        [SerializeField] AudioClip ortamDongu;
        [SerializeField] AudioClip motorDongu;
        [SerializeField] bool durumSatiri = true;

        readonly List<int> _koyulanKareler = new List<int>();
        AudioSource _motor;
        Vector3 _oncekiKonum;
        float _motorHiz;
        GUIStyle _stil;

        public IReadOnlyList<int> KoyulanKareler => _koyulanKareler;

        IEnumerator Start()
        {
            yield return null; // KayitOynatici.Start kaydı yüklesin
            string klasor = Environment.GetEnvironmentVariable("ARAKI_SHOT_DIR");
            if (oynatici == null || !oynatici.Hazir)
            {
                if (!string.IsNullOrEmpty(klasor)) Cik(1);
                yield break;
            }
            Screen.sleepTimeout = SleepTimeout.NeverSleep;
            Yerlestir();
            if (ortamDongu != null) DonguKaynagi(ortamDongu, 0.5f);
            if (motorDongu != null) _motor = DonguKaynagi(motorDongu, 0f);
            if (!string.IsNullOrEmpty(klasor)) StartCoroutine(EkranGoruntuleri(klasor));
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

        void Yerlestir()
        {
            var pozlar = oynatici.Pozlar;
            int n = pozlar.Count;
            var noktalar = new List<Vector3>();
            int parca = Mathf.Max(1, yaratiklar.Count);
            for (int y = 0; y < yaratiklar.Count; y++)
            {
                // Önce kendi zaman diliminde, olmazsa kaydın tamamında konumu bilinen bir an ara
                int bas = y * n / parca;
                for (int j = 0; j < n; j += 3)
                {
                    int i = (bas + j) % n;
                    var p = pozlar[i];
                    if (string.IsNullOrEmpty(p.Kaynak) || p.Kaynak == "kor" || p.Kaynak == "yok") continue;
                    Vector3 ileri = Quaternion.Euler(0f, p.Yaw, 0f) * Vector3.forward;
                    Vector3 nokta = new Vector3(p.X, 0f, p.Z) + ileri * onMesafeM;
                    bool uzak = true;
                    foreach (var q in noktalar)
                        if ((q - nokta).sqrMagnitude < enAzAraM * enAzAraM) { uzak = false; break; }
                    if (!uzak) continue;
                    noktalar.Add(nokta);
                    _koyulanKareler.Add(i);
                    Olustur(yaratiklar[y], nokta);
                    // Eşyalar ilk yaratıkların yanına, robotun sağına
                    if (y < esyalar.Count)
                    {
                        Vector3 sag = Quaternion.Euler(0f, p.Yaw, 0f) * Vector3.right;
                        Olustur(esyalar[y], nokta + sag * 0.25f - ileri * 0.15f);
                    }
                    break;
                }
            }
            Debug.Log($"[KayitSahnesiDuzeni] {noktalar.Count}/{yaratiklar.Count} yaratık yerleşti, kareler: {string.Join(",", _koyulanKareler)}");
        }

        void Olustur(Yerlesim y, Vector3 konum)
        {
            if (y.model == null) return;
            var kok = new GameObject(string.IsNullOrEmpty(y.ad) ? y.model.name : y.ad);
            kok.transform.SetParent(transform, false);
            kok.transform.position = konum;
            Instantiate(y.model, kok.transform, false);
            var g = kok.AddComponent<ModelGorunum>();
            g.Ayarla(y.boyM, y.havadaM, y.ses);
        }

        float _midasToplam;
        int _midasSay;
        bool _midasBagli;
        float _fpsSaat;
        int _fpsKare;
        float _fps;

        void Update()
        {
            if (!_midasBagli && oynatici != null && oynatici.CanliDerinlik != null)
            {
                oynatici.CanliDerinlik.DerinlikHazir += (_, _, _) => { _midasToplam += oynatici.CanliDerinlik.SonSureMs; _midasSay++; };
                _midasBagli = true;
            }
            _fpsKare++;
            _fpsSaat += Time.unscaledDeltaTime;
            if (_fpsSaat >= 5f)
            {
                _fps = _fpsKare / _fpsSaat;
                string dr = oynatici != null && oynatici.CanliKullaniliyor ? $"canlı MiDaS {_midasToplam / Mathf.Max(1, _midasSay):0.0} ms ({_midasSay} kare)" : "derinlik kayıttan";
                Debug.Log($"[KayitTest] {_fps:0.0} fps, {dr}, {SystemInfo.batteryLevel * 100f:0}% pil, kare {oynatici?.Kare}");
                _midasToplam = 0f;
                _midasSay = 0;
                _fpsKare = 0;
                _fpsSaat = 0f;
            }
            if (oynatici == null || !oynatici.Hazir || _motor == null) return;
            var p = oynatici.MevcutPoz;
            var konum = new Vector3(p.X, 0f, p.Z);
            float hiz = Time.deltaTime > 0f ? (konum - _oncekiKonum).magnitude / Time.deltaTime : 0f;
            _oncekiKonum = konum;
            _motorHiz = Mathf.Lerp(_motorHiz, Mathf.Clamp01(hiz / 0.45f), 1f - Mathf.Exp(-4f * Time.deltaTime));
            _motor.volume = _motorHiz > 0.03f ? Mathf.Lerp(0.08f, 0.32f, _motorHiz) : 0f;
            _motor.pitch = Mathf.Lerp(0.8f, 1.4f, _motorHiz);
        }

        void OnGUI()
        {
            if (!durumSatiri || oynatici == null) return;
            _stil ??= new GUIStyle(GUI.skin.label) { fontSize = Mathf.Max(13, Screen.height / 45), normal = { textColor = new Color(0.8f, 0.85f, 0.9f, 0.8f) } };
            if (!oynatici.Hazir)
            {
                GUI.Label(new Rect(12, 8, Screen.width, Screen.height / 20), oynatici.Hata, _stil);
                return;
            }
            var p = oynatici.MevcutPoz;
            string fren = derinlik != null && derinlik.CarpismaFreniAktif ? $"fren {derinlik.OnEngelMesafesiM:0.00} m" : "yol açık";
            GUI.Label(new Rect(12, 8, Screen.width, Screen.height / 20),
                $"kare {oynatici.Kare + 1}/{oynatici.KareSayisi}   konum {p.Kaynak}   {fren}   {_fps:0} fps   {(oynatici.CanliKullaniliyor ? $"canlı derinlik {oynatici.CanliDerinlik.SonSureMs:0} ms" : "derinlik kayıttan")}   " +
                (Application.isMobilePlatform ? "dokun: durdur/oynat" : "[Boşluk] durdur  [◄ ►] kare  [F] fener  [D] derinlik  [R] başa"), _stil);
        }

        IEnumerator EkranGoruntuleri(string klasor)
        {
            Directory.CreateDirectory(klasor);
            Time.captureDeltaTime = 1f / 30f;
            oynatici.Oynuyor = false;
            durumSatiri = false;
            var kam = Camera.main;
            var rt = new RenderTexture(1280, 760, 24, RenderTextureFormat.ARGB32);
            var tex = new Texture2D(rt.width, rt.height, TextureFormat.RGB24, false);
            var hedefler = new List<int>(_koyulanKareler);
            string ek = Environment.GetEnvironmentVariable("ARAKI_SHOT_KARELER");
            if (!string.IsNullOrEmpty(ek))
                foreach (var s in ek.Split(','))
                    if (int.TryParse(s.Trim(), out int k)) hedefler.Add(k);

            foreach (int hedef in hedefler)
            {
                derinlik?.HaritayiSifirla();
                for (int k = Mathf.Max(0, hedef - 30); k <= hedef; k++)
                {
                    oynatici.KareGoster(k);
                    yield return null;
                }
                for (int i = 0; i < 20; i++) yield return null;
                kam.rect = new Rect(0f, 0f, 1f, 1f);
                kam.targetTexture = rt;
                kam.Render();
                kam.targetTexture = null;
                RenderTexture.active = rt;
                tex.ReadPixels(new Rect(0, 0, rt.width, rt.height), 0, 0);
                tex.Apply();
                RenderTexture.active = null;
                string yol = Path.Combine(klasor, $"kayit_{hedef:D4}.png");
                File.WriteAllBytes(yol, tex.EncodeToPNG());
                Debug.Log("[KayitSahnesiDuzeni] ekran: " + yol);
            }
            Debug.Log("[KayitSahnesiDuzeni] ekran görüntüleri bitti");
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
