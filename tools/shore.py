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
OUT=Path(__file__).resolve().parents[1]/"assets"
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
dark=(31,31,26)
leather=(92,51,32)
honey=(209,154,78)
def band(points,c,width):
    line(rgb(c,.4),width+3,*points)
    line(c,width,*points)
    line(rgb(c,1.45,5),width*.17,*[(x,y-width*.32) for x,y in points])
# Seat box, local axes in millimetres. u runs along seat width, v faces the water.
def seatbox(index):
    sea=index==3
    model=max(0,index-3)
    ang=m.radians(5)
    co,si=m.cos(ang),m.sin(ang)
    z0=2590
    x0=((1844 if sea else 1838)-960)*z0/1080
    def P(u,v,h):
        z=z0+co*u+si*v
        # Leave space beyond the wallpaper crop for full shop thumbnails.
        return (800+1080*(x0+si*u-co*v)/z,572.4+1080*(1100-h)/z)
    def path(col,w,*q):line(col,w,*[P(*p) for p in q])
    def patch(col,*q):poly(col,*[P(*p) for p in q])
    def disk(c,u,v,h,r):oval(c,*P(u,v,h),r,r)
    def tint(c,k):return rgb(c,k)
    # rounded furniture perimeter with a soft key from the water
    def profile(x,y,a,b,r):
        out=[]
        for i,(dx,dy) in enumerate([(1,1),(-1,1),(-1,-1),(1,-1)]):
            for j in range(13):
                t=m.pi*(i+j/12)/2
                ca,sa=m.cos(t),m.sin(t)
                out.append((x+dx*(a-r)+r*ca,y+dy*(b-r)+r*sa,ca,sa))
        return out+[out[0]]
    def block(c,x,y,a,b,r,lo,hi,bevel=3,top=1.16):
        f=min(bevel,r-0.05,(hi-lo)*.5)
        ring=[(lo+f-f*m.cos(j*m.pi/12),f-f*m.sin(j*m.pi/12),.52+.48*m.sin(j*m.pi/12)) for j in range(7)]
        ring+=[(hi-f+f*m.sin(j*m.pi/12),f-f*m.cos(j*m.pi/12),1+.19*m.sin(j*m.pi/12)) for j in range(7)]
        last=None
        for h,k,light in ring:
            q=profile(x,y,a-k,b-k,r-k)
            pp=[P(u,v,h) for u,v,_,_ in q]
            if last is None:poly(tint(c,.44),*pp)
            else:
                for i,(u,v,nx,ny) in enumerate(q[:-1]):
                    if nx*(x0*si+z0*co)+ny*(-x0*co+z0*si)>0:continue
                    shade=.774+.25*ny+.045*(nx+1)+.12*m.exp(-((nx+.34)**2)*52)
                    col=tint(c,shade*light)
                    poly(col,last[i],last[i+1],pp[i+1],pp[i])
                    line(col,.4,pp[i],pp[i+1])
            last=pp
        poly(tint(c,top),*pp)
    ink=(27,39,44); black=(15,25,30); metal=(155,173,176); frost=(244,244,228)
    shell=(220,222,207) if not sea else (197,215,219)
    jade=[(26,107,109),(142,60,42),(55,98,79),(38,87,125),
          (102,75,46),(38,121,166),(195,48,34)][index]
    if model:
        shell=[None,(181,148,94),(196,223,236),(65,78,90)][model]
    trim=(222,151,64)
    navy=(40,57,63)
    # Soft contact on uneven ground and ground-facing rubber pads.
    feet=[(201,-137),(201,137),(-201,-137),(-201,137)]
    patch((11,21,25,160),*((u,v-24,0) for u,v in feet[:2]+feet[3:]+feet[2:3]))
    for u,v in feet:oval((9,17,20,186),*P(u,v,0),23,7)
    merge(5.2)
    layer()
    for u,v in feet:
        oval((16,21,23,204),*P(u,v,0),17,5)
        block(black,u,v,35,35,34,0,11,3)
        block((57,70,71),u,v,32,32,31,9,17,3)
        block(ink,u,v,21,21,20,15,25,3)
        block(metal,u,v,12,12,11,24,107,1)
        path(frost,1.05,(u-4,v+11,26),(u-4,v+11,89))
        block(ink,u,v,17,17,16,68,88,3)
    block(ink,0,0,223,152,29,77,103,8)
    block(jade,0,0,222,151,28,96,112,4)
    block(shell,0,0,220,149,27,107,339,11)
    # The front has a shallow recessed panel, two draw catches and a drainage plug.
    def face(u,v,h,wide,tall,r,c,front=True):
        q=profile(0,0,wide/2,tall/2,r)
        poly(c,*[P(u+x,v,h+y) if front else P(u,v+x,h+y) for x,y,_,_ in q])
    face(0,149,210,340,166,17,(246,245,224))
    face(0,149,213,340,166,17,(169,176,161))
    face(0,149,209,330,158,14,(219,220,199))
    for j in [-1,1]:
        for i in range(3):
            v=83-i*19
            face(j*(104+i*21),149,198,10,98,5,(194,198,180))
            face(j*(104+i*21)+3,149,195,6,91,3,(237,236,217))
    face(0,149,222,123,44,10,(168,180,167))
    face(0,149,224,119,41,9,jade)
    # small enamel motif
    for h in [218,226]:
        path((226,228,203),1.3,(-34,150,h),(-19,150,h+6),(-9,150,h+4),(6,150,h),(21,150,h+2),(37,150,h+7))
    face(-220,0,213,225,172,17,(183,189,176),False)
    face(-220,0,218,223,166,16,(124,143,142),False)
    face(-220,0,213,211,155,13,(167,180,174),False)
    for v in [-84,-67,67,84]:
        face(-220,v,200,8,92,4,(136,150,143),False)
        face(-220,v+2,198,4,88,2,(195,202,184),False)
    block((160,172,164),0,0,223,152,29,312,335,5)
    block(ink,0,0,227,155,29,329,344,5)
    block(jade,0,0,231,159,29,339,359,5)
    block(shell,0,0,231,159,29,356,386,7)
    block(ink,0,0,226,155,29,380,395,6)
    if model==1:
        # A waxed canvas organiser, saddle leather trim and two buckle tabs.
        face(0,154,210,385,185,11,(84,58,38))
        face(0,158,207,365,171,10,(152,122,75))
        for h in range(140,282,8):
            path((175,143,91),.8,(-168,160,h),(168,160,h))
        face(0,164,265,369,77,12,(102,85,49))
        for u in (-118,118):
            face(u,168,214,36,172,5,(83,48,31))
            face(u,169,216,29,165,5,(139,83,47))
            face(u,170,215,47,35,4,trim)
            face(u,171,216,32,20,4,ink)
            disk(trim,u,174,185,2.4)
        face(-221,0,217,260,202,12,(104,86,53),False)
        for h in range(134,301,16):
            path((152,125,80),1.3,(-222,-122,h),(-222,122,h))
    elif model==2:
        # Insulated shell with a moulded ice-blue lid, cooling ribs and drain.
        block(ink,0,0,218,150,31,21,44,8)
        block(jade,0,0,217,149,30,40,98,9)
        face(0,155,214,360,185,18,(61,132,169))
        for u in range(-150,151,37):
            face(u,158,213,26,156,8,(94,178,204))
            face(u+5,161,214,7,150,3,(161,220,227))
        for r,c in [(14,ink),(11,frost),(8,jade),(4,navy)]:
            disk(c,118,168,172,r)
        face(-222,0,218,254,205,16,(57,121,163),False)
        for v in range(-105,111,28):
            face(-224,v,216,14,162,6,(112,187,219),False)
    elif model==3:
        # Two shallow tackle drawers with independent recessed pulls.
        for h in (163,257):
            face(0,152,h,350,93,6,black)
            face(0,155,h,335,79,5,(73,86,96))
            face(0,157,h+30,320,9,3,jade)
            face(0,161,h-3,145,37,5,ink)
            face(0,165,h,109,13,3,metal)
        face(-223,0,211,249,198,9,ink,False)
        for h in range(144,254,23):
            path(jade,4,(-225,-104,h+40),(-225,100,h))
    # adjustable leg sleeves, steel shafts, locking screws
    for u,v in feet[1:]:
        for h in (111,296):
            block(ink,u,v,37,36,12,h-20,h+13,5)
            block(jade,u,v,37,36,12,h+8,h+15,4)
        block((85,102,105),u,v,21,21,20,85,319,2)
        path((182,198,192),1.15,(u-10,v+18,129),(u-10,v+18,266))
        for h in [108,290]:
            block(ink,u,v,29,29,26,h-14,h+14,4)
            if u<0:
                for r,c in [(6,black),(4.65,(104,118,112)),(3,ink),(1.55,metal)]:
                    disk(c,u-29,v,h,r)
        block(black,u,v,23,23,22,309,321,3)
        block(trim,u,v,20,20,19,319,324,2)
    for u in [-112,112]:
        face(u,160,329,62,86,9,ink)
        face(u,161,334,53,71,8,(69,79,76))
        face(u,162,328,44,51,5,metal)
        face(u,162,332,33,32,4,(52,65,65))
        block((182,187,176),u,165,27,8,6,346,360,4)
        block(ink,u,165,25,9,5,288,319,4)
        path(trim,1.45,(u-18,175,308),(u+18,175,308))
    # side handle folded down below the lid
    face(-220,0,242,163,84,13,(101,118,115),False)
    face(-220,0,240,148,70,11,(65,84,84),False)
    for v in [-58,58]:
        face(-227,v,275,40,48,9,ink,False)
        path(black,6,(-227,v,274),(-238,v,229),(-238,v*.75,218))
        path(metal,2.7,(-227,v,274),(-238,v,229),(-238,v*.75,218))
        disk(metal,-229,v,274,3.4)
        disk(ink,-229,v,274,1.5)
    block(ink,-238,0,12,54,9,206,233,6)
    path((102,125,125),1.2,(-248,-43,227),(-248,43,227))
    if model==1:
        # Strap-bound quilted tan pad without a backrest.
        block((94,66,45),0,0,219,148,26,389,419,9)
        for i in range(-3,4):
            block((147,103,60),i*61,0,30,146,19,409,449,13)
            path((204,162,97),1.1,(i*61-19,-118,448),(i*61-19,118,448))
        for v in (-107,107):
            path((67,51,37),5,(-201,v,449),(202,v,449))
    elif model==2:
        block(jade,0,0,237,165,24,362,407,8)
        block((221,238,240),0,0,236,165,23,400,422,8)
        block((42,73,106),0,0,207,141,27,419,468,15)
        for v in range(-100,101,34):
            path((86,138,168),2.2,(-168,v,468),(168,v,468))
        for u in (-130,130):
            path(ink,10,(u,-120,459),(u,-150,680))
            path(metal,5,(u,-120,459),(u,-150,680))
        for h in (546,608,670):
            block((36,64,93),0,-145,202,24,20,h-27,h+26,9)
            path((117,203,222),1.8,(-180,-121,h+13),(180,-121,h+13))
    elif model==3:
        block(black,0,0,229,153,24,388,433,12)
        block(jade,0,0,229,152,23,426,440,7)
        block((47,56,65),0,0,224,145,25,436,459,10)
        for u in (-165,165):
            block(jade,u,0,44,144,20,449,472,11)
        for v in range(-96,97,32):
            path((113,123,127),1.3,(-109,v,459),(109,v,459))
        for u in (-124,124):
            path(ink,11,(u,-104,452),(u,-143,548))
        block(jade,0,-125,207,27,22,505,576,10)
        block(ink,0,-118,198,26,23,519,566,9)
    else:
        # upholstered seat, welting and stitched centre panel
        block(navy,0,0,220,149,34,390,416,10)
        block(jade,0,0,220,150,34,410,419,4)
        block((41,56,63),0,0,220,149,34,416,452,17,1.38)
        for off,c,w in [(0,(97,118,121),1.1),(4,(31,48,55),1.1),(7,(86,104,106),.65)]:
            path(c,w,*[(u,v,453) for u,v,_,_ in profile(0,0,190-off,117-off,23-off)])
        for t in range(-6,7):
            for sign in [-1,1]:
                q=[(x,sign*(x*.73+50*t),453) for x in range(-173,174,3) if abs(x*.73+50*t)<100]
                if len(q)>2:
                    path((39,55,62),1.1,*q)
                    path((81,98,103),.65,*[(x,y+3,h) for x,y,h in q])
        # Low, padded folding lumbar rest on two tubular uprights.
        for u in [-107,119]:
            for w,c in [(9,black),(6,metal),(2,(238,242,226))]:
                path(c,w,(u,-137,424),(u,-153,484),(u,-184,616))
            disk(ink,u,-137,439,7)
            disk(metal,u,-137,439,4)
        def cushion(w,h,offset,y,c,r=22):
            q=profile(0,0,w/2,h/2,r)
            def seat(u,k):
                z=k+offset
                return P(u,y-.22*k,z+.00061*u*u)
            poly(c,*[seat(u,v) for u,v,_,_ in q])
        for i in range(22):
            cushion(389,145,575,-202+i,tint(ink,.87+.025*i),27)
        cushion(386,142,576,-178,jade,27)
        cushion(383,138,577,-175,(19,32,37),27)
        cushion(377,133,578,-172,(75,95,98),27)
        cushion(369,128,576,-171,(42,59,67),26)
        cushion(345,109,575,-170,(93,107,107),23)
        cushion(340,103,575,-169,(43,61,67),22)
        for u in range(-140,146,35):
            h=575+.00061*u*u
            path((27,42,49),1.15,(u,-159,h-36),(u,-177,h+36))
            path((70,88,94),.75,(u+4,-159,h-36),(u+4,-177,h+36))
    clip=(int(1440*S),int(140*S),W*S,H*S)
    raw=np.array(canvas.crop(clip))
    yy,xx=np.indices(raw.shape[:2])
    noise=np.random.default_rng(722).normal(size=yy.shape)*5.5
    slope=1.-.15*np.clip((yy/S-147)/208,0,1)+.025*np.sin(xx/100+yy/70)
    raw[:,:,:3]=(raw[:,:,:3]*slope[:,:,None]+noise[:,:,None]).clip(0,255).astype('uint8')
    canvas.paste(Image.fromarray(raw),clip)
    merge()

