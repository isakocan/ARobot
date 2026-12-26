import cv2,sys,numpy as np; from PIL import Image,ImageDraw
S=sys.argv[1]; c=cv2.imread(S+'/gez/tam.jpg'); a=cv2.imread(S+'/gez/ar_b.png',-1); N=3600; a=cv2.resize(a,(N,N),interpolation=cv2.INTER_CUBIC)
y,x=np.mgrid[:N,:N]; m=np.clip(1385-np.hypot(x-N/2,y-N/2)+.5,0,1); q=np.maximum(m,a[...,3]/255.*(np.hypot(x-N/2,y-N/2)>1300)); k=m[...,None]; r=c*k+a[...,:3]*(1-k); cv2.imwrite(S+'/poster/gezegen.png',np.dstack([r,q*255]).clip(0,255).astype(np.uint8)[180:-180,180:-180])
for f in ('robot','isaret','odo','derin','oyun'):
    im=Image.open(S+f'/poster/a_{f}.jpg'); kay={'isaret':.5,'oyun':.6}.get(f,.5); w=900; x0=int((1200-w)*kay); im=im.crop((x0,0,x0+w,900)); l=Image.new('L',(3600,3600),0); ImageDraw.Draw(l).ellipse((8,8,3591,3591),fill=255); im.putalpha(l.resize((900,900),Image.LANCZOS)); im.save(S+f'/poster/m_{f}.png')
