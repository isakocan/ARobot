#!/usr/bin/env python3
"""
Sürüş köprüsü (Jetson Nano 5W, bs kullanıcısıyla çalışır).

Adım 2 sadeleştirilmiş mimari — ağır AI / SLAM modelleri Jetson'da YOK (telefonda çalışır).
Jetson'un tek görevleri:
  1) 15 FPS donanım H.264 akışı (~4 Mbit, 2.4 GHz Wi-Fi için 4.0 / 2.5 / 1.2 Mbit uyarlanabilir)
  2) Donanım JPEG çözücüsünden sıfır-CPU ham gri (1280x720 GRAY8) üzerinde:
     - 3 aşamalı bulanıklık kapısı (~4 ms/kare: PWM oturma 250 ms + 64x36 SAD + 256x144 Tenengrad/R_hv)
     - Sıkıştırılmamış ham görüntüde ArUco 18x18 cm (ayrı iş parçacığı, ~%10-12 CPU, H.264 kaybı yok)
  3) Arduino Uno motor/ışık/ses kontrolü (seri 115200, UDP :8081 + WebSocket :8080)
  4) İsteğe bağlı gerçek 15 FPS ham oda kaydı (/api/kayit/baslat|durdur|durum)

Python 3.6 uyumlu (standart kütüphane + pyserial + Jetson OpenCV/NumPy).
"""

import collections
import glob
import json
import os
import socket
import struct
import subprocess
import threading
import time
from http.server import BaseHTTPRequestHandler, HTTPServer
from socketserver import ThreadingMixIn
from urllib.parse import parse_qs, urlsplit

import serial

import ham_kayit
import websoket

# docs/1-konum-harita.md (5 Ara 2026 kararı):
# ArUco ve odometri doğrudan istemcide (PC/telefon) aynı 15 fps video karesi üzerinde çalışır.
# Jetson Nano 5W yalnızca H.264 video + UDP motor çalıştırır (isteğe bağlı ARAKI_JETSON_ALGILAMA=1 ile açılabilir).
if os.environ.get("ARAKI_JETSON_ALGILAMA", "0") == "1":
    try:
        import numpy as _np
        import cv2 as _cv2
        import teta_geometri as _teta
        import bulaniklik as _bulaniklik
        import aruco_bulucu as _aruco
        ALGILAMA_HATASI = None if _aruco.ARUCO_VAR else "OpenCV aruco yok"
    except Exception as _e:
        _np = _cv2 = _teta = _bulaniklik = _aruco = None
        ALGILAMA_HATASI = repr(_e)
else:
    _np = _cv2 = _teta = _bulaniklik = _aruco = None
    ALGILAMA_HATASI = "istemci tarafında (5W hafif mod)"

SERI_PORT = "/dev/ttyACM0"
KAMERA_ADI = "THETA"         # /sys/class/video4linux/*/name içinde aranır
PORT = 8080
KLASOR = os.path.dirname(os.path.abspath(__file__))
SAYFA = os.path.join(KLASOR, "surus.html")
KAMERA_AYARI = os.path.expanduser("~/.config/robot/kamera_ayari.json")
EV_DOSYASI = os.path.expanduser("~/robot/ev.json")
ZEMIN_DOSYASI = os.path.expanduser("~/robot/zemin.json")
KAYIT_KOK = os.path.expanduser("~/robot/kayitlar")

KAMERA_BOSTA_KAPAT = 10      # sn: izleyen kalmayınca kamerayı kapat
VARSAYILAN_FPS = 15
HAM_GEN, HAM_YUK = 1280, 720
HAM_GRI_BAYT = HAM_GEN * HAM_YUK
AKIS_TAMPONU = 128 * 1024    # bayt; bir tam kare sığsın
# Çekirdekte gönderilmeyi bekleyen veri bunun altına inmeden yeni kare yazılmaz: ağ yavaşlayınca kareler görünmeyen
# TCP tamponunda değil bizim kuyruğumuzda birikir, eskisi atılır ve bit hızı düşer (13 Ara: birikme 100-620 ms'ti).
TCP_NOTSENT_LOWAT = 25       # Linux; Python 3.6 socket modülünde adı yok
GONDERILMEMIS_SINIR = 16 * 1024
KUYRUK_TASMA = 6             # kare (0,4 sn): bundan uzun birikme atılır, sıradaki tam kareden devam edilir

# Sadeleştirilmiş H.264 akışları (eski 6 kodlayıcı -> 3 tam kare uyarlanabilir kodlayıcı):
# Varsayılan 4 Mbit (2.4 GHz Wi-Fi dostu); ağ sıkışırsa 2.5 ve 1.2 Mbit'e yumuşak iner.
H264_AKISLAR = (
    ("yuksek", 4000000, None, None),
    ("orta", 2500000, None, None),
    ("dusuk", 1200000, None, None),
)
AKIS_ADLARI = tuple(a[0] for a in H264_AKISLAR)
OTO_MERDIVEN = (0, 1, 2)
YUKSELT_BEKLE = 8            # sn: sıkışmasız geçerse bir üst kaliteye çıkılır
YUKSELT_BEKLE_EN_COK = 30    # sn
JPEG_BEKCI = 8               # sn: kamera hattı bu kadar JPEG kare vermezse yeniden başlatılır
YENIDEN_ARA = 3              # sn: iki kamera hattı başlatması arası en az süre
H264_BEKCI = 5               # sn: JPEG gelirken H.264 bu kadar kare vermezse yeniden başlatılır
ISI_ALARMI = 80              # °C: Jetson bunu geçince bir kez alarm sesi (75 altında sıfırlanır)
KODLAMA_GECIKMESI = 0.04     # sn: JPEG -> H.264 donanım kodlama gecikmesi
COZME_GECIKMESI = 0.02       # sn: JPEG -> GRAY8 donanım çözme gecikmesi
ANAHTAR_ARALIGI = 15         # kare; 15 fps'te saniyede 1 IDR tam kare
VBV_KARE = 3                 # H.264 VBV tamponu (kare); 2.4 GHz Wi-Fi'de patlama önler
ESKI_KOMUT_MS = 250          # bundan geç gelen hareket komutu uygulanmaz
TABAN_YENILEME = 1.5         # sn: kalıcı gecikmede taban yenileme
UDP_RAPOR_ARALIGI = 10.0     # sn: kopru.log durum özeti aralığı
SURUCU_KILIDI = 0.6          # sn
DURUM_ARALIGI = 0.1          # sn: WebSocket durum gönderme
UDP_PORT = 8081
UDP_ISTEMCI_ZAMAN_ASIMI = 1.0
KORNA_YENILEME = 0.12
ARUCO_ARALIK_NET = 0.20      # sn (~5 Hz: durgun_net veya işaret yeni görüldüyse)
ARUCO_ARALIK_NORMAL = 0.30   # sn (~3.3 Hz: normal seyirde ~%10 CPU)
ARUCO_HAFIZA_SN = 2.0        # sn: işaret görüldükten sonra hızlı tarama penceresi

LOG_DOSYASI = os.path.expanduser("~/robot/surus_koprusu/kopru.log")
LOG_SINIRI = 512 * 1024


def log(*parca):
    satir = time.strftime("%H:%M:%S") + " " + " ".join(str(p) for p in parca)
    try:
        print(satir, flush=True)
    except (OSError, ValueError):
        pass
    try:
        if os.path.exists(LOG_DOSYASI) and os.path.getsize(LOG_DOSYASI) > LOG_SINIRI:
            os.replace(LOG_DOSYASI, LOG_DOSYASI + ".1")
        with open(LOG_DOSYASI, "a") as f:
            f.write(satir + "\n")
    except OSError:
        pass


