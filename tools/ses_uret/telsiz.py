"""Merkez telsizinin anonsları: Piper (çevrimdışı konuşma sentezi) ile okunur, eski telsiz süzgecinden geçirilir.

Metinler oyundaki sözlerle birebir aynıdır: Türkçesi TurHissi.cs içindeki TelsizSozleri tablosundan,
İngilizcesi Resources/dil_en.txt sözlüğünden okunur. Söz değişince bu betik yeniden çalıştırılır.

Kurulum (proje dışında bir sanal ortamda):  pip install piper-tts
Sesler (https://huggingface.co/rhasspy/piper-voices):
  tr_TR-dfki-medium                    (MLSS/DFKI, CC BY-NC-SA 4.0, yalnız ticari olmayan kullanım)
  en_GB-northern_english_male-medium   (OpenSLR 83, CC BY-SA 4.0)

Kullanım:  python tools/ses_uret/telsiz.py <seslerin klasörü> [grup ...]
Çıktı:     unity/Assets/_Project/Resources/Ses/telsiz/<tr|en>/<grup>_<sıra>.ogg
"""
import os
import re
import subprocess
import sys
import tempfile
import wave

import numpy as np
from scipy.signal import butter, resample_poly, sosfilt

KOK = os.path.abspath(os.path.join(os.path.dirname(os.path.abspath(__file__)), "..", ".."))
KOD = os.path.join(KOK, "unity/Assets/_Project/Scripts/Stillhouse/Uygulama/TurHissi.cs")
SOZLUK = os.path.join(KOK, "unity/Assets/_Project/Resources/dil_en.txt")
CIKTI = os.path.join(KOK, "unity/Assets/_Project/Resources/Ses/telsiz")
SR = 24000
SES = {"tr": ("tr_TR-dfki-medium", 1.04), "en": ("en_GB-northern_english_male-medium", 1.06)}


def sozler():
    kod = open(KOD, encoding="utf-8-sig").read()
    tablo = kod[kod.index("TelsizSozleri = "):]
    tablo = tablo[:tablo.index("};\n") if "};\n" in tablo else tablo.index("};\r\n")]
    tr = {}
    for grup, ic in re.findall(r'\{ "(\w+)", new\[\] \{(.*?)\} \}', tablo, re.S):
        tr[grup] = re.findall(r'"((?:[^"\\]|\\.)*)"', ic)
    en = {}
    if os.path.exists(SOZLUK):
        once = None
        for s in open(SOZLUK, encoding="utf-8").read().splitlines():
            if s.startswith("= "):
                once = s[2:]
            elif s.startswith("> ") and once:
                en[once] = s[2:]
    return tr, en


def suz(x, alt, ust, derece=4):
    return sosfilt(butter(derece, [alt / (SR / 2), ust / (SR / 2)], btype="band", output="sos"), x)


