"""Sade, sik ve akici 85 karelik kayit oynaticisi (http://localhost:8780)."""
import http.server, os, socketserver

HERE = os.path.dirname(os.path.abspath(__file__))
OUT_DIR = os.path.join(HERE, "out")
HTML_PATH = os.path.join(HERE, "index.html")


class Handler(http.server.BaseHTTPRequestHandler):
    def log_message(self, fmt, *args):
        pass

    def _send(self, data, ctype):
        self.send_response(200)
        self.send_header("Content-Type", ctype)
        self.send_header("Content-Length", str(len(data)))
        self.send_header("Cache-Control", "no-store")
        self.end_headers()
        self.wfile.write(data)

    def do_GET(self):
        path = self.path.split("?")[0]
        if path == "/" or path == "/index.html":
            self._send(open(HTML_PATH, "rb").read(), "text/html; charset=utf-8")
        elif path == "/sonuc.json":
            self._send(open(os.path.join(OUT_DIR, "sonuc.json"), "rb").read(), "application/json")
        elif path == "/mesh3d.bin":
            fp = os.path.join(OUT_DIR, "mesh3d.bin")
            if os.path.exists(fp):
                self._send(open(fp, "rb").read(), "application/octet-stream")
            else:
                self.send_response(404); self.end_headers()
        elif path.startswith("/img/"):
            fn = os.path.basename(path[5:])
            fp = os.path.join(OUT_DIR, fn)
            if os.path.exists(fp):
                self._send(open(fp, "rb").read(), "image/jpeg")
            else:
                self.send_response(404); self.end_headers()
        else:
            self.send_response(404); self.end_headers()


class Server(socketserver.ThreadingMixIn, http.server.HTTPServer):
    daemon_threads = True
    allow_reuse_address = True


if __name__ == "__main__":
    print("ARobot Kayit Oynatici hazir: http://localhost:8780", flush=True)
    Server(("127.0.0.1", 8780), Handler).serve_forever()
