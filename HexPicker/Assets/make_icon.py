# Regenerates app.ico: python3 make_icon.py conic  (writes app_conic.ico + a preview sheet; rename to app.ico)
from PIL import Image, ImageDraw, ImageFilter
import math, sys
cols=[(255,59,48),(255,149,0),(255,204,0),(52,199,89),(0,122,255),(175,82,222)]
def lerp(a,b,t): return tuple(int(a[i]+(b[i]-a[i])*t) for i in range(3))
def grad(S, mode):
    g=Image.new("RGB",(S,S)); px=g.load(); c=S/2
    for y in range(S):
        for x in range(S):
            if mode=="conic":
                a=(math.degrees(math.atan2(y-c,x-c))+90)%360/360
            else:  # diagonal: top-left -> bottom-right
                a=min(0.999,max(0,(x+y)/(2*S)))
            f=a*6; i=int(f)%6; t=f-int(f)
            # hard-ish segments for conic, smooth for linear
            px[x,y]=cols[i] if mode=="conic" else lerp(cols[min(i,5)],cols[min(i+1,5)],t)
    return g
def hash_mask(S, thick=0.165, slant=0.10, outline=0.0):
    m=Image.new("L",(S,S),0); d=ImageDraw.Draw(m)
    t=S*thick; lo,hi=S*0.06,S*0.94
    # two vertical (slanted) bars
    for cx in (S*0.355, S*0.685):
        sx=S*slant
        d.polygon([(cx-t/2+sx,lo),(cx+t/2+sx,lo),(cx+t/2-sx,hi),(cx-t/2-sx,hi)],fill=255)
    # two horizontal bars
    for cy in (S*0.325, S*0.675):
        d.rectangle([S*0.08,cy-t/2,S*0.92,cy+t/2],fill=255)
    return m
def make(n, mode, outline=True):
    S=512
    m=hash_mask(S)
    img=Image.new("RGBA",(S,S),(0,0,0,0))
    if outline:
        ow=max(2,int(S*0.035*(32/max(n,32))**0.5*1.2))
        o=m.filter(ImageFilter.MaxFilter(ow*2+1))
        img.paste((30,30,30,255),(0,0),o)
    img.paste(grad(S,mode),(0,0),m)
    return img.resize((n,n),Image.LANCZOS)
mode=sys.argv[1]
sizes=(16,20,24,32,40,48,64,128,256)
imgs=[make(s,mode) for s in sizes]
# preview sheet on light and dark bg
W=sum(sizes)+10*len(sizes)+10
sheet=Image.new("RGB",(W,2*270),(240,240,240)); ImageDraw.Draw(sheet).rectangle([0,270,W,540],fill=(32,32,32))
x=10
for im in imgs:
    for yoff in (0,270): sheet.paste(im,(x,yoff+10),im)
    x+=im.width+10
sheet.save(f"preview_{mode}.png")
imgs[-1].save(f"app_{mode}.ico", sizes=[(i.width,i.height) for i in imgs], append_images=imgs[:-1])
