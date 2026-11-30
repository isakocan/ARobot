#!/usr/bin/env python3
"""Jetson Nano hafif Intel RealSense D435 V4L2 koprusu (Python 3.6+, librealsense gerektirmez).

- /sys/class/video4linux/*/name + v4l2-ctl ile RealSense Depth (Z16, 16-bit mm) ve RGB dugumlerini otomatik bulur.
- Ricoh Theta S (/dev/video0) ve surus_koprusu.py'ye HIC DOKUNMAZ.
- Port 8082 uzerinden 16-bit milimetre PNG derinlik + RGB JPEG + senkron paket sunar.
"""

import base64
import glob
import json
import os
import subprocess
import threading
import time
from http.server import BaseHTTPRequestHandler, HTTPServer
from socketserver import ThreadingMixIn

import cv2
import numpy as np

PORT = int(os.environ.get("RS_PORT", "8082"))
DEPTH_W, DEPTH_H, DEPTH_FPS = 640, 480, 15
RGB_W, RGB_H, RGB_FPS = 640, 480, 15


def realsense_dugumleri_bul():
    """RealSense D435 icin (depth_dev, depth_fourcc, rgb_dev) doner."""
    depth_dev, depth_fcc, rgb_dev = None, None, None
    for path in sorted(glob.glob("/sys/class/video4linux/video*")):
        try:
            with open(os.path.join(path, "name"), "r") as f:
                ad = f.read().strip()
        except OSError:
            continue
        if "realsense" not in ad.lower():
            continue
        dev = "/dev/" + os.path.basename(path)
        try:
            out = subprocess.check_output(
                ["v4l2-ctl", "-d", dev, "--list-formats-ext"],
                stderr=subprocess.DEVNULL,
                universal_newlines=True,
                timeout=3.0,
            )
        except Exception:
            continue
        if depth_dev is None and ("'Z16 '" in out or "Z16" in out):
            depth_dev = dev
            depth_fcc = "Z16 "
        elif depth_dev is None and ("'Y16 '" in out or "Y16" in out):
            depth_dev = dev
            depth_fcc = "Y16 "
        elif rgb_dev is None and ("'YUYV'" in out or "'MJPG'" in out or "RGB3" in out):
            rgb_dev = dev
    return depth_dev, depth_fcc, rgb_dev


