"""Stillhouse tam ses & müzik paketi (2. kısım: 29 ek WAV — ofis müziği, motor, portal,
kalan aletler ve 10 yaratığın tamamı için özgün ses imzaları).

`stillhouse_sesler.py` ile birlikte toplam 50 WAV dosyasını
`unity/Assets/_Project/Audio/Stillhouse/` klasörüne yazar.

Kullanım:
  tools/gorsel_pilot/.venv/bin/python tools/ses_uret/stillhouse_sesler_ek.py
"""
import math
import os
import sys

import numpy as np
from scipy.signal import butter, sosfilt

BURA = os.path.dirname(os.path.abspath(__file__))
sys.path.insert(0, BURA)
from stillhouse_sesler import (  # noqa: E402
    CIKTI_DIR,
    SR,
    bandpass,
    dongu_yap,
    highpass,
    karanlik_yanki,
    lowpass,
    modal_vurus,
    normalize_dbfs,
    wav_yaz,
    yumusak_uc,
    zaman,
)

OZET_PNG = os.environ.get("SES_EK_OZET_PNG", "")


def _rhodes_nota(t_rel, frekans, sure, genlik=1.0):
    """Sıcak ama steril Lumon/asansör tarzı elektrik piyano notası."""
    m = (t_rel >= 0.0) & (t_rel <= sure)
    dt = np.where(m, np.maximum(t_rel, 0.0), 0.0)
    # Yumuşak çan tınılı vurgu + sıcak temel sinüs + hafif tremolo
    env = (1.0 - np.exp(-dt * 42.0)) * np.exp(-dt * (2.2 / max(sure, 0.4)))
    # Nota sonu yumuşak sönüm
    bitis = np.clip((sure - dt) / 0.08, 0.0, 1.0)
    tine = 0.22 * np.sin(2.0 * np.pi * frekans * 3.0 * dt) * np.exp(-dt * 12.0)
    govde = (
        0.72 * np.sin(2.0 * np.pi * frekans * dt)
        + 0.20 * np.sin(2.0 * np.pi * frekans * 2.0 * dt + 0.3)
        + tine
    )
    return np.where(m, genlik * govde * env * bitis, 0.0)


def _ofis_muzik_ham(sure=16.0, tempo_carpan=1.0, bozuk=False):
    """Lumon tarzı soğuk kurumsal asansör/ofis fon müziği (normal veya Taşma sonrası bozuk)."""
    t = zaman(sure)
    y = np.zeros_like(t)

    # 4 ölçülük soğuk-hoş akor dizisi (Fmaj7 -> Dm9 -> Bbmaj7 -> C9sus4), 16 sn'de tam döngü
    akorlar = [
        (0.0, 4.0, [174.61, 220.00, 261.63, 329.63]),   # Fmaj7
        (4.0, 4.0, [146.83, 220.00, 261.63, 329.63]),   # Dm9
        (8.0, 4.0, [233.08, 293.66, 349.23, 440.00]),   # Bbmaj7
        (12.0, 4.0, [130.81, 196.00, 233.08, 293.66]),  # C9sus4
    ]
    # Hafif steril melodi (asansör/bekleme odası)
    melodi = [
        (0.5, 1.4, 523.25), (2.0, 1.5, 440.00),
        (4.5, 1.4, 493.88), (6.0, 1.6, 392.00),
        (8.5, 1.4, 440.00), (10.0, 1.5, 349.23),
        (12.5, 1.4, 392.00), (14.0, 1.7, 329.63),
    ]

    for bas, uz, notalar in akorlar:
        # Yumuşak bas yürüyüşü
        y += _rhodes_nota(t - bas, notalar[0] * 0.5, uz * 0.92, genlik=0.34)
        for idx, f in enumerate(notalar):
            # Hafif arpej gecikmesi (25 ms)
            y += _rhodes_nota(t - (bas + idx * 0.03), f * tempo_carpan, uz * 0.94, genlik=0.17)

    for bas, uz, f in melodi:
        y += _rhodes_nota(t - bas, f * tempo_carpan, uz, genlik=0.22)

    # Hafif kurumsal fırça ritmi (her 0.5 sn'de ince tıklama)
    rng = np.random.default_rng(401 if not bozuk else 402)
    for k in range(int(sure * 2)):
        z0 = k * 0.5
        i0 = int(z0 * SR)
        uz_k = min(int(0.05 * SR), len(t) - i0)
        if uz_k > 10:
            dt = np.arange(uz_k) / SR
            firca = highpass(rng.standard_normal(uz_k), 4800, order=2) * np.exp(-dt * 75.0)
            y[i0 : i0 + uz_k] += firca * (0.045 if k % 2 == 0 else 0.025)

    if not bozuk:
        # Hafif floresan oda sıcaklığı + yumuşak oda yankısı
        y = karanlik_yanki(y, sure=0.75, karisim=0.24, parlaklik=3600, tohum=401)
        y += 0.014 * np.sin(2.0 * np.pi * 100.0 * t)
        return normalize_dbfs(y, -11.5)

    # Taşma sonrası bozulma: yavaşlamış kaset kayması (wow/flutter), iki takılma ve karanlık filtre
    kayma = t + 0.018 * np.sin(2.0 * np.pi * 0.375 * t) + 0.005 * np.sin(2.0 * np.pi * 2.1 * t)
    idx_f = np.clip(kayma * SR, 0, len(y) - 2)
    i0 = idx_f.astype(np.int64)
    frac = idx_f - i0
    y = y[i0] * (1.0 - frac) + y[i0 + 1] * frac

    # İki noktada kısa kaset takılması (stutter)
    for tak_sn in (5.2, 11.4):
        p = int(tak_sn * SR)
        parca = int(0.11 * SR)
        if p + parca * 3 < len(y):
            y[p + parca : p + parca * 2] = y[p : p + parca] * 0.92
            y[p + parca * 2 : p + parca * 3] = y[p : p + parca] * 0.78

    y = lowpass(y, 1350.0, order=2)
    # Alttan tehditkâr Taşma bas uğultusu + hafif cızırtı
    alt_ug = (0.14 * np.sin(2.0 * np.pi * 55.0 * t) + 0.07 * np.sin(2.0 * np.pi * 77.78 * t)) * (
        0.75 + 0.25 * np.sin(2.0 * np.pi * 0.25 * t)
    )
    kaset = bandpass(rng.standard_normal(len(t)), 900, 3800, order=2) * 0.022
    y = karanlik_yanki(y + alt_ug + kaset, sure=1.1, karisim=0.36, parlaklik=1500, tohum=402)
    return normalize_dbfs(y, -11.0)


