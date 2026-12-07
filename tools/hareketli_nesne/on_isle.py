"""1. geçiş: kayıt boyunca küp hattının pozunu ve MiDaS-V2 ham derinliğini çıkarır -> cikti/on_isle.npz

    <venv>/bin/python tools/hareketli_nesne/on_isle.py
Robot hareket ettirilmez, yalnız kayıt okunur.
"""
import os
import time

import numpy as np

import hat

CIKTI = os.path.join(os.path.dirname(os.path.abspath(__file__)), "cikti")


def main():
    os.makedirs(CIKTI, exist_ok=True)
    meta, hat_komut, gercek_komut, kare = hat.kayit_oku()
    N = len(meta)
    bir = hat.Birlestirici()
    midas = hat.Midas()
    poz = np.zeros((N, 3), np.float64)
    gecerli = np.zeros(N, bool)
    kaynak, gap, min_d = [], np.zeros(N, np.int32), np.zeros(N, np.float32)
    ham = np.zeros((N, 256, 256), np.float16)
    ab = np.zeros((N, 2), np.float64)
    prev_ab = None
    t0 = time.time()
    for i in range(N):
        bgr = kare(i)
        gri = hat.cv2.cvtColor(bgr, hat.cv2.COLOR_BGR2GRAY)
        sol, sag = hat_komut[i]
        r = bir.adim(gri, stationary=(sol == 0 and sag == 0))
        poz[i] = (r["x"], r["z"], r["yaw"])
        gecerli[i] = r["inited"]
        kaynak.append(r["kaynak"])
        gap[i] = r["gap"]
        min_d[i] = r["min_d"]
        p = midas.ham(hat.FRONT_CAM.goruntu(bgr))
        ham[i] = p.astype(np.float16)
        _, prev_ab = hat.midas_metrik(p, prev_ab)
        ab[i] = prev_ab
        if i % 100 == 0:
            print(f"{i}/{N}  {time.time() - t0:.0f} sn  poz=({r['x']:+.2f},{r['z']:+.2f},{r['yaw']:+.0f}) {r['kaynak']}", flush=True)
    np.savez_compressed(os.path.join(CIKTI, "on_isle.npz"), poz=poz, gecerli=gecerli, kaynak=np.array(kaynak),
                        gap=gap, min_d=min_d, midas_ham=ham, ab=ab,
                        hat_komut=np.array(hat_komut), gercek_komut=np.array(gercek_komut),
                        t_ms=np.array([float(m["t_ms"]) for m in meta]))
    print(f"bitti {time.time() - t0:.0f} sn")


if __name__ == "__main__":
    main()
