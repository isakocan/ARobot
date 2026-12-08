# Kaggle GPU isi: derlenmis trellis-cli + saklanmis agirliklarla konseptlerden GLB uretir.
# Makinede 2 T4 var, isler iki GPU'ya paylastirilir (her GPU'da bir is).
import os, glob, shutil, subprocess, time, urllib.request, queue, threading

YARATIKLAR = ["barghest"]
FACES, ATLAS, RES, SEED = 4000, 1024, 1024, 42
TABAN = ("https://raw.githubusercontent.com/isakocan/ARobot/feat/derinlik-xfeat-mimari/"
         "tools/gorsel_pilot/resimler/")
ACILAR = ["capraz_on", "on", "sag", "arka", "sol"]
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

ortak = ["--models", MODELS, "--res", str(RES), "--atlas", str(ATLAS), "--seed", str(SEED),
         "--faces", str(FACES), "--require-gpu"]
isler = queue.Queue()
for y in YARATIKLAR:
    g = f"/tmp/girdi/{y}"
    os.makedirs(g, exist_ok=True)
    for a in ACILAR:
        url = TABAN + (f"alfa/{a}.png" if y == "barghest" else f"{y}/alfa/{a}.png")
        urllib.request.urlretrieve(url, f"{g}/{a}.png")
    isler.put((f"{y}_tek", [CLI, f"{g}/capraz_on.png", f"{OUT}/{y}_tek.glb"] + ortak))
    isler.put((f"{y}_4aci", [CLI, f"{g}/on.png", f"{OUT}/{y}_4aci.glb",
                             "--view", f"{g}/sag.png:90", "--view", f"{g}/arka.png:180",
                             "--view", f"{g}/sol.png:270"] + ortak))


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
