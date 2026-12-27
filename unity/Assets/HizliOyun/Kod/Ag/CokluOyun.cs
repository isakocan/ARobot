using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Net;
using System.Net.Sockets;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using ARaki.AR;
using UnityEngine;

namespace HizliOyun
{
    public enum OdaModu { Yaris = 0, Safari = 1, Serbest = 2 }

    /// <summary>Safari ve Serbest modlarda diğer oyuncuların canlı 3B konumu ve skoru.</summary>
    public sealed class AgGezgin
    {
        public readonly int Id;
        public readonly string Ad;
        public readonly bool GercekRobot;
        public Takili Takili;
        public Vector2 Yer, HedefYer;
        public float Yaw, HedefYaw, Hiz, SonPaket;
        public bool Nitro, KornaTetik, Ilk = true;
        public int SkorPara, SkorAdet;
        public bool Bitti;

        public AgGezgin(int id, string ad, bool gercekRobot, Takili takili)
        {
            Id = id; Ad = ad; GercekRobot = gercekRobot;
            Takili = takili != null ? takili.Kopya() : new Takili();
        }

        public bool Koptu(float zaman) => !Ilk && zaman - SonPaket > 2.5f;

        public void PaketAl(float x, float z, float yaw, float hiz, bool nitro, bool korna, float zaman)
        {
            HedefYer = new Vector2(x, z); HedefYaw = yaw; Hiz = hiz; Nitro = nitro;
            KornaTetik |= korna; SonPaket = zaman;
            if (Ilk) { Ilk = false; Yer = HedefYer; Yaw = HedefYaw; }
        }

        public void Yumusat(float dt)
        {
            if (Ilk) return;
            float k = 1f - Mathf.Exp(-dt * 12f);
            Yer = Vector2.Lerp(Yer, HedefYer, k);
            Yaw = Mathf.LerpAngle(Yaw, HedefYaw, k);
        }
    }

    [Serializable]
    public sealed class OdaOyuncu
    {
        public int id;
        public string ad;
        public Takili takili = new Takili();
        public bool gercekRobot;
    }

    public sealed class OdaBilgisi
    {
        public string ip, ad;
        public int tcpPort, udpPort, sayi;
        public OdaModu mod;
        public bool robotlu, yarista;
        public float sonGorulme;
        public bool Katilabilir => !yarista || mod == OdaModu.Serbest;
    }

    [Serializable]
    sealed class OdaZarfi
    {
        public string t, ad, mesaj;
        public int id, tcp, udp, sayi, mod, tohum, dunya, tur, para, adet;
        public float sure, ox, oz, yx, yz;
        public bool robot, yarista, bitti;
        public Takili takili;
        public PistKaydi pist;
        public List<OdaOyuncu> oyuncular;
    }

    /// <summary>
    /// Aynı Wi-Fi'daki telefon ve PC'lerin internetsiz canlı yarışması.
    /// İlk robota bağlanan (veya oda açan) ev sahibi olur, diğerleri otomatik keşfedip sanal arabayla katılır.
    /// Tüm JsonUtility ayrıştırmaları ve olay çağrıları ana iş parçacığında yapılır.
    /// </summary>
    public sealed class CokluOyun
    {
        public const int EnCokOyuncu = 4;
        readonly int _udpPort, _tcpPort;
        readonly Func<List<(string ip, bool paylasim)>> _yerelAglar;
        readonly HashSet<string> _kendiIp = new HashSet<string>();

        // durum
        public bool EvSahibi { get; private set; }
        public bool Misafir { get; private set; }
        public bool Aktif => EvSahibi || Misafir;
        public bool Yarista { get; private set; }
        public int BenId { get; private set; } = -1;
        public OdaModu Mod { get; private set; }
        public Vector2 OdaOrta { get; private set; }
        public Vector2 OdaYarim { get; private set; } = new Vector2(1.9f, 1.5f);
        public Pist OdaPisti { get; private set; }
        public readonly List<OdaOyuncu> Oyuncular = new List<OdaOyuncu>();
        public OdaBilgisi BulunanOda { get; private set; }
        public bool BaskaCihazdaRobot { get; private set; }

