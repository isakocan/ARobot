"""Onbellekteki odometri + tespitle yalniz suzgeci calistirir (saniyeler surer). Ayar taramasi icin.
tekrar(L, npz, {ayar_no: deger}) -> calistir.py ciktisiyla ayni bicim"""
import os, sys, ctypes as C, numpy as np
from calistir import Poz, Isaret, Ham
def yukle(dll): os.add_dll_directory(os.path.abspath(dll)); L=C.CDLL(os.path.join(os.path.abspath(dll),'araki_konum.dll')); L.araki_ayar.argtypes=[C.c_int,C.c_double]; return L
def tekrar(L,s,ayar={},bas=0,son=None):
    for k,v in ayar.items(): L.araki_ayar(k,v)
    L.araki_sifirla(); P=[];M=[];H=[]; HB,E=s['HB'],s['P']; p=Poz(); a=(Isaret*8)(); h2=Ham()
    for f in range(bas,son or len(HB)):
        h=Ham.from_buffer_copy(HB[f].tobytes()); L.araki_tekrar(C.byref(h),int(E[f,10]),C.byref(p)); L.araki_ham_oku(C.byref(h2))
        P.append([E[f,0],p.x,p.z,p.yaw,p.inited,p.gb,p.gt,p.gap,0,p.guven,E[f,10]]); n=L.araki_harita_oku(a,8); m=np.full((8,5),np.nan)
        for k in a[:n]: m[k.id]=k.x,k.y,k.z,k.aci,k.gozlem
        M.append(m); H.append([h2.fx,h2.fz,h2.fyaw])
    return dict(P=np.array(P),M=np.array(M),F=np.array(H))