class RealSenseYakala:
    def __init__(self):
        self.kilit = threading.Lock()
        self.aktif = False
        self.hata = ""
        self.depth_dev = None
        self.depth_fcc = None
        self.rgb_dev = None
        self.son_depth = None      # uint16 (H, W) milimetre
        self.son_rgb = None        # uint8 (H, W, 3) BGR
        self.son_t = 0.0
        self.fps = 0.0
        self.kare_no = 0
        threading.Thread(target=self._dongu, daemon=True).start()

    def _cap_ac_depth(self, dev, fcc):
        cap = cv2.VideoCapture(dev, cv2.CAP_V4L2)
        if not cap.isOpened():
            return None
        cap.set(cv2.CAP_PROP_CONVERT_RGB, 0)
        cap.set(cv2.CAP_PROP_FOURCC, cv2.VideoWriter_fourcc(*fcc))
        cap.set(cv2.CAP_PROP_FRAME_WIDTH, DEPTH_W)
        cap.set(cv2.CAP_PROP_FRAME_HEIGHT, DEPTH_H)
        cap.set(cv2.CAP_PROP_FPS, DEPTH_FPS)
        return cap

    def _cap_ac_rgb(self, dev):
        cap = cv2.VideoCapture(dev, cv2.CAP_V4L2)
        if not cap.isOpened():
            return None
        cap.set(cv2.CAP_PROP_FRAME_WIDTH, RGB_W)
        cap.set(cv2.CAP_PROP_FRAME_HEIGHT, RGB_H)
        cap.set(cv2.CAP_PROP_FPS, RGB_FPS)
        return cap

    def _dongu(self):
        fps_say, fps_t = 0, time.time()
        while True:
            d_dev, d_fcc, r_dev = realsense_dugumleri_bul()
            self.depth_dev, self.depth_fcc, self.rgb_dev = d_dev, d_fcc, r_dev
            if not d_dev:
                self.aktif = False
                self.hata = "RealSense USB'de bulunamadi"
                time.sleep(1.5)
                continue

            cap_d = self._cap_ac_depth(d_dev, d_fcc)
            cap_r = self._cap_ac_rgb(r_dev) if r_dev else None
            if cap_d is None:
                self.aktif = False
                self.hata = "Depth cihazi acilamadi: " + str(d_dev)
                time.sleep(1.5)
                continue

            print("RealSense acildi: depth=%s (%s) rgb=%s" % (d_dev, d_fcc, r_dev), flush=True)
            self.hata = ""
            ardisik_hata = 0
            try:
                while True:
                    ok_d, frm_d = cap_d.read()
                    if not ok_d or frm_d is None:
                        ardisik_hata += 1
                        if ardisik_hata > 15:
                            break
                        time.sleep(0.05)
                        continue
                    ardisik_hata = 0

                    # V4L2 Z16 bazen (H, W, 2) uint8 veya (1, H*W*2) uint8 gelebilir -> (H, W) uint16 mm'ye cevir
                    if frm_d.dtype == np.uint16 and frm_d.ndim == 2:
                        dep = frm_d
                    elif frm_d.dtype == np.uint8 and frm_d.size == DEPTH_W * DEPTH_H * 2:
                        dep = frm_d.view(np.uint16).reshape(DEPTH_H, DEPTH_W)
                    elif frm_d.dtype == np.uint16:
                        dep = frm_d.reshape(DEPTH_H, DEPTH_W)
                    else:
                        dep = frm_d.astype(np.uint16)

                    rgb = None
                    if cap_r is not None:
                        ok_r, frm_r = cap_r.read()
                        if ok_r and frm_r is not None:
                            rgb = frm_r

                    simdi = time.time()
                    fps_say += 1
                    if simdi - fps_t >= 1.5:
                        self.fps = round(fps_say / (simdi - fps_t), 1)
                        fps_say, fps_t = 0, simdi

                    with self.kilit:
                        self.son_depth = dep
                        if rgb is not None:
                            self.son_rgb = rgb
                        self.son_t = simdi
                        self.kare_no += 1
                        self.aktif = True
            finally:
                cap_d.release()
                if cap_r is not None:
                    cap_r.release()
                self.aktif = False
                time.sleep(1.0)

    def durum(self):
        with self.kilit:
            dep = self.son_depth
            t = self.son_t
            kno = self.kare_no
            akt = self.aktif and (time.time() - t < 3.0)
        merkez_m, medyan_m, gecerli_pct = None, None, 0.0
        if dep is not None and dep.ndim == 2:
            h, w = dep.shape
            patch = dep[h // 2 - 8:h // 2 + 8, w // 2 - 8:w // 2 + 8]
            vp = patch[(patch > 150) & (patch < 8000)]
            if len(vp) > 0:
                merkez_m = round(float(np.median(vp)) / 1000.0, 3)
            va = dep[(dep > 150) & (dep < 8000)]
            if len(va) > 0:
                medyan_m = round(float(np.median(va)) / 1000.0, 3)
                gecerli_pct = round(len(va) * 100.0 / dep.size, 1)
        return {
            "aktif": akt,
            "hata": self.hata,
            "depth_dev": self.depth_dev,
            "depth_fcc": self.depth_fcc,
            "rgb_dev": self.rgb_dev,
            "kare": kno,
            "fps": self.fps,
            "merkez_m": merkez_m,
            "medyan_m": medyan_m,
            "gecerli_pct": gecerli_pct,
            "shape": list(dep.shape) if dep is not None else None,
        }


RS = RealSenseYakala()


class Sunucu(ThreadingMixIn, HTTPServer):
    daemon_threads = True
    allow_reuse_address = True


class Istek(BaseHTTPRequestHandler):
    def log_message(self, *a):
        pass

    def _yanit(self, veri, tur, kod=200):
        self.send_response(kod)
        self.send_header("Content-Type", tur)
        self.send_header("Cache-Control", "no-store")
        self.send_header("Content-Length", str(len(veri)))
        self.end_headers()
        self.wfile.write(veri)

    def do_GET(self):
        if self.path == "/api/rs/durum":
            self._yanit(json.dumps(RS.durum()).encode("utf-8"), "application/json")
        elif self.path == "/api/rs/depth.png":
            with RS.kilit:
                dep = None if RS.son_depth is None else RS.son_depth.copy()
            if dep is None:
                self.send_error(503)
                return
            ok, buf = cv2.imencode(".png", dep)
            self._yanit(buf.tobytes(), "image/png")
        elif self.path == "/api/rs/rgb.jpg":
            with RS.kilit:
                rgb = None if RS.son_rgb is None else RS.son_rgb.copy()
            if rgb is None:
                self.send_error(503)
                return
            ok, buf = cv2.imencode(".jpg", rgb, [int(cv2.IMWRITE_JPEG_QUALITY), 85])
            self._yanit(buf.tobytes(), "image/jpeg")
        elif self.path == "/api/rs/paket":
            with RS.kilit:
                dep = None if RS.son_depth is None else RS.son_depth.copy()
                rgb = None if RS.son_rgb is None else RS.son_rgb.copy()
                t = RS.son_t
                kno = RS.kare_no
            if dep is None:
                self.send_error(503)
                return
            _, d_png = cv2.imencode(".png", dep)
            r_b64 = ""
            if rgb is not None:
                _, r_jpg = cv2.imencode(".jpg", rgb, [int(cv2.IMWRITE_JPEG_QUALITY), 85])
                r_b64 = base64.b64encode(r_jpg.tobytes()).decode("ascii")
            veri = {
                "kare": kno,
                "t": t,
                "shape": list(dep.shape),
                "depth_png_b64": base64.b64encode(d_png.tobytes()).decode("ascii"),
                "rgb_jpg_b64": r_b64,
            }
            self._yanit(json.dumps(veri).encode("utf-8"), "application/json")
        else:
            self.send_error(404)


if __name__ == "__main__":
    print("RealSense V4L2 koprusu hazir: http://0.0.0.0:%d/api/rs/durum" % PORT, flush=True)
    Sunucu(("0.0.0.0", PORT), Istek).serve_forever()
