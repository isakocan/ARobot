"""Kuleler isaretin ustunde ne kadar sabit duruyor: ekrandaki kayma ve kareden kareye titreme (1920 genis ekranda piksel).
Kullanim: python puan.py <ham.npz> <sonuc.npz> [...]"""
import sys, numpy as np
PXD=960/np.tan(np.radians(47.5))*np.pi/180
def seri(ham,s):
    Y=ham['yon'].mean(2); Y/=np.linalg.norm(Y,axis=-1,keepdims=True); P,M=s['P'],s['M']; o=min(len(Y),len(P)); out={}
    for i in range(8):
        g=np.degrees(np.arctan2(Y[:o,i,0],Y[:o,i,2])); dx=M[:o,i,0]-P[:o,1]; dz=M[:o,i,2]-P[:o,2]
        b=np.degrees(np.arctan2(dx,dz))-P[:o,3]; e=(b-g+180)%360-180; e[P[:o,4]==0]=np.nan
        out[i]=(e,np.hypot(dx,dz),g)
    return out
if __name__=='__main__':
    ham=np.load(sys.argv[1])
    for f in sys.argv[2:]:
        s=np.load(f); r=seri(ham,s); P=s['P']; d=P[:,10]>0; print('==',f)
        E=[];J=[];JD=[];JH=[]
        for i,(e,u,g) in r.items():
            on=np.abs(g)<50; k=~np.isnan(e)
            if k.sum()<10: continue
            j=np.diff(e); kj=~np.isnan(j); dd=d[1:]&d[:-1]
            print(f' ID{i}: n={k.sum():4d} kayma ort {np.nanmedian(np.abs(e))*PXD:5.1f}px p95 {np.nanpercentile(np.abs(e),95)*PXD:6.1f}px | titreme RMS {np.sqrt(np.nanmean(j**2))*PXD:5.2f}px duran {np.sqrt(np.nanmean(j[dd]**2))*PXD:5.2f} giden {np.sqrt(np.nanmean(j[~dd]**2))*PXD:5.2f} p95 {np.nanpercentile(np.abs(j),95)*PXD:5.1f}')
            E.append(np.abs(e[k]));J.append(j[kj]);JD.append(j[kj&dd]);JH.append(j[kj&~dd])
        E,J,JD,JH=map(np.concatenate,(E,J,JD,JH)); q=lambda a:np.sqrt((a**2).mean())*PXD
        print(f' TOPLAM kayma ort {np.median(E)*PXD:.1f}px p95 {np.percentile(E,95)*PXD:.1f}px | titreme duran {q(JD):.2f} giden {q(JH):.2f} giden p95 {np.percentile(np.abs(JH),95)*PXD:.1f}px')
        M=s['M']; dm=np.hypot(np.diff(M[:,:,0],axis=0),np.diff(M[:,:,2],axis=0)); print(' kule haritada toplam yol (cm):',np.round(np.nansum(dm,0)*100,1),' tek karede en buyuk:',np.round(np.nanmax(np.nan_to_num(dm),0)*100,1))
