using ARaki.Net;
using UnityEngine;

namespace HizliOyun
{
    /// <summary>Robotun Wi-Fi ayarı (ekip menüsünden). Robotun paneliyle Stillhouse'taki gibi konuşur.</summary>
    public sealed partial class Uygulama
    {
        readonly RobotPanelClient _panel = new RobotPanelClient();
        string _wifiMesaj = "";
        float _panelAra;

        bool RobotBagli => _robot != null && link.IsConnected && !string.IsNullOrEmpty(link.Host);

        void WifiGoster()
        {
            DunyaTemizle(); Ac(Ekran.Wifi);
            _wifiMesaj = ""; _panelAra = 0f;
            _ekranlar.Wifi(() => _panel.Status, () => _wifiMesaj != "" ? _wifiMesaj : _panel.Error, () => _panel.Scanning,
                () => { if (RobotBagli) StartCoroutine(_panel.Scan(link.Host)); }, AgaBaglan, () => Gec(BaglanGoster));
        }

        void WifiGuncelle(float dt)
        {
            if (_ekran != Ekran.Wifi || (_panelAra -= dt) > 0f) return;
            _panelAra = 2f;
            if (RobotBagli && !_panel.Scanning) StartCoroutine(_panel.Refresh(link.Host));
        }

        void AgaBaglan(string ssid, string sifre)
        {
            if (!RobotBagli) { _wifiMesaj = "Robot bağlı değil."; return; }
            _wifiMesaj = $"Robot '{ssid}' ağına geçiyor";
            _paylasimda = false;
            StartCoroutine(_panel.Post(link.Host, "/api/baglan", RobotPanelClient.Json("ssid", ssid, "sifre", sifre), (ok, hata) =>
            {
                if (ok) _birakAra = 1.5f;      // telefon robotun ağındaysa kendi Wi-Fi'ına döner
                _wifiMesaj = ok ? $"Robot '{ssid}' ağına geçiyor. Bu cihazı da '{ssid}' ağına bağla, oyun robotu kendisi bulur." : hata;
            }));
        }
    }
}
