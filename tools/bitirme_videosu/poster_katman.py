"""aynı anın katmanları: kamera, işaret, hareket, zemin, oyun (hepsi 1920 genişlikte)"""
import sys; S=sys.argv[1]; sys.argv=[sys.argv[0],S+'/ara','.']; sys.path.insert(0,'tools/bitirme_videosu')
from film import *; from derinlik import ters, zemin_siniri, sinir_ortu
import glob
T0=77.367; plan=np.genfromtxt(ARA+'/afis/plan.csv',delimiter=',',names=True); f=min(glob.glob(ARA+'/afis/ar/*.png'),key=lambda f:abs(plan['t'][int(f[-9:-4])]-T0)); r=plan[int(f[-9:-4])]; W_,H_=1920,1080
B=Birlestir(ARA,r['t']-.8,r['t']+.6); A=B.A; yaw=r['bak']+r['ek']; g=A.cek(r['t'],r['x'],r['z'],yaw,r['egim'],r['fov'],w=W_,h=H_,net=.5); g=(255*(g/255.)**.8).astype(np.uint8); cv2.imwrite(S+'/uc/k1.png',g)
ar=cv2.resize(cv2.imread(f,-1),(W_,H_),interpolation=cv2.INTER_AREA); cv2.imwrite(S+'/uc/k5.png',ar); cv2.imwrite(S+'/uc/son.jpg',B.koy(A.cek(r['t'],r['x'],r['z'],yaw,r['egim'],r['fov'],w=3840,h=2160,net=.6),(cv2.imread(f,-1),1.)),[1,94])
i=max(0,int(np.searchsorted(A.T,r['t']+1e-3))-1); poz=[float(np.interp(A.T[i],A.k[:,0],A.k[:,j])) for j in (1,2,3)]
gri=cv2.cvtColor(g,cv2.COLOR_BGR2GRAY); L=np.zeros((H_,W_,4),np.uint8); im=Image.fromarray(L); d=ImageDraw.Draw(im); F=W_/2/np.tan(np.radians(r['fov']/2)); _,M_=konum_yukle()
bul=ham.kare(cv2.cvtColor(A.R[i][1],cv2.COLOR_BGR2GRAY)); say=0
for n,v in bul.items():
    v=v@(ham.don(0,yaw-poz[2],0)@ham.don(r['egim'],0,0))
    if v[:,2].min()<=.05: continue
    P=np.stack([W_/2+v[:,0]/v[:,2]*F,H_/2-v[:,1]/v[:,2]*F],1)
    if P[:,0].max()<0 or P[:,0].min()>W_: continue
    c=P.mean(0); Q=[tuple(c+(p-c)*1.15) for p in P]; d.polygon(Q,fill=(255,138,31,90)); d.line(Q+Q[:2],fill=(255,138,31,255),width=16); say+=1; print('isaret',n,P.round())
im.save(S+'/uc/k2.png')
g0=cv2.cvtColor(A.cek(r['t']-.28,*[float(v) for v in (r['x'],r['z'])],yaw,r['egim'],r['fov'],w=W_,h=H_,net=0),cv2.COLOR_BGR2GRAY)
# hareket izi: noktalar önceki karedeki yerlerine çizgiyle bağlı
i0=max(0,i-4); a0=A.kare(i0); 
def goruntu(j):
    F_=torch; v,u=torch.meshgrid(torch.arange(H_,device=D)+.5,torch.arange(W_,device=D)+.5,indexing='ij'); q=torch.stack([(u-W_/2)/F,-(v-H_/2)/F,torch.ones_like(u)],-1)@torch.tensor(don_(yaw-poz[2],r['egim']),device=D,dtype=torch.float32).T; return cv2.cvtColor(np_(ornek(A.kare(j),q)),cv2.COLOR_BGR2GRAY)
ga,gb=goruntu(i),goruntu(i0); q=cv2.goodFeaturesToTrack(ga,160,.008,46); s,st,e=cv2.calcOpticalFlowPyrLK(ga,gb,q,None,winSize=(41,41),maxLevel=5); im=Image.fromarray(L); d=ImageDraw.Draw(im); z=0
b,ok_,_=cv2.calcOpticalFlowPyrLK(gb,ga,s,None,winSize=(41,41),maxLevel=5)
for p,o,x,y,geri in zip(q[:,0],s[:,0],st[:,0],e[:,0],b[:,0]):
    if not x or np.hypot(*(geri-p))>1.5 or np.hypot(*(p-o))>260: continue
    d.line((*o,*p),fill=(255,138,31,255),width=9); d.ellipse((p[0]-13,p[1]-13,p[0]+13,p[1]+13),fill=(255,138,31,255)); z+=1
print('nokta',z); im.save(S+'/uc/k3.png')
ac,y=sinir_ortu(zemin_siniri(ters(g),r['egim'],r['fov'],W_,H_),W_,H_); k=np.zeros((H_,W_,4),np.float32); k[...,:3]=(92,200,70); k[...,3]=150*ac; ke=np.clip(1-abs(np.arange(H_)[:,None]-y[None])/7+.5,0,1); k[...,3]=np.maximum(k[...,3],255*ke); cv2.imwrite(S+'/uc/k4.png',k.astype(np.uint8))
o=[cv2.resize(cv2.imread(S+f'/uc/k{n}.png',-1)[...,:4],(640,360)) for n in range(1,6)]; t=lambda a:a[...,:3] if a.shape[2]==3 else (a[...,:3]*(a[...,3:]/255.)+225*(1-a[...,3:]/255.)).astype(np.uint8); cv2.imwrite(S+'/uc/kon.jpg',np.vstack([np.hstack([t(x) for x in o[:3]]),np.hstack([t(o[3]),t(o[4]),t(o[0])*0])]))
