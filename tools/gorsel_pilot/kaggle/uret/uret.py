# Kaggle GPU isi: derlenmis trellis-cli + saklanmis agirliklarla konseptlerden GLB uretir.
# Makinede 2 T4 var, isler iki GPU'ya paylastirilir (her GPU'da bir is).
import os, glob, shutil, subprocess, time, urllib.request, queue, threading

# (cikti adi, depodaki saydam resim, tohum[, ek bayraklar]). Tek resimden uretim.
# Gecmis turlar git gecmisinde.
# 9 Ara gece karari: sert yuzeyli esyalar ve aletler artik Blender Python ile uretiliyor (iskelet/kodla_esyalar.py -> modeller_kod/).
# Kaggle GPU kotasi yalniz zor organik yaratiklara ayrilir. Yeni organik is eklerken buraya yaz:
# ornek: ISLER = [("yaratik_ad", "klasor/alfa/ad.png", 42)]
ISLER = []
# kaggle/parcali.sh her turda bu satiri doldurur (None = hepsi). Biten parca hemen indirilir.
PARCA = None
if PARCA is not None:
    ISLER = [i for i in ISLER if i[0] in PARCA]
# --- ISLER SONU ---
FACES, ATLAS, RES = 4000, 1024, 1024
TABAN = ("https://raw.githubusercontent.com/isakocan/ARobot/feat/derinlik-xfeat-mimari/"
         "tools/gorsel_pilot/resimler/")
OUT = "/kaggle/working/modeller"
os.makedirs(OUT, exist_ok=True)

# Girdi: derleme ve agirlik islerinin ciktilari (kernel_sources), indirme/derleme yok.
kaynak = os.path.dirname(glob.glob("/kaggle/input/**/trellis-cli", recursive=True)[0])
shutil.copytree(kaynak, "/tmp/bin")  # salt okunur, calistirilabilir kopya
CLI = "/tmp/bin/trellis-cli"
os.chmod(CLI, 0o755)
MODELS = os.path.dirname(glob.glob("/kaggle/input/**/q8/*.gguf", recursive=True)[0])
GPU_SAYISI = int(subprocess.run("nvidia-smi -L | wc -l", shell=True, capture_output=True,
                                text=True).stdout.strip() or 1)
print("cli:", CLI, "agirlik:", MODELS, "gpu:", GPU_SAYISI, flush=True)

ortak = ["--models", MODELS, "--res", str(RES), "--atlas", str(ATLAS),
         "--faces", str(FACES), "--require-gpu"]
isler = queue.Queue()
os.makedirs("/tmp/girdi", exist_ok=True)
for ad, yol, tohum, *ek in ISLER:
    resim = f"/tmp/girdi/{ad}.png"
    urllib.request.urlretrieve(TABAN + yol, resim)
    isler.put((ad, [CLI, resim, f"{OUT}/{ad}.glb", "--seed", str(tohum)] + ortak + (ek[0] if ek else [])))


def isci(gpu):
    env = dict(os.environ, CUDA_VISIBLE_DEVICES=str(gpu),
               LD_LIBRARY_PATH="/tmp/bin:" + os.environ.get("LD_LIBRARY_PATH", ""))
    while True:
        try:
            ad, komut = isler.get_nowait()
        except queue.Empty:
            return
        t = time.time()
        with open(f"{OUT}/{ad}.log", "w") as log:
            r = subprocess.run(komut, stdout=log, stderr=subprocess.STDOUT, env=env)
        for fazla in (f"{OUT}/{ad}.ply", f"{OUT}/{ad}_base.png"):  # GLB yeterli, indirmeyi sisirmesin
            if os.path.exists(fazla):
                os.remove(fazla)
        print(f"[gpu{gpu}] {ad}: {'TAMAM' if r.returncode == 0 else 'HATA ' + str(r.returncode)}"
              f"  {time.time() - t:.0f} s", flush=True)
        if r.returncode:
            print(open(f"{OUT}/{ad}.log").read()[-1500:], flush=True)


iplikler = [threading.Thread(target=isci, args=(i,)) for i in range(GPU_SAYISI)]
for t in iplikler:
    t.start()
for t in iplikler:
    t.join()
subprocess.run(f"ls -la {OUT}", shell=True)
