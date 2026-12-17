"""His katmanının sesleri: kule çanı, eğitim tıkı, Tılsım eşiği, yutulma, tüplü ekran, bulunan eşya,
evin kendi sesleri (saat, boru, telefon, radyo, kapı, rüzgâr, buzdolabı, voltaj) ve gecenin hâli
(gök, tren, araba, döşeme, yağmur ve rüzgâr döngüsü). Hepsi kodla üretilir, dış kayıt kullanılmaz.

Kullanım:  python tools/ses_uret/stillhouse_sesler_his.py [ad ad ...]
Çıktı:     unity/Assets/_Project/Resources/Ses/*.wav (44,1 kHz, 16 bit, mono)
"""
import os
import sys

import numpy as np

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from stillhouse_sesler import (  # noqa: E402
    KOK, SR, bandpass, dongu_yap, highpass, karanlik_yanki, lowpass, modal_vurus, normalize_dbfs, wav_yaz,
    yumusak_uc, zaman)

CIKTI = os.path.join(KOK, "unity/Assets/_Project/Resources/Ses")


def gurultu(sure, tohum):
    return np.random.default_rng(tohum).standard_normal(int(round(sure * SR)))


def zarf(t, noktalar):
    """(zaman, değer) noktaları arasında yumuşak zarf."""
    x, y = zip(*noktalar)
    e = np.interp(t, x, y)
    n = int(0.004 * SR)
    return np.convolve(e, np.hanning(n) / np.hanning(n).sum(), mode="same")


def ekle(hedef, klip, an, kazanc=1.0):
    i = int(an * SR)
    n = min(len(klip), len(hedef) - i)
    if n > 0:
        hedef[i:i + n] += klip[:n] * kazanc


def vurus(sure, frek, sonum, genlik, tik=0.0, tohum=1):
    """Maddesel vuruş: modlar ve çok kısa temas gürültüsü."""
    t = zaman(sure)
    x = modal_vurus(t, frek, sonum, genlik)
    if tik > 0:
        x += highpass(gurultu(sure, tohum), 1800) * np.exp(-t * 420) * tik
    return x


def kayan(frekanslar):
    """Anlık frekans dizisinden sinüs."""
    return np.sin(2 * np.pi * np.cumsum(frekanslar) / SR)


# ------------------------------------------------------------------ oyunun tepkileri
def kule_can():
    """Pirinç kulenin çanı: röle tıkı, sıcak gövde, uzun sönen üst sesler."""
    s = 2.3
    t = zaman(s)
    x = np.zeros_like(t)
    ekle(x, vurus(0.05, [2100, 3300], [160, 220], [0.5, 0.3], 0.5, 3), 0.0, 0.35)
    f = 523.25
    can = modal_vurus(t, [f * 0.5, f, f * 1.003, f * 2.0, f * 2.76, f * 4.07, f * 5.4],
                      [3.2, 1.9, 2.0, 3.4, 4.6, 7.5, 11], [0.26, 0.62, 0.30, 0.24, 0.17, 0.08, 0.04])
    ekle(x, can * (1 - np.exp(-t * 900)), 0.045, 1.0)
    ekle(x, np.sin(2 * np.pi * 98 * t) * np.exp(-t * 9), 0.045, 0.34)
    x = karanlik_yanki(x, 1.5, 0.30, 3600, 21)
    return yumusak_uc(x, 1, 260)


def adim_tamam():
    """Eğitimde adım bitti: yumuşak iki tahta tını."""
    s = 0.75
    x = np.zeros(int(s * SR))
    for an, f, g in ((0.0, 659.3, 0.8), (0.095, 987.8, 1.0)):
        ekle(x, vurus(0.6, [f, f * 2.0, f * 3.98], [11, 22, 46], [0.7, 0.12, 0.10], 0.10, 5), an, g)
    return yumusak_uc(karanlik_yanki(x, 0.6, 0.16, 4200, 4), 1, 120)


def tilsim_esik():
    """Tılsım bir dalga daha uyandı: camsı tık ve alttan kısa bir nabız."""
    s = 1.0
    t = zaman(s)
    x = modal_vurus(t, [1174.7, 1181.0, 2360, 3540, 5210], [7.5, 7.0, 13, 22, 34], [0.42, 0.34, 0.22, 0.12, 0.06])
    x *= 1 - np.exp(-t * 260)
    x += np.sin(2 * np.pi * 74 * t) * np.exp(-t * 15) * 0.55
    return yumusak_uc(karanlik_yanki(x, 1.0, 0.34, 5200, 9), 2, 200)


