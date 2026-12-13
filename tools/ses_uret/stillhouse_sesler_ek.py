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
    formant_filtre,
    girtlak_darbe,
    highpass,
    karanlik_yanki,
    lowpass,
    modal_vurus,
    normalize_dbfs,
    ters_yanki,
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
    """Elektrik kanıtı: keskin elektrik ark patlaması + yere saçılan gerçekçi cam kırıkları."""
    rng = np.random.default_rng(420)
    t = zaman(0.92)
    sub = np.sin(2.0 * np.pi * 92.0 * t) * np.exp(-t * 48.0) * 0.65
    pat = bandpass(rng.standard_normal(len(t)), 380, 6400, order=2) * np.exp(-np.maximum(t - 0.006, 0) * 90.0) * (t >= 0.006)
    ark = highpass(rng.standard_normal(len(t)), 2800, order=2) * np.exp(-np.maximum(t - 0.005, 0) * 32.0) * (t >= 0.005) * 0.55
    y = sub + 1.20 * pat + ark
    # 38 küçük cam parçası şıngırtısı (başta yoğun, sonra yere düşen tek tük kırıklar)
    for m in rng.beta(1.5, 3.2, size=38) * 0.72 + 0.025:
        i0 = int(m * SR)
        uz = min(int(0.11 * SR), len(t) - i0)
        if uz > 12:
            dt = np.arange(uz) / SR
            f = rng.uniform(2900, 8600)
            y[i0 : i0 + uz] += rng.uniform(0.08, 0.34) * (
                np.sin(2 * np.pi * f * dt) + 0.4 * np.sin(2 * np.pi * f * 1.58 * dt)
            ) * np.exp(-dt * 38.0)
    y = karanlik_yanki(y, sure=0.65, karisim=0.25, parlaklik=5200, tohum=420)
    return normalize_dbfs(yumusak_uc(y, 1.0, 55.0), -2.0)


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


# --- KALAN 8 YARATIK SES İMZASI (10/10 ORGANİK FORMANT + FOLEY KADRO) ---

def kobold_kikirdama():
    """Kobold: hırıltılı yaramaz cin kıkırdaması (vokal formant) + zeminde hızlı pençe tıkırtısı (1.65s)."""
    rng = np.random.default_rng(430)
    t = zaman(1.65)
    y = np.zeros_like(t)
    # 7 nefesli, tiz ve hırıltılı kıkırdama hecesi (hı-hi-hi-he-hi-ha)
    heceler = [(0.08, 360, 0.11), (0.21, 440, 0.10), (0.33, 410, 0.10), (0.45, 510, 0.12), (0.60, 460, 0.11), (0.74, 540, 0.13), (0.91, 390, 0.14)]
    for z0, f0, uz in heceler:
        dt = np.maximum(t - z0, 0.0)
        m = (t >= z0) & (t < z0 + uz)
        env = np.sin(np.pi * np.clip(dt / uz, 0, 1)) ** 1.15 * m
        f_h = f0 * (1.0 - 0.14 * np.clip(dt / uz, 0, 1) + 0.08 * np.sin(2 * np.pi * 16.0 * dt))
        faz = 2.0 * np.pi * np.cumsum(f_h) / SR
        ses = girtlak_darbe(faz, parlaklik=8)
        nefes = rng.standard_normal(len(t)) * 0.45
        hece = formant_filtre(np.tanh((ses + nefes) * 1.6), [680, 1680, 2950], [220, 420, 680], [0.75, 0.85, 0.45])
        y += hece * env * 0.90
    # Peşinden karanlıkta kaçışan 8 minik tırnak/adım tıkırtısı
    for k_i, z0 in enumerate([1.06, 1.12, 1.18, 1.24, 1.31, 1.38, 1.45, 1.52]):
        dt = np.maximum(t - z0, 0.0)
        m = t >= z0
        adim = modal_vurus(dt, [920 + k_i * 40, 2400], [95, 175], [0.30, 0.22]) * m * (1.0 - k_i * 0.09)
        y += adim * 0.55
    y = karanlik_yanki(y, sure=0.65, karisim=0.32, parlaklik=3400, tohum=430)
    return normalize_dbfs(yumusak_uc(y, 5.0, 70.0), -2.5)


