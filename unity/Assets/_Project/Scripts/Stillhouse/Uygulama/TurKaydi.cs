using System;
using System.Collections.Concurrent;
using System.Globalization;
using System.IO;
using System.Text;
using System.Threading;
using UnityEngine;
using UnityEngine.Rendering;

namespace ARaki.Stillhouse
{
    /// <summary>
    /// Her turun günlüğünü kendiliğinden tutar (telefon ve PC, 15 Ara): konum, görüntü paketlerinin geliş anı, Wi-Fi, kare süresi,
    /// oyun olayları, uyarı ve hatalar. Görüntüsüz bir tur birkaç MB'dir, en son 40 tur saklanır. Telefondan tools/kayit_cek.py ile alınır.
    /// Görüntü kaydı (video.h264 + ekran/*.jpg) yalnız PC'de ve Ayarlar'da açılınca yapılır. O klasör tools/sahte_robot.py ile
    /// yeniden oynatılabilir. Dosya yazma ayrı iş parçacığındadır, oyunu bekletmez.
    /// </summary>
    public sealed class TurKaydi : IDisposable
    {
        public static bool GoruntuUygun => !Application.isMobilePlatform;
        const int SaklananTur = 40;
        public bool Goruntulu { get; }
        public string Klasor { get; }

        readonly BlockingCollection<Action> _isler = new BlockingCollection<Action>(new ConcurrentQueue<Action>(), 600);
        readonly System.Diagnostics.Stopwatch _saat = System.Diagnostics.Stopwatch.StartNew();
        readonly Thread _yazici;
        FileStream _video;
        StreamWriter _kareler, _durum, _olay;
        long _ofset;
        bool _anahtarGordu;
        float _ekranZaman, _durumZaman;
        int _ekranNo, _okunan;
        RenderTexture _tam, _kucuk;
        volatile bool _kapandi;
        readonly float _ekranAraligi;
        readonly int _ekranGenisligi;

        public double Ms => _saat.Elapsed.TotalMilliseconds;

        public static string KokKlasor()
        {
            // PC'de proje klasörü: exe'den yukarı çıkarken "veri_setleri" olan ilk yer. Telefonda uygulamanın dosya klasörü
            if (!Application.isMobilePlatform) for (var d = new DirectoryInfo(Application.dataPath); d != null; d = d.Parent)
                if (Directory.Exists(Path.Combine(d.FullName, "veri_setleri"))) return Path.Combine(d.FullName, "veri_setleri", "turlar");
            return Path.Combine(Application.persistentDataPath, "turlar");
        }

        /// <summary>Görüntüsüz eski günlükleri siler. İçinde video olan klasöre hiç dokunmaz.</summary>
        static void EskileriSil(string kok)
        {
            try
            {
                var liste = new System.Collections.Generic.List<DirectoryInfo>();
                foreach (var d in new DirectoryInfo(kok).GetDirectories("*_gunluk"))
                    if (!File.Exists(Path.Combine(d.FullName, "video.h264"))) liste.Add(d);
                liste.Sort((a, b) => string.CompareOrdinal(b.Name, a.Name));
                for (int i = SaklananTur - 1; i < liste.Count; i++) liste[i].Delete(true);
            }
            catch (Exception e) { Debug.LogWarning("[Tur kaydı] eski günlük silinemedi: " + e.Message); }
        }

        public TurKaydi(bool goruntulu, string klasor = null, float ekranAraligi = 0.5f, int ekranGenisligi = 960)
        {
            Goruntulu = goruntulu && GoruntuUygun;
            _ekranAraligi = ekranAraligi;
            _ekranGenisligi = ekranGenisligi;
            string kok = KokKlasor();
            Klasor = klasor ?? Path.Combine(kok, DateTime.Now.ToString("yyyy-MM-dd_HH-mm-ss", CultureInfo.InvariantCulture) + (Goruntulu ? "" : "_gunluk"));
            Directory.CreateDirectory(Goruntulu ? Path.Combine(Klasor, "ekran") : Klasor);
            if (klasor == null) EskileriSil(kok);
            var utf = new UTF8Encoding(false);
            if (Goruntulu) _video = new FileStream(Path.Combine(Klasor, "video.h264"), FileMode.Create, FileAccess.Write, FileShare.Read, 1 << 18);
            _kareler = new StreamWriter(Path.Combine(Klasor, "kareler.csv"), false, utf);
            _kareler.WriteLine("kare,t_ms,ofset,bayt,anahtar");
            _durum = new StreamWriter(Path.Combine(Klasor, "durum.csv"), false, utf);
            _durum.WriteLine("t_ms,sol,sag,ekrandaki_kare,x,z,yaw,guven,birikme_ms,rtt_ms,dbm,fps");
            _olay = new StreamWriter(Path.Combine(Klasor, "olaylar.jsonl"), false, utf);
            _yazici = new Thread(Yaz) { IsBackground = true, Name = "Tur kaydı", Priority = System.Threading.ThreadPriority.BelowNormal };
            _yazici.Start();
        }

        void Yaz()
        {
            double sonBosalt = 0;
            foreach (var i in _isler.GetConsumingEnumerable())
            {
                try
                {
                    i();
                    if (Ms - sonBosalt > 1000) { sonBosalt = Ms; _video?.Flush(); _kareler.Flush(); _durum.Flush(); _olay.Flush(); }
                }
                catch (Exception e) { Debug.LogWarning("[Tur kaydı] " + e.Message); }
            }
        }

