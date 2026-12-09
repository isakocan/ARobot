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
    """Kısa soğuk üfleme + fitilin ince cızırtısı."""
    rng = np.random.default_rng(205)
    t = zaman(0.65)
    uf = bandpass(rng.standard_normal(len(t)), 280, 1450, order=2) * np.exp(-((t - 0.14) / 0.09) ** 2)
    ciz = highpass(rng.standard_normal(len(t)), 4200, order=2) * np.exp(-np.maximum(t - 0.20, 0) * 11.0) * (t >= 0.20)
    y = 0.95 * uf + 0.24 * ciz
    return normalize_dbfs(yumusak_uc(y, 4.0, 40.0), -3.5)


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
    """Dikişsiz 6 saniyelik karanlık Stillhouse oda atmosferi."""
    sure = 6.0
    ov = 1.0
    rng = np.random.default_rng(301)
    n = int((sure + ov) * SR)
    tt = np.arange(n, dtype=np.float64) / SR
    # Derin bina/depo uğultusu + hafif rüzgar akımı
    derin = lowpass(rng.standard_normal(n), 115.0, order=2) * 0.85
    hava = bandpass(rng.standard_normal(n), 180.0, 560.0, order=2) * 0.24 * (0.7 + 0.3 * np.sin(2 * np.pi * tt / 3.0))
    # Çok yumuşak analog mikrofon taban sesi (50 Hz şebeke uğultusu)
    sebeke = (0.10 * np.sin(2 * np.pi * 50.0 * tt) + 0.04 * np.sin(2 * np.pi * 100.0 * tt))
    y = dongu_yap(derin + hava + sebeke, ov)
    return normalize_dbfs(y, -13.0)


def karakoncolos_nefes():
    """Karakoncolos'un soğuk, hırıltılı, derinden gelen nefesi (2.2s)."""
    rng = np.random.default_rng(302)
    t = zaman(2.2)
    env = (np.sin(np.pi * np.clip((t - 0.06) / 1.85, 0, 1)) ** 1.6) * (t >= 0.06) * (t <= 1.91)
    # 1) Derin gırtlak hırıltısı (52 Hz -> 38 Hz + genlik titreşimi)
    f_g = 52.0 - 14.0 * np.clip(t / 2.0, 0, 1)
    hirilti = np.sin(2.0 * np.pi * np.cumsum(f_g) / SR) * (0.65 + 0.35 * np.sin(2.0 * np.pi * 17.0 * t))
    hirilti = lowpass(np.tanh(hirilti * 2.2), 240.0, order=2) * env
    # 2) Soğuk rüzgarlı nefes (iki formant: 420-820 Hz ve buzlu 2200-4600 Hz)
    g1 = bandpass(rng.standard_normal(len(t)), 360, 880, order=2) * env * 0.72
    g2 = bandpass(rng.standard_normal(len(t)), 2100, 4800, order=2) * env * 0.32
    y = karanlik_yanki(0.75 * hirilti + g1 + g2, sure=0.95, karisim=0.35, parlaklik=2200, tohum=302)
    return normalize_dbfs(yumusak_uc(y, 12.0, 90.0), -3.0)


def dullahan_nal_uzak():
    """Uzakta yankılanan ürkütücü Dullahan atı nal sesleri (4 vuruş, 3.2s)."""
    rng = np.random.default_rng(303)
    t = zaman(3.2)
    y = np.zeros_like(t)
    # Dörtnal / tırıs ritmi, giderek hafifçe yaklaşıyor gibi
    vuruslar = [(0.18, 0.55), (0.48, 0.72), (0.98, 0.65), (1.28, 0.88), (1.78, 0.78), (2.06, 1.00)]
    for z0, kazanc in vuruslar:
        dt = np.maximum(t - z0, 0.0)
        m = t >= z0
        # Tok zemin vuruşu + kısa demir nal çınlaması
        tok = lowpass(rng.standard_normal(len(t)), 420.0, order=2) * np.exp(-dt * 42.0) * m
        nal = modal_vurus(dt, [240, 690, 1680], [34, 62, 115], [0.55, 0.34, 0.18]) * m
        y += kazanc * (0.95 * tok + 0.50 * nal)
    # Uzak karanlık koridor yankısı
    y = lowpass(karanlik_yanki(y, sure=1.3, karisim=0.52, parlaklik=1500, tohum=303), 1900.0, order=2)
    return normalize_dbfs(yumusak_uc(y, 5.0, 120.0), -3.5)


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
    """Robot gövdesine darbe: metalik tok çarpma + kısa kamera parazit anı."""
    rng = np.random.default_rng(305)
    t = zaman(0.55)
    darbe = lowpass(rng.standard_normal(len(t)), 340.0, order=2) * np.exp(-t * 28.0)
    kasa = modal_vurus(t, [112, 278, 640, 1420], [18, 28, 48, 95], [0.95, 0.55, 0.30, 0.18])
    ciz = bandpass(rng.standard_normal(len(t)), 1400, 5200) * np.exp(-np.maximum(t - 0.04, 0) * 18.0) * (t >= 0.04) * 0.35
    y = karanlik_yanki(1.1 * darbe + 0.85 * kasa + ciz, sure=0.45, karisim=0.22, parlaklik=2600, tohum=305)
    return normalize_dbfs(yumusak_uc(y, 1.0, 45.0), -2.0)


def tasma_uyari():
    """Taşma / uyanma aşaması için derinden yükselen tehditkâr pirinç/sis borusu."""
    rng = np.random.default_rng(306)
    t = zaman(2.8)
    env = (1.0 - np.exp(-t * 2.2)) * np.exp(-np.maximum(t - 1.5, 0) * 2.1)
    # 65.4 Hz (C2) + uyumsuz triton 92.5 Hz (F#2) karanlık gerilim
    boru = (
        0.60 * np.sin(2.0 * np.pi * 65.4 * t)
        + 0.38 * np.sin(2.0 * np.pi * 130.8 * t + 0.2)
        + 0.24 * np.sin(2.0 * np.pi * 92.5 * t + 0.6)
        + 0.16 * np.sin(2.0 * np.pi * 196.2 * t + 1.0)
    )
    boru = lowpass(np.tanh(boru * 2.1), 520.0, order=2) * env
    hava = lowpass(rng.standard_normal(len(t)), 380.0, order=2) * env * 0.28
    y = karanlik_yanki(boru + hava, sure=1.4, karisim=0.42, parlaklik=1600, tohum=306)
    return normalize_dbfs(yumusak_uc(y, 20.0, 150.0), -2.5)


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
