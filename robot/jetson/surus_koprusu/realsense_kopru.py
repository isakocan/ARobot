#!/usr/bin/env python3
"""Jetson Nano hafif Intel RealSense D435 V4L2 koprusu (Python 3.6+, librealsense gerektirmez).

- v4l2-ctl --stream-mmap ile dogrudan 16-bit milimetre Depth (Z16) ve YUYV RGB ceker.
- Bosta iken %0 CPU ve %0 USB bant genisligi harcar (Ricoh Theta S'i asla etkilemez!).
- Port 8082 uzerinden /api/rs/durum ve /api/rs/paket sunar.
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
W, H = 640, 480
FRAME_BYTES = W * H * 2


def realsense_dugumleri_bul():
    """RealSense D435 icin (depth_dev, rgb_dev) doner."""
    depth_dev, rgb_dev = None, None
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
        if depth_dev is None and "Z16" in out:
            depth_dev = dev
        elif rgb_dev is None and ("YUYV" in out or "RGB3" in out):
            rgb_dev = dev
    return depth_dev, rgb_dev


def _v4l2_son_kare(dev, pixfmt, n_kare=4):
    """v4l2-ctl --stream-mmap ile /dev/shm (RAM) uzerine temiz raw kare yazar (stdout 1-byte kayma olmaz!)."""
    yol = "/dev/shm/rs_%s.raw" % pixfmt.strip()
    cmd = [
        "v4l2-ctl", "-d", dev,
        "--set-fmt-video=width=%d,height=%d,pixelformat=%s" % (W, H, pixfmt),
        "--set-parm=15",
        "--stream-mmap",
        "--stream-count=%d" % n_kare,
        "--stream-to=%s" % yol,
    ]
    subprocess.check_call(cmd, stdout=subprocess.DEVNULL, stderr=subprocess.DEVNULL, timeout=6.0)
    with open(yol, "rb") as f:
        raw = f.read()
    if len(raw) < FRAME_BYTES:
        raise RuntimeError("Eksik V4L2 karesi: %d byte" % len(raw))
    return raw[-FRAME_BYTES:]


class RealSenseKopru:
    def __init__(self):
        self.kilit = threading.Lock()
        self.kare_no = 0

    def yakala(self):
        with self.kilit:
            d_dev, r_dev = realsense_dugumleri_bul()
            if not d_dev:
                raise RuntimeError("RealSense USB'de bulunamadi")
            d_raw = _v4l2_son_kare(d_dev, "Z16", n_kare=12)
            dep = np.frombuffer(d_raw, dtype=np.uint16).reshape(H, W).copy()
            rgb = None
            if r_dev:
                try:
                    r_raw = _v4l2_son_kare(r_dev, "YUYV", n_kare=10)
                    yuyv = np.frombuffer(r_raw, dtype=np.uint8).reshape(H, W, 2)
                    rgb = cv2.cvtColor(yuyv, cv2.COLOR_YUV2BGR_YUY2)
                except Exception:
                    rgb = None
            self.kare_no += 1
            return dep, rgb, d_dev, r_dev, self.kare_no

    def durum(self):
        d_dev, r_dev = realsense_dugumleri_bul()
        if not d_dev:
            return {"aktif": False, "hata": "RealSense USB'de bulunamadi", "depth_dev": None, "rgb_dev": None}
        try:
            dep, rgb, d_dev, r_dev, kno = self.yakala()
            patch = dep[H // 2 - 10:H // 2 + 10, W // 2 - 10:W // 2 + 10]
            vp = patch[(patch > 150) & (patch < 8000)]
            va = dep[(dep > 150) & (dep < 8000)]
            return {
                "aktif": True,
                "depth_dev": d_dev,
                "rgb_dev": r_dev,
                "kare": kno,
                "shape": [H, W],
                "merkez_m": round(float(np.median(vp)) / 1000.0, 3) if len(vp) else None,
                "medyan_m": round(float(np.median(va)) / 1000.0, 3) if len(va) else None,
                "gecerli_pct": round(len(va) * 100.0 / dep.size, 1),
                "rgb_var": rgb is not None,
            }
        except Exception as e:
            return {"aktif": False, "hata": str(e), "depth_dev": d_dev, "rgb_dev": r_dev}


RS = RealSenseKopru()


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
        elif self.path == "/api/rs/paket":
            try:
                dep, rgb, d_dev, r_dev, kno = RS.yakala()
            except Exception as e:
                self._yanit(json.dumps({"hata": str(e)}).encode("utf-8"), "application/json", 503)
                return
            _, d_png = cv2.imencode(".png", dep)
            r_b64 = ""
            if rgb is not None:
                _, r_jpg = cv2.imencode(".jpg", rgb, [int(cv2.IMWRITE_JPEG_QUALITY), 88])
                r_b64 = base64.b64encode(r_jpg.tobytes()).decode("ascii")
            veri = {
                "kare": kno,
                "t": time.time(),
                "shape": [H, W],
                "depth_dev": d_dev,
                "rgb_dev": r_dev,
                "depth_png_b64": base64.b64encode(d_png.tobytes()).decode("ascii"),
                "rgb_jpg_b64": r_b64,
            }
            self._yanit(json.dumps(veri).encode("utf-8"), "application/json")
        else:
            self.send_error(404)


if __name__ == "__main__":
    print("RealSense V4L2 koprusu hazir: http://0.0.0.0:%d/api/rs/durum" % PORT, flush=True)
    Sunucu(("0.0.0.0", PORT), Istek).serve_forever()