        // olaylar (ana iş parçacığı)
        public event Action ListeDegisti;
        public event Action<OdaModu, int, int, int> OyunBasla; // mod, tohum, dunya, tur
        public event Action<int, float, float, float, bool, bool, float, float> KonumGeldi;
        public event Action<int, float, float, float, float, bool, bool> DunyaKonumGeldi;
        public event Action<int, float> BittiGeldi;
        public event Action<int, int, int, bool> SkorGeldi;
        public event Action OdayaDonuldu;
        public event Action<string> Kapandi;

        // kuyruklar
        readonly ConcurrentQueue<(string ip, int port, string json)> _tcpGelen = new ConcurrentQueue<(string, int, string)>();
        readonly ConcurrentQueue<(string ip, int port, string msg)> _udpGelen = new ConcurrentQueue<(string, int, string)>();
        readonly ConcurrentQueue<string> _tcpKopan = new ConcurrentQueue<string>();
        readonly ConcurrentQueue<int> _misafirKopan = new ConcurrentQueue<int>();

        // ev sahibi soketleri
        TcpListener _sunucu;
        CancellationTokenSource _sunucuCts;
        readonly object _bagKilit = new object();
        readonly Dictionary<int, Baglanti> _baglar = new Dictionary<int, Baglanti>();
        int _siradakiId = 1;
        string _odaAd = "";
        bool _odaRobotlu, _robotSahibi;
        PistKaydi _pistKaydi;

        // ortak UDP dinleyici (ev sahibi keşif + konum)
        UdpClient _udp;
        CancellationTokenSource _udpCts;
        bool _udpAcik;

        // misafir soketleri
        TcpClient _istemci;
        StreamWriter _istemciYaz;
        CancellationTokenSource _istemciCts;
        IPEndPoint _hostUdp;
        readonly object _yazKilit = new object();

        // arama zamanlayıcıları
        UdpClient _araUdp;
        CancellationTokenSource _araCts;
        float _araSay, _yayinBos, _doluSon = -99f, _saat;
        bool _unicastCalisiyor;
        readonly byte[] _bulBytes = Encoding.UTF8.GetBytes("{\"t\":\"bul_oda\"}");

        sealed class Baglanti
        {
            public int id;
            public TcpClient tcp;
            public StreamWriter yaz;
            public IPEndPoint udp;
            public readonly object kilit = new object();
        }

        public CokluOyun(Func<List<(string ip, bool paylasim)>> yerelAglar)
        {
            _yerelAglar = yerelAglar;
            int baz = 8095;
            if (int.TryParse(Ayar.Ortam("COKLU_PORT"), out int o) && o > 1024 && o < 65500) baz = o;
            _udpPort = baz; _tcpPort = baz + 1;
            KendiIpleriYenile();
        }

        void KendiIpleriYenile()
        {
            _kendiIp.Clear(); _kendiIp.Add("127.0.0.1");
            try { foreach (var (ip, _) in _yerelAglar()) _kendiIp.Add(ip); } catch { }
        }

        // ---------------------------------------------------------------- keşif / robot sahipliği
        public void RobotSahibiAyarla(bool sahip)
        {
            _robotSahibi = sahip;
            if (sahip) UdpDinleAc(_udpPort);
            else if (!EvSahibi && !Misafir) UdpDinleKapat();
        }

        static void UdpHataSustur(UdpClient sok)
        {
            try
            {
                const int SIO_UDP_CONNRESET = -1744830452;
                sok.Client.IOControl((IOControlCode)SIO_UDP_CONNRESET, new byte[] { 0, 0, 0, 0 }, null);
            }
            catch { }
        }

        void UdpDinleAc(int port)
        {
            if (_udpAcik) return;
            try
            {
                _udp = new UdpClient(new IPEndPoint(IPAddress.Any, port));
                _udp.EnableBroadcast = true;
                UdpHataSustur(_udp);
                _udpCts = new CancellationTokenSource();
                _udpAcik = true;
                var ct = _udpCts.Token; var sok = _udp;
                Task.Run(() => UdpOkuDongu(sok, ct));
            }
            catch (Exception e) { Debug.LogWarning("[HizliOyun] coklu udp acilamadi (" + port + "): " + e.Message); _udpAcik = false; }
        }