if '--seats' in sys.argv:
    # Four local starter colours, then the three purchasable boxes.
    seats=Image.new('RGBA',(7*400,400))
    for index in range(7):
        art=Image.new('RGBA',size)
        layer()
        seatbox(index)
        assert art.getbbox()[0]>1520*S and art.getbbox()[1]>140*S
        crop=art.crop((1520*S,140*S,W*S,H*S))
        seats.alpha_composite(crop.resize((400,400),Image.Resampling.LANCZOS),(index*400,0))
    seats.save(OUT/'seats.png')
    sys.exit(0)

if rig is None:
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
    layer()
    for x,y,h,n in [(13,1103,235,72),(165,1098,160,67),(240,1094,110,43),(434,1086,84,37),(583,1070,43,28),(962,1095,51,24),(1137,1064,68,27),(1295,1089,78,34),(1554,1097,54,28),(1624,1096,65,23),(1936,1105,118,45)]:
        tuft(x,y,h*.43 if sea else h,n)

    merge()
    noise=grain(W,H,1)[:,:,None]*3.9
    data=np.array(art.resize((W,H),Image.Resampling.LANCZOS))
    data[:,:,:3]=np.clip(data[:,:,:3].astype('f')+noise,0,255)
    Image.fromarray(data).save(OUT/("sea-bare.png" if sea else "bare.png"))
    sys.exit(0)