def gremlin_mekanik_tirmik():
    """Gremlin: sert metal gövde tırmalaması + hırıltılı diş tıkırtısı + keskin elektrik arkı (1.75s)."""
    rng = np.random.default_rng(431)
    t = zaman(1.75)
    y = np.zeros_like(t)
    # 3 keskin metal üstünde tırnak kazıması
    for z0, uz, f_base in ((0.06, 0.34, 1950.0), (0.48, 0.30, 2380.0), (0.86, 0.38, 1780.0)):
        dt = np.maximum(t - z0, 0.0)
        env = np.sin(np.pi * np.clip(dt / uz, 0, 1)) ** 1.1 * (t >= z0) * (t <= z0 + uz)
        ham = rng.standard_normal(len(t))
        tirmik = formant_filtre(ham, [f_base, f_base * 1.62, f_base * 2.45], [240, 380, 620], [0.85, 0.65, 0.45]) * env
        metal = girtlak_darbe(2.0 * np.pi * np.cumsum(f_base * (1.0 + 0.16 * np.sin(2 * np.pi * 22 * t))) / SR, parlaklik=3) * env * 0.22
        y += 0.90 * tirmik + metal
    # Arada hızlı mekanik çene/diş tıkırtısı
    for z0 in (0.40, 0.44, 0.80, 0.83, 1.28, 1.32, 1.36):
        dt = np.maximum(t - z0, 0.0)
        m = t >= z0
        y += modal_vurus(dt, [1250, 3100], [110, 210], [0.35, 0.25]) * m * 0.65
    # Sert elektrik arkı zıplaması (1.26s)
    dt_k = np.maximum(t - 1.24, 0.0)
    ark = bandpass(rng.standard_normal(len(t)), 1400, 7400, order=2) * np.exp(-dt_k * 28.0) * (t >= 1.24)
    ark *= 0.65 + 0.35 * np.sign(np.sin(2 * np.pi * 95 * t))
    y = karanlik_yanki(y + 0.85 * ark, sure=0.55, karisim=0.25, parlaklik=4600, tohum=431)
    return normalize_dbfs(yumusak_uc(y, 4.0, 65.0), -2.5)


def ifrit_alev_harlama():
    """Ifrit: derin fırın patlaması, uğuldayan alev hırlaması ve çıtırdayan korlar (2.15s)."""
    rng = np.random.default_rng(432)
    t = zaman(2.15)
    env = (1.0 - np.exp(-np.maximum(t - 0.04, 0) * 16.0)) * np.exp(-np.maximum(t - 0.26, 0) * 1.85) * (t >= 0.04)
    # 1) Derin alev parlaması sub-bas darbesi (95 Hz -> 38 Hz)
    sub = np.sin(2.0 * np.pi * np.cumsum(38.0 + 58.0 * np.exp(-np.maximum(t - 0.04, 0) * 9.0)) / SR) * np.exp(-np.maximum(t - 0.04, 0) * 5.2) * (t >= 0.04) * 0.95
    # 2) Uğuldayan fırın alevi + derinden ateşli gırtlak titreşimi
    har = lowpass(rng.standard_normal(len(t)), 540.0, order=2) * env * 1.25
    alev = formant_filtre(rng.standard_normal(len(t)), [380, 920, 2100], [220, 480, 950], [0.85, 0.55, 0.32]) * env
    gur = girtlak_darbe(2.0 * np.pi * 64.0 * t, parlaklik=5)
    gur = lowpass(np.tanh(gur * 2.0), 280.0, order=2) * env * 0.42
    # 3) Canlı çıtırdayan kor kıvılcımları
    kor = np.zeros_like(t)
    for idx in rng.integers(int(0.08 * SR), int(1.85 * SR), size=65):
        uz = min(220, len(t) - idx)
        dt = np.arange(uz) / SR
        kor[idx : idx + uz] += rng.uniform(0.22, 0.95) * highpass(rng.standard_normal(uz), 2800, order=2) * np.exp(-dt * 150.0)
    y = karanlik_yanki(sub + har + alev + gur + 0.65 * kor, sure=0.95, karisim=0.30, parlaklik=2800, tohum=432)
    return normalize_dbfs(yumusak_uc(y, 6.0, 100.0), -2.0)