        void UdpDinleKapat()
        {
            _udpAcik = false;
            try { _udpCts?.Cancel(); } catch { }
            try { _udp?.Close(); } catch { }
            _udp = null; _udpCts = null;
        }

        void UdpOkuDongu(UdpClient sok, CancellationToken ct)
        {
            while (!ct.IsCancellationRequested)
            {
                byte[] b; IPEndPoint kim = null;
                try { b = sok.Receive(ref kim); }
                catch (SocketException) { if (ct.IsCancellationRequested) break; continue; }
                catch (ObjectDisposedException) { break; }
                catch { if (ct.IsCancellationRequested) break; continue; }
                if (b == null || b.Length == 0 || kim == null) continue;
                string s = Encoding.UTF8.GetString(b);
                if (s.StartsWith("{\"t\":\"bul_oda\"", StringComparison.Ordinal))
                {
                    if (EvSahibi)
                    {
                        string yanit = $"{{\"t\":\"oda\",\"ad\":\"{Kacis(_odaAd)}\",\"tcp\":{_tcpPort},\"udp\":{_udpPort},\"sayi\":{Oyuncular.Count},\"mod\":{(int)Mod},\"robot\":{(_odaRobotlu ? "true" : "false")},\"yarista\":{(Yarista ? "true" : "false")}}}";
                        byte[] yb = Encoding.UTF8.GetBytes(yanit);
                        try { sok.Send(yb, yb.Length, kim); } catch { }
                    }
                    else if (_robotSahibi)
                    {
                        byte[] yb = Encoding.UTF8.GetBytes("{\"t\":\"robot_dolu\"}");
                        try { sok.Send(yb, yb.Length, kim); } catch { }
                    }
                    continue;
                }
                _udpGelen.Enqueue((kim.Address.ToString(), kim.Port, s));
            }
        }

        /// <summary>Ana ekrandayken aynı Wi-Fi'daki açık odayı ve robotun başka cihazda olup olmadığını arar.</summary>
        public void OdaAraGuncelle(float dt)
        {
            if (Aktif) return;
            if (_araUdp == null)
            {
                try
                {
                    _araUdp = new UdpClient(new IPEndPoint(IPAddress.Any, 0)) { EnableBroadcast = true };
                    UdpHataSustur(_araUdp);
                    _araCts = new CancellationTokenSource();
                    var ct = _araCts.Token; var sok = _araUdp;
                    Task.Run(() =>
                    {
                        while (!ct.IsCancellationRequested)
                        {
                            byte[] b; IPEndPoint kim = null;
                            try { b = sok.Receive(ref kim); }
                            catch (SocketException) { if (ct.IsCancellationRequested) break; continue; }
                            catch (ObjectDisposedException) { break; }
                            catch { if (ct.IsCancellationRequested) break; continue; }
                            if (b != null && b.Length > 0 && kim != null)
                                _udpGelen.Enqueue((kim.Address.ToString(), kim.Port, Encoding.UTF8.GetString(b)));
                        }
                    });
                }
                catch (Exception e) { Debug.LogWarning("[HizliOyun] coklu arama udp acilamadi: " + e.Message); return; }
            }
            if ((_araSay -= dt) <= 0f)
            {
                _araSay = 1.2f;
                try { _araUdp.Send(_bulBytes, _bulBytes.Length, new IPEndPoint(IPAddress.Broadcast, _udpPort)); } catch { }
                try { _araUdp.Send(_bulBytes, _bulBytes.Length, new IPEndPoint(IPAddress.Loopback, _udpPort)); } catch { }
                try
                {
                    foreach (var (ip, _) in _yerelAglar())
                    {
                        int son = ip.LastIndexOf('.');
                        if (son > 0) try { _araUdp.Send(_bulBytes, _bulBytes.Length, new IPEndPoint(IPAddress.Parse(ip.Substring(0, son + 1) + "255"), _udpPort)); } catch { }
                    }
                }
                catch { }
            }
            if (BulunanOda == null && !_robotSahibi && !BaskaCihazdaRobot && (_yayinBos += dt) > 3f && !_unicastCalisiyor)
            {
                _yayinBos = 0f; _unicastCalisiyor = true;
                var aglar = _yerelAglar(); var sok = _araUdp;
                Task.Run(() =>
                {
                    try
                    {
                        foreach (var (ip, _) in aglar)
                        {
                            int son = ip.LastIndexOf('.'); if (son <= 0) continue;
                            string bas = ip.Substring(0, son + 1);
                            for (int i = 1; i < 255; i++)
                            {
                                string h = bas + i; if (h == ip) continue;
                                try { sok.Send(_bulBytes, _bulBytes.Length, h, _udpPort); } catch { }
                            }
                        }
                    }
                    finally { _unicastCalisiyor = false; }
                });
            }
        }

