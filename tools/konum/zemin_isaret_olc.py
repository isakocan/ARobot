"""Zemin modelinin uzaklık doğruluğu, canlı robotta (PC): işaretin asılı olduğu yüzeyin (kasa, masa önü) dibi işaretle aynı
yatay uzaklıktadır. Robotun gördüğü her işaretin yönüne 90 derecelik pencere çevrilir, FCN-ResNet18-SUN ile zemin bölütlenir,
pencerenin ortasındaki sütunlarda zeminin bittiği yerin uzaklığı (kamera 17 cm, düz zemin geometrisi) işaret uzaklığıyla
kıyaslanır. Resimler: <çıktı>/zemin_isaret_<id>.jpg
Kullanım: python zemin_isaret_olc.py <robot_adresi> <çıktı_klasörü> [tekrar]"""
import json, math, os, sys, time, urllib.request
import cv2
import numpy as np
import onnxruntime as ort

BURASI = os.path.dirname(os.path.abspath(__file__))
sys.path.insert(0, os.path.join(BURASI, "..", "..", "robot", "jetson", "konum"))
import teta

ADR, CIK = sys.argv[1:3]; TEKRAR = int(sys.argv[3]) if len(sys.argv) > 3 else 3
os.makedirs(CIK, exist_ok=True)
MODEL = os.environ.get("MODEL", r"C:/Users/PC/Desktop/ARobot/modeller/fcn_sun/FCN-ResNet18-SUN-RGBD-512x400/fcn_resnet18.onnx")
ort.set_default_logger_severity(3)
OT = ort.InferenceSession(MODEL, providers=["CPUExecutionProvider"])
W, H, GORUS, EGIM, H_KAM = 512, 400, 90.0, -15.0, 0.17
MEAN = np.array([0.485, 0.456, 0.406], np.float32); STD = np.array([0.229, 0.224, 0.225], np.float32)
RENK = np.array([[int(c) for c in l.split()[:3]] for l in open(os.path.join(os.path.dirname(MODEL), "colors.txt"))], np.uint8)


def pencere(yaw):
    k = teta.SanalKamera(yaw, GORUS, W, H, EGIM)
    v, u = np.mgrid[0:H, 0:W]
    a = (u + 0.5 - k.cx) / k.f; b = (v + 0.5 - k.cy) / k.f
    isin = np.stack([a, b, np.ones_like(a)], -1).reshape(-1, 3) @ k.R.T
    isin /= np.linalg.norm(isin, axis=1, keepdims=True); isin = isin.reshape(H, W, 3)
    asagi = -isin[..., 1]
    yatay = np.where(asagi > 1e-3, H_KAM / np.maximum(asagi, 1e-3), np.inf) * np.hypot(isin[..., 0], isin[..., 2])
    return k, yatay


def bolutle(rgb):
    x = ((rgb.astype(np.float32) / 255.0 - MEAN) / STD).transpose(2, 0, 1)[None]
    o = OT.run(None, {"input_0": x})[0][0]
    return np.stack([cv2.resize(c, (W, H), interpolation=cv2.INTER_LINEAR) for c in o]).argmax(0)


def sinir(zemin, yatay, x):
    """Sütunda alttan yukarı kesintisiz zeminin bittiği yer (gövde / gölge şeridini atlayarak) -> yatay uzaklık."""
    ok = np.isfinite(yatay[:, x]) & (yatay[:, x] > 0.20)
    rows = np.flatnonzero(ok)
    if not len(rows): return np.nan, -1
    y = rows[-1]; son = None; bosluk = 0; say = 0
    while y >= 0 and ok[y] and not zemin[y, x] and rows[-1] - y < 30: y -= 1
    while y >= 0 and ok[y]:
        if zemin[y, x]: son = y; bosluk = 0; say += 1
        else:
            bosluk += 1
            if bosluk > 3: break
        y -= 1
    return (yatay[son, x], son) if son is not None and say >= 6 else (np.nan, -1)


sonuc = {}
for tur in range(TEKRAR):
    gor = json.load(urllib.request.urlopen("http://127.0.0.1:8770/durum", timeout=3))["poz"]["gorulen"]
    ham = urllib.request.urlopen("http://%s:8080/kare.jpg" % ADR, timeout=5).read()
    kare = cv2.imdecode(np.frombuffer(ham, np.uint8), cv2.IMREAD_COLOR)
    for g in gor:
        if not isinstance(g, list): continue
        iid, mes, yon = g[0], g[1], g[2]
        k, yatay = pencere(yon)
        pen = cv2.remap(kare, k.mx * (kare.shape[1] / 1280.0), k.my * (kare.shape[0] / 720.0), cv2.INTER_LINEAR)
        sinif = bolutle(cv2.cvtColor(pen, cv2.COLOR_BGR2RGB)); zemin = sinif == 2
        olc = [sinir(zemin, yatay, x) for x in range(W // 2 - 12, W // 2 + 13)]
        ds = [d for d, _ in olc if np.isfinite(d)]
        d = float(np.median(ds)) if ds else float("nan")
        sonuc.setdefault(iid, []).append((mes, d))
        im = cv2.addWeighted(pen, 0.6, RENK[sinif][..., ::-1], 0.4, 0)
        for x, (_, y) in zip(range(W // 2 - 12, W // 2 + 13), olc):
            if y >= 0: cv2.circle(im, (x, int(y)), 2, (0, 0, 255), -1)
        cv2.putText(im, "isaret %d: isaret %.2f m, zemin modeli %.2f m" % (iid, mes, d), (8, 22), 0, 0.6, (255, 255, 255), 2)
        cv2.imwrite(os.path.join(CIK, "zemin_isaret_%d.jpg" % iid), im)
    time.sleep(0.5)
for iid, v in sonuc.items():
    m = np.median([a for a, _ in v]); z = np.nanmedian([b for _, b in v])
    print("isaret %d: isarete gore %.2f m, zemin modeli %.2f m, fark %+.2f m (%%%+.0f)" % (iid, m, z, z - m, 100 * (z - m) / m))
