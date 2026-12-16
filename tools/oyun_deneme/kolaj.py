import sys
from PIL import Image, ImageDraw
d,out,en,sut=sys.argv[1],sys.argv[2],int(sys.argv[3]),int(sys.argv[4]); ads=sys.argv[5:]
im=[Image.open(f'{d}/{a}.png').convert('RGB') for a in ads]; h=im[0].height*en//im[0].width
o=Image.new('RGB',(en*sut,h*((len(im)+sut-1)//sut)))
for i,(a,m) in enumerate(zip(ads,im)):
    m=m.resize((en,h),Image.LANCZOS); ImageDraw.Draw(m).text((en//2-40,h-14),a,fill=(255,255,0)); o.paste(m,(i%sut*en,i//sut*h))
o.save(out)
