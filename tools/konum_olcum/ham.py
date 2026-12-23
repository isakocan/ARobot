"""Robot kaydindan (mjpg ya da h264) bagimsiz ArUco tespiti cikarir: konum eklentisini olcmek icin "gercek goruntu yeri".
Kullanim: python ham.py <kayit_klasoru> <cikti.npz>
Eklentiden bagimsizdir: 12 sanal yuz, 2 kat cozunurluk. Koseler dort kenarin dogrularindan bulunur (KOSE=nokta: eski, yalniz cornerSubPix).
Sonuc robot ekseninde yon vektorleridir.
"""
import sys, os, csv
import numpy as np, cv2
from multiprocessing import Pool

L1=(318.20,316.51,189.07,-.0280); L2=(960.28,317.94,190.24,-.0256)
def don(rx,ry,rz):
    rx,ry,rz=np.radians([rx,ry,rz]); c,s=np.cos,np.sin
    X=np.array([[1,0,0],[0,c(rx),-s(rx)],[0,s(rx),c(rx)]]);Y=np.array([[c(ry),0,s(ry)],[0,1,0],[-s(ry),0,c(ry)]]);Z=np.array([[c(rz),-s(rz),0],[s(rz),c(rz),0],[0,0,1]])
    return Z@Y@X
L2D=don(.949,-.578,.639); EG=don(0,0,2.12)@don(.36,0,0)
def piksel(d):
    d=d/np.linalg.norm(d,axis=-1,keepdims=True); d=d@EG.T
    c=np.stack([-d[...,1],d[...,0],d[...,2]],-1); on=c[...,2]>=0
    k2=np.stack([-c[...,0],c[...,1],-c[...,2]],-1)@L2D.T
    k=np.where(on[...,None],c,k2); L=np.where(on[...,None],np.array(L1),np.array(L2))
    th=np.arccos(np.clip(k[...,2],-1,1)); n=np.maximum(np.hypot(k[...,0],k[...,1]),1e-12)
    r=th*(1+L[...,3]*(th*th-1))*L[...,2]; return (L[...,0]+k[...,0]/n*r).astype(np.float32),(L[...,1]-k[...,1]/n*r).astype(np.float32)
W,H,FOV,PITCH=800,700,75,15
F=W/2/np.tan(np.radians(FOV/2))
def yuz(yaw):
    y,p=np.radians([yaw,PITCH]); il=np.array([np.sin(y)*np.cos(p),np.sin(p),np.cos(y)*np.cos(p)]); sag=np.array([np.cos(y),0,-np.sin(y)])
    as_=np.cross(il,sag); as_=-as_ if as_[1]>0 else as_; R=np.stack([sag,as_,il],1)
    u,v=np.meshgrid(np.arange(W)+.5,np.arange(H)+.5); d=np.stack([(u-W/2)/F,(v-H/2)/F,np.ones_like(u)],-1)@R.T
    return R,*piksel(d)
YUZ=None; DET=None
KENAR=os.environ.get('KOSE','kenar')!='nokta'
def kenardan(im,k,yari_cap=6.):
    "bulaniklik koseyi iceri ceker, duz kenari oynatmaz: koseler kenarlara oturtulan dogrularin kesisimi"
    k=k.astype(float); m=k.mean(0); D=[]
    for j in range(4):
        P,d=k[j],k[(j+1)%4]-k[j]; L=np.hypot(*d); 
        if L<12: return k
        t=d/L; n=np.array([t[1],-t[0]]); n=n if n@(P-m)>0 else -n
        pay=np.clip(5.5/L,.12,.30); N=int(np.clip(L,16,80)); q=L*np.linspace(pay,1-pay,N); yari=np.clip(L/6*.8,3.,yari_cap); x=np.linspace(-yari,yari,21); a=e=0.
        for _ in range(3):
            o=a+e*q; B=P+t*q[:,None]+n*o[:,None]; S=B[:,None]+n*x[:,None]
            g=cv2.remap(im,S[...,0].astype(np.float32),S[...,1].astype(np.float32),cv2.INTER_LINEAR).astype(float); f=np.maximum(np.diff(g,axis=1),0); w=f.sum(1); ok=w>14
            if ok.sum()<8: return k
            y=o[ok]+(f[ok]@((x[1:]+x[:-1])/2))/w[ok]; qq,ww=q[ok],w[ok]; i=np.ones(len(y),bool)
            for _ in range(2):
                e,a=np.polyfit(qq[i],y[i],1,w=np.sqrt(ww[i])); i=np.abs(y-a-e*qq)<1.6
                if i.sum()<8: return k
        D.append((P+n*a,t+n*e))
    c=[]
    for j in range(4):
        (p0,d0),(p1,d1)=D[j-1],D[j]; det=d0[0]*d1[1]-d0[1]*d1[0]
        if abs(det)<.15: return k
        z=((p1-p0)[0]*d1[1]-(p1-p0)[1]*d1[0])/det; c.append(p0+z*d0)
    c=np.array(c); return c if np.hypot(*(c-k).T).max()<5 else k
def kare(a):
    global YUZ,DET
    g=a
    if YUZ is None:
        cv2.setNumThreads(1); YUZ=[yuz(y) for y in range(0,360,45)]
        p=cv2.aruco.DetectorParameters(); p.cornerRefinementMethod=cv2.aruco.CORNER_REFINE_SUBPIX; p.errorCorrectionRate=0.
        DET=cv2.aruco.ArucoDetector(cv2.aruco.getPredefinedDictionary(cv2.aruco.DICT_4X4_50),p)
    if g is None: return {}
    r={}
    for R,mx,my in YUZ:
        im=cv2.remap(g,mx,my,cv2.INTER_LINEAR); c,i,_=DET.detectMarkers(im)
        if i is None: continue
        for k,id_ in zip(c,i.ravel()):
            if id_>7: continue
            k=k[0].astype(float); mz=abs(k.mean(0)-[W/2,H/2]).sum()
            if id_ in r and r[id_][0]<=mz: continue
            if KENAR: k=kenardan(im,k)
            d=np.stack([(k[:,0]+.5-W/2)/F,(k[:,1]+.5-H/2)/F,np.ones(4)],-1)@R.T
            r[int(id_)]=(mz,d/np.linalg.norm(d,axis=1,keepdims=True))
    return {k:v[1] for k,v in r.items()}
def parca(a):
    from oku import kareler
    return [(t,kare(g)) for t,g in kareler(a[0],False,a[1],a[2])]
if __name__=='__main__':
    from oku import parcalar
    kl,cik=sys.argv[1:3]
    with Pool(12) as p: q=p.map(parca,[(kl,*x) for x in parcalar(kl,48)],chunksize=1)
    T=[t for x in q for t,_ in x]; r=[k for x in q for _,k in x]
    D=np.full((len(r),8,4,3),np.nan)
    for i,q in enumerate(r):
        for k,v in q.items(): D[i,k]=v
    np.savez_compressed(cik,yon=D,t=np.array(T))
    print(len(r),'kare; isaret basina gorulme:',(~np.isnan(D[:,:,0,0])).sum(0))
