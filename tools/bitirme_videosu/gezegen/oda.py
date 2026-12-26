import sys; S=sys.argv[1]; sys.path.insert(0,'tools/bitirme_videosu')
from arka import *
ara=S+'/ara'; z=np.load(ara+'/yol.npz')['kare']
N,K,CIK=int(sys.argv[2]),float(sys.argv[3]),sys.argv[4]
v,u=torch.meshgrid(torch.arange(N,device=D)+.5,torch.arange(N,device=D)+.5,indexing='ij'); X=(u-N/2)/(N/2); Y=-(v-N/2)/(N/2); r=torch.hypot(X,Y); th=2*torch.atan(r*K)
d=torch.stack([X/r*torch.sin(th),-torch.cos(th),Y/r*torch.sin(th)],-1)
A=Arka(ara,42.0,43.6); m=(A.T>41.9)&(A.T<43.7); I=np.nonzero(m)[0]; print(len(I))
top=0; ref=None
for i in I:
    c=ornek(A.kare(int(i)),d); 
    if ref is None: ref=c
    print(i, round(float((c-ref).abs().mean()),4), end=' '); top=top+c
c=top/len(I); 
for s,g in ((3.2,.9),(7.5,.6)): c=c+g*(c-bulanik(c,s)).clamp(-.08,.08)
cv2.imwrite(S+'/gez/'+CIK,(c.clamp(0,1)[0].permute(1,2,0)*255).byte().cpu().numpy())
