"""Rebuild the embedded shoreline illustration with Pillow and NumPy."""
from pathlib import Path
import math as m
import random
import sys
import numpy as np
from PIL import Image, ImageDraw, ImageFilter

sea = '--sea' in sys.argv
rig = int(sys.argv[sys.argv.index('--rig')+1]) if '--rig' in sys.argv else None
assert rig is None or rig in range(4)
carbon=quiet=rig==1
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
oval((18,24,26,203),1829 if rig else 1900,1045,93 if rig else 106,26 if rig else 32)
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
# Pack independent layers at native scale. Each sheet holds a matching set,
# but every part is selected independently by the wallpaper.
sheet=Image.new("RGBA",(1140,480))
def pack(source,x,y,w,h,u,v):
    assert source.getchannel('A').getbbox() is not None
    crop=source.crop((x*S,(y-540)*S,(x+w)*S,(y-540+h)*S))
    sheet.alpha_composite(crop.resize((w,h),Image.Resampling.LANCZOS),(u,v))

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
if rig is None or rig==0:
    art.alpha_composite(canvas,(280*S,53*S))
elif rig==1:
    layer()
    # Round willow creel, woven in chevrons, with a fitted wood lid.
    band(bez((1735,905),(1818,680),(1914,905),52),leather,11)
    for j in range(33):
        v=j/32
        w=83+25*m.sin(v*3.1)
        for i in range(27):
            a,b=[m.cos(k/27*m.pi) for k in [i,i+1]]
            def reed(u):
                return (1827+w*u,872+v*169+(1-u*u)**.5*21)
            c=rgb((196,135,65),(.89+.23*((i+j//2)%2))*(1-.29*a*a-.2*a))
            l,r=reed(a),reed(b)
            line(rgb(c,.41),7,l,r)
            line(c,5,l,r)
            line(rgb(c,1.37),1,(l[0],l[1]-2),(r[0],r[1]-2))
    for y in (868,873,878):
        oval((86,47,25),1827,y,94,24)
        oval((222,155,79),1827,y-3,93,22)
    for i in range(11):oval(rgb((194,134,66),1.13 if i%2 else .78),1827,869,89-i*6,20-i*1.4)
    oval((41,29,22),1827,869,28,7)
    for k in [-1,1]:
        band(bez((1827+k*58,895),(1827+k*89,970),(1827+k*57,1050)),leather,10)
    band([(1828,891),(1829,946)],(117,52,28),20)
    for r,c in [(12,dark),(10,honey),(6,(189,98,44)),(3,honey)]:oval(c,1828,933,r,r)
    merge()
else:
    layer()
    # Deep circular hoop net or a fine square mesh, on a folding frame.
    deep=rig==2
    trim=(48,200,180) if deep else (238,128,55)
    cord=(26,68,73) if deep else (54,60,79)
    cx=1822
    top=834 if deep else 880
    def net(u,v):
        w=(90-22*v+7*m.sin(v*3*m.pi)) if deep else 85-6*v
        return (cx+w*u+10*v, top+v*(1040-top)+(24*m.sqrt(max(0,1-u*u)) if deep else 17-9*u))
    def edge(v):
        return [net(i/30,v) for i in range(-30,31)]
    band(bez((1741,top),(1716,top-63),(1790,top-44)),cord,6)
    band([(1790,top-44),(1849,top-44),(1903,top)],cord,8)
    band([(1784,top-44),(1849,top-44)],trim,10)
    poly((*cord,201),*edge(0),*reversed(edge(1)))
    for side in (-1,1):
        for j in range(-36,37):
            pts1=[]
            for k in range(61):
                u=j*(.14 if deep else .085)+side*k*.018
                if abs(u)<=1:pts1.append(net(u,k/60))
            if len(pts1)>1:line(rgb(cord,1.6,21),1.15,*pts1)
        band([net(side,k/30) for k in range(31)],cord,6)
    if deep:
        oval((15,36,42),cx,top,91,24)
        for r in (90,85,80):oval(rgb(trim,1 if r==90 else .4 if r==85 else .13),cx,top,r,r*.27)
    else:
        rim=[net(-1,0),(1743,top-12),(1890,top-29),net(1,0)]
        poly((24,32,42),*rim)
        band(rim,trim,7)
        for u in (-.73,.73):band([net(u,0),net(u,1)],cord,12)
        band([net(-.26,.24),net(.26,.24)],trim,16)
    for v in ([0,.31,.66,1] if deep else [0,.47,1]):
        band(edge(v),cord,10)
        band(edge(v),trim,4)
    for u in (-.92,.92):oval(honey,*net(u,.03),5,6)
    merge()
if rig is not None:
    pack(art,1700,720,220,360,720,0)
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
if rig not in (2,3):oval((34,29,23,157),footX+4,baseY,14,3.7)
if rig==1:
    # Bamboo with raised nodes and a wrapped ferrule.
    band([(footX,baseY),(x,z+12)],(125,144,63),10)
    for t in [.06,.14,.35,.6,.81,.95]:
        a=x+17*t
        b=z+13+(baseY-z-13)*t
        band([(a-6,b),(a+6,b-1)],(207,175,86),2.8)
    band([(x,z+14),(x+17,z-12)],(122,89,42),7)
elif rig==2:
    for dx,dy in [(8,-54),(-70,-8),(52,4)]:
        xx,yy=footX+dx,baseY+dy
        oval((27,35,37,145),xx,yy,16,4)
        band([(x+4,z+71),(xx,yy)],(64,89,106),7)
        band([(x+4,z+71),(x+4+.57*(xx-x-4),z+71+.57*(yy-z-71))],(28,44,54),10)
        band([(xx,yy),(xx-dx*.07,yy-10)],(32,37,40),9)
    band([(x,z+12),(x+4,z+79)],(151,178,190),8)
    for y0 in (17,65,74):band([(x-6,z+y0),(x+13,z+y0)],(218,117,48),6)
    band([(x,z+12),(x+17,z-12)],(48,57,65),9)
elif rig==3:
    for dx in (-30,30):
        band([(footX+dx,baseY),(x+dx*.85,z+63),(x,z+13)],(43,56,83),7)
        band([(x+dx*.85,z+63),(x+dx*.73,z+50)],(140,255,211),6)
        oval((34,29,23,157),footX+dx,baseY,12,3)
    band([(x-25,z+64),(x+26,z+64)],(44,64,81),6)
    band([(x,z+13),(x+17,z-12)],(110,234,215),7)
else:
    line((37,35,29),6.7,(footX,baseY),(x,z+14))
    line((134,125,95),3.6,(footX-1,baseY),(x-1,z+15))
    line((196,180,138),.9,(footX-2,baseY-5),(x-2,z+17))
    band([(x,z+14),(x+12,z-10)],(74,65,45),5)
    band([(x+2,z+48),(x+3,z+59)],(47,52,46),6)
if rig is not None:
    band([(x,z+14),(x-12,z-9)],(82,65,41) if rig<2 else (52,79,93),6)
    pack(canvas,1350,745,200,300,940,0)
    layer()
for i in range(100):
    a,b=i/100,(i+1)/100
    tube(a,b,radius(a),radius(b),(28,50,69) if carbon else (155,100,46) if rig==2 else (146,39,32) if rig==3 else (42,61,65))
if carbon:
    # Woven graphite, split EVA grips, anodized reel seat and winding checks.
    for i in range(160):
        t=.694+i*.0019
        r=radius(t)
        line((72,100,114),.72,local(t,-r*.75),local(t+.002,r*.25))
    for a,b in [(.819,.856),(.907,.948),(.969,1.)]:
        tube(a,b,11,13,(29,41,51))
        for i in range(1,19):
            t=a+(b-a)*i/20
            tube(t,t+.00032,11.3,11.3,(60,75,82))
        for t in (a,b-.002):
            tube(t,t+.002,12.5,12.5,(16,188,174))
            tube(t,t+.0004,13,13,(204,239,222))
    for t in [.4,.61,.784,.79,.796,.86,.879,.947,.959]:
        r=radius(t)+.95
        tube(t,t+.002,r,r,(30,208,191))
if rig==2:
    tube(.816,.985,9,14,(211,161,93))
    for i in range(92):
        t=.816+i*.0018
        r=9+5*(t-.816)/.169
        tube(t,t+.00035,r,r,(144,81,40))
    for t in (.41,.56,.67,.789,.815,.836,.873,.899,.951,.969):
        r=radius(t)+1 if t<.81 else 14
        tube(t,t+.005,r,r,(54,83,70))
        tube(t,t+.001,r+1,r+1,(250,204,109))
elif rig==3:
    for a,b in [(.802,.838),(.855,.907),(.929,.974)]:
        tube(a,b,13,10,(46,39,46))
        for i in range(18):
            t=a+(b-a)*i/18
            line((198,59,39),3,local(t,-10),local(t+.003,10))
        for t in (a,b):tube(t,t+.002,13,13,(248,164,65))
    for t in (.56,.62,.69,.727,.765,.779,.787,.912,.918):
        tube(t,t+.005,7,7,(246,101,54))
for a,b in ([] if rig else [(.846,.869),(.907,.998)]):
    tube(a,b,9,13,(174,126,74))
    for _ in range(165):
        t=U(a,b)
        d=U(-8.7,9)
        line(rgb((142,87,41),U(.5,1.58)),.8,local(t,d),local(t+.0007,d+U(.1,3)))
rings=[0,.094,.204,.331,.47,.609,.756,.827]
for t in rings+[.872,.899,.907,.957]:
    r=radius(t)+.46 if t<.84 else 10.6
    width=.007 if t<.85 else .004
    tube(t,t+width,r,r,(15,148,143) if carbon else (112,46,27) if t<.85 else (39,46,46))
    tube(t,t+width*.22,r+.23,r+.23,(211,163,89))
    tube(t+width*.81,t+width,r+.2,r+.2,(182,127,61))
if rig is None:band([(x,z+14),(x-12,z-9)],(82,65,41),5)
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
if rig is not None:
    pack(canvas,1200,600,720,480,0,0)
    layer()
if rig in (2,3):
    # Broad exposed fly spool versus a compact double-paddle drum.
    band([rp(-23,6),rp(15,6),rp(4,32)],(49,57,61),7)
    if rig==2:
        for r,c in [(36,dark),(34,honey),(31,(72,48,34)),(28,(165,90,48)),(25,(42,55,55)),(10,honey)]:
            oval(c,*rp(-10,41),r,r)
        for k in range(8):
            a=k*m.pi/4
            band([rp(-10,41),rp(-10+27*m.cos(a),41+27*m.sin(a))],(215,167,80),3)
        oval((240,215,152),*rp(-10,41),6,6)
        oval(dark,*rp(-19,63),7,7)
        oval(honey,*rp(-20,62),4,4)
    else:
        for k in range(40):
            oval((39,43,70) if k%4 else (136,145,201),*rp(-36+k,36),15,25)
        for r,c in [(28,(28,36,55)),(25,(164,178,219)),(21,(57,57,99)),(16,(94,94,153)),(11,(44,49,84))]:
            oval(c,*rp(3,36),r,r)
        band([rp(-22,56),rp(3,36),rp(28,16)],(197,206,235),5)
        for u,v in [(-22,56),(28,16)]:
            band([rp(u-5,v-5),rp(u+5,v+5)],(33,38,64),11)
        oval(honey,*rp(3,36),6,6)
elif quiet:
    # Enclosed low-profile gearbox and vented spool with a folding crank.
    part((23,31,45),(-21,4),(10,5),(21,20),(28,40),(8,53),(-18,41),(-8,18))
    part((141,177,180),(-17,7),(0,6),(12,24),(4,26))
    for a,b,r,c in [(-25,7,20,(52,75,86)),(-46,-20,17,(169,208,205)),
                    (-45,-25,12,(34,157,150)),(-49,-44,19,(192,225,223)),(-27,-21,19,(68,98,115))]:
        for lo,hi,f in [(-1,1,.38),(-.90,.64,.72),(-.80,.28,1.),(-.56,-.43,1.65)]:
            part(rgb(c,f),(a,38+lo*r),(b,38+lo*r),(b,38+hi*r),(a,38+hi*r))
    for i in range(8):
        line((150,235,218),.88,rp(-43+2*i,28),rp(-43+2*i,45))
    band(bez(rp(-12,21),rp(-76,-5),rp(-45,55)),(169,197,201),1.5)
    for r,c in [(23,(19,36,44)),(21,(150,191,198)),(18,(43,66,83)),(12,(20,36,57)),(9,(20,193,178)),(6,(181,216,211))]:
        oval(c,*rp(6,42),r,r)
    for k in range(10):
        a=k*m.pi/5
        oval((15,30,41),*rp(6+14*m.cos(a),42+14*m.sin(a)),2.4,2.4)
    band([rp(6,42),rp(24,48),rp(37,35)],(185,210,217),4)
    for u,v in [(37,35),(6,42)]:
        oval((24,44,54),*rp(u,v),5,5)
        oval((197,239,234),*rp(u-1,v-1),2,2)
    band([rp(32,30),rp(45,43)],(27,41,55),10)
else:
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
if rig is not None:
    pack(canvas,1550,860,200,180,940,300)
    sheet.save(Path(__file__).resolve().parents[1] / "assets" / f"rig-{rig}.png")
    sys.exit(0)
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
