"""Eşdikdörtgen karelerde DAP panorama derinlik modelini çalıştırır, metre cinsinden derinlik .npy yazar.
Kullanım (WSL, /root/derinlik/venv): /root/derinlik/venv/bin/python /mnt/c/.../tools/slam_deneme/derinlik_cikar.py --harita kayitlar/slam/sonuc/h1/harita.json --kareler kayitlar/slam/ekdortgen_olcum_ham --cikti /root/derinlik/cikti/h1 [--hassasiyet fp16|fp32] [--normalize imagenet|yok]
Çıktı birimi (kaynak koddan): ağ çıkışı = derinlik/100 (DAP/datasets/deep360.py:164 gt/100, DAP/networks/dap.py:34 pred*max_depth(1.0), DAP/test/infer.py:96 '100m' görselleştirme pred 0..1 = 0..100 m).
npy = float16 metre (512x1024), yanında .mask.npy (uint8, 1 = model 'derinlik geçerli' dedi; 0 = gökyüzü/geçersiz, derinlik 100 m'ye sabitlenir)."""
import argparse, json, os, sys, time, threading, subprocess
import numpy as np

DAP = os.environ.get("DAP_DIR", "/root/derinlik/DAP")
AGIRLIK = os.environ.get("DAP_AGIRLIK", "/root/derinlik/agirlik/DAP-weights")


def kare_eslestir(harita, zamanlar_csv):
    """anahtar kare t (sn) -> kare numarası: zamanlar.csv (sira,kare,t_ms) içindeki en yakın t_ms."""
    z = np.loadtxt(zamanlar_csv, delimiter=",", skiprows=1)
    kare, t_ms = z[:, 1].astype(int), z[:, 2]
    out = []
    for k in harita["anahtar_kareler"]:
        i = int(np.argmin(np.abs(t_ms - float(k["t"]) * 1000.0)))
        out.append((int(k["id"]), int(kare[i]), float(abs(t_ms[i] - float(k["t"]) * 1000.0))))
    return out


class VramIzleyici(threading.Thread):
    def __init__(self):
        super().__init__(daemon=True); self.dur = False; self.tepe = 0
    def run(self):
        while not self.dur:
            try:
                s = subprocess.run(["nvidia-smi", "--query-gpu=memory.used", "--format=csv,noheader,nounits"], capture_output=True, text=True).stdout
                self.tepe = max(self.tepe, int(s.split()[0]))
            except Exception:
                pass
            time.sleep(0.2)


def main():
    ap = argparse.ArgumentParser()
    ap.add_argument("--harita", required=True)
    ap.add_argument("--kareler", required=True)
    ap.add_argument("--cikti", required=True)
    ap.add_argument("--hassasiyet", default="fp32", choices=["fp32", "fp16"])
    ap.add_argument("--normalize", default="imagenet", choices=["imagenet", "yok"])
    ap.add_argument("--cihaz", default="cuda")
    ap.add_argument("--sinir", type=int, default=0, help="yalnız ilk N anahtar kare (deneme)")
    a = ap.parse_args()
    import torch, cv2, yaml
    torch.set_num_threads(4)
    sys.path.insert(0, DAP)
    os.chdir(DAP)  # dinov3 yerel depo yolu göreli
    from networks.models import make
    harita = json.load(open(a.harita))
    esl = kare_eslestir(harita, os.path.join(a.kareler, "zamanlar.csv"))
    if a.sinir:
        esl = esl[:a.sinir]
    os.makedirs(a.cikti, exist_ok=True)
    cfg = yaml.safe_load(open(os.path.join(DAP, "config/infer.yaml")))
    t0 = time.time()
    m = make(cfg["model"])
    state = torch.load(os.path.join(AGIRLIK, "model.pth"), map_location="cpu")
    ms = m.state_dict()
    yok = [k for k in ms if k not in state]
    m.load_state_dict({k: v for k, v in state.items() if k in ms}, strict=False)
    m = m.to(a.cihaz).eval()
    if a.hassasiyet == "fp16":
        m = m.half()
    if a.cihaz == "cuda":
        torch.cuda.synchronize()
    yukleme = time.time() - t0
    print("yukleme_sn %.2f ; state'te olmayan parametre: %d" % (yukleme, len(yok)), flush=True)
    iz = VramIzleyici(); iz.start()
    ort = np.array([0.485, 0.456, 0.406], np.float32); std = np.array([0.229, 0.224, 0.225], np.float32)
    sureler = []
    csv = open(os.path.join(a.cikti, "kareler.csv"), "w"); csv.write("anahtar_id,kare,t_fark_ms,sure_ms\n")
    for n, (kid, kare, fark) in enumerate(esl):
        img = cv2.imread(os.path.join(a.kareler, "%06d.jpg" % kare))
        img = cv2.resize(img, (1024, 512), interpolation=cv2.INTER_AREA)
        rgb = cv2.cvtColor(img, cv2.COLOR_BGR2RGB).astype(np.float32) / 255.0
        if a.normalize == "imagenet":
            rgb = (rgb - ort) / std
        x = torch.from_numpy(rgb.transpose(2, 0, 1)).unsqueeze(0).to(a.cihaz)
        if a.hassasiyet == "fp16":
            x = x.half()
        if a.cihaz == "cuda":
            torch.cuda.synchronize()
        t1 = time.time()
        with torch.inference_mode():
            o = m(x)
        if a.cihaz == "cuda":
            torch.cuda.synchronize()
        dt = (time.time() - t1) * 1000
        d = o["pred_depth"][0, 0].float().cpu().numpy() * 100.0   # metre
        gecerli = (1 - o["pred_mask"][0, 0].float().cpu().numpy()) > 0.5   # infer.py:60-62 ile aynı mantık
        d[~gecerli] = 100.0
        np.save(os.path.join(a.cikti, "%06d.npy" % kid), d.astype(np.float16))
        np.save(os.path.join(a.cikti, "%06d.mask.npy" % kid), gecerli.astype(np.uint8))
        sureler.append(dt); csv.write("%d,%d,%.1f,%.1f\n" % (kid, kare, fark, dt))
        if n % 10 == 0:
            print(n, kid, kare, "%.0f ms" % dt, flush=True)
    iz.dur = True
    s = np.array(sureler)
    ozet = {"model_yukleme_sn": yukleme, "kare": len(s), "ilk_kare_ms": float(s[0]),
            "kare_ms_medyan_ilk_haric": float(np.median(s[1:])) if len(s) > 1 else None,
            "nvidia_smi_tepe_MiB": iz.tepe, "hassasiyet": a.hassasiyet, "normalize": a.normalize, "cihaz": a.cihaz}
    if a.cihaz == "cuda":
        ozet["torch_max_memory_allocated_MiB"] = torch.cuda.max_memory_allocated() / 2**20
    json.dump(ozet, open(os.path.join(a.cikti, "calisma_ozeti.json"), "w"), indent=1)
    print(json.dumps(ozet, indent=1))


if __name__ == "__main__":
    main()