        void AraKapat()
        {
            try { _araCts?.Cancel(); } catch { }
            try { _araUdp?.Close(); } catch { }
            _araUdp = null; _araCts = null;
        }

        // ---------------------------------------------------------------- ev sahibi (host)
        public bool OdaAc(string ad, Takili takili, Pist pist, bool gercekRobot, OdaModu mod = OdaModu.Yaris, Vector2 odaOrta = default, Vector2 odaYarim = default)
        {
            Kapat(false);
            AraKapat();
            KendiIpleriYenile();
            if (pist == null && mod != OdaModu.Serbest) return false;
            try
            {
                _sunucu = new TcpListener(IPAddress.Any, _tcpPort);
                _sunucu.Start();
                _sunucuCts = new CancellationTokenSource();
            }
            catch (Exception e)
            {
                Debug.LogWarning("[HizliOyun] oda acilamadi: " + e.Message);
                return false;
            }
            UdpDinleAc(_udpPort);
            if (!_udpAcik) { try { _sunucu.Stop(); } catch { } _sunucu = null; return false; }

            EvSahibi = true; Yarista = false; BenId = 0; Mod = mod;
            _odaAd = string.IsNullOrWhiteSpace(ad) ? "Ev Sahibi" : ad.Trim();
            _odaRobotlu = gercekRobot;
            OdaOrta = odaOrta;
            OdaYarim = odaYarim.sqrMagnitude > 0.01f ? odaYarim : new Vector2(1.9f, 1.5f);
            OdaPisti = pist;
            _pistKaydi = pist != null ? new PistKaydi
            {
                pistId = pist.Id,
                noktalar = new List<Vector2>(pist.Orta),
                kol = pist.Duz != null ? new List<Vector2>(pist.Duz.Kol) : new List<Vector2>()
            } : null;
            _siradakiId = 1;
            Oyuncular.Clear();
            Oyuncular.Add(new OdaOyuncu { id = 0, ad = _odaAd, takili = takili.Kopya(), gercekRobot = gercekRobot });
            BulunanOda = null;

            var ct = _sunucuCts.Token; var din = _sunucu;
            Task.Run(() => SunucuKabulDongu(din, ct));
            ListeDegisti?.Invoke();
            Debug.Log($"[HizliOyun] oda acildi: {_odaAd} (mod {mod}, udp {_udpPort}, tcp {_tcpPort}, robot {gercekRobot})");
            return true;
        }

        public void ModSec(OdaModu yeni)
        {
            if (!EvSahibi || Yarista) return;
            if (yeni != OdaModu.Serbest && OdaPisti == null) return;
            if (Mod == yeni) return;
            Mod = yeni;
            HepsineTcp(new OdaZarfi { t = "mod", mod = (int)yeni });
            ListeDegisti?.Invoke();
        }

        void SunucuKabulDongu(TcpListener din, CancellationToken ct)
        {
            try
            {
                while (!ct.IsCancellationRequested)
                {
                    var tcp = din.AcceptTcpClient();
                    tcp.NoDelay = true;
                    Task.Run(() => SunucuIstemciOku(tcp, ct));
                }
            }
            catch { }
        }

        void SunucuIstemciOku(TcpClient tcp, CancellationToken ct)
        {
            int ben = -1;
            try
            {
                var ip = ((IPEndPoint)tcp.Client.RemoteEndPoint).Address.ToString();
                using var oku = new StreamReader(tcp.GetStream(), Encoding.UTF8);
                var yaz = new StreamWriter(tcp.GetStream(), new UTF8Encoding(false)) { AutoFlush = true };
                string ilk = oku.ReadLine();
                if (ilk == null) { tcp.Close(); return; }
                lock (_bagKilit)
                {
                    ben = _siradakiId++;
                    _baglar[ben] = new Baglanti { id = ben, tcp = tcp, yaz = yaz };
                }
                _tcpGelen.Enqueue((ip, ben, ilk));
                while (!ct.IsCancellationRequested)
                {
                    string satir = oku.ReadLine();
                    if (satir == null) break;
                    _tcpGelen.Enqueue((ip, ben, satir));
                }
            }
            catch { }
            finally
            {
                if (ben >= 0) { lock (_bagKilit) _baglar.Remove(ben); _misafirKopan.Enqueue(ben); }
                try { tcp.Close(); } catch { }
            }
        }

