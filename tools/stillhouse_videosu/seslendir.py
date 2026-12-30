"""Anlatımı yerelde seslendirir (tools/bitirme_videosu/seslendir.py ile aynı ses).  <ortam>/python seslendir.py <model klasörü> <çıktı klasörü> [parça ...]"""
import os, sys
import numpy as np, soundfile as sf
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from metin import *
from kokoro_onnx import Kokoro
m0, cik, sec = sys.argv[1], sys.argv[2], sys.argv[3:]; k = Kokoro(m0 + '/kokoro.fp16.onnx', m0 + '/voices-v1.0.bin'); T = 0
for ad, _, m, b in METIN:
    if sec and ad not in sec: continue
    a, r = k.create(m.replace('|', ''), voice=SES, speed=HIZ, lang='en-us'); g = np.flatnonzero(abs(a) > .008); a = a[max(0, g[0] - int(.04 * r)):g[-1] + int(.12 * r)]; n = int(.01 * r); a[:n] *= np.linspace(0, 1, n); a[-n * 4:] *= np.linspace(1, 0, n * 4)
    sf.write(f'{cik}/{ad}.wav', a, r); T += len(a) / r + b; print(ad, round(len(a) / r, 2), flush=True)
print('toplam', round(T, 1))