def ms():
    return time.monotonic() * 1000.0


def _tam_oku(f, n):
    """Borudan tam n bayt okur; boru kapanırsa None döner."""
    parcalar = []
    kalan = n
    while kalan > 0:
        p = f.read(kalan)
        if not p:
            return None
        parcalar.append(p)
        kalan -= len(p)
    return parcalar[0] if len(parcalar) == 1 else b"".join(parcalar)


class GecikmeSuzgeci:
    """Bayat hareket komutunu atar; kalıcı Wi-Fi gecikmesinde tabanı yeniler."""

    def __init__(self, etiket=""):
        self.etiket = etiket
        self.fark_min = None
        self.fark = 0.0
        self.atilan = 0
        self.baslangic = None
        self.son_atma = -1e9
        self.bolum_atilan = 0
        self.baslangic_logu = -1e9
        self.bolum_loglandi = False

    def gecikme(self):
        return 0 if self.fark_min is None else self.fark - self.fark_min

    def _bolum_bitir(self):
        if self.baslangic is not None and self.bolum_loglandi:
            log("bayat komutlar bitti, %d atıldı%s" % (self.bolum_atilan, " " + self.etiket if self.etiket else ""))
        self.baslangic = None
        self.bolum_atilan = 0
        self.bolum_loglandi = False

    def bayat_mi(self, fark, hareket, simdi=None):
        simdi = time.monotonic() if simdi is None else simdi
        self.fark = fark
        if self.fark_min is None or fark < self.fark_min:
            self.fark_min = fark
        if not hareket:
            return False
        ust = fark - self.fark_min
        if ust <= ESKI_KOMUT_MS:
            self._bolum_bitir()
            return False
        if self.baslangic is not None and simdi - self.son_atma > 0.5:
            self._bolum_bitir()
        if self.baslangic is None:
            self.baslangic = simdi
            if simdi - self.baslangic_logu >= 2.0:
                self.baslangic_logu = simdi
                self.bolum_loglandi = True
                log("bayat komutlar atılıyor, gecikme +%d ms%s" % (ust, " " + self.etiket if self.etiket else ""))
        elif simdi - self.baslangic > TABAN_YENILEME:
            log("gecikme kalıcı yükseldi: komut tabanı yenilendi (+%d ms)%s" % (ust, " " + self.etiket if self.etiket else ""))
            self.fark_min = fark
            self.baslangic = None
            self.bolum_atilan = 0
            self.bolum_loglandi = False
            return False
        self.son_atma = simdi
        self.atilan += 1
        self.bolum_atilan += 1
        return True


# ---------------------------------------------------------------- Arduino

class Arduino:
    ALANLAR = ("sol", "sag", "sol_ma", "sag_ma", "ariza", "led", "melodi", "dortlu", "motor_sesi", "geri_bip", "sikisma")

    def __init__(self):
        self.kilit = threading.Lock()
        self.port = None
        self.bagli = False
        self.durum = {}
        self.son_durum_zamani = 0.0
        self.kayit_kanca = None      # HamKayit örneği atanır
        threading.Thread(target=self._dongu, daemon=True).start()

    def gonder(self, komut, kaynak=""):
        if self.kayit_kanca is not None:
            self.kayit_kanca.komut(komut, kaynak)
        with self.kilit:
            if not self.port:
                return False
            try:
                self.port.write((komut + "\n").encode())
                return True
            except (serial.SerialException, OSError):
                return False

    def _dongu(self):
        while True:
            try:
                with serial.Serial(SERI_PORT, 115200, timeout=0.5) as p:
                    log("Arduino portu açıldı, HAZIR bekleniyor")
                    son = time.time() + 5
                    while time.time() < son:
                        if p.readline().startswith(b"HAZIR"):
                            break
                    with self.kilit:
                        self.port = p
                    self.bagli = True
                    log("Arduino hazır")
                    while True:
                        satir = p.readline().decode("ascii", "replace").strip()
                        if satir.startswith("D "):
                            self._durum_isle(satir)
                        elif satir:
                            log("Arduino:", satir)
            except (serial.SerialException, OSError) as e:
                if self.bagli:
                    log("Arduino bağlantısı koptu:", e)
            with self.kilit:
                self.port = None
            self.bagli = False
            time.sleep(2)

    def _durum_isle(self, satir):
        try:
            deger = [int(x) for x in satir.split()[1:]]
        except ValueError:
            return
        if len(deger) < 6:
            return
        d = dict(zip(self.ALANLAR, deger))
        for ad in ("ariza", "led", "dortlu", "motor_sesi", "geri_bip"):
            if ad in d:
                d[ad] = bool(d[ad])
        self.durum = d
        self.son_durum_zamani = time.time()
        if self.kayit_kanca is not None:
            self.kayit_kanca.durum_satiri(d)


# ---------------------------------------------------------------- hafif algılama (bulanıklık + ham ArUco)

