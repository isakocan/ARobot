# Son kareyi zemin + duvar bicimine kaplayip kamerayi yurutme (docs/hizli-oyun/2, bolum 8). gor() = oyundaki Yansitma.cs karsiligi
#   python tools/hizli_oyun/yansitma_dene.py <tur klasoru> <baslangic sn> <bitis sn>
import csv,subprocess,sys,numpy as np,cv2
K=sys.argv[1]; T0,T1=float(sys.argv[2]),float(sys.argv[3])
R=lambda a:np.radians(a)
def Rx(a): c,s=np.cos(R(a)),np.sin(R(a)); return np.array([[1,0,0],[0,c,-s],[0,s,c]])
def Ry(a): c,s=np.cos(R(a)),np.sin(R(a)); return np.array([[c,0,s],[0,1,0],[-s,0,c]])
def Rz(a): c,s=np.cos(R(a)),np.sin(R(a)); return np.array([[c,-s,0],[s,c,0],[0,0,1]])
mount=Rz(90)@(Rz(2.12)@Rx(.36)); L2=Rz(.639)@Ry(-.578)@Rx(.949)
le1=(318.20,316.51,189.07,-.0280); le2=(960.28,317.94,190.24,-.0256)
def px(d,l):
    th=np.arccos(np.clip(d[...,2],-1,1)); n=np.maximum(np.hypot(d[...,0],d[...,1]),1e-6); r=th*(1+l[3]*(th*th-1))*l[2]
    return l[0]+d[...,0]/n*r, l[1]-d[...,1]/n*r, th
def ornek(img,dirs):
    d=dirs/np.linalg.norm(dirs,axis=-1,keepdims=True); d=d@mount.T
    c2=np.stack([-d[...,0],d[...,1],-d[...,2]],-1)@L2.T
    x1,y1,t1=px(d,le1); x2,y2,t2=px(c2,le2)
    on=t1<np.pi/2
    return cv2.remap(img,np.where(on,x1,x2).astype(np.float32),np.where(on,y1,y2).astype(np.float32),cv2.INTER_LINEAR)
W,H,FOV,E,h=960,432,88,4,.189
f=W/2/np.tan(R(FOV/2)); u,v=np.meshgrid(np.arange(W)-W/2+.5,np.arange(H)-H/2+.5)
ray=np.stack([u/f,-v/f,np.ones_like(u)],-1)@Rx(E).T   # +x sag, +y yukari, +z ileri, 4 derece asagi
def gor(img,yaw=0,ile=(0,0),duvar=2.5):
    """img'nin cekildigi yere gore kamera (sag,ileri) kadar kaymis, yaw kadar (saga +) donmus"""
    d=ray@Ry(yaw).T; o=np.array([ile[0],0,ile[1]])
    with np.errstate(divide='ignore',invalid='ignore'): tz=np.where(d[...,1]<0,-h/d[...,1],1e9)
    a=d[...,0]**2+d[...,2]**2; b=o[0]*d[...,0]+o[2]*d[...,2]; c=o[0]**2+o[2]**2-duvar**2
    tw=(-b+np.sqrt(b*b-a*c))/a
    return ornek(img,d*np.minimum(tz,tw)[...,None]+o)
kr=list(csv.DictReader(open(K+'/kareler.csv'))); t=np.array([float(a['t_ms'])/1000 for a in kr]); no=np.array([int(a['kare']) for a in kr])
i0=max(i for i in range(len(kr)) if t[i]<=T0 and kr[i]['anahtar']=='1'); i1=int(np.searchsorted(t,T1))
with open(K+'/video.h264','rb') as fh: fh.seek(int(kr[i0]['ofset'])); b=fh.read(int(kr[i1]['ofset'])-int(kr[i0]['ofset']))
p=subprocess.run(['ffmpeg','-loglevel','error','-f','h264','-i','-','-f','rawvideo','-pix_fmt','bgr24','-fps_mode','passthrough','-'],input=b,capture_output=True)
F=np.frombuffer(p.stdout,np.uint8).reshape(-1,720,1280,3); print('kare',len(F),'beklenen',i1-i0)
ds=[q for q in csv.DictReader(open(K+'/durum.csv')) if T0-1<float(q['t_ms'])/1000<T1+1]
pz={}
for q in ds: pz.setdefault(int(q['ekrandaki_kare']),(float(q['x']),float(q['z']),float(q['yaw']),float(q['t_ms'])/1000,int(q['sol']),int(q['sag'])))
if __name__=='__main__':
    g=lambda im:cv2.GaussianBlur(cv2.cvtColor(im,cv2.COLOR_BGR2GRAY),(0,0),1.5).astype(np.float32)
    zem=np.zeros((H,W),bool); zem[int(H*.62):,:]=True; ust=np.zeros((H,W),bool); ust[:int(H*.5),:]=True
    for of in range(-3,4):
        S=[]
        for n in sorted(pz):
            if n-1 not in pz: continue
            a,bb=pz[n-1],pz[n]; dx,dz=bb[0]-a[0],bb[1]-a[1]; dy=(bb[2]-a[2]+180)%360-180
            if np.hypot(dx,dz)<.018: continue
            ia,ib=n-1+of-no[i0],n+of-no[i0]
            # kare numarasi -> satir: en yakin satir
            ia=int(np.searchsorted(no,n-1+of))-i0; ib=int(np.searchsorted(no,n+of))-i0
            if ib<=ia or ia<0 or ib>=len(F): continue
            s,c=np.sin(R(a[2])),np.cos(R(a[2])); sag,ile=dx*c-dz*s,dx*s+dz*c
            A,B=g(gor(F[ia])),g(gor(F[ib])); C=g(gor(F[ia],dy,(sag,ile))); D=g(gor(F[ia],dy))
            S.append([np.abs(A-B)[zem].mean(),np.abs(D-B)[zem].mean(),np.abs(C-B)[zem].mean(),np.abs(A-B)[ust].mean(),np.abs(D-B)[ust].mean(),np.abs(C-B)[ust].mean()])
            if len(S)>=60: break
        S=np.array(S); print('kayma',of,'n',len(S),'zemin: hic %.2f yalniz donus %.2f donus+ilerleme %.2f | ust yari: %.2f %.2f %.2f'%tuple(S.mean(0)))