        void HepsineTcp(OdaZarfi z, int haric = -1)
        {
            string s = JsonUtility.ToJson(z);
            lock (_bagKilit)
            {
                foreach (var kv in _baglar)
                {
                    if (kv.Key == haric) continue;
                    try { lock (kv.Value.kilit) kv.Value.yaz.WriteLine(s); } catch { }
                }
            }
        }

        void BirineTcp(int id, OdaZarfi z)
        {
            string s = JsonUtility.ToJson(z);
            lock (_bagKilit)
            {
                if (!_baglar.TryGetValue(id, out var b)) return;
                try { lock (b.kilit) b.yaz.WriteLine(s); } catch { }
            }
        }

        public void OyunBaslat(int tohum, DunyaTuru dunya, int tur)
        {
            if (!EvSahibi) return;
            Yarista = true;
            HepsineTcp(new OdaZarfi { t = "basla", mod = (int)Mod, tohum = tohum, dunya = (int)dunya, tur = tur });
            OyunBasla?.Invoke(Mod, tohum, (int)dunya, tur);
        }

        public void OdayaDon()
        {
            if (!EvSahibi) return;
            Yarista = false;
            HepsineTcp(new OdaZarfi { t = "oda_don" });
            OdayaDonuldu?.Invoke();
        }

        // ---------------------------------------------------------------- misafir (guest)
        public void Katil(string ip, int tcpPort, int udpPort, string ad, Takili takili)
        {
            Kapat(false);
            AraKapat();
            Misafir = true; Yarista = false; BenId = -1;
            Oyuncular.Clear();
            _hostUdp = new IPEndPoint(IPAddress.Parse(ip), udpPort);
            UdpDinleAc(0);
            int benimUdp = _udpAcik ? ((IPEndPoint)_udp.Client.LocalEndPoint).Port : 0;
            _istemciCts = new CancellationTokenSource();
            var ct = _istemciCts.Token;
            string benimAd = string.IsNullOrWhiteSpace(ad) ? "Misafir" : ad.Trim();
            var benimTakili = takili.Kopya();
            Task.Run(() =>
            {
                try
                {
                    var tcp = new TcpClient { NoDelay = true };
                    var bag = tcp.ConnectAsync(ip, tcpPort);
                    if (!bag.Wait(5000)) { _tcpKopan.Enqueue("Odaya bağlanılamadı"); try { tcp.Close(); } catch { } return; }
                    _istemci = tcp;
                    var yaz = new StreamWriter(tcp.GetStream(), new UTF8Encoding(false)) { AutoFlush = true };
                    _istemciYaz = yaz;
                    string katil = JsonUtility.ToJson(new OdaZarfi { t = "katil", ad = benimAd, takili = benimTakili, udp = benimUdp });
                    lock (_yazKilit) yaz.WriteLine(katil);
                    using var oku = new StreamReader(tcp.GetStream(), Encoding.UTF8);
                    while (!ct.IsCancellationRequested)
                    {
                        string satir = oku.ReadLine();
                        if (satir == null) break;
                        _tcpGelen.Enqueue((ip, 0, satir));
                    }
                    if (!ct.IsCancellationRequested) _tcpKopan.Enqueue("Oda kapandı");
                }
                catch { if (!ct.IsCancellationRequested) _tcpKopan.Enqueue("Odaya bağlanılamadı"); }
            });
        }

        void HostTcp(OdaZarfi z)
        {
            if (!Misafir || _istemciYaz == null) return;
            try { string s = JsonUtility.ToJson(z); lock (_yazKilit) _istemciYaz.WriteLine(s); } catch { }
        }

