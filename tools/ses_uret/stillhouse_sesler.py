"""Stillhouse prosedürel ses efektleri ve ambiyans üreticisi (44.1 kHz, 16-bit PCM WAV).

1970'ler/80'ler analog saha robotu estetiğine uygun 21 özgün ses üretir:
- Robot & arayüz: far_ac, far_kapat, vites_degis, agir_cekim_gir, agir_cekim_cik,
  cember_sec, defter_sayfa, fotograf_deklansor
- Alet & sensör: tilsim_ugultu (döngü), termometre_soguk_uyari, diyapazon_tini,
  tuz_dokme, mum_sonme, termos_kapak, yakalama_basarili
- Yaratık & atmosfer: ortam_stillhouse_dongu (döngü), karakoncolos_nefes,
  dullahan_nal_uzak, elektrik_parazit_dongu (döngü), hasar_carpisma, tasma_uyari

Kullanım:
  tools/gorsel_pilot/.venv/bin/python tools/ses_uret/stillhouse_sesler.py
"""
import math
import os
import wave

import numpy as np
from scipy.signal import butter, fftconvolve, sosfilt

SR = 44100
BURA = os.path.dirname(os.path.abspath(__file__))
KOK = os.path.abspath(os.path.join(BURA, "..", ".."))
CIKTI_DIR = os.path.join(KOK, "unity/Assets/_Project/Audio/Stillhouse")
OZET_PNG = os.environ.get("SES_OZET_PNG", "")


# --- Temel DSP yardımcıları ---

def zaman(sure):
    return np.arange(int(round(sure * SR)), dtype=np.float64) / SR


def bandpass(x, lo, hi, order=3):
    sos = butter(order, [lo / (SR * 0.5), hi / (SR * 0.5)], btype="band", output="sos")
    return sosfilt(sos, x)


def lowpass(x, fc, order=3):
    sos = butter(order, fc / (SR * 0.5), btype="low", output="sos")
    return sosfilt(sos, x)


def highpass(x, fc, order=3):
    sos = butter(order, fc / (SR * 0.5), btype="high", output="sos")
    return sosfilt(sos, x)


def karanlik_yanki(x, sure=0.95, karisim=0.28, parlaklik=2400.0, tohum=11):
    """Soğuk depo/oda yankısı (filtrelenmiş üstel gürültü IR konvolüsyonu)."""
    rng = np.random.default_rng(tohum)
    n_ir = int(sure * SR)
    t = np.arange(n_ir, dtype=np.float64) / SR
    ir = rng.standard_normal(n_ir) * np.exp(-t * (5.2 / sure))
    # Erken oda yansımaları
    for gecikme, kazanc in ((0.011, 0.55), (0.024, 0.38), (0.043, 0.25), (0.068, 0.16)):
        idx = int(gecikme * SR)
        if idx < n_ir:
            ir[idx] += kazanc
    ir = lowpass(ir, parlaklik, order=2)
    ir /= max(np.sqrt(np.sum(ir * ir)), 1e-9)
    wet = fftconvolve(x, ir, mode="full")[: len(x)]
    return (1.0 - karisim) * x + karisim * wet


