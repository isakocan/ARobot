"""Mini Pist Türkçe spiker dublaj ve efekt üreticisi.

Offline Piper (tr_TR-dfki-medium) + temiz, enerjik yarış pit telsizi / stadyum anonsu işleme:
- Stillhouse'daki doğal Piper sesi kullanılır; ancak korku paraziti, hat kopması ve ürpertici salınım YOKTUR.
- 240–4400 Hz sıcak pit telsizi bandı, yumuşak RMS sıkıştırma ve hafif analog doygunluk ile müzik üstünde net duyulur.
- Önemli anonslarda keskin iki tonlu yarış pit bip işareti, zaferlerde hafif stadyum havası ve tezahürat yatağı.
- Ek olarak seyirci_cosku, kule_sarj, zafer_fanfar, ejder_uyari ve maskot_sevin efektleri de sentezlenir.
"""
import os
import subprocess
import sys
import tempfile
import wave

import numpy as np
from scipy.signal import butter, resample_poly, sosfilt

KOK = os.path.abspath(os.path.join(os.path.dirname(os.path.abspath(__file__)), "..", ".."))
CIKTI = os.path.join(KOK, "unity", "Assets", "HizliOyun", "Varlik", "Ses", "dublaj")
SCRATCH_PKG = r"C:\Users\PC\.gemini\antigravity\brain\6bca327d-8097-45c2-8c40-fffc30514b9b\scratch\pypkg"
DEFAULT_PIPER_DIR = r"C:\Users\PC\.gemini\antigravity\brain\6bca327d-8097-45c2-8c40-fffc30514b9b\scratch\piper_voices"
if os.path.isdir(SCRATCH_PKG) and SCRATCH_PKG not in sys.path:
    sys.path.insert(0, SCRATCH_PKG)

SR = 24000
PIPER_VOICE = "tr_TR-dfki-medium"

# (metin, length_scale, tur) -> tur: normal | zil | zafer
# length_scale: 0.92 heyecanlı/hızlı, 0.97 normal, 1.00 geri sayım
REPLIKLER = {
    "uc": ("Üç.", 1.00, "normal"),
    "iki": ("İki.", 1.00, "normal"),
    "bir": ("Bir.", 1.00, "normal"),
    "basla": ("Başla!", 0.92, "normal"),
    "av_basla": ("Av başlasın!", 0.92, "zil"),
    "roket": ("Roket kalkış!", 0.92, "normal"),
    "pist_hazir": ("Pist hazır, arena kilitlendi.", 0.97, "zil"),
    "ruzgar_gibi": ("Rüzgâr gibi!", 0.97, "normal"),
    "super_drift": ("Süper drift!", 0.92, "normal"),
    "halka": ("Hava halkası!", 0.97, "normal"),
    "lider": ("Liderliği aldın!", 0.92, "normal"),
    "gecis": ("Harika geçiş!", 0.97, "normal"),
    "son_tur": ("Son tur! Bas gaza!", 0.92, "zil"),
    "sampiyon": ("Şampiyon sensin!", 0.97, "zafer"),
    "rekor": ("Yeni pist rekoru!", 0.97, "zafer"),
    "bitis": ("Harika sürüş, rövanş?", 0.97, "normal"),
    "yakalandi": ("Tertemiz yakaladın!", 0.92, "normal"),
    "seri": ("Durdurulamıyorsun!", 0.92, "normal"),
    "kalkan": ("Kalkan kırıldı!", 0.92, "normal"),
    "ejder": ("Dikkat! Altın Ejder sahada!", 0.92, "zil"),
    "son_15": ("Son on beş saniye!", 0.92, "zil"),
    "sure_doldu": ("Süre doldu!", 0.97, "normal"),
}


