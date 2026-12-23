"""Ofis panosundaki karakalem yaratık çizimlerini 3B portrelerden üretir (yapay zekâ kullanmaz).
  PYTHONIOENCODING=utf8 python tools/gorsel_uret/kroki.py [çıktı klasörü]
Sıra YaratikId ile aynıdır. Panoda kart ~60 piksel görünür: çizgi kalın, biçim iri tutulur."""
import sys, os
import numpy as np, cv2
SIRA=['Karakoncolos','Kobold','Gremlin','Ifrit','Barghest','Changeling','Lampad','Dullahan','Kikimora','Wisp']
P='unity/Assets/_Project/UI/Stillhouse/Portreler/'; CIK=sys.argv[1] if len(sys.argv)>1 else 'unity/Assets/_Project/Resources/Gorsel'
W,H=384,512
def kagit(r):
    "eski defter sayfası: lekeli, lifli, köşeleri koyu"
    g=np.zeros((H,W),np.float32)
    for s,a in ((120,1.),(40,.6),(6,.35),(1.2,.5)): n=r.normal(0,1,(H,W)).astype(np.float32); n=cv2.GaussianBlur(n,(0,0),s); g+=a*n/(n.std()+1e-6)
    y,x=np.mgrid[0:H,0:W]; kose=((x/W-.5)**2+(y/H-.5)**2)*2
    return np.clip(.90+.012*g-.13*kose,0,1)[...,None]*np.array([.80,.90,.96],np.float32)      # BGR
def tarama(koyu,r,aci,sik):
    "koyuluk arttıkça sıklaşan elle çizilmiş çizgiler"
    y,x=np.mgrid[0:H,0:W].astype(np.float32); a=np.radians(aci); d=x*np.cos(a)+y*np.sin(a); b=-x*np.sin(a)+y*np.cos(a)
    yal=cv2.GaussianBlur(r.normal(0,1,(H,W)).astype(np.float32),(0,0),14); yal/=yal.std()+1e-6
    c=.5+.5*np.sin((d+yal*2.2+6*np.sin(b/70))*2*np.pi/sik); es=1-np.clip(koyu,0,1)
    return np.clip((c-es)*3.2,0,1)
def ciz(ad,i):
    r=np.random.default_rng(40+i); p=cv2.imread(P+ad+'.png',cv2.IMREAD_UNCHANGED).astype(np.float32)/255; al=p[...,3]; ys,xs=np.nonzero(al>.15)
    p=p[ys.min():ys.max()+1,xs.min():xs.max()+1]; h,w=p.shape[:2]; s=min((W*.80)/w,(H*.80)/h); p=cv2.resize(p,(int(w*s),int(h*s)),interpolation=cv2.INTER_AREA if s<1 else cv2.INTER_CUBIC); h,w=p.shape[:2]
    al=np.zeros((H,W),np.float32); g=np.ones((H,W),np.float32); oy,ox=(H-h)//2,(W-w)//2; a=np.clip(p[...,3],0,1); al[oy:oy+h,ox:ox+w]=a; l=(p[...,:3]@np.array([.114,.587,.299],np.float32)); g[oy:oy+h,ox:ox+w]=l*a+(1-a)
    ic=al>.5; v=g[ic]; lo,hi=np.percentile(v,[2,98]); t=np.clip((g-lo)/(hi-lo+1e-6),0,1); t=cv2.createCLAHE(2.2,(6,6)).apply((t*255).astype(np.uint8)).astype(np.float32)/255
    t=cv2.GaussianBlur(t,(0,0),1.6); koyu=(1-t)*al
    # çizgiler: dış hat + iç kenarlar, elle titremiş
    kx,ky=[cv2.GaussianBlur(r.normal(0,1,(H,W)).astype(np.float32),(0,0),22)*30 for _ in range(2)]; y,x=np.mgrid[0:H,0:W].astype(np.float32)
    def titret(m): return cv2.remap(m,x+kx,y+ky,cv2.INTER_LINEAR,borderValue=0)
    m=(al>.5).astype(np.uint8); uz=cv2.distanceTransform(m,cv2.DIST_L2,5)+cv2.distanceTransform(1-m,cv2.DIST_L2,5)-.5; kal=2.3+1.1*cv2.GaussianBlur(r.normal(0,1,(H,W)).astype(np.float32),(0,0),30)*30   # kalem bastıkça kalınlaşan tek dış hat
    dis=np.exp(-(uz/np.clip(kal,1.4,4.2))**2)
    dog=cv2.GaussianBlur(t,(0,0),1.5)-cv2.GaussianBlur(t,(0,0),4.); ick=np.clip(-dog*13-.18,0,1)*al
    kalem=np.clip(dis,0,1)*.95
    kalem=np.maximum(kalem,titret(np.clip(dis,0,1))*.6); kalem=np.maximum(kalem,ick*.8)
    tr=np.maximum(tarama(np.clip(koyu*1.1-.18,0,1),r,38,7.5)*.62,tarama(np.clip(koyu*1.25-.62,0,1),r,-32,7.)*.6)*(al>.4)
    kalem=np.maximum(kalem,tr); kalem=np.maximum(kalem,np.clip(koyu-.72,0,1)*1.6)
    doku=.72+.28*np.clip(.5+.9*cv2.GaussianBlur(r.normal(0,1,(H,W)).astype(np.float32),(0,0),.8),0,1); kalem=np.clip(kalem*doku,0,1)[...,None]
    # yere bastığı yerde birkaç karalama çizgisi
    z=np.zeros((H,W),np.float32); alt=oy+h-2
    for _ in range(9): xx=r.normal(W/2,w*.30); u=r.uniform(.12,.30)*w; yy=alt+r.uniform(-4,12); cv2.line(z,(int(xx-u),int(yy)),(int(xx+u),int(yy+r.uniform(-3,3))),float(r.uniform(.35,.7)),2,cv2.LINE_AA)
    kalem=np.maximum(kalem,(z*(1-al))[...,None]*.7)
    k=kagit(r); return np.clip(k*(1-kalem*.90)+np.array([.22,.20,.21],np.float32)*kalem*.90,0,1)
if __name__=='__main__':
    os.makedirs(CIK,exist_ok=True)
    for i,ad in enumerate(SIRA): cv2.imwrite(f'{CIK}/kroki_{i}.jpg',(ciz(ad,i)*255).astype(np.uint8),[cv2.IMWRITE_JPEG_QUALITY,90])
    print(len(SIRA),'çizim')
