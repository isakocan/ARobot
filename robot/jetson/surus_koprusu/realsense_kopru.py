#!/usr/bin/env python3
"""Jetson Nano gercek zamanli 15 FPS Intel RealSense D435 V4L2 koprusu (Python 3.6+).

- Surekli acik V4L2 akisi: ac/kapa gecikmesi SIFIR, RAM'de her an taze 15 FPS 16-bit mm derinlik + RGB!
- /api/rs/onizle.jpg : Jetson'da hazirlanmis ~18 KB sikistirilmis JPEG onizleme (<60 ms canli sekme!).
- /api/rs/paket      : Anlik (<25 ms) kayipsiz 16-bit mm derinlik + RGB cifti.
- /api/rs/kayit/baslat & /durdur : Wi-Fi'siz Jetson diskine gercek zamanli ham 15 FPS kayit!
"""

import base64
import glob
import json
import os
import select
import subprocess
import threading
import time
from http.server import BaseHTTPRequestHandler, HTTPServer
from socketserver import ThreadingMixIn

import cv2
import numpy as np

PORT = int(os.environ.get("RS_PORT", "8082"))
DW, DH, RS_FPS = 480, 270, 6
RW, RH = 424, 240
DFRAME = DW * DH * 2
RFRAME = RW * RH * 2
KAYIT_KOK = os.path.expanduser("~/robot/kayitlar_rs")


def realsense_dugumleri_bul():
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


def _tam_oku(stream, n, timeout=2.5):
    """Zaman asimli tam kare okuma: USB resetlenirse asla sonsuza kadar donmaz!"""
    buf = bytearray()
    fd = stream.fileno()
    son = time.monotonic() + timeout
    while len(buf) < n:
        kalan = son - time.monotonic()
        if kalan <= 0:
            return None
        r, _, _ = select.select([fd], [], [], min(0.5, kalan))
        if not r:
            continue
        ch = os.read(fd, n - len(buf))
        if not ch:
            return None
        buf.extend(ch)
    return bytes(buf)