def yutulma():
    """Varlık kancaya emilir: yükselen soluk, kapanan kapak, altta tek dolu vuruş."""
    s = 1.9
    t = zaman(s)
    bas = 0.62
    g = gurultu(s, 31)
    x = np.zeros_like(t)
    # Yükselen emme: bant yukarı kayar, sona doğru hızla büyür
    for k in range(10):
        f = 260 * 1.36 ** k
        merkez = k / 9 * bas
        pen = np.exp(-((t - merkez) / 0.10) ** 2)
        x += bandpass(g, f * 0.80, f * 1.25, 2) * pen * (0.35 + 0.9 * k / 9)
    x *= np.where(t < bas, (t / bas) ** 1.4, np.exp(-(t - bas) * 60))
    f = 130 * (1 + 3.2 * np.clip(t / bas, 0, 1) ** 2.4)
    x += kayan(f) * np.where(t < bas, (t / bas) ** 2.2, 0) * 0.30
    kapak = vurus(1.0, [188, 402, 911, 1630, 2480], [11, 17, 24, 38, 52], [0.8, 0.5, 0.35, 0.22, 0.12], 0.5, 33)
    ekle(x, kapak, bas + 0.015, 1.0)
    vur = np.sin(2 * np.pi * np.cumsum(46 + 46 * np.exp(-zaman(0.9) * 16)) / SR) * np.exp(-zaman(0.9) * 6)
    ekle(x, vur, bas + 0.010, 1.15)
    ekle(x, modal_vurus(zaman(1.2), [1318.5, 1975.5, 2637], [4.5, 6, 9], [0.10, 0.07, 0.04]), bas + 0.10, 1.0)
    return yumusak_uc(karanlik_yanki(x, 1.2, 0.24, 3000, 8), 4, 260)


def ekran_ac():
    """Tüplü ekran açılır: dolgun tok vuruş, dağılan cızırtı, tizleşen ince ıslık."""
    s = 0.95
    t = zaman(s)
    x = np.sin(2 * np.pi * np.cumsum(58 + 60 * np.exp(-t * 26)) / SR) * np.exp(-t * 8.5) * 0.95
    x *= 1 + 0.35 * np.sin(2 * np.pi * 25 * t) * np.exp(-t * 7)
    x += bandpass(gurultu(s, 41), 1400, 7200, 2) * zarf(t, [(0, 0), (0.06, 0.5), (0.22, 0.16), (0.6, 0.02), (s, 0)]) * 0.55
    x += kayan(5200 + 3600 * (1 - np.exp(-t * 9))) * zarf(t, [(0, 0), (0.12, 0.045), (0.5, 0.018), (s, 0)])
    ekle(x, vurus(0.05, [1500, 2600], [140, 200], [0.6, 0.4], 0.6, 2), 0.0, 0.45)
    return yumusak_uc(x, 1, 160)


def ekran_kapat():
    """Tüplü ekran kapanır: düğme tıkı, aşağı düşen ıslık, kısa tok sönüş."""
    s = 0.8
    t = zaman(s)
    x = np.zeros_like(t)
    ekle(x, vurus(0.06, [1350, 2300], [120, 170], [0.7, 0.4], 0.8, 6), 0.0, 0.6)
    f = 240 + 6800 * np.exp(-t * 11)
    x += kayan(f) * zarf(t, [(0, 0), (0.02, 0.20), (0.20, 0.10), (0.42, 0.0), (s, 0)])
    x += np.sin(2 * np.pi * 66 * t) * np.exp(-t * 12) * 0.7
    x += bandpass(gurultu(s, 43), 900, 5200, 2) * np.exp(-t * 18) * 0.28
    return yumusak_uc(x, 1, 160)


def esya_bulundu():
    """Robotun altından masaya düşen küçük eşya: seken tahta tıkırtıları, sonra tek merak tınısı."""
    s = 1.9
    x = np.zeros(int(s * SR))
    an = 0.0
    for i, g in enumerate((1.0, 0.55, 0.32, 0.20, 0.12)):
        ekle(x, vurus(0.16, [410 + 22 * i, 1020 + 35 * i, 2260], [46, 70, 120], [0.8, 0.4, 0.2], 0.35, 50 + i), an, g)
        an += 0.17 * 0.66 ** i + 0.02
    t = zaman(1.3)
    tini = modal_vurus(t, [880, 1318.5, 2093], [4.2, 5.0, 8.0], [0.20, 0.15, 0.06]) * (1 - np.exp(-t * 120))
    ekle(x, tini, 0.55, 0.85)
    return yumusak_uc(karanlik_yanki(x, 0.9, 0.22, 3800, 12), 1, 240)


