using System;
using System.Collections.Generic;
using System.Net;
using System.Net.NetworkInformation;
using System.Net.Sockets;
using System.Text;
using System.Threading.Tasks;
using ARaki.AR;
using ARaki.Net;
using UnityEngine;

namespace HizliOyun
{
    /// <summary>
    /// Robota bağlanmanın üç yolu: robotun kendi ağı, telefonun internet paylaşımı, ortak Wi-Fi.
    /// Bağlantı yokken hepsi sürekli yoklanır. Telefonun Wi-Fi'ı kapalıysa da çalışır.
    /// </summary>
    public sealed partial class Uygulama
    {
        const string RobotSifre = "hizli_robot_sifre", RobotAgAdi = "hizli_robot_ag", PaylasimAd = "hizli_paylasim_ad", PaylasimSifre = "hizli_paylasim_sifre";
        string _bagMesaj = "", _katilEski = "";
        float _durumAra, _yoklaAra, _yenidenAra, _kopuk = 0.01f, _katilAra = -1f, _birakAra = -1f;
        Task<string> _yokla; bool _yoklaPaylasim, _paylasimda;
        readonly Queue<(string ip, bool paylasim)> _yoklanacak = new Queue<(string, bool)>();

        // ---------------------------------------------------------------- telefon
#if UNITY_ANDROID && !UNITY_EDITOR
        static AndroidJavaClass _ag;
        static AndroidJavaObject Etkinlik() { using var o = new AndroidJavaClass("com.unity3d.player.UnityPlayer"); return o.GetStatic<AndroidJavaObject>("currentActivity"); }
        static void AgCagir(string ad, params object[] a) { try { _ag?.CallStatic(ad, a); } catch (Exception e) { Debug.LogWarning("[HizliOyun] ag " + ad + ": " + e.Message); } }
        static string AgOku(string ad) { try { return _ag?.CallStatic<string>(ad) ?? ""; } catch (Exception e) { Debug.LogWarning("[HizliOyun] ag " + ad + ": " + e.Message); return ""; } }
        static void AgBasla()
        {
            try { _ag = new AndroidJavaClass("com.bitirme.ag.RobotAgi"); using var e = Etkinlik(); _ag.CallStatic("basla", e); }
            catch (Exception h) { Debug.LogWarning("[HizliOyun] ag: " + h.Message); _ag = null; }
        }
        static void PaylasimAyariAc() { using var e = Etkinlik(); AgCagir("paylasimAyari", e); }
        const bool Telefon = true;
#else
        static void AgCagir(string ad, params object[] a) { }
        static string AgOku(string ad) => "";
        static void AgBasla() { }
        static void PaylasimAyariAc() { }
        const bool Telefon = false;
#endif

        // ---------------------------------------------------------------- arama
        static readonly byte[] Soru = Encoding.ASCII.GetBytes("{\"t\":\"bul\"}");

        /// <summary>Verilen adresin bulunduğu ağdaki bütün adreslere "robot musun" diye sorar, ilk cevap vereni döner. Yarım saniye sürer.</summary>
        public static async Task<string> AgdaBul(string ip)
        {
            try
            {
                string bas = ip.Substring(0, ip.LastIndexOf('.') + 1);
                using var udp = new UdpClient(AddressFamily.InterNetwork);
                for (int tur = 0; tur < 2; tur++)
                {
                    for (int i = 1; i < 255; i++)
                    {
                        string h = bas + i;
                        if (h != ip) try { udp.Send(Soru, Soru.Length, h, UdpRobotConnection.UdpPort); } catch (SocketException) { }
                    }
                    var son = Task.Delay(350);
                    while (true)
                    {
                        var al = udp.ReceiveAsync();
                        if (await Task.WhenAny(al, son) != al) break;
                        if (al.IsFaulted) continue;
                        if (Encoding.UTF8.GetString(al.Result.Buffer).Contains("\"robot\"")) return al.Result.RemoteEndPoint.Address.ToString();
                    }
                }
            }
            catch (Exception) { }
            return null;
        }

