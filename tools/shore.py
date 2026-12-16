"""Rebuild the embedded shoreline illustration with Pillow and NumPy."""
from pathlib import Path
import math as m
import random
import sys
import numpy as np
from PIL import Image, ImageDraw, ImageFilter

sea = '--sea' in sys.argv
random.seed(9481)
rng = np.random.default_rng(441)
U, R, choice = random.uniform, random.randint, random.choice
S = 3
W,H = 1920,540
size = (W*S,H*S)
art = Image.new("RGBA",size)
def layer():
    global canvas, pen
    canvas=Image.new("RGBA", size)
    pen=ImageDraw.Draw(canvas)
def merge(blur=0):
    art.alpha_composite(canvas.filter(ImageFilter.GaussianBlur(blur*S)) if blur else canvas)
def pts(points):
    return [(round(x*S),round((y-540)*S)) for x,y in points]
def rgb(c, factor=1, offset=0):
    return tuple(max(0,min(255,round(a*factor+offset))) for a in c[:3])
def poly(c,*p):
    pen.polygon(pts(p),c)
def line(c,w,*p):
    pen.line(pts(p),c,max(1,round(w*S)),joint='curve')
def oval(c,x,y,a,b):
    pen.ellipse(pts([(x-a,y-b),(x+a,y+b)]),c)
def bez(a,b,c,n=18):
    return [tuple((1-t)**2*i+2*t*(1-t)*j+t*t*k for i,j,k in zip(a,b,c)) for t in (v/n for v in range(n+1))]
