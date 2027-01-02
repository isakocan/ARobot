#!/usr/bin/env python3
"""
Robot paneli (Jetson, root olarak çalışır): Wi-Fi kurulumu ve güvenli kapatma.
Arayüzü uygulamadadır (menü › ROBOT); burada yalnızca JSON API (/api/*) var.

Akış:
  - Açılışta NetworkManager kayıtlı ağları kendisi dener.
  - Bağlanamazsa görünen kayıtlı ağı YENIDEN_DENE saniyede bir kendisi baştan dener (bant tercihine dokunmaz).
  - BEKLEME saniye boyunca hiçbir ağa bağlanamazsa robot kendi ağını açar (kurulum modu).
    Kullanıcı boş bekletilmez (karar, kullanıcı, 14 Ara 2026): kayıtlı ağ görünse bile süre uzamaz.
  - Telefon o ağa girince DNS her adı 10.42.0.1'e çevirir; uygulama robotu bulup ağ listesini API'den alır.
    Cihazların "internet var mı" yoklamasına "var" denir ki tarayıcı kendiliğinden açılmasın.
  - Uygulamadan ağ seçilir, şifre yazılır; robot o ağa geçer ve onu en öncelikli ağ yapar.
  - Bağlanamazsa kurulum ağını hata mesajıyla yeniden açar.
  - Çalışan bir ağdan başka ağa geçilince, yeni ağda ONAY_SURESI boyunca kimse panele
    ulaşmazsa robot önceki ağa döner; seçilen ağ ancak ulaşılınca öncelikli olur.
  - Kurulum ağında BOS_AP_SURE boyunca kimse yoksa kayıtlı ağları yeniden dener.
  - Bağlıyken uygulamadaki "Başka ağa geç" düğmesi robotu kurulum moduna alır.
  - Giriş sayfası isteyen ağlarda (okul Wi-Fi'ı) kayıtlı bilgilerle kendisi giriş yapar,
    oturum düşerse yeniden girer (ag_girisi.py).
  - Bağlıyken daha güçlü bir 2,4 GHz erişim noktası varsa (sinyal zayıfsa ya da yanlışlıkla 5 GHz'e düştüyse)
    robot dururken kendisi geçer; geçemezse önceki noktaya güvenle döner.
  - Wi-Fi bağlı görünüp veri akmıyorsa ~6 sn içinde son çalışan noktaya kendisi döner (AkisBekcisi).
  - Güç: uygulamadan kapat / yeniden başlat (gücü kesmeden önce SD kart güvenle kapanır).

Bant (karar, kullanıcı, 14 Ara 2026): robot hiçbir ağda 5 GHz kullanmaz, uzaklaşınca çekmiyor. Bütün profiller 2,4 GHz'e
kilitlenir, 5 GHz yayınları listede gösterilmez ve dolaşmada asla seçilmez.

Python 3.6 uyumlu (Ubuntu 18.04), yalnızca standart kütüphane + nmcli + iw.
"""

import json
import os
import re
import subprocess
import threading
import time
import urllib.request
from http.server import BaseHTTPRequestHandler, HTTPServer
from socketserver import ThreadingMixIn

import ag_girisi

ARAYUZ = "wlan0"
AP_PROFIL = "Kurulum-Agi"
AYAR_DOSYASI = "/etc/robot/kurulum_agi.json"
PORTAL_IP = "10.42.0.1"
PORT = 80
KOPRU_DURUM_URL = "http://127.0.0.1:8080/api/durum"

BEKLEME = 15          # sn: bağlı ağ yoksa bu kadar sonra kurulum ağı açılır, kullanıcı beklemeden ağ seçebilsin
YENIDEN_DENE = 5      # sn: okulun erişim noktaları açılışta "dolu" diye reddediyor (durum 17), baştan denenince alıyor
BOS_AP_SURE = 45      # sn: kurulum ağında kimse yoksa kayıtlı ağları yeniden dene
BAGLANMA_SURESI = 40  # sn: seçilen ağa bağlanma için üst sınır
ONAY_SURESI = 300     # sn: yeni ağda bu sürede kimse panele ulaşmazsa önceki ağa dönülür
INTERNET_ARALIGI = 10   # sn: internet varken kontrol aralığı
INTERNET_KESIK_ARALIGI = 3  # sn: yokken / giriş beklerken (geri geldiği an görünsün)
INTERNET_GECMIS = 40    # panelde gösterilecek son durum değişimi sayısı
CANLI_TUT_ARALIGI = 240 # sn: giriş yapılmış oturumu canlı tutma

# Daha güçlü 2,4 GHz erişim noktasına kendiliğinden geçiş (dolaşma / BSSID roam)
DOLASMA_ADIM_ARALIGI = 2        # sn: dolaşma döngüsü nabız aralığı (sürüş takibi de buradan yapılır)
DOLASMA_ILK_BEKLEME = 12        # sn: bağlandıktan bu kadar sonra ilk kez kontrol et (açılışta yakın AP doluysa)
DOLASMA_ZAYIF_SINYAL = -68      # dBm: bunun altındayken daha güçlü 2,4 GHz nokta ara
DOLASMA_EN_AZ_FARK = 12         # dBm: normal geçiş için en az sinyal kazancı
DOLASMA_GUCLU_ADAY = -60        # dBm: aday bu kadar güçlüyse daha küçük fark da yeter
DOLASMA_GUCLU_FARK = 10         # dBm: güçlü aday için en az sinyal kazancı
DOLASMA_ONAY_SAYISI = 2         # art arda bu kadar taramada aynı aday kazanmalı
DOLASMA_TARAMA_ARALIGI = 15     # sn: aday bulunamadığında iki tarama arası en az süre
DOLASMA_ONAY_ARALIGI = 5        # sn: aday görüldüğünde ikinci doğrulama taraması aralığı
DOLASMA_DURGUN_BEKLE = 5        # sn: motorlar en az bu kadar süredir sıfır olmalı
DOLASMA_GECIS_BEKLEME = 120     # sn: başarılı geçiş sonrası bekleme (iki nokta arası gidip gelmeyi önler)
DOLASMA_BASARISIZ_BEKLEME = 90  # sn: reddeden / "dolu" nokta ilk kez bu kadar atlanır
DOLASMA_BASARISIZ_UST = 300     # sn: art arda başarısızlıkta üst sınır
DOLASMA_BAGLANMA_SURESI = 12    # sn: yeni noktaya geçiş denemesi üst sınırı
DOLASMA_GERIDON_SURESI = 10     # sn: başarısız geçişte önceki noktaya dönüş üst sınırı
# Bağlı görünüp veri akmayan nokta (26 Ara 2026: Wi-Fi kendiliğinden başka noktaya geçti, nokta kabul etti ama veri akmadı,
# robot kapatılıp açılana kadar 6 dk ağda görünmedi)
AKIS_ARALIGI = 1.5              # sn: ağ geçidi bu aralıkla yoklanır
AKIS_KAYIP_SAYISI = 3           # art arda bu kadar cevapsız yoklamada (~6 sn) bağlantı ölü sayılır
AKIS_BEKLEME = 15               # sn: kurtarma denemeleri arası, her başarısızda iki katına çıkar
AKIS_BEKLEME_UST = 120
KANAL_24_MHZ = (
    "2412", "2417", "2422", "2427", "2432", "2437", "2442",
    "2447", "2452", "2457", "2462", "2467", "2472",
)
KANAL_24_TEMEL_MHZ = (
    "2412", "2417", "2422", "2427", "2432", "2437", "2442",
    "2447", "2452", "2457", "2462",
)
_BSSID_RE = re.compile(r"^[0-9A-F]{2}(:[0-9A-F]{2}){5}$")
_IW_HEX_RE = re.compile(r"\\x([0-9a-fA-F]{2})")


def log(*parca):
    print(time.strftime("%H:%M:%S"), *parca, flush=True)


