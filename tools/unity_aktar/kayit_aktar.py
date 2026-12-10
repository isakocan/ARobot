"""Robot kaydını (oda_15fps) Unity kayıt oynatıcısı için hazırlar: telefonda canlı hattın üreteceği şeyin aynısı.

Her kare için:
  - ön kamera görüntüsü (Theta S balık gözünden düzleştirilmiş 95° kesit, 640x380 JPEG)
  - robot konumu x, z, yaw (hat.Birlestirici: ucuz CPU odometri + mesafe ağırlıklı ArUco)
  - metre cinsinden kamera derinliği (MiDaS-V2 small 256, zemin ışınlarıyla ölçeklenmiş, 128x76 float16)

    python tools/unity_aktar/kayit_aktar.py --kayit <oda_15fps klasörü> --cikti veri_setleri/unity/oda_15fps \
        --on_isle tools/hareketli_nesne/cikti/on_isle.npz   (Mac'te hazırlanmış konum + telefon MiDaS çıktısı)
    ya da --midas <midas_v21_small_256.onnx>               (konum ve derinlik burada yeniden hesaplanır)

Çıktı (git'e girmez):
  bilgi.json   boyutlar, kamera, kare sayısı
  poz.csv      kare, t_ms, x, z, yaw, kaynak
  derinlik.bin N x 76 x 128 float16, satır sırası üstten alta (Unity: Mathf.HalfToFloat)
  kareler/NNNNNN.jpg

Robot hareket ettirilmez, yalnız kayıt okunur.
"""
import argparse
import json
import os
import sys
import time

import cv2
import numpy as np

BURASI = os.path.dirname(os.path.abspath(__file__))
sys.path.insert(0, os.path.join(BURASI, "..", "hareketli_nesne"))
import hat  # noqa: E402

DW, DH = 128, 76  # derinlik dokusu (640x380 ile aynı en-boy oranı)
ORT = np.array([0.485, 0.456, 0.406], np.float32)
SAP = np.array([0.229, 0.224, 0.225], np.float32)


class MidasOnnx:
    """MiDaS v2.1 small 256 (isl-org/MiDaS v2_1 model-small.onnx). Telefondaki LiteRT modeliyle aynı ağ."""

    def __init__(self, yol):
        import onnxruntime as ort
        self.s = ort.InferenceSession(yol, providers=["CPUExecutionProvider"])
        self.giris = self.s.get_inputs()[0].name

    def ham(self, bgr_front):
        rgb = cv2.cvtColor(cv2.resize(bgr_front, (256, 256), interpolation=cv2.INTER_AREA), cv2.COLOR_BGR2RGB)
        x = ((rgb.astype(np.float32) / 255.0 - ORT) / SAP).transpose(2, 0, 1)[None]
        return self.s.run(None, {self.giris: x})[0].squeeze().astype(np.float32)


def main():
    p = argparse.ArgumentParser()
    p.add_argument("--kayit", default=hat.KAYIT)
    p.add_argument("--cikti", required=True)
    p.add_argument("--on_isle", help="hareketli_nesne/on_isle.py çıktısı (önerilen)")
    p.add_argument("--midas", help="on_isle yoksa ONNX MiDaS yolu")
    p.add_argument("--kalite", type=int, default=88)
    a = p.parse_args()

    os.makedirs(os.path.join(a.cikti, "kareler"), exist_ok=True)
    meta, hat_komut, _, kare = hat.kayit_oku(a.kayit)
    n = len(meta)
    hazir = np.load(a.on_isle) if a.on_isle else None
    if hazir is None and not a.midas:
        p.error("--on_isle ya da --midas gerekli")
    bir = None if hazir is not None else hat.Birlestirici()
    midas = None if hazir is not None else MidasOnnx(a.midas)
    prev_ab = None
    satirlar = []
    t0 = time.time()
    with open(os.path.join(a.cikti, "derinlik.bin"), "wb") as fd:
        for i in range(n):
            bgr = kare(i)
            on = hat.FRONT_CAM.goruntu(bgr)
            if hazir is not None:
                x, zz, yaw = (float(v) for v in hazir["poz"][i])
                r = dict(x=x, z=zz, yaw=yaw, inited=bool(hazir["gecerli"][i]), kaynak=str(hazir["kaynak"][i]))
                z = hat.derinlik(hazir["midas_ham"][i], hazir["ab"][i])
            else:
                gri = cv2.cvtColor(bgr, cv2.COLOR_BGR2GRAY)
                sol, sag = hat_komut[i]  # küp hattıyla aynı duruş bilgisi (doğrulanmış hâli)
                r = bir.adim(gri, stationary=(sol == 0 and sag == 0))
                z, prev_ab = hat.midas_metrik(midas.ham(on), prev_ab)
            zk = cv2.resize(z, (DW, DH), interpolation=cv2.INTER_AREA).astype("<f2")
            fd.write(zk.tobytes())
            cv2.imwrite(os.path.join(a.cikti, "kareler", f"{i:06d}.jpg"), on, [cv2.IMWRITE_JPEG_QUALITY, a.kalite])
            satirlar.append(f"{i},{float(meta[i]['t_ms']):.1f},{r['x']:.4f},{r['z']:.4f},{r['yaw']:.3f},"
                            f"{r['kaynak'] if r['inited'] else 'yok'}")
            if i % 100 == 0:
                print(f"{i}/{n}  {time.time() - t0:.0f} sn  poz=({r['x']:+.2f},{r['z']:+.2f},{r['yaw']:+.0f}) {r['kaynak']}",
                      flush=True)
    with open(os.path.join(a.cikti, "poz.csv"), "w", encoding="utf-8") as f:
        f.write("kare,t_ms,x,z,yaw,kaynak\n" + "\n".join(satirlar) + "\n")
    bilgi = {
        "kaynak": os.path.basename(os.path.normpath(a.kayit)),
        "kare_sayisi": n,
        "fps": 15,
        "goruntu": [hat.PW, hat.PH],
        "derinlik": [DW, DH],
        "yatay_fov": hat.FRONT_CAM.fov,
        "kamera_egim_asagi_derece": -hat.FRONT_CAM.egim,
        "kamera_yukseklik_m": hat.H_KAM,
        "isaretler": {str(k): [v.x, v.z, v.aci] for k, v in hat.EV_TRUE.items()},
    }
    with open(os.path.join(a.cikti, "bilgi.json"), "w", encoding="utf-8") as f:
        json.dump(bilgi, f, ensure_ascii=False, indent=1)
    print(f"bitti: {n} kare, {time.time() - t0:.0f} sn")


if __name__ == "__main__":
    main()
