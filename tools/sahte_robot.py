"""Sahte robot: kaydedilmiş bir turu gerçek robot gibi yayınlar (robot kapalıyken oyunu uçtan uca denemek için).

Kayıt (kareler.mjpg + kareler.csv + durum.csv ya da oyunun kendi PC kaydı: video.h264 + kareler.csv) robotun
köprüsüyle aynı protokolle verilir: ws :8080/goruntu-h264 (15 fps H.264, kare numaralı) ve UDP :8081 durum cevabı.
Motor komutları yalnız yutulur, hiçbir şey hareket etmez.

  python tools/sahte_robot.py veri_setleri/canli_test_13ara
  oyun: ARAKI_ROBOT=127.0.0.1 Stillhouse.exe
Seçenekler: --bas/--son kare aralığı, --bant kbit/s (yavaş ağ), --dalga ms (ağ dalgalanması), --kaydir (sonunda ileri geri)
İlk çalıştırmada H.264'e çevirir (PyAV: pip install av) ve sonucu kaydın yanında saklar.
"""
import argparse, csv, json, os, random, socket, struct, sys, threading, time
from http.server import BaseHTTPRequestHandler, ThreadingHTTPServer
sys.path.insert(0, os.path.join(os.path.dirname(os.path.abspath(__file__)), "..", "robot", "jetson", "surus_koprusu"))
sys.path.insert(0, os.path.join(os.path.dirname(os.path.abspath(__file__)), "konum_olcum"))
import websoket
from oku import satirlar

p = argparse.ArgumentParser()
p.add_argument("kayit")
p.add_argument("--bas", type=int, default=0)
p.add_argument("--son", type=int, default=10**9)
p.add_argument("--bit", type=int, default=4_000_000)
p.add_argument("--bant", type=float, default=0, help="kbit/s, 0 = sınırsız")
p.add_argument("--dalga", type=float, default=0, help="rastgele ek gecikme (ms)")
p.add_argument("--dbm", type=int, default=-52, help="bildirilen Wi-Fi gücü")
p.add_argument("--hiz", type=float, default=1.0, help="oynatma hızı çarpanı (1.0 = gerçek zaman)")
p.add_argument("--duz", action="store_true", help="ağ takılmalarını atla, sabit 15 fps ver")
p.add_argument("--ip", default="0.0.0.0", help="aynı anda iki kayıt oynatmak için 127.0.0.2 gibi (oyunda AROBOT_ROBOT aynı adres)")
p.add_argument("--on", default="", help="önce bu kare aralıklarını hızlı ver (542-1664,4351-4811 gibi): işaretler gerçekteki gibi öğrenilmiş olsun. O sırada sinyal -31 bildirilir")
p.add_argument("--onhiz", type=float, default=3.5, help="ön turun hız çarpanı")
p.add_argument("--cik", action="store_true", help="kayıt bitince çık")
a = p.parse_args()


def motorlar(yol):
    if not os.path.exists(yol): return lambda t: (0, 0)
    sat = [(float(r["t_ms"]), int(float(r["sol"] or 0)), int(float(r["sag"] or 0))) for r in csv.DictReader(open(yol))]
    ts = [s[0] for s in sat]
    import bisect
    return lambda t: sat[max(0, min(len(sat) - 1, bisect.bisect_right(ts, t) - 1))][1:] if sat else (0, 0)