def muzik_ofis_normal_dongu():
    """Dikişsiz 16 sn soğuk kurumsal Lumon tarzı ofis fon müziği."""
    uzun = _ofis_muzik_ham(sure=16.8, tempo_carpan=1.0, bozuk=False)
    return normalize_dbfs(dongu_yap(uzun, 0.8), -11.5)


def muzik_ofis_tasma_dongu():
    """Dikişsiz 16 sn Taşma sonrası yavaşlamış, takılan, karanlık ofis fon müziği."""
    uzun = _ofis_muzik_ham(sure=16.8, tempo_carpan=0.84, bozuk=True)
    return normalize_dbfs(dongu_yap(uzun, 0.8), -11.0)


# --- ROBOT, OFİS, PORTAL & DONANIM SESLERİ ---

def motor_robot_dongu():
    """Dikişsiz 3 sn elektrikli tekerlekli saha robotu motor + dişli uğultusu."""
    sure, ov = 3.0, 0.5
    n = int((sure + ov) * SR)
    t = np.arange(n, dtype=np.float64) / SR
    rng = np.random.default_rng(410)
    # DC motor harmonikleri + küçük mekanik dişli titremesi
    tit = 1.0 + 0.03 * np.sin(2.0 * np.pi * 14.0 * t)
    motor = (
        0.48 * np.sin(2.0 * np.pi * 118.0 * t)
        + 0.28 * np.sin(2.0 * np.pi * 236.0 * t + 0.4)
        + 0.16 * np.sin(2.0 * np.pi * 472.0 * t + 1.1)
        + 0.09 * np.sin(2.0 * np.pi * 708.0 * t)
    ) * tit
    teker = bandpass(rng.standard_normal(n), 140, 720, order=2) * 0.26
    return normalize_dbfs(dongu_yap(motor + teker, ov), -12.0)


def ofis_floresan_dongu():
    """Dikişsiz 4 sn steril ofis floresan balast uğultusu ve nadir hafif titreşim."""
    sure, ov = 4.0, 0.6
    n = int((sure + ov) * SR)
    t = np.arange(n, dtype=np.float64) / SR
    rng = np.random.default_rng(411)
    balast = (
        0.55 * np.sin(2.0 * np.pi * 100.0 * t)
        + 0.26 * np.sin(2.0 * np.pi * 200.0 * t + 0.5)
        + 0.14 * np.sin(2.0 * np.pi * 300.0 * t)
        + 0.08 * np.sin(2.0 * np.pi * 500.0 * t)
    )
    hava = bandpass(rng.standard_normal(n), 320, 1400, order=2) * 0.09
    return normalize_dbfs(dongu_yap(balast + hava, ov), -15.0)