        static List<(string ip, string yayin, bool paylasim)> YerelAglarGenis()
        {
            var l = new List<(string ip, string yayin, bool paylasim)>();
            if (Telefon)
            {
                foreach (var s in AgOku("yerelAglar").Split('\n'))
                {
                    var p = s.Split('|'); if (p.Length != 2) continue;
                    string ip = p[0]; int son = ip.LastIndexOf('.');
                    string yayin = son > 0 ? ip.Substring(0, son + 1) + "255" : "255.255.255.255";
                    l.Add((ip, yayin, p[1] == "1"));
                }
                return l;
            }
            try
            {
                foreach (var a in NetworkInterface.GetAllNetworkInterfaces())
                {
                    if (a.OperationalStatus != OperationalStatus.Up || a.NetworkInterfaceType == NetworkInterfaceType.Loopback) continue;
                    string ad = (a.Name + " " + a.Description);
                    if (ad.Contains("vEthernet") || ad.Contains("WARP") || ad.Contains("Cloudflare") || ad.Contains("Tailscale") || ad.Contains("WireGuard") || ad.Contains("ZeroTier") || ad.Contains("Tunnel")) continue;
                    foreach (var u in a.GetIPProperties().UnicastAddresses)
                    {
                        var b = u.Address.GetAddressBytes();
                        if (b.Length != 4) continue;
                        var m = u.IPv4Mask != null ? u.IPv4Mask.GetAddressBytes() : null;
                        if (m != null && m.Length == 4 && m[0] == 255 && m[1] == 255 && m[2] == 255 && m[3] == 255) continue;
                        if (!(b[0] == 10 || b[0] == 192 && b[1] == 168 || b[0] == 172 && b[1] >= 16 && b[1] < 32)) continue;
                        string yayin = $"{b[0]}.{b[1]}.{b[2]}.255";
                        if (m != null && m.Length == 4)
                            yayin = $"{(b[0] | (byte)~m[0])}.{(b[1] | (byte)~m[1])}.{(b[2] | (byte)~m[2])}.{(b[3] | (byte)~m[3])}";
                        l.Add((u.Address.ToString(), yayin, false));
                    }
                }
            }
            catch (Exception) { }
            return l;
        }

        static List<(string ip, bool paylasim)> YerelAglar()
        {
            var l = new List<(string ip, bool paylasim)>();
            foreach (var (ip, _, p) in YerelAglarGenis()) l.Add((ip, p));
            return l;
        }