# ------------------------------------------------------------------ evin kendi sesleri (hepsi uzaktan, boğuk)
def uzaktan(x, fc=1500, karisim=0.55, sure=1.5, tohum=14):
    return karanlik_yanki(lowpass(x, fc, 2), sure, karisim, fc * 1.1, tohum)


def ev_saat():
    """Öteki odada duvar saati iki kez vurur."""
    s = 5.0
    x = np.zeros(int(s * SR))
    f = 277.2
    for an, g in ((0.10, 1.0), (1.75, 0.92)):
        v = modal_vurus(zaman(3.0), [f * 0.5, f, f * 2.01, f * 2.83, f * 4.15], [1.5, 1.3, 2.4, 3.6, 6.0], [0.22, 0.7, 0.30, 0.22, 0.10])
        ekle(x, v, an, g)
        ekle(x, vurus(0.08, [620, 1450], [90, 130], [0.5, 0.3], 0.3, 61), an - 0.015, 0.5)
    return yumusak_uc(uzaktan(x, 1900, 0.42, 1.8, 15), 3, 700)


def ev_boru():
    """Duvardaki boru üç dört kez düzensiz vurur."""
    s = 2.8
    x = np.zeros(int(s * SR))
    for i, (an, g) in enumerate(((0.05, 0.9), (0.34, 0.55), (0.98, 1.0), (1.16, 0.42))):
        v = vurus(0.7, [296, 742, 1210, 2030], [9, 13, 19, 30], [0.6, 0.5, 0.3, 0.15], 0.25, 70 + i)
        ekle(x, v, an, g)
    return yumusak_uc(uzaktan(x, 1700, 0.46, 1.3, 16), 2, 420)


def ev_telefon():
    """Evin derininde eski bir telefon iki kez çalar, açılmadan susar."""
    s = 5.6
    t = zaman(s)
    cal = ((t % 2.9) < 1.35) & (t < 4.35)
    cal = np.convolve(cal.astype(float), np.hanning(900) / np.hanning(900).sum(), mode="same")
    tokmak = 0.5 + 0.5 * np.sign(np.sin(2 * np.pi * 21 * t))
    tokmak = np.convolve(tokmak, np.hanning(300) / np.hanning(300).sum(), mode="same")
    x = sum(g * np.sin(2 * np.pi * f * t + p) for f, g, p in ((1014, 0.5, 0), (1262, 0.45, 1), (2108, 0.18, 2), (2690, 0.12, 0.5)))
    x = x * (0.25 + 0.75 * tokmak) * cal
    return yumusak_uc(uzaktan(x, 1650, 0.58, 1.9, 17), 5, 900)


def ev_radyo():
    """Kendi kendine istasyon arayan radyo: ıslıklar ve boğuk sözler, ezgi yok."""
    s = 4.6
    t = zaman(s)
    rng = np.random.default_rng(81)
    g = gurultu(s, 82)
    x = bandpass(g, 500, 3200, 2) * (0.30 + 0.16 * np.sin(2 * np.pi * 0.7 * t + 1))
    for bas, son, f0, f1 in ((0.2, 1.2, 2300, 420), (1.5, 2.5, 380, 1900), (3.0, 4.1, 1700, 300)):
        u = np.clip((t - bas) / (son - bas), 0, 1)
        pen = np.sin(np.pi * u) ** 1.5
        x += kayan(f0 + (f1 - f0) * u ** 0.8) * pen * 0.24
    # Anlaşılmayan söz: hece hızında açılıp kapanan boğuk ses
    perde = 118 * (1 + 0.10 * np.interp(t, np.linspace(0, s, 24), rng.uniform(-1, 1, 24)))
    ses = np.zeros_like(t)
    faz = 2 * np.pi * np.cumsum(perde) / SR
    for k in range(1, 16):
        ses += np.sin(k * faz) / k
    hece = np.clip(np.interp(t, np.linspace(0, s, 34), rng.uniform(-0.6, 1.0, 34)), 0, 1)
    ses = bandpass(ses, 420, 1300, 2) * hece * ((t > 1.1) & (t < 3.3))
    x += ses * 0.42
    x *= zarf(t, [(0, 0), (0.05, 1), (4.2, 0.9), (4.35, 0), (s, 0)])
    return yumusak_uc(uzaktan(x, 2300, 0.36, 1.2, 18), 8, 260)