        // ---------------------------------------------------------------- yarış içi gönderim
        public void KonumGonder(float s, float d, float hiz, bool nitro, bool yildiz, float takla, float ucusT)
        {
            if (!Aktif || !_udpAcik || _udp == null) return;
            int bit = (nitro ? 1 : 0) | (yildiz ? 2 : 0);
            string p = string.Format(CultureInfo.InvariantCulture, "P|{0}|{1:0.000}|{2:0.000}|{3:0.000}|{4}|{5:0.00}|{6:0.00}", BenId, s, d, hiz, bit, takla, ucusT);
            byte[] b = Encoding.ASCII.GetBytes(p);
            if (EvSahibi) UdpMisafirlereIlet(b, -1);
            else if (_hostUdp != null) { try { _udp.Send(b, b.Length, _hostUdp); } catch { } }
        }

        public void DunyaKonumGonder(float x, float z, float yaw, float hiz, bool nitro, bool korna)
        {
            if (!Aktif || !_udpAcik || _udp == null) return;
            int bit = (nitro ? 1 : 0) | (korna ? 2 : 0);
            string p = string.Format(CultureInfo.InvariantCulture, "W|{0}|{1:0.000}|{2:0.000}|{3:0.0}|{4:0.000}|{5}", BenId, x, z, yaw, hiz, bit);
            byte[] b = Encoding.ASCII.GetBytes(p);
            if (EvSahibi) UdpMisafirlereIlet(b, -1);
            else if (_hostUdp != null) { try { _udp.Send(b, b.Length, _hostUdp); } catch { } }
        }

        void UdpMisafirlereIlet(byte[] b, int haric)
        {
            lock (_bagKilit)
            {
                foreach (var kv in _baglar)
                {
                    if (kv.Key == haric || kv.Value.udp == null) continue;
                    try { _udp.Send(b, b.Length, kv.Value.udp); } catch { }
                }
            }
        }

        public void BittiGonder(float sure)
        {
            if (!Aktif) return;
            var z = new OdaZarfi { t = "bitti", id = BenId, sure = sure };
            if (EvSahibi) { HepsineTcp(z); BittiGeldi?.Invoke(BenId, sure); }
            else HostTcp(z);
        }

        public void SkorGonder(int para, int adet, bool bitti)
        {
            if (!Aktif) return;
            var z = new OdaZarfi { t = "skor", id = BenId, para = para, adet = adet, bitti = bitti };
            if (EvSahibi) { HepsineTcp(z); SkorGeldi?.Invoke(BenId, para, adet, bitti); }
            else HostTcp(z);
        }

        // ---------------------------------------------------------------- ana döngü
        public void Guncelle(float dt)
        {
            _saat += dt;
            if (BulunanOda != null && _saat - BulunanOda.sonGorulme > 4f) BulunanOda = null;
            if (BaskaCihazdaRobot && _saat - _doluSon > 4f) BaskaCihazdaRobot = false;

            while (_udpGelen.TryDequeue(out var u)) UdpIsle(u.ip, u.port, u.msg);
            while (_tcpGelen.TryDequeue(out var t)) TcpIsle(t.ip, t.port, t.json);
            while (_misafirKopan.TryDequeue(out int id))
            {
                if (!EvSahibi) continue;
                int idx = Oyuncular.FindIndex(o => o.id == id);
                if (idx >= 0) { Oyuncular.RemoveAt(idx); HepsineTcp(new OdaZarfi { t = "liste", oyuncular = new List<OdaOyuncu>(Oyuncular) }); ListeDegisti?.Invoke(); }
            }
            while (_tcpKopan.TryDequeue(out string sebep))
            {
                if (!Misafir) continue;
                Kapat(false);
                Kapandi?.Invoke(sebep);
            }
        }

