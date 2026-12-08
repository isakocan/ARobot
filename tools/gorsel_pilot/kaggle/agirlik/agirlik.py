# Kaggle CPU isi, bir kez calisir: TRELLIS.2 GGUF q8 agirliklarini indirip cikti olarak saklar.
import subprocess, time
subprocess.run("pip -q install -U huggingface_hub", shell=True)
from huggingface_hub import snapshot_download
t = time.time()
snapshot_download("ilintar/trellis2-gguf", allow_patterns=["q8/*"], local_dir="/kaggle/working/agirlik")
print(f"indirme {time.time() - t:.0f} s", flush=True)
subprocess.run("du -sh /kaggle/working/agirlik/q8; ls -la /kaggle/working/agirlik/q8; "
               "rm -rf /kaggle/working/agirlik/.cache", shell=True)