def decode_to_mono_f32(path):
    with tempfile.NamedTemporaryFile(suffix=".wav", delete=False) as tf:
        wav_path = tf.name
    try:
        subprocess.run(
            ["ffmpeg", "-y", "-v", "error", "-i", path, "-ac", "1", "-ar", str(SR), "-sample_fmt", "s16", wav_path],
            check=True,
        )
        with wave.open(wav_path, "rb") as w:
            raw = np.frombuffer(w.readframes(w.getnframes()), dtype="<i2").astype(np.float64) / 32768.0
        return raw
    finally:
        if os.path.exists(wav_path):
            os.remove(wav_path)


def trim_silence(x, thresh_db=-38.0, pad_ms=22.0):
    if len(x) == 0:
        return x
    peak = max(1e-6, float(np.max(np.abs(x))))
    thresh = peak * (10.0 ** (thresh_db / 20.0))
    idx = np.where(np.abs(x) > thresh)[0]
    if len(idx) == 0:
        return x
    pad = int(SR * pad_ms / 1000.0)
    a = max(0, int(idx[0]) - pad)
    b = min(len(x), int(idx[-1]) + pad + 1)
    return x[a:b]


def make_pit_chirp():
    """Enerjik iki tonlu motor sporları pit telsizi anons işareti (~95 ms)."""
    n = int(0.095 * SR)
    t = np.arange(n) / SR
    split = int(0.044 * SR)
    out = np.zeros(n, dtype=np.float64)
    t1 = t[:split]
    e1 = np.sin(np.clip(t1 / 0.005, 0.0, 1.0) * np.pi * 0.5) * np.sin(np.clip((t1[-1] - t1) / 0.007, 0.0, 1.0) * np.pi * 0.5)
    out[:split] = np.sin(2 * np.pi * 1046.5 * t1) * e1 * 0.42
    t2 = t[split:] - t[split]
    e2 = np.sin(np.clip(t2 / 0.005, 0.0, 1.0) * np.pi * 0.5) * np.exp(-t2 * 30.0)
    out[split:] = np.sin(2 * np.pi * 1396.9 * t2) * e2 * 0.44
    return out


def make_crowd_cheer(dur_s=0.95, seed=42):
    """Sıcak, yumuşak stadyum alkış ve coşku efekti."""
    rng = np.random.default_rng(seed)
    n = int(dur_s * SR)
    t = np.arange(n) / SR
    noise = rng.standard_normal(n)
    bp = butter(3, [420.0 / (SR * 0.5), 2600.0 / (SR * 0.5)], btype="bandpass", output="sos")
    bed_l = sosfilt(bp, noise)
    bed_r = sosfilt(bp, rng.standard_normal(n))
    # alkış ritmi modülasyonu
    env = np.sin(np.clip(t / 0.14, 0.0, 1.0) * np.pi * 0.5) * np.exp(-np.maximum(0.0, t - 0.16) * 2.8)
    claps = 0.65 + 0.35 * np.sin(2 * np.pi * 9.5 * t + 0.4) * np.sin(2 * np.pi * 14.2 * t)
    # neşeli yükselen tını
    shimmer = np.sin(2 * np.pi * (523.25 + 220.0 * (t / dur_s)) * t) * np.exp(-t * 4.5) * 0.08
    left = bed_l * env * claps * 0.55 + shimmer
    right = bed_r * env * claps * 0.55 + shimmer
    stereo = np.stack([left, right], axis=1)
    peak = max(1e-6, float(np.max(np.abs(stereo))))
    return stereo / peak * 0.72