def gicirti(sure, hiz, rez, tohum):
    """Sürtünen tahta ya da menteşe: hızı değişen tak taklar, gövdenin rezonansları."""
    rng = np.random.default_rng(tohum)
    n = int(sure * SR)
    x = np.zeros(n)
    an = 0.0
    while an < sure - 0.01:
        u = an / sure
        x[int(an * SR)] = rng.uniform(0.6, 1.0) * np.sin(np.pi * u) ** 0.6
        an += (1.0 / hiz(u)) * rng.uniform(0.82, 1.2)
    y = np.zeros(n)
    for f, q, g in rez:
        y += bandpass(x, f * (1 - 0.5 / q), f * (1 + 0.5 / q), 2) * g
    return y


def ev_kapi():
    """Bir kapı ağır ağır aralanır, mandalı yerine düşer."""
    s = 3.0
    x = np.zeros(int(s * SR))
    g = gicirti(1.9, lambda u: 34 + 120 * np.sin(np.pi * u) ** 1.4, ((520, 5, 1.0), (940, 7, 0.8), (1560, 9, 0.5)), 91)
    ekle(x, g / np.max(np.abs(g)), 0.05, 0.8)
    ekle(x, vurus(0.3, [240, 610, 1480], [34, 48, 80], [0.8, 0.5, 0.3], 0.5, 92), 2.15, 0.75)
    return yumusak_uc(uzaktan(x, 2200, 0.40, 1.3, 19), 6, 420)


def ruzgar(sure, tohum, derinlik=0.6):
    t = zaman(sure)
    rng = np.random.default_rng(tohum)
    g = gurultu(sure, tohum + 1)
    n = max(4, int(sure * 1.3))
    nefes = np.interp(t, np.linspace(0, sure, n), rng.uniform(1 - derinlik, 1.0, n))
    nefes = lowpass(nefes, 1.2, 2)
    x = bandpass(g, 90, 420, 2) * 0.9
    for f, gk in ((330, 1.0), (505, 0.6), (760, 0.3)):
        x += bandpass(g, f * 0.94, f * 1.06, 2) * gk * nefes ** 2 * 2.2
    return x * (0.25 + 0.75 * nefes)


def ev_ruzgar():
    """Pencereye bir esinti dayanır, camı hafifçe titretir."""
    s = 4.6
    t = zaman(s)
    x = ruzgar(s, 101) * zarf(t, [(0, 0), (1.5, 1.0), (2.6, 0.75), (s, 0)])
    rng = np.random.default_rng(103)
    for an in np.sort(rng.uniform(1.1, 2.7, 9)):
        ekle(x, vurus(0.07, [1180, 2350], [90, 130], [0.5, 0.3], 0.2, int(an * 1000)), an, 0.16)
    return yumusak_uc(lowpass(x, 2600, 2), 30, 500)


def ev_buzdolabi():
    """Mutfakta buzdolabı silkinerek çalışır, uğultusu geri çekilir."""
    s = 5.0
    t = zaman(s)
    x = np.zeros_like(t)
    ekle(x, vurus(0.25, [150, 390, 880], [26, 40, 70], [0.9, 0.5, 0.3], 0.3, 111), 0.02, 0.8)
    sal = 1 + 0.5 * np.exp(-t * 3.2) * np.sin(2 * np.pi * 9 * t)
    u = sum(g * np.sin(2 * np.pi * f * t + p) for f, g, p in ((49.6, 0.7, 0), (99.3, 0.6, 1), (148.8, 0.28, 2), (198.5, 0.16, 0.4), (297, 0.08, 1.7)))
    x += u * sal * zarf(t, [(0, 0), (0.14, 0.9), (2.4, 0.7), (s, 0)])
    x += bandpass(gurultu(s, 112), 160, 700, 2) * 0.10 * zarf(t, [(0, 0), (0.2, 1), (2.4, 0.7), (s, 0)])
    return yumusak_uc(karanlik_yanki(x, 0.7, 0.18, 900, 22), 2, 700)