class Algilayici:
    """Donanım çözücüsünden gelen sıkıştırılmamış 1280x720 ham gri karede çalışır.

    - Her karede (15 FPS): 3 aşamalı bulanıklık kapısı (~4 ms).
    - Yalnız net karelerde, ayrı bir iş parçacığında (video/motoru asla bekletmez):
      ArUco 18x18 cm (6 sanal düz kamera, IPPE_SQUARE, ~3-5 Hz -> ~%10-12 CPU).
    """

    def __init__(self, kayit_kanca=None):
        self.etkin = (_bulaniklik is not None and _aruco is not None and _aruco.ARUCO_VAR)
        self._kapi = _bulaniklik.BulaniklikKapisi() if self.etkin else None
        self._kayit = kayit_kanca
        self._kilit = threading.Lock()
        self._aruco_kosul = threading.Condition()
        self._bekleyen = None        # (ham_gri_kopya, kare_no, t_sn)
        self._son_aruco_bas = 0.0
        self._son_isaret_t = -1e9

        self._son_blur = None
        self._son_kare = 0
        self._son_t = 0.0
        self._blur_ms = 0.0
        self._aruco_kare = 0
        self._aruco_t = 0.0
        self._aruco_sonuc = []
        self._aruco_ms = 0.0

        if self.etkin:
            threading.Thread(target=self._aruco_dongusu, daemon=True).start()

    def kare_isle(self, ham_gri, kare_no, t_sn, motor):
        """GStreamer GRAY8 okuyucu iş parçacığından çağrılır (15 FPS, hızlı ~4 ms)."""
        if not self.etkin or ham_gri is None:
            return
        sol, sag = motor
        t0 = time.monotonic()
        bg = self._kapi.kontrol(ham_gri, t_sn, sol, sag)
        blur_ms = (time.monotonic() - t0) * 1000.0

        with self._kilit:
            self._son_blur = bg
            self._son_kare = kare_no
            self._son_t = t_sn
            self._blur_ms = blur_ms
            ar_kare = self._aruco_kare
            ar_t = self._aruco_t
            ar_list = list(self._aruco_sonuc)
            ar_ms = self._aruco_ms

        # Yalnız net kareleri ArUco işçisine ver (kuyruk birikmez, tek yuva)
        if not bg["bulanik"]:
            aralik = ARUCO_ARALIK_NET if (bg["durgun_net"] or (t_sn - self._son_isaret_t) < ARUCO_HAFIZA_SN) else ARUCO_ARALIK_NORMAL
            if (t_sn - self._son_aruco_bas) >= aralik:
                with self._aruco_kosul:
                    if self._bekleyen is None:
                        self._son_aruco_bas = t_sn
                        self._bekleyen = (ham_gri.copy(), kare_no, t_sn)
                        self._aruco_kosul.notify()

        if self._kayit is not None and self._kayit.aktif:
            self._kayit.algilama({
                "kare": kare_no,
                "zaman_ms": round(t_sn * 1000.0, 1),
                "sol": sol,
                "sag": sag,
                "bulanik": bg["bulanik"],
                "durgun_net": bg["durgun_net"],
                "sebep": bg["sebep"],
                "sad": bg["sad"],
                "tenengrad": bg["tenengrad"],
                "r_hv": bg["r_hv"],
                "blur_ms": round(blur_ms, 1),
                "aruco_kare": ar_kare,
                "aruco_yas_ms": int(max(0.0, (t_sn - ar_t) * 1000.0)) if ar_kare else -1,
                "aruco_ms": round(ar_ms, 1),
                "aruco": ar_list if ar_kare == kare_no else [],
            })

    def _aruco_dongusu(self):
        while True:
            with self._aruco_kosul:
                while self._bekleyen is None:
                    self._aruco_kosul.wait()
                gri, kare_no, t_sn = self._bekleyen
                self._bekleyen = None
            t0 = time.monotonic()
            try:
                bulunan = _aruco.bul(gri)
            except Exception as e:
                log("ArUco hatası:", repr(e))
                bulunan = []
            ar_ms = (time.monotonic() - t0) * 1000.0
            if bulunan:
                self._son_isaret_t = t_sn
            with self._kilit:
                self._aruco_kare = kare_no
                self._aruco_t = t_sn
                self._aruco_sonuc = bulunan
                self._aruco_ms = ar_ms
            if self._kayit is not None and self._kayit.aktif and bulunan:
                self._kayit.algilama({
                    "tur": "aruco",
                    "kare": kare_no,
                    "zaman_ms": round(t_sn * 1000.0, 1),
                    "aruco_ms": round(ar_ms, 1),
                    "aruco": bulunan,
                })

    def ozet(self):
        if not self.etkin:
            return None
        with self._kilit:
            if self._son_blur is None:
                return None
            simdi = time.monotonic()
            if simdi - self._son_t > 2.0:
                return None
            yas_ms = int(max(0.0, (simdi - self._aruco_t) * 1000.0)) if self._aruco_kare else -1
            # 1.5 sn'den eski ArUco gözlemini canlı listede bayat olarak tutma
            aruco_taze = list(self._aruco_sonuc) if (self._aruco_kare and yas_ms <= 1500) else []
            return {
                "kare": self._son_kare,
                "zaman_ms": round(self._son_t * 1000.0, 1),
                "bulanik": self._son_blur["bulanik"],
                "durgun_net": self._son_blur["durgun_net"],
                "sebep": self._son_blur["sebep"],
                "sad": self._son_blur["sad"],
                "tenengrad": self._son_blur["tenengrad"],
                "r_hv": self._son_blur["r_hv"],
                "blur_ms": round(self._blur_ms, 1),
                "aruco_kare": self._aruco_kare,
                "aruco_yas_ms": yas_ms,
                "aruco_ms": round(self._aruco_ms, 1),
                "aruco": aruco_taze,
            }


# ---------------------------------------------------------------- kamera

def kamera_bul():
    aygitlar = sorted(glob.glob("/sys/class/video4linux/video*"))
    for yol in aygitlar:
        try:
            with open(yol + "/name") as f:
                if KAMERA_ADI in f.read():
                    return "/dev/" + os.path.basename(yol)
        except OSError:
            pass
    return "/dev/" + os.path.basename(aygitlar[0]) if aygitlar else None


def anahtar_kare_mi(au):
    """H.264 erişim biriminde tam kare (IDR) ya da SPS var mı?"""
    i = au.find(b"\x00\x00\x01")
    while i != -1 and i + 3 < len(au):
        tur = au[i + 3] & 0x1F
        if tur in (5, 7):
            return True
        if tur == 1:
            return False
        i = au.find(b"\x00\x00\x01", i + 3)
    return False


class H264Abone:
    """Bir izleyicinin uyarlanabilir H.264 kare kuyruğu (4.0 / 2.5 / 1.2 Mbit)."""

    def __init__(self, seviye_sayisi, sabit=None):
        self.merdiven = [i for i in OTO_MERDIVEN if i < seviye_sayisi] or [0]
        self.basamak = 0
        self.kosul = threading.Condition()
        self.kuyruk = collections.deque()
        self.anahtar_bekle = True
        self.seviye_sayisi = seviye_sayisi
        self.sabit = sabit
        self.seviye = self.istenen = sabit if sabit is not None and sabit < seviye_sayisi else self.merdiven[0]
        simdi = time.time()
        self.son_degisim = self.temiz_beri = simdi
        self.son_yukselis = -1e9
        self.yukselt_bekle = YUKSELT_BEKLE
        self.birikmeler = collections.deque()
        self.akis_sayisi = seviye_sayisi
        self.dolu = collections.deque(maxlen=30)

    def iste(self, sira):
        with self.kosul:
            if 0 <= sira < len(H264_AKISLAR):
                self.sabit = self.istenen = sira

    def _sikisti(self, simdi):
        self.temiz_beri = simdi
        if self.sabit is not None or self.basamak >= len(self.merdiven) - 1 or simdi - self.son_degisim < 1.5:
            return
        if simdi - self.son_yukselis < 6:
            self.yukselt_bekle = min(YUKSELT_BEKLE_EN_COK, self.yukselt_bekle * 2)
        self.basamak += 1
        self.istenen = self.merdiven[self.basamak]
        self.son_degisim = simdi

    def _rahat_mi(self, simdi):
        if self.sabit is not None or self.basamak == 0:
            return
        if simdi - self.temiz_beri > self.yukselt_bekle and simdi - self.son_degisim > self.yukselt_bekle:
            self.basamak -= 1
            self.istenen = self.merdiven[self.basamak]
            self.son_degisim = self.son_yukselis = self.temiz_beri = simdi
        elif simdi - self.temiz_beri > 120:
            self.yukselt_bekle = YUKSELT_BEKLE

    def ekle(self, au, anahtar, seviye=0, kare_no=-1):
        with self.kosul:
            if seviye != self.seviye:
                if seviye != self.istenen or not anahtar:
                    return
                self.seviye = seviye
                self.kuyruk.clear()
                self.dolu.clear()
                self.anahtar_bekle = False
            simdi = time.time()
            self.dolu.append(len(self.kuyruk) > 0)
            if len(self.dolu) == self.dolu.maxlen and sum(self.dolu) > 18:
                self.dolu.clear()
                self._sikisti(simdi)
            if anahtar and self.kuyruk:
                # Tam kare geldi: bekleyen eski kareler artık gereksiz, görüntü hemen şimdiye yetişir
                if len(self.kuyruk) >= 2:
                    self._sikisti(simdi)
                self.kuyruk.clear()
            elif len(self.kuyruk) >= KUYRUK_TASMA:
                self.kuyruk.clear()
                self.anahtar_bekle = True
                self._sikisti(simdi)
            elif len(self.kuyruk) >= 2:
                self.birikmeler.append(simdi)
                while self.birikmeler and simdi - self.birikmeler[0] > 2:
                    self.birikmeler.popleft()
                if len(self.birikmeler) >= 3:
                    self.birikmeler.clear()
                    self._sikisti(simdi)
            else:
                self._rahat_mi(simdi)
            if self.anahtar_bekle and not anahtar:
                return
            self.anahtar_bekle = False
            self.kuyruk.append((au, anahtar, kare_no))
            self.kosul.notify()

    def al(self, sure):
        with self.kosul:
            self.kosul.wait_for(lambda: self.kuyruk, timeout=sure)
            return self.kuyruk.popleft() if self.kuyruk else None