        /// <summary>Bağlantı yokken yerel ağları sırayla yoklar. Kopan bağlantıda robotun adresi değişmiş olabilir, arama baştan başlar.</summary>
        void BaglantiGuncelle(float dt)
        {
            if (_robot == null || !string.IsNullOrEmpty(Ayar.Ortam("ROBOT"))) return;
            if (_coklu != null && (_coklu.BaskaCihazdaRobot || (_coklu.BulunanOda != null && _coklu.BulunanOda.robotlu)) && !link.IsConnected) return;      // başka cihaz gerçek robota bağlı, onu çalmıyoruz
            KatilGuncelle(dt);
            if (link.IsConnected)
            {
                if (_kopuk > 0f && RobotBagli)
                {
                    StartCoroutine(_panel.Refresh(link.Host));      // robot yeni ağında birinin ulaştığını görsün, eski ağına dönmesin
                    string bas = link.Host.Substring(0, link.Host.LastIndexOf('.') + 1);
                    _paylasimda = link.Host != RobotDiscovery.SetupApHost && YerelAglar().Exists(a => a.paylasim && a.ip.StartsWith(bas));
                    _bagMesaj = "";
                }
                _kopuk = _yenidenAra = 0f; _yoklanacak.Clear(); return;
            }
            _kopuk += dt;
            if (link.Host != null && (_yenidenAra += dt) > 12f) { _yenidenAra = 0f; link.FindRobot(); }      // robotun adresi değişmiş olabilir
            if (_yokla != null)
            {
                if (!_yokla.IsCompleted) return;
                string ip = _yokla.Status == TaskStatus.RanToCompletion ? _yokla.Result : null; _yokla = null;
                if (ip != null) { _paylasimda = _yoklaPaylasim; Debug.Log("[HizliOyun] robot bulundu" + (_paylasimda ? ", telefonun internetinde" : "")); _yoklanacak.Clear(); link.UseRobot(ip); _yoklaAra = 4f; return; }
                if (_yoklaPaylasim) AgCagir("paylasim", false);
            }
            if (_yoklanacak.Count > 0)
            {
                var (ip, p) = _yoklanacak.Dequeue();
                _yoklaPaylasim = p; if (Telefon) AgCagir("paylasim", p);
                _yokla = Task.Run(() => AgdaBul(ip));
                return;
            }
            if ((_yoklaAra -= dt) > 0f || _kopuk < 2f) return;
            _yoklaAra = 4f;
            foreach (var a in YerelAglar()) _yoklanacak.Enqueue(a);
        }

        // ---------------------------------------------------------------- robotun kendi ağı
        /// <summary>Robot başka ağdaysa kendi ağını açtırır, sonra telefonu o ağa sokar.</summary>
        void RobotAginaGec(string ad, string sifre)
        {
            PlayerPrefs.SetString(RobotSifre, sifre); PlayerPrefs.Save();
            if (RobotBagli && link.Host == RobotDiscovery.SetupApHost) { _bagMesaj = "Robotun ağındasın, sürebilirsin."; return; }
            if (!RobotBagli) { KatilBasla(0f); return; }
            _bagMesaj = "Robot kendi ağını açıyor";
            if (!string.IsNullOrEmpty(_panel.Status?.kurulum_agi)) PlayerPrefs.SetString(RobotAgAdi, _panel.Status.kurulum_agi);
            StartCoroutine(_panel.Post(link.Host, "/api/kurulum-modu", "{}", (ok, hata) => { if (ok) KatilBasla(5f); else _bagMesaj = hata; }));
        }

        void KatilBasla(float bekle)
        {
            if (Telefon) { _katilAra = bekle; _bagMesaj = bekle > 0f ? "Robot kendi ağını açıyor" : "Robotun ağı aranıyor"; }
            else _bagMesaj = "Bu bilgisayarı Robot- ile başlayan ağa bağla, oyun robotu kendisi bulur.";
        }

        void KatilGuncelle(float dt)
        {
            if (_birakAra > 0f && (_birakAra -= dt) <= 0f) AgCagir("birak");
            if (_katilAra >= 0f && (_katilAra -= dt) < 0f) { _katilEski = ""; _bagMesaj = "Robotun ağı aranıyor"; AgCagir("katil", PlayerPrefs.GetString(RobotAgAdi, ""), PlayerPrefs.GetString(RobotSifre, "")); }
            if (!Telefon || (_durumAra -= dt) > 0f) return;
            _durumAra = 0.25f;
            string d = AgOku("durum"); if (d == _katilEski) return;
            _katilEski = d;
            Debug.Log("[HizliOyun] robotun agi: " + d);
            if (d == "bagli") { _bagMesaj = "Robotun ağındasın, sürebilirsin."; _paylasimda = false; _yoklanacak.Clear(); link.UseRobot(RobotDiscovery.SetupApHost); }
            else if (d == "olmadi") { _bagMesaj = "Robotun ağına girilemedi. Robot açık mı, şifre doğru mu?"; PlayerPrefs.DeleteKey(RobotAgAdi); }
            else if (d == "koptu") _bagMesaj = "Robotun ağı koptu.";
            else if (d == "elle") _bagMesaj = "Telefonun Wi-Fi ayarından Robot- ile başlayan ağa bağlan, oyun robotu kendisi bulur.";
        }