def ev_voltaj():
    """Evin elektriği düşer: uğultu pesleşir, cızırdar, toparlanır."""
    s = 1.9
    t = zaman(s)
    k = zarf(t, [(0, 1), (0.25, 0.62), (0.75, 0.55), (1.15, 1.0), (s, 1.0)])
    faz = 2 * np.pi * np.cumsum(100 * k) / SR
    x = np.tanh(2.4 * (np.sin(faz) + 0.5 * np.sin(2 * faz) + 0.3 * np.sin(3 * faz))) * 0.5
    x *= zarf(t, [(0, 0), (0.05, 0.9), (0.5, 0.7), (1.2, 0.6), (s, 0)])
    rng = np.random.default_rng(121)
    kiv = np.zeros_like(t)
    for an in np.sort(rng.uniform(0.15, 1.05, 26)):
        kiv[int(an * SR)] = rng.uniform(0.4, 1.0)
    x += bandpass(kiv, 1500, 7000, 2) * 2.6
    ekle(x, vurus(0.1, [480, 1260], [60, 100], [0.7, 0.4], 0.4, 122), 1.10, 0.6)
    return yumusak_uc(lowpass(x, 5200, 2), 4, 260)


# ------------------------------------------------------------------ gecenin hâli
def sart_gok():
    """Uzakta gök gürler: yumuşak çatlama, yuvarlanan dipten ses."""
    s = 6.2
    t = zaman(s)
    g = gurultu(s, 131)
    dip = lowpass(g, 95, 3) * 5.5 + lowpass(g, 210, 2) * 1.5
    rng = np.random.default_rng(132)
    e = np.zeros_like(t)
    for an, gk, son in ((0.12, 1.0, 1.4), (0.75, 0.8, 1.1), (1.55, 0.62, 0.9), (2.6, 0.45, 0.75), (3.7, 0.28, 0.7)):
        e += gk * np.where(t > an, (1 - np.exp(-(t - an) * 16)) * np.exp(-np.maximum(0, t - an) * son), 0)
    x = dip * e
    catla = bandpass(g, 260, 1500, 2) * np.where(t > 0.10, np.exp(-np.maximum(0, t - 0.10) * 7), 0) * 0.45
    x += catla * (0.6 + 0.4 * np.interp(t, np.linspace(0, s, 160), rng.uniform(0, 1, 160)))
    return yumusak_uc(karanlik_yanki(x, 2.2, 0.35, 900, 24), 20, 1400)


def sart_tren():
    """Arkadan tren geçer: yaklaşan uğultu, ray tıkırtısı, rafta çınlayan bardaklar."""
    s = 8.5
    t = zaman(s)
    yak = np.exp(-((t - 3.9) / 1.9) ** 2)
    g = gurultu(s, 141)
    x = (lowpass(g, 130, 2) * 2.6 + bandpass(g, 180, 620, 2) * 0.75) * yak
    ray = np.zeros_like(t)
    an = 0.5
    while an < 7.6:
        for kay, gk in ((0, 1.0), (0.115, 0.75)):
            ekle(ray, vurus(0.18, [170, 430, 980], [26, 42, 70], [0.9, 0.5, 0.25], 0.15, int(an * 997) % 999), an + kay, gk)
        an += 0.62
    x += ray * yak * 0.75
    korna = sum(np.sin(2 * np.pi * f * t) for f in (311, 370, 466)) * zarf(t, [(0, 0), (1.0, 0), (1.3, 0.16), (2.1, 0.14), (2.5, 0), (s, 0)])
    x += lowpass(korna, 900, 2)
    rng = np.random.default_rng(142)
    for an in np.sort(rng.normal(4.0, 1.0, 46)):
        if 0.5 < an < 7.5:
            f = rng.uniform(2300, 4300)
            ekle(x, vurus(0.16, [f, f * 1.52], [34, 52], [0.5, 0.25], 0.05, int(an * 1000)), an, 0.13)
    return yumusak_uc(karanlik_yanki(x, 1.4, 0.26, 1600, 25), 60, 900)


def sart_araba():
    """Sokaktan araba geçer: lastik sesi yaklaşır, geçer, uzaklaşır."""
    s = 4.8
    t = zaman(s)
    g = gurultu(s, 151)
    yak = np.exp(-((t - 2.2) / 0.85) ** 2)
    x = bandpass(g, 160, 520, 2) * yak * 1.1 + bandpass(g, 520, 1500, 2) * yak ** 2 * 0.6
    f = 92 - 16 * np.tanh((t - 2.2) * 2.2)
    faz = 2 * np.pi * np.cumsum(f) / SR
    x += (np.sin(faz) + 0.5 * np.sin(2 * faz) + 0.25 * np.sin(3 * faz)) * yak * 0.28
    return yumusak_uc(karanlik_yanki(lowpass(x, 1500, 2), 1.0, 0.22, 1100, 26), 80, 800)


