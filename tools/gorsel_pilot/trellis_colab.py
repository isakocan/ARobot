"""TRELLIS.2'yi Colab'da (L4) çalışan soundling/TRELLIS.2-Colab API'sine iş göndererek kullanır.

Colab tarafı: https://colab.research.google.com/github/soundling/TRELLIS.2-Colab/blob/main/trellis2_l4_ngrok_api.ipynb
(L4 seç, Secrets: NGROK_AUTHTOKEN, HF_TOKEN, TRELLIS_API_KEY; bölüm 1-7 sırayla).

Mac tarafı: API anahtarı ~/.config/trellis_api_key dosyasında (Colab'daki TRELLIS_API_KEY ile aynı),
Colab'ın yazdığı adres ~/.config/trellis_url dosyasında (ya da TRELLIS_URL / TRELLIS_API_KEY ortam değişkenleri).
Kullanım: .venv/bin/python trellis_colab.py resimler/alfa/capraz_on.png [512|1024_cascade] [tohum]
Çıktı: modeller/<yaratik>_<resim>_<pipeline>_<tohum>.glb
"""
import os
import sys
import time

import requests

KOK = os.path.dirname(os.path.abspath(__file__))


def oku(ad, dosya):
    if os.environ.get(ad):
        return os.environ[ad].strip()
    with open(os.path.expanduser(dosya)) as f:
        return f.read().strip()


URL = oku("TRELLIS_URL", "~/.config/trellis_url").rstrip("/")
BASLIK = {"Authorization": "Bearer " + oku("TRELLIS_API_KEY", "~/.config/trellis_api_key"),
          "ngrok-skip-browser-warning": "1"}


def main():
    resim = sys.argv[1]
    pipeline = sys.argv[2] if len(sys.argv) > 2 else "512"
    tohum = int(sys.argv[3]) if len(sys.argv) > 3 else 42
    with open(resim, "rb") as f:
        r = requests.post(URL + "/jobs", headers=BASLIK, files={"image": f}, data={
            "pipeline": pipeline, "seed": tohum, "face_count": 30000, "texture_size": 2048,
            "remove_background": "false", "remesh": "true"}, timeout=120)
    r.raise_for_status()
    is_id = r.json()["id"]
    print("iş:", is_id)
    t = time.time()
    while True:
        d = requests.get(f"{URL}/jobs/{is_id}", headers=BASLIK, timeout=60).json()
        durum = d.get("status")
        print(f"\r{time.time() - t:5.0f} s  {durum}  {d.get('stage', '')}      ", end="", flush=True)
        if durum in ("succeeded", "failed"):
            break
        time.sleep(10)
    print()
    if durum == "failed":
        sys.exit(f"başarısız: {d}")
    os.makedirs(os.path.join(KOK, "modeller"), exist_ok=True)
    yol = os.path.abspath(resim).split(os.sep)
    yaratik = yol[-3] if yol[-3] != "resimler" else "barghest"
    hedef = os.path.join(KOK, "modeller", f"{yaratik}_{os.path.splitext(yol[-1])[0]}_{pipeline}_{tohum}.glb")
    g = requests.get(f"{URL}/jobs/{is_id}/model.glb", headers=BASLIK, timeout=300)
    g.raise_for_status()
    open(hedef, "wb").write(g.content)
    print(hedef, f"{len(g.content) / 1e6:.1f} MB")


if __name__ == "__main__":
    main()
