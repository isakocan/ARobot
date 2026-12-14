"""Motorun sonucunu topluca cozulmus gercek yerlerle (altin.py) karsilastirir. Birim: 1920 genis ekranda piksel ve cm.
esya: yere birakilan bir nesne 5-60 sn sonra ekranda ne kadar kaymis. kule: gorunsun gorunmesin kulenin ekrandaki hatasi.
Kullanim: python altin_puan.py <altin.npz> <sonuc.npz> [...]"""
import sys, numpy as np
F=960/np.tan(np.radians(47.5)); HK=.1815
def yerel(p,q): d=q-p[...,:2]; c,s=np.cos(p[...,2]),np.sin(p[...,2]); return np.stack([d[...,0]*c-d[...,1]*s,d[...,0]*s+d[...,1]*c],-1)
def ekran(l,h=0.): return np.stack([l[...,0]/l[...,1]*F,(h-HK)/l[...,1]*F],-1)
def puan(G,s,ayrinti=False):
    sec=G['sec']; sec_=sec[sec<len(s['P'])]; g=G['poz'][:len(sec_)]; P,M=s['P'][sec_],s['M'][sec_]; e=np.c_[P[:,1],P[:,2],np.radians(P[:,3])]; t=P[:,0]; ok=P[:,4]>0
    ids=list(G['ids']); r={}
    E=[]
    for i,q in zip(ids,G['harita']):
        lg=yerel(g,q[:2]); lm=yerel(e,M[:,i][:,[0,2]]); k=ok&~np.isnan(lm[:,0])&(lg[:,1]>.5)&(abs(lg[:,0]/np.maximum(lg[:,1],.1))<1)&(lm[:,1]>.3)
        E.append(np.linalg.norm(ekran(lg[k])-ekran(lm[k]),axis=1)); dm=np.hypot(*(M[:,i][:,[0,2]]-q[:2]).T); yo=np.hypot(*np.diff(s['M'][:,i][:,[0,2]],axis=0).T); a=np.degrees((M[:,i,3]-0*q[2]))
        if ayrinti and k.any(): print(f'   ID{i} ilk {s["P"][np.argmax(~np.isnan(s["M"][:,i,0])),0]:6.1f} sn | yer hatasi ort {np.nanmean(dm)*100:5.1f} en cok {np.nanmax(dm)*100:5.1f} cm | toplam yol {np.nansum(yo)*100:6.1f} cm tek adim {np.nanmax(yo)*100:5.1f} | ekran {np.median(E[-1]):5.1f}/{np.percentile(E[-1],95):6.1f}px n{k.sum()}')
    E=np.concatenate(E); W=[]
    for a in range(0,len(sec_),2):
        if not ok[a]: continue
        for x,z in((0,.9),(.3,1.1),(-.4,1.4)):
            c,q=np.cos(g[a,2]),np.sin(g[a,2]); wg=g[a,:2]+[x*c+z*q,-x*q+z*c]; c,q=np.cos(e[a,2]),np.sin(e[a,2]); we=e[a,:2]+[x*c+z*q,-x*q+z*c]
            b=np.nonzero((t>t[a]+5)&(t<t[a]+60))[0]; lg=yerel(g[b],wg); k=(lg[:,1]>.5)&(lg[:,1]<2.6)&(abs(lg[:,0])<lg[:,1]); lm=yerel(e[b],we); k&=lm[:,1]>.3
            W.append(np.linalg.norm(ekran(lg[k])-ekran(lm[k]),axis=1))
    W=np.concatenate(W); return dict(kule=(np.median(E),np.percentile(E,95)),esya=(np.median(W),np.percentile(W,90),np.percentile(W,95)))
if __name__=='__main__':
    G=dict(np.load(sys.argv[1]))
    for f in sys.argv[2:]:
        print(f.split('/')[-1]); r=puan(G,dict(np.load(f)),True); print('  ',{k:tuple(np.round(v,1)) for k,v in r.items()})
