"""Kaydin tamamindan isaretlerin gercek yerini topluca cozer (kare pozlari + isaretler + istenirse mercek), motoru olcmek icin.
Kullanim: python altin.py <ham.npz> <motor.npz> <cikti.npz> [mercek]"""
import sys, numpy as np
from scipy.optimize import least_squares
from scipy.sparse import lil_matrix
from ham import piksel, don, L1, L2
KO=np.array([[-.5,.5],[.5,.5],[.5,-.5],[-.5,-.5]])*.18; HK=.1815
M0=np.array([*L1,*L2,.949,-.578,.639,2.12,-.36,0.])   # iki mercek (merkez, olcek, egrilik), aralarindaki donus, egim yan/ileri, yukseklik payi(mm)
def projekte(d,m):
    "robot ekseni yonu -> piksel, mercek parametreleriyle"
    E=don(0,0,m[11])@don(-m[12],0,0); L2D=don(*m[8:11]); d=d/np.linalg.norm(d,axis=-1,keepdims=True)@E.T
    c=np.stack([-d[...,1],d[...,0],d[...,2]],-1); on=c[...,2]>=0
    k=np.where(on[...,None],c,np.stack([-c[...,0],c[...,1],-c[...,2]],-1)@L2D.T)
    L=np.where(on[...,None],m[:4],m[4:8]); th=np.arccos(np.clip(k[...,2],-1,1)); n=np.maximum(np.hypot(k[...,0],k[...,1]),1e-12)
    r=th*(1+L[...,3]*(th*th-1))*L[...,2]
    return np.stack([L[...,0]+k[...,0]/n*r,L[...,1]-k[...,1]/n*r],-1)
def koseler(p,q,m):
    "p: (N,3) poz, q: (N,4) isaret x z aci y -> (N,4,3) robot ekseninde kose"
    sx,sz=-np.cos(q[:,2]),np.sin(q[:,2]); wx=q[:,0,None]+KO[:,0]*sx[:,None]-p[:,0,None]; wz=q[:,1,None]+KO[:,0]*sz[:,None]-p[:,1,None]
    wy=q[:,3,None]+KO[:,1]-HK-m[13]*1e-3; c,s=np.cos(p[:,2,None]),np.sin(p[:,2,None])
    return np.stack([wx*c-wz*s,np.broadcast_to(wy,wx.shape),wx*s+wz*c],-1)