def make_tower_charge(dur_s=0.55):
    """Şarj kulesi elektrik arkı ve yükselen nitro dolum sesi."""
    rng = np.random.default_rng(7)
    n = int(dur_s * SR)
    t = np.arange(n) / SR
    freq = 280.0 * np.exp(t * 3.1)
    phase = 2 * np.pi * np.cumsum(freq) / SR
    tone = (np.sin(phase) * 0.55 + np.sin(phase * 1.5) * 0.25 + np.sin(phase * 2.0) * 0.16)
    zap = sosfilt(butter(2, [2200.0 / (SR * 0.5), 6800.0 / (SR * 0.5)], btype="bandpass", output="sos"), rng.standard_normal(n))
    zap_env = np.exp(-t * 14.0) * (0.6 + 0.4 * np.sin(2 * np.pi * 55.0 * t))
    env = np.sin(np.clip(t / 0.04, 0.0, 1.0) * np.pi * 0.5) * np.exp(-np.maximum(0.0, t - 0.10) * 5.2)
    sig = tone * env + zap * zap_env * 0.28
    left = sig
    right = np.roll(sig, int(0.008 * SR))
    stereo = np.stack([left, right], axis=1)
    stereo[:40, :] *= np.linspace(0, 1, 40)[:, None]
    stereo[-200:, :] *= np.linspace(1, 0, 200)[:, None]
    peak = max(1e-6, float(np.max(np.abs(stereo))))
    return stereo / peak * 0.80


def master_pit_pa(x, tur="normal"):
    """Temiz, sıcak ve enerjik yarış pit telsizi / stadyum anonsu zinciri."""
    x = trim_silence(x)
    if len(x) < 120:
        return np.stack([x, x], axis=1)

    x = x / max(1e-6, float(np.max(np.abs(x))))

    # Sıcak pit telsizi bandı: 240–4400 Hz (4. derece Butterworth)
    bp = butter(4, [240.0 / (SR * 0.5), 4400.0 / (SR * 0.5)], btype="bandpass", output="sos")
    x = sosfilt(bp, x)

    # Hafif 2.2–4.2 kHz anlaşılırlık / parlaklık vurgusu
    pres = butter(2, [2200.0 / (SR * 0.5), 4200.0 / (SR * 0.5)], btype="bandpass", output="sos")
    x = x + 0.18 * sosfilt(pres, x)

    # Yumuşak RMS sıkıştırma (50 ms pencere): müzik üstünde her hece net okunur
    win = max(1, int(0.05 * SR))
    guc = np.sqrt(np.convolve(x ** 2, np.ones(win) / win, mode="same") + 1e-6)
    x = x / (guc + 0.08) * 0.22

    # Hafif sıcak analog doygunluk (parazit ve kırpılma yok)
    x = np.tanh(x * 1.9) * 0.72

    if tur == "zil":
        ch = make_pit_chirp()
        pad = int(0.115 * SR)
        n = max(len(ch), pad + len(x))
        out = np.zeros(n, dtype=np.float64)
        out[:len(ch)] += ch * 0.85
        out[pad:pad + len(x)] += x
        x = out

    left = x.copy()
    right = x.copy()
    if tur == "zafer":
        # Hafif stadyum havası (18 ms sağ kanal yansıması) + sıcak alkış yatağı
        slap = int(0.018 * SR)
        cheer = make_crowd_cheer(dur_s=max(1.25, len(x) / SR + 0.45), seed=99)
        n = max(len(x) + slap, len(cheer))
        l2 = np.zeros(n, dtype=np.float64)
        r2 = np.zeros(n, dtype=np.float64)
        l2[:len(x)] += x
        r2[:len(x)] += x
        r2[slap:slap + len(x)] += x * 0.14
        l2[:len(cheer)] += cheer[:, 0] * 0.26
        r2[:len(cheer)] += cheer[:, 1] * 0.26
        left, right = l2, r2

    stereo = np.stack([left, right], axis=1)
    fi = min(80, len(stereo))
    fo = min(400, len(stereo))
    stereo[:fi, :] *= np.linspace(0.0, 1.0, fi)[:, None]
    stereo[-fo:, :] *= np.linspace(1.0, 0.0, fo)[:, None]
    peak = max(1e-6, float(np.max(np.abs(stereo))))
    return stereo / peak * (10.0 ** (-1.0 / 20.0))