        void Ekle(Action i)
        {
            if (_kapandi) return;
            try { _isler.TryAdd(i); } catch (InvalidOperationException) { }
        }

        /// <summary>RobotVideo.PaketGeldi: alıcı iş parçacığından gelir.</summary>
        public void Paket(byte[] veri, int bas, int uzunluk, long no)
        {
            if (_kapandi) return;
            bool anahtar = AnahtarMi(veri, bas, uzunluk);
            if (!Goruntulu)
            {
                double tg = Ms;
                Ekle(() => _kareler.WriteLine(string.Format(CultureInfo.InvariantCulture, "{0},{1:0.0},-1,{2},{3}", no, tg, uzunluk, anahtar ? 1 : 0)));
                return;
            }
            if (!_anahtarGordu && !anahtar) return;       // dosya tam kareyle başlasın
            _anahtarGordu = true;
            var kopya = new byte[uzunluk];
            Buffer.BlockCopy(veri, bas, kopya, 0, uzunluk);
            double t = Ms;
            Ekle(() =>
            {
                _video.Write(kopya, 0, kopya.Length);
                _kareler.WriteLine(string.Format(CultureInfo.InvariantCulture, "{0},{1:0.0},{2},{3},{4}", no, t, _ofset, kopya.Length, anahtar ? 1 : 0));
                _ofset += kopya.Length;
            });
        }

        static bool AnahtarMi(byte[] v, int bas, int n)
        {
            int son = bas + n - 3;
            for (int i = bas; i < son; i++)
            {
                if (v[i] != 0 || v[i + 1] != 0 || v[i + 2] != 1) continue;
                int tur = v[i + 3] & 0x1F;
                if (tur == 5 || tur == 7) return true;
                if (tur == 1) return false;
            }
            return false;
        }

        public void Olay(string satir) => Ekle(() => _olay.WriteLine(satir));

        public bool DurumZamani()
        {
            if (Time.unscaledTime - _durumZaman < 0.066f) return false;
            _durumZaman = Time.unscaledTime;
            return true;
        }

        public void Durum(int sol, int sag, long kare, Vector2 p, float yaw, float guven, float birikme, double rtt, int dbm, float fps)
        {
            string s = string.Format(CultureInfo.InvariantCulture, "{0:0.0},{1},{2},{3},{4:0.000},{5:0.000},{6:0.0},{7:0.00},{8:0},{9:0},{10},{11:0.0}",
                Ms, sol, sag, kare, p.x, p.y, yaw, guven, birikme, rtt, dbm, fps);
            Ekle(() => _durum.WriteLine(s));
        }

        /// <summary>Oyuncunun gördüğü ekranın küçük kopyası. Kare sonunda (WaitForEndOfFrame) çağrılır; GPU okuması beklenmez.</summary>
        public void EkranAdim(long kare)
        {
            if (_kapandi || Time.unscaledTime - _ekranZaman < _ekranAraligi || _okunan > 2) return;
            _ekranZaman = Time.unscaledTime;
            int g = _ekranGenisligi, y = Mathf.RoundToInt(g * Screen.height / (float)Mathf.Max(1, Screen.width)) & ~1;
            if (_tam == null || _tam.width != Screen.width || _tam.height != Screen.height)
            {
                if (_tam != null) _tam.Release();
                if (_kucuk != null) _kucuk.Release();
                _tam = new RenderTexture(Screen.width, Screen.height, 0, RenderTextureFormat.ARGB32);
                _kucuk = new RenderTexture(g, y, 0, RenderTextureFormat.ARGB32);
            }
            ScreenCapture.CaptureScreenshotIntoRenderTexture(_tam);
            if (SystemInfo.graphicsUVStartsAtTop) Graphics.Blit(_tam, _kucuk, new Vector2(1f, -1f), new Vector2(0f, 1f));
            else Graphics.Blit(_tam, _kucuk);
            int no = _ekranNo++;
            double t = Ms;
            int w = _kucuk.width, h = _kucuk.height;
            _okunan++;
            AsyncGPUReadback.Request(_kucuk, 0, TextureFormat.RGBA32, r =>
            {
                _okunan--;
                if (r.hasError || _kapandi) return;
                var ham = r.GetData<byte>().ToArray();
                Ekle(() =>
                {
                    var jpg = ImageConversion.EncodeArrayToJPG(ham, UnityEngine.Experimental.Rendering.GraphicsFormat.R8G8B8A8_SRGB, (uint)w, (uint)h, 0, 80);
                    File.WriteAllBytes(Path.Combine(Klasor, "ekran", string.Format(CultureInfo.InvariantCulture, "{0:00000}_t{1:0}_k{2}.jpg", no, t, kare)), jpg);
                });
            });
        }

        public void Dispose()
        {
            if (_kapandi) return;
            _kapandi = true;
            _isler.CompleteAdding();
            _yazici.Join(3000);
            foreach (var d in new IDisposable[] { _video, _kareler, _durum, _olay }) try { d?.Dispose(); } catch (Exception) { }
            if (_tam != null) _tam.Release();
            if (_kucuk != null) _kucuk.Release();
            Debug.Log("[Tur kaydı] bitti: " + Klasor);
        }
    }
}
