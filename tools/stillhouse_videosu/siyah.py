"""çekimde siyah kalan kareleri sayar.  python siyah.py <oyun.mp4> ..."""
import sys, subprocess, re
for y in sys.argv[1:]:
    r = subprocess.run(['ffmpeg', '-hide_banner', '-i', y, '-vf', 'scale=96:54,blackdetect=d=0.01:pix_th=0.05:pic_th=0.99', '-an', '-f', 'null', '-'], capture_output=True, text=True).stderr
    print(y.split('/')[-2], re.findall(r'black_start:([\d.]+) black_end:([\d.]+)', r))