# Pack independent layers at native scale. Each sheet holds a matching set,
# but every part is selected independently by the wallpaper.
sheet=Image.new("RGBA",(1200,960))
def pack(source,x,y,w,h,u,v):
    assert source.getchannel('A').getbbox() is not None
    crop=source.crop((x*S,(y-540)*S,(x+w)*S,(y-540+h)*S))
    sheet.alpha_composite(crop.resize((w,h),Image.Resampling.LANCZOS),(u,v))

layer()
# Coordinates in metres relative to the surface, with a seated eye at 1.10 m.
# This projection shares the lake horizon used by Lake.frag.
eye, focal, horizon = 1.10, 1080, .53*1080
def view(x,h,z):
    return 960+focal*x/z, horizon+focal*(eye-h)/z
def blank(t):
    # A 4 m float rod with a low tip, pivoted around the same reel seat.
    return (1.218-.238*t, .342+.289*t-.048*(1-t)**5, 5.07-4*t)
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
# Sea rod. The starter kit uses a tripod on rock.
carbon=rig==1
# Project the rod rest from the same point on the blank down to the sloping bank.
rest=.63
x,z=rod(rest)
baseY=1024
assert baseY>coast(x)+12 and baseY<1070
footX=x+3
if rig==1:oval((34,29,23,157),footX+4,baseY,14,3.7)
if rig==1:
    # Bamboo with raised nodes and a wrapped ferrule.
    band([(footX,baseY),(x,z+12)],(125,144,63),10)
    for t in [.06,.14,.35,.6,.81,.95]:
        a=x+(footX-x)*t
        b=z+13+(baseY-z-13)*t
        band([(a-6,b),(a+6,b-1)],(207,175,86),2.8)
    band([(x,z+14),(x+17,z-12)],(122,89,42),7)