def rapor_daktilo_tus():
    """Tur sonu raporu için keskin mekanik daktilo tuş vuruşu."""
    rng = np.random.default_rng(412)
    t = zaman(0.14)
    tik = bandpass(rng.standard_normal(len(t)), 1600, 6800) * np.exp(-np.maximum(t - 0.002, 0) * 195.0) * (t >= 0.002)
    kol = modal_vurus(np.maximum(t - 0.002, 0), [580, 1620, 3480], [85, 130, 210], [0.45, 0.35, 0.22]) * (t >= 0.002)
    return normalize_dbfs(yumusak_uc(0.9 * tik + 0.6 * kol, 1.0, 12.0), -3.5)


def rapor_damga():
    """Rapor üstüne ağır ahşap/mürekkep şirket damgası vuruşu."""
    rng = np.random.default_rng(413)
    t = zaman(0.36)
    tok = lowpass(rng.standard_normal(len(t)), 360.0, order=2) * np.exp(-np.maximum(t - 0.01, 0) * 44.0) * (t >= 0.01)
    masa = modal_vurus(np.maximum(t - 0.01, 0), [118, 265, 620], [24, 42, 75], [0.90, 0.45, 0.20]) * (t >= 0.01)
    kagit = bandpass(rng.standard_normal(len(t)), 900, 3200) * np.exp(-np.maximum(t - 0.01, 0) * 95.0) * (t >= 0.01) * 0.35
    return normalize_dbfs(yumusak_uc(1.0 * tok + 0.8 * masa + kagit, 1.5, 30.0), -2.5)


def eposta_bildirim():
    """Stillhouse Inc. eski CRT terminal e-posta bildirimi (soğuk 2 nota)."""
    t = zaman(0.48)
    n1 = modal_vurus(np.maximum(t - 0.01, 0), [880.0, 1760.0], [18, 35], [0.60, 0.18]) * (t >= 0.01) * (t < 0.15)
    n2 = modal_vurus(np.maximum(t - 0.14, 0), [1174.66, 2349.3], [14, 28], [0.65, 0.18]) * (t >= 0.14)
    return normalize_dbfs(yumusak_uc(n1 + n2, 2.0, 40.0), -4.5)


def portal_acilis():
    """Kapı'da portal açılışı: elektromanyetik bobin yükselişi + yankılı geçit uğultusu."""
    rng = np.random.default_rng(414)
    t = zaman(2.2)
    env = (1.0 - np.exp(-t * 2.8)) * np.exp(-np.maximum(t - 1.25, 0) * 2.8)
    f_t = 72.0 + 188.0 * (1.0 - np.exp(-t * 1.9))
    faz = 2.0 * np.pi * np.cumsum(f_t) / SR
    bobin = (0.55 * np.sin(faz) + 0.30 * np.sin(faz * 2.0 + 0.4) + 0.15 * np.sin(faz * 3.0)) * env
    ruzgar = bandpass(rng.standard_normal(len(t)), 240, 1450, order=2) * env * 0.35
    kilit = modal_vurus(np.maximum(t - 1.15, 0), [293.66, 587.33, 880.0], [6, 10, 16], [0.40, 0.25, 0.14]) * (t >= 1.15)
    y = karanlik_yanki(bobin + ruzgar + kilit, sure=1.1, karisim=0.38, parlaklik=2800, tohum=414)
    return normalize_dbfs(yumusak_uc(y, 15.0, 120.0), -2.5)


def kule_saklan():
    """Sinyal kulesine sığınma: koruyucu frekans kilitlenme uğultusu."""
    t = zaman(0.65)
    f_t = 320.0 - 150.0 * (1.0 - np.exp(-t * 8.0))
    faz = 2.0 * np.pi * np.cumsum(f_t) / SR
    env = np.sin(np.pi * np.clip(t / 0.62, 0, 1)) ** 1.1
    y = (0.65 * np.sin(faz) + 0.25 * np.sin(faz * 1.5)) * env
    y += modal_vurus(np.maximum(t - 0.18, 0), [520, 1040], [22, 38], [0.25, 0.12]) * (t >= 0.18)
    return normalize_dbfs(yumusak_uc(y, 6.0, 45.0), -3.5)


def kule_tamir_dongu():
    """Dikişsiz 2 sn kırık kule tamiri: elektrik ark çıtırtısı + yükselen dengeleme tonu."""
    sure, ov = 2.0, 0.4
    n = int((sure + ov) * SR)
    t = np.arange(n, dtype=np.float64) / SR
    rng = np.random.default_rng(415)
    ton = (0.38 * np.sin(2 * np.pi * 220.0 * t) + 0.22 * np.sin(2 * np.pi * 330.0 * t)) * (
        0.75 + 0.25 * np.sin(2 * np.pi * 4.0 * t)
    )
    ark = np.zeros(n)
    for idx in rng.integers(0, n - 500, size=48):
        dt = np.arange(420) / SR
        ark[idx : idx + 420] += rng.uniform(0.3, 1.0) * highpass(rng.standard_normal(420), 2200, order=2) * np.exp(-dt * 120.0)
    return normalize_dbfs(dongu_yap(ton + 0.65 * ark, ov), -8.5)