def telsiz(x, tohum, kopuk=False, tuhaf=False):
    """Dar bant, hafif ezilme, alttan hışırtı, mandala basma ve bırakma sesi."""
    z = np.random.default_rng(tohum)
    bas, son = int(0.16 * SR), int(0.26 * SR)
    n = len(x) + bas + son
    ses = np.zeros(n)
    ses[bas:bas + len(x)] = x / max(1e-6, np.max(np.abs(x)))
    ses = suz(ses, 330, 3300)
    # Yavaş sıkıştırma: kısık heceler de duyulur
    guc = np.sqrt(np.convolve(ses ** 2, np.ones(int(0.05 * SR)) / int(0.05 * SR), mode="same") + 1e-6)
    ses = ses / (guc + 0.06) * 0.16
    ses = np.tanh(ses * 2.6) * 0.62
    t = np.arange(n) / SR
    zemin = suz(z.standard_normal(n), 420, 3600, 2) * 0.030
    citir = np.zeros(n)
    for an in z.uniform(0, n / SR, int(n / SR * 5)):
        citir[int(an * SR)] = z.uniform(0.3, 1.0) * z.choice([-1, 1])
    zemin += suz(citir, 900, 3600, 2) * 0.30
    if tuhaf:
        ses *= 0.86 + 0.14 * np.sin(2 * np.pi * 0.9 * t + 1)
        zemin *= 1.7
    if kopuk:
        # Hat kopuyor: söz yer yer yutulur, hışırtı sona doğru yükselir
        kapi = np.ones(n)
        for an in (0.46, 0.63, 0.80):
            a = int((an + z.uniform(-0.04, 0.04)) * n)
            kapi[a:a + int(z.uniform(0.05, 0.10) * SR)] = 0.12
        kapi = np.convolve(kapi, np.hanning(260) / np.hanning(260).sum(), mode="same")
        ses *= kapi
        zemin *= 1.4 + 3.2 * np.clip(t / t[-1], 0, 1) ** 2 + (1 - kapi) * 5
    x = ses + zemin
    # Mandal: başta tık, sonda kısa hışırtı kuyruğu
    tik = lambda s, g: suz(z.standard_normal(int(s * SR)), 700, 3800, 2) * np.exp(-np.arange(int(s * SR)) / SR * 46) * g
    a = tik(0.09, 0.50)
    x[:len(a)] += a
    k = suz(z.standard_normal(son), 600, 3600, 2) * np.exp(-np.arange(son) / SR * 20) * 0.42
    x[n - son:] += k
    x[:60] *= np.linspace(0, 1, 60)
    x[-400:] *= np.linspace(1, 0, 400)
    return x / np.max(np.abs(x)) * 0.80


def wav_yaz(yol, x):
    with wave.open(yol, "wb") as w:
        w.setnchannels(1)
        w.setsampwidth(2)
        w.setframerate(SR)
        w.writeframes((np.clip(x, -1, 1) * 32767).astype("<i2").tobytes())


def main():
    from piper_tts import PiperVoice, SynthesisConfig

    klasor, secim = sys.argv[1], sys.argv[2:]
    tr, en = sozler()
    for dil, (ad, uzat) in SES.items():
        if not os.path.exists(os.path.join(klasor, ad + ".onnx.json")):
            print("ses yok:", ad)
            continue
        ses = PiperVoice.load(os.path.join(klasor, ad + ".onnx"))
        os.makedirs(os.path.join(CIKTI, dil), exist_ok=True)
        for g, (grup, liste) in enumerate(tr.items()):
            if secim and grup not in secim:
                continue
            for i, soz in enumerate(liste):
                metin = soz if dil == "tr" else en.get(soz)
                if not metin:
                    print("çevirisi yok:", soz)
                    continue
                parca = []
                for c in re.findall(r"[^.?!]+[.?!]", metin):   # cümle arası soluk
                    ham = [p.audio_float_array for p in ses.synthesize(c.strip(), SynthesisConfig(length_scale=uzat, noise_scale=0.55, noise_w_scale=0.7))]
                    parca += ham + [np.zeros(int(0.20 * ses.config.sample_rate))]
                x = np.concatenate(parca[:-1]).astype(np.float64)
                x = resample_poly(x, SR, ses.config.sample_rate)
                x = telsiz(x, 100 * g + i, grup == "kayip", grup in ("tuhaf", "yedi"))
                hedef = os.path.join(CIKTI, dil, f"{grup}_{i + 1}.ogg")
                with tempfile.TemporaryDirectory() as gec:
                    w = os.path.join(gec, "a.wav")
                    wav_yaz(w, x)
                    subprocess.run(["ffmpeg", "-y", "-v", "error", "-i", w, "-c:a", "libvorbis", "-q:a", "4", hedef], check=True)
                print(f"{dil}/{grup}_{i + 1}  {len(x) / SR:4.1f} sn  {metin}")


if __name__ == "__main__":
    main()