def write_ogg(stereo, out_path):
    pcm = (np.clip(stereo, -1.0, 1.0) * 32767.0).astype("<i2")
    with tempfile.NamedTemporaryFile(suffix=".wav", delete=False) as tf:
        wav_path = tf.name
    try:
        with wave.open(wav_path, "wb") as w:
            w.setnchannels(2)
            w.setsampwidth(2)
            w.setframerate(SR)
            w.writeframes(pcm.tobytes())
        subprocess.run(
            ["ffmpeg", "-y", "-v", "error", "-i", wav_path, "-c:a", "libvorbis", "-q:a", "5", out_path],
            check=True,
        )
    finally:
        if os.path.exists(wav_path):
            os.remove(wav_path)


def synth_piper_one(voice, text, length_scale):
    from piper_tts import SynthesisConfig

    cfg = SynthesisConfig(length_scale=length_scale, noise_scale=0.55, noise_w_scale=0.70)
    chunks = [p.audio_float_array for p in voice.synthesize(text.strip(), cfg)]
    if not chunks:
        return np.zeros(240, dtype=np.float64)
    x = np.concatenate(chunks).astype(np.float64)
    src_sr = voice.config.sample_rate
    if src_sr != SR:
        x = resample_poly(x, SR, src_sr)
    return x


def make_victory_fanfare(dur_s=1.65):
    """5 notalı parlak arcade zafer fanfarı + hafif stadyum coşkusu."""
    n = int(dur_s * SR)
    t = np.arange(n) / SR
    notes = [
        (0.00, 0.14, 523.25),  # C5
        (0.13, 0.14, 659.25),  # E5
        (0.26, 0.14, 783.99),  # G5
        (0.39, 0.20, 1046.50), # C6
        (0.58, 0.90, 1046.50), # C6 chord hold
    ]
    left = np.zeros(n, dtype=np.float64)
    right = np.zeros(n, dtype=np.float64)
    for start, dur, freq in notes:
        i0 = int(start * SR)
        ln = min(int((dur + 0.18) * SR), n - i0)
        if ln <= 0:
            continue
        tt = np.arange(ln) / SR
        env = np.sin(np.clip(tt / 0.018, 0.0, 1.0) * np.pi * 0.5) * np.exp(-tt / max(0.16, dur * 1.4))
        w = (np.sin(2 * np.pi * freq * tt) * 0.55 + np.sin(2 * np.pi * freq * 2 * tt) * 0.22 + np.sin(2 * np.pi * freq * 3 * tt) * 0.08)
        if start >= 0.55:
            # parlak majör akor desteği
            w += 0.30 * np.sin(2 * np.pi * 659.25 * tt) + 0.28 * np.sin(2 * np.pi * 783.99 * tt) + 0.22 * np.sin(2 * np.pi * 523.25 * tt)
        left[i0:i0 + ln] += w * env * 0.55
        right[i0:i0 + ln] += np.roll(w * env, min(ln - 1, int(0.005 * SR))) * 0.55
    cheer = make_crowd_cheer(dur_s=dur_s, seed=123)
    left += cheer[:, 0] * 0.26
    right += cheer[:, 1] * 0.26
    stereo = np.stack([left, right], axis=1)
    stereo[:40, :] *= np.linspace(0, 1, 40)[:, None]
    stereo[-400:, :] *= np.linspace(1, 0, 400)[:, None]
    peak = max(1e-6, float(np.max(np.abs(stereo))))
    return stereo / peak * 0.85


