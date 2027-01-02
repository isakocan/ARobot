from rakip import *
import itertools
def duello(T,s,nit,tb,rs,P):
    top=s[-1]; S=[s[0]+.34,s[0]+.30]; V=[0.,0.]; G=np.zeros((len(T),2)); mod=[0,0]; say=[0.,0.]; bek=[0.,0.]; vp=0.; soguk=[0.,0.]; v=np.gradient(s,DT)
    for i,t in enumerate(T):
        vp+=(np.clip(v[i],0,.6)-vp)*(1-np.exp(-DT/.7)); kalan=top-s[i]
        for k in (0,1):
            f=S[k]-s[i]; soguk[k]-=DT
            if kalan>P['son']:
                if mod[k]==0:
                    hed=P['sonOn'][k] if kalan<P['yak'] else P['on'][k]
                    if nit[i] and f<P['gecil'] and soguk[k]<=0 and kalan>P['yak']: mod[k]=1; say[k]=0; bek[k]=rs.uniform(*P['bek'])
                else:
                    hed=P['ark'][k]; say[k]+=DT*(0 if nit[i] else 1)
                    if say[k]>bek[k]+P['fis']*k or kalan<P['yak']: mod[k]=0; soguk[k]=P['soguk']
                # geçilen Turbo görünmez olunca Fıstık önde kalır: önde hep biri olsun
                w=np.clip(vp+P['kp']*(hed-f),0.0 if f>.5 else .05,.62 if hed>f+.25 else .5)
            else: w=tb[i]*P['sonHiz'][k]*(1 if vp>.08 else 0.2)
            V[k]+=np.clip(w-V[k],-P['ivme']*DT,P['ivme']*DT); S[k]+=V[k]*DT; G[i,k]=S[k]-s[i]
    return G
def dene(P,yaz=False):
    A=[]
    for n,h in enumerate(H,1):
        for q in range(3): A.append((n,)+olc(duello(*h,random.Random(n*10+q),P),h[0]))
        if yaz: b=np.array([x[1:] for x in A if x[0]==n]); print(n,'gorunur %%%.0f  bos %.0f sn  gecis %.1f  birinci %d/3  son fark %s'%(b[:,0].mean(),b[:,1].mean(),b[:,2].mean(),(b[:,3]==1).sum(),np.round(b[:,4],2)))
    return np.mean([x[1:] for x in A],0),np.mean([x[4]==1 for x in A])
T0=dict(on=(.85,1.45),ark=(-.45,-.7),bek=(2.0,4.0),gecil=1.3,soguk=9.0,kp=.55,ivme=.30,son=4.0,yak=8.0,sonOn=(.35,.15),sonHiz=(.94,.90),fis=3.0)
for ad,d in [('taban',{}),('bekle 1.5-3',dict(bek=(1.5,3.0))),('soguk 13',dict(soguk=13.)),('fis 0',dict(fis=0.)),('gecil .95',dict(gecil=.95)),('gecil .95 soguk 6',dict(gecil=.95,soguk=6.)),('sonHiz .97',dict(sonHiz=(.97,.93))),('son 5',dict(son=5.,yak=9.)),('on .7/1.3 gecil 1.0',dict(on=(.7,1.3),gecil=1.0))]:
    P=dict(T0,**d); m,k=dene(P); print('%-22s gorunur %%%.0f  bos %.1f  gecis %.1f  birinci %%%.0f  sonfark %.2f'%(ad,m[0],m[1],m[2],k*100,m[4]))
P=dict(T0,gecil=1.0); m,k=dene(P,True)