elif rig in (0,2):
    for dx,dy in ([(8,-54),(-70,-8),(52,4)] if rig==2 else [(5,-38),(-50,-4),(45,4)]):
        xx,yy=footX+dx,baseY+dy
        oval((27,35,37,145),xx,yy,16,4)
        band([(x+4,z+71),(xx,yy)],(64,89,106) if rig else (103,113,108),11 if rig else 7)
        band([(x+4,z+71),(x+4+.57*(xx-x-4),z+71+.57*(yy-z-71))],(28,44,54),10)
        band([(xx,yy),(xx-dx*.07,yy-10)],(32,37,40),9)
    band([(x,z+12),(x+4,z+79)],(151,178,190),8)
    for y0 in (17,65,74):band([(x-6,z+y0),(x+13,z+y0)],(218,117,48) if rig else honey,6)
    band([(x,z+12),(x+17,z-12)],(48,57,65),9)
elif rig==3:
    for dx in (-30,30):
        band([(footX+dx,baseY),(x+dx*.85,z+63),(x,z+13)],(43,56,83),7)
        band([(x+dx*.85,z+63),(x+dx*.73,z+50)],(140,255,211),6)
        oval((34,29,23,157),footX+dx,baseY,12,3)
    band([(x-25,z+64),(x+26,z+64)],(44,64,81),6)
    band([(x,z+13),(x+17,z-12)],(110,234,215),7)