def nmcli(*arg, sure=60):
    """nmcli çalıştırır, (dönüş kodu, çıktı) verir."""
    try:
        p = subprocess.run(["nmcli"] + list(arg), stdout=subprocess.PIPE, stderr=subprocess.STDOUT,
                           universal_newlines=True, timeout=sure)
        return p.returncode, p.stdout.strip()
    except subprocess.TimeoutExpired:
        return 124, "zaman aşımı"


def terse_bol(satir):
    """nmcli -t çıktısını ':' ile böler; '\\:' kaçışlarını korur."""
    alanlar, parca, kacis = [], "", False
    for ch in satir:
        if kacis:
            parca += ch
            kacis = False
        elif ch == "\\":
            kacis = True
        elif ch == ":":
            alanlar.append(parca)
            parca = ""
        else:
            parca += ch
    alanlar.append(parca)
    return alanlar


# ---------------------------------------------------------------- ağ bilgisi

def kayitli_wifi_profilleri():
    """{ssid: (profil adı, öncelik)} — kurulum ağı hariç."""
    _, cikti = nmcli("-t", "-f", "NAME,TYPE", "con", "show")
    profiller = {}
    for satir in cikti.splitlines():
        ad, tur = terse_bol(satir)[:2]
        if tur != "802-11-wireless" or ad == AP_PROFIL:
            continue
        _, bilgi = nmcli("-g", "802-11-wireless.ssid,connection.autoconnect-priority", "con", "show", ad)
        satirlar = bilgi.splitlines()
        if len(satirlar) >= 2:
            try:
                oncelik = int(satirlar[1])
            except ValueError:
                oncelik = 0
            profiller[satirlar[0]] = (ad, oncelik)
    return profiller


def aktif_baglanti():
    """wlan0 üzerindeki etkin profil adı, yoksa None."""
    _, cikti = nmcli("-t", "-f", "DEVICE,STATE,CONNECTION", "dev")
    for satir in cikti.splitlines():
        alan = terse_bol(satir)
        if alan[0] == ARAYUZ and alan[1] == "connected":
            return alan[2]
    return None


def ip_adresi():
    _, cikti = nmcli("-g", "IP4.ADDRESS", "dev", "show", ARAYUZ)
    ilk = cikti.split("|")[0].strip() if cikti else ""
    return ilk.split("/")[0] if ilk else ""


_onbellek = {}


def onbellekli(sure, fonk, *arg):
    """Uygulama 2 sn'de bir durum ister; her seferinde nmcli çağırmak NetworkManager'ı meşgul eder."""
    anahtar = (fonk.__name__,) + arg
    simdi = time.time()
    kayit = _onbellek.get(anahtar)
    if kayit and simdi - kayit[0] < sure:
        return kayit[1]
    deger = fonk(*arg)
    _onbellek[anahtar] = (simdi, deger)
    return deger


def frekans_24ghz_mi(freq):
    """Frekans (MHz) 2,4 GHz bandında mı (yalnız 2400-2500 MHz)."""
    return freq is not None and 2400 <= freq <= 2500


def _bssid_duzenle(metin):
    """BSSID metnini büyük harfli XX:XX:XX:XX:XX:XX biçimine çevirir; geçersizse None."""
    if not metin:
        return None
    temiz = metin.strip().upper()
    return temiz if _BSSID_RE.match(temiz) else None


def _iw_ssid_coz(metin):
    """iw çıktısındaki \\xNN kaçışlarını UTF-8 metne çevirir (Türkçe ağ adları için)."""
    if not metin:
        return ""
    if "\\x" not in metin:
        return metin
    baytlar = bytearray()
    i = 0
    n = len(metin)
    while i < n:
        eslesme = _IW_HEX_RE.match(metin, i)
        if eslesme:
            baytlar.append(int(eslesme.group(1), 16))
            i = eslesme.end()
        else:
            baytlar.extend(metin[i].encode("utf-8"))
            i += 1
    return baytlar.decode("utf-8", "replace")


def _proc_wifi_sinyali():
    """/proc/net/wireless üzerinden wlan0 sinyal gücü (dBm), okunamazsa None."""
    try:
        with open("/proc/net/wireless") as f:
            for satir in f:
                if satir.strip().startswith(ARAYUZ + ":"):
                    return int(float(satir.split()[3].rstrip(".")))
    except (OSError, ValueError, IndexError):
        pass
    return None


def iw_link_coz(cikti):
    """`iw dev wlan0 link` çıktısından bağlı AP bilgilerini çıkarır."""
    if not cikti:
        return None
    bssid = ssid = freq = sinyal = None
    for satir in cikti.splitlines():
        temiz = satir.strip()
        if temiz.startswith("Connected to "):
            parca = temiz.split()
            if len(parca) >= 3:
                bssid = _bssid_duzenle(parca[2])
        elif temiz.startswith("SSID:") and ssid is None:
            ham = satir.split("SSID:", 1)[1].rstrip("\r\n")
            if ham.startswith(" "):
                ham = ham[1:]
            ssid = _iw_ssid_coz(ham)
        elif temiz.startswith("freq:") and freq is None:
            try:
                freq = int(float(temiz.split()[1]))
            except (ValueError, IndexError):
                pass
        elif temiz.startswith("signal:") and sinyal is None:
            try:
                sinyal = int(round(float(temiz.split()[1])))
            except (ValueError, IndexError):
                pass
    if not bssid:
        return None
    return {"bssid": bssid, "ssid": ssid or "", "freq": freq, "signal": sinyal}


def link_bilgisi():
    """Bağlı olunan erişim noktasının BSSID, SSID, frekans (MHz) ve sinyal (dBm) bilgisini verir."""
    try:
        p = subprocess.run(["iw", "dev", ARAYUZ, "link"], stdout=subprocess.PIPE,
                           stderr=subprocess.DEVNULL, timeout=3)
        cikti = p.stdout.decode("utf-8", "replace")
    except (OSError, subprocess.SubprocessError):
        return None
    bilgi = iw_link_coz(cikti)
    if bilgi is not None and bilgi["signal"] is None:
        bilgi["signal"] = _proc_wifi_sinyali()
    return bilgi


def frekans():
    """Bağlı olunan erişim noktasının frekansı (MHz), bağlı değilse None."""
    bilgi = link_bilgisi()
    return bilgi["freq"] if bilgi else None


def iw_tarama_coz(cikti, azami_yas_ms=15000):
    """`iw dev wlan0 scan` çıktısından yalnızca 2,4 GHz erişim noktalarını çıkarır."""
    if not cikti:
        return []
    bulunan = {}
    mevcut = None

    def _kaydet(o):
        if not o:
            return
        if o["bayat"] or not o["bssid"] or not o["ssid"] or not o["ssid"].strip("\x00") or o["signal"] is None:
            return
        if not frekans_24ghz_mi(o["freq"]):
            return
        onceki = bulunan.get(o["bssid"])
        if onceki is None or o["signal"] > onceki["signal"]:
            bulunan[o["bssid"]] = {
                "bssid": o["bssid"],
                "ssid": o["ssid"],
                "freq": o["freq"],
                "signal": o["signal"],
            }

    for satir in cikti.splitlines():
        if satir.startswith("BSS "):
            _kaydet(mevcut)
            bas = satir[4:].split("(", 1)[0].split()[0]
            mevcut = {"bssid": _bssid_duzenle(bas), "ssid": None, "freq": None, "signal": None, "bayat": False}
            continue
        if mevcut is None:
            continue
        # Alt IE satırlarını (iki sekme) atla; üst düzey BSS alanlarını oku
        if satir.startswith("\t\t"):
            continue
        temiz = satir.strip()
        if temiz.startswith("freq:") and mevcut["freq"] is None:
            try:
                mevcut["freq"] = int(float(temiz.split()[1]))
            except (ValueError, IndexError):
                pass
        elif temiz.startswith("signal:") and mevcut["signal"] is None:
            try:
                mevcut["signal"] = int(round(float(temiz.split()[1])))
            except (ValueError, IndexError):
                pass
        elif temiz.startswith("SSID:") and mevcut["ssid"] is None:
            ham = satir.split("SSID:", 1)[1].rstrip("\r\n")
            if ham.startswith(" "):
                ham = ham[1:]
            mevcut["ssid"] = _iw_ssid_coz(ham)
        elif temiz.startswith("last seen:") and "ms ago" in temiz:
            try:
                yas = int(float(temiz.split()[2]))
                if yas > azami_yas_ms:
                    mevcut["bayat"] = True
            except (ValueError, IndexError):
                pass
    _kaydet(mevcut)
    return sorted(bulunan.values(), key=lambda a: -a["signal"])


