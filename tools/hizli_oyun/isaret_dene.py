"""Kayıtlı bir turun videosunu konum eklentisinden (araki_konum.dll) geçirir: işaretler okunuyor mu, okununca konumda kullanılıyor mu.
Kullanım: python isaret_dene.py <tur klasörü> [baş kare] [son kare] [--dll yol] [--kok -1] [--ayri]
Satır: saniye, okunan işaretler (basılı numara, uzaklık, kenar px), kullanılan sayı, bilinen işaret sayısı, işaretsiz geçen süre, en uzun körlükler.
"""
import sys, os, ctypes as C, argparse
KOK=os.path.abspath(os.path.join(os.path.dirname(__file__),'..','..')); sys.path.insert(0,os.path.join(KOK,'tools','konum_olcum'))
from oku import kareler
class Son(C.Structure): _fields_=[('x',C.c_float),('z',C.c_float),('yaw',C.c_float)]+[(k,C.c_int) for k in('inited','kapi','bilinen','toplam','gap','harita')]+[('min',C.c_float),('ms',C.c_float),('maske',C.c_int)]+[(k,C.c_float) for k in('guven','ey','ei')]+[('ek',C.c_int)]
F8=C.c_float*8
class Ham(C.Structure): _fields_=[('dx',C.c_float),('dz',C.c_float),('dyaw',C.c_float),('odo_n',C.c_int),('yay',C.c_float),('n',C.c_int),('id',C.c_int*8)]+[(k,F8) for k in('tx','ty','tz','aci','aci2','px','err')]+[('fx',C.c_float),('fz',C.c_float),('fyaw',C.c_float),('yon',C.c_float*96),('belirsiz',C.c_int*8),('droll',C.c_float),('dpitch',C.c_float)]
class Isr(C.Structure): _fields_=[('id',C.c_int),('x',C.c_float),('y',C.c_float),('z',C.c_float),('aci',C.c_float),('gozlem',C.c_int)]
def ac(dll=None):
    d=dll or os.path.join(KOK,'unity/Assets/Plugins/x86_64/araki_konum.dll'); os.add_dll_directory(os.path.join(KOK,'unity','Assets','Plugins','x86_64'))
    L=C.CDLL(os.path.abspath(d)); L.araki_adim.argtypes=[C.c_void_p,C.c_int,C.c_int,C.c_int,C.c_int,C.POINTER(Son)]; L.araki_ayar.argtypes=[C.c_int,C.c_double]; return L
def cal(kl,bas=0,son=None,dll=None,kok=-1,sessiz=False):
    L=ac(dll); L.araki_kok_iste(kok); L.araki_sifirla(); s=Son(); h=Ham(); m=(Isr*20)(); r=[]
    for i,(t,g) in enumerate(kareler(kl,False,bas,son)):
        if g is None: continue
        L.araki_adim(g.ctypes.data_as(C.c_void_p),1280,720,g.strides[0],0,C.byref(s)); L.araki_ham_oku(C.byref(h)); n=L.araki_harita_oku(m,20)
        r.append(dict(i=bas+i,t=t,gor=[(h.id[k],(h.tx[k]**2+h.tz[k]**2)**.5,h.px[k]) for k in range(h.n)],kul=s.bilinen,gap=s.gap,x=s.x,z=s.z,yaw=s.yaw,ini=s.inited,har=[(m[k].id,m[k].x,m[k].z) for k in range(n)],ms=s.ms))
    return r
def ozet(r,adim=30):
    for q in range(0,len(r),adim):
        p=r[q:q+adim]; say={}
        for f in p:
            for d,u,px in f['gor']: a=say.setdefault(d,[0,0,0]); a[0]+=1; a[1]+=u; a[2]+=px
        print('%6d %7.1f sn'%(p[0]['i'],p[0]['t']),' '.join('#%d:%d(%.1fm %.0fpx)'%(d,a[0],a[1]/a[0],a[2]/a[0]) for d,a in sorted(say.items())) or '-','| kullanilan %d/%d'%(sum(f['kul']>0 for f in p),len(p)),'bilinen',sorted({x[0] for x in p[-1]['har']}),'kor %.1f sn'%(p[-1]['gap']/15),'yer %.2f %.2f %.0f'%(p[-1]['x'],p[-1]['z'],p[-1]['yaw']))
    g=[f for f in r if f['ini']]; print('kare',len(r),'ilk kilit',g[0]['i'] if g else None,'| isaret okunan %.0f%%'%(100*sum(bool(f['gor']) for f in g)/max(1,len(g))),'konumda kullanilan %.0f%%'%(100*sum(f['kul']>0 for f in g)/max(1,len(g))),'en uzun kor %.1f sn'%(max((f['gap'] for f in g),default=0)/15),'okunup kullanilmayan %.0f%%'%(100*sum(bool(f['gor']) and not f['kul'] for f in g)/max(1,len(g))))
if __name__=='__main__':
    a=argparse.ArgumentParser(); a.add_argument('tur'); a.add_argument('bas',nargs='?',type=int,default=0); a.add_argument('son',nargs='?',type=int); a.add_argument('--dll'); a.add_argument('--kok',type=int,default=-1); a.add_argument('--adim',type=int,default=30); q=a.parse_args()
    ozet(cal(q.tur,q.bas,q.son,q.dll,q.kok),q.adim)
