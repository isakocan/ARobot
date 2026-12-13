"""Kamera yüksekliği ve eğimini zemin dokusunun iki kare arasındaki hareketinden ölçer.
  python tools/konum_olcum/zemin_kalibre.py <ara klasör>   (klasörde ham.py + calistir.py çıktısı <kayıt>_ref.npz olmalı)"""
import sys,csv,numpy as np,cv2; S=sys.argv[1]+'/'; sys.path[:0]=[S,'tools/konum_olcum']
import ham; from ham import don,L1,L2,L2D
from scipy.optimize import minimize
V='C:/Users/PC/Desktop/ARobot/veri_setleri/';KL={'canli':'canli_test_13ara','oda':'datasets-v1/oda_15fps_gt/oda_15fps'}
def piksel(d,EG,f=1.):
    d=d/np.linalg.norm(d,axis=-1,keepdims=True)@EG.T
    c=np.stack([-d[...,1],d[...,0],d[...,2]],-1); on=c[...,2]>=0; k2=np.stack([-c[...,0],c[...,1],-c[...,2]],-1)@L2D.T; k=np.where(on[...,None],c,k2)
    A=np.where(on,1,0); th=np.arccos(np.clip(k[...,2],-1,1)); n=np.maximum(np.hypot(k[...,0],k[...,1]),1e-12)
    cx=np.where(on,L1[0],L2[0]);cy=np.where(on,L1[1],L2[1]);fc=np.where(on,L1[2],L2[2])*(1+(f-1)*(th/(np.pi/2))**2)
    return (cx+k[...,0]/n*th*fc).astype(np.float32),(cy-k[...,1]/n*th*fc).astype(np.float32)
n=33;px=.006;uu,vv=np.meshgrid((np.arange(n)-n//2)*px,(n//2-np.arange(n))*px)
def hazir(ad,adim,m0,m1,k=6):
    r=np.load(S+ad+'_ref.npz'); bas=int(r['bas']); p=r['poz']; s=list(csv.DictReader(open(V+KL[ad]+'/kareler.csv'))); f=open(V+KL[ad]+'/kareler.mjpg','rb'); G=[]
    def oku(i): f.seek(int(s[i]['ofset'])); return cv2.imdecode(np.frombuffer(f.read(int(s[i]['bayt'])),np.uint8),0)
    for a in range(0,len(p)-8,adim):
        d=p[a+k]-p[a]; m=np.hypot(d[0],d[1])
        if not(m0<m<m1) or abs(d[2])>np.radians(5): continue
        c,q=np.cos(p[a,2]),np.sin(p[a,2]); G.append((oku(bas+a),oku(bas+a+k),np.array([d[0]*c-d[1]*q,d[0]*q+d[1]*c]),d[2]))
    return G
YA=[(a,r) for a in (0,20,40,60,120,130,170,180,190,240,300,320,340) for r in(.42,.52,.65,.8,.95)]
X0=np.stack([np.sin(np.radians(a))*r+uu for a,r in YA]);Z0=np.stack([np.cos(np.radians(a))*r+vv for a,r in YA]); K=len(YA)
def yg(t): f=t.reshape(K,n,n); o=np.stack([x-cv2.GaussianBlur(x,(0,0),4) for x in f]); return o[:,4:-4,4:-4]
def skor(x,G,ayr=False):
    H,yan,il=x[:3]; f=x[3] if len(x)>3 else 1.; EG=don(0,0,yan)@don(-il,0,0); mA=[q.reshape(K*n,n) for q in piksel(np.stack([X0,np.full_like(X0,-H),Z0],-1),EG,f)]; T=[]
    for A,B,t,dy in G:
        a=yg(cv2.remap(A,*mA,1).astype(np.float32)); X=X0-t[0];Z=Z0-t[1]; c,s=np.cos(dy),np.sin(dy); m=piksel(np.stack([X*c-Z*s,np.full_like(X,-H),X*s+Z*c],-1),EG,f)
        b=yg(cv2.remap(B,*[q.reshape(K*n,n) for q in m],1).astype(np.float32)); nc=(a*b).sum((1,2))/np.sqrt((a*a).sum((1,2))*(b*b).sum((1,2))+50.*a[0].size); T.append(nc)
    T=np.array(T); return T if ayr else -np.clip(T,-.1,1).mean()
if __name__=='__main__':
    for ad in('oda','canli'):
        G=hazir(ad,5,.05,.16); print(ad,len(G),'mevcut ayar skor',-skor([.1721,2.46,.73],G).round(4))
        for nm,x0 in(('3p',[.19,2.0,.2]),('4p',[.18,2.0,.2,1.0])):
            s0=np.array([x0]+[np.array(x0)+e for e in np.diag([.012,.5,.5,.02][:len(x0)])]); r=minimize(skor,x0,args=(G,),method='Nelder-Mead',options=dict(initial_simplex=s0,xatol=1e-3,fatol=1e-5,maxiter=140)); print('  ',nm,r.x.round(4),'skor',-r.fun.round(4))
        Ts=skor(r.x[:3] if len(r.x)==3 else r.x,G,True).mean(0); 