def nmcli_tarama_coz(cikti):
    """`nmcli -t -f BSSID,SSID,FREQ,SIGNAL dev wifi list` çıktısından yalnızca 2,4 GHz AP'leri çıkarır (yedek)."""
    if not cikti:
        return []
    bulunan = {}
    for satir in cikti.splitlines():
        alan = terse_bol(satir)
        if len(alan) < 4:
            continue
        bssid = _bssid_duzenle(alan[0])
        ssid = alan[1]
        if not bssid or not ssid:
            continue
        try:
            freq = int(float(alan[2].strip().split()[0]))
            yuzde = int(alan[3].strip())
        except (ValueError, IndexError):
            continue
        if not frekans_24ghz_mi(freq):
            continue
        sinyal = int(round(max(0, min(100, yuzde)) / 2.0 - 100.0))
        onceki = bulunan.get(bssid)
        if onceki is None or sinyal > onceki["signal"]:
            bulunan[bssid] = {"bssid": bssid, "ssid": ssid, "freq": freq, "signal": sinyal}
    return sorted(bulunan.values(), key=lambda a: -a["signal"])


def ap_tara_24ghz():
    """Yalnızca 2,4 GHz kanallarını hızlıca tarar (5 GHz'i hiç taramaz/döndürmez)."""
    def _iw_calistir(arglar, sure=10):
        try:
            p = subprocess.run(["iw", "dev", ARAYUZ] + list(arglar), stdout=subprocess.PIPE,
                               stderr=subprocess.PIPE, timeout=sure)
            return p.returncode, p.stdout.decode("utf-8", "replace"), p.stderr.decode("utf-8", "replace")
        except (OSError, subprocess.SubprocessError):
            return -1, "", ""

    kod, cikti, hata = _iw_calistir(["scan", "freq"] + list(KANAL_24_MHZ), sure=10)
    if kod == 0:
        return iw_tarama_coz(cikti)
    if "busy" in hata.lower() or kod in (240, 16):
        time.sleep(0.5)
        kod2, cikti2, _ = _iw_calistir(["scan", "dump"], sure=5)
        if kod2 == 0:
            return iw_tarama_coz(cikti2)
    else:
        # Bazı ülke kodlarında 12-13. kanallar kapalı olabilir; 1-11. kanalları dene
        kod2, cikti2, _ = _iw_calistir(["scan", "freq"] + list(KANAL_24_TEMEL_MHZ), sure=10)
        if kod2 == 0:
            return iw_tarama_coz(cikti2)
    # Son yedek: nmcli önbelleği (yine yalnızca 2,4 GHz süzülür)
    kod3, cikti3 = nmcli("-t", "-f", "BSSID,SSID,FREQ,SIGNAL", "dev", "wifi", "list", "ifname", ARAYUZ, sure=10)
    return nmcli_tarama_coz(cikti3) if kod3 == 0 else []


def surus_durumu():
    """Sürüş köprüsünden (127.0.0.1:8080/api/durum) motor/kamera durumunu okur. Köprü yoksa None."""
    try:
        with urllib.request.urlopen(KOPRU_DURUM_URL, timeout=0.5) as r:
            veri = json.loads(r.read().decode("utf-8", "replace"))
        return veri if isinstance(veri, dict) else None
    except Exception:
        return None


def motor_hareketli_mi(durum):
    """Sürüş köprüsü durumuna göre motorlar şu an hareket ediyor mu?"""
    if not durum:
        return False
    motor = durum.get("motor")
    if not isinstance(motor, dict):
        return False
    try:
        return int(motor.get("sol") or 0) != 0 or int(motor.get("sag") or 0) != 0
    except (TypeError, ValueError):
        return False


def aday_uygun_mu(mevcut_dbm, mevcut_freq, aday_dbm, aday_freq):
    """Aday erişim noktası 2,4 GHz geçiş koşullarını sağlıyor mu?"""
    if not frekans_24ghz_mi(aday_freq) or aday_dbm is None:
        return False
    # Yanlışlıkla 5 GHz'e bağlıysa ulaşılabilir herhangi bir 2,4 GHz noktasına geç
    if mevcut_freq is not None and not frekans_24ghz_mi(mevcut_freq):
        return aday_dbm >= -85
    if mevcut_dbm is None or mevcut_dbm >= DOLASMA_ZAYIF_SINYAL:
        return False
    fark = aday_dbm - mevcut_dbm
    if fark >= DOLASMA_EN_AZ_FARK:
        return True
    return aday_dbm >= DOLASMA_GUCLU_ADAY and fark >= DOLASMA_GUCLU_FARK


def bant_tercihi(ad):
    """Profilin bant ayarı: '' (otomatik), 'bg' (2,4 GHz) ya da 'a' (5 GHz)."""
    _, cikti = nmcli("-g", "802-11-wireless.band", "con", "show", ad)
    return cikti.strip()


def ag_tara():
    nmcli("dev", "wifi", "rescan", "ifname", ARAYUZ, sure=15)
    time.sleep(3)
    _, cikti = nmcli("-t", "-f", "SSID,SIGNAL,SECURITY,FREQ", "dev", "wifi", "list", "ifname", ARAYUZ)
    aglar = {}
    for satir in cikti.splitlines():
        alan = terse_bol(satir)
        if len(alan) < 4 or not alan[0] or not alan[3].strip().startswith("24"):
            continue
        ssid, sinyal, guvenlik = alan[0], int(alan[1] or 0), alan[2]
        if ssid not in aglar or aglar[ssid]["sinyal"] < sinyal:
            aglar[ssid] = {"ssid": ssid, "sinyal": sinyal, "guvenlik": guvenlik,
                           "kurumsal": "802.1X" in guvenlik}
    return sorted(aglar.values(), key=lambda a: -a["sinyal"])


def ap_istemci_sayisi():
    try:
        p = subprocess.run(["iw", "dev", ARAYUZ, "station", "dump"], stdout=subprocess.PIPE,
                           universal_newlines=True, timeout=5)
        return p.stdout.count("Station ")
    except Exception:
        return 0


# ---------------------------------------------------------------- kurulum ağı

def ayarlar():
    with open(AYAR_DOSYASI) as f:
        return json.load(f)


def ap_profilini_hazirla():
    a = ayarlar()
    nmcli("con", "delete", AP_PROFIL)
    kod, cikti = nmcli(
        "con", "add", "type", "wifi", "ifname", ARAYUZ, "con-name", AP_PROFIL, "autoconnect", "no",
        "ssid", a["ssid"], "mode", "ap",
        "802-11-wireless.band", "bg", "802-11-wireless.channel", "6",
        "ipv4.method", "shared", "ipv6.method", "ignore",
        "wifi-sec.key-mgmt", "wpa-psk", "wifi-sec.psk", a["sifre"],
        "wifi-sec.proto", "rsn", "wifi-sec.pairwise", "ccmp", "wifi-sec.group", "ccmp")
    if kod != 0:
        log("kurulum profili oluşturulamadı:", cikti)



