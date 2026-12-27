using System;
using System.Collections;
using System.Globalization;
using System.IO;
using System.Text;
using ARaki.AR;
using ARaki.Stillhouse;
using UnityEngine;

namespace HizliOyun
{
    /// <summary>
    /// Ayarlar'da Kayıt açıksa gerçek robotla oynanan her şey yazılır: robotun videosu, ekran, konum ve komutlar (PC'de veri_setleri/turlar/TARIH_hizli,
    /// telefonda uygulamanın dosyaları/turlar). Klasör tools/sahte_robot.py ile robot olmadan yeniden oynatılır. Kapalıyken hiçbir şey yazılmaz.
    /// </summary>
    public sealed partial class Uygulama
    {
        const float KayitEnCokDk = 60f;
        TurYazici _tur;
        float _turAra;
        int _turHata;
        Ekran _turEkran;
        Pist _turPist;

        void TurKaydiAc()
        {
            TurKaydiKapat();
            string yer = Ayar.Ortam("KAYIT_YERI");
            if (_robot == null || (!Ayarlar.KayitAcik && string.IsNullOrEmpty(yer))) return;
            try
            {
                _tur = new TurYazici(string.IsNullOrEmpty(yer) ? null : Path.Combine(yer, "tur"));
            }
            catch (Exception e) { Debug.LogWarning("[HizliOyun] tur kaydi acilamadi: " + e.Message); _tur = null; return; }
            _turHata = 0; _turPist = null; _turEkran = (Ekran)(-1);
            video.PaketGeldi = _tur.Paket;
            Application.logMessageReceivedThreaded += TurHata;
            _tur.Olay(Satir($"{{\"olay\":\"basla\",\"oyun\":\"hizli\",\"gun\":\"{DateTime.Now:yyyy-MM-dd}\",\"zaman\":\"{DateTime.Now:HH:mm:ss}\",\"cihaz\":\"{Duz(SystemInfo.deviceModel)}\"}}"));
            StartCoroutine(TurEkrani(_tur));
            Debug.Log("[HizliOyun] tur kaydi: " + _tur.Klasor);
        }

        void TurKaydiKapat()
        {
            if (_tur == null) return;
            video.PaketGeldi = null;
            Application.logMessageReceivedThreaded -= TurHata;
            var t = _tur; _tur = null;
            t.Dispose();
        }

        void OnDestroy() { YonKilidiAc(); _coklu?.Kapat(); _odaKuresi?.Sil(); TurKaydiKapat(); }
        void OnApplicationQuit() { _kaynak?.Durdur(); _coklu?.Kapat(); TurKaydiKapat(); }

        static string Satir(FormattableString s) => s.ToString(CultureInfo.InvariantCulture);
        static string Duz(string s) => (s ?? "").Replace("\\", "/").Replace("\"", "'").Replace("\n", " ").Replace("\r", "").Replace("\t", " ");

        void TurHata(string mesaj, string iz, LogType tip)
        {
            var k = _tur;
            if (k == null || tip == LogType.Log || mesaj.StartsWith("[Tur kaydı]") || _turHata++ > 200) return;
            k.Olay(Satir($"{{\"olay\":\"hata\",\"ms\":{k.Ms:0},\"tip\":\"{tip}\",\"mesaj\":\"{Duz(mesaj)}\",\"yer\":\"{Duz((iz ?? "").Split('\n')[0])}\"}}"));
        }

        IEnumerator TurEkrani(TurYazici k)
        {
            var son = new WaitForEndOfFrame();
            while (_tur == k)
            {
                yield return son;
                if (_tur == k) k.EkranAdim(video.KareNo);
            }
        }

        /// <summary>LateUpdate sonunda: konum, istenen teker, göz, oyun hâli.</summary>
        void TurKaydet(float dt)
        {
            if (_tur == null || _robot == null) return;
            if (_tur.Ms > KayitEnCokDk * 60000f) { Debug.LogWarning("[HizliOyun] tur kaydi sure sinirinda kapandi"); TurKaydiKapat(); return; }
            double ms = _tur.Ms;
            if (_ekran != _turEkran) { _turEkran = _ekran; _tur.Olay(Satir($"{{\"olay\":\"ekran\",\"ms\":{ms:0},\"ad\":\"{_ekran}\"}}")); }
            if (_pist != _turPist)
            {
                _turPist = _pist;
                var s = new StringBuilder();
                if (_pist != null) foreach (var p in _pist.Orta) s.Append(s.Length > 0 ? "," : "").Append(Satir($"[{p.x:0.000},{p.y:0.000}]"));
                _tur.Olay(Satir($"{{\"olay\":\"pist\",\"ms\":{ms:0},\"nokta\":[{s}]}}"));
            }
            if (_tur.DurumZamani())
            {
                var m = link.Status?.motor;
                _tur.Durum(m?.sol ?? 0, m?.sag ?? 0, video.KareNo, _kaynak.Konum, _kaynak.YawDerece, _kaynak.KonumVar ? 1f : 0f, video.BirikmeMs, link.RoundTripMs, _robot.Sinyal, video.Fps);
            }
            if ((_turAra -= dt) > 0f) return;
            _turAra = 0.1f;
            FrameTimingManager.CaptureFrameTimings();
            float gpuMs = FrameTimingManager.GetLatestTimings(1, _olcum) > 0 && _olcum[0].gpuFrameTime > 0.0 ? (float)_olcum[0].gpuFrameTime : 0f;
            string gpuEk = gpuMs > 0f ? Satir($",\"gpu\":{gpuMs:0.0}") : "";
            var o = _oyun; var t = _robot.SonTeker;
            string oyun = o != null ? Satir($",\"hal\":\"{o.Durum}\",\"s\":{o.Oto.S:0.00},\"d\":{o.Oto.Yan:0.000},\"hiz\":{o.OyuncuHizi:0.00},\"altin\":{o.ToplananAltin}") : _kesif != null ? Satir($",\"hal\":\"{_kesif.Durum}\",\"yol\":{_kesif.Boy:0.00}") : "";
            _tur.Olay(Satir($"{{\"olay\":\"kare\",\"ms\":{ms:0},\"gaz\":{(_girdi.Gaz ? 1 : 0)},\"cubuk\":{_girdi.Cubuk:0.00},\"nitro\":{(_girdi.Nitro ? 1 : 0)},\"sol\":{t.x:0.000},\"sag\":{t.y:0.000},\"yas\":{Mathf.Min(99f, _kaynak.KonumYasi):0.00},\"on\":{(_kaynak.OnKapali ? 1 : 0)},\"gx\":{_goz.Konum.x:0.000},\"gz\":{_goz.Konum.y:0.000},\"gyaw\":{_goz.Yaw:0.0},\"isaret\":{_kaynak.Isaretler.Count},\"dt\":{Time.unscaledDeltaTime * 1000f:0.0}{gpuEk}{oyun}}}"));
        }
    }
}