band([(x,z+14),(x-12,z-9)],(82,65,41) if rig<2 else (52,79,93),6)
pack(canvas,1310,745,200,300,940,0)
layer()
# Short butt rest under the grip keeps the reel clear of the ground.
# Pack the butt rest separately so both supports stay planted during a cast.
bx,by=rod(.920)
band([(bx+5,1092),(bx+1,by+18)],(57,70,66),11)
band([(bx-8,by+45),(bx+10,by+45)],(170,138,82),5)
band([(bx-18,by-12),(bx-12,by+12),(bx,by+20),(bx+12,by+14),(bx+19,by-11)],(34,45,42),8)
band([(bx-17,by-10),(bx-11,by+13),(bx,by+20)],(48,65,59),8)
oval((189,156,92),bx-17,by-10,4,4)
pack(canvas,1708,940,60,140,1140,0)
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
    # Continuous cork butt, crimson lacquer and fine brass whippings.
    for a,b in [(.812,.866),(.904,.998)]:
        tube(a,b,10,13,(166,100,56))
        for i in range(1,46):
            t=a+(b-a)*i/46
            d=8*m.sin(i*2.4)
            line((107,60,35),.96,local(t,d-2),local(t+.0008,d+1))
        for t in (a,b-.004):
            tube(t,t+.004,13,13,(110,31,28))
            tube(t,t+.0009,13,13,(248,181,90))
    for t in (.47,.609,.756,.785,.792):
        tube(t,t+.003,radius(t)+.95,radius(t)+.95,(243,154,68))