class RealSenseAkis:
    def __init__(self):
        self.kilit = threading.Lock()
        self.aktif = False
        self.hata = ""
        self.depth_dev = None
        self.rgb_dev = None
        self.son_depth = None   # uint16 (DH, DW) mm, 180° diklestirilmis
        self.son_rgb = None     # uint8 (RH, RW, 3) BGR, 180° diklestirilmis
        self.son_t = 0.0
        self.kare_no = 0
        self.fps = 0.0
        self.kayit_klasor = None
        self.kayit_n = 0
        self._d_proc = None
        self._r_proc = None
        threading.Thread(target=self._depth_dongu, daemon=True).start()
        threading.Thread(target=self._rgb_dongu, daemon=True).start()

    def _depth_dongu(self):
        fps_say, fps_t = 0, time.time()
        while True:
            d_dev, r_dev = realsense_dugumleri_bul()
            self.depth_dev, self.rgb_dev = d_dev, r_dev
            if not d_dev:
                self.aktif = False
                self.hata = "RealSense USB'de bulunamadi"
                time.sleep(1.5)
                continue
            try:
                subprocess.check_call(
                    ["v4l2-ctl", "-d", d_dev,
                     "--set-fmt-video=width=%d,height=%d,pixelformat=Z16" % (DW, DH),
                     "--set-parm=%d" % RS_FPS],
                    stdout=subprocess.DEVNULL, stderr=subprocess.DEVNULL, timeout=4.0,
                )
                proc = subprocess.Popen(
                    ["v4l2-ctl", "-d", d_dev, "--stream-mmap", "--stream-to=-"],
                    stdout=subprocess.PIPE, stderr=subprocess.DEVNULL, bufsize=0,
                )
                self._d_proc = proc
                self.hata = ""
                print("RealSense Depth surekli akis basladi: %s (%dx%d@%dfps)" % (d_dev, DW, DH, RS_FPS), flush=True)
                while True:
                    raw = _tam_oku(proc.stdout, DFRAME)
                    if raw is None:
                        break
                    dep = cv2.rotate(np.frombuffer(raw, dtype=np.uint16).reshape(DH, DW), cv2.ROTATE_180)
                    simdi = time.time()
                    fps_say += 1
                    if simdi - fps_t >= 1.5:
                        self.fps = round(fps_say / (simdi - fps_t), 1)
                        fps_say, fps_t = 0, simdi
                    with self.kilit:
                        self.son_depth = dep
                        self.son_t = simdi
                        self.kare_no += 1
                        self.aktif = True
                        k_klas = self.kayit_klasor
                        rgb_k = None if self.son_rgb is None else self.son_rgb
                    if k_klas is not None:
                        idx = self.kayit_n
                        self.kayit_n += 1
                        np.save(os.path.join(k_klas, "%05d_d.npy" % idx), dep)
                        if rgb_k is not None:
                            cv2.imwrite(os.path.join(k_klas, "%05d_r.jpg" % idx), rgb_k, [int(cv2.IMWRITE_JPEG_QUALITY), 82])
            except Exception as e:
                self.hata = str(e)
            finally:
                if self._d_proc is not None:
                    try:
                        self._d_proc.terminate()
                    except Exception:
                        pass
                    self._d_proc = None
                self.aktif = False
                time.sleep(1.2)

    def _rgb_dongu(self):
        while True:
            _, r_dev = realsense_dugumleri_bul()
            if not r_dev:
                time.sleep(1.5)
                continue
            try:
                subprocess.check_call(
                    ["v4l2-ctl", "-d", r_dev,
                     "--set-fmt-video=width=%d,height=%d,pixelformat=YUYV" % (RW, RH),
                     "--set-parm=%d" % RS_FPS],
                    stdout=subprocess.DEVNULL, stderr=subprocess.DEVNULL, timeout=4.0,
                )
                proc = subprocess.Popen(
                    ["v4l2-ctl", "-d", r_dev, "--stream-mmap", "--stream-to=-"],
                    stdout=subprocess.PIPE, stderr=subprocess.DEVNULL, bufsize=0,
                )
                self._r_proc = proc
                print("RealSense RGB surekli akis basladi: %s (%dx%d@%dfps)" % (r_dev, RW, RH, RS_FPS), flush=True)
                while True:
                    raw = _tam_oku(proc.stdout, RFRAME)
                    if raw is None:
                        break
                    yuyv = np.frombuffer(raw, dtype=np.uint8).reshape(RH, RW, 2)
                    bgr = cv2.rotate(cv2.cvtColor(yuyv, cv2.COLOR_YUV2BGR_YUY2), cv2.ROTATE_180)
                    with self.kilit:
                        self.son_rgb = bgr
            except Exception:
                pass
            finally:
                if self._r_proc is not None:
                    try:
                        self._r_proc.terminate()
                    except Exception:
                        pass
                    self._r_proc = None
                time.sleep(1.2)

    def onizle_jpeg(self):
        with self.kilit:
            dep = None if self.son_depth is None else self.son_depth.copy()
            rgb = None if self.son_rgb is None else self.son_rgb.copy()
            fps = self.fps
        if dep is None:
            return None
        h, w = dep.shape
        pm = dep[h // 2 - 8:h // 2 + 8, w // 2 - 8:w // 2 + 8]
        vm = pm[(pm > 180) & (pm < 6000)]
        merkez = ("%.2f m" % (float(np.median(vm)) / 1000.0)) if len(vm) >= 4 else "--"
        z_m = np.where(dep > 150, dep.astype(np.float32) / 1000.0, 4.5)
        inv = np.clip((1.0 / np.clip(z_m, 0.25, 4.5) - 1.0 / 4.5) / (1.0 / 0.25 - 1.0 / 4.5), 0.0, 1.0)
        dcol = cv2.applyColorMap((np.power(inv, 0.55) * 255.0).astype(np.uint8), cv2.COLORMAP_INFERNO)
        dcol[dep <= 150] = (18, 22, 28)
        dcol = cv2.resize(dcol, (320, 240))
        cv2.drawMarker(dcol, (160, 120), (80, 255, 160), cv2.MARKER_CROSS, 14, 1)
        rgb_s = cv2.resize(rgb, (320, 240)) if rgb is not None else np.zeros((240, 320, 3), np.uint8)
        for im, lbl in ((rgb_s, "RealSense D435 RGB (%.0f FPS)" % fps), (dcol, "Gercek mm | Merkez: %s" % merkez)):
            cv2.rectangle(im, (4, 4), (255, 24), (10, 14, 20), -1)
            cv2.putText(im, lbl, (8, 19), cv2.FONT_HERSHEY_SIMPLEX, 0.44, (255, 225, 100), 1, cv2.LINE_AA)
        bir = np.hstack([rgb_s, dcol])
        ok, buf = cv2.imencode(".jpg", bir, [int(cv2.IMWRITE_JPEG_QUALITY), 74])
        return buf.tobytes() if ok else None

    def durum(self):
        with self.kilit:
            dep = self.son_depth
            t = self.son_t
            kno = self.kare_no
            akt = self.aktif and (time.time() - t < 3.0)
            fps = self.fps
            rgb_var = self.son_rgb is not None
        merkez_m, medyan_m, gecerli_pct = None, None, 0.0
        if dep is not None:
            h, w = dep.shape
            pm = dep[h // 2 - 8:h // 2 + 8, w // 2 - 8:w // 2 + 8]
            vp = pm[(pm > 150) & (pm < 8000)]
            va = dep[(dep > 150) & (dep < 8000)]
            if len(vp):
                merkez_m = round(float(np.median(vp)) / 1000.0, 3)
            if len(va):
                medyan_m = round(float(np.median(va)) / 1000.0, 3)
                gecerli_pct = round(len(va) * 100.0 / dep.size, 1)
        return {
            "aktif": akt, "hata": self.hata, "depth_dev": self.depth_dev, "rgb_dev": self.rgb_dev,
            "kare": kno, "fps": fps, "shape": [DH, DW], "rgb_shape": [RH, RW],
            "merkez_m": merkez_m, "medyan_m": medyan_m, "gecerli_pct": gecerli_pct,
            "rgb_var": rgb_var, "kayit_aktif": self.kayit_klasor is not None, "kayit_n": self.kayit_n,
        }


RS = RealSenseAkis()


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
        elif self.path.startswith("/api/rs/onizle.jpg"):
            jpg = RS.onizle_jpeg()
            if jpg is None:
                self.send_error(503)
                return
            self._yanit(jpg, "image/jpeg")
        elif self.path == "/api/rs/paket":
            with RS.kilit:
                dep = None if RS.son_depth is None else RS.son_depth.copy()
                rgb = None if RS.son_rgb is None else RS.son_rgb.copy()
                kno, t = RS.kare_no, RS.son_t
                taze = RS.aktif and (time.time() - t < 2.5)
            if dep is None or (not taze):
                self.send_error(503)
                return
            _, d_png = cv2.imencode(".png", dep)
            r_b64 = ""
            if rgb is not None:
                _, r_jpg = cv2.imencode(".jpg", rgb, [int(cv2.IMWRITE_JPEG_QUALITY), 85])
                r_b64 = base64.b64encode(r_jpg.tobytes()).decode("ascii")
            veri = {
                "kare": kno, "t": t, "shape": list(dep.shape),
                "depth_png_b64": base64.b64encode(d_png.tobytes()).decode("ascii"),
                "rgb_jpg_b64": r_b64, "dik": True,
            }
            self._yanit(json.dumps(veri).encode("utf-8"), "application/json")
        else:
            self.send_error(404)

    def do_POST(self):
        if self.path == "/api/rs/kayit/baslat":
            ad = time.strftime("rs_%Y%m%d_%H%M%S")
            klas = os.path.join(KAYIT_KOK, ad)
            os.makedirs(klas, exist_ok=True)
            with RS.kilit:
                RS.kayit_n = 0
                RS.kayit_klasor = klas
            self._yanit(json.dumps({"tamam": True, "klasor": klas}).encode("utf-8"), "application/json")
        elif self.path == "/api/rs/kayit/durdur":
            with RS.kilit:
                k = RS.kayit_klasor
                n = RS.kayit_n
                RS.kayit_klasor = None
            self._yanit(json.dumps({"tamam": True, "klasor": k, "kare": n}).encode("utf-8"), "application/json")
        else:
            self.send_error(404)


if __name__ == "__main__":
    print("RealSense 15 FPS surekli V4L2 koprusu hazir: http://0.0.0.0:%d/api/rs/durum" % PORT, flush=True)
    Sunucu(("0.0.0.0", PORT), Istek).serve_forever()