        void UdpIsle(string ip, int port, string msg)
        {
            if (msg.StartsWith("P|", StringComparison.Ordinal))
            {
                var p = msg.Split('|');
                if (p.Length < 8) return;
                if (!int.TryParse(p[1], out int id) || id == BenId) return;
                if (!float.TryParse(p[2], NumberStyles.Float, CultureInfo.InvariantCulture, out float s)) return;
                if (!float.TryParse(p[3], NumberStyles.Float, CultureInfo.InvariantCulture, out float d)) return;
                if (!float.TryParse(p[4], NumberStyles.Float, CultureInfo.InvariantCulture, out float hiz)) return;
                if (!int.TryParse(p[5], out int bit)) return;
                if (!float.TryParse(p[6], NumberStyles.Float, CultureInfo.InvariantCulture, out float takla)) return;
                if (!float.TryParse(p[7], NumberStyles.Float, CultureInfo.InvariantCulture, out float ucusT)) return;
                if (EvSahibi)
                {
                    lock (_bagKilit) if (_baglar.TryGetValue(id, out var bg)) bg.udp = new IPEndPoint(IPAddress.Parse(ip), port);
                    UdpMisafirlereIlet(Encoding.ASCII.GetBytes(msg), id);
                }
                KonumGeldi?.Invoke(id, s, d, hiz, (bit & 1) != 0, (bit & 2) != 0, takla, ucusT);
                return;
            }
            if (msg.StartsWith("W|", StringComparison.Ordinal))
            {
                var p = msg.Split('|');
                if (p.Length < 7) return;
                if (!int.TryParse(p[1], out int id) || id == BenId) return;
                if (!float.TryParse(p[2], NumberStyles.Float, CultureInfo.InvariantCulture, out float x)) return;
                if (!float.TryParse(p[3], NumberStyles.Float, CultureInfo.InvariantCulture, out float zCoord)) return;
                if (!float.TryParse(p[4], NumberStyles.Float, CultureInfo.InvariantCulture, out float yaw)) return;
                if (!float.TryParse(p[5], NumberStyles.Float, CultureInfo.InvariantCulture, out float hiz)) return;
                if (!int.TryParse(p[6], out int bit)) return;
                if (EvSahibi)
                {
                    lock (_bagKilit) if (_baglar.TryGetValue(id, out var bg)) bg.udp = new IPEndPoint(IPAddress.Parse(ip), port);
                    UdpMisafirlereIlet(Encoding.ASCII.GetBytes(msg), id);
                }
                DunyaKonumGeldi?.Invoke(id, x, zCoord, yaw, hiz, (bit & 1) != 0, (bit & 2) != 0);
                return;
            }
            if (!msg.StartsWith("{", StringComparison.Ordinal)) return;
            OdaZarfi z; try { z = JsonUtility.FromJson<OdaZarfi>(msg); } catch { return; }
            if (z == null) return;
            if (z.t == "oda" && !Aktif)
            {
                if (BulunanOda == null) Debug.Log($"[HizliOyun] oda bulundu: {z.ad} ({ip}:{z.tcp}, mod {(OdaModu)z.mod})");
                BulunanOda = new OdaBilgisi { ip = ip, ad = z.ad, tcpPort = z.tcp, udpPort = z.udp, sayi = z.sayi, mod = (OdaModu)z.mod, robotlu = z.robot, yarista = z.yarista, sonGorulme = _saat };
            }
            else if (z.t == "robot_dolu" && !_kendiIp.Contains(ip))
            {
                BaskaCihazdaRobot = true; _doluSon = _saat;
            }
        }

