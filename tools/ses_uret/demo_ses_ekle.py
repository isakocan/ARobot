"""Üretilen 50 parçalık Stillhouse ses paketini gerçek zamanlı oynanış demo videosuna miksler.

Kullanım:
  tools/gorsel_pilot/.venv/bin/python tools/ses_uret/demo_ses_ekle.py
"""
import os
import subprocess
import tempfile
import wave

import numpy as np

SR = 44100
BURA = os.path.dirname(os.path.abspath(__file__))
KOK = os.path.abspath(os.path.join(BURA, "..", ".."))
SES_DIR = os.path.join(KOK, "unity/Assets/_Project/Audio/Stillhouse")
VIDEO_YOL = os.path.join(KOK, "tools/yon_testi/cikti/stillhouse_oynanis_demo.mp4")


def wav_oku(ad):
    yol = os.path.join(SES_DIR, f"{ad}.wav")
    with wave.open(yol, "rb") as wf:
        pcm = np.frombuffer(wf.readframes(wf.getnframes()), dtype=np.int16)
    return pcm.astype(np.float64) / 32767.0


def ekle(hedef, klip, bas_sn, kazanc=1.0):
    i0 = int(round(bas_sn * SR))
    if i0 >= len(hedef):
        return
    i1 = min(i0 + len(klip), len(hedef))
    hedef[i0:i1] += klip[: i1 - i0] * kazanc


def dongu_doldur(klip, n_ornek):
    tekrar = (n_ornek // len(klip)) + 2
    return np.tile(klip, tekrar)[:n_ornek]


def main():
    # Gerçek zamanlı video süresi: 185 kare / 15 fps = 12.333 sn
    sure = 185.0 / 15.0
    n = int(round(sure * SR))
    t = np.arange(n, dtype=np.float64) / SR

    # 1) Ortam döngüsü (gündüz hafif -> karanlıkta derin, gerçek zamanlı kesintisiz)
    ortam = dongu_doldur(wav_oku("ortam_stillhouse_dongu"), n)
    ortam_env = (0.25 + 0.75 * np.clip((t - 0.7) / 1.3, 0.0, 1.0)) * 0.72

    # 2) Hafif saha robotu elektrik motoru
    motor = dongu_doldur(wav_oku("motor_robot_dongu"), n)
    motor_env = np.clip((t - 1.3) / 0.8, 0.0, 1.0) * 0.22

    # 3) Tılsım uğultusu (belirmede yükselir, sondaki eriyişte söner)
    tilsim = dongu_doldur(wav_oku("tilsim_ugultu"), n)
    erime_son = 1.0 - np.clip((t - 11.05) / 1.05, 0.0, 1.0)
    tilsim_env = np.clip((t - 1.8) / 2.4, 0.0, 1.0) * erime_son * 0.56

    miks = ortam * ortam_env + motor * motor_env + tilsim * tilsim_env

    # 4) Zaman çizelgesine senkron olay sesleri (ağır çekim yok)
    ekle(miks, wav_oku("telsiz_cizirti_kisa"), 2.25, kazanc=0.38)
    ekle(miks, wav_oku("far_ac"), 3.38, kazanc=0.85)
    ekle(miks, wav_oku("termometre_soguk_uyari"), 4.25, kazanc=0.52)
    ekle(miks, wav_oku("karakoncolos_nefes"), 4.95, kazanc=0.68)
    ekle(miks, wav_oku("cember_sec"), 7.62, kazanc=0.62)
    ekle(miks, wav_oku("cember_sec"), 8.35, kazanc=0.72)
    ekle(miks, wav_oku("termos_kapak"), 9.82, kazanc=0.50)

    fade_out = int(0.40 * SR)
    miks[-fade_out:] *= 0.5 * (1.0 + np.cos(np.pi * np.arange(fade_out) / fade_out))
    peak = np.max(np.abs(miks))
    if peak > 0.88:
        miks = np.tanh(miks / peak * 1.05) / np.tanh(1.05) * 0.88

    gecici = tempfile.mkdtemp(prefix="stillhouse_mux_")
    wav_yol = os.path.join(gecici, "miks.wav")
    tmp_mp4 = os.path.join(gecici, "out.mp4")

    pcm = np.clip(np.round(miks * 32767.0), -32768, 32767).astype(np.int16)
    with wave.open(wav_yol, "wb") as wf:
        wf.setnchannels(1)
        wf.setsampwidth(2)
        wf.setframerate(SR)
        wf.writeframes(pcm.tobytes())

    r = subprocess.run(
        [
            "taskpolicy", "-c", "background", "ffmpeg", "-y", "-loglevel", "error",
            "-i", VIDEO_YOL, "-i", wav_yol,
            "-map", "0:v:0", "-map", "1:a:0",
            "-c:v", "copy", "-c:a", "aac", "-b:a", "192k", "-shortest", tmp_mp4,
        ]
    )
    if r.returncode != 0:
        raise SystemExit("ffmpeg ses birleştirme hatası")

    os.replace(tmp_mp4, VIDEO_YOL)
    subprocess.run(["rm", "-rf", gecici])
    print("ses eklendi:", VIDEO_YOL)


if __name__ == "__main__":
    main()