class Kamera:
    """Son JPEG kareyi tutar, H.264 akışlarını dağıtır ve sıfır-CPU ham gri kolu Algilayici'ya besler."""

    def __init__(self):
        self.kosul = threading.Condition()
        self.kare = None
        self.sayac = 0
        self.kare_gecmisi = collections.deque(maxlen=60)  # (sayac, monotonic_t, (sol, sag))
        self.izleyen = 0
        self.son_izleyen = 0.0
        self.durum = "kapali"      # kapali | yok | baslatiliyor | aktif
        self.fps = 0.0
        self.h264_destek = True
        self.aygit = None
        self.son_h264 = 0.0
        self.h264_takilma = 0
        self.aboneler = set()
        self.gonderilen = 0
        self.veri_kbps = 0
        self.seviye_sayisi = len(H264_AKISLAR)
        self.donanim_cozucu = True
        self.h264_calisti = False
        self.son_jpeg = 0.0
        self.yeniden_nedeni = None
        self.kare_yok_say = 0
        self.izleyici_kbps = {}
        self.kare_zaman = 0.0
        self.kare_motor = (0, 0)
        self.motor_al = None
        self.algilayici = None
        self.kayit_kanca = None
        threading.Thread(target=self._dongu, daemon=True).start()
        threading.Thread(target=self._hiz_olc, daemon=True).start()

    def izle(self, artis):
        with self.kosul:
            self.izleyen += artis
            self.son_izleyen = time.time()
            self.kosul.notify_all()

    def _hiz_olc(self):
        while True:
            onceki = self.gonderilen
            time.sleep(1)
            self.veri_kbps = int((self.gonderilen - onceki) * 8 / 1000)

    def _kare_eslestir(self, hedef_t):
        """Gecikmeli (H.264 veya GRAY8) karesini en yakın JPEG kare bilgisine eşler."""
        gecmis = list(self.kare_gecmisi)
        if not gecmis:
            return self.sayac, hedef_t, self.kare_motor
        en = min(gecmis, key=lambda o: abs(o[1] - hedef_t))
        return en[0], en[1], en[2]

    def _dongu(self):
        while True:
            with self.kosul:
                while self.izleyen == 0:
                    self.durum = "kapali"
                    self.kosul.wait()
            self.aygit = kamera_bul()
            if not self.aygit:
                self.durum = "yok"
                time.sleep(2)
                continue
            self.durum = "baslatiliyor"
            bas = time.time()
            self.yeniden_nedeni = None
            kare_geldi = self._yayinla()
            if kare_geldi:
                self.kare_yok_say = 0
            elif self.yeniden_nedeni is None:
                self.kare_yok_say += 1
                if self.h264_destek and not self.h264_calisti and self.kare_yok_say >= 3:
                    log("kamera hattı kare vermedi; H.264 kapatılıp yalnızca JPEG denenecek")
                    self.h264_destek = False
                else:
                    log("kamera hattı kare vermedi (%d)" % self.kare_yok_say)
            time.sleep(max(1.0, YENIDEN_ARA - (time.time() - bas)))

    def _komut(self, h264_fdler, gri_fd):
        komut = [
            "gst-launch-1.0", "-q", "v4l2src", "device=" + self.aygit, "!",
            "image/jpeg,width={},height={}".format(HAM_GEN, HAM_YUK), "!", "tee", "name=t",
            "t.", "!", "queue", "leaky=downstream", "max-size-buffers=2", "!",
            "multipartmux", "boundary=kare", "!", "fdsink", "fd=1",
        ]
        if h264_fdler or gri_fd is not None:
            cozucu = ["nvv4l2decoder", "mjpeg=1"] if self.donanim_cozucu else ["jpegdec"]
            komut += ["t.", "!", "queue", "leaky=downstream", "max-size-buffers=2", "!"] + cozucu + ["!", "tee", "name=c"]
            for (_, bit, kirp, boyut), fd in zip(H264_AKISLAR, h264_fdler):
                donustur = ["nvvidconv"]
                if kirp:
                    donustur += ["left={}".format(kirp[0]), "top={}".format(kirp[1]),
                                 "right={}".format(kirp[2]), "bottom={}".format(kirp[3])]
                bicim = "video/x-raw(memory:NVMM),format=NV12" + (",width={},height={}".format(*boyut) if boyut else "")
                komut += [
                    "c.", "!", "queue", "leaky=downstream", "max-size-buffers=2", "!",
                ] + donustur + [
                    "!", bicim, "!",
                    "nvv4l2h264enc",
                    "bitrate={}".format(bit),
                    "vbv-size={}".format(max(1, bit * VBV_KARE // VARSAYILAN_FPS)),
                    "iframeinterval={}".format(ANAHTAR_ARALIGI),
                    "idrinterval={}".format(ANAHTAR_ARALIGI),
                    "insert-sps-pps=true",
                    "insert-aud=true",
                    "maxperf-enable=true",
                    "preset-level=1", "!",
                    "h264parse", "!", "video/x-h264,stream-format=byte-stream,alignment=au", "!",
                    # JPEG kolundaki gibi uzunluk başlığıyla: karenin bittiği sonraki kareyi beklemeden bilinir
                    "multipartmux", "boundary=kare", "!",
                    "fdsink", "fd={}".format(fd),
                ]
            if gri_fd is not None:
                # Sıfır-CPU donanım çözülmüş ham 1280x720 GRAY8 kolu (bulanıklık kapısı + ham ArUco)
                komut += [
                    "c.", "!", "queue", "leaky=downstream", "max-size-buffers=1", "!",
                    "nvvidconv", "!", "video/x-raw,format=GRAY8,width={},height={}".format(HAM_GEN, HAM_YUK), "!",
                    "fdsink", "fd={}".format(gri_fd),
                ]
        return komut

    def _yayinla(self):
        borular = [os.pipe() for _ in range(self.seviye_sayisi)] if self.h264_destek else []
        h264_yaz = [y for _, y in borular]
        gri_boru = os.pipe() if (self.algilayici is not None and self.algilayici.etkin) else None
        gri_yaz = gri_boru[1] if gri_boru else None
        gec_fdler = tuple(h264_yaz) + ((gri_yaz,) if gri_yaz is not None else ())

        ek_bilgi = " + GRAY8" if gri_boru else ""
        log("kamera açılıyor", "(JPEG + H.264 x%d%s, %s çözücü)" % (
            len(borular), ek_bilgi, "donanım" if self.donanim_cozucu else "yazılım")
            if (borular or gri_boru) else "(JPEG)")

        p = subprocess.Popen(
            self._komut(h264_yaz, gri_yaz),
            stdout=subprocess.PIPE,
            stderr=subprocess.DEVNULL,
            bufsize=0,
            pass_fds=gec_fdler,
        )
        for seviye, (oku, yaz) in enumerate(borular):
            os.close(yaz)
            threading.Thread(target=self._h264_oku, args=(oku, seviye), daemon=True).start()
        if gri_boru:
            os.close(gri_boru[1])
            threading.Thread(target=self._gri_oku, args=(gri_boru[0],), daemon=True).start()

        akis = p.stdout
        sayac_bas, zaman_bas = 0, time.time()
        kare_geldi = False
        baslangic = self.son_h264 = self.son_jpeg = time.time()
        durdur = threading.Event()
        threading.Thread(target=self._bekci, args=(p, baslangic, bool(h264_yaz), durdur), daemon=True).start()
        try:
            while True:
                if self.izleyen == 0 and time.time() - self.son_izleyen > KAMERA_BOSTA_KAPAT:
                    break
                uzunluk = None
                while True:
                    satir = akis.readline()
                    if not satir:
                        return kare_geldi
                    satir = satir.strip()
                    if satir.lower().startswith(b"content-length:"):
                        uzunluk = int(satir.split(b":")[1])
                    elif not satir and uzunluk is not None:
                        break
                veri = b""
                while len(veri) < uzunluk:
                    parca = akis.read(uzunluk - len(veri))
                    if not parca:
                        return kare_geldi
                    veri += parca
                kare_geldi = True
                simdi_wall = time.time()
                simdi_mono = time.monotonic()
                motor = self.motor_al() if self.motor_al else (0, 0)
                self.son_jpeg = simdi_wall
                if self.kayit_kanca is not None:
                    self.kayit_kanca.kare(veri)
                with self.kosul:
                    self.kare = veri
                    self.sayac += 1
                    self.kare_zaman = simdi_mono
                    self.kare_motor = motor
                    self.kare_gecmisi.append((self.sayac, simdi_mono, motor))
                    self.durum = "aktif"
                    self.kosul.notify_all()
                sayac_bas += 1
                if simdi_wall - zaman_bas >= 2.0:
                    self.fps = sayac_bas / (simdi_wall - zaman_bas)
                    sayac_bas, zaman_bas = 0, simdi_wall
        finally:
            durdur.set()
            p.kill()
            p.wait()
            self.fps = 0.0
            log("kamera kapandı")
        return kare_geldi

    def _bekci(self, p, baslangic, h264_var, durdur):
        while not durdur.wait(1):
            if p.poll() is not None:
                return
            simdi = time.time()
            sebep = None
            jpeg_akiyor = self.son_jpeg > baslangic
            if simdi - self.son_jpeg > JPEG_BEKCI:
                self.fps = 0.0
                sebep = "JPEG kare gelmiyor (%d sn)" % JPEG_BEKCI
            elif not os.path.exists(self.aygit) or kamera_bul() != self.aygit:
                sebep = "kamera aygıtı değişti ya da kayboldu (%s)" % self.aygit
            elif h264_var and self.aboneler and simdi - max(self.son_h264, baslangic) > H264_BEKCI:
                if jpeg_akiyor and not self.h264_calisti and self.donanim_cozucu:
                    self.donanim_cozucu = False
                    sebep = "donanım JPEG çözücü kare vermedi; yazılım çözücüyle devam"
                elif jpeg_akiyor and not self.h264_calisti and self.seviye_sayisi > 1:
                    self.seviye_sayisi = 1
                    sebep = "çoklu H.264 kodlayıcı kare vermedi; tek kaliteyle devam"
                else:
                    sebep = "H.264 kolu kare vermiyor"
                    if jpeg_akiyor:
                        self.h264_takilma += 1
                        if self.h264_takilma >= 3 and not self.h264_calisti:
                            self.h264_destek = False
            if sebep:
                self.yeniden_nedeni = sebep
                log("kamera hattı yeniden başlatılıyor: " + sebep)
                p.kill()
                return

    def _h264_oku(self, fd, seviye):
        # Kare sınırı eskiden SONRAKİ karenin başından anlaşılıyordu: her kare 66 ms geç çıkıyordu.
        with os.fdopen(fd, "rb") as f:
            while True:
                uzunluk = None
                while True:
                    satir = f.readline()
                    if not satir:
                        return
                    satir = satir.strip()
                    if satir.lower().startswith(b"content-length:"):
                        uzunluk = int(satir.split(b":")[1])
                    elif not satir and uzunluk is not None:
                        break
                au = _tam_oku(f, uzunluk)
                if au is None:
                    return
                self.son_h264 = time.time()
                self.h264_takilma = 0
                self.h264_calisti = True
                anahtar = anahtar_kare_mi(au)
                kare_no, _, _ = self._kare_eslestir(time.monotonic() - KODLAMA_GECIKMESI)
                for a in list(self.aboneler):
                    a.ekle(au, anahtar, seviye, kare_no)

    def _gri_oku(self, fd):
        """Donanım çözülmüş ham 1280x720 GRAY8 kareleri okur ve Algilayici'ya verir."""
        with os.fdopen(fd, "rb", 0) as f:
            while True:
                ham = _tam_oku(f, HAM_GRI_BAYT)
                if ham is None:
                    return
                if self.algilayici is None or _np is None:
                    continue
                gri = _np.frombuffer(ham, dtype=_np.uint8).reshape(HAM_YUK, HAM_GEN)
                kare_no, kare_t, motor = self._kare_eslestir(time.monotonic() - COZME_GECIKMESI)
                try:
                    self.algilayici.kare_isle(gri, kare_no, kare_t, motor)
                except Exception as e:
                    log("Algılayıcı hatası:", repr(e))

    def sonraki_kare(self, son_sayac, sure=2.0):
        with self.kosul:
            self.kosul.wait_for(lambda: self.kare is not None and self.sayac != son_sayac, timeout=sure)
            return self.sayac, self.kare

    def kare_bilgisi(self):
        with self.kosul:
            return self.sayac, self.kare_zaman * 1000.0, self.kare_motor


# ---------------------------------------------------------------- sürücü ve sinyal

class Surucu:
    def __init__(self):
        self.kilit = threading.Lock()
        self.sahip = None
        self.son_hareket = 0.0

    def surus(self, baglanti, sol, sag, kaynak=""):
        simdi = time.time()
        with self.kilit:
            if self.sahip is not None and self.sahip is not baglanti and simdi - self.son_hareket < SURUCU_KILIDI:
                return False
            if sol or sag:
                self.sahip, self.son_hareket = baglanti, simdi
        return ARDUINO.gonder("M {} {}".format(sol, sag), kaynak)

    def ayrildi(self, baglanti, kaynak=""):
        with self.kilit:
            if self.sahip is baglanti:
                self.sahip = None
                ARDUINO.gonder("M 0 0", kaynak)


def wifi_sinyali():
    try:
        with open("/proc/net/wireless") as f:
            for satir in f:
                if satir.strip().startswith("wlan0:"):
                    return int(float(satir.split()[3].rstrip(".")))
    except (OSError, ValueError, IndexError):
        pass
    return None


def sicaklik():
    en = None
    for ad in ("CPU-therm", "GPU-therm"):
        for yol in glob.glob("/sys/devices/virtual/thermal/thermal_zone*"):
            try:
                with open(yol + "/type") as f:
                    if f.read().strip() != ad:
                        continue
                with open(yol + "/temp") as f:
                    t = int(f.read()) / 1000.0
                en = t if en is None else max(en, t)
            except (OSError, ValueError):
                pass
    return None if en is None else round(en, 1)


def _motor():
    d = ARDUINO.durum if time.time() - ARDUINO.son_durum_zamani < 1.0 else {}
    try:
        return int(d.get("sol", 0)), int(d.get("sag", 0))
    except (TypeError, ValueError):
        return 0, 0


def _kayit_bilgi_ek():
    d = {"kopru_mimari": "adim2_hafif"}
    if _teta is not None:
        d["kamera_egim"] = {"ileri": _teta.EGIM_ILERI, "yan": _teta.EGIM_YAN}
        d["kamera_yuksekligi_m"] = 0.18
    return d


ARDUINO = Arduino()
KAM = Kamera()
SURUCU = Surucu()
HAM_KAYIT = ham_kayit.HamKayit(
    kok=KAYIT_KOK,
    izle=KAM.izle,
    bilgi_ek=_kayit_bilgi_ek,
    log=log,
)
ALGILAYICI = Algilayici(kayit_kanca=HAM_KAYIT)
ARDUINO.kayit_kanca = HAM_KAYIT
KAM.motor_al = _motor
KAM.algilayici = ALGILAYICI
KAM.kayit_kanca = HAM_KAYIT


# Nabız: sürücü bağlıysa Arduino'ya 250 ms'de bir "N" gider.
NABIZ_ARALIGI = 0.25
NABIZ_SURESI = 1.2
SON_SURUCU_SESI = [0.0]


def surucu_duyuldu():
    SON_SURUCU_SESI[0] = time.time()


AG_SESLERI = {
    "bagli": [(784, 120), (0, 60), (1047, 220)],
    "kurulum": [(1175, 90), (0, 110), (1175, 90), (0, 110), (1175, 90)],
    "yok": [(660, 260), (0, 60), (440, 420)],
}


def ag_durumu():
    try:
        cikti = subprocess.run(
            ["nmcli", "-t", "-f", "TYPE,STATE,CONNECTION", "dev"],
            stdout=subprocess.PIPE,
            stderr=subprocess.DEVNULL,
            timeout=5,
        ).stdout.decode("utf-8", "replace")
    except Exception:
        return "yok", ""
    for satir in cikti.splitlines():
        p = satir.split(":", 2)
        if len(p) == 3 and p[0] == "wifi" and p[1] == "connected":
            return ("kurulum" if p[2].startswith("Kurulum") else "bagli"), p[2]
    return "yok", ""


def ag_sesi_dongusu():
    onceki = None
    while not ARDUINO.bagli:
        time.sleep(0.5)
    time.sleep(1.5)
    while True:
        durum_, ad = ag_durumu()
        if durum_ != onceki:
            log("Ağ durumu:", durum_, ad)
            for hz, sure_ms in AG_SESLERI[durum_]:
                if hz:
                    ARDUINO.gonder("B {} {}".format(hz, sure_ms))
                time.sleep(sure_ms / 1000.0 + 0.01)
            onceki = durum_
        time.sleep(4)


def nabiz_dongusu():
    alarm_verildi = False
    son_isi = 0.0
    while True:
        time.sleep(NABIZ_ARALIGI)
        if time.time() - son_isi > 5:
            son_isi = time.time()
            t = sicaklik()
            if t is not None and t >= ISI_ALARMI and not alarm_verildi:
                alarm_verildi = True
                log("Jetson ısındı:", t)
                ARDUINO.gonder("X 6")
            elif t is not None and t < ISI_ALARMI - 5:
                alarm_verildi = False
        if time.time() - SON_SURUCU_SESI[0] < NABIZ_SURESI:
            ARDUINO.gonder("N")


_durum_onbellek = [0.0, None]


def durum():
    simdi = time.time()
    if _durum_onbellek[1] is not None and simdi - _durum_onbellek[0] < 0.08:
        return dict(_durum_onbellek[1])
    taze = simdi - ARDUINO.son_durum_zamani < 1.0
    d = {
        "arduino": ARDUINO.bagli and taze,
        "motor": ARDUINO.durum if taze else None,
        "kamera": KAM.durum,
        "fps": round(KAM.fps, 1),
        "h264": KAM.h264_destek,
        "sinyal": wifi_sinyali(),
        "sicaklik": sicaklik(),
        "veri_kbps": KAM.veri_kbps,
        "kayit": HAM_KAYIT.aktif,
    }
    alg = ALGILAYICI.ozet()
    if alg is not None:
        d["algilama"] = alg
    elif ALGILAMA_HATASI:
        d["algilama_hatasi"] = ALGILAMA_HATASI
    _durum_onbellek[0], _durum_onbellek[1] = simdi, d
    return dict(d)


# ---------------------------------------------------------------- web sunucusu

class Sunucu(ThreadingMixIn, HTTPServer):
    daemon_threads = True
    allow_reuse_address = True


class Istek(BaseHTTPRequestHandler):
    protocol_version = "HTTP/1.1"

    def log_message(self, *a):
        pass

    def setup(self):
        super().setup()
        self.connection.setsockopt(socket.IPPROTO_TCP, socket.TCP_NODELAY, 1)

    def _yanit(self, govde, tur, kod=200):
        self.send_response(kod)
        self.send_header("Content-Type", tur)
        self.send_header("Cache-Control", "no-store")
        self.send_header("Content-Length", str(len(govde)))
        self.end_headers()
        self.wfile.write(govde)

    def _json(self, veri, kod=200):
        self._yanit(json.dumps(veri, ensure_ascii=False).encode("utf-8"), "application/json; charset=utf-8", kod)

    def _govde(self):
        uzunluk = int(self.headers.get("Content-Length") or 0)
        try:
            return json.loads(self.rfile.read(uzunluk).decode("utf-8") or "{}")
        except ValueError:
            return {}

    def do_GET(self):
        adres = urlsplit(self.path)
        if adres.path in ("/", "/index.html"):
            with open(SAYFA, "rb") as f:
                self._yanit(f.read(), "text/html; charset=utf-8")
        elif adres.path == "/kontrol":
            self._kontrol()
        elif adres.path == "/goruntu-h264":
            self._h264_akisi()
        elif adres.path == "/goruntu.mjpg":
            fps = float(parse_qs(adres.query).get("fps", [VARSAYILAN_FPS])[0])
            self._goruntu_akisi(max(1.0, min(fps, 30.0)))
        elif adres.path == "/kucuk.jpg":
            KAM.izle(+1)
            try:
                _, kare = KAM.sonraki_kare(-1, sure=8)
            finally:
                KAM.izle(-1)
            if kare:
                if _cv2 is not None and _np is not None:
                    g = _cv2.imdecode(_np.frombuffer(kare, _np.uint8), _cv2.IMREAD_REDUCED_COLOR_2)
                    ok, j = _cv2.imencode(".jpg", g, [_cv2.IMWRITE_JPEG_QUALITY, 65])
                    self._yanit(j.tobytes() if ok else kare, "image/jpeg")
                else:
                    self._yanit(kare, "image/jpeg")
            else:
                self._json({"hata": "Kamera görüntü vermiyor."}, 503)
        elif adres.path == "/kare.jpg":
            KAM.izle(+1)
            try:
                _, kare = KAM.sonraki_kare(-1, sure=8)
            finally:
                KAM.izle(-1)
            if kare:
                self._yanit(kare, "image/jpeg")
            else:
                self._json({"hata": "Kamera görüntü vermiyor."}, 503)
        elif adres.path == "/api/durum":
            self._json(durum())
        elif adres.path == "/api/kayit/durum":
            self._json(HAM_KAYIT.durum())
        elif adres.path in ("/api/ev", "/api/ev/zemin"):
            dosya = EV_DOSYASI if adres.path == "/api/ev" else ZEMIN_DOSYASI
            try:
                with open(dosya, "rb") as f:
                    self._yanit(f.read(), "application/json; charset=utf-8")
            except OSError:
                self._json({"hata": "ev yok"}, 404)
        elif adres.path == "/api/kamera-ayari":
            try:
                with open(KAMERA_AYARI) as f:
                    d = json.load(f)
            except (OSError, ValueError):
                d = {}
            if _teta is not None and isinstance(d, dict):
                d["duz_ileri"], d["duz_yan"] = _teta.EGIM_ILERI, _teta.EGIM_YAN
            self._json(d)
        else:
            self.send_error(404)

    # -- sürüş ve durum (WebSocket)
    def _kontrol(self):
        ws = websoket.el_sikis(self)
        if not ws:
            return
        baglanti = object()
        suzgec = GecikmeSuzgeci("(sayfa)")

        def durum_gonder():
            try:
                while ws.acik:
                    d = durum()
                    d.update(t="durum", atilan=suzgec.atilan)
                    ws.metin(json.dumps(d))
                    time.sleep(DURUM_ARALIGI)
            except websoket.Kapandi:
                pass

        threading.Thread(target=durum_gonder, daemon=True).start()
        try:
            while True:
                tur, metin = ws.oku()
                if tur != websoket.METIN:
                    continue
                try:
                    m = json.loads(metin)
                    self._mesaj(ws, baglanti, m, suzgec)
                except (ValueError, TypeError, KeyError):
                    continue
        except websoket.Kapandi:
            pass
        finally:
            ws.acik = False
            SURUCU.ayrildi(baglanti, "ws")

    def _mesaj(self, ws, baglanti, m, suzgec):
        surucu_duyuldu()
        t = m.get("t")
        if t == "ping":
            ws.metin(json.dumps({"t": "pong", "z": m.get("z")}))
        elif t == "surus":
            sol = max(-255, min(255, int(m.get("sol", 0))))
            sag = max(-255, min(255, int(m.get("sag", 0))))
            if "z" in m:
                if suzgec.bayat_mi(ms() - float(m["z"]), bool(sol or sag)):
                    SURUCU.surus(baglanti, 0, 0, "ws")
                    return
            SURUCU.surus(baglanti, sol, sag, "ws")
        elif t == "led":
            ARDUINO.gonder("L {}".format(1 if m.get("acik") else 0), "ws")
        elif t == "selektor":
            ARDUINO.gonder("F", "ws")
        elif t == "dortlu":
            ARDUINO.gonder("H {}".format(1 if m.get("acik") else 0), "ws")
        elif t == "korna":
            ARDUINO.gonder("K {}".format(max(50, min(1000, int(m.get("ms", 250))))), "ws")
        elif t == "melodi":
            ARDUINO.gonder("C {}".format(int(m.get("no", 0))), "ws")
        elif t == "motor_sesi":
            ARDUINO.gonder("E {}".format(1 if m.get("acik") else 0), "ws")
        elif t == "geri_bip":
            ARDUINO.gonder("V {}".format(1 if m.get("acik") else 0), "ws")

    # -- görüntü
    def _h264_akisi(self):
        ws = websoket.el_sikis(self)
        if not ws:
            return
        self.connection.setsockopt(socket.SOL_SOCKET, socket.SO_SNDBUF, AKIS_TAMPONU)
        try:
            self.connection.setsockopt(socket.IPPROTO_TCP, TCP_NOTSENT_LOWAT, GONDERILMEMIS_SINIR)
        except OSError:
            pass
        sorgu = parse_qs(urlsplit(self.path).query)
        ad = sorgu.get("akis", sorgu.get("kalite", [""]))[0]
        sira = AKIS_ADLARI.index(ad) if ad in AKIS_ADLARI else None
        if sira is not None and sira >= KAM.seviye_sayisi:
            sira = None
        abone = H264Abone(KAM.seviye_sayisi, sira)
        sayac_iste = sorgu.get("sayac", ["0"])[0] == "1"
        ip = self.client_address[0]
        KAM.aboneler.add(abone)
        KAM.izle(+1)
        threading.Thread(target=self._oku_istek, args=(ws, abone), daemon=True).start()
        try:
            while ws.acik:
                oge = abone.al(1.0)
                if not oge:
                    continue
                au, anahtar, kare_no = oge
                KAM.izleyici_kbps[(ip, id(abone))] = H264_AKISLAR[abone.seviye][1] // 1000
                bas = (1 if anahtar else 0) | (abone.seviye << 1)
                if sayac_iste:
                    ws.ikili(bytes([bas | 0x80]) + struct.pack("<I", max(0, kare_no) & 0xFFFFFFFF) + au)
                else:
                    ws.ikili(bytes([bas]) + au)
                KAM.gonderilen += len(au)
        except websoket.Kapandi:
            pass
        finally:
            ws.acik = False
            KAM.aboneler.discard(abone)
            KAM.izleyici_kbps.pop((ip, id(abone)), None)
            KAM.izle(-1)

    @staticmethod
    def _oku_istek(ws, abone):
        try:
            while True:
                tur, veri = ws.oku()
                if tur == websoket.METIN:
                    try:
                        ad = json.loads(veri).get("akis")
                    except (ValueError, AttributeError):
                        continue
                    if ad in AKIS_ADLARI and AKIS_ADLARI.index(ad) < KAM.seviye_sayisi:
                        abone.iste(AKIS_ADLARI.index(ad))
        except websoket.Kapandi:
            ws.acik = False

    def _goruntu_akisi(self, fps):
        self.connection.setsockopt(socket.SOL_SOCKET, socket.SO_SNDBUF, AKIS_TAMPONU)
        self.close_connection = True
        self.send_response(200)
        self.send_header("Content-Type", "multipart/x-mixed-replace; boundary=kare")
        self.send_header("Cache-Control", "no-store")
        self.end_headers()
        KAM.izle(+1)
        sayac, aralik, son = -1, 1.0 / fps, 0.0
        try:
            while True:
                bekle = aralik - (time.time() - son)
                if bekle > 0:
                    time.sleep(bekle)
                sayac, kare = KAM.sonraki_kare(sayac)
                if not kare:
                    continue
                no, zaman_ms, km = KAM.kare_bilgisi()
                if no != sayac:
                    zaman_ms, km = 0.0, (0, 0)
                son = time.time()
                self.wfile.write(
                    b"--kare\r\nContent-Type: image/jpeg\r\nX-Kare: " + str(sayac).encode() +
                    b"\r\nX-Zaman: " + ("%.1f" % zaman_ms).encode() +
                    b"\r\nX-Motor: " + ("%d,%d" % km).encode() +
                    b"\r\nContent-Length: " + str(len(kare)).encode() + b"\r\n\r\n" + kare + b"\r\n"
                )
                KAM.gonderilen += len(kare)
        except (BrokenPipeError, ConnectionResetError, OSError):
            pass
        finally:
            KAM.izle(-1)

    def do_POST(self):
        yol = urlsplit(self.path).path
        veri = self._govde()
        if yol == "/api/dur":
            self._json({"tamam": ARDUINO.gonder("S", "http")})
        elif yol == "/api/efekt":
            self._json({"tamam": ARDUINO.gonder("X {}".format(int(veri.get("no", 0))), "http")})
        elif yol == "/api/kayit/baslat":
            try:
                self._json(HAM_KAYIT.baslat(ad=veri.get("ad"), sure=veri.get("sure")))
            except ham_kayit.KayitHatasi as e:
                self._json({"hata": str(e)}, 400)
        elif yol == "/api/kayit/durdur":
            self._json(HAM_KAYIT.durdur("elle"))
        elif yol == "/api/ev":
            ev, zemin = veri.get("ev"), veri.get("zemin")
            if not isinstance(ev, dict) or not isinstance(ev.get("isaretler"), list):
                self._json({"hata": "ev.json gerekli"}, 400)
                return
            with open(EV_DOSYASI, "w") as f:
                json.dump(ev, f)
            if isinstance(zemin, dict):
                with open(ZEMIN_DOSYASI, "w") as f:
                    json.dump(zemin, f)
            log("Ev haritası kaydedildi:", ev.get("ad"), len(ev.get("isaretler")), "işaret")
            self._json({"tamam": True})
        elif yol == "/api/kamera-ayari":
            os.makedirs(os.path.dirname(KAMERA_AYARI), exist_ok=True)
            with open(KAMERA_AYARI, "w") as f:
                json.dump(veri, f)
            self._json({"tamam": True})
        else:
            self.send_error(404)


class UdpKanal:
    """Unity uygulamasının UDP 8081 sürüş ve hafif algılama telemetri kanalı."""

    DURUMLAR = (("led", "L"), ("dortlu", "H"), ("motor_sesi", "E"), ("geri_bip", "V"), ("efekt", "Z"))

    def __init__(self):
        self.soket = socket.socket(socket.AF_INET, socket.SOCK_DGRAM)
        self.soket.setsockopt(socket.SOL_SOCKET, socket.SO_REUSEADDR, 1)
        self.soket.bind(("0.0.0.0", UDP_PORT))
        try:
            self.soket.setsockopt(socket.IPPROTO_IP, socket.IP_TOS, 0xB8)
        except OSError:
            pass
        self.istemciler = {}
        threading.Thread(target=self._dongu, daemon=True).start()
        threading.Thread(target=self._bekci, daemon=True).start()

    def _cevap(self, adres, veri):
        try:
            self.soket.sendto(json.dumps(veri).encode(), adres)
        except OSError:
            pass

    def _dongu(self):
        while True:
            try:
                paket, adres = self.soket.recvfrom(2048)
                m = json.loads(paket.decode())
            except (OSError, ValueError, UnicodeDecodeError):
                continue
            t = m.get("t") if isinstance(m, dict) else None
            try:
                if t == "bul":
                    self._cevap(adres, {"t": "robot", "ad": socket.gethostname(), "port": PORT})
                elif t == "d":
                    self._durum_paketi(adres, m)
                elif t == "ev":
                    yeni = m.get("isaretler")
                    if isinstance(yeni, list):
                        try:
                            with open(EV_DOSYASI, "w") as f:
                                json.dump({"isaretler": yeni}, f)
                        except OSError:
                            pass
            except (ValueError, TypeError):
                continue
            except Exception as e:
                log("UDP paket hatası:", repr(e))

    def _durum_paketi(self, adres, m):
        surucu_duyuldu()
        simdi = time.time()
        ist = self.istemciler.get(adres)
        n = int(m.get("n", 0))
        if ist is None or simdi - ist["son"] > UDP_ISTEMCI_ZAMAN_ASIMI or n < ist["n"] - 1000:
            if ist:
                SURUCU.ayrildi(ist["baglanti"], "udp")
            ist = {
                "baglanti": object(),
                "n": n - 1,
                "onceki": None,
                "korna": 0.0,
                "suzgec": GecikmeSuzgeci(adres[0]),
                "paket": 0,
                "istenen": (0, 0),
                "rapor_zamani": simdi,
                "rapor_paket": 0,
                "rapor_atilan": 0,
            }
            self.istemciler[adres] = ist
            log("UDP istemci:", adres[0])
        ist["son"] = simdi
        taze = n > ist["n"]
        if taze:
            ist["n"] = n

        sol = max(-255, min(255, int(m.get("sol", 0))))
        sag = max(-255, min(255, int(m.get("sag", 0))))
        ist["paket"] += 1
        if "z" in m and ist["suzgec"].bayat_mi(ms() - float(m["z"]), bool(sol or sag), simdi):
            taze = False
        elif taze:
            ist["istenen"] = (sol, sag)
        if taze:
            SURUCU.surus(ist["baglanti"], sol, sag, "udp")
        elif sol or sag:
            SURUCU.surus(ist["baglanti"], 0, 0, "udp")

        onceki = ist["onceki"]
        if taze and onceki is None and "efekt" in m:
            ARDUINO.gonder("Z {}".format(1 if m["efekt"] else 0), "udp")
        if taze and onceki is not None:
            for alan, harf in self.DURUMLAR:
                if alan in m and m[alan] != onceki.get(alan):
                    ARDUINO.gonder("{} {}".format(harf, 1 if m[alan] else 0), "udp")
            if m.get("fs") != onceki.get("fs"):
                ARDUINO.gonder("F", "udp")
            if m.get("mi") != onceki.get("mi"):
                ARDUINO.gonder("C {}".format(int(m.get("mn", 0))), "udp")
            if m.get("ef") != onceki.get("ef"):
                ARDUINO.gonder("X {}".format(int(m.get("en", 0))), "udp")
            if not m.get("k") and onceki.get("k"):
                ARDUINO.gonder("K 1", "udp")
        if taze and m.get("k") and simdi - ist["korna"] > KORNA_YENILEME:
            ist["korna"] = simdi
            ARDUINO.gonder("K 250 {}".format(max(0, min(15, int(m.get("ks", 0))))), "udp")
        if taze:
            ist["onceki"] = m

        d = durum()
        d.update(
            t="s",
            n=n,
            z=m.get("z"),
            atilan=ist["suzgec"].atilan,
            hedef_kbps=sum(v for (i, _), v in list(KAM.izleyici_kbps.items()) if i == adres[0]),
        )
        self._cevap(adres, d)

    def _bekci(self):
        while True:
            time.sleep(0.2)
            simdi = time.time()
            for adres, ist in list(self.istemciler.items()):
                if simdi - ist["son"] > UDP_ISTEMCI_ZAMAN_ASIMI:
                    SURUCU.ayrildi(ist["baglanti"], "udp")
                    del self.istemciler[adres]
                    log("UDP istemci gitti: %s (son paket %.1f sn önce)" % (adres[0], simdi - ist["son"]))
                elif simdi - ist["rapor_zamani"] >= UDP_RAPOR_ARALIGI:
                    self._rapor(adres, ist, simdi)

    def _rapor(self, adres, ist, simdi):
        try:
            sz = ist["suzgec"]
            motor = ARDUINO.durum if simdi - ARDUINO.son_durum_zamani < 1.0 else {}
            sinyal = wifi_sinyali()
            isi = sicaklik()
            log("UDP %s: %d paket, %d atılan, gecikme +%d ms, istenen %d/%d, motor %s/%s, görüntü %d kbit/s, sinyal %s, %s" % (
                adres[0], ist["paket"] - ist["rapor_paket"], sz.atilan - ist["rapor_atilan"], sz.gecikme(),
                ist["istenen"][0], ist["istenen"][1], motor.get("sol", "?"), motor.get("sag", "?"), KAM.veri_kbps,
                "?" if sinyal is None else "%d dBm" % sinyal, "?" if isi is None else "%d°C" % isi))
        except Exception as e:
            log("UDP rapor hatası:", repr(e))
        ist["rapor_zamani"] = simdi
        ist["rapor_paket"] = ist["paket"]
        ist["rapor_atilan"] = ist["suzgec"].atilan


def main():
    threading.Thread(target=nabiz_dongusu, daemon=True).start()
    threading.Thread(target=ag_sesi_dongusu, daemon=True).start()
    log("Hafif algılama (bulanıklık + ham ArUco):", "hazır" if ALGILAYICI.etkin else "kapalı (" + str(ALGILAMA_HATASI) + ")")
    UdpKanal()
    log("Sürüş köprüsü hazır (Adım 2 hafif), port", PORT, "UDP", UDP_PORT)
    Sunucu(("0.0.0.0", PORT), Istek).serve_forever()


if __name__ == "__main__":
    main()
