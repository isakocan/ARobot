import sys,cv2,numpy as np
S,ar,cik,N=sys.argv[1],sys.argv[2],sys.argv[3],int(sys.argv[4]); al_=lambda a,n:cv2.resize(a,(n,n),interpolation=cv2.INTER_AREA if n<a.shape[0] else cv2.INTER_CUBIC)
d=al_(cv2.imread(S+'/gez/dis.png'),N)/255.; d=d**.86*np.array([1.,.985,1.02]); o=np.clip(d*1.04,0,1)*255; n=int(round(N*1.45/1.72)); b=(N-n)//2
ic=al_(cv2.imread(S+'/gez/oda3.png'),n).astype(float); y,x=np.mgrid[:n,:n]; k=np.clip(np.minimum(np.minimum(x,n-1-x),np.minimum(y,n-1-y))/(n*.03),0,1)[...,None]; o[b:b+n,b:b+n]=o[b:b+n,b:b+n]*(1-k)+ic*k
rb=np.zeros((N,N,4)); rb[b:b+n,b:b+n]=al_(cv2.imread(S+'/gez/robot.png',-1),n); ra=rb[...,3:]/255; go=cv2.GaussianBlur(np.roll(ra[...,0],(int(N*.010),int(N*.007)),(0,1)),(0,0),N*.008)[...,None]; o=o*(1-.45*go); o=o*(1-ra)+rb[...,:3]*ra
a=al_(cv2.imread(ar,-1),N).astype(float); q=a[...,3:]/255; v=o*(1-q)+a[...,:3]*q; cv2.imwrite(cik,np.clip(v,0,255).astype(np.uint8),[1,95])