        void TcpIsle(string ip, int bagId, string json)
        {
            OdaZarfi z; try { z = JsonUtility.FromJson<OdaZarfi>(json); } catch { return; }
            if (z == null) return;
            if (EvSahibi)
            {
                if (z.t == "katil")
                {
                    if (Oyuncular.Count >= EnCokOyuncu || (Yarista && Mod != OdaModu.Serbest)) { BirineTcp(bagId, new OdaZarfi { t = "red", mesaj = Yarista ? "Yarış sürüyor" : "Oda dolu" }); return; }
                    lock (_bagKilit) if (_baglar.TryGetValue(bagId, out var bg) && z.udp > 0) bg.udp = new IPEndPoint(IPAddress.Parse(ip), z.udp);
                    var o = new OdaOyuncu { id = bagId, ad = string.IsNullOrWhiteSpace(z.ad) ? "Misafir" : z.ad.Trim(), takili = z.takili ?? new Takili(), gercekRobot = false };
                    Oyuncular.Add(o);
                    Debug.Log($"[HizliOyun] odaya katildi: {o.ad} (id {o.id}, {ip})");
                    BirineTcp(bagId, new OdaZarfi { t = "hosgeldin", id = bagId, mod = (int)Mod, yarista = Yarista, ox = OdaOrta.x, oz = OdaOrta.y, yx = OdaYarim.x, yz = OdaYarim.y, pist = _pistKaydi, oyuncular = new List<OdaOyuncu>(Oyuncular) });
                    HepsineTcp(new OdaZarfi { t = "liste", oyuncular = new List<OdaOyuncu>(Oyuncular) }, bagId);
                    ListeDegisti?.Invoke();
                }
                else if (z.t == "bitti")
                {
                    HepsineTcp(z, bagId);
                    BittiGeldi?.Invoke(bagId, z.sure);
                }
                else if (z.t == "skor")
                {
                    HepsineTcp(z, bagId);
                    SkorGeldi?.Invoke(bagId, z.para, z.adet, z.bitti);
                }
            }
            else if (Misafir)
            {
                if (z.t == "red") { Kapat(false); Kapandi?.Invoke(string.IsNullOrEmpty(z.mesaj) ? "Oda dolu" : z.mesaj); }
                else if (z.t == "hosgeldin")
                {
                    BenId = z.id; Mod = (OdaModu)z.mod;
                    OdaOrta = new Vector2(z.ox, z.oz);
                    OdaYarim = z.yx > 0.1f && z.yz > 0.1f ? new Vector2(z.yx, z.yz) : new Vector2(1.9f, 1.5f);
                    if (z.pist != null && z.pist.noktalar != null && z.pist.noktalar.Count > 8)
                        OdaPisti = z.pist.kol != null && z.pist.kol.Count > 8 ? DuzPist.Kur(z.pist.kol) : new Pist(z.pist.noktalar.ToArray());
                    else OdaPisti = null;
                    Oyuncular.Clear();
                    if (z.oyuncular != null) Oyuncular.AddRange(z.oyuncular);
                    if (z.yarista && Mod == OdaModu.Serbest) { Yarista = true; OyunBasla?.Invoke(OdaModu.Serbest, 0, 0, 0); }
                    else ListeDegisti?.Invoke();
                }
                else if (z.t == "mod")
                {
                    Mod = (OdaModu)z.mod;
                    ListeDegisti?.Invoke();
                }
                else if (z.t == "liste")
                {
                    Oyuncular.Clear();
                    if (z.oyuncular != null) Oyuncular.AddRange(z.oyuncular);
                    ListeDegisti?.Invoke();
                }
                else if (z.t == "basla") { Mod = (OdaModu)z.mod; Yarista = true; OyunBasla?.Invoke(Mod, z.tohum, z.dunya, z.tur); }
                else if (z.t == "bitti") BittiGeldi?.Invoke(z.id, z.sure);
                else if (z.t == "skor") SkorGeldi?.Invoke(z.id, z.para, z.adet, z.bitti);
                else if (z.t == "oda_don") { Yarista = false; OdayaDonuldu?.Invoke(); }
                else if (z.t == "kapat") { Kapat(false); Kapandi?.Invoke("Oda kapandı"); }
            }
        }

        public void Kapat(bool bildir = true)
        {
            if (EvSahibi && bildir) HepsineTcp(new OdaZarfi { t = "kapat" });
            EvSahibi = false; Misafir = false; Yarista = false; BenId = -1;
            try { _sunucuCts?.Cancel(); } catch { }
            try { _sunucu?.Stop(); } catch { }
            _sunucu = null; _sunucuCts = null;
            lock (_bagKilit) { foreach (var b in _baglar.Values) try { b.tcp.Close(); } catch { } _baglar.Clear(); }
            try { _istemciCts?.Cancel(); } catch { }
            try { _istemci?.Close(); } catch { }
            _istemci = null; _istemciYaz = null; _istemciCts = null; _hostUdp = null;
            if (!_robotSahibi) UdpDinleKapat();
            AraKapat();
            while (_tcpGelen.TryDequeue(out _)) { }
            while (_udpGelen.TryDequeue(out _)) { }
            while (_misafirKopan.TryDequeue(out _)) { }
            while (_tcpKopan.TryDequeue(out _)) { }
        }

        static string Kacis(string s) => (s ?? "").Replace("\\", "").Replace("\"", "").Replace("\n", " ").Replace("\r", "");
    }
}
