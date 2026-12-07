"""Örtme simülasyonu için yerel sunucu (yalnız standart kütüphane).

- tools/sim_ortme/ klasörünü sunar (index.html, sahne.js).
- POST /kare?s=S&i=N&tur=T : tarayıcının çizdiği geçişi cikti/S/kareler/NNNN_T.bin olarak kaydeder (S: senaryo).
- POST /meta           : senaryo bilgisi (JSON) -> cikti/meta.json
- POST /analiz         : analiz.py'yi arka planda başlatır (VENV_PY ile), GET /durum ilerlemeyi verir.

    python3 tools/sim_ortme/sunucu.py      # http://localhost:8766
"""
import json
import os
import subprocess
import sys
from http.server import SimpleHTTPRequestHandler, ThreadingHTTPServer
from urllib.parse import parse_qs, urlparse

BURASI = os.path.dirname(os.path.abspath(__file__))
CIKTI = os.path.join(BURASI, "cikti")
VENV_PY = os.environ.get("VENV_PY", "/Users/isakocan/.gemini/antigravity/brain/2bab201a-dc5a-42c6-ab6f-660cfeff91e9/scratch/venv/bin/python")
PORT = int(os.environ.get("PORT", 8766))
TURLER = {"rgb", "sahne_z", "sahne_kim", "sanal_rgba", "sanal_z", "sanal_kim"}
_is = {}


def _dizin(q):
    ad = (q.get("s") or ["ilk"])[0]
    if not ad.isidentifier():
        raise ValueError("senaryo adı")
    return ad, os.path.join(CIKTI, ad)


class Isleyici(SimpleHTTPRequestHandler):
    def __init__(self, *a, **k):
        super().__init__(*a, directory=BURASI, **k)

    def log_message(self, *a):
        pass

    def _json(self, obj, kod=200):
        b = json.dumps(obj, ensure_ascii=False).encode()
        self.send_response(kod)
        self.send_header("Content-Type", "application/json; charset=utf-8")
        self.send_header("Content-Length", str(len(b)))
        self.send_header("Cache-Control", "no-store")
        self.end_headers()
        self.wfile.write(b)

    def end_headers(self):
        if self.path.startswith("/cikti/"):
            self.send_header("Cache-Control", "no-store")
        super().end_headers()

    def do_GET(self):
        if self.path.startswith("/durum"):
            ad, dz = _dizin(parse_qs(urlparse(self.path).query))
            p = _is.get(ad)
            log = os.path.join(dz, "analiz.log")
            son = open(log, encoding="utf-8").read().strip().splitlines()[-3:] if os.path.exists(log) else []
            return self._json({"calisiyor": p is not None and p.poll() is None,
                               "kod": None if p is None else p.poll(), "son": son,
                               "sonuc_var": os.path.exists(os.path.join(dz, "sonuc.json"))})
        return super().do_GET()

    def do_POST(self):
        u = urlparse(self.path)
        n = int(self.headers.get("Content-Length", 0))
        veri = self.rfile.read(n)
        q = parse_qs(u.query)
        ad, dz = _dizin(q)
        if u.path == "/kare":
            i, tur = int(q["i"][0]), q["tur"][0]
            if tur not in TURLER:
                return self._json({"hata": "tur"}, 400)
            os.makedirs(os.path.join(dz, "kareler"), exist_ok=True)
            with open(os.path.join(dz, "kareler", f"{i:04d}_{tur}.bin"), "wb") as f:
                f.write(veri)
            return self._json({"ok": True})
        if u.path == "/meta":
            os.makedirs(dz, exist_ok=True)
            with open(os.path.join(dz, "meta.json"), "wb") as f:
                f.write(veri)
            return self._json({"ok": True})
        if u.path == "/analiz":
            p = _is.get(ad)
            if p is not None and p.poll() is None:
                return self._json({"ok": False, "neden": "zaten çalışıyor"})
            log = open(os.path.join(dz, "analiz.log"), "w", encoding="utf-8")
            _is[ad] = subprocess.Popen([VENV_PY, "-u", os.path.join(BURASI, "analiz.py"), ad], stdout=log, stderr=subprocess.STDOUT,
                                       cwd=BURASI)
            return self._json({"ok": True})
        return self._json({"hata": "yol"}, 404)


if __name__ == "__main__":
    os.makedirs(CIKTI, exist_ok=True)
    print(f"http://localhost:{PORT}", flush=True)
    ThreadingHTTPServer(("127.0.0.1", PORT), Isleyici).serve_forever()