for a,b in ([] if rig else [(.846,.869),(.907,.998)]):
    tube(a,b,9,13,(174,126,74))
    for _ in range(165):
        t=U(a,b)
        d=U(-8.7,9)
        line(rgb((142,87,41),U(.5,1.58)),.8,local(t,d),local(t+.0007,d+U(.1,3)))
rings=[0,.089,.186,.286,.38,.484,.59,.681,.753,.803]
for t in rings+[.872,.899,.907,.957]:
    r=radius(t)+.46 if t<.84 else 10.6
    width=.007 if t<.85 else .004
    tube(t,t+width,r,r,(15,148,143) if carbon else (112,46,27) if t<.85 else (39,46,46))
    tube(t,t+width*.22,r+.23,r+.23,(211,163,89))
    tube(t+width*.81,t+width,r+.2,r+.2,(182,127,61))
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
assert m.dist(guides[0],(1219,748)) < 1
assert rod(seat)[0]>.75*W and rod(seat)[1]>.75*1080
print("Sea tip, rest, reel and float:",guides[0],(rod(rest)[0],baseY),rod(seat),view(1.03,0,11.6))
line((205,221,213,105),.84,*guides,rp(-45,38))
def part(c,*p):
    poly(c,*[rp(u,v) for u,v in p])
