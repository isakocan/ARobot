"""oda_15fps kaydının her karesinde robotun M0 işaretine göre gerçek konumunu çıkarır.

M0 çerçevesi: başlangıç M0'ın merkezi (yatay), +z işaretin baktığı yön (odaya doğru), +x sağ.
Sol-el koordinat (x sağ, y yukarı, z ileri), Unity ile aynı.
Çıktı: poz.json -> [{kare, t_ms, x, z, yaw (rad, robotun ileri yönü M0 çerçevesinde), mesafe} | null]
"""
import csv
import json
import math
import os
import sys

import cv2
import numpy as np

KOK = os.path.abspath(os.path.join(os.path.dirname(__file__), "..", ".."))
sys.path.insert(0, os.path.join(KOK, "robot/jetson/surus_koprusu"))
import aruco_bulucu as aruco  # noqa: E402

KAYIT = sys.argv[1] if len(sys.argv) > 1 else os.path.join(KOK, "veri_setleri/datasets-v1/oda_15fps")
CIKTI = os.path.join(os.path.dirname(__file__), "poz.json")
MAKS_MESAFE = 1.9


def robot_m0_cercevesinde(q):
    """Robot çerçevesindeki M0 tespiti -> robotun M0 çerçevesindeki konumu ve yönü."""
    p = np.array([q["x"], q["z"]])
    n = np.array([math.sin(q["aci"]), math.cos(q["aci"])])  # işaretten robota (odaya) bakan normal
    t = np.array([n[1], -n[0]])  # n'nin sağı (sol-el)
    r = np.array([np.dot(-p, t), np.dot(-p, n)])
    yaw = math.atan2(t[1], n[1])  # robotun ileri yönü (0,1) M0 çerçevesinde
    return float(r[0]), float(r[1]), yaw


def main():
    kareler = list(csv.DictReader(open(os.path.join(KAYIT, "kareler.csv"))))
    mjpg = open(os.path.join(KAYIT, "kareler.mjpg"), "rb")
    sonuc = []
    for i, k in enumerate(kareler):
        mjpg.seek(int(k["ofset"]))
        gri = cv2.imdecode(np.frombuffer(mjpg.read(int(k["bayt"])), np.uint8), cv2.IMREAD_GRAYSCALE)
        m0 = [q for q in aruco.bul(gri) if q["id"] == 0 and not q["belirsiz"] and q["mesafe"] <= MAKS_MESAFE]
        if m0:
            x, z, yaw = robot_m0_cercevesinde(m0[0])
            sonuc.append(dict(kare=i, t_ms=int(k["t_ms"]), x=round(x, 4), z=round(z, 4), yaw=round(yaw, 4), mesafe=m0[0]["mesafe"]))
        else:
            sonuc.append(None)
        if (i + 1) % 200 == 0:
            print(i + 1, "/", len(kareler), flush=True)
    json.dump(sonuc, open(CIKTI, "w"))
    n = sum(s is not None for s in sonuc)
    print(f"M0 görülen kare: {n}/{len(sonuc)}")


if __name__ == "__main__":
    main()
