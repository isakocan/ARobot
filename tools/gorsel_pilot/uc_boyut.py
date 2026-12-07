"""Resimden 3B: Hugging Face'in ücretsiz Space'leri (ZeroGPU) üzerinden TRELLIS.2 ve Pixal3D.

Kullanım:
  .venv/bin/python uc_boyut.py trellis resimler/alfa/sag.png
  .venv/bin/python uc_boyut.py pixal  resimler/alfa/sag.png
Çıktı: modeller/<yontem>_<resim>.glb
Önce bir kez: .venv/bin/hf auth login  (ücretsiz hesap, anonimden fazla GPU kotası alır).
"""
import os
import shutil
import sys
import time

from gradio_client import Client, handle_file

KOK = os.path.dirname(os.path.abspath(__file__))
CIKTI = os.path.join(KOK, "modeller")
from huggingface_hub import get_token

TOKEN = get_token()  # `hf auth login` ile kaydedilen anahtar (yoksa anonim)


def trellis(resim):
    c = Client("microsoft/TRELLIS.2", token=TOKEN, verbose=False)
    c.predict(api_name="/start_session")
    on = c.predict(handle_file(resim), api_name="/preprocess_image")
    return c.predict(
        handle_file(on["path"] if isinstance(on, dict) else on),
        seed=0, resolution="1024", decimation_target=100000, texture_size=2048,
        api_name="/generate_glb",
    )


def pixal(resim):
    c = Client("TencentARC/Pixal3D", token=TOKEN, verbose=False)
    on = c.predict(handle_file(resim), api_name="/preprocess")
    durum = c.predict(handle_file(on), seed=0, resolution=1024, api_name="/generate_3d")
    print("durum:", durum)
    yol = durum.get("state_path") or durum.get("path") or next(iter(durum.values()))
    return c.predict(yol, decimation_target=100000, texture_size=2048, api_name="/extract_glb_api")


def main():
    yontem, resim = sys.argv[1], sys.argv[2]
    os.makedirs(CIKTI, exist_ok=True)
    t = time.time()
    glb = {"trellis": trellis, "pixal": pixal}[yontem](resim)
    hedef = os.path.join(CIKTI, f"{yontem}_{os.path.splitext(os.path.basename(resim))[0]}.glb")
    shutil.copy(glb if isinstance(glb, str) else glb["path"], hedef)
    print(hedef, f"{time.time() - t:.0f} s", f"{os.path.getsize(hedef) / 1e6:.1f} MB")


if __name__ == "__main__":
    main()
