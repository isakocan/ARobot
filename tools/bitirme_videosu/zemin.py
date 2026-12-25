"""Açık zemin haritasını kayıttan kurar (ara/zemin.npz), derin sahnesi ve poster bunu kullanır.  python tools/bitirme_videosu/zemin.py <ara>"""
import sys,time; import numpy as np
from derinlik import *
ara=sys.argv[1]; H=Harita(); L=[]; T=[]; t1=time.time()
for a in range(46,143,16):
    A=Arka(ara,a,a+16.1)
    for t in np.arange(a,min(a+16,143),.2):
        x,z,ry,b=A.goz(t); H.isle(A.cek(t,x,z,ry,0,95,w=512,h=288,net=0),x,z,ry); T.append(t); L.append(H.lo.copy())
np.savez_compressed(ara+'/zemin.npz',T=T,L=np.array(L,np.float16)); print(len(T),round(time.time()-t1,1),(H.lo<-.3).sum(),(H.lo>.5).sum())