def hazirla():
    k = satirlar(a.kayit)
    h264 = os.path.join(a.kayit, "video.h264")
    if os.path.exists(h264):
        veri = open(h264, "rb").read()
        return [(veri[int(r["ofset"]):int(r["ofset"]) + int(r["bayt"])], float(r["t_ms"]), r.get("anahtar", "0") == "1") for r in k]
    onbellek = os.path.join(a.kayit, "sahte_robot_%d.bin" % a.bit)
    if not os.path.exists(onbellek):
        import av, numpy as np, cv2
        from fractions import Fraction
        print("H.264'e çevriliyor:", len(k), "kare", flush=True)
        kod = av.CodecContext.create("libx264", "w")
        kod.width, kod.height, kod.pix_fmt = 1280, 720, "yuv420p"
        kod.time_base, kod.framerate, kod.bit_rate = Fraction(1, 15), Fraction(15, 1), a.bit
        kod.options = {"preset": "veryfast", "tune": "zerolatency", "profile": "baseline",
                       "x264-params": "keyint=15:min-keyint=15:scenecut=0:aud=1:repeat-headers=1:slices=1:vbv-maxrate=%d:vbv-bufsize=%d" % (a.bit // 1000, a.bit // 5000)}
        f = open(os.path.join(a.kayit, "kareler.mjpg"), "rb")
        with open(onbellek + ".yeni", "wb") as o:
            son = np.zeros((720, 1280, 3), np.uint8)
            for i, r in enumerate(k):
                f.seek(int(r["ofset"]))
                im = cv2.imdecode(np.frombuffer(f.read(int(r["bayt"])), np.uint8), 1)
                if im is not None and im.shape == (720, 1280, 3): son = im
                kare = av.VideoFrame.from_ndarray(son, format="bgr24"); kare.pts = i
                for pk in kod.encode(kare):
                    b = bytes(pk); o.write(struct.pack("<IdB", len(b), float(r["t_ms"]), pk.is_keyframe)); o.write(b)
        os.replace(onbellek + ".yeni", onbellek)
    veri, i, cik = open(onbellek, "rb").read(), 0, []
    while i < len(veri):
        n, t, an = struct.unpack_from("<IdB", veri, i); i += 13
        cik.append((veri[i:i + n], t, bool(an))); i += n
    return cik


def dilim(k, bas, son):
    k = k[bas:son]
    while k and not k[0][2]: k.pop(0)
    return k


_hepsi = hazirla()
KARELER = dilim(_hepsi, a.bas, a.son)
ZAMAN = [((t - KARELER[0][1]) / 1000.0 if not a.duz else i / 15.0) / max(a.hiz, 0.1) for i, (_, t, _) in enumerate(KARELER)]
ON = 0
if a.on:
    on, z, t0 = [], [], 0.0
    for d in a.on.split(","):
        k = dilim(_hepsi, *map(int, d.split("-"))); on += k; z += [t0 + (x[1] - k[0][1]) / 1000.0 / a.onhiz for x in k]; t0 = z[-1] + 0.07
    ON = len(on); KARELER = on + KARELER; ZAMAN = z + [t0 + x for x in ZAMAN]
MOTOR = motorlar(os.path.join(a.kayit, "durum.csv"))
simdiki = {"i": -1 if ON else 0, "motor": (0, 0), "komut": (0, 0)}
print("hazır: %d kare, %.0f sn" % (len(KARELER), (KARELER[-1][1] - KARELER[0][1]) / 1000), flush=True)


class Istek(BaseHTTPRequestHandler):
    protocol_version = "HTTP/1.1"
    def log_message(self, *x): pass
    def do_GET(self):
        if not self.path.startswith("/goruntu-h264"):
            g = json.dumps({"h264": True}).encode() if self.path == "/api/durum" else b"{}"
            self.send_response(200 if self.path == "/api/durum" else 404)
            self.send_header("Content-Length", str(len(g))); self.end_headers(); self.wfile.write(g); return
        ws = websoket.el_sikis(self)
        self.connection.setsockopt(socket.IPPROTO_TCP, socket.TCP_NODELAY, 1)
        print("izleyici bağlandı", flush=True)
        sayac = "sayac=1" in self.path
        t0 = time.perf_counter()
        hat = 0.0
        try:
            for i, (au, t, anahtar) in enumerate(KARELER):
                hedef = ZAMAN[i] + random.random() * a.dalga / 1000
                if ON and i == ON: t0 = time.perf_counter() - ZAMAN[i]; hedef = ZAMAN[i]      # ön tur geride kaldıysa asıl bölüm yine kendi hızında başlasın
                if a.bant: hat = max(hat, hedef) + len(au) * 8 / (a.bant * 1000); hedef = hat
                bekle = hedef - (time.perf_counter() - t0)
                if bekle > 0: time.sleep(bekle)
                simdiki.update(i=i, motor=MOTOR(t))
                bas = 1 if anahtar else 0
                ws.ikili((bytes([bas | 0x80]) + struct.pack("<I", i) if sayac else bytes([bas])) + au)
            print("kayıt bitti", flush=True)
            if a.cik: os._exit(0)
            while ws.acik: time.sleep(1)
        except (websoket.Kapandi, OSError):
            print("izleyici gitti, kare", simdiki["i"], flush=True)


def udp():
    s = socket.socket(socket.AF_INET, socket.SOCK_DGRAM); s.bind((a.ip, 8081))
    while True:
        try: paket, adres = s.recvfrom(2048); m = json.loads(paket)
        except (OSError, ValueError): continue
        if m.get("t") == "bul": s.sendto(json.dumps({"t": "robot", "ad": "sahte", "port": 8080}).encode(), adres); continue
        if m.get("t") != "d": continue
        simdiki["komut"] = (m.get("sol", 0), m.get("sag", 0))
        sol, sag = simdiki["motor"]
        s.sendto(json.dumps({"t": "s", "n": m.get("n", 0), "z": m.get("z"), "arduino": True, "kamera": "aktif", "fps": 15.0, "h264": True,
                             "sinyal": -31 if simdiki["i"] < ON else a.dbm, "sicaklik": 45, "veri_kbps": 4000, "hedef_kbps": 4000,
                             "motor": {"sol": sol, "sag": sag, "led": bool(m.get("led"))}}).encode(), adres)



class Panel(BaseHTTPRequestHandler):
    """Robot panelinin (Jetson, port 80) yalnız durum cevabı (oyunda ARAKI_PANEL_PORT=8090): oyun açılışta bunu görünce kendiliğinden oyuna girer."""
    def log_message(self, *x): pass
    def do_GET(self):
        g = json.dumps({"mod": "istemci", "ag": "SAHTE", "internet": "var", "ip": "127.0.0.1", "bant": "2.4", "frekans": 2437}).encode()
        self.send_response(200); self.send_header("Content-Length", str(len(g))); self.end_headers(); self.wfile.write(g)


try: threading.Thread(target=ThreadingHTTPServer((a.ip if a.ip != "0.0.0.0" else "127.0.0.1", 8090), Panel).serve_forever, daemon=True).start()
except OSError as e: print("panel açılamadı (port 8090):", e, flush=True)
threading.Thread(target=udp, daemon=True).start()
ThreadingHTTPServer((a.ip, 8080), Istek).serve_forever()