def kapanis_sesi():
    """Kapanmadan önce robot "kapanış" sesini çalsın (sürüş köprüsü Arduino'ya iletir; köprü yoksa sessiz geçer)."""
    try:
        istek = urllib.request.Request("http://127.0.0.1:8080/api/efekt", data=b'{"no": 4}',
                                       headers={"Content-Type": "application/json"}, method="POST")
        urllib.request.urlopen(istek, timeout=1).close()
    except Exception:
        pass

class Durum:
    def __init__(self):
        self.kilit = threading.Lock()
        self.mod = "istemci"       # istemci | kurulum | baglaniyor
        # Süre sayaçları time.monotonic: açılışta internet gelince saat saatlerce ileri atlıyor, sayaçlar bundan etkilenmesin
        self.son_bagli = time.monotonic()
        self.son_yeniden = -1e9  # son deneme anı (bu kopuklukta hiç denenmediyse çok eski)
        self.ap_bos_baslangic = None
        self.aglar = []
        self.son_hata = ""
        self.son_deneme = ""
        self.onceki_ag = None      # kurulum moduna geçmeden önceki ağ (geri dönüş için)
        self.onay = None           # yeni ağa geçiş onay bekliyorsa: ad, ssid, yeni, onceki, bitis
        self.internet = None       # var | portal | yok
        self.internet_beri = None  # şu anki internet durumu ne zamandan beri
        self.internet_gecikme = None  # ms, son başarılı kontrol
        self.internet_gecmis = ()  # {t, durum, ag, not}; tümüyle değiştirilir, okuyan kilit istemez
        self.portal = None         # giriş sayfası adresi
        self.giris_hata = ""
        self.canli_tut = None      # FortiGate oturum adresi
        self.giris_istendi = threading.Event()


D = Durum()


def internet_kaydet(durum, ag=None, not_=""):
    """İnternet durumunu yazar; değiştiyse zamanıyla geçmişe ekler."""
    if durum != D.internet:
        yeni = {"t": time.time(), "durum": durum, "ag": ag, "not": not_}
        D.internet_gecmis = (D.internet_gecmis + (yeni,))[-INTERNET_GECMIS:]
        D.internet_beri = time.time()
        log("internet:", durum or "ağ yok", ag or "", not_)
    D.internet = durum


def giris_dene(ssid):
    b = ag_girisi.bilgi(ssid)
    if not b or not D.portal:
        return
    if ag_girisi.portal_turu(D.portal) != "fortigate":
        D.giris_hata = "Bu ağın giriş sayfası tanınmıyor. Jetson ekranından giriş yapılabilir."
        return
    log("ağ girişi deneniyor:", ssid, b["kullanici"])
    tamam, sonuc = ag_girisi.fortigate_giris(D.portal, b["kullanici"], b["sifre"])
    if tamam:
        log("ağ girişi başarılı")
        internet_kaydet("var", ssid, "robot giriş yaptı")
        D.portal, D.giris_hata, D.canli_tut = None, "", sonuc
    else:
        log("ağ girişi başarısız:", sonuc)
        D.giris_hata = sonuc


def internet_dongusu():
    """İnterneti kontrol eder; giriş sayfasına takılınca kayıtlı bilgilerle girer."""
    son_canli = 0
    son_ssid = None
    while True:
        if not son_ssid:
            aralik = 5
        elif D.internet == "var":
            aralik = INTERNET_ARALIGI
        else:
            aralik = INTERNET_KESIK_ARALIGI
        elle = D.giris_istendi.wait(aralik)
        D.giris_istendi.clear()
        ssid = aktif_baglanti()
        if D.mod != "istemci" or not ssid or ssid == AP_PROFIL:
            internet_kaydet(None)
            D.portal = D.canli_tut = son_ssid = None
            continue
        if ssid != son_ssid:
            D.giris_hata, D.canli_tut, son_ssid = "", None, ssid
        bas = time.time()
        durum, adres = ag_girisi.internet_kontrol()
        D.internet_gecikme = int((time.time() - bas) * 1000) if durum == "var" else None
        internet_kaydet(durum, ssid)
        # Yeni ağda internete çıkabiliyorsak ağ çalışıyordur: biri panele girmese de geçişi onayla
        # (telefon kurulum ağında kalınca robot 5 dk sonra eski ağına dönüyordu)
        if durum == "var" and D.onay and D.onay["ad"] == ssid:
            gecisi_onayla()
        D.portal = adres if durum == "portal" else None
        if durum == "portal":
            D.canli_tut = None
            # Hatalı bilgiyle okul sunucusunu yormamak için: bir deneme başarısız olduysa
            # yeniden yalnızca uygulamadan istenince dene
            if elle or not D.giris_hata:
                giris_dene(ssid)
        elif durum == "var" and D.canli_tut and time.time() - son_canli > CANLI_TUT_ARALIGI:
            ag_girisi.oturumu_canli_tut(D.canli_tut)
            son_canli = time.time()


def oncelik_ver(ad):
    """En son onaylanan ağ en öncelikli olsun."""
    profiller = kayitli_wifi_profilleri()
    en_yuksek = max([o for p, o in profiller.values() if p != ad] + [0])
    # permissions boş: profil kimsenin oturumuna bağlı olmasın (masaüstü kapalıyken de bağlansın)
    nmcli("con", "modify", ad, "connection.autoconnect", "yes",
          "connection.autoconnect-priority", str(en_yuksek + 1), "connection.permissions", "")


def gecisi_onayla():
    o, D.onay = D.onay, None
    if o:
        oncelik_ver(o["ad"])
        log("geçiş onaylandı:", o["ssid"])