def yumusak_uc(x, giris_ms=3.0, cikis_ms=10.0):
    y = x.copy()
    ng = min(int(giris_ms * SR / 1000.0), len(y) // 4)
    nc = min(int(cikis_ms * SR / 1000.0), len(y) // 3)
    if ng > 1:
        y[:ng] *= 0.5 * (1.0 - np.cos(np.pi * np.arange(ng) / ng))
    if nc > 1:
        y[-nc:] *= 0.5 * (1.0 + np.cos(np.pi * np.arange(nc) / nc))
    return y


def dongu_yap(x, ortusme_sn=0.75):
    """Uzun sinyalden başı-sonu dikişsiz eşleşen (seamless) döngü keser."""
    n_ov = int(ortusme_sn * SR)
    govde = x[:-n_ov].copy()
    kuyruk = x[-n_ov:]
    w = 0.5 * (1.0 - np.cos(np.pi * np.arange(n_ov) / n_ov))  # 0 -> 1
    govde[:n_ov] = govde[:n_ov] * w + kuyruk * (1.0 - w)
    return govde


def normalize_dbfs(x, hedef_db=-2.5):
    y = x - np.mean(x)
    # Yumuşak analog doygunluk (sert kırpmayı önler)
    peak = np.max(np.abs(y))
    if peak < 1e-9:
        return y
    y = np.tanh(y / peak * 1.12) / np.tanh(1.12)
    hedef = 10.0 ** (hedef_db / 20.0)
    return y * (hedef / max(np.max(np.abs(y)), 1e-9))


def wav_yaz(yol, x):
    os.makedirs(os.path.dirname(yol), exist_ok=True)
    pcm = np.clip(np.round(x * 32767.0), -32768, 32767).astype(np.int16)
    with wave.open(yol, "wb") as wf:
        wf.setnchannels(1)
        wf.setsampwidth(2)
        wf.setframerate(SR)
        wf.writeframes(pcm.tobytes())


def formant_filtre(x, frekanslar, genislikler, kazancs=None):
    """İnsan/yaratık ses yolu formant filtresi (organik hırıltı, fısıltı, uluma, koro)."""
    if kazancs is None:
        kazancs = [1.0] * len(frekanslar)
    y = np.zeros_like(x)
    for f, bw, g in zip(frekanslar, genislikler, kazancs):
        lo = max(35.0, f - bw * 0.5)
        hi = min(SR * 0.46, f + bw * 0.5)
        if hi > lo + 10.0:
            y += g * bandpass(x, lo, hi, order=2)
    return y


def girtlak_darbe(faz, parlaklik=6):
    """Zengin harmonikli gırtlak ses teli dalgası (sinüsten çok daha organik)."""
    y = np.zeros_like(faz)
    for k in range(1, parlaklik + 1):
        y += (1.0 / (k ** 1.15)) * np.sin(faz * k + k * 0.27)
    return y


def ters_yanki(x, sure=0.45, karisim=0.35, parlaklik=2600.0, tohum=99):
    """Korku sineması ters yankı (sesten önce karanlıktan yaklaşan fısıltı/emme hissi)."""
    ters = karanlik_yanki(x[::-1], sure=sure, karisim=1.0, parlaklik=parlaklik, tohum=tohum)[::-1]
    return x + karisim * ters


def modal_vurus(t, frekanslar, sonumler, genlikler, fazlar=None):
    y = np.zeros_like(t)
    if fazlar is None:
        fazlar = [0.0] * len(frekanslar)
    for f, s, g, p in zip(frekanslar, sonumler, genlikler, fazlar):
        y += g * np.sin(2.0 * np.pi * f * t + p) * np.exp(-s * t)
    return y


# --- A. ROBOT & ARAYÜZ SESLERİ ---

def far_ac():
    """Sert mekanik mandal tıkı + kısa röle / tungsten ısınma uğultusu."""
    rng = np.random.default_rng(101)
    t = zaman(0.28)
    # 1) İlk yay teması (0.003s) ve ana metal mandal oturuşu (0.022s)
    tik1 = bandpass(rng.standard_normal(len(t)), 1400, 4800) * np.exp(-np.maximum(t - 0.003, 0) * 190.0) * (t >= 0.003)
    tik2 = bandpass(rng.standard_normal(len(t)), 850, 3400) * np.exp(-np.maximum(t - 0.022, 0) * 120.0) * (t >= 0.022)
    govde = modal_vurus(np.maximum(t - 0.022, 0), [410, 1180, 2620], [55, 90, 140], [0.45, 0.35, 0.22]) * (t >= 0.022)
    # 2) Hafif analog far röle uğultusu (100 Hz + 200 Hz)
    ugultu = (0.14 * np.sin(2 * np.pi * 100 * t) + 0.06 * np.sin(2 * np.pi * 200 * t)) * (
        1.0 - np.exp(-np.maximum(t - 0.025, 0) * 40.0)
    ) * np.exp(-np.maximum(t - 0.025, 0) * 9.5) * (t >= 0.025)
    y = 0.65 * tik1 + 1.15 * tik2 + 0.55 * govde + ugultu
    return normalize_dbfs(yumusak_uc(y, 1.5, 25.0), -2.5)


def far_kapat():
    """Daha tok, aşağı inen mekanik kapatma mandalı."""
    rng = np.random.default_rng(102)
    t = zaman(0.22)
    tik1 = bandpass(rng.standard_normal(len(t)), 700, 2600) * np.exp(-np.maximum(t - 0.004, 0) * 145.0) * (t >= 0.004)
    tik2 = bandpass(rng.standard_normal(len(t)), 450, 1700) * np.exp(-np.maximum(t - 0.019, 0) * 110.0) * (t >= 0.019)
    govde = modal_vurus(np.maximum(t - 0.019, 0), [290, 790, 1850], [65, 105, 160], [0.55, 0.30, 0.16]) * (t >= 0.019)
    y = 0.70 * tik1 + 1.05 * tik2 + 0.55 * govde
    return normalize_dbfs(yumusak_uc(y, 1.5, 20.0), -3.0)


def vites_degis():
    """Küçük metal dişli / kademe tıkırtısı."""
    rng = np.random.default_rng(103)
    t = zaman(0.18)
    tik = bandpass(rng.standard_normal(len(t)), 900, 3200) * np.exp(-np.maximum(t - 0.006, 0) * 140.0) * (t >= 0.006)
    disli = modal_vurus(np.maximum(t - 0.006, 0), [520, 1340, 2950], [70, 110, 180], [0.45, 0.32, 0.18]) * (t >= 0.006)
    ikinci = modal_vurus(np.maximum(t - 0.042, 0), [680, 1710], [85, 130], [0.30, 0.22]) * (t >= 0.042)
    return normalize_dbfs(yumusak_uc(0.8 * tik + 0.65 * disli + 0.55 * ikinci, 1.5, 18.0), -3.5)


def agir_cekim_gir():
    """ALETLER basılı tutulunca zamanın yavaşlaması: aşağı kayan bas + teyp yavaşlama hissi."""
    rng = np.random.default_rng(104)
    t = zaman(0.56)
    # 210 Hz -> 48 Hz üstel frekans düşüşü
    f_t = 48.0 + 162.0 * np.exp(-t * 6.5)
    faz = 2.0 * np.pi * np.cumsum(f_t) / SR
    bas = (0.70 * np.sin(faz) + 0.28 * np.sin(faz * 2.0 + 0.4)) * np.exp(-t * 3.8)
    # Nefes gibi kapanan düşük geçiren hava akışı
    hava = lowpass(rng.standard_normal(len(t)), 650.0, order=2) * np.sin(np.pi * np.clip(t / 0.52, 0, 1)) ** 1.4
    hava *= np.exp(-t * 2.8)
    y = bas + 0.32 * hava
    return normalize_dbfs(yumusak_uc(y, 6.0, 45.0), -3.0)


def agir_cekim_cik():
    """ALETLER bırakılınca normal zamana dönüş: temiz yukarı toparlanma."""
    rng = np.random.default_rng(105)
    t = zaman(0.42)
    f_t = 58.0 + 175.0 * (1.0 - np.exp(-t * 7.2))
    faz = 2.0 * np.pi * np.cumsum(f_t) / SR
    env = np.sin(np.pi * np.clip(t / 0.39, 0, 1)) ** 1.25
    govde = (0.65 * np.sin(faz) + 0.25 * np.sin(faz * 2.0)) * env
    hava = bandpass(rng.standard_normal(len(t)), 300, 1800) * env * 0.24
    # Sonunda zarif kilit tıkı
    kilit = modal_vurus(np.maximum(t - 0.28, 0), [820, 1640], [55, 85], [0.28, 0.16]) * (t >= 0.28)
    return normalize_dbfs(yumusak_uc(govde + hava + kilit, 5.0, 35.0), -3.5)


def cember_sec():
    """Çemberde dilim değiştirirken tok ahşap/pirinç tık sesi."""
    t = zaman(0.14)
    y = modal_vurus(t, [640, 1490, 2860], [62, 115, 195], [0.55, 0.30, 0.14])
    return normalize_dbfs(yumusak_uc(y, 1.0, 15.0), -4.0)


def defter_sayfa():
    """Kâğıt sayfa çevirme: iki aşamalı hışırtılı bant geçiren gürültü."""
    rng = np.random.default_rng(106)
    t = zaman(0.42)
    n1 = bandpass(rng.standard_normal(len(t)), 1100, 5200, order=2)
    n2 = bandpass(rng.standard_normal(len(t)), 2200, 7600, order=2)
    e1 = np.exp(-((t - 0.11) / 0.055) ** 2)
    e2 = np.exp(-((t - 0.24) / 0.075) ** 2) * 0.72
    y = n1 * (0.75 * e1 + 0.55 * e2) + n2 * (0.45 * e1 + 0.30 * e2)
    return normalize_dbfs(yumusak_uc(y, 5.0, 35.0), -4.5)


def fotograf_deklansor():
    """Eski mekanik fotoğraf makinesi deklanşörü + çok hafif flaş kapasitör sesi."""
    rng = np.random.default_rng(107)
    t = zaman(0.55)
    # Ayna kalkışı (0.008s) + perde kapanışı (0.068s)
    k1 = bandpass(rng.standard_normal(len(t)), 1200, 5800) * np.exp(-np.maximum(t - 0.008, 0) * 165.0) * (t >= 0.008)
    k2 = bandpass(rng.standard_normal(len(t)), 900, 4200) * np.exp(-np.maximum(t - 0.068, 0) * 130.0) * (t >= 0.068)
    yay = modal_vurus(np.maximum(t - 0.068, 0), [480, 1320, 3150], [50, 95, 150], [0.35, 0.28, 0.18]) * (t >= 0.068)
    # Flaş dolumu (çok hafif, rahatsız etmeyen yükselen tiz ton)
    f_fl = 1400.0 + 1900.0 * (1.0 - np.exp(-np.maximum(t - 0.11, 0) * 3.8))
    fl = np.sin(2.0 * np.pi * np.cumsum(f_fl) / SR) * 0.045 * np.exp(-np.maximum(t - 0.11, 0) * 5.0) * (t >= 0.11)
    y = 0.95 * k1 + 1.10 * k2 + 0.55 * yay + fl
    return normalize_dbfs(yumusak_uc(y, 1.5, 40.0), -2.5)


# --- B. ALET & SENSÖR SESLERİ ---

def tilsim_ugultu():
    """Dikişsiz 4 saniyelik pirinç tılsım rezonansı (yaratığa yaklaşınca artar)."""
    sure = 4.0
    t = zaman(sure)
    # Tam periyodik frekanslar (4 saniyeye tam bölünür -> 0 dikiş!)
    # 132 Hz, 198 Hz (beşli), 264.5 Hz hafif vuruntu, 396 Hz pirinç üst tonu
    nabiz = 0.72 + 0.28 * np.sin(2.0 * np.pi * 0.75 * t)
    y = (
        0.52 * np.sin(2.0 * np.pi * 132.0 * t)
        + 0.28 * np.sin(2.0 * np.pi * 198.0 * t + 0.5)
        + 0.16 * np.sin(2.0 * np.pi * 264.25 * t + 1.1)
        + 0.09 * np.sin(2.0 * np.pi * 396.0 * t + 0.2)
    ) * nabiz
    # Çok hafif sıcak analog üfleme katmanı
    rng = np.random.default_rng(201)
    uzun = bandpass(rng.standard_normal(int((sure + 0.8) * SR)), 260, 780, order=2)
    hava = dongu_yap(uzun, 0.8) * 0.06
    return normalize_dbfs(y + hava, -11.0)


def termometre_soguk_uyari():
    """Sıcaklık 8°C altına inince hafif elektronik çift tık + buzlu çınlama."""
    t = zaman(0.45)
    b1 = modal_vurus(np.maximum(t - 0.01, 0), [1760, 3520], [28, 55], [0.55, 0.22]) * (t >= 0.01)
    b2 = modal_vurus(np.maximum(t - 0.14, 0), [1320, 2640], [22, 44], [0.62, 0.24]) * (t >= 0.14)
    y = karanlik_yanki(b1 + b2, sure=0.35, karisim=0.22, parlaklik=4200, tohum=202)
    return normalize_dbfs(yumusak_uc(y, 1.5, 35.0), -4.0)


def diyapazon_tini():
    """Gerçekçi diyapazon vuruşu: başta metalik tık, sonra saf 440 Hz şarkıyan tını."""
    t = zaman(2.6)
    # Ana mod (440 Hz, uzun sönüm) + diyapazonun karakteristik 6.27x tiz overtone'u (2759 Hz, hızlı sönüm)
    ana = 0.78 * np.sin(2.0 * np.pi * 440.0 * t) * np.exp(-t * 1.15)
    tiz = 0.34 * np.sin(2.0 * np.pi * 2759.0 * t + 0.4) * np.exp(-t * 9.5)
    ikinci = 0.12 * np.sin(2.0 * np.pi * 880.0 * t + 0.8) * np.exp(-t * 3.8)
    # Vuruş anındaki küçük metal tıkı
    rng = np.random.default_rng(203)
    vurus = bandpass(rng.standard_normal(len(t)), 1800, 6500) * np.exp(-t * 140.0) * 0.42
    # Hafif döner tremolo (diyapazonu havada sallama etkisi)
    trem = 0.90 + 0.10 * np.sin(2.0 * np.pi * 3.2 * t)
    y = (ana + ikinci) * trem + tiz + vurus
    return normalize_dbfs(yumusak_uc(y, 1.5, 80.0), -3.0)


def tuz_dokme():
    """Sert zemine dökülen ince tuz tanecikleri (granüler yüksek frekans taneleri)."""
    rng = np.random.default_rng(204)
    t = zaman(0.92)
    y = np.zeros_like(t)
    # 180 küçük tuz tanesi düşüşü (0.04s .. 0.78s arasında yoğunlaşıp azalır)
    merkezler = rng.beta(2.0, 2.6, size=185) * 0.74 + 0.03
    for m in merkezler:
        i0 = int(m * SR)
        uz = min(int(0.008 * SR), len(t) - i0)
        if uz <= 4:
            continue
        dt = np.arange(uz) / SR
        f = rng.uniform(3400, 8800)
        g = rng.uniform(0.15, 0.85)
        y[i0 : i0 + uz] += g * np.sin(2.0 * np.pi * f * dt) * np.exp(-dt * 420.0)
    # Arka planda ince dökülme hışırtısı
    kum = highpass(rng.standard_normal(len(t)), 3200, order=2)
    env = np.sin(np.pi * np.clip((t - 0.03) / 0.78, 0, 1)) ** 1.3 * (t >= 0.03) * (t <= 0.81)
    y = y + 0.25 * kum * env
    return normalize_dbfs(yumusak_uc(y, 4.0, 45.0), -4.0)


def mum_sonme():
    """Keskin soğuk üfleme + ıslak fitil cızırtısı + ürpertici soğuk esinti kuyruğu."""
    rng = np.random.default_rng(205)
    t = zaman(0.85)
    uf = bandpass(rng.standard_normal(len(t)), 240, 1550, order=2) * np.exp(-((t - 0.14) / 0.085) ** 2)
    alt = lowpass(rng.standard_normal(len(t)), 220, order=2) * np.exp(-((t - 0.13) / 0.07) ** 2) * 0.65
    ciz = highpass(rng.standard_normal(len(t)), 4400, order=2) * np.exp(-np.maximum(t - 0.20, 0) * 9.5) * (t >= 0.20)
    soguk = formant_filtre(rng.standard_normal(len(t)), [620, 1480, 2900], [180, 320, 600], [0.45, 0.35, 0.25])
    soguk *= np.exp(-((t - 0.34) / 0.18) ** 2) * 0.32
    y = karanlik_yanki(0.95 * uf + alt + 0.30 * ciz + soguk, sure=0.55, karisim=0.22, parlaklik=3000, tohum=205)
    return normalize_dbfs(yumusak_uc(y, 4.0, 55.0), -3.0)


def termos_kapak():
    """Vakumlu termos çekişi + tok metal kapak kapanışı."""
    rng = np.random.default_rng(206)
    t = zaman(0.75)
    # Vakumlu hava çekişi (0.02..0.44s)
    f_v = 240.0 + 380.0 * np.clip(t / 0.42, 0, 1) ** 1.4
    env_v = np.sin(np.pi * np.clip(t / 0.44, 0, 1)) ** 1.1
    vakum = bandpass(rng.standard_normal(len(t)), 380, 1850, order=2) * env_v * 0.55
    rez = np.sin(2.0 * np.pi * np.cumsum(f_v) / SR) * env_v * 0.35
    # Metal kapak oturuşu (0.44s) + kilit çıtı (0.50s)
    kapak = modal_vurus(np.maximum(t - 0.44, 0), [310, 860, 2120], [32, 65, 110], [0.75, 0.42, 0.24]) * (t >= 0.44)
    tik = bandpass(rng.standard_normal(len(t)), 1500, 5200) * np.exp(-np.maximum(t - 0.50, 0) * 140.0) * (t >= 0.50) * 0.65
    y = karanlik_yanki(vakum + rez + kapak + tik, sure=0.45, karisim=0.18, parlaklik=3200, tohum=206)
    return normalize_dbfs(yumusak_uc(y, 3.0, 45.0), -2.5)


def yakalama_basarili():
    """Sıcak analog akor yükselişi + pirinç mühür kapanışı."""
    t = zaman(1.45)
    # D-A-F# sıcak karanlık akor (yumuşak pirinç/org hissi)
    env = (1.0 - np.exp(-t * 14.0)) * np.exp(-t * 2.05)
    akor = (
        0.50 * np.sin(2.0 * np.pi * 293.66 * t)
        + 0.36 * np.sin(2.0 * np.pi * 440.0 * t + 0.3)
        + 0.28 * np.sin(2.0 * np.pi * 587.33 * t + 0.6)
        + 0.16 * np.sin(2.0 * np.pi * 739.99 * t + 0.9)
    ) * env
    muhur = modal_vurus(np.maximum(t - 0.04, 0), [587.33, 1174.66, 2349.3], [14, 24, 40], [0.40, 0.22, 0.10]) * (t >= 0.04)
    y = karanlik_yanki(akor + muhur, sure=0.9, karisim=0.30, parlaklik=3400, tohum=207)
    return normalize_dbfs(yumusak_uc(y, 4.0, 80.0), -2.5)


# --- C. YARATIK & ATMOSFER SESLERİ ---

def ortam_stillhouse_dongu():
    """Dikişsiz 14 saniyelik derin, katmanlı karanlık Stillhouse ev atmosferi."""
    sure = 14.0
    ov = 1.6
    rng = np.random.default_rng(301)
    n = int((sure + ov) * SR)
    tt = np.arange(n, dtype=np.float64) / SR
    # Derin yapısal bas uğultu + karanlık oda rezonansı (36 Hz / 54 Hz yavaş nefes)
    derin = lowpass(rng.standard_normal(n), 95.0, order=2) * 0.92
    oda = (
        0.11 * np.sin(2 * np.pi * 38.0 * tt)
        + 0.06 * np.sin(2 * np.pi * 57.0 * tt + 0.7)
        + 0.03 * np.sin(2 * np.pi * 114.0 * tt + 1.4)
    ) * (0.70 + 0.30 * np.sin(2 * np.pi * tt / 7.0))
    # Koridor soğuk hava akımı (yavaş dalgalanan formantlı esinti)
    esinti = formant_filtre(rng.standard_normal(n), [210, 460], [110, 220], [0.22, 0.12])
    esinti *= 0.55 + 0.45 * np.sin(2 * np.pi * tt / 7.0 + 0.9)
    # Çok uzak iki hafif eski ev ahşap oturması (döngü ortasında, ürkütücü ama yormayan)
    oturma = np.zeros(n)
    for z0, f0 in ((4.2, 165.0), (10.6, 132.0)):
        i0 = int(z0 * SR)
        uz = min(int(0.45 * SR), n - i0)
        if uz > 100:
            dt = np.arange(uz) / SR
            env = np.sin(np.pi * dt / (uz / SR)) ** 1.8
            g = bandpass(rng.standard_normal(uz), f0 * 0.7, f0 * 3.2, order=2) * env * 0.14
            oturma[i0 : i0 + uz] += g
    y = dongu_yap(derin + oda + esinti + oturma, ov)
    return normalize_dbfs(y, -13.0)


def karakoncolos_nefes():
    """Karakoncolos: derin boğaz hırıltısı, buz gibi donuk nefes ve kırağı çıtırtısı (2.6s)."""
    rng = np.random.default_rng(302)
    t = zaman(2.6)
    # 1) Kısa ürkütücü içe çekiş (0.05..0.55s) + uzun ağır soğuk veriş (0.60..2.35s)
    ic_env = np.sin(np.pi * np.clip((t - 0.05) / 0.50, 0, 1)) ** 1.5 * (t >= 0.05) * (t <= 0.55)
    ver_env = (np.sin(np.pi * np.clip((t - 0.58) / 1.75, 0, 1)) ** 1.35) * (t >= 0.58) * (t <= 2.33)
    f_g = 56.0 - 19.0 * np.clip((t - 0.58) / 1.7, 0, 1) + 3.2 * np.sin(2.0 * np.pi * 11.0 * t)
    faz = 2.0 * np.pi * np.cumsum(f_g) / SR
    # Organik gırtlak darbesi + göğüs formantları
    hirilti = girtlak_darbe(faz, parlaklik=7) * (0.68 + 0.32 * np.sin(2.0 * np.pi * 19.0 * t))
    hirilti = formant_filtre(np.tanh(hirilti * 1.8), [110, 310, 680], [90, 160, 260], [1.1, 0.75, 0.35]) * ver_env
    # Soğuk nefes + boğuk fısıltı formantı
    nefes_ic = formant_filtre(rng.standard_normal(len(t)), [420, 1250, 2800], [180, 380, 750], [0.45, 0.35, 0.25]) * ic_env * 0.52
    nefes_ver = formant_filtre(rng.standard_normal(len(t)), [340, 880, 2400], [160, 320, 900], [0.85, 0.60, 0.42]) * ver_env * 0.85
    # Buz kırağı çıtırtıları (nefesle birlikte donma hissi)
    buz = np.zeros_like(t)
    for idx in rng.integers(int(0.65 * SR), int(2.15 * SR), size=36):
        uz = min(140, len(t) - idx)
        dt = np.arange(uz) / SR
        buz[idx : idx + uz] += rng.uniform(0.12, 0.42) * np.sin(2 * np.pi * rng.uniform(3600, 7800) * dt) * np.exp(-dt * 240.0)
    y = ters_yanki(0.95 * hirilti + nefes_ic + nefes_ver + 0.35 * buz, sure=0.35, karisim=0.18, parlaklik=1800, tohum=302)
    y = karanlik_yanki(y, sure=1.15, karisim=0.38, parlaklik=2300, tohum=312)
    return normalize_dbfs(yumusak_uc(y, 12.0, 110.0), -2.5)


def dullahan_nal_uzak():
    """Dullahan: ahşap zeminde ağır demir nallı dörtnal + sonda ürkütücü kamçı şaklaması (3.4s)."""
    rng = np.random.default_rng(303)
    t = zaman(3.4)
    y = np.zeros_like(t)
    # Gerçekçi 3'lü dörtnal ritmi (ta-da-DUM ... ta-da-DUM), giderek yakınlaşıp ağırlaşan
    vuruslar = [
        (0.14, 0.44), (0.31, 0.56), (0.50, 0.72),
        (1.00, 0.58), (1.17, 0.74), (1.36, 0.90),
        (1.86, 0.75), (2.02, 0.92), (2.21, 1.08),
    ]
    for k_i, (z0, kazanc) in enumerate(vuruslar):
        dt = np.maximum(t - z0, 0.0)
        m = t >= z0
        # Ahşap zemin sub-toku + sert demir nal çınlaması + koşum tıkırtısı
        sub = np.sin(2.0 * np.pi * (88.0 - 32.0 * np.clip(dt / 0.09, 0, 1)) * dt) * np.exp(-dt * 30.0) * m * 0.75
        tok = lowpass(rng.standard_normal(len(t)), 360.0, order=2) * np.exp(-dt * 44.0) * m * 0.95
        f_nal = 640.0 + (k_i % 3) * 75.0
        nal = modal_vurus(dt, [f_nal * 0.45, f_nal, f_nal * 2.42, f_nal * 3.8], [28, 52, 95, 160], [0.42, 0.40, 0.24, 0.14]) * m
        y += kazanc * (sub + tok + 0.62 * nal)
    # Sonda uzak kamçı şaklaması (2.68s) — Dullahan'ın imza sesi
    dt_k = np.maximum(t - 2.68, 0.0)
    mk = t >= 2.68
    savurma = bandpass(rng.standard_normal(len(t)), 380, 1900, order=2) * np.exp(-((t - 2.58) / 0.09) ** 2) * 0.45
    sak = bandpass(rng.standard_normal(len(t)), 1400, 6800, order=2) * np.exp(-dt_k * 85.0) * mk * 0.95
    y = karanlik_yanki(y + savurma + sak, sure=1.4, karisim=0.48, parlaklik=2100, tohum=303)
    return normalize_dbfs(yumusak_uc(y, 6.0, 140.0), -2.5)


def elektrik_parazit_dongu():
    """Dikişsiz 3 saniyelik analog kamera radyo paraziti ve çıtırtı döngüsü."""
    sure = 3.0
    ov = 0.6
    rng = np.random.default_rng(304)
    n = int((sure + ov) * SR)
    tt = np.arange(n, dtype=np.float64) / SR
    his = bandpass(rng.standard_normal(n), 850, 5600, order=2) * 0.45
    ug = (0.35 * np.sin(2 * np.pi * 60.0 * tt) + 0.22 * np.sin(2 * np.pi * 180.0 * tt)
          + 0.12 * np.sin(2 * np.pi * 300.0 * tt))
    # Rastgele kısa elektrik çıtırtıları
    cit = np.zeros(n)
    for idx in rng.integers(0, n - 400, size=55):
        dt = np.arange(350) / SR
        cit[idx : idx + 350] += rng.uniform(0.4, 1.2) * rng.standard_normal(350) * np.exp(-dt * 180.0)
    y = dongu_yap(his + ug + 0.55 * cit, ov)
    return normalize_dbfs(y, -10.0)


def hasar_carpisma():
    """Robot gövdesine sert darbe: derin sub-bas şoku + metalik ezilme + kamera parazit anı."""
    rng = np.random.default_rng(305)
    t = zaman(0.75)
    sub = np.sin(2.0 * np.pi * np.cumsum(115.0 * np.exp(-t * 14.0) + 34.0) / SR) * np.exp(-t * 7.5) * 1.15
    darbe = lowpass(rng.standard_normal(len(t)), 420.0, order=2) * np.exp(-t * 24.0) * 1.1
    kasa = modal_vurus(t, [108, 268, 610, 1480, 2920], [14, 24, 42, 82, 130], [0.95, 0.58, 0.36, 0.24, 0.14])
    ciz = bandpass(rng.standard_normal(len(t)), 1200, 5800) * np.exp(-np.maximum(t - 0.03, 0) * 13.0) * (t >= 0.03) * 0.45
    y = karanlik_yanki(sub + darbe + 0.90 * kasa + ciz, sure=0.55, karisim=0.25, parlaklik=2800, tohum=305)
    return normalize_dbfs(yumusak_uc(y, 1.0, 55.0), -1.5)


def tasma_uyari():
    """Taşma / uyanma aşaması için sinematik karanlık pirinç/sis borusu + derin sarsıntı."""
    rng = np.random.default_rng(306)
    t = zaman(3.0)
    env = (1.0 - np.exp(-t * 2.4)) * np.exp(-np.maximum(t - 1.65, 0) * 2.0)
    sub = np.sin(2.0 * np.pi * 43.65 * t) * 0.55 * env
    # 65.4 Hz (C2) + uyumsuz triton 92.5 Hz (F#2) bakır boru armonikleri
    boru = girtlak_darbe(2.0 * np.pi * 65.4 * t, parlaklik=6) * 0.72 + girtlak_darbe(2.0 * np.pi * 92.5 * t + 0.4, parlaklik=5) * 0.34
    boru = lowpass(np.tanh(boru * 2.2), 620.0, order=2) * env
    hava = formant_filtre(rng.standard_normal(len(t)), [220, 520], [120, 240], [0.35, 0.20]) * env
    y = karanlik_yanki(sub + boru + hava, sure=1.55, karisim=0.45, parlaklik=1800, tohum=306)
    return normalize_dbfs(yumusak_uc(y, 20.0, 160.0), -2.0)


SESLER = [
    ("far_ac", far_ac, False),
    ("far_kapat", far_kapat, False),
    ("vites_degis", vites_degis, False),
    ("agir_cekim_gir", agir_cekim_gir, False),
    ("agir_cekim_cik", agir_cekim_cik, False),
    ("cember_sec", cember_sec, False),
    ("defter_sayfa", defter_sayfa, False),
    ("fotograf_deklansor", fotograf_deklansor, False),
    ("tilsim_ugultu", tilsim_ugultu, True),
    ("termometre_soguk_uyari", termometre_soguk_uyari, False),
    ("diyapazon_tini", diyapazon_tini, False),
    ("tuz_dokme", tuz_dokme, False),
    ("mum_sonme", mum_sonme, False),
    ("termos_kapak", termos_kapak, False),
    ("yakalama_basarili", yakalama_basarili, False),
    ("ortam_stillhouse_dongu", ortam_stillhouse_dongu, True),
    ("karakoncolos_nefes", karakoncolos_nefes, False),
    ("dullahan_nal_uzak", dullahan_nal_uzak, False),
    ("elektrik_parazit_dongu", elektrik_parazit_dongu, True),
    ("hasar_carpisma", hasar_carpisma, False),
    ("tasma_uyari", tasma_uyari, False),
]


def main():
    os.makedirs(CIKTI_DIR, exist_ok=True)
    uretilen = []
    print(f"{'Dosya':<26} {'Süre':>6} {'Tepe dB':>8} {'RMS dB':>8} {'Döngü Dikiş':>12}")
    print("-" * 66)
    for ad, fn, dongu in SESLER:
        x = fn()
        yol = os.path.join(CIKTI_DIR, f"{ad}.wav")
        wav_yaz(yol, x)
        peak_db = 20.0 * math.log10(max(float(np.max(np.abs(x))), 1e-9))
        rms_db = 20.0 * math.log10(max(float(np.sqrt(np.mean(x * x))), 1e-9))
        dikis = abs(float(x[0] - x[-1])) if dongu else 0.0
        dikis_str = f"{dikis:.4f} (OK)" if dongu else "-"
        print(f"{ad + '.wav':<26} {len(x)/SR:5.2f}s {peak_db:7.1f}  {rms_db:7.1f}  {dikis_str:>12}")
        uretilen.append((ad, x, dongu))

    if OZET_PNG:
        import matplotlib
        matplotlib.use("Agg")
        import matplotlib.pyplot as plt

        fig, axes = plt.subplots(7, 3, figsize=(14, 12), facecolor="#0d1117")
        fig.suptitle("Stillhouse Ses Paketi — 21 Prosedürel WAV Dalga Formu", color="#f4e6c8", fontsize=14, fontweight="bold")
        for ax, (ad, x, dongu) in zip(axes.flat, uretilen):
            tt = np.arange(len(x)) / SR
            step = max(len(x) // 800, 1)
            renk = "#f0b44c" if dongu else "#6ec1e4"
            ax.plot(tt[::step], x[::step], color=renk, linewidth=0.75)
            ax.set_facecolor("#151b24")
            ax.set_ylim(-1.05, 1.05)
            ax.set_title(f"{ad}.wav ({len(x)/SR:.2f}s)" + (" [DÖNGÜ]" if dongu else ""), color="#e8ecf2", fontsize=8.5, pad=3)
            ax.tick_params(colors="#7d8794", labelsize=6.5)
            for sp in ax.spines.values():
                sp.set_color("#293241")
        plt.tight_layout(rect=[0, 0, 1, 0.96])
        os.makedirs(os.path.dirname(OZET_PNG), exist_ok=True)
        plt.savefig(OZET_PNG, dpi=130, facecolor=fig.get_facecolor())
        print("\nDalga formu özeti yazıldı:", OZET_PNG)


if __name__ == "__main__":
    main()