def sart_doseme():
    """Döşeme tahtası ağırlık değiştirir: kısa gıcırtı ve oturan tok ses."""
    s = 1.7
    x = np.zeros(int(s * SR))
    g = gicirti(0.62, lambda u: 60 + 150 * u, ((410, 4, 1.0), (760, 6, 0.7), (1290, 8, 0.4)), 161)
    ekle(x, g / np.max(np.abs(g)), 0.02, 0.7)
    ekle(x, vurus(0.4, [96, 205, 470], [17, 26, 44], [0.9, 0.6, 0.3], 0.1, 162), 0.60, 0.85)
    return yumusak_uc(karanlik_yanki(lowpass(x, 2300, 2), 0.8, 0.28, 1500, 27), 3, 300)


def sart_yagmur_dongu():
    """Pencereye vuran yağmur, dikişsiz döngü."""
    s = 11.0
    t = zaman(s)
    rng = np.random.default_rng(171)
    g = gurultu(s, 172)
    x = bandpass(g, 700, 5200, 2) * 0.30 + bandpass(g, 180, 700, 2) * 0.30
    x *= 0.85 + 0.15 * lowpass(np.interp(t, np.linspace(0, s, 30), rng.uniform(-1, 1, 30)), 1.5, 2)
    damla = np.zeros_like(t)
    for an in rng.uniform(0, s - 0.1, 420):
        f = rng.uniform(900, 3400)
        ekle(damla, vurus(0.04, [f, f * 1.7], [150, 220], [0.6, 0.3], 0.15, int(an * 5000)), an, rng.uniform(0.04, 0.26))
    return dongu_yap(lowpass(x + damla, 6000, 2), 1.0)


def sart_ruzgar_dongu():
    """Pencere kasasından ıslık çalan rüzgâr, dikişsiz döngü."""
    s = 13.0
    t = zaman(s)
    x = ruzgar(s, 181, 0.75)
    rng = np.random.default_rng(183)
    f = 640 + 90 * lowpass(np.interp(t, np.linspace(0, s, 18), rng.uniform(-1, 1, 18)), 0.9, 2)
    guc = np.clip(lowpass(np.interp(t, np.linspace(0, s, 14), rng.uniform(-0.5, 1, 14)), 0.8, 2), 0, 1)
    islik = kayan(f) * guc * 0.10 + bandpass(gurultu(s, 184), 560, 760, 2) * guc * 0.5
    return dongu_yap(x + islik, 1.5)


# ad: (üretici, hedef tepe dBFS)
SESLER = {
    "kule_can": (kule_can, -3), "adim_tamam": (adim_tamam, -5), "tilsim_esik": (tilsim_esik, -4), "yutulma": (yutulma, -2),
    "ekran_ac": (ekran_ac, -3), "ekran_kapat": (ekran_kapat, -4), "esya_bulundu": (esya_bulundu, -4),
    "ev_saat": (ev_saat, -4), "ev_boru": (ev_boru, -4), "ev_telefon": (ev_telefon, -6), "ev_radyo": (ev_radyo, -5),
    "ev_kapi": (ev_kapi, -4), "ev_ruzgar": (ev_ruzgar, -5), "ev_buzdolabi": (ev_buzdolabi, -5), "ev_voltaj": (ev_voltaj, -5),
    "sart_gok": (sart_gok, -2), "sart_tren": (sart_tren, -3), "sart_araba": (sart_araba, -5), "sart_doseme": (sart_doseme, -4),
    "sart_yagmur_dongu": (sart_yagmur_dongu, -6), "sart_ruzgar_dongu": (sart_ruzgar_dongu, -6),
}


def main():
    os.makedirs(CIKTI, exist_ok=True)
    secim = sys.argv[1:] or list(SESLER)
    for ad in secim:
        uret, db = SESLER[ad]
        x = normalize_dbfs(uret(), db)
        wav_yaz(os.path.join(CIKTI, ad + ".wav"), x)
        rms = 20 * np.log10(max(1e-9, np.sqrt(np.mean(x ** 2))))
        print(f"{ad:20s} {len(x) / SR:5.2f} sn  tepe {20 * np.log10(np.max(np.abs(x))):5.1f}  ort {rms:6.1f} dBFS")


if __name__ == "__main__":
    main()
