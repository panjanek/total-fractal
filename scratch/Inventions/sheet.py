import sys, glob, os
from PIL import Image, ImageDraw
D='D:/tmp/total-fractal-files/inventions/tests/'
out, cols, w = sys.argv[1], int(sys.argv[2]), int(sys.argv[3])
fs=[]
for a in sys.argv[4:]: fs+=sorted(glob.glob(D+a+'.png'))
h=w*9//16; r=(len(fs)+cols-1)//cols
s=Image.new('RGB',(cols*(w+4),r*(h+16)),(24,24,24)); d=ImageDraw.Draw(s)
for k,f in enumerate(fs):
    im=Image.open(f).convert('RGB'); im=im.resize((w,h),Image.LANCZOS); x,y=(k%cols)*(w+4),(k//cols)*(h+16)
    s.paste(im,(x,y+13)); d.text((x+2,y),os.path.basename(f)[:-4],fill='yellow')
s.save(out,quality=90); print(len(fs),s.size)