def barghest_uluma():
    """Barghest: göğüsten gelen yırtıcı kara köpek hırlaması + karanlık koridor uluması (2.9s)."""
    rng = np.random.default_rng(433)
    t = zaman(2.9)
    # 1) İlk 0.75s: derin yırtıcı köpek hırlaması (68 Hz gırtlak + göğüs formantları)
    hir_env = np.sin(np.pi * np.clip((t - 0.04) / 0.85, 0, 1)) ** 1.1 * (t >= 0.04) * (t <= 0.89)
    f_hir = 74.0 - 12.0 * np.clip(t / 0.8, 0, 1) + 4.5 * np.sin(2.0 * np.pi * 24.0 * t)
    hir = girtlak_darbe(2.0 * np.pi * np.cumsum(f_hir) / SR, parlaklik=9)
    hir = formant_filtre(np.tanh(hir * 2.4) + rng.standard_normal(len(t)) * 0.25, [190, 480, 1080], [110, 220, 380], [1.1, 0.85, 0.45]) * hir_env
    # 2) 0.55s -> 2.65s: güçlü, organik kurt/köpek uluması (gerçek vokal formantlı)
    dt_u = np.maximum(t - 0.55, 0.0)
    mu = (t >= 0.55) & (t <= 2.70)
    egri = np.sin(np.pi * np.clip(dt_u / 2.15, 0, 1)) ** 0.72 * mu
    f_u = 185.0 + 195.0 * egri + 6.5 * np.sin(2 * np.pi * 5.4 * dt_u) * egri
    faz_u = 2.0 * np.pi * np.cumsum(f_u) / SR
    ul_ham = girtlak_darbe(faz_u, parlaklik=7)
    ul_env = (1.0 - np.exp(-dt_u * 4.5)) * np.exp(-np.maximum(dt_u - 1.35, 0) * 2.4) * mu
    ul = formant_filtre(np.tanh(ul_ham * 1.85), [440, 920, 1650], [210, 340, 520], [1.05, 0.65, 0.25]) * ul_env
    nefes = formant_filtre(rng.standard_normal(len(t)), [420, 1150], [220, 480], [0.28, 0.16]) * ul_env
    y = karanlik_yanki(0.95 * hir + 1.05 * ul + nefes, sure=1.45, karisim=0.48, parlaklik=2100, tohum=433)
    return normalize_dbfs(yumusak_uc(y, 12.0, 140.0), -2.5)


def changeling_fisilti():
    """Changeling: ters yankılı yaklaşan ikiz fısıltılar (sanki iki kişi aynı anda fısıldıyor, 2.3s)."""
    rng = np.random.default_rng(434)
    t = zaman(2.3)
    # 3 ayrı ünlü formant hecesi (şş-aa ... ee-ss ... hh-uu)
    ham1 = rng.standard_normal(len(t))
    ham2 = rng.standard_normal(len(t))
    e1 = np.exp(-((t - 0.52) / 0.18) ** 2)
    e2 = np.exp(-((t - 1.08) / 0.22) ** 2) * 0.92
    e3 = np.exp(-((t - 1.62) / 0.20) ** 2) * 0.80
    s1 = formant_filtre(ham1, [750, 1450, 3600], [190, 320, 900], [0.75, 0.70, 0.55]) * e1
    s2 = formant_filtre(ham1, [480, 2150, 4200], [150, 380, 950], [0.60, 0.85, 0.50]) * e2
    s3 = formant_filtre(ham2, [580, 1280, 2850], [170, 280, 750], [0.72, 0.65, 0.42]) * e3
    fisi = s1 + s2 + s3
    # İkiz ses: 85 ms gecikmeli, hafif daha ince formantlı ikinci fısıltı (kopya hissi!)
    gec = int(0.085 * SR)
    ikiz = np.roll(formant_filtre(fisi, [920, 2450, 4600], [280, 520, 1100], [0.65, 0.75, 0.45]), gec)
    ikiz[:gec] = 0.0
    y = ters_yanki(fisi + 0.72 * ikiz, sure=0.45, karisim=0.32, parlaklik=3200, tohum=434)
    y = karanlik_yanki(y, sure=1.1, karisim=0.42, parlaklik=3600, tohum=444)
    return normalize_dbfs(yumusak_uc(y, 12.0, 120.0), -3.0)


