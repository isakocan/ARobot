# Ekran videosunun akiciligi: donuk kare orani ve kareler arasi kayma sicramasi (piksel)
#   python tools/hizli_oyun/video_akis.py video.mp4
# Olculen (17 Ara, gercek kayit, 960x432): eski kamera donuk %83, alt dikey 1,16 | goz donuk %0, alt dikey 0,17
import sys,cv2,numpy as np
c=cv2.VideoCapture(sys.argv[1]); o=None; V=[]
while True:
    ok,f=c.read()
    if not ok: break
    k=960/f.shape[1]; g=cv2.resize(cv2.cvtColor(f,cv2.COLOR_BGR2GRAY),(480,int(f.shape[0]*k/2)),interpolation=cv2.INTER_AREA); h=len(g)
    if o is not None:
        q=cv2.calcOpticalFlowFarneback(o,g,None,.5,3,21,3,5,1.1,0)*2; u,a=q[int(h*.1):int(h*.45)],q[int(h*.55):int(h*.8)]
        V.append([np.median(u[...,0]),np.median(u[...,1]),np.median(a[...,0]),np.median(a[...,1]),np.median(np.hypot(q[...,0],q[...,1]))])
    o=g
V=np.array(V); j=np.abs(np.diff(V[:,:4],axis=0)); m=V[:,4]
print(f'kare {len(V)} | donuk %{100*np.mean(m<.15):.0f} | kayma p95 {np.percentile(m,95):.1f} px | sicrama ort: ust yatay {j[:,0].mean():.2f} ust dikey {j[:,1].mean():.2f} alt yatay {j[:,2].mean():.2f} alt dikey {j[:,3].mean():.2f}')