# The grip lifts clear of the edge of the screen when the player casts.
# Finish it with a ferrule and rubber cap instead of a clipped shaft.
poly((0,0,0,0),local(.949,-25),local(.949,25),local(1.004,25),local(1.004,-25))
tube(.942,.949,14,14,(32,44,47))
tube(.943,.9445,14.3,14.3,(193,150,85))
oval((24,35,38),*rod(.949),5.5,12)
oval((60,75,75),*rod(.948),3.2,8)
pack(canvas,1200,600,720,480,0,0)
layer()
if rig:
    # Enclosed low-profile gearbox and vented spool with a folding crank.
    accent=[None,(34,157,150),(208,130,44),(111,96,185)][rig]
    part((23,31,45),(-21,4),(10,5),(21,20),(28,40),(8,53),(-18,41),(-8,18))
    part((141,177,180),(-17,7),(0,6),(12,24),(4,26))
    for a,b,r,c in [(-25,7,20,(52,75,86)),(-46,-20,17,(169,208,205)),
                    (-45,-25,12,accent),(-49,-44,19,(192,225,223)),(-27,-21,19,(68,98,115))]:
        for lo,hi,f in [(-1,1,.38),(-.90,.64,.72),(-.80,.28,1.),(-.56,-.43,1.65)]:
            part(rgb(c,f),(a,38+lo*r),(b,38+lo*r),(b,38+hi*r),(a,38+hi*r))
    for i in range(8):
        line(rgb(accent,1,64),.88,rp(-43+2*i,28),rp(-43+2*i,45))
    band(bez(rp(-12,21),rp(-76,-5),rp(-45,55)),(169,197,201),1.5)
    for r,c in [(23,(19,36,44)),(21,(150,191,198)),(18,(43,66,83)),(12,(20,36,57)),(9,rgb(accent,1.2)),(6,(181,216,211))]:
        oval(c,*rp(6,42),r,r)
    holes=[0,10,6,4][rig]
    for k in range(holes):
        a=k*2*m.pi/holes
        oval((15,30,41),*rp(6+14*m.cos(a),42+14*m.sin(a)),2.4,2.4)
    band([rp(6,42),rp(24,48),rp(37,35)],(185,210,217),4)
    for u,v in [(37,35),(6,42)]:
        oval((24,44,54),*rp(u,v),5,5)
        oval((197,239,234),*rp(u-1,v-1),2,2)
    if rig==1:band([rp(32,30),rp(45,43)],(27,41,55),10)
    elif rig==2:
        oval(dark,*rp(37,35),10,9)
        oval(honey,*rp(37,35),7,7)
        for k in range(holes):
            a=k*2*m.pi/holes
            line(honey,2,rp(6,42),rp(6+19*m.cos(a),42+19*m.sin(a)))
    else:
        band([rp(26,24),rp(50,46)],(49,43,89),13)
        band([rp(29,27),rp(47,43)],accent,7)
        band([rp(-14,43),rp(4,40),rp(20,21)],(190,193,231),4)
        oval(accent,*rp(-14,43),5,5)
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
pack(canvas,1550,860,200,180,940,300)
layer()

# Inland support, grip and winder are independently selectable.
ink=(24,39,43)
brass=(208,156,76)
accent=[(54,140,133),(20,183,174),(171,99,41),(179,47,34)][rig]
frame=[(61,81,82),(145,124,65),(47,70,89),(48,53,87)][rig]
joint=[(114,133,129),(170,175,85),(224,124,58),(103,242,216)][rig]
# Telescopic pole support. One pivot and a short cradle below the handle.
x,z=rod(.54)
ax,ay=1708,992
bx,by=rod(.929)
oval((17,22,24,155),ax+12,1059,19,4)
if rig==2:
    for dx,dy in [(2,-24),(-50,0),(48,7)]:
        oval((17,22,24,155),ax+dx,1059+dy,14,3)
        band([(ax,ay),(ax+dx,1059+dy)],frame,9)
        band([(ax+dx*.75,ay+(67+dy)*.75),(ax+dx,1059+dy)],ink,11)
elif rig==3:
    for sign in (-1,1):
        band([(ax+sign*29,1062),(ax+sign*22,1023),(ax,ay)],frame,8)
        band([(ax+sign*22,1023),(ax+sign*15,1013)],joint,6)
else:band([(ax+12,1060),(ax,ay)],frame,10)
for px,py,w0 in [(1709,1060,6),(1721,1061,8),(1730,1057,4),(1714,1066,3)]:
    oval((48,52,47),px,py,w0,w0*.53)
    oval((109,102,84),px,py-1,w0*.93,w0*.39)
    line((166,155,126),1,(px-w0*.55,py-2),(px,py-3))
band([(ax-4,ay+25),(ax+15,ay+23)],brass,6)
band([(x,z+17),(ax,ay),(bx,by+20)],frame,8 if rig!=2 else 12)
for t in ([.12,.31,.5,.69,.88] if rig==1 else [.33,.638,.845]):
    px=x+(ax-x)*t;py=z+17+(ay-z-17)*t
    band([(px-4,py-2),(px+6,py+3)],joint,13)
    line(brass,1.7,(px-1,py-6),(px-6,py+4))
