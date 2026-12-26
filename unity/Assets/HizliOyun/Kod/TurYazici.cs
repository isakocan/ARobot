using System;
using System.Collections.Concurrent;
using System.Globalization;
using System.IO;
using System.Text;
using System.Threading;
using ARaki.Stillhouse;
using UnityEngine;
using UnityEngine.Rendering;

namespace HizliOyun
{
    /// <summary>
    /// Ayarlar'da Kayıt açıkken turu yazar (telefon ve PC): robotun videosu, oyuncunun ekranı, konum, teker komutları ve oyun olayları.
    /// Biçimi Stillhouse'un TurKaydi'sıyla aynıdır, klasör tools/sahte_robot.py ile yeniden oynatılır. O sınıf telefonda görüntü yazmadığı için ayrı.
    /// Dosya yazma ve resim sıkıştırma ayrı iş parçacığındadır, oyunu bekletmez.
    /// </summary>
    public sealed class TurYazici : IDisposable
    {
        public readonly string Klasor;
        readonly BlockingCollection<Action> _isler = new BlockingCollection<Action>(new ConcurrentQueue<Action>(), 600);
        readonly System.Diagnostics.Stopwatch _saat = System.Diagnostics.Stopwatch.StartNew();
        readonly Thread _yazici;
        readonly FileStream _video;
        readonly StreamWriter _kareler, _durum, _olay;
        readonly float _ekranAra; readonly int _ekranEn;
        long _ofset;
        bool _anahtarGordu;
        float _ekranZaman, _durumZaman;
        int _ekranNo, _okunan;
        RenderTexture _tam, _kucuk;
        volatile bool _kapandi;

        public double Ms => _saat.Elapsed.TotalMilliseconds;

        public TurYazici(string klasor)
        {
            Klasor = klasor ?? Path.Combine(TurKaydi.KokKlasor(), DateTime.Now.ToString("yyyy-MM-dd_HH-mm-ss", CultureInfo.InvariantCulture) + "_hizli");
            _ekranAra = Application.isMobilePlatform ? 1f : 0.5f; _ekranEn = Application.isMobilePlatform ? 800 : 960;
            Directory.CreateDirectory(Path.Combine(Klasor, "ekran"));
            StreamWriter Ac(string ad, string baslik) { var y = new StreamWriter(Path.Combine(Klasor, ad), false, new UTF8Encoding(false)); if (baslik != null) y.WriteLine(baslik); return y; }
            _video = new FileStream(Path.Combine(Klasor, "video.h264"), FileMode.Create, FileAccess.Write, FileShare.Read, 1 << 18);
            _kareler = Ac("kareler.csv", "kare,t_ms,ofset,bayt,anahtar");
            _durum = Ac("durum.csv", "t_ms,sol,sag,ekrandaki_kare,x,z,yaw,guven,birikme_ms,rtt_ms,dbm,fps");
            _olay = Ac("olaylar.jsonl", null);
            _yazici = new Thread(Yaz) { IsBackground = true, Name = "Tur kaydı", Priority = System.Threading.ThreadPriority.BelowNormal };
            _yazici.Start();
        }

        void Yaz()
        {
            double son = 0;
            foreach (var i in _isler.GetConsumingEnumerable())
            {
                try
                {
                    i();
                    if (Ms - son > 1000) { son = Ms; _video.Flush(); _kareler.Flush(); _durum.Flush(); _olay.Flush(); }
                }
                catch (Exception e) { Debug.LogWarning("[Tur kaydı] " + e.Message); }
            }
        }

        void Ekle(Action i)
        {
            if (_kapandi) return;
            try { _isler.TryAdd(i); } catch (InvalidOperationException) { }
        }

        static string M(FormattableString s) => s.ToString(CultureInfo.InvariantCulture);

        /// <summary>RobotVideo.PaketGeldi: alıcı iş parçacığından gelir. Dosya tam kareyle başlar.</summary>
        public void Paket(byte[] veri, int bas, int uzunluk, long no)
        {
            if (_kapandi) return;
            bool anahtar = AnahtarMi(veri, bas, uzunluk);
            if (!_anahtarGordu && !anahtar) return;
            _anahtarGordu = true;
            var kopya = new byte[uzunluk];
            Buffer.BlockCopy(veri, bas, kopya, 0, uzunluk);
            double t = Ms;
            Ekle(() =>
            {
                _video.Write(kopya, 0, kopya.Length);
                _kareler.WriteLine(M($"{no},{t:0.0},{_ofset},{kopya.Length},{(anahtar ? 1 : 0)}"));
                _ofset += kopya.Length;
            });
        }

        static bool AnahtarMi(byte[] v, int bas, int n)
        {
            for (int i = bas; i < bas + n - 3; i++)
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
            string s = M($"{Ms:0.0},{sol},{sag},{kare},{p.x:0.000},{p.y:0.000},{yaw:0.0},{guven:0.00},{birikme:0},{rtt:0},{dbm},{fps:0.0}");
            Ekle(() => _durum.WriteLine(s));
        }

        /// <summary>Oyuncunun gördüğü ekranın küçük kopyası. Kare sonunda çağrılır, ekran kartından okuma beklenmez.</summary>
        public void EkranAdim(long kare)
        {
            if (_kapandi || Time.unscaledTime - _ekranZaman < _ekranAra || _okunan > 1) return;
            _ekranZaman = Time.unscaledTime;
            int w = _ekranEn, h = Mathf.RoundToInt(w * Screen.height / (float)Mathf.Max(1, Screen.width)) & ~1;
            if (_tam == null || _tam.width != Screen.width || _tam.height != Screen.height)
            {
                if (_tam != null) _tam.Release();
                if (_kucuk != null) _kucuk.Release();
                _tam = new RenderTexture(Screen.width, Screen.height, 0, RenderTextureFormat.ARGB32);
                _kucuk = new RenderTexture(w, h, 0, RenderTextureFormat.ARGB32);
            }
            ScreenCapture.CaptureScreenshotIntoRenderTexture(_tam);
            if (SystemInfo.graphicsUVStartsAtTop) Graphics.Blit(_tam, _kucuk, new Vector2(1f, -1f), new Vector2(0f, 1f));
            else Graphics.Blit(_tam, _kucuk);
            int no = _ekranNo++; double t = Ms;
            _okunan++;
            AsyncGPUReadback.Request(_kucuk, 0, TextureFormat.RGBA32, r =>
            {
                _okunan--;
                if (r.hasError || _kapandi) return;
                var ham = r.GetData<byte>().ToArray();
                Ekle(() => File.WriteAllBytes(Path.Combine(Klasor, "ekran", M($"{no:00000}_t{t:0}_k{kare}.jpg")),
                    ImageConversion.EncodeArrayToJPG(ham, UnityEngine.Experimental.Rendering.GraphicsFormat.R8G8B8A8_SRGB, (uint)w, (uint)h, 0, 80)));
            });
        }

        public void Dispose()
        {
            if (_kapandi) return;
            _kapandi = true;
            _isler.CompleteAdding();
            _yazici.Join(3000);
            foreach (var y in new IDisposable[] { _video, _kareler, _durum, _olay }) try { y.Dispose(); } catch (Exception) { }
            if (_tam != null) _tam.Release();
            if (_kucuk != null) _kucuk.Release();
            Debug.Log("[Tur kaydı] bitti: " + Klasor);
        }
    }
}
