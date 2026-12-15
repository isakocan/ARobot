"""Kulelerin ekranda kare kare titremesini olcer (1920 genis ekranda piksel, yavas kayma haric).
Kullanim: python titreme.py <ham.npz> <sonuc.npz>   (ham.py ve calistir.py ciktilari)
15 Ara sonucu: dururken rms ~1 px, harekette p95 2-3 px. Kameranin bir pikseli ekranda 4,4 px, ayarlarla daha asagi inmedi."""
import sys, numpy as np
F=960/np.tan(np.radians(47.5)); HK=.1815
def ortanca(e,k=9): return np.array([np.nanmedian(e[max(0,i-k//2):i+k//2+1],0) if not np.isnan(e[i,0]) else e[i] for i in range(len(e))])
def olc(ham,s):
    Y=ham['yon']; P,M=s['P'],s['M']; n=min(len(Y),len(P)); yaw=np.radians(P[:n,3]); D=P[:n,10]; out={'dururken':[],'hareket':[]}
    for i in range(8):
        c=Y[:n,i].mean(1); g=~np.isnan(c[:,0])&~np.isnan(M[:n,i,0])&(c[:,2]>.5*np.linalg.norm(c,axis=1))&(abs(c[:,0])<c[:,2])
        if g.sum()<40: continue
        dx,dz=M[:n,i,0]-P[:n,1],M[:n,i,2]-P[:n,2]; x=dx*np.cos(yaw)-dz*np.sin(yaw); z=dx*np.sin(yaw)+dz*np.cos(yaw)
        e=np.stack([x/z*F-c[:,0]/c[:,2]*F,(M[:n,i,1]-HK)/z*F-c[:,1]/c[:,2]*F],-1); e[~g|(z<.35)]=np.nan; t=e-ortanca(e)
        for ad,k in(('dururken',D==1),('hareket',D==0)): out[ad].append(t[k&~np.isnan(t[:,0])])
    for ad,v in out.items():
        v=np.concatenate(v); print(f"{ad}: {len(v)} olcum, yatay rms {np.sqrt((np.clip(v[:,0],-40,40)**2).mean()):.2f} p95 {np.percentile(abs(v[:,0]),95):.2f}, dikey rms {np.sqrt((np.clip(v[:,1],-40,40)**2).mean()):.2f} p95 {np.percentile(abs(v[:,1]),95):.2f} px")
if __name__=='__main__': olc(dict(np.load(sys.argv[1])),dict(np.load(sys.argv[2])))