def lampad_ezgi():
    """Lampad: karanlıkta cezbeden, ürkütücü koro/soprano ağıt ezgisi + uzak meşale hışırtısı (3.4s)."""
    rng = np.random.default_rng(435)
    t = zaman(3.4)
    # A armonik minör ürpertici çağrı (A4 -> C5 -> B4 -> G#4 -> A4)
    notalar = [(0.12, 0.68, 440.0), (0.76, 0.64, 523.25), (1.36, 0.58, 493.88), (1.92, 0.62, 415.30), (2.48, 0.82, 440.0)]
    y = np.zeros_like(t)
    for bas, uz, f in notalar:
        dt = np.maximum(t - bas, 0.0)
        m = (t >= bas) & (t < bas + uz)
        env = np.sin(np.pi * np.clip(dt / uz, 0, 1)) ** 1.15 * m
        # Çift sesli hafif detune koro (hayalet soprano tınısı)
        vib1 = f * (1.0 + 0.011 * np.sin(2 * np.pi * 5.2 * dt))
        vib2 = f * 1.004 * (1.0 + 0.013 * np.sin(2 * np.pi * 4.7 * dt + 1.1))
        ses = 0.62 * girtlak_darbe(2.0 * np.pi * np.cumsum(vib1) / SR, parlaklik=5) + 0.42 * girtlak_darbe(2.0 * np.pi * np.cumsum(vib2) / SR, parlaklik=5)
        ses = formant_filtre(ses, [480, 1080, 2650], [220, 380, 620], [1.0, 0.70, 0.30]) * env
        nefes = formant_filtre(rng.standard_normal(len(t)), [f, f * 2.1], [180, 380], [0.22, 0.14]) * env
        y += ses + nefes
    # Altta çok ince meşale alevi çıtırtısı
    mesale = bandpass(rng.standard_normal(len(t)), 600, 2600, order=2) * 0.04
    y = karanlik_yanki(y + mesale, sure=1.6, karisim=0.52, parlaklik=3000, tohum=435)
    return normalize_dbfs(yumusak_uc(y, 18.0, 160.0), -3.0)


def kikimora_tikirtilar():
    """Kikimora: huzursuz edici düzensiz tırnak tıkırtısı + eski döşeme gıcırtısı + çıkrık hışırtısı (2.2s)."""
    rng = np.random.default_rng(436)
    t = zaman(2.2)
    y = np.zeros_like(t)
    # Örümcek gibi hızlı düzensiz 15 tırnak/ahşap vuruşu
    vuruslar = [0.06, 0.12, 0.19, 0.25, 0.33, 0.38, 0.92, 0.98, 1.03, 1.10, 1.16, 1.24, 1.31, 1.37, 1.46]
    for k_i, z0 in enumerate(vuruslar):
        dt = np.maximum(t - z0, 0.0)
        m = t >= z0
        f1 = rng.uniform(720, 1180)
        tik = modal_vurus(dt, [f1, f1 * 2.18, f1 * 3.55], [75, 130, 210], [0.58, 0.36, 0.22]) * m
        kuru = bandpass(rng.standard_normal(len(t)), 1800, 5600, order=2) * np.exp(-dt * 210.0) * m * 0.38
        y += (tik + kuru) * rng.uniform(0.65, 1.05)
    # Ortada gerilimli ahşap gıcırtısı (0.50..0.88s)
    dt_g = np.maximum(t - 0.50, 0.0)
    mg = (t >= 0.50) & (t <= 0.88)
    f_g = 240.0 + 110.0 * np.sin(2.0 * np.pi * 4.5 * dt_g)
    gic = girtlak_darbe(2.0 * np.pi * np.cumsum(f_g) / SR, parlaklik=6)
    gic = formant_filtre(gic, [380, 920, 1850], [140, 280, 480], [0.65, 0.55, 0.30]) * np.sin(np.pi * np.clip(dt_g / 0.38, 0, 1)) * mg * 0.42
    # İnce dönen iğ/çıkrık hışırtısı
    ig = bandpass(rng.standard_normal(len(t)), 1500, 3800, order=2) * (0.5 + 0.5 * np.sin(2 * np.pi * 7.5 * t)) * 0.09
    y = karanlik_yanki(y + gic + ig, sure=0.65, karisim=0.30, parlaklik=3800, tohum=436)
    return normalize_dbfs(yumusak_uc(y, 4.0, 85.0), -2.5)