def coz(ham,mot,mercek=False,adim=.06,bas_h=None,m0=None,yaz=print,os_=None):
    Y,P,M,H=ham['yon'],mot['P'],mot['M'],mot['H']; n=min(len(Y),len(P)); gor=~np.isnan(Y[:n,:,0,0]); dy=np.abs(H[:n,0,2])
    # anahtar kareler: isaret gorunen, hizli donmeyen; hareket ettikce ya da 2 sn'de bir
    sec=[];son=None; yol=np.cumsum(np.hypot(np.nan_to_num(H[:n,0,0]),np.nan_to_num(H[:n,0,1])))+np.radians(np.cumsum(dy))*.35
    for i in range(n):
        if not gor[i].any() or dy[i]>1.5 or P[i,4]==0: continue
        if son is None or yol[i]-yol[son]>adim or i-son>45: sec.append(i); son=i
    sec=np.array(sec); K=len(sec); ids=[i for i in range(8) if gor[sec,i].sum()>8]
    h0={i:bas_h[i] for i in ids} if bas_h is not None else {i:np.r_[np.nanmedian(M[:,i,0]),np.nanmedian(M[:,i,2]),np.nanmedian(M[:,i,3]),np.nanmedian(M[:,i,1])] for i in ids}
    fi,ii=np.nonzero(gor[sec][:,ids]); px=np.stack(piksel(Y[sec][:,ids][fi,ii]),-1)         # ham.py merceginden geriye: gercek piksel
    m0=M0 if m0 is None else m0; nm=len(m0); nh=len(ids)*4
    sab=[]   # kapi x,z,aci sabit
    x0=np.r_[P[sec][:,1],P[sec][:,2],np.radians(P[sec][:,3]),np.concatenate([h0[i] for i in ids]),m0]
    os=np.array([2,2,20,.1,2,2,20,.1,1,1,1,.5,.5,5.]) if os_ is None else os_   # on bilgi genislikleri
    # kareler arasi odometri (uzun degilse)
    F=np.cumsum(np.nan_to_num(H[:n,0,2])); 
    # Ardisik anahtar kareler arasi odometri (robot eksenli bilesik adim)
    O=np.zeros((K-1,3)); OS=np.zeros((K-1,3))
    for k in range(K-1):
        px_=pz_=ya=dl=da=0.
        for j in range(sec[k]+1,sec[k+1]+1):
            dx,dz,dw=np.nan_to_num(H[j,0,:3]); dx*=1.06; dz*=1.06; w=np.radians(dw); a_=ya+w/2; c,s_=np.cos(a_),np.sin(a_); px_+=dx*c+dz*s_; pz_+=-dx*s_+dz*c; ya+=w; dl+=np.hypot(dx,dz); da+=abs(dw)
        O[k]=px_,pz_,ya; n_=sec[k+1]-sec[k]; OS[k]=(.01+.1*dl+.002*n_**.5,)*2+(np.radians(.3+.05*da+.03*n_**.5),)
    no=3*(K-1); ng=len(fi)*8; sar=lambda a:(a+np.pi)%(2*np.pi)-np.pi
    def art(x):
        p=np.stack([x[:K],x[K:2*K],x[2*K:3*K]],-1); q=x[3*K:3*K+nh].reshape(-1,4).copy(); m=x[3*K+nh:]
        if 0 in ids: q[ids.index(0),:3]=0
        e=(projekte(koseler(p[fi],q[ii],m),m)-px)/.5
        d=p[1:]-p[:-1]; c,s_=np.cos(p[:-1,2]),np.sin(p[:-1,2]); o=np.stack([d[:,0]*c-d[:,1]*s_,d[:,0]*s_+d[:,1]*c,d[:,2]],-1)-O; o[:,2]=sar(o[:,2])
        return np.r_[e.ravel(),(o/OS).ravel(),(m-m0)/(os if mercek else 1e-5)]
    # Seyrek turev: ayni anda oynatilabilen degiskenler birlikte (poz: cift/tek kare, isaretler ve mercek tek tek)
    from scipy.sparse import coo_matrix
    R_=ng+no+nm; N=len(x0)
    def turev(x,r0):
        I=[];J_=[];V=[]
        for e_ in range(3):
            for t in (0,1):
                h=1e-5; y=x.copy(); ks=np.arange(t,K,2); y[e_*K+ks]+=h; g=(art(y)-r0)/h
                z=np.nonzero(fi%2==t)[0]; rr=(z[:,None]*8+np.arange(8)).ravel(); I.append(rr); J_.append(np.repeat(e_*K+fi[z],8)); V.append(g[rr])
                for k2 in (0,1):          # odometri: k-1 ve k arasi satirlar
                    s2=ks-k2; ok=(s2>=0)&(s2<K-1); rr=(ng+s2[ok][:,None]*3+np.arange(3)).ravel(); I.append(rr); J_.append(np.repeat(e_*K+ks[ok],3)); V.append(g[rr])
        for j in range(3*K,N):
            h=1e-5; y=x.copy(); y[j]+=h; g=(art(y)-r0)/h; nz=np.nonzero(g)[0]; I.append(nz); J_.append(np.full(len(nz),j)); V.append(g[nz])
        return coo_matrix((np.concatenate(V),(np.concatenate(I),np.concatenate(J_))),shape=(R_,N)).tocsr()
    def maliyet(r):
        g=(r[:ng].reshape(-1,8)**2).sum(1)/8; c2=9.; return (8*c2*np.log1p(g/c2)).sum()+ (9*np.log1p((r[ng:ng+no].reshape(-1,3)**2).sum(1)/9)).sum()+(r[ng+no:]**2).sum(), np.r_[np.repeat(1/(1+g/c2),8),np.repeat(1/(1+(r[ng:ng+no].reshape(-1,3)**2).sum(1)/9),3),np.ones(nm)]
    x=x0.copy(); lam=1e-3; r0=art(x); c0,w=maliyet(r0)
    for it in range(60):
        J=turev(x,r0); W=J.multiply(w[:,None]).tocsr(); A=(J.T@W).toarray(); g=W.T@r0; A[np.diag_indices(N)]+=1e-9
        for _ in range(8):
            B=A.copy(); B[np.diag_indices(N)]*=1+lam; d=-np.linalg.solve(B,g); r1=art(x+d); c1,w1=maliyet(r1)
            if c1<c0: break
            lam*=5
        else: break
        x=x+d; bit=(c0-c1)<1e-5*c0; r0,c0,w=r1,c1,w1; lam=max(lam/8,1e-9)
        if bit: break
    e=r0[:ng].reshape(-1,4,2)*.5; q=x[3*K:3*K+nh].reshape(-1,4)
    if 0 in ids: q[ids.index(0),:3]=0
    yaz(f'anahtar kare {K} gozlem {len(fi)} | artik medyan {np.median(np.linalg.norm(e,axis=-1)):.2f}px p95 {np.percentile(np.linalg.norm(e,axis=-1),95):.2f}px')
    return dict(sec=sec,ids=np.array(ids),harita=q,poz=x[:3*K].reshape(3,K).T,mercek=x[3*K+nh:],e=e,px=px,fi=fi,ii=ii)
if __name__=='__main__':
    r=coz(np.load(sys.argv[1]),np.load(sys.argv[2]),len(sys.argv)>4); np.savez_compressed(sys.argv[3],**r); np.set_printoptions(precision=4,suppress=True)
    for i,q in zip(r['ids'],r['harita']): print('ID',i,'x %.3f z %.3f aci %.1f y %.3f'%(q[0],q[1],np.degrees(q[2]),q[3]),'| artik px medyan %.2f'%np.median(np.linalg.norm(r['e'][r['ii']==list(r['ids']).index(i)],axis=-1)))
    print('mercek',r['mercek'])