def make_dragon_alert(dur_s=1.15):
    """Altın Ejder gelişinde epik pirinç nefesli uyarısı + ışıltılı arpej."""
    n = int(dur_s * SR)
    t = np.arange(n) / SR
    horn_env = np.sin(np.clip(t / 0.14, 0.0, 1.0) * np.pi * 0.5) * np.exp(-np.maximum(0.0, t - 0.35) * 3.0)
    horn = (np.sin(2 * np.pi * 146.83 * t) * 0.55 + np.sin(2 * np.pi * 220.0 * t) * 0.35 + np.sin(2 * np.pi * 293.66 * t) * 0.25) * horn_env
    arp = np.zeros(n, dtype=np.float64)
    for k, freq in enumerate([587.33, 739.99, 880.0, 1174.66, 1479.98]):
        i0 = int((0.18 + k * 0.09) * SR)
        ln = min(int(0.45 * SR), n - i0)
        if ln <= 0:
            continue
        tt = np.arange(ln) / SR
        arp[i0:i0 + ln] += np.sin(2 * np.pi * freq * tt) * np.exp(-tt * 7.0) * 0.24
    left = horn * 0.55 + arp
    right = horn * 0.55 + np.roll(arp, int(0.012 * SR))
    stereo = np.stack([left, right], axis=1)
    stereo[:60, :] *= np.linspace(0, 1, 60)[:, None]
    stereo[-400:, :] *= np.linspace(1, 0, 400)[:, None]
    peak = max(1e-6, float(np.max(np.abs(stereo))))
    return stereo / peak * 0.84


def make_mascot_cheer(dur_s=0.38):
    """Sevimli yükselip kırılan maskot sevinç sesi (konuşma/TTS değil)."""
    n = int(dur_s * SR)
    t = np.arange(n) / SR
    f = np.where(t < 0.16, 440.0 + 2100.0 * (t / 0.16) ** 1.3, 780.0 + 520.0 * np.sin((t - 0.16) * 28.0) * np.exp(-(t - 0.16) * 6.0))
    phase = 2 * np.pi * np.cumsum(f) / SR
    sig = (np.sin(phase) * 0.72 + np.sin(phase * 2.0) * 0.18) * np.sin(np.clip(t / 0.02, 0.0, 1.0) * np.pi * 0.5) * np.exp(-np.maximum(0.0, t - 0.08) * 7.5)
    stereo = np.stack([sig, np.roll(sig, int(0.004 * SR))], axis=1)
    stereo[:30, :] *= np.linspace(0, 1, 30)[:, None]
    stereo[-160:, :] *= np.linspace(1, 0, 160)[:, None]
    peak = max(1e-6, float(np.max(np.abs(stereo))))
    return stereo / peak * 0.74


def main():
    os.makedirs(CIKTI, exist_ok=True)
    args = [a for a in sys.argv[1:] if not a.startswith("--")]
    sadece_efekt = "--sadece-efekt" in sys.argv
    piper_dir = args[0] if args else os.environ.get("PIPER_DIR", DEFAULT_PIPER_DIR)
    toplam = 0
    if not sadece_efekt:
        from piper_tts import PiperVoice

        model_path = os.path.join(piper_dir, PIPER_VOICE + ".onnx")
        if not os.path.exists(model_path):
            raise FileNotFoundError(f"Piper model bulunamadı: {model_path}")
        print(f"[dublaj] Piper yükleniyor: {model_path}")
        voice = PiperVoice.load(model_path)
        for key, (text, length_scale, tur) in REPLIKLER.items():
            mono = synth_piper_one(voice, text, length_scale)
            stereo = master_pit_pa(mono, tur)
            out_path = os.path.join(CIKTI, f"{key}.ogg")
            write_ogg(stereo, out_path)
            sz = os.path.getsize(out_path)
            toplam += sz
            print(f"  {key:14s} {len(stereo)/SR:4.2f} sn  {sz/1024:5.1f} KB  {text}")

    efektler = [
        ("seyirci_cosku", make_crowd_cheer()),
        ("kule_sarj", make_tower_charge()),
        ("zafer_fanfar", make_victory_fanfare()),
        ("ejder_uyari", make_dragon_alert()),
        ("maskot_sevin", make_mascot_cheer()),
    ]
    for tag, arr in efektler:
        out_path = os.path.join(CIKTI, f"{tag}.ogg")
        write_ogg(arr, out_path)
        sz = os.path.getsize(out_path)
        toplam += sz
        print(f"  {tag:14s} {len(arr)/SR:4.2f} sn  {sz/1024:5.1f} KB  [SFX]")
    print(f"[dublaj] tamam, toplam {toplam/1024:.1f} KB -> {CIKTI}")


if __name__ == "__main__":
    main()