def grain(w,h,scale):
    data=rng.normal(0,1,(max(2,h//scale),max(2,w//scale))).astype('f')
    return np.asarray(Image.fromarray(data).resize((w,h),Image.Resampling.BICUBIC))
def coast(x):
    return np.interp(x,[0,130,272,385,510,670,800,910,1040,1170,1330,1550,1690,1920],
                      [857,915,928,982,1007,1038,1054,1037,986,950,976,957,914,839])+8*np.sin(x*.032)+4*np.cos(x*.083)
# Underwater shingle, tide stain and warm, drier patches on the bank.
x=np.arange(W)
y=np.arange(540,1080)[:,None]
edge=coast(x)+grain(W,12,4)[0]*2
d=y-edge
mottle=sum(grain(W,H,f)*g for f,g in [(94,13),(23,9),(8,7),(2,6),(1,7)])
dry=np.clip((d-9+mottle*.44)/49,0,1)
wet=np.clip((d+9)/12,0,1)
sand=(np.array([39,90,90])+(np.array([42,5,-7])*wet[:,:,None])
      +dry[:,:,None]*[71,43,26]+mottle[:,:,None])
alpha=255*np.clip((d+74+mottle*.18)/80,0,1)**1.65
alpha[d>=0]=255
base=np.dstack((sand,alpha)).clip(0,255).astype('uint8')
art=Image.fromarray(base).resize(size,Image.Resampling.BICUBIC)
stones=[(118,123,115),(79,93,96),(136,126,103),(103,92,76),(141,143,130),(88,89,86),(161,148,124)]
layer()
for i in range(3350):
    x=U(-10,1930)
    h=U(-65,213)
    y=coast(x)+h
    if y>1087:continue
    a=U(.4,5.7)*(.68 if h<40 else 1.12)
    c=rgb(choice(stones),U(.6,1.27))
    opacity=255 if h>=0 else int(144*(1+h/74))
    oval((20,25,28,opacity//2),x+1,y+1,a*1.3,a*.55)
    oval((*c,opacity),x,y,a,a*U(.28,.68))
    line((*rgb(c,1.35,9),opacity),.65,(x-a*.66,y-a*.32),(x+a*.14,y-a*.38))
merge()
def rock(x,y,w,h,color):
    # Draw lit, broken planes along an irregular domed cross section.
    underwater=y<coast(x)-7
    if underwater:
        oval((25,55,68,113),x,y+3,w*1.16,h*.61)
        line((207,229,208,139),1,(x-w*1.2,y+3),(x+w*1.28,y+3))
    else:
        oval((23,30,30,170),x+w*.21,y+h*.04,w*1.18,h*.33)
    top=U(-.48,.14)
    contour=[(-1,-.14),(-.83,-U(.49,.8)),(top,-1),(U(.35,.69),-U(.76,.99)),(.92,-.44),(1,-.1),(.65,.12),(-.39,.17),(-.91,.08)]
    def pt(a,b):return x+a*w,y+b*h
    v=[pt(*p) for p in contour]
    l,r,b=pt(-.64,-.42),pt(U(.17,.52),-.59),pt(.49,-.23)
    poly(rgb(color,.57),*v)
    for fac,points in [(1.36,[v[0],v[1],v[2],l]),(1.22,[l,v[2],v[3],r]),(1.06,[v[0],l,r,b,v[7]]),(.84,[b,v[7],v[6]]),(.72,[r,v[3],v[4],b])]:
        poly(rgb(color,fac),*points)
    line(rgb(color,1.56,9),max(.6,w*.022),v[1],v[2],v[3])
    for i in range(int(w*.67)):
        a,b=U(-.72,.66),U(-.72,-.03)
        line(rgb(color,U(.6,1.46)),U(.45,1.3),pt(a,b),pt(a+U(.02,.12),b-U(.01,.04)))
    if underwater:line((176,212,202,165),1.45,pt(-.89,.09),pt(-.36,.15),pt(.6,.13))
layer()
rocks=[]
for i in range(370):
    x=U(-40,1960)
    y=coast(x)+U(-29,168)
    w=U(4,25)*(1.4 if x<380 else .52 if x>1390 else .71)
    if y<1100: rocks.append((x,y,w,w*U(.38,.99)))
rocks.extend([(45,867,84,57),(143,888,52,27),(315,965,94,56),(408,984,38,19),(520,987,29,13),
              (394,1060,78,38),(1008,1022,64,37),(1176,966,44,22),(1313,969,29,14),(1692,929,32,15),(1822,871,55,26),(1765,1057,23,11)])
for x,y,w,h in sorted(rocks,key=lambda q:q[1]):
    rock(x,y,w,h*(.64+.33*np.clip((y-coast(x))/110,0,1)),rgb(choice(stones),U(.69,1.05)))
merge()
# Blades curve outwards and taper to a hairline. Seed heads sit above the leaves.
def tuft(x,y,h,count,heads=False):
    for _ in range(count):
        a=x+U(-.19,.19)*h
        z=y+U(-.04,.04)*h
        lean=U(-.76,.83)
        height=h*U(.43,1.16)*(1-.46*abs(lean))
        bend=lean*height
        width=U(.024,.052)*height
        root=(a,z)
        tip=(a+bend,z-height)
        spine=bez(root,(a+bend*.31,z-height*(.79+abs(lean)*.36)),tip,10)
        c=rgb(choice([(92,121,55),(64,104,67),(92,123,72),(145,146,69),(53,88,53),(158,145,72)]),U(.61,1.25))
        poly(rgb(c,.65),*spine,*[(u+width*(1-i/10),v) for i,(u,v) in enumerate(spine)][::-1])
        poly(c,*spine[3:],*[(u+width*.63*(1-i/10),v) for i,(u,v) in enumerate(spine)][3:][::-1])
        line(rgb(c,1.44,8),max(.36,width*.126),*spine[4:])
    if heads:
        for _ in range(heads):
            a=x+U(-.15,.15)*h
            z=y-h*U(1.09,1.46)
            b=a+U(-.39,.36)*h
            t=(b-a)*.22
            line((84,96,45),2.4,*bez((a,y),(a,(z+y)/2),(b,z)),(b+t*.31,z-12))
            line((66,42,26),8,(b-t,z+38),(b,z))
            line((127,72,35),5.5,(b-t-1,z+36),(b-1,z))
            line((199,139,68),1,(b-t-3,z+33),(b-3,z))
layer()
for x,y,h,n,k in [(40,898,221,4,61),(144,912,159,3,44),(209,940,105,0,45),(1878,859,148,3,57),(1838,902,101,2,43),(1754,926,42,0,31)]:
    tuft(x,y,h,k,n)
for i in range(48):
    x=choice([U(-20,290),U(1820,1970),U(230,412),U(1000,1300)])
    tuft(x,coast(x)+U(20,167),U(18,82),R(8,21))
if sea:
    # Replace reeds with a rocky margin. Keep the gear's random sequence intact.
    state=random.getstate()
    layer()
    basalt=[(70,84,92),(85,91,96),(114,111,101),(94,104,107),(77,80,82)]
    blocks=[(20,844,124,121),(172,872,70,69),(240,895,45,29),
            (1824,881,96,84),(1895,836,78,135),(1774,891,38,30),
            (83,928,121,97),(245,975,65,46),(8,1031,102,130),
            (173,1018,110,67),(302,1011,75,52),(1060,986,67,36)]
    for i in range(93):
        x=choice([U(-40,390),U(1730,1990),U(912,1130)])
        w=U(9,53)
        blocks.append((x,coast(x)+U(-33,180),w,w*U(.46,1.08)))
    for x,y,w,h in sorted(blocks,key=lambda q:q[1]):
        rock(x,y,w,h,rgb(choice(basalt),U(.73,1.08)))
    for x,y,h in [(93,952,59),(217,984,51),(1786,904,32),(391,1056,52),(1038,1010,41)]:
        tuft(x,y,h,22)
    random.setstate(state)
merge()
# Keep the near gear at native resolution. Occlusion at the frame edges
# creates a seated view with a large foreground reel and cropped basket.
bank=art
art=Image.new("RGBA",size)
layer()
oval((18,24,26,203),1900,1045,106,32)
oval((18,24,26,171),1682,1066,67,12)
line((19,23,22,157),10,(1444,1032),(1842,1093))
merge(9)
layer()
dark=(31,31,26)
leather=(92,51,32)
honey=(209,154,78)
def band(points,c,width):
    line(rgb(c,.4),width+3,*points)
    line(c,width,*points)
    line(rgb(c,1.45,5),width*.17,*[(x,y-width*.32) for x,y in points])
# Bent leather shoulder strap.
band(bez((1541,883),(1620,668),(1748,883),48),leather,13)
band(bez((1555,869),(1616,708),(1739,865),48),(66,38,26),5)
# Willow creel, bowed hoops and alternating split reed weave.
def basket(u,v):
    return (1651+u*(105+13*m.sin(v*3.2)-8*v)-4*v,
            852+v*143+(17-3*v)*(1-u*u)**.5-6*u)
poly((68,42,20),*[basket(-1,i/20) for i in range(21)],*[basket(1,i/20) for i in range(20,-1,-1)])
for j in range(23):
    for i in range(35):
        a,b=[-m.cos(m.pi*k/35) for k in [i,i+1]]
        u=(a+b)*.5
        c=rgb((175,111,51),(.93-.26*u-.26*u**4)*U(.88,1.13)*(.83 if (j+i)%2 else 1.2))
        v=j/23
        poly(c,basket(a,v),basket(b,v),basket(b,v+.038),basket(a,v+.038))
        line(rgb(c,1.24,8),1.2,basket(a,v+.008),basket(b,v+.008))
        line(rgb(c,.68),1.6,basket(b,v),basket(b,v+.04))
for v in [.016,.058,.942,.986]:
    band([basket(i/50,v) for i in range(-50,51)],(148,84,38),5)
for u in [-.77,.77]:
    band([basket(u,i/22) for i in range(23)],leather,12)
    for v in [.13,.85]:
        x,y=basket(u,v)
        oval(dark,x,y,4,4)
        oval(honey,x-1,y-1,2.7,2.7)
# Elliptical wicker lid, catch opening and leather clasp.
for j in range(14):
    oval(rgb((191,125,58),.69 if j%2 else 1.14),1650,850-j*.21,110-j*5,24-j*.95)
oval((51,33,20),1647,846,42,10)
oval((25,23,20),1648,848,39,7)
band([(1645,864),(1646,888),(1645,918)],leather,19)
line((237,183,93),3.2,(1633,892),(1658,892),(1658,906),(1633,906),(1633,892))
oval((239,183,105),1646,911,2,2)
band(bez((1744,882),(1822,988),(1720,1014)),leather,13)
band(bez((1720,1014),(1650,1039),(1587,1006)),leather,13)
# Crop the outer side of the basket beyond the right border.
art.alpha_composite(canvas,(280*S,53*S))
layer()
# Coordinates in metres relative to the surface, with a seated eye at 1.10 m.
# This projection shares the lake horizon used by Lake.frag.
eye, focal, horizon = 1.10, 1080, .53*1080
def view(x,h,z):
    return 960+focal*x/z, horizon+focal*(eye-h)/z
def blank(t):
    # A 4 m blank with a shallow downward flex at the outermost section.
    return (1.218-.238*t, .855-.286*t-.048*(1-t)**5, 5.07-4*t)
def rod(t):
    return view(*blank(t))
def angle(t):
    a,b=rod(t-.0001),rod(t+.0001)
    return m.atan2(b[1]-a[1],b[0]-a[0])
def local(t,d):
    x,y=rod(t)
    a=angle(t)
    return (x-m.sin(a)*d,y+m.cos(a)*d)
def radius(t):
    return .52+focal*(.00125+.0071*t)/blank(t)[2]
def tube(a,b,ra,rb,c):
    for low,high,f in [(-1,1,.41),(-.88,.44,.89),(-.74,-.36,1.27),(-.51,-.40,1.74)]:
        poly(rgb(c,f),local(a,ra*low),local(b,rb*low),local(b,rb*high),local(a,ra*high))
# Project the rod rest from the same point on the blank down to the sloping bank.
rest=.695
x,z=rod(rest)
wx,wh,wz=blank(rest)
_,baseY=view(wx,.16*(3.08-wz),wz)
assert baseY>coast(x)+12 and baseY<1070
footX=x+17
oval((34,29,23,157),footX+4,baseY,14,3.7)
line((37,35,29),6.7,(footX,baseY),(x,z+14))
line((134,125,95),3.6,(footX-1,baseY),(x-1,z+15))
line((196,180,138),.9,(footX-2,baseY-5),(x-2,z+17))
band([(x,z+14),(x+12,z-10)],(74,65,45),5)
band([(x+2,z+48),(x+3,z+59)],(47,52,46),6)
for i in range(100):
    a,b=i/100,(i+1)/100
    tube(a,b,radius(a),radius(b),(42,61,65))
for a,b in [(.846,.869),(.907,.998)]:
    tube(a,b,9,13,(174,126,74))
    for _ in range(165):
        t=U(a,b)
        d=U(-8.7,9)
        line(rgb((142,87,41),U(.5,1.58)),.8,local(t,d),local(t+.0007,d+U(.1,3)))
rings=[0,.094,.204,.331,.47,.609,.756,.827]
for t in rings+[.872,.899,.907,.957]:
    r=radius(t)+.46 if t<.84 else 10.6
    width=.007 if t<.85 else .004
    tube(t,t+width,r,r,(112,46,27) if t<.85 else (39,46,46))
    tube(t,t+width*.22,r+.23,r+.23,(211,163,89))
    tube(t+width*.81,t+width,r+.2,r+.2,(182,127,61))
band([(x,z+14),(x-12,z-9)],(82,65,41),5)
guides=[]
for t in rings:
    r=1.3+4.6*t**2
    x,y=local(t,radius(t)+2*r+.85+10*t**3)
    guides.append((x,y))
    line((30,33,32),.8+t,local(t,1),(x-1,y-r),local(t+.009,1))
    oval((23,32,36),x,y,r*.73,r)
    oval((149,171,164),x,y,r*.46,r*.67)
seat=.892
def rp(u,v):
    x,y=rod(seat)
    a=angle(seat)
    return (x+1.06*(m.cos(a)*u-m.sin(a)*v),y+1.06*(m.sin(a)*u+m.cos(a)*v))
# Match the tip to Motion.Tip. Keep the large components in the corner.
assert m.dist(guides[0],(1218,639)) < 1
assert rod(seat)[0]>.75*W and rod(seat)[1]>.75*1080
print("Tip, rest, reel and float:",guides[0],(rod(rest)[0],baseY),rod(seat),view(1.2,0,7.8))
line((205,221,213,105),.84,*guides,rp(-45,38))
def part(c,*p):
    poly(c,*[rp(u,v) for u,v in p])
part(dark,(-15,2),(7,3),(15,27),(32,45),(22,57),(-15,52),(-21,28),(3,26))
part((71,94,95),(-9,4),(1,4),(12,31),(25,44),(10,43),(5,23))
for a,b,r,c in [(-22,7,18,(34,54,60)),(-43,-22,15,(181,142,70)),(-39,-25,13,(99,121,112)),(-47,-42,18,honey),(-26,-21,17,honey)]:
    for lo,hi,f in [(-1,1,.48),(-.87,.57,.94),(-.61,-.39,1.58)]:
        part(rgb(c,f),(a,39+lo*r),(b,39+lo*r),(b,39+hi*r),(a,39+hi*r))
for i in range(7):
    line((174,180,147),.85,rp(-39+2*i,29),rp(-39+2*i,45))
line((210,195,153),2.1,*bez(rp(-12,23),rp(-75,-2),rp(-42,56)))
oval((26,37,37),*rp(9,41),14,14)
oval((155,108,47),*rp(9,41),10,10)
oval((41,48,49),*rp(9,41),7,7)
band([rp(9,41),rp(21,58),rp(33,61)],(163,151,121),4)
oval((25,33,34),*rp(34,61),10,6)
line((118,119,95),1.5,rp(28,62),rp(36,56))
merge()
left,top,right,bottom=art.getchannel('A').getbbox()
assert left>.60*W*S and top>(horizon-540)*S
assert right==W*S and bottom==H*S
print("Foreground bounds at 1080p:",left//S,540+top//S,right//S,540+bottom//S)
bare=bank.copy()
bank.alpha_composite(art)
art=bank
layer()
for x,y,h,n in [(13,1103,235,72),(165,1098,160,67),(240,1094,110,43),(434,1086,84,37),(583,1070,43,28),(962,1095,51,24),(1137,1064,68,27),(1295,1089,78,34),(1554,1097,54,28),(1624,1096,65,23),(1936,1105,118,45)]:
    tuft(x,y,h*.43 if sea else h,n)
# Partially conceal the planted end so the rest sits in the gravel.
rock(footX+9,baseY+3,10,6,(105,103,90))
rock(footX-4,baseY+4,6,4,(122,107,88))
tuft(footX-14,baseY+9,26,13)
merge()
bare.alpha_composite(canvas)
# Fine grain unifies the brushwork without adding per-frame noise.
noise=grain(W,H,1)[:,:,None]*3.9
for pic,file in [(art,"shore.png"),(bare,"bare.png")]:
    if sea:file="sea-"+file
    data=np.array(pic.resize((W,H),Image.Resampling.LANCZOS))
    data[:,:,:3]=np.clip(data[:,:,:3].astype('f')+noise,0,255)
    Image.fromarray(data).save(Path(__file__).resolve().parents[1] / "assets" / file)
