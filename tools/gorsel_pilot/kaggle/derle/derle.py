# Kaggle GPU isi (CPU makinesinde nvcc yok), bir kez calisir: trellis.cpp'yi CUDA ile derler, programi cikti olarak kaydeder.
import os, subprocess, shutil, glob

COMMIT = "7c600c64b547fddb989c66df0b1cb045add788ed"
OUT = "/kaggle/working/trellis_bin"


def sh(k):
    print("$", k, flush=True)
    r = subprocess.run(k, shell=True)
    if r.returncode:
        raise SystemExit(f"hata ({r.returncode}): {k}")


sh("nvidia-smi; nproc; free -g | head -2; ls /usr/local | grep -i cuda || true")
nvcc = shutil.which("nvcc") or next(iter(glob.glob("/usr/local/cuda*/bin/nvcc")), None)
print("nvcc:", nvcc, flush=True)
if not nvcc:
    raise SystemExit("nvcc yok")
sh(f"{nvcc} --version")
sh("pip -q install ninja cmake")
sh("git clone -q https://github.com/pwilkin/trellis.cpp /tmp/t && cd /tmp/t && "
   f"git checkout -q {COMMIT} && git submodule update --init --recursive -q")
# CMake libcuda'yi kendisi bulamiyor (CUDA 13 imaji), yolu elle verilir.
sh("ls /usr/local/cuda/lib64/stubs /usr/local/cuda/targets/x86_64-linux/lib/stubs 2>&1 | head; "
   "ldconfig -p | grep -i libcuda.so || true")
bulunan = subprocess.run("find / -xdev \\( -name 'libcuda.so' -o -name 'libcuda.so.1' \\) "
                         "2>/dev/null; find /usr/local/nvidia /usr/lib64-nvidia /opt -name 'libcuda.so*' 2>/dev/null",
                         shell=True, capture_output=True, text=True).stdout.split()
print("bulunan:", bulunan, flush=True)
libcuda = next((x for x in bulunan if "stubs" in x), None) or next(iter(bulunan), None)
if not libcuda:
    raise SystemExit("libcuda bulunamadi")
print("libcuda:", libcuda, flush=True)
sh("cd /tmp/t && cmake -B build -G Ninja -DCMAKE_BUILD_TYPE=Release -DGGML_CUDA=ON "
   f"-DCMAKE_CUDA_COMPILER={nvcc} -DCMAKE_CUDA_ARCHITECTURES=75 -DBUILD_SHARED_LIBS=OFF "
   f"-DCUDA_cuda_driver_LIBRARY={libcuda}")
sh("cd /tmp/t && cmake --build build --target trellis-cli -j$(nproc)")
os.makedirs(OUT, exist_ok=True)
cli = glob.glob("/tmp/t/build/**/trellis-cli", recursive=True)[0]
shutil.copy2(cli, OUT)
for so in glob.glob("/tmp/t/build/**/*.so*", recursive=True):
    shutil.copy2(so, OUT)
sh(f"ls -la {OUT}; ldd {OUT}/trellis-cli | grep -i 'not found' || true; {OUT}/trellis-cli --help | head -40")
