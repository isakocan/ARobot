"""Robot kaydinin karelerini (t sn, 1280x720 gri) sirayla verir. Hem eski (kareler.mjpg) hem yeni (video.h264) kayitlari okur."""
import os, csv, collections
import numpy as np, cv2
from concurrent.futures import ThreadPoolExecutor
def satirlar(kl): return list(csv.DictReader(open(os.path.join(kl,'kareler.csv'))))
def parcalar(kl,n):
    "Kaydi anahtar karelerden n parcaya boler (paralel islemek icin)."
    s=satirlar(kl); a=[i for i,x in enumerate(s) if x.get('anahtar','1')=='1']; k=sorted({min(a,key=lambda i:abs(i-len(s)*q//n)) for q in range(n)}|{0}); return list(zip(k,k[1:]+[len(s)]))
def kareler(kl,renkli=False,bas=0,son=None):
    s=satirlar(kl)[bas:son]
    if os.path.exists(os.path.join(kl,'video.h264')):
        # Anahtar kareden baslayan parca gecici dosyaya kopyalanir, OpenCV sirayla cozer (kare sayisi satirlarla birebir)
        import tempfile
        bo=int(s[0]['ofset']); n=int(s[-1]['ofset'])+int(s[-1]['bayt'])-bo; y=tempfile.mktemp('.h264')
        with open(os.path.join(kl,'video.h264'),'rb') as f, open(y,'wb') as h: f.seek(bo); h.write(f.read(n))
        c=cv2.VideoCapture(y,cv2.CAP_FFMPEG)
        try:
            for a in s:
                v,g=c.read()
                yield float(a['t_ms'])/1000,(None if not v else g if renkli else cv2.cvtColor(g,cv2.COLOR_BGR2GRAY))
        finally: c.release(); os.remove(y)
        return
    f=open(os.path.join(kl,'kareler.mjpg'),'rb')
    def oku(b): return cv2.imdecode(np.frombuffer(b,np.uint8),1 if renkli else 0)
    with ThreadPoolExecutor(8) as ex:
        q=collections.deque()
        for a in s:
            f.seek(int(a['ofset'])); q.append((float(a['t_ms'])/1000,ex.submit(oku,f.read(int(a['bayt'])))))
            if len(q)>32: t,g=q.popleft(); yield t,g.result()
        while q: t,g=q.popleft(); yield t,g.result()