        // ---------------------------------------------------------------- telefonun interneti
        /// <summary>Paylaşımın adı ve şifresi robota kaydedilir. Sonra her açılışta robot paylaşımı kendisi bulur.</summary>
        void PaylasimaGec(string ad, string sifre)
        {
            PlayerPrefs.SetString(PaylasimAd, ad); PlayerPrefs.SetString(PaylasimSifre, sifre); PlayerPrefs.Save();
            if (RobotBagli && _paylasimda) { _bagMesaj = "Robot telefonunun internetinde, sürebilirsin."; return; }
            if (!RobotBagli) { _bagMesaj = "Paylaşımı aç. Robot onu bir kez öğrendiyse kendisi bağlanır, öğrenmediyse önce robotun kendi ağına bağlan."; PaylasimAyariAc(); return; }
            _bagMesaj = "Robota öğretiliyor";
            string host = link.Host, veri = RobotPanelClient.Json("ssid", ad, "sifre", sifre);
            // önce kaydedilir: ilk deneme tutmazsa da robot ağı unutmaz (eski robot yazılımında bu yol yok, o zaman doğrudan geçer)
            StartCoroutine(_panel.Post(host, "/api/kaydet", veri, (_, __) =>
                StartCoroutine(_panel.Post(host, "/api/baglan", veri, (ok, hata) =>
                {
                    if (!ok) { _bagMesaj = hata; return; }
                    _bagMesaj = "Şimdi internet paylaşımını aç. Robot bir dakika içinde bağlanır.";
                    _birakAra = 1.5f; PaylasimAyariAc();
                }))));
        }

        // ---------------------------------------------------------------- ekranlar
        string BagliYol => !RobotBagli ? "" : link.Host == RobotDiscovery.SetupApHost ? "robot" : _paylasimda ? "telefon" : "wifi";

        void BaglanGoster()
        {
            DunyaTemizle(); Ac(Ekran.Baglan); _bagMesaj = "";
            if (RobotBagli) StartCoroutine(_panel.Refresh(link.Host));
            _ekranlar.Baglan(() => BagliYol, () => _bagMesaj != "" ? _bagMesaj : _robot != null ? _robot.Durum : "",
                () => Gec(RobotAgiGoster), () => Gec(PaylasimGoster), () => { if (RobotBagli) Gec(WifiGoster); else _bagMesaj = "Önce robotun kendi ağına bağlan, sonra ev Wi-Fi'ını seç."; }, () => Gec(EkipGoster));
        }

        void RobotAgiGoster()
        {
            Ac(Ekran.Baglan); _bagMesaj = "";
            _ekranlar.AgFormu("ROBOTUN KENDİ AĞI", "Robot kendi Wi-Fi'ını açar, sen ona bağlanırsın. İnternet gerekmez.", null, PlayerPrefs.GetString(RobotSifre, ""), "Robotun ağ şifresi",
                () => _bagMesaj != "" ? _bagMesaj : _robot != null ? _robot.Durum : "", RobotAginaGec, () => Gec(BaglanGoster));
        }

        void PaylasimGoster()
        {
            Ac(Ekran.Baglan); _bagMesaj = "";
            _ekranlar.AgFormu("TELEFONUN İNTERNETİ", "İnternet paylaşımının adını ve şifresini yaz. Paylaşım 2,4 GHz olmalı. Bir kez yeter.", PlayerPrefs.GetString(PaylasimAd, ""), PlayerPrefs.GetString(PaylasimSifre, ""), "Paylaşım şifresi",
                () => _bagMesaj != "" ? _bagMesaj : _robot != null ? _robot.Durum : "", PaylasimaGec, () => Gec(BaglanGoster));
        }
    }
}
