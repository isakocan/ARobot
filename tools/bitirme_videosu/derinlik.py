"""Uygulamanın kullandığı MiDaS v2.1 Small ile derinlik ve açık zemin (raporda anlatılan yöntem): zemin uzaklığı kamera yüksekliğinden bilinir, model ona ölçeklenir."""
from arka import *
import onnxruntime as ort
from scipy.ndimage import median_filter
MODEL = KOK + '/.claude/worktrees/github-son-halini-cek-81c527/unity/Assets/_Project/Models/midas_v21_small_256.onnx'
_o = None
def ters(bgr):
    global _o
    if _o is None: s = ort.SessionOptions(); s.intra_op_num_threads = 6; _o = ort.InferenceSession(MODEL, s, providers=['CPUExecutionProvider'])
    a = cv2.resize(bgr, (256, 256), interpolation=cv2.INTER_AREA)[..., ::-1].astype(np.float32) / 255; a = (a - [.485, .456, .406]) / [.229, .224, .225]
    return np.squeeze(_o.run(None, {_o.get_inputs()[0].name: a.transpose(2, 0, 1)[None].astype(np.float32)})[0])      # büyük = yakın
def zemin_ters(egim, fov, w, h, n=256):
    "her pikselde, orası zemin olsaydı 1/uzaklık (ileri yönde)"
    F = w / 2 / np.tan(np.radians(fov / 2)); v = (np.arange(n) + .5) / n * h; y = (v - h / 2) / F; e = np.radians(egim); return np.repeat(np.maximum(0, (np.sin(e) + y * np.cos(e))) [:, None] / YUK, n, 1)
def olcekle(d, g, onceki=None):
    "model çıktısını zemine oturtur, 1/metre döndürür"
    k = g > 1 / 1.3; x, y = d[k], g[k]
    for _ in range(6): a, b = np.polyfit(x, y, 1); r = abs(y - a * x - b); k = r <= np.percentile(r, 80); x, y = x[k], y[k]
    if onceki is not None: a, b = .7 * onceki[0] + .3 * a, .7 * onceki[1] + .3 * b
    return np.maximum(a * d + b, .02), (a, b)
HUCRE, X0, Z0, NX, NZ = .04, -4., -2., 275, 275
class Harita:
    "AcikZeminHaritasi.cs ile aynı kural: sütun sütun aşağıdan yukarı, zeminle uyuşan hücre boş, 4 ardışık uyuşmazlık engel ayağı, 2,5 m menzil"
    def __init__(s): s.lo = np.zeros((NZ, NX), np.float32); n = 256; q = np.tan(np.radians(47.5)); u = ((np.arange(n) + .5) / n * 2 - 1) * q; v = ((np.arange(n) + .5) / n * 2 - 1) * q * 9 / 16; s.u, s.v = np.meshgrid(u, v); s.ab = None
    def isle(s, im, x, z, yaw):
        "im: 95 derece, eğim 0, 16:9 görünüm"
        g = np.maximum(s.v, 0) / YUK; m, s.ab = olcekle(ters(im), g, s.ab); zf = 1 / np.maximum(g, 1e-6); oran = 1 / np.clip(m, .25, 7.2) / zf; men = (zf < 2.5) & (abs(s.u) < .9 * np.tan(np.radians(47.5))); uygun = abs(oran - 1) < .20; a = np.radians(yaw); n = 256; bos = np.zeros_like(s.lo, bool); dolu = np.zeros_like(s.lo, bool)
        X = x + zf * (np.cos(a) * s.u + np.sin(a)); Z = z + zf * (np.cos(a) - np.sin(a) * s.u); ix, iz = ((X - X0) / HUCRE), ((Z - Z0) / HUCRE); ic = (ix >= 0) & (iz >= 0) & (ix < NX) & (iz < NZ)
        for j in range(0, n, 2):
            w = np.flatnonzero(men[:, j])[::-1]
            if not len(w): continue
            e = ~uygun[w, j]; r = np.convolve(e, np.ones(4), 'valid') if len(e) >= 4 else np.zeros(1); k = np.flatnonzero(r >= 4); son = k[0] if len(k) else len(w); b = w[:son]; b = b[ic[b, j] & uygun[b, j]]; bos[iz[b, j].astype(int), ix[b, j].astype(int)] = True
            if len(k) and ic[w[son], j] and oran[w[son], j] < 1: dolu[int(iz[w[son], j]), int(ix[w[son], j])] = True
        s.lo[bos & ~dolu] -= .15; s.lo[dolu] += .25; np.clip(s.lo, -3, 4, s.lo)
def ortu(lo, x, z, yaw, egim, fov, w=960, h=540, uzak=3.):
    "haritayı görüntünün üstüne serer: (açık, engel) örtüleri"
    F = w / 2 / np.tan(np.radians(fov / 2)); u, v = np.meshgrid((np.arange(w) + .5 - w / 2) / F, (np.arange(h) + .5 - h / 2) / F); e = np.radians(egim); asa = np.sin(e) + v * np.cos(e); il = np.cos(e) - v * np.sin(e); t = YUK / np.maximum(asa, 1e-4); a = np.radians(yaw)
    X = x + t * (np.cos(a) * u + np.sin(a) * il); Z = z + t * (np.cos(a) * il - np.sin(a) * u); L = cv2.GaussianBlur(lo, (0, 0), .8); l = cv2.remap(L, ((X - X0) / HUCRE - .5).astype(np.float32), ((Z - Z0) / HUCRE - .5).astype(np.float32), cv2.INTER_LINEAR); men = np.clip((uzak - t * il) / .5, 0, 1) * (asa > 0)
    en = np.clip((l - .15) / .3, 0, 1) * men; ac = np.clip((-l - .15) / .3, 0, 1) * men; kes = np.cumsum((en > .5)[::-1], 0)[::-1] > 3; ac[kes] = 0; return ac.astype(np.float32), en.astype(np.float32)
def zemin_siniri(d, egim, fov, w, h, esik=.7):
    """modelin tek karede ayırabildiği açık zemin: her sütunda alttan yukarı, derinlik zemin gibi düzgün uzaklaştıkça sürer, dik bir yüzeye (duvar, eşya) gelince biter.
    Uygulamanın haritası bunu ayrıca 2,5 m ile sınırlar. Döndürür: sütun başına sınırın satırı (0-1, görüntü yüksekliğine oran)"""
    n = 256; g = zemin_ters(egim, fov, w, h); _, (a, b) = olcekle(d, g); m = cv2.GaussianBlur((a * d + b).astype(np.float32), (0, 0), sigmaX=3., sigmaY=1.2); e = np.gradient(m, axis=0) / np.gradient(g[-20:, 0]).mean(); y0 = int(np.argmax(g[:, 0] > 1 / 12)); s = np.full(n, float(n - 1))
    for j in range(n):
        dur = 0
        for i in range(int(n * .93), y0 - 1, -1):
            dur = dur + 1 if e[i, j] < esik else 0
            if dur >= 3 and e[max(0, i - 11):i + 3, j].mean() < .5: s[j] = i + 5; break
            s[j] = i
    s[:8], s[-8:] = s[8], s[-9]; s = median_filter(s, 21, mode='nearest').astype(np.float32); return cv2.GaussianBlur(s[None], (0, 0), 1.5)[0] / n
def sinir_ortu(s, w=1920, h=1080):
    y = np.interp((np.arange(w) + .5) / w, (np.arange(len(s)) + .5) / len(s), s) * h; return np.clip((np.arange(h)[:, None] - y[None]) / 6 + .5, 0, 1).astype(np.float32), y
