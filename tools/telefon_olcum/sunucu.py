"""Telefon ölçüm sunucusu (yalnız standart kütüphane).

Klasörü 8767 portunda sunar. Telefon USB ile bağlıyken:
    adb reverse tcp:8767 tcp:8767
    adb shell am start -a android.intent.action.VIEW -d http://localhost:8767/shader_olcum.html
Sayfa sonucu POST /sonuc?ad=<ad> ile gönderir, `cikti/sonuc_<ad>.json` olarak yazılır.
"""
import http.server
import json
import os
import urllib.parse

BURASI = os.path.dirname(os.path.abspath(__file__))
CIKTI = os.path.join(BURASI, "cikti")


class Isleyici(http.server.SimpleHTTPRequestHandler):
    def __init__(self, *a, **k):
        super().__init__(*a, directory=BURASI, **k)

    def end_headers(self):
        self.send_header("Cache-Control", "no-store")
        super().end_headers()

    def do_POST(self):
        u = urllib.parse.urlparse(self.path)
        q = urllib.parse.parse_qs(u.query)
        ad = q.get("ad", ["shader"])[0]
        if u.path != "/sonuc" or not ad.isidentifier():
            self.send_error(404)
            return
        govde = self.rfile.read(int(self.headers.get("Content-Length", 0)))
        os.makedirs(CIKTI, exist_ok=True)
        with open(os.path.join(CIKTI, f"sonuc_{ad}.json"), "w") as f:
            json.dump(json.loads(govde), f, ensure_ascii=False, indent=1)
        self.send_response(200)
        self.end_headers()
        self.wfile.write(b"ok")


if __name__ == "__main__":
    http.server.ThreadingHTTPServer(("0.0.0.0", 8767), Isleyici).serve_forever()
