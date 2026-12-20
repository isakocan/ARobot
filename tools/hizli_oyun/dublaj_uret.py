"""Mini Pist Türkçe spiker dublaj üreticisi.

Öncelik: edge-tts (tr-TR-AhmetNeural, enerjik sunucu tonu).
Çevrimdışı yedek: Windows OneCore "Microsoft Tolga" (tr-TR).
Her replik scipy + numpy ile yayın (broadcast) standardında işlenir ve
libvorbis .ogg olarak unity/Assets/HizliOyun/Varlik/Ses/dublaj/ altına yazılır.
"""
import asyncio
import os
import subprocess
import sys
import tempfile
import wave

import numpy as np
from scipy.signal import butter, sosfilt

KOK = os.path.abspath(os.path.join(os.path.dirname(os.path.abspath(__file__)), "..", ".."))
CIKTI = os.path.join(KOK, "unity", "Assets", "HizliOyun", "Varlik", "Ses", "dublaj")
SCRATCH_PKG = r"C:\Users\PC\.gemini\antigravity\brain\6bca327d-8097-45c2-8c40-fffc30514b9b\scratch\pypkg"
if os.path.isdir(SCRATCH_PKG) and SCRATCH_PKG not in sys.path:
    sys.path.insert(0, SCRATCH_PKG)

SR = 24000
EDGE_VOICE = "tr-TR-AhmetNeural"

