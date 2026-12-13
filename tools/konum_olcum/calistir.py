"""araki_konum.dll'i kaydin ustunde kare kare calistirir. Kullanim: python calistir.py <dll_klasoru> <kayit> <cikti.npz>"""
import sys, os, csv, ctypes as C, numpy as np, cv2, collections
from concurrent.futures import ThreadPoolExecutor
class Poz(C.Structure):
    _fields_=[(n,C.c_float) for n in('x','z','yaw')]+[(n,C.c_int) for n in('inited','kapi','gb','gt','gap','hs')]+[('min_d',C.c_float),('ms',C.c_float),('maske',C.c_int),('guven',C.c_float),('ey',C.c_float),('ei',C.c_float),('ek',C.c_int)]
class Isaret(C.Structure): _fields_=[('id',C.c_int)]+[(n,C.c_float) for n in('x','y','z','aci')]+[('gozlem',C.c_int)]
class Ham(C.Structure):
    _fields_=[('dx',C.c_float),('dz',C.c_float),('dyaw',C.c_float),('odo_n',C.c_int),('odo_yay',C.c_float),('n',C.c_int),('id',C.c_int*8),('tx',C.c_float*8),('ty',C.c_float*8),('tz',C.c_float*8),('aci',C.c_float*8),('aci2',C.c_float*8),('px',C.c_float*8),('err',C.c_float*8),('fx',C.c_float),('fz',C.c_float),('fyaw',C.c_float),('yon',C.c_float*96),('belirsiz',C.c_int*8)]
def kareler(kl):
    s=list(csv.DictReader(open(os.path.join(kl,'kareler.csv'))))
    f=open(os.path.join(kl,'kareler.mjpg'),'rb')
    def oku(b): return cv2.imdecode(np.frombuffer(b,np.uint8),0)
    with ThreadPoolExecutor(8) as ex:
        q=collections.deque()
        for a in s:
            f.seek(int(a['ofset'])); q.append((float(a['t_ms'])/1000,ex.submit(oku,f.read(int(a['bayt'])))))
            if len(q)>32: t,g=q.popleft(); yield t,g.result()
        while q: t,g=q.popleft(); yield t,g.result()
def motor(kl):
    s=list(csv.DictReader(open(os.path.join(kl,'durum.csv')))); return np.array([float(a['t_ms'])/1000 for a in s]),np.array([abs(int(a['sol']))+abs(int(a['sag'])) for a in s])
if __name__=='__main__':
    dll,kl,cik=sys.argv[1:4]; os.add_dll_directory(os.path.abspath(dll))
    L=C.CDLL(os.path.join(os.path.abspath(dll),'araki_konum.dll')); L.araki_sifirla(); mt,mv=motor(kl)
    ham=hasattr(L,'araki_ham_oku'); P=[];M=[];H=[];HB=[]
    son=np.zeros((720,1280),np.uint8); bozuk=0
    for t,g in kareler(kl):
        if g is None or g.shape!=(720,1280): g=son; bozuk+=1   # bozuk kare: oncekini tekrar ver
        son=g
        j=np.searchsorted(mt,t)-1; d=int(j<0 or mv[j]==0)
        p=Poz(); g=np.ascontiguousarray(g); L.araki_adim(g.ctypes.data_as(C.c_void_p),1280,720,1280,d,C.byref(p))
        P.append([t,p.x,p.z,p.yaw,p.inited,p.gb,p.gt,p.gap,p.ms,p.guven,d])
        a=(Isaret*8)(); n=L.araki_harita_oku(a,8); m=np.full((8,5),np.nan)
        for k in a[:n]: m[k.id]=k.x,k.y,k.z,k.aci,k.gozlem
        M.append(m)
        if ham:
            h=Ham(); L.araki_ham_oku(C.byref(h)); r=np.full((9,8),np.nan); r[0,:7]=h.dx,h.dz,h.dyaw,h.odo_n,h.fx,h.fz,h.fyaw
            for k in range(h.n): r[1+h.id[k]]=h.tx[k],h.ty[k],h.tz[k],h.aci[k],h.aci2[k],h.px[k],h.err[k],h.odo_yay
            H.append(r); HB.append(bytes(h))
    np.savez_compressed(cik,P=np.array(P),M=np.array(M),H=np.array(H),HB=np.frombuffer(b''.join(HB),np.uint8).reshape(len(P),-1) if HB else np.zeros(0))
    P=np.array(P); print('kare',len(P),'bozuk',bozuk,'ms ort',P[:,8].mean().round(1),'p95',np.percentile(P[:,8],95).round(1))