def donanim_uyari_bip():
    """Kuru dijital donanım uyarısı (oyun seslerinden ayrılan sade uyarı bipi)."""
    t = zaman(0.32)
    b1 = np.sin(2 * np.pi * 1480.0 * t) * ((t >= 0.01) & (t < 0.11))
    b2 = np.sin(2 * np.pi * 1480.0 * t) * ((t >= 0.17) & (t < 0.27))
    return normalize_dbfs(yumusak_uc(b1 + b2, 2.0, 8.0), -5.0)


def fren_uyari():
    """4 cm zemin haritasından çarpışma freni devreye girince kısa servo duruşu."""
    rng = np.random.default_rng(416)
    t = zaman(0.28)
    f_t = 420.0 * np.exp(-t * 14.0) + 90.0
    servo = np.sin(2 * np.pi * np.cumsum(f_t) / SR) * np.exp(-t * 12.0) * 0.65
    tok = lowpass(rng.standard_normal(len(t)), 280, order=2) * np.exp(-t * 36.0) * 0.70
    return normalize_dbfs(yumusak_uc(servo + tok, 2.0, 25.0), -3.5)


def batarya_dusuk():
    """Alçalan kuru 2 tonlu düşük batarya donanım uyarısı."""
    t = zaman(0.60)
    b1 = np.sin(2 * np.pi * 980.0 * t) * ((t >= 0.02) & (t < 0.20)) * np.exp(-np.maximum(t - 0.02, 0) * 4.0)
    b2 = np.sin(2 * np.pi * 660.0 * t) * ((t >= 0.26) & (t < 0.54)) * np.exp(-np.maximum(t - 0.26, 0) * 4.0)
    return normalize_dbfs(yumusak_uc(b1 + b2, 3.0, 25.0), -4.5)


