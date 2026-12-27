# yolun gizlenme süresini gerçek dökümlerde tara: gizle sn, göster sn, uzakta gizle sn
import sys, glob, numpy as np
sys.stdout.reconfigure(encoding='utf-8')
def oku(ad):
    G={}; yer={}
    for l in open(ad).read().split('\n'):
        p=l.split(' ')
        if p[0]=='#pist': q=np.array(p[1:],float).reshape(-1,2); yer[len(q)]=q; continue
        if len(p)>5 and len(p[4])==len(p[5])>20: G.setdefault(len(p[4]),[]).append((float(p[0]),float(p[1]),float(p[2]),p[4],p[5]))
    for N,r in G.items():
        if r[-1][0]-r[0][0]>15 and N in yer: yield N,yer[N],r
def dene(N,P,r,gz,gs,uz):
    kan=np.zeros(N); kap=np.zeros(N,bool); son=np.full(N,-99.); on=None; yan=0; giz=top=0; gec=0; duv=0
    for t,x,z,h,n in r:
        nn=np.frombuffer(n.encode(),np.uint8); g=np.frombuffer(h.encode(),np.uint8)!=46; w=nn==ord('w'); yakin=nn==ord('.')
        u=np.hypot(P[:,0]-x,P[:,1]-z); sure=np.where(u>2.5,uz,gz)
        kan=np.clip(kan+np.where(w,.1/sure,-.1/gs),0,1); kan[yakin]=0
        kap=np.where(kan>=1,True,np.where(kan<=0,False,kap)); v=~kap
        top+=g.sum(); giz+=(g&~v).sum(); duv+=(g&w).sum(); gec+=(g&w&v).sum()
        if on is not None:
            f=g&on[0]&(v!=on[1]); d=f&v; yan+=(d&(t-son<3)).sum(); son[f&~v]=t
        son[~g]=-99.; on=(g,v)
    sn=r[-1][0]-r[0][0]; return yan/sn*60*237/N, 100*giz/max(1,top), 100*gec/max(1,duv), 100*duv/max(1,top)
D=[(ad,)+k for ad in sys.argv[1:] for k in oku(ad)]
print(len(D),'parca')
for gz,gs,uz in [(1,.4,1),(1,.4,2),(1.5,.4,2),(2,.4,2),(2,.4,3),(1,1.5,1),(1.5,1.5,2),(2,1.5,2),(2,2.5,2),(2,2.5,3)]:
    R=np.array([dene(N,P,r,gz,gs,uz) for ad,N,P,r in D]); print('gizle %.1f goster %.1f uzak %.1f | yanip sonme dk: ort %.1f en kotu %.1f | gizli %%%.1f | duvar varken gorunen %%%.0f'%(gz,gs,uz,R[:,0].mean(),R[:,0].max(),R[:,1].mean(),R[:,2].mean()), ' '.join('%.0f'%x for x in R[:,0]))
