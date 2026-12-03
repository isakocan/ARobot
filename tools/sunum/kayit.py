"""Robot kaydını (kareler.mjpg + kareler.csv + algilama.jsonl) kare kare okur."""
import bisect
import csv
import json
import os

import cv2
import numpy as np

VARSAYILAN = os.environ.get(
    "KAYIT_DIR",
    os.path.join(os.path.dirname(__file__), "..", "..", "..", "..", "..", "veri_setleri",
                 "datasets-v1", "oda_15fps_gt", "oda_15fps"))
if not os.path.isdir(VARSAYILAN):
    VARSAYILAN = r"C:\Users\PC\Desktop\ARobot\veri_setleri\datasets-v1\oda_15fps_gt\oda_15fps"


class Kayit:
    def __init__(self, klasor=VARSAYILAN):
        self.klasor = klasor
        self.kareler = []
        with open(os.path.join(klasor, "kareler.csv"), newline="") as f:
            for r in csv.DictReader(f):
                self.kareler.append((int(r["kare"]), int(r["t_ms"]), int(r["ofset"]), int(r["bayt"])))
        self._f = open(os.path.join(klasor, "kareler.mjpg"), "rb")
        self.alg = []
        with open(os.path.join(klasor, "algilama.jsonl"), encoding="utf-8") as f:
            for satir in f:
                satir = satir.strip()
                if satir:
                    self.alg.append(json.loads(satir))
        self.alg.sort(key=lambda a: a["t_ms"])
        self._alg_t = [a["t_ms"] for a in self.alg]
        self.motor = []
        with open(os.path.join(klasor, "durum.csv"), newline="") as f:
            for r in csv.DictReader(f):
                self.motor.append((int(r["t_ms"]), int(r["sol"]), int(r["sag"])))
        self._motor_t = [m[0] for m in self.motor]

    def __len__(self):
        return len(self.kareler)

    def t_ms(self, i):
        return self.kareler[i][1]

    def bgr(self, i):
        _, _, ofs, n = self.kareler[i]
        self._f.seek(ofs)
        return cv2.imdecode(np.frombuffer(self._f.read(n), np.uint8), cv2.IMREAD_COLOR)

    def algilama(self, i):
        """Karenin zamanına en yakın (önceki) Jetson algılama kaydı."""
        t = self.t_ms(i)
        j = bisect.bisect_right(self._alg_t, t) - 1
        return self.alg[max(0, j)] if self.alg else {}

    def motor_pwm(self, i):
        t = self.t_ms(i)
        j = bisect.bisect_right(self._motor_t, t) - 1
        m = self.motor[max(0, j)]
        return m[1], m[2]