def telsiz_cizirti_kisa():
    """Robot piezo buzzer'ını taklit eden hızlı rastgele tonlu telsiz cızırtısı."""
    rng = np.random.default_rng(417)
    t = zaman(0.55)
    y = np.zeros_like(t)
    # 22 küçük buzzer adımı (kare dalga + bant geçiren)
    adim = int(0.022 * SR)
    for k in range(len(t) // adim):
        i0 = k * adim
        i1 = min(i0 + adim, len(t))
        f = rng.uniform(520.0, 2900.0)
        tt = np.arange(i1 - i0) / SR
        y[i0:i1] = np.sign(np.sin(2 * np.pi * f * tt)) * rng.uniform(0.3, 1.0)
    env = np.sin(np.pi * np.clip(t / 0.53, 0, 1)) ** 0.7
    y = bandpass(y, 600, 3800, order=2) * env
    return normalize_dbfs(yumusak_uc(y, 4.0, 35.0), -4.0)


# --- EKSİK ALET & YAKALAMA SESLERİ ---

def ampul_patlama():
    """Elektrik kanıtı: ampul patlaması (keskin elektrik patı + ince cam şıngırtıları)."""
    rng = np.random.default_rng(420)
    t = zaman(0.72)
    pat = bandpass(rng.standard_normal(len(t)), 350, 5400, order=2) * np.exp(-np.maximum(t - 0.01, 0) * 95.0) * (t >= 0.01)
    y = 1.15 * pat
    # 24 küçük cam kırığı tınlaması
    for m in rng.uniform(0.03, 0.52, size=24):
        i0 = int(m * SR)
        uz = min(int(0.08 * SR), len(t) - i0)
        if uz > 10:
            dt = np.arange(uz) / SR
            f = rng.uniform(2800, 7600)
            y[i0 : i0 + uz] += rng.uniform(0.08, 0.30) * np.sin(2 * np.pi * f * dt) * np.exp(-dt * 42.0)
    y = karanlik_yanki(y, sure=0.55, karisim=0.22, parlaklik=4500, tohum=420)
    return normalize_dbfs(yumusak_uc(y, 1.0, 45.0), -2.5)


def prizma_isik_yansima():
    """Işık kanıtı: far ışığı prizmaya vurunca cam kristali parlama tınısı."""
    t = zaman(1.15)
    env = (1.0 - np.exp(-t * 16.0)) * np.exp(-t * 2.8)
    y = (
        0.40 * np.sin(2 * np.pi * 1046.5 * t)
        + 0.32 * np.sin(2 * np.pi * 1567.98 * t + 0.5)
        + 0.24 * np.sin(2 * np.pi * 2093.0 * t + 1.1)
        + 0.16 * np.sin(2 * np.pi * 2637.0 * t + 1.7)
    ) * env
    y = karanlik_yanki(y, sure=0.8, karisim=0.35, parlaklik=5500, tohum=421)
    return normalize_dbfs(yumusak_uc(y, 6.0, 80.0), -4.0)


def fanus_kapanma():
    """Cam Fanus'un zemine tok ve içi boş cam rezonansıyla oturması."""
    rng = np.random.default_rng(422)
    t = zaman(0.68)
    cam = modal_vurus(np.maximum(t - 0.02, 0), [415, 1120, 2380, 3910], [16, 26, 48, 85], [0.55, 0.42, 0.26, 0.14]) * (t >= 0.02)
    oturus = lowpass(rng.standard_normal(len(t)), 340, order=2) * np.exp(-np.maximum(t - 0.02, 0) * 52.0) * (t >= 0.02) * 0.85
    y = karanlik_yanki(cam + oturus, sure=0.55, karisim=0.25, parlaklik=3600, tohum=422)
    return normalize_dbfs(yumusak_uc(y, 2.0, 50.0), -3.0)


def gramofon_kayit_dongu():
    """Dikişsiz 4 sn eski taş plak cızırtısı ve mekanik kurma dönüşü."""
    sure, ov = 4.0, 0.6
    n = int((sure + ov) * SR)
    t = np.arange(n, dtype=np.float64) / SR
    rng = np.random.default_rng(423)
    hisi = bandpass(rng.standard_normal(n), 750, 4400, order=2) * 0.26
    donus = (0.28 * np.sin(2 * np.pi * 78.0 * t) + 0.12 * np.sin(2 * np.pi * 156.0 * t)) * (
        0.85 + 0.15 * np.sin(2 * np.pi * 1.3 * t)
    )
    cit = np.zeros(n)
    for idx in rng.integers(0, n - 120, size=75):
        cit[idx : idx + 60] += rng.uniform(0.3, 1.1) * np.exp(-np.arange(60) / 14.0) * rng.choice([-1.0, 1.0])
    return normalize_dbfs(dongu_yap(hisi + donus + 0.55 * cit, ov), -10.5)


def ayna_parlama():
    """Ayna yakalaması: ışığın aynada kilitlenme anındaki cam harmonik parıltısı."""
    t = zaman(0.95)
    f_t = 740.0 + 740.0 * (1.0 - np.exp(-t * 5.5))
    faz = 2.0 * np.pi * np.cumsum(f_t) / SR
    env = (1.0 - np.exp(-t * 18.0)) * np.exp(-t * 3.1)
    y = (0.55 * np.sin(faz) + 0.30 * np.sin(faz * 1.5 + 0.4) + 0.15 * np.sin(faz * 2.5)) * env
    y = karanlik_yanki(y, sure=0.7, karisim=0.34, parlaklik=5200, tohum=424)
    return normalize_dbfs(yumusak_uc(y, 5.0, 75.0), -3.5)


def leyden_sarj_dongu():
    """Dikişsiz 2.5 sn Leyden Şişesi yüksek voltaj elektrostatik dolum vızıltısı."""
    sure, ov = 2.5, 0.5
    n = int((sure + ov) * SR)
    t = np.arange(n, dtype=np.float64) / SR
    rng = np.random.default_rng(425)
    viz = (
        0.45 * np.sin(2 * np.pi * 120.0 * t)
        + 0.30 * np.sin(2 * np.pi * 240.0 * t)
        + 0.22 * np.sin(2 * np.pi * 480.0 * t)
        + 0.16 * np.sin(2 * np.pi * 960.0 * t)
    ) * (0.78 + 0.22 * np.sin(2 * np.pi * 6.0 * t))
    kiv = np.zeros(n)
    for idx in rng.integers(0, n - 300, size=60):
        dt = np.arange(260) / SR
        kiv[idx : idx + 260] += rng.uniform(0.3, 1.0) * highpass(rng.standard_normal(260), 2600, order=2) * np.exp(-dt * 150.0)
    return normalize_dbfs(dongu_yap(viz + 0.60 * kiv, ov), -9.0)


def yakalama_basarisiz():
    """Yanlış alet ya da kaçış: alçalan uyumsuz sönüm + kaçış esintisi."""
    rng = np.random.default_rng(426)
    t = zaman(1.1)
    f_t = 310.0 * np.exp(-t * 2.2) + 65.0
    faz = 2.0 * np.pi * np.cumsum(f_t) / SR
    env = (1.0 - np.exp(-t * 20.0)) * np.exp(-t * 2.5)
    y = (0.55 * np.sin(faz) + 0.35 * np.sin(faz * 1.414 + 0.3)) * env
    kacis = bandpass(rng.standard_normal(len(t)), 280, 1800, order=2) * np.exp(-((t - 0.22) / 0.16) ** 2) * 0.45
    y = karanlik_yanki(y + kacis, sure=0.65, karisim=0.28, parlaklik=2400, tohum=426)
    return normalize_dbfs(yumusak_uc(y, 4.0, 70.0), -3.0)


# --- KALAN 8 YARATIK SES İMZASI (10/10 TAM KADRO) ---

def kobold_kikirdama():
    """Kobold: hızlı, yaramaz, tiz rezonanslı kıkırdama serisi."""
    rng = np.random.default_rng(430)
    t = zaman(1.3)
    y = np.zeros_like(t)
    heceler = [(0.08, 620), (0.21, 740), (0.33, 680), (0.45, 810), (0.58, 720), (0.74, 880), (0.90, 640)]
    for z0, f0 in heceler:
        dt = np.maximum(t - z0, 0.0)
        m = (t >= z0) & (t < z0 + 0.11)
        env = np.sin(np.pi * np.clip(dt / 0.11, 0, 1)) ** 1.3 * m
        f_h = f0 * (1.0 + 0.18 * np.sin(2 * np.pi * 12.0 * dt))
        ses = np.tanh(2.2 * np.sin(2 * np.pi * np.cumsum(f_h) / SR))
        y += bandpass(ses, 450, 2600, order=2) * env * 0.55
    y = karanlik_yanki(y, sure=0.55, karisim=0.30, parlaklik=3200, tohum=430)
    return normalize_dbfs(yumusak_uc(y, 5.0, 65.0), -3.5)


def gremlin_mekanik_tirmik():
    """Gremlin: metal gövde tırmalaması + kısa elektrik kıvılcımı."""
    rng = np.random.default_rng(431)
    t = zaman(1.4)
    y = np.zeros_like(t)
    for z0, uz in ((0.06, 0.34), (0.52, 0.28), (0.90, 0.32)):
        env = np.sin(np.pi * np.clip((t - z0) / uz, 0, 1)) ** 1.2 * (t >= z0) * (t <= z0 + uz)
        tirmik = bandpass(rng.standard_normal(len(t)), 1900, 5600, order=2) * env
        metal = np.sin(2 * np.pi * (2450.0 + 420.0 * np.sin(2 * np.pi * 16 * t)) * t) * env * 0.28
        y += 0.65 * tirmik + metal
    # Ortada kısa elektrik zıplaması
    kiv = highpass(rng.standard_normal(len(t)), 2400, order=2) * np.exp(-np.maximum(t - 0.82, 0) * 60.0) * (t >= 0.82) * 0.9
    y = karanlik_yanki(y + kiv, sure=0.45, karisim=0.22, parlaklik=4200, tohum=431)
    return normalize_dbfs(yumusak_uc(y, 4.0, 60.0), -3.0)


def ifrit_alev_harlama():
    """Ifrit: ani sıcak ateş harlaması + kor çıtırtıları."""
    rng = np.random.default_rng(432)
    t = zaman(1.8)
    env = (1.0 - np.exp(-np.maximum(t - 0.04, 0) * 14.0)) * np.exp(-np.maximum(t - 0.24, 0) * 2.1) * (t >= 0.04)
    har = lowpass(rng.standard_normal(len(t)), 620.0, order=2) * env * 1.1
    alev = bandpass(rng.standard_normal(len(t)), 420, 2100, order=2) * env * 0.65
    kor = np.zeros_like(t)
    for idx in rng.integers(int(0.1 * SR), int(1.5 * SR), size=42):
        dt = np.arange(min(180, len(t) - idx)) / SR
        kor[idx : idx + len(dt)] += rng.uniform(0.25, 0.85) * highpass(rng.standard_normal(len(dt)), 3000, order=2) * np.exp(-dt * 160.0)
    y = karanlik_yanki(har + alev + 0.55 * kor, sure=0.8, karisim=0.28, parlaklik=2600, tohum=432)
    return normalize_dbfs(yumusak_uc(y, 6.0, 90.0), -2.5)


def barghest_uluma():
    """Barghest: uzak, karanlık, ürkütücü kara köpek uluması."""
    rng = np.random.default_rng(433)
    t = zaman(2.6)
    # 210 Hz -> 370 Hz yükseliş -> 260 Hz uzun iniş + doğal vibrato
    egri = np.sin(np.pi * np.clip(t / 2.35, 0, 1)) ** 0.75
    f_t = 195.0 + 175.0 * egri + 7.5 * np.sin(2 * np.pi * 5.2 * t) * egri
    faz = 2.0 * np.pi * np.cumsum(f_t) / SR
    env = (1.0 - np.exp(-t * 3.2)) * np.exp(-np.maximum(t - 1.55, 0) * 2.6)
    ul = (0.65 * np.sin(faz) + 0.30 * np.sin(faz * 2.0 + 0.4) + 0.14 * np.sin(faz * 3.0))
    ul = bandpass(np.tanh(ul * 1.9), 180, 1650, order=2) * env
    nefes = bandpass(rng.standard_normal(len(t)), 350, 1200, order=2) * env * 0.16
    y = karanlik_yanki(ul + nefes, sure=1.35, karisim=0.48, parlaklik=1900, tohum=433)
    return normalize_dbfs(yumusak_uc(y, 15.0, 130.0), -3.0)


def changeling_fisilti():
    """Changeling: faz kaymış ikiz fısıltı / sahte kopya yankısı."""
    rng = np.random.default_rng(434)
    t = zaman(1.9)
    n1 = bandpass(rng.standard_normal(len(t)), 680, 2400, order=2)
    n2 = bandpass(rng.standard_normal(len(t)), 1400, 4200, order=2)
    env = (
        np.exp(-((t - 0.45) / 0.24) ** 2)
        + 0.85 * np.exp(-((t - 1.10) / 0.28) ** 2)
    )
    fisi = (n1 * 0.7 + n2 * 0.4) * env
    # İkiz gecikme (90 ms) + hafif perde kayması hissi
    gecikme = int(0.092 * SR)
    ikiz = np.roll(fisi, gecikme) * 0.65
    ikiz[:gecikme] = 0.0
    y = karanlik_yanki(fisi + ikiz, sure=0.95, karisim=0.40, parlaklik=3400, tohum=434)
    return normalize_dbfs(yumusak_uc(y, 12.0, 100.0), -4.0)


def lampad_ezgi():
    """Lampad: karanlıkta cezbeden, ürkütücü minör nefesli/vokal ezgi (3.2s)."""
    rng = np.random.default_rng(435)
    t = zaman(3.2)
    # A minör gizemli 4 notalık çağrı (A4 -> C5 -> B4 -> E4)
    notalar = [(0.10, 0.72, 440.0), (0.84, 0.68, 523.25), (1.54, 0.62, 493.88), (2.18, 0.90, 329.63)]
    y = np.zeros_like(t)
    for bas, uz, f in notalar:
        dt = np.maximum(t - bas, 0.0)
        m = (t >= bas) & (t < bas + uz)
        env = np.sin(np.pi * np.clip(dt / uz, 0, 1)) ** 1.15 * m
        vib = f * (1.0 + 0.012 * np.sin(2 * np.pi * 5.0 * dt))
        faz = 2.0 * np.pi * np.cumsum(vib) / SR
        ses = (0.70 * np.sin(faz) + 0.22 * np.sin(faz * 2.0) + 0.08 * np.sin(faz * 3.0)) * env
        nefes = bandpass(rng.standard_normal(len(t)), f * 0.85, f * 1.4, order=2) * env * 0.16
        y += ses + nefes
    y = karanlik_yanki(y, sure=1.45, karisim=0.50, parlaklik=2600, tohum=435)
    return normalize_dbfs(yumusak_uc(y, 15.0, 140.0), -4.0)


def kikimora_tikirtilar():
    """Kikimora: huzursuz edici hızlı tırnak/ahşap tıkırtıları + ince iğ vızıltısı."""
    rng = np.random.default_rng(436)
    t = zaman(1.9)
    y = np.zeros_like(t)
    # İki seri hızlı tıkırtı (parmak/ahşap vurma)
    vuruslar = [0.08, 0.16, 0.23, 0.31, 0.38, 0.96, 1.03, 1.10, 1.18, 1.26, 1.33, 1.41]
    for z0 in vuruslar:
        dt = np.maximum(t - z0, 0.0)
        m = t >= z0
        f1 = rng.uniform(760, 1080)
        tik = modal_vurus(dt, [f1, f1 * 2.15, f1 * 3.4], [65, 115, 185], [0.55, 0.32, 0.18]) * m
        y += tik * rng.uniform(0.65, 1.0)
    # Altta çok hafif dönen iğ hışırtısı
    ig = bandpass(rng.standard_normal(len(t)), 1400, 3200, order=2) * (0.5 + 0.5 * np.sin(2 * np.pi * 6.5 * t)) * 0.07
    y = karanlik_yanki(y + ig, sure=0.55, karisim=0.28, parlaklik=3500, tohum=436)
    return normalize_dbfs(yumusak_uc(y, 4.0, 75.0), -3.5)


def wisp_titresim():
    """Wisp: ince, yüksek frekanslı, kaçışan bataklık ışığı titremesi."""
    t = zaman(1.6)
    env = np.sin(np.pi * np.clip(t / 1.55, 0, 1)) ** 1.3
    tit = 0.55 + 0.45 * np.sin(2 * np.pi * 13.5 * t)
    f_t = 1320.0 + 620.0 * np.sin(2 * np.pi * 1.4 * t) + 90.0 * np.sin(2 * np.pi * 19.0 * t)
    faz = 2.0 * np.pi * np.cumsum(f_t) / SR
    y = (0.55 * np.sin(faz) + 0.28 * np.sin(faz * 1.5 + 0.5) + 0.14 * np.sin(faz * 2.2)) * env * tit
    y = karanlik_yanki(y, sure=0.9, karisim=0.42, parlaklik=5400, tohum=437)
    return normalize_dbfs(yumusak_uc(y, 10.0, 100.0), -4.5)


EK_SESLER = [
    ("muzik_ofis_normal_dongu", muzik_ofis_normal_dongu, True),
    ("muzik_ofis_tasma_dongu", muzik_ofis_tasma_dongu, True),
    ("motor_robot_dongu", motor_robot_dongu, True),
    ("ofis_floresan_dongu", ofis_floresan_dongu, True),
    ("rapor_daktilo_tus", rapor_daktilo_tus, False),
    ("rapor_damga", rapor_damga, False),
    ("eposta_bildirim", eposta_bildirim, False),
    ("portal_acilis", portal_acilis, False),
    ("kule_saklan", kule_saklan, False),
    ("kule_tamir_dongu", kule_tamir_dongu, True),
    ("donanim_uyari_bip", donanim_uyari_bip, False),
    ("fren_uyari", fren_uyari, False),
    ("batarya_dusuk", batarya_dusuk, False),
    ("telsiz_cizirti_kisa", telsiz_cizirti_kisa, False),
    ("ampul_patlama", ampul_patlama, False),
    ("prizma_isik_yansima", prizma_isik_yansima, False),
    ("fanus_kapanma", fanus_kapanma, False),
    ("gramofon_kayit_dongu", gramofon_kayit_dongu, True),
    ("ayna_parlama", ayna_parlama, False),
    ("leyden_sarj_dongu", leyden_sarj_dongu, True),
    ("yakalama_basarisiz", yakalama_basarisiz, False),
    ("kobold_kikirdama", kobold_kikirdama, False),
    ("gremlin_mekanik_tirmik", gremlin_mekanik_tirmik, False),
    ("ifrit_alev_harlama", ifrit_alev_harlama, False),
    ("barghest_uluma", barghest_uluma, False),
    ("changeling_fisilti", changeling_fisilti, False),
    ("lampad_ezgi", lampad_ezgi, False),
    ("kikimora_tikirtilar", kikimora_tikirtilar, False),
    ("wisp_titresim", wisp_titresim, False),
]


def main():
    os.makedirs(CIKTI_DIR, exist_ok=True)
    uretilen = []
    print(f"{'Dosya':<30} {'Süre':>6} {'Tepe dB':>8} {'RMS dB':>8} {'Döngü Dikiş':>12}")
    print("-" * 70)
    for ad, fn, dongu in EK_SESLER:
        x = fn()
        yol = os.path.join(CIKTI_DIR, f"{ad}.wav")
        wav_yaz(yol, x)
        peak_db = 20.0 * math.log10(max(float(np.max(np.abs(x))), 1e-9))
        rms_db = 20.0 * math.log10(max(float(np.sqrt(np.mean(x * x))), 1e-9))
        dikis = abs(float(x[0] - x[-1])) if dongu else 0.0
        dikis_str = f"{dikis:.4f} (OK)" if dongu else "-"
        print(f"{ad + '.wav':<30} {len(x)/SR:5.2f}s {peak_db:7.1f}  {rms_db:7.1f}  {dikis_str:>12}")
        uretilen.append((ad, x, dongu))

    if OZET_PNG:
        import matplotlib
        matplotlib.use("Agg")
        import matplotlib.pyplot as plt

        fig, axes = plt.subplots(6, 5, figsize=(16, 12), facecolor="#0d1117")
        fig.suptitle("Stillhouse Ek Ses & Müzik Paketi — 29 WAV Dalga Formu", color="#f4e6c8", fontsize=14, fontweight="bold")
        for idx, ax in enumerate(axes.flat):
            if idx >= len(uretilen):
                ax.axis("off")
                continue
            ad, x, dongu = uretilen[idx]
            tt = np.arange(len(x)) / SR
            step = max(len(x) // 700, 1)
            renk = "#f0b44c" if dongu else "#6ec1e4"
            ax.plot(tt[::step], x[::step], color=renk, linewidth=0.7)
            ax.set_facecolor("#151b24")
            ax.set_ylim(-1.05, 1.05)
            ax.set_title(f"{ad} ({len(x)/SR:.1f}s)" + (" [DÖNGÜ]" if dongu else ""), color="#e8ecf2", fontsize=7.5, pad=3)
            ax.tick_params(colors="#7d8794", labelsize=6)
            for sp in ax.spines.values():
                sp.set_color("#293241")
        plt.tight_layout(rect=[0, 0, 1, 0.96])
        os.makedirs(os.path.dirname(OZET_PNG), exist_ok=True)
        plt.savefig(OZET_PNG, dpi=130, facecolor=fig.get_facecolor())
        print("\nDalga formu özeti yazıldı:", OZET_PNG)


if __name__ == "__main__":
    main()
