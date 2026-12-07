"""1. geçiş: kayıt boyunca küp hattının pozunu ve MiDaS-V2 ham derinliğini çıkarır -> cikti/on_isle.npz

    <venv>/bin/python tools/hareketli_nesne/on_isle.py [hat|zaman|goruntu]
Robot hareket ettirilmez, yalnız kayıt okunur.

Duruş bilgisinin kaynağı (birleştiricinin 'stationary' girdisi; başka hiçbir şey değişmez):
  hat     : küp betiklerindeki gibi (kare no eşleşmiyor -> her karede "duruyor"). Varsayılan.
  zaman   : komut, kareye t_ms ile en yakın algilama.jsonl satırından.
  goruntu : komut kullanılmaz; önceki 5 karede ucuz VO hep küçük (< 0,8 cm, < 0,4°) ise "duruyor".
  goruntu2: komut kullanılmaz; önceki 5 karenin VO toplamı < 1,2 cm ve < 0,6° ise "duruyor" (yavaş ama
            tutarlı hareket toplanınca yakalanır). Bu yalnız duruş kilidini besler; ArUco kazancı küp
            hattındaki gibi (hep "duruyor" kolu: %4 / %1,5, uzun boşluktan sonra %25) kalır.
"""
import math
import os
import sys
import time

import numpy as np

import hat

CIKTI = os.path.join(os.path.dirname(os.path.abspath(__file__)), "cikti")


def main():
    varyant = sys.argv[1] if len(sys.argv) > 1 else "hat"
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
    son_vo = []
    t0 = time.time()
    for i in range(N):
        bgr = kare(i)
        gri = hat.cv2.cvtColor(bgr, hat.cv2.COLOR_BGR2GRAY)
        kazanc = None
        if varyant == "goruntu":
            dur = len(son_vo) >= 5 and all(a < 0.008 and abs(d) < 0.4 for a, d in son_vo[-5:])
        elif varyant == "goruntu2":
            w = son_vo[-5:]
            dur = (len(w) == 5 and math.hypot(sum(e[2] for e in w), sum(e[3] for e in w)) < 0.012
                   and abs(sum(e[1] for e in w)) < 0.6)
            kazanc = True
        else:
            sol, sag = (gercek_komut if varyant == "zaman" else hat_komut)[i]
            dur = (sol == 0 and sag == 0)
        r = bir.adim(gri, stationary=dur, kazanc_dur=kazanc)
        son_vo.append((r["vo_ad"], r["vo_dy"], r["vo_dx"], r["vo_dz"]))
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
    np.savez_compressed(os.path.join(CIKTI, "on_isle.npz" if varyant == "hat" else f"on_isle_{varyant}.npz"), poz=poz, gecerli=gecerli, kaynak=np.array(kaynak),
                        gap=gap, min_d=min_d, midas_ham=ham, ab=ab,
                        hat_komut=np.array(hat_komut), gercek_komut=np.array(gercek_komut),
                        t_ms=np.array([float(m["t_ms"]) for m in meta]))
    print(f"bitti {time.time() - t0:.0f} sn")


if __name__ == "__main__":
    main()