REPLIKLER = {
    "uc": ("Üç!", "+10%", "+4Hz"),
    "iki": ("İki!", "+10%", "+6Hz"),
    "bir": ("Bir!", "+12%", "+8Hz"),
    "basla": ("Başla!", "+16%", "+8Hz"),
    "av_basla": ("Av başlasın!", "+14%", "+6Hz"),
    "roket": ("Roket kalkış!", "+16%", "+8Hz"),
    "pist_hazir": ("Pist hazır, arena kilitlendi!", "+14%", "+4Hz"),
    "ruzgar_gibi": ("Rüzgâr gibi!", "+16%", "+6Hz"),
    "super_drift": ("Süper drift!", "+15%", "+6Hz"),
    "halka": ("Hava halkası!", "+15%", "+6Hz"),
    "lider": ("Liderliği aldın!", "+16%", "+7Hz"),
    "gecis": ("Harika geçiş!", "+14%", "+5Hz"),
    "son_tur": ("Son tur! Bas gaza!", "+16%", "+7Hz"),
    "sampiyon": ("Şampiyon sensin!", "+12%", "+6Hz"),
    "rekor": ("Yeni pist rekoru!", "+14%", "+7Hz"),
    "bitis": ("Harika sürüş, rövanş?", "+10%", "+3Hz"),
    "yakalandi": ("Tertemiz yakaladın!", "+15%", "+6Hz"),
    "seri": ("Durdurulamıyorsun!", "+16%", "+7Hz"),
    "kalkan": ("Kalkan kırıldı!", "+16%", "+6Hz"),
    "ejder": ("Dikkat! Altın Ejder sahada!", "+14%", "+3Hz"),
    "son_15": ("Son on beş saniye!", "+16%", "+6Hz"),
    "sure_doldu": ("Süre doldu!", "+10%", "+2Hz"),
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


def trim_silence(x, thresh_db=-38.0, pad_ms=15.0):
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


def master_broadcast(x):
    """Yayın kalitesi arcade spiker mastering: HPF, presence EQ, soft compressor, stereo slapback."""
    x = trim_silence(x)
    if len(x) < 120:
        return np.stack([x, x], axis=1)

    # 95 Hz high-pass
    hp = butter(3, 95.0 / (SR * 0.5), btype="highpass", output="sos")
    x = sosfilt(hp, x)

    # Mild warm presence lift around 2.8 kHz
    pres = butter(2, [1900.0 / (SR * 0.5), 4200.0 / (SR * 0.5)], btype="bandpass", output="sos")
    x = x + 0.30 * sosfilt(pres, x)

    # Soft-knee RMS compression + warm tanh exciter
    win = max(1, int(0.035 * SR))
    rms = np.sqrt(np.convolve(x * x, np.ones(win) / win, mode="same") + 1e-6)
    target = 0.22
    gain = np.clip(target / (rms + 0.08), 0.55, 2.2)
    x = x * gain
    x = np.tanh(x * 1.45) / np.tanh(1.45)

    # Subtle stereo arena slapback (34 ms L / 52 ms R at -17 dB)
    slap_gain = 10.0 ** (-17.0 / 20.0)
    d_l = int(0.034 * SR)
    d_r = int(0.052 * SR)
    tail = d_r + int(0.04 * SR)
    n = len(x) + tail
    left = np.zeros(n, dtype=np.float64)
    right = np.zeros(n, dtype=np.float64)
    left[:len(x)] += x
    right[:len(x)] += x
    left[d_l:d_l + len(x)] += x * slap_gain
    right[d_r:d_r + len(x)] += x * slap_gain

    stereo = np.stack([left, right], axis=1)

    # Fade edges cleanly
    fi = min(80, n)
    fo = min(400, n)
    stereo[:fi, :] *= np.linspace(0.0, 1.0, fi)[:, None]
    stereo[-fo:, :] *= np.linspace(1.0, 0.0, fo)[:, None]

    # Peak normalize to -1 dBFS
    peak = max(1e-6, float(np.max(np.abs(stereo))))
    stereo = stereo / peak * (10.0 ** (-1.0 / 20.0))
    return stereo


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


async def synth_edge_all(temp_dir):
    import edge_tts

    paths = {}
    for key, (text, rate, pitch) in REPLIKLER.items():
        mp3_path = os.path.join(temp_dir, f"{key}.mp3")
        comm = edge_tts.Communicate(text, EDGE_VOICE, rate=rate, pitch=pitch)
        await comm.save(mp3_path)
        paths[key] = mp3_path
    return paths


def synth_tolga_one(text, wav_path):
    escaped = text.replace("'", "''")
    ps = (
        "Add-Type -AssemblyName System.Runtime.WindowsRuntime; "
        "[Windows.Media.SpeechSynthesis.SpeechSynthesizer,Windows.Media.SpeechSynthesis,ContentType=WindowsRuntime] | Out-Null; "
        "$s = New-Object Windows.Media.SpeechSynthesis.SpeechSynthesizer; "
        "$v = [Windows.Media.SpeechSynthesis.SpeechSynthesizer]::AllVoices | Where-Object { $_.Language -like 'tr-*' } | Select-Object -First 1; "
        "if ($v) { $s.Voice = $v }; "
        "$s.Options.SpeakingRate = 1.15; "
        f"$op = $s.SynthesizeTextToStreamAsync('{escaped}'); "
        "$asTask = ([System.WindowsRuntimeSystemExtensions].GetMethods() | Where-Object { $_.Name -eq 'AsTask' -and $_.GetParameters().Count -eq 1 -and $_.GetParameters()[0].ParameterType.Name -like 'IAsyncOperation*' })[0].MakeGenericMethod([Windows.Media.SpeechSynthesis.SpeechSynthesisStream]); "
        "$stream = $asTask.Invoke($null, @($op)).GetAwaiter().GetResult(); "
        "$ms = New-Object System.IO.MemoryStream; "
        "$net = [System.IO.WindowsRuntimeStreamExtensions]::AsStreamForRead($stream); "
        "$net.CopyTo($ms); "
        f"[System.IO.File]::WriteAllBytes('{wav_path}', $ms.ToArray());"
    )
    subprocess.run(["powershell", "-NoProfile", "-Command", ps], check=True)


def main():
    os.makedirs(CIKTI, exist_ok=True)
    with tempfile.TemporaryDirectory() as td:
        raw_files = {}
        engine = "edge-tts"
        try:
            raw_files = asyncio.run(synth_edge_all(td))
            print(f"[dublaj] edge-tts ({EDGE_VOICE}) ile {len(raw_files)} replik sentezlendi")
        except Exception as e:
            engine = "Microsoft Tolga"
            print(f"[dublaj] edge-tts basarisiz ({e}), Windows OneCore {engine} deneniyor")
            for key, (text, _, _) in REPLIKLER.items():
                wp = os.path.join(td, f"{key}.wav")
                synth_tolga_one(text, wp)
                raw_files[key] = wp

        toplam = 0
        for key in REPLIKLER:
            mono = decode_to_mono_f32(raw_files[key])
            stereo = master_broadcast(mono)
            out_path = os.path.join(CIKTI, f"{key}.ogg")
            write_ogg(stereo, out_path)
            sz = os.path.getsize(out_path)
            toplam += sz
            print(f"  {key:14s} {len(stereo)/SR:4.2f} sn  {sz/1024:5.1f} KB  {REPLIKLER[key][0]}")
        print(f"[dublaj] tamam ({engine}), toplam {toplam/1024:.1f} KB -> {CIKTI}")


if __name__ == "__main__":
    main()
