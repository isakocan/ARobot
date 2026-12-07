"""TRELLIS.2'yi Colab'da (L4) çalışan soundling/TRELLIS.2-Colab API'sine iş göndererek kullanır.

Colab tarafı: https://colab.research.google.com/github/soundling/TRELLIS.2-Colab/blob/main/trellis2_l4_ngrok_api.ipynb
(L4 seç, Secrets: NGROK_AUTHTOKEN, HF_TOKEN, TRELLIS_API_KEY; bölüm 1-7 sırayla).

Mac tarafı, ortam değişkenleri: TRELLIS_URL (Colab'ın yazdığı adres), TRELLIS_API_KEY.
Kullanım: .venv/bin/python trellis_colab.py resimler/alfa/sag.png [512|1024_cascade] [tohum]
Çıktı: modeller/trellis_<resim>_<pipeline>_<tohum>.glb
"""
import os
import sys
import time

import requests

KOK = os.path.dirname(os.path.abspath(__file__))
URL = os.environ["TRELLIS_URL"].rstrip("/")
BASLIK = {"Authorization": "Bearer " + os.environ["TRELLIS_API_KEY"], "ngrok-skip-browser-warning": "1"}


def main():
    resim = sys.argv[1]
    pipeline = sys.argv[2] if len(sys.argv) > 2 else "512"
    tohum = int(sys.argv[3]) if len(sys.argv) > 3 else 42
    with open(resim, "rb") as f:
        r = requests.post(URL + "/jobs", headers=BASLIK, files={"image": f}, data={
            "pipeline": pipeline, "seed": tohum, "face_count": 30000, "texture_size": 2048,
            "remove_background": "false", "remesh": "true"}, timeout=120)
    r.raise_for_status()
    is_id = r.json().get("id") or r.json().get("job_id")
    print("iş:", is_id)
    t = time.time()
    while True:
        d = requests.get(f"{URL}/jobs/{is_id}", headers=BASLIK, timeout=60).json()
        durum = d.get("status")
        print(f"\r{time.time() - t:5.0f} s  {durum}  {d.get('stage', '')}      ", end="", flush=True)
        if durum in ("completed", "succeeded", "done", "failed", "error"):
            break
        time.sleep(10)
    print()
    if durum in ("failed", "error"):
        sys.exit(f"başarısız: {d}")
    os.makedirs(os.path.join(KOK, "modeller"), exist_ok=True)
    hedef = os.path.join(KOK, "modeller", f"trellis_{os.path.splitext(os.path.basename(resim))[0]}_{pipeline}_{tohum}.glb")
    g = requests.get(f"{URL}/jobs/{is_id}/model.glb", headers=BASLIK, timeout=300)
    g.raise_for_status()
    open(hedef, "wb").write(g.content)
    print(hedef, f"{len(g.content) / 1e6:.1f} MB")


if __name__ == "__main__":
    main()