band([(x,z+17),(x+13,z-10)],ink,5)
band([(ax,ay),(ax+20,ay-16)],ink,6)
for r,c in [(15,ink),(12,joint),(8,ink),(4,brass)]:oval(c,ax,ay,r,r)
band([(bx-15,by-6),(bx-11,by+14),(bx,by+18),(bx+11,by+10),(bx+14,by-7)],ink,7)

band([(x,z+17),(x-10,z-8)],ink,4.7)
oval(joint,x-10,z-8,3,3)
band([(bx-15,by-6),(bx-11,by+14),(bx,by+18)],frame,6)
pack(canvas,1320,760,460,320,720,480)
layer()
# Fine tip, no guides, no reel or reel seat.
for i in range(170):
    a,b=.949*i/170,.949*(i+1)/170
    tube(a,b,radius(a)*.94,radius(b)*.94,[(40,63,73),(27,51,62),(164,100,51),(135,43,31)][rig])
for a in [.168,.38,.591,.786,.883]:
    r=radius(a)+.47
    tube(a,a+.011,r,r,ink)
    tube(a,a+.002,r+.14,r+.14,brass)
    tube(a+.003,a+.008,r,r,accent)
    tube(a+.009,a+.01,r,r,brass)
for j in range(88):
    a=.878+.070*j/88
    r=10+2*m.sin(j/88*3.14)
    tube(a,a+.00085,r,r,[(35,63,66),(21,39,54),(148,92,51),(73,45,43)][rig])
    tube(a,a+.00021,r+.17,r+.17,rgb(accent,1.08,14))
for t in [.878,.883,.886,.933,.937]:
    tube(t,t+.0014,11.5,11.5,brass if t!=.902 else accent)

tube(.948,.951,12,12,ink)
oval(ink,*rod(.951),4,10)
oval(brass,*rod(.951),2,6)
line((135,38,26),2.1,rod(.016),rod(0),(1219,748))
oval((124,52,31),1219,748,1.5,1.5)
pack(canvas,1200,600,720,480,0,480)
layer()
accent=[(54,140,133),(33,194,187),(228,143,44),(147,112,208)][rig]
# EVA rig winder with pin, wound line, elastic and pull tab.
cx,cy=1614,1000
oval((17,22,24,155),cx+2,cy+18,46,14)
for j in range(15):
    oval([ink,accent,ink,accent,ink,(168,167,134),ink,(171,182,155),ink,(148,178,165),ink,accent,accent,accent,(57,81,81)][j],
         cx,cy+15-j,43 if j<4 or j>10 else 40,14.2)
for r,c in [(41,accent),(38,(192,191,155)),(36,ink),(31,(58,72,68)),(27,(35,51,54)),(17,accent),(14,ink),(11,(125,120,92)),(9,(46,46,39))]:
    oval(c,cx,cy,r,r*.33)
line((238,210,153),1.4,(cx-33,cy+6),(cx-18,cy+2),(cx+14,cy-3),(cx+35,cy-6))
oval((35,36,29),cx-27,cy+6,3.2,2)
oval((248,143,60),cx-27,cy+5,2.2,1.6)
line(ink,4,(cx+24,cy+10),(cx+31,cy+25))
line(brass,1.5,(cx+24,cy+10),(cx+31,cy+25))

if rig==1:
    for k in range(10):
        a=k*m.pi/5
        oval(accent,cx+24*m.cos(a),cy+8*m.sin(a),3.6,1.4)
elif rig==2:
    for k in range(6):
        a=k*m.pi/3
        line(brass,3,(cx+10*m.cos(a),cy+3*m.sin(a)),(cx+34*m.cos(a),cy+11*m.sin(a)))
elif rig==3:
    for dx in (-22,22):
        oval(accent,cx+dx,cy,9,5)
        oval(ink,cx+dx-3,cy-1,7,4)
pack(canvas,1554,970,120,80,720,800)
sheet.save(OUT / f"rig-{rig}.png")