def gecisi_geri_al():
    """Yeni ağda ONAY_SURESI boyunca kimse robota ulaşmadıysa önceki ağa döner."""
    o, D.onay = D.onay, None
    with D.kilit:
        log("yeni ağda kimse ulaşamadı, geri dönülüyor:", o["ssid"], "→", o["onceki"])
        if o["yeni"]:
            nmcli("con", "delete", o["ad"])
        kod, cikti = nmcli("--wait", str(BAGLANMA_SURESI), "con", "up", o["onceki"], sure=BAGLANMA_SURESI + 10)
        D.son_bagli = time.monotonic()
        if kod == 0:
            D.son_hata = "“{}” ağında {} dakika boyunca robota kimse ulaşamadı; “{}” ağına geri dönüldü.".format(
                o["ssid"], ONAY_SURESI // 60, o["onceki"])
        else:
            log("önceki ağa da dönülemedi:", cikti)
            D.son_hata = "“{}” ağında robota kimse ulaşamadı ve önceki ağ bulunamadı.".format(o["ssid"])
            kurulum_modunu_ac("geri dönüş başarısız")


def gorunen_kayitli_aglar():
    """Şu an havada görünen kayıtlı ağların profil adları, en öncelikli başta."""
    _, cikti = nmcli("-t", "-f", "SSID,FREQ", "dev", "wifi", "list", "ifname", ARAYUZ, sure=15)
    gorunen = {a[0] for a in map(terse_bol, cikti.splitlines()) if len(a) > 1 and a[1].strip().startswith("24")}
    return [ad for ssid, (ad, _) in sorted(kayitli_wifi_profilleri().items(), key=lambda k: -k[1][1]) if ssid in gorunen]


def kayitli_agi_yeniden_dene():
    """Görünen kayıtlı ağa baştan bağlanmayı dener. NetworkManager'ın süren denemesi reddeden noktaları kara listeye
    alıp giderek seyrek dener, yeni deneme listeyi sıfırlar. Bant değiştirilmez: robot uzaklaşınca 5 GHz çekmiyor (kullanıcı)."""
    with D.kilit:
        for ad in gorunen_kayitli_aglar()[:1]:   # süre kısa: yalnız en öncelikli ağ
            if aktif_baglanti():
                return
            log("bağlanamadı, baştan deneniyor:", ad)
            kod, cikti = nmcli("--wait", "6", "con", "up", ad, sure=10)
            if kod == 0:
                log("bağlandı:", ad, frekans() or "", "MHz", ip_adresi())
                D.son_bagli = time.monotonic()
                return
            log("olmadı:", ad, cikti[-120:])


def kurulum_modunu_ac(neden):
    log("kurulum ağı açılıyor:", neden)
    D.aglar = ag_tara()   # AP açılınca tarama yapılamıyor, listeyi önceden al
    kod, cikti = nmcli("con", "up", AP_PROFIL, sure=30)
    if kod != 0:
        log("kurulum ağı açılamadı:", cikti)
        return
    D.mod = "kurulum"
    D.ap_bos_baslangic = time.monotonic()


def kurulum_modunu_kapat():
    nmcli("con", "down", AP_PROFIL, sure=20)
    D.mod = "istemci"
    D.son_bagli = time.monotonic()   # kayıtlı ağlara bağlanmak için yeniden BEKLEME süresi tanı


def ag_kaydet(ssid, sifre):
    """Ağı kurulum modunu kapatmadan NetworkManager profili olarak kaydeder (birden fazla ağ kaydetmek için)."""
    profiller = kayitli_wifi_profilleri()
    if ssid in profiller:
        ad = profiller[ssid][0]
        if sifre:
            kod, cikti = nmcli("con", "modify", ad, "wifi-sec.key-mgmt", "wpa-psk", "wifi-sec.psk", sifre,
                               "connection.autoconnect", "yes", "connection.autoconnect-retries", "0",
                               "802-11-wireless.band", "bg", "802-11-wireless.bssid", "",
                               "connection.permissions", "")
        else:
            kod, cikti = nmcli("con", "modify", ad, "connection.autoconnect", "yes",
                               "connection.autoconnect-retries", "0", "802-11-wireless.band", "bg",
                               "802-11-wireless.bssid", "", "connection.permissions", "")
    else:
        arg = ["con", "add", "type", "wifi", "ifname", ARAYUZ, "con-name", ssid, "ssid", ssid,
               "connection.autoconnect", "yes", "connection.autoconnect-retries", "0",
               "802-11-wireless.band", "bg", "connection.permissions", ""]
        if sifre:
            arg += ["wifi-sec.key-mgmt", "wpa-psk", "wifi-sec.psk", sifre]
        kod, cikti = nmcli(*arg)
    if kod != 0:
        log("ağ kaydedilemedi:", ssid, cikti)
        return False, "Ağ kaydedilemedi: " + cikti
    log("ağ kaydedildi (geçiş beklemede):", ssid)
    return True, ""


def baglan(ssid, sifre):
    """Kurulum ağını kapatıp seçilen ağa geçer. Ayrı iş parçacığında çalışır."""
    with D.kilit:
        onceki = aktif_baglanti()
        if onceki in (None, AP_PROFIL):
            onceki = D.onceki_ag
        D.onay = None
        D.mod = "baglaniyor"
        D.son_deneme = ssid
        time.sleep(1.5)           # uygulamaya verilen yanıt telefona ulaşsın
        nmcli("con", "down", AP_PROFIL, sure=20)
        time.sleep(2)

        profiller = kayitli_wifi_profilleri()
        yeni_profil = ssid not in profiller
        if not yeni_profil:
            ad = profiller[ssid][0]
            if sifre:
                nmcli("con", "modify", ad, "wifi-sec.key-mgmt", "wpa-psk", "wifi-sec.psk", sifre,
                      "802-11-wireless.band", "bg", "802-11-wireless.bssid", "")
            else:
                nmcli("con", "modify", ad, "802-11-wireless.band", "bg", "802-11-wireless.bssid", "")
            kod, cikti = nmcli("--wait", str(BAGLANMA_SURESI), "con", "up", ad, sure=BAGLANMA_SURESI + 10)
        else:
            # Profil önce kaydedilir ki ilk bağlanma da 2,4 GHz'de olsun ("dev wifi connect" bandı kendisi seçer)
            nmcli("dev", "wifi", "rescan", "ifname", ARAYUZ, sure=15)
            time.sleep(4)
            tamam, cikti = ag_kaydet(ssid, sifre)
            kod = 1
            if tamam:
                kod, cikti = nmcli("--wait", str(BAGLANMA_SURESI), "con", "up", ssid, sure=BAGLANMA_SURESI + 10)

        if kod == 0 and aktif_baglanti():
            ad = kayitli_wifi_profilleri().get(ssid, (ssid, 0))[0]
            log("bağlandı:", ssid, ip_adresi())
            D.son_hata = ""
            D.mod = "istemci"
            D.son_bagli = time.monotonic()
            nmcli("con", "modify", ad, "connection.autoconnect-retries", "0")
            if onceki and onceki != ad:
                # Önceliği ancak biri robota bu ağdan ulaşınca ver; ulaşılamazsa önceki ağa dön.
                # (Ör. giriş sayfası isteyen okul ağı: bağlanılır ama kimse robotu göremez.)
                D.onay = {"ad": ad, "ssid": ssid, "yeni": yeni_profil, "onceki": onceki,
                          "bitis": time.monotonic() + ONAY_SURESI}
            else:
                oncelik_ver(ad)
            return

        log("bağlanamadı:", ssid, cikti)
        if yeni_profil:
            # Yanlış şifreyle oluşmuş profili bırakma
            ad = kayitli_wifi_profilleri().get(ssid, (None,))[0]
            if ad:
                nmcli("con", "delete", ad)
        D.son_hata = "“{}” ağına bağlanılamadı. Şifreyi kontrol edip tekrar dene.".format(ssid)
        kurulum_modunu_ac("bağlantı başarısız")


def ana_dongu():
    while True:
        time.sleep(2)
        if D.kilit.locked():
            continue
        if D.mod == "istemci":
            if D.onay and time.monotonic() > D.onay["bitis"]:
                gecisi_geri_al()
                continue
            etkin = aktif_baglanti()
            if etkin and etkin != AP_PROFIL:
                D.son_bagli = time.monotonic()
                D.son_yeniden = -1e9
                continue
            gecen = time.monotonic() - D.son_bagli
            if gecen > BEKLEME:
                D.onceki_ag = None
                kurulum_modunu_ac("{:.0f} sn boyunca bağlı ağ yok".format(gecen))
            elif gecen > YENIDEN_DENE and time.monotonic() - D.son_yeniden > YENIDEN_DENE:
                kayitli_agi_yeniden_dene()
                D.son_yeniden = time.monotonic()
        elif D.mod == "kurulum":
            if aktif_baglanti() != AP_PROFIL:
                kurulum_modunu_ac("kurulum ağı kapanmış")
                continue
            if ap_istemci_sayisi() > 0:
                D.ap_bos_baslangic = time.monotonic()
            elif time.monotonic() - D.ap_bos_baslangic > BOS_AP_SURE and kayitli_wifi_profilleri():
                log("kurulum ağında kimse yok, kayıtlı ağlar yeniden deneniyor")
                kurulum_modunu_kapat()


# ---------------------------------------------------------------- güçlü 2,4 GHz AP dolaşma

class DolasmaYoneticisi:
    """Zayıf 2,4 GHz noktada (veya 5 GHz'de) takılı kalınca daha güçlü 2,4 GHz BSSID'ye güvenle geçer."""

    def __init__(self):
        self.bagli_profil = None
        self.bagli_beri = None
        self.son_hareket = -1e9
        self.son_tarama = -1e9
        self.son_gecis = -1e9
        self.aday_bssid = None
        self.aday_sayac = 0
        self.basarisiz = {}   # {bssid: (bitis_monotonic, hata_sayisi)}
        self.son_olay = ""
        self.gecis_sayisi = 0

    def _adayi_sifirla(self):
        self.aday_bssid = None
        self.aday_sayac = 0

    def _baglanti_sifirla(self):
        self.bagli_profil = None
        self.bagli_beri = None
        self._adayi_sifirla()

    def _basarisiz_isaretle(self, bssid, simdi):
        bitis, onceki_sayac = self.basarisiz.get(bssid, (0.0, 0))
        if bitis and simdi > bitis + DOLASMA_BASARISIZ_UST:
            onceki_sayac = 0
        sayac = onceki_sayac + 1
        bekle = min(DOLASMA_BASARISIZ_UST, DOLASMA_BASARISIZ_BEKLEME * (2 ** (sayac - 1)))
        self.basarisiz[bssid] = (simdi + bekle, sayac)
        return bekle

    def _bssid_engelli_mi(self, bssid, simdi):
        kayit = self.basarisiz.get(bssid)
        if not kayit:
            return False
        if simdi >= kayit[0]:
            return False
        return True

    def _en_iyi_aday(self, adaylar, mevcut_ssid, mevcut_bssid, mevcut_dbm, mevcut_freq, simdi):
        en_iyi = None
        for a in adaylar:
            bssid = _bssid_duzenle(a.get("bssid"))
            if not bssid or bssid == mevcut_bssid:
                continue
            if a.get("ssid") != mevcut_ssid:
                continue
            if self._bssid_engelli_mi(bssid, simdi):
                continue
            if not aday_uygun_mu(mevcut_dbm, mevcut_freq, a.get("signal"), a.get("freq")):
                continue
            if en_iyi is None or a["signal"] > en_iyi["signal"]:
                en_iyi = {"bssid": bssid, "ssid": a["ssid"], "freq": a["freq"], "signal": a["signal"]}
        return en_iyi

    def _bssid_kilidi_ac(self, profil):
        """Profildeki geçici BSSID kilidini siler, 2,4 GHz (bg) ayarını korur."""
        nmcli("con", "modify", profil, "802-11-wireless.bssid", "", "802-11-wireless.band", "bg")

    def _geri_don(self, profil, onceki_bssid, onceki_freq):
        """Geçiş başarısız olursa önceki çalışan 2,4 GHz noktaya veya serbest 2,4 GHz profile döner."""
        self._bssid_kilidi_ac(profil)
        if onceki_bssid and frekans_24ghz_mi(onceki_freq):
            try:
                kod_m, _ = nmcli("con", "modify", profil, "802-11-wireless.band", "bg",
                                 "802-11-wireless.bssid", onceki_bssid)
                if kod_m == 0:
                    kod_u, _ = nmcli("--wait", str(DOLASMA_GERIDON_SURESI), "con", "up", profil,
                                     sure=DOLASMA_GERIDON_SURESI + 6)
                    if kod_u == 0 and aktif_baglanti() == profil:
                        return True
            finally:
                self._bssid_kilidi_ac(profil)
        kod, _ = nmcli("--wait", str(DOLASMA_BAGLANMA_SURESI), "con", "up", profil,
                       sure=DOLASMA_BAGLANMA_SURESI + 6)
        return kod == 0 and aktif_baglanti() == profil

    def _gecis_yap(self, profil, onceki_bssid, onceki_freq, onceki_dbm, aday, simdi):
        if not D.kilit.acquire(False):
            return False
        hedef_bssid = aday["bssid"]
        try:
            # Kilidi aldıktan sonra son güvenlik denetimi: sürüş başlamışsa hemen vazgeç
            if D.mod != "istemci" or D.onay is not None or aktif_baglanti() != profil:
                return False
            if motor_hareketli_mi(surus_durumu()):
                self.son_hareket = simdi
                return False

            log("dolaşma: %s (%s MHz, %s dBm) → %s (%s MHz, %s dBm)" % (
                onceki_bssid, onceki_freq, onceki_dbm, hedef_bssid, aday["freq"], aday["signal"]))
            kod_m, cikti_m = nmcli("con", "modify", profil, "802-11-wireless.band", "bg",
                                   "802-11-wireless.bssid", hedef_bssid)
            if kod_m != 0:
                log("dolaşma profili ayarlanamadı:", cikti_m[-120:])
                self._basarisiz_isaretle(hedef_bssid, simdi)
                return False

            try:
                kod_u, cikti_u = nmcli("--wait", str(DOLASMA_BAGLANMA_SURESI), "con", "up", profil,
                                       sure=DOLASMA_BAGLANMA_SURESI + 6)
            finally:
                # Etkin bağlantı seçilen AP'de kalır; diskteki profil kilitli kalmasın (yeniden başlangıçta serbest olsun)
                self._bssid_kilidi_ac(profil)

            _onbellek.clear()
            yeni_aktif = aktif_baglanti()
            yeni_link = link_bilgisi()
            bagli_24 = (kod_u == 0 and yeni_aktif == profil and yeni_link is not None
                        and frekans_24ghz_mi(yeni_link.get("freq")))

            if bagli_24 and yeni_link["bssid"] != onceki_bssid:
                yeni_bssid = yeni_link["bssid"]
                yeni_dbm = yeni_link.get("signal")
                iyilesti = (yeni_bssid == hedef_bssid
                            or not frekans_24ghz_mi(onceki_freq)
                            or onceki_dbm is None
                            or (yeni_dbm is not None and yeni_dbm >= onceki_dbm + 6))
                if iyilesti:
                    self.basarisiz.pop(hedef_bssid, None)
                    self.basarisiz.pop(yeni_bssid, None)
                    self.son_gecis = simdi
                    self.gecis_sayisi += 1
                    D.son_bagli = time.monotonic()
                    self.son_olay = "%s -> %s (%s -> %s dBm)" % (
                        onceki_bssid, yeni_bssid, onceki_dbm, yeni_dbm)
                    log("dolaşma başarılı:", self.son_olay, yeni_link.get("freq"), "MHz")
                    return True

            bekle = self._basarisiz_isaretle(hedef_bssid, simdi)
            log("dolaşma olmadı (%s, %d sn ertelendi):" % (hedef_bssid, bekle), cikti_u[-120:])
            # Halen çalışan bir 2,4 GHz bağlantımız yoksa önceki noktaya dön
            if not bagli_24:
                log("dolaşma geri alınıyor:", profil, onceki_bssid)
                dondu = self._geri_don(profil, onceki_bssid, onceki_freq)
                _onbellek.clear()
                if dondu:
                    D.son_bagli = time.monotonic()
                    log("önceki bağlantıya dönüldü:", profil)
                else:
                    log("önceki bağlantıya hemen dönülemedi; ana döngü yeniden deneyecek")
            else:
                D.son_bagli = time.monotonic()
            self.son_olay = "başarısız: %s (%d sn bekle)" % (hedef_bssid, bekle)
            return False
        finally:
            D.kilit.release()

    def tek_adim(self, simdi=None):
        """Dolaşma durum makinesinin bir adımını çalıştırır; sonuç etiketini döndürür."""
        simdi = time.monotonic() if simdi is None else simdi
        if D.mod != "istemci" or D.onay is not None:
            self._baglanti_sifirla()
            return "pasif"
        if D.kilit.locked():
            return "mesgul"
        profil = aktif_baglanti()
        if not profil or profil == AP_PROFIL:
            self._baglanti_sifirla()
            return "bagli_degil"
        if profil != self.bagli_profil:
            self.bagli_profil = profil
            self.bagli_beri = simdi
            self._adayi_sifirla()

        surus = surus_durumu()
        if motor_hareketli_mi(surus):
            self.son_hareket = simdi
            self._adayi_sifirla()
            return "hareketli"

        if simdi - self.bagli_beri < DOLASMA_ILK_BEKLEME:
            return "ilk_bekleme"

        bag = link_bilgisi()
        if not bag or not bag.get("bssid") or not bag.get("ssid"):
            return "bilgi_yok"

        mevcut_bssid = bag["bssid"]
        mevcut_ssid = bag["ssid"]
        mevcut_freq = bag.get("freq")
        mevcut_dbm = bag.get("signal")
        bant_hatali = mevcut_freq is not None and not frekans_24ghz_mi(mevcut_freq)

        if not bant_hatali:
            if mevcut_dbm is None or mevcut_dbm >= DOLASMA_ZAYIF_SINYAL:
                self._adayi_sifirla()
                return "sinyal_iyi"
            if simdi - self.son_gecis < DOLASMA_GECIS_BEKLEME:
                self._adayi_sifirla()
                return "bekleme_suresi"

        if simdi - self.son_hareket < DOLASMA_DURGUN_BEKLE:
            return "durgun_bekliyor"

        aralik = DOLASMA_ONAY_ARALIGI if self.aday_bssid else DOLASMA_TARAMA_ARALIGI
        if simdi - self.son_tarama < aralik:
            return "tarama_araligi"

        self.son_tarama = simdi
        adaylar = ap_tara_24ghz()
        en_iyi = self._en_iyi_aday(adaylar, mevcut_ssid, mevcut_bssid, mevcut_dbm, mevcut_freq, simdi)
        if en_iyi is None:
            self._adayi_sifirla()
            return "aday_yok"

        if en_iyi["bssid"] == self.aday_bssid:
            self.aday_sayac += 1
        else:
            self.aday_bssid = en_iyi["bssid"]
            self.aday_sayac = 1

        if self.aday_sayac < DOLASMA_ONAY_SAYISI:
            log("dolaşma adayı (%d/%d): %s (%s MHz, %s dBm; mevcut %s, %s dBm)" % (
                self.aday_sayac, DOLASMA_ONAY_SAYISI, en_iyi["bssid"], en_iyi["freq"],
                en_iyi["signal"], mevcut_bssid, mevcut_dbm))
            return "aday_onay_bekliyor"

        self._adayi_sifirla()
        basarili = self._gecis_yap(profil, mevcut_bssid, mevcut_freq, mevcut_dbm, en_iyi, simdi)
        return "gecildi" if basarili else "gecis_basarisiz"


DOLASMA = DolasmaYoneticisi()


def ag_gecidi():
    """wlan0 üzerindeki ağ geçidinin adresi, yoksa None."""
    try:
        p = subprocess.run(["ip", "-4", "route", "show", "default", "dev", ARAYUZ], stdout=subprocess.PIPE,
                           stderr=subprocess.DEVNULL, timeout=3)
    except (OSError, subprocess.SubprocessError):
        return None
    alan = p.stdout.decode("utf-8", "replace").split()
    return alan[alan.index("via") + 1] if "via" in alan[:-1] else None


def gecit_cevap_veriyor_mu(adres):
    try:
        return subprocess.run(["ping", "-n", "-c", "1", "-W", "1", "-I", ARAYUZ, adres], stdout=subprocess.DEVNULL,
                              stderr=subprocess.DEVNULL, timeout=3).returncode == 0
    except (OSError, subprocess.SubprocessError):
        return False


class AkisBekcisi:
    """Wi-Fi bağlı görünüp veri akmıyorsa son çalışan erişim noktasına döner.

    Ağ geçidi bu profilde en az bir kez cevap vermediyse karışmaz (yoklamaya hiç cevap vermeyen ağlar var).
    """

    def __init__(self):
        self.profil = None
        self.cevap_verdi = False
        self.iyi_bssid = self.iyi_freq = None
        self.kayip = 0
        self.bekle = AKIS_BEKLEME
        self.sonraki = -1e9
        self.kurtarma_sayisi = 0

    def tek_adim(self, simdi=None):
        simdi = time.monotonic() if simdi is None else simdi
        if D.mod != "istemci" or D.onay is not None or D.kilit.locked():
            self.kayip = 0
            return "pasif"
        profil = onbellekli(4, aktif_baglanti)
        if not profil or profil == AP_PROFIL:
            self.kayip = 0
            return "bagli_degil"
        if profil != self.profil:
            self.profil, self.cevap_verdi, self.kayip = profil, False, 0
            self.iyi_bssid = self.iyi_freq = None
            self.bekle, self.sonraki = AKIS_BEKLEME, -1e9
        gecit = ag_gecidi()
        if gecit and gecit_cevap_veriyor_mu(gecit):
            self.cevap_verdi, self.kayip, self.bekle = True, 0, AKIS_BEKLEME
            bag = link_bilgisi()
            if bag:
                self.iyi_bssid, self.iyi_freq = bag["bssid"], bag.get("freq")
            return "akiyor"
        if not self.cevap_verdi:
            return "bilinmiyor"
        self.kayip += 1
        if self.kayip < AKIS_KAYIP_SAYISI or simdi < self.sonraki:
            return "cevap_yok"
        return "kurtarildi" if self._kurtar(profil, simdi) else "kurtarilamadi"

    def _kurtar(self, profil, simdi):
        if not D.kilit.acquire(False):
            return False
        try:
            bag = link_bilgisi() or {}
            olu = bag.get("bssid")
            log("bağlı ama veri akmıyor: %s, dönülecek nokta %s" % (olu, self.iyi_bssid or "serbest"))
            if olu and olu != self.iyi_bssid:
                DOLASMA._basarisiz_isaretle(olu, simdi)
            tamam = DOLASMA._geri_don(profil, self.iyi_bssid, self.iyi_freq)
            _onbellek.clear()
            D.son_bagli = time.monotonic()
            self.kurtarma_sayisi += 1
            self.kayip = 0
            self.sonraki = simdi + self.bekle
            self.bekle = min(AKIS_BEKLEME_UST, self.bekle * 2)
            if tamam and olu == self.iyi_bssid:
                self.iyi_bssid = self.iyi_freq = None      # aynı nokta ölmüş: bir daha da olmazsa serbest bağlanılır
            log("yeniden bağlanıldı" if tamam else "yeniden bağlanılamadı, tekrar denenecek")
            return tamam
        finally:
            D.kilit.release()


AKIS = AkisBekcisi()


def akis_dongusu():
    while True:
        time.sleep(AKIS_ARALIGI)
        try:
            AKIS.tek_adim()
        except Exception as e:
            log("akış bekçisi hatası:", repr(e))


def dolasma_dongusu():
    while True:
        time.sleep(DOLASMA_ADIM_ARALIGI)
        try:
            DOLASMA.tek_adim()
        except Exception as e:
            log("dolaşma hatası:", repr(e))


# ---------------------------------------------------------------- web sunucusu

APPLE = b"<HTML><HEAD><TITLE>Success</TITLE></HEAD><BODY>Success</BODY></HTML>"
YOKLAMALAR = {
    "/generate_204": b"", "/gen_204": b"",                                          # Android
    "/hotspot-detect.html": APPLE, "/library/test/success.html": APPLE,              # iPhone, Mac
    "/connecttest.txt": b"Microsoft Connect Test", "/ncsi.txt": b"Microsoft NCSI",   # Windows
    "/success.txt": b"success\n",                                                    # Firefox
}


class Sunucu(ThreadingMixIn, HTTPServer):
    daemon_threads = True
    allow_reuse_address = True


class Istek(BaseHTTPRequestHandler):
    def log_message(self, *a):
        pass

    def _json(self, veri, kod=200):
        govde = json.dumps(veri, ensure_ascii=False).encode("utf-8")
        self.send_response(kod)
        self.send_header("Content-Type", "application/json; charset=utf-8")
        self.send_header("Cache-Control", "no-store")
        self.send_header("Content-Length", str(len(govde)))
        self.end_headers()
        self.wfile.write(govde)

    def _govde(self):
        uzunluk = int(self.headers.get("Content-Length") or 0)
        try:
            return json.loads(self.rfile.read(uzunluk).decode("utf-8") or "{}")
        except ValueError:
            return {}

    def do_GET(self):
        host = (self.headers.get("Host") or "").split(":")[0]
        yol = self.path.split("?")[0]
        # Kurulum ağında cihazların internet yoklaması: beklediği cevabı alan cihaz giriş sayfası (tarayıcı) açmaz
        if D.mod == "kurulum" and host not in (PORTAL_IP, "") and not yol.startswith("/api/"):
            govde = YOKLAMALAR.get(yol)
            self.send_response(404 if govde is None else 200 if govde else 204)
            if govde:
                self.send_header("Content-Type", "text/html" if govde.startswith(b"<") else "text/plain")
            self.send_header("Cache-Control", "no-store")
            if govde != b"":
                self.send_header("Content-Length", str(len(govde or b"")))
            self.end_headers()
            self.wfile.write(govde or b"")
            return
        if yol == "/api/durum":
            # Yeni ağdan panele ulaşan biri geçişi onaylamış olur
            if D.onay and D.mod == "istemci" and not self.client_address[0].startswith("127.") \
                    and aktif_baglanti() == D.onay["ad"]:
                gecisi_onayla()
            kayitli = onbellekli(10, kayitli_wifi_profilleri)
            aglar = [dict(a, kayitli=a["ssid"] in kayitli) for a in D.aglar]
            ag = onbellekli(3, aktif_baglanti) if D.mod == "istemci" else None
            giris = ag_girisi.bilgi(ag) if ag else None
            bag = onbellekli(5, link_bilgisi) if ag else None
            self._json({
                "mod": D.mod,
                "ag": ag,
                "internet": D.internet,
                "internet_beri": D.internet_beri,
                "internet_gecikme": D.internet_gecikme,
                "internet_gecmis": list(D.internet_gecmis),
                "simdi": time.time(),
                "portal_turu": ag_girisi.portal_turu(D.portal) if D.portal else None,
                "giris_kullanici": giris["kullanici"] if giris else None,
                "giris_hata": D.giris_hata,
                "ip": ip_adresi() if D.mod == "istemci" else PORTAL_IP,
                "frekans": bag["freq"] if bag else None,
                "bssid": bag["bssid"] if bag else None,
                "sinyal_dbm": bag["signal"] if bag else None,
                "bant": onbellekli(10, bant_tercihi, ag) if ag else None,
                "dolasma_sayisi": DOLASMA.gecis_sayisi,
                "son_dolasma": DOLASMA.son_olay,
                "kurulum_agi": ayarlar()["ssid"],
                "aglar": aglar,
                "son_hata": D.son_hata,
                "son_deneme": D.son_deneme,
            })
            return
        if yol in ("/", "/index.html"):
            govde = "Robot paneli uygulamadan yönetilir (menü › ROBOT).".encode("utf-8")
            self.send_response(200)
            self.send_header("Content-Type", "text/plain; charset=utf-8")
            self.send_header("Cache-Control", "no-store")
            self.send_header("Content-Length", str(len(govde)))
            self.end_headers()
            self.wfile.write(govde)
            return
        self.send_error(404)

    def do_POST(self):
        _onbellek.clear()
        yol = self.path.split("?")[0]
        if yol == "/api/kaydet":
            veri = self._govde()
            ssid = (veri.get("ssid") or "").strip()
            sifre = veri.get("sifre") or ""
            if not ssid:
                self._json({"hata": "Ağ adı boş."}, 400)
                return
            if sifre and not 8 <= len(sifre) <= 63:
                self._json({"hata": "Wi-Fi şifresi 8-63 karakter olmalı."}, 400)
                return
            if D.kilit.locked():
                self._json({"hata": "Robot şu an başka bir ağ işlemi yapıyor."}, 409)
                return
            ok, hata = ag_kaydet(ssid, sifre)
            if ok:
                self._json({"tamam": True})
            else:
                self._json({"hata": hata}, 500)
            return
        if yol == "/api/baglan":
            veri = self._govde()
            ssid = (veri.get("ssid") or "").strip()
            sifre = veri.get("sifre") or ""
            if not ssid:
                self._json({"hata": "Ağ adı boş."}, 400)
                return
            if sifre and not 8 <= len(sifre) <= 63:
                self._json({"hata": "Wi-Fi şifresi 8-63 karakter olmalı."}, 400)
                return
            if D.kilit.locked():
                self._json({"hata": "Zaten bir ağa bağlanılıyor."}, 409)
                return
            threading.Thread(target=baglan, args=(ssid, sifre), daemon=True).start()
            self._json({"tamam": True})
            return
        if yol == "/api/kurulum-modu":
            if D.mod != "istemci":
                self._json({"hata": "Robot zaten kurulum modunda."}, 409)
                return
            D.onceki_ag = aktif_baglanti()
            self._json({"tamam": True})
            threading.Timer(1.5, kurulum_modunu_ac, args=("sayfadan istendi",)).start()
            return
        if yol == "/api/guc":
            komut = {"kapat": "poweroff", "yeniden": "reboot"}.get(self._govde().get("islem"))
            if not komut:
                self._json({"hata": "Bilinmeyen işlem."}, 400)
                return
            log("güç:", komut)
            self._json({"tamam": True})
            kapanis_sesi()
            threading.Timer(1.2, subprocess.run, args=(["systemctl", komut],)).start()
            return
        if yol == "/api/ag-girisi":
            veri = self._govde()
            ssid = aktif_baglanti() if D.mod == "istemci" else None
            kullanici = (veri.get("kullanici") or "").strip()
            sifre = veri.get("sifre") or ""
            if not ssid or not kullanici or not sifre:
                self._json({"hata": "Kullanıcı adı ve şifre gerekli."}, 400)
                return
            ag_girisi.kaydet(ssid, kullanici, sifre)
            D.giris_hata = ""
            D.giris_istendi.set()
            self._json({"tamam": True})
            return
        if yol == "/api/ag-girisi-sil":
            ssid = aktif_baglanti()
            if ssid:
                ag_girisi.sil(ssid)
            D.giris_hata = ""
            self._json({"tamam": True})
            return
        if yol == "/api/bant":
            self._json({"hata": "Robot yalnızca 2,4 GHz kullanır."}, 400)
            return
        if yol == "/api/tara" and D.mod == "istemci":
            D.aglar = ag_tara()
            self._json({"tamam": True})
            return
        self.send_error(404)


def profilleri_hazirla():
    """NetworkManager bir ağa birkaç kez bağlanamayınca onu bir süre hiç denemez (autoconnect-retries, varsayılan 4).
    Kayıtlı ağlar sınırsız denensin: sinyal dönünce robot kendisi geri bağlansın. Hepsi 2,4 GHz'e kilitlenir ve
    önceki oturumdan kalmış olabilecek tekil BSSID kilidi temizlenir."""
    for ssid, (ad, _) in kayitli_wifi_profilleri().items():
        nmcli("con", "modify", ad, "connection.autoconnect-retries", "0",
              "802-11-wireless.band", "bg", "802-11-wireless.bssid", "")


def main():
    ap_profilini_hazirla()
    profilleri_hazirla()
    # Servis yeniden başlarsa kurulum ağı açık kalmış olabilir
    if aktif_baglanti() == AP_PROFIL:
        D.mod = "kurulum"
        D.ap_bos_baslangic = time.monotonic()
    else:
        D.aglar = ag_tara()
    threading.Thread(target=ana_dongu, daemon=True).start()
    threading.Thread(target=internet_dongusu, daemon=True).start()
    threading.Thread(target=dolasma_dongusu, daemon=True).start()
    threading.Thread(target=akis_dongusu, daemon=True).start()
    log("Robot paneli hazır, port", PORT)
    Sunucu(("0.0.0.0", PORT), Istek).serve_forever()


if __name__ == "__main__":
    main()
