"""Anlatımı yerelde seslendirir (Kokoro-82M, Apache 2.0, internete bir şey gitmez), sonra konuşmayı geri yazıya çevirip telaffuzu denetler.
  <ortam>/python tools/bitirme_videosu/seslendir.py <ses klasörü> [parça adı ...]"""
import sys, json, os, re
import numpy as np, soundfile as sf
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from metin import *
from kokoro_onnx import Kokoro
kl = sys.argv[1]; sec = sys.argv[2:]; os.makedirs(kl + '/parca', exist_ok=True); k = Kokoro(kl + '/model/kokoro.fp16.onnx', kl + '/model/voices-v1.0.bin')
for ad, _, m, _ in METIN:
    if sec and ad not in sec: continue
    a, r = k.create(m.replace('|', ''), voice=SES, speed=HIZ, lang='en-us'); g = np.flatnonzero(abs(a) > .008); a = a[max(0, g[0] - int(.04 * r)):g[-1] + int(.12 * r)]; n = int(.01 * r); a[:n] *= np.linspace(0, 1, n); a[-n * 4:] *= np.linspace(1, 0, n * 4)
    sf.write(f'{kl}/parca/{ad}.wav', a, r); print(ad, round(len(a) / r, 2), flush=True)