def wisp_titresim():
    """Wisp: ince kristal cam armonik parıltısı + narin elektrostatik bataklık çıtırtısı (1.9s)."""
    rng = np.random.default_rng(437)
    t = zaman(1.9)
    env = np.sin(np.pi * np.clip(t / 1.85, 0, 1)) ** 1.35
    # Narin cam armonikası akoru (E6, B6, F#7 hafif pırıltı — UFO lazeri değil!)
    parilti = (
        0.48 * np.sin(2.0 * np.pi * 1318.5 * t + 0.4 * np.sin(2 * np.pi * 2.1 * t))
        + 0.32 * np.sin(2.0 * np.pi * 1975.5 * t + 0.3 * np.sin(2 * np.pi * 3.4 * t))
        + 0.22 * np.sin(2.0 * np.pi * 2637.0 * t + 0.5 * np.sin(2 * np.pi * 4.8 * t))
    ) * env * (0.72 + 0.28 * np.sin(2 * np.pi * 5.5 * t))
    # İnce soğuk elektrostatik kıvılcım taneleri
    stat = np.zeros_like(t)
    for idx in rng.integers(int(0.10 * SR), int(1.65 * SR), size=50):
        uz = min(150, len(t) - idx)
        dt = np.arange(uz) / SR
        stat[idx : idx + uz] += rng.uniform(0.14, 0.55) * np.sin(2 * np.pi * rng.uniform(3400, 7400) * dt) * np.exp(-dt * 210.0)
    hava = bandpass(rng.standard_normal(len(t)), 1400, 4200, order=2) * env * 0.16
    y = karanlik_yanki(parilti + 0.55 * stat + hava, sure=1.15, karisim=0.45, parlaklik=5800, tohum=437)
    return normalize_dbfs(yumusak_uc(y, 12.0, 120.0), -3.5)


# --- YENİ KORKU & ETKİLEŞİM SES EFEKTLERİ (6 EK WAV) ---

def yaratik_belirme():
    """Yaratık karanlıkta belirdiğinde derin sub-bas düşüşü + soğuk hava dalgası (1.35s)."""
    rng = np.random.default_rng(450)
    t = zaman(1.35)
    # Sub-bas düşüş (88 Hz -> 34 Hz)
    sub = np.sin(2.0 * np.pi * np.cumsum(34.0 + 54.0 * np.exp(-t * 3.6)) / SR) * (1.0 - np.exp(-t * 22.0)) * np.exp(-t * 2.4) * 0.95
    # Ters yankılı soğuk esinti
    hava = formant_filtre(rng.standard_normal(len(t)), [340, 880, 2100], [180, 380, 800], [0.65, 0.45, 0.25]) * np.exp(-((t - 0.24) / 0.16) ** 2)
    y = ters_yanki(sub + 0.72 * hava, sure=0.35, karisim=0.25, parlaklik=2000, tohum=450)
    y = karanlik_yanki(y, sure=0.95, karisim=0.38, parlaklik=2200, tohum=451)
    return normalize_dbfs(yumusak_uc(y, 6.0, 95.0), -3.0)


def yaratik_saldiri_uyari():
    """Yaratık saldırıya geçtiğinde keskin korku gerilim yükselişi + tok darbe (1.15s)."""
    rng = np.random.default_rng(452)
    t = zaman(1.15)
    # Uyumsuz gerilim yaylı/metalik yükseliş (triton: 233 Hz + 330 Hz + 659 Hz)
    env = (1.0 - np.exp(-t * 18.0)) * np.exp(-np.maximum(t - 0.18, 0) * 3.1)
    f1 = 233.0 * (1.0 + 0.10 * np.clip(t / 0.5, 0, 1))
    f2 = 330.0 * (1.0 + 0.14 * np.clip(t / 0.5, 0, 1))
    yay = girtlak_darbe(2.0 * np.pi * np.cumsum(f1) / SR, parlaklik=5) * 0.55 + girtlak_darbe(2.0 * np.pi * np.cumsum(f2) / SR, parlaklik=6) * 0.48
    yay = bandpass(np.tanh(yay * 1.9), 220, 3200, order=2) * env
    sub = np.sin(2.0 * np.pi * np.cumsum(105.0 * np.exp(-t * 10.0) + 38.0) / SR) * np.exp(-t * 4.5) * 1.05
    hava = bandpass(rng.standard_normal(len(t)), 500, 2800, order=2) * np.exp(-t * 5.5) * 0.42
    y = karanlik_yanki(sub + 0.78 * yay + hava, sure=0.95, karisim=0.40, parlaklik=2800, tohum=452)
    return normalize_dbfs(yumusak_uc(y, 3.0, 90.0), -2.0)


