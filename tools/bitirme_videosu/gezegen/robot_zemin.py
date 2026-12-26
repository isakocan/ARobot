import sys,cv2,numpy as np
S=sys.argv[1]; o=cv2.imread(S+'/gez/oda.png'); N=2400; k=cv2.resize(o,(1200,1200),interpolation=cv2.INTER_AREA)
P=np.array([(458,420),(520,412),(600,410),(700,433),(818,482),(818,606),(785,610),(775,745),(750,836),(655,858),(600,862),(480,850),(448,838),(408,740),(385,640),(420,634),(424,545),(434,450)],np.int32)
gv=np.zeros((1200,1200),np.uint8); cv2.fillPoly(gv,[P],255); kb=np.zeros_like(gv); r=k[430:620,360:500].astype(int); kb[430:620,360:500]=((r.sum(2)<190)|((r[...,2]>r[...,1]+45)))*255
an=np.zeros_like(gv); cv2.line(an,(738,828),(850,1150),255,30); cv2.line(an,(470,850),(252,996),255,30); rob=cv2.max(cv2.max(gv,kb),an)
sil=cv2.dilate(rob,np.ones((19,19),np.uint8)); yy,xx=np.mgrid[:1200,:1200]; q=np.hypot(xx-600,yy-600); disk=q<392
# disk içi: tonu çevreden yumuşak doldur, üstüne gerçek zeminin dokusunu koy
kuc=cv2.resize(k,(150,150),interpolation=cv2.INTER_AREA).astype(np.float64); m=cv2.resize(sil,(150,150))>8; dk=cv2.resize(disk.astype(np.uint8),(150,150))>0; ic=m&dk; y=kuc.copy(); y[ic]=kuc[dk&~m].mean(0)
for _ in range(6000):
    b=(np.roll(y,1,0)+np.roll(y,-1,0)+np.roll(y,1,1)+np.roll(y,-1,1))/4; y[ic]=b[ic]
ton=cv2.resize(y,(N,N),interpolation=cv2.INTER_CUBIC); O=o.astype(np.float64)
pa=O[470:800,900:1500]; hp=(pa-cv2.GaussianBlur(pa,(0,0),45)); hp=hp.mean(2); hp=np.block([[hp,hp[:,::-1]],[hp[::-1],hp[::-1,::-1]]]); hp=np.tile(hp,(5,3))[:N,:N]*.45
dol=ton+hp[...,None]; M=cv2.resize(sil,(N,N)); M=cv2.GaussianBlur(M,(0,0),7)[...,None]/255.
yy,xx=np.mgrid[:N,:N]; dD=np.clip((784-np.hypot(xx-1200,yy-1200))/8+.5,0,1)[...,None]
dis=cv2.resize(cv2.inpaint(k,cv2.dilate(an,np.ones((13,13),np.uint8)),9,cv2.INPAINT_TELEA),(N,N),interpolation=cv2.INTER_CUBIC)
g=O*(1-M)+(dol*dD+dis*(1-dD))*M
# duvar ve zemini biraz aydınlat, gri yeşil tonu al
g=np.clip(g,0,255)/255; g=g**.86*np.array([1.,.985,1.02]); g=np.clip(g*1.04,0,1)*255
cv2.imwrite(S+'/gez/oda3.png',g.astype(np.uint8))
# robot: aynı kareden kesilip küçültülür, karanlığı açılır
R=cv2.resize(rob,(N,N),interpolation=cv2.INTER_CUBIC); R=cv2.erode(R,np.ones((5,5),np.uint8)); R=cv2.GaussianBlur(R,(0,0),2.2); f=O/255; f=np.clip(f**.62*.95,0,1); kr=float(sys.argv[2]); T=np.array([[kr,0,1200-1200*kr],[0,kr,1200-1200*kr-10]]); w=lambda a:cv2.warpAffine(a,T,(N,N),flags=cv2.INTER_AREA)
cv2.imwrite(S+'/gez/robot.png',np.dstack([w(f)*255,w(R)]).astype(np.uint8))