def kalp_atisi_dongu():
    """Dikişsiz 1.8 sn boğuk gerçekçi çift vuruşlu kalp atışı (yüksek tehlike ve son canda)."""
    sure = 1.8
    t = zaman(sure)
    y = np.zeros_like(t)
    # 0.90 sn'de bir lub-dub (iki tam döngü -> 0 dikiş!)
    for baz in (0.08, 0.98):
        for offset, f_bas, kaz in ((0.0, 62.0, 1.0), (0.21, 52.0, 0.72)):
            z0 = baz + offset
            dt = np.maximum(t - z0, 0.0)
            m = t >= z0
            f = f_bas * np.exp(-dt * 14.0) + 26.0
            v = np.sin(2.0 * np.pi * np.cumsum(f) / SR) * (1.0 - np.exp(-dt * 95.0)) * np.exp(-dt * 16.0) * m
            y += kaz * v
    y = lowpass(y, 165.0, order=2)
    return normalize_dbfs(y, -5.5)


def alet_birak():
    """Tür aletini yere bırakma: tok ahşap/zemin oturuşu + hafif pirinç/cam tınısı (0.36s)."""
    rng = np.random.default_rng(453)
    t = zaman(0.36)
    otur = lowpass(rng.standard_normal(len(t)), 340.0, order=2) * np.exp(-np.maximum(t - 0.01, 0) * 55.0) * (t >= 0.01) * 0.95
    pirinc = modal_vurus(np.maximum(t - 0.012, 0), [360, 1080, 2640], [32, 65, 120], [0.50, 0.32, 0.18]) * (t >= 0.012)
    tik2 = modal_vurus(np.maximum(t - 0.075, 0), [480, 1420], [50, 95], [0.25, 0.16]) * (t >= 0.075)
    y = karanlik_yanki(otur + 0.65 * pirinc + tik2, sure=0.30, karisim=0.16, parlaklik=3200, tohum=453)
    return normalize_dbfs(yumusak_uc(y, 1.5, 28.0), -3.5)


def alet_al():
    """Yerden alet geri alma: pirinç kıskaç kapanış tıkı + kısa yukarı tını (0.28s)."""
    rng = np.random.default_rng(454)
    t = zaman(0.28)
    tik = bandpass(rng.standard_normal(len(t)), 1400, 5200, order=2) * np.exp(-np.maximum(t - 0.005, 0) * 160.0) * (t >= 0.005)
    kanca = modal_vurus(np.maximum(t - 0.008, 0), [720, 1680, 3420], [55, 95, 155], [0.45, 0.34, 0.20]) * (t >= 0.008)
    kilit = modal_vurus(np.maximum(t - 0.055, 0), [1040, 2180], [45, 85], [0.35, 0.22]) * (t >= 0.055)
    return normalize_dbfs(yumusak_uc(0.80 * tik + 0.65 * kanca + 0.60 * kilit, 1.5, 22.0), -3.5)


def ev_gicirti():
    """Eski karanlık evde uzaktan duyulan gerçekçi ahşap döşeme gıcırtısı (1.9s)."""
    rng = np.random.default_rng(455)
    t = zaman(1.9)
    # 2 aşamalı yavaş gerilen ahşap sürtünme darbesi
    env = np.exp(-((t - 0.55) / 0.28) ** 2) + 0.65 * np.exp(-((t - 1.12) / 0.24) ** 2)
    f_t = 145.0 + 95.0 * np.sin(2.0 * np.pi * 0.9 * t) + 18.0 * np.sin(2.0 * np.pi * 7.5 * t)
    faz = 2.0 * np.pi * np.cumsum(f_t) / SR
    tahta = girtlak_darbe(faz, parlaklik=8)
    tahta = formant_filtre(np.tanh(tahta * 2.1), [260, 640, 1480], [110, 240, 420], [0.90, 0.70, 0.35]) * env
    y = karanlik_yanki(tahta, sure=1.15, karisim=0.48, parlaklik=2100, tohum=455)
    return normalize_dbfs(yumusak_uc(y, 15.0, 120.0), -6.5)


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
    ("yaratik_belirme", yaratik_belirme, False),
    ("yaratik_saldiri_uyari", yaratik_saldiri_uyari, False),
    ("kalp_atisi_dongu", kalp_atisi_dongu, True),
    ("alet_birak", alet_birak, False),
    ("alet_al", alet_al, False),
    ("ev_gicirti", ev_gicirti, False),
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
