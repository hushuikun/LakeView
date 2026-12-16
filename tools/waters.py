"""Original daylight panoramas for LakeView. Pillow + NumPy, no external art.
Rows use screen coordinates. The last row encodes each column's waterline.
"""
from pathlib import Path
from PIL import Image, ImageDraw
from math import sin, cos, pi
import random
import numpy as np

OUT = Path(__file__).resolve().parents[1] / "assets"
W, H, Y = 2048, 1152, 611
S = 2
X = np.arange(W)
def color(c, f=1):
    if isinstance(c,str): c=bytes.fromhex(c)
    return tuple(min(255,max(0,int(x*f))) for x in c)
def path(points):
    return [(round(x*S),round(y*S)) for x,y in points]
def poly(c,*pts):
    d.polygon(path(pts),color(c))
def line(c,w,*pts):
    d.line(path(pts),color(c),max(1,round(w*S)),joint='curve')
def box(c,x,y,x2,y2):
    d.rectangle(path([(x,y),(x2,y2)]),color(c))
def oval(c,x,y,w,h):
    d.ellipse(path([(x-w,y-h),(x+w,y+h)]),color(c))
def rough(pairs,steps):
    y=np.interp(X,*zip(*pairs))
    for span,height in steps:
        u=np.arange(0,W+span,span)
        y+=np.interp(X,u,noise.uniform(-height,height,len(u)))
    return y
def fill(edge,c,bottom=Y+2):
    poly(c,*zip(X,edge),(W,bottom),(0,bottom))
def ridge(points,c,haze,amp=1):
    edge=rough(points,[(90,13*amp),(39,8*amp),(12,4*amp),(3,2*amp)])
    # Layered broken ridgelines with pale mist at their feet.
    field=np.zeros((Y+4,W,4),dtype=np.uint8)
    y=np.arange(Y+4)[:,None]
    depth=np.clip((y-edge)/np.maximum(80,Y-edge),0,1)
    streaks=rough([(0,0),(W,0)],[(60,.08),(14,.05),(4,.03)])
    for i,v in enumerate(color(c)):
        field[:,:,i]=np.clip(v+(color(haze)[i]-v)*depth**1.45+v*streaks*(1-depth)*.17,0,255)
    field[:,:,3]=(y>=edge)*255
    im.alpha_composite(Image.fromarray(field).resize((W*S,(Y+4)*S),Image.Resampling.BILINEAR))
def pine(x,y,h,c):
    w=h*R(.11,.23)
    line(color(c,.64),max(.7,h*.022),(x,y-h),(x,y))
    count=22 if h>160 else 10
    for j in range(count):
        a=(j+1)/(count+2)
        v=y-h*(1-a)
        width=w*a**.7
        for s in [-1,1]:
            r=width*R(.64,1.3)*s
            if h>160:
                color0=color(c,R(.79,1.24))
                tip=v+h*R(.019,.084)
                poly(color0,(x,v-h*.078),(x+r,tip),(x+r*.45,v+h*.038),(x,v+h*.04))
                for k in range(7):
                    u=R(.18,.94)
                    b=x+r*u
                    z=v+(tip-v)*u
                    poly(color(color0,R(.86,1.18)),(b,z-h*.024),(b+r*.19,z+h*R(.016,.059)),(b-r*.14,z))
                continue
            poly(color(c,R(.84,1.18)),(x,v-h*.13),(x+r,v+h*.038),(x+r*.65,v+h*.029),
                 (x+r*.81,v+h*.076),(x,v+h*.03))
def crown(x,y,h,c):
    r=h*R(.27,.53)
    line(color(c,.6),h*.054,(x,y),(x,y-h*.7))
    for k in range(21):
        u=R(-.94,.94)
        a=x+u*r
        b=y-h*(.48+.4*(k/21)-.16*u*u)+R(-.07,.07)*h
        oval(color(c,R(.73,1.10)+k*.012),a,b,r*R(.23,.53),h*R(.092,.24))
def trees(edge,start,stop,scale,swatches,conifers=.4):
    x=start
    while x<stop:
        h=scale*R(.36,1.2)
        y=edge[int(x)]
        c=color(rng.choice(swatches),R(.8,1.1))
        if R(0,1)<conifers:pine(x,y,h,c)
        else:crown(x,y,h,c)
        x+=max(1.4,h*R(.13,.38))
def roc(x,y,w,h,c):
    a=x-w*.34; b=x+w*.65
    pts=[(x-w,y),(x-w*.75,y-h*.62),(a,y-h),(b,y-h*.72),(x+w,y-h*.19),(x+w*.86,y)]
    poly(c,*pts)
    poly(color(c,.63),pts[0],pts[1],(a,y-h*.39),(x+w*.12,y))
    poly(color(c,1.41),pts[1],pts[2],pts[3],(a,y-h*.54))
    poly(color(c,.82),pts[3],pts[4],pts[5],(x+w*.48,y-h*.32))
def sand(edge,x1,x2,base,rock,step):
    profile=[(x,edge[x]) for x in range(x1,x2+1)]
    poly(base,(x1,Y-5),*profile,(x2,Y-5))
    for i in range(int((x2-x1)*1.4)):
        x=rng.randrange(x1,x2+1)
        f=R(0,1)
        y=Y+(edge[x]-Y)*f
        w=R(.5,step)*(.32+f)
        oval(color(rock,R(.6,1.7)),x,y,w,w*.26)
    for x in range(x1,x2+1,step):
        if edge[x]<Y+3:continue
        w=R(.28,1.44)*step
        roc(x,edge[x]-R(0,6),w,w*R(.23,.72),color(rock,R(.63,1.36)))
def broad():
    ridge([(0,425),(350,482),(830,453),(1200,530),(1680,448),(2048,460)],'8eaeaf','e7e2bc')
    ridge([(0,488),(300,518),(700,552),(1150,508),(1350,550),(1710,510),(2048,461)],'638b94','b1cbc0',.63)
    # Sunlit waterfront towers behind a long cable-stayed bridge.
    for layer in range(2):
        for j in range(155):
            x=rng.randrange(W)
            h=(14+107*np.exp(-((x-1450)/218)**2)+42*np.exp(-((x-390)/197)**2))*R(.37,1.14)/(1+layer*.9)
            w=R(9,33)
            y=603-h
            c=color(['88a4a9','527784'][layer],R(.88,1.14))
            box(c,x,y,x+w,Y)
            box(color(c,.77),x+w*.66,y,x+w,Y)
            box(color(c,1.25),x,y,x+w*.66,y+1)
            if j%4==0:box(c,x+w*.3,y-5,x+w*.72,y)
            for k in range(2,int(h)-6,5):
                line(color(c,.87),.74,(x,y+k),(x+w*.61,y+k))
                if R(0,1)<.17:box('ffad52',x+2,y+k,x+4,y+k+1)
    for x,h in [(1388,169),(1454,199),(1494,134)]:
        y=605-h
        poly('7498aa',(x-19,607),(x-10,y),(x+10,y+7),(x+21,607))
        poly('b6cfd3',(x-19,607),(x-10,y),(x-4,y+2),(x-7,607))
        for k in range(12,h-8,5):
            line('95b1bb',1,(x-10,y+k),(x+10,y+k))
            for u in [-5,0,5,10]:
                if R(0,1)<.31:
                    box(rng.choice(['ffae56','ffcb7c','f59848']),x+u,y+k,x+u+2,y+k+1.5)
        line('607f8d',1.3,(x-1,y+3),(x-1,y-21))
    edge=rough([(0,595),(650,607),(1270,599),(2048,594)],[(34,4),(6,2)])
    fill(edge,'3b6663')
    trees(edge,0,2047,12,['467467','53705a'],.18)
    # Tall pylons, two receding planes of stays, piers and deck lighting.
    for x in list(range(31,622,108))+list(range(1298,2050,106)):
        box('395761',x-5,553,x+5,Y)
        box('a1ac9c',x-5,553,x-1,Y)
        box('354e58',x-10,603,x+10,Y)
    for x in (679,1238):
        for side in (-1,1):
            for j in range(1,18):
                a=x+side*7
                b=x+side*(16+j*15.35)
                line('a5b0a7',1.35,(a,448-j*4.1),(b,548))
                line('546f77',.7,(a+2,448-j*4.1),(b+2,548))
            a=x+side*6
            poly('405a65',(a-4,371),(a+4,371),(x+side*21+6,607),(x+side*21-6,607))
            line('c5c5af',3,(a-2,373),(x+side*21-3,600))
            oval('ff9230',a,370,1.5,1.5)
        for y in [414,488,571]:box('526874',x-14,y,x+14,y+5)
        box('314f58',x-32,601,x+32,Y+1)
    box('374d59',0,548,W,557)
    box('9c7961',0,548,W,551)
    line('f4dfb9',1,(0,548),(W,548))
    for x in range(10,W,37):
        line('354e59',1,(x,547),(x,537),(x+3,537))
        oval('ffad52',x+3,537,1.3,.86)
    # Thin shoals anchor the two ends of the bridge.
    for left,right,points in [(0,440,[(0,560),(240,574),(440,611)]),(1650,2047,[(1650,611),(1880,584),(2047,556)])]:
        edge=rough(points,[(23,2),(4,1)])
        poly('274d49',(left,613),*[(x,edge[x]) for x in range(left,right+1)],(right,613))
        trees(edge,left+6,right-6,26,['23554b','54714a'])
    return np.full(W,Y)
def stream():
    ridge([(0,234),(290,298),(510,253),(812,385),(1100,363),(1670,214),(2048,246)],'73929a','c5d9c5',1.55)
    ridge([(0,235),(410,360),(780,446),(1150,370),(1490,468),(2048,258)],'4e7882','afc4a6',1.18)
    ridge([(0,387),(530,403),(954,528),(1250,499),(1810,330),(2048,389)],'356362','7fa68c')
    for z in range(2):
        edge=rough([(0,403+z*51),(430,490+z*41),(940,575+z*22),(1350,543+z*29),(1900,389+z*79),(2048,401+z*37)],[(54,15),(13,4)])
        fill(edge,['3f6961','34534a'][z])
        trees(edge,0,W-1,42+z*33,[['477265','416a60'],['2c5849','486d49']][z],.82)
    # Masonry arch and its narrow parapet. Leave the arch open onto the valley.
    def arch(x,depth=0):
        return 614-depth-92*max(0,1-((x-958)/218)**2)**.5
    def walk(x):return 494+72*((x-958)/465)**2
    xs=list(range(495,1422,2))
    poly('374546',*[(x,walk(x)) for x in xs],*[(x,arch(x)+9) for x in xs[::-1]])
    poly('938a71',*[(x,walk(x)) for x in xs],*[(x,arch(x)) for x in xs[::-1]])
    for y in range(502,610,7):
        for x in range(501+y%13,1422,16):
            if walk(x)+2<y<arch(x,12):
                box(color('988f79',R(.81,1.08)),x-7,y-3,x+7,y+3)
    for a in np.linspace(0,pi,63):
        def point(t,k):return 958+(218+k)*cos(t),615-(92+k)*sin(t)
        poly(color('afa688',R(.76,1.2)),point(a,0),point(a+.047,0),point(a+.047,13),point(a,13))
    for x in range(502,1420,27):
        y=walk(x)
        box('746e60',x-2,y-15,x+2,y+1)
        box('b7aa86',x-2.5,y-16,x+2.5,y-14)
    for off,c,w in [(0,'4e524a',5),(-3,'d4bc8c',2),(-12,'7e7257',2)]:
        line(c,w,*[(x,walk(x)+off) for x in xs])
    wet=rough([(0,737),(205,698),(310,667),(531,653),(635,623),(798,611),
               (1152,611),(1390,624),(1555,646),(1730,665),(1887,714),(2047,775)],[(63,3),(9,1.1)])
    wet=np.maximum(Y,wet)
    wet[798:1154]=Y
    for l,r,points in [(0,797,[(0,410),(204,505),(508,553),(730,587),(797,610)]),
                       (1154,2047,[(1154,609),(1274,579),(1581,548),(1863,473),(2047,394)])]:
        edge=rough(points,[(51,10),(10,3)])
        poly('355844',(l,615),*[(x,edge[x]) for x in range(l,r+1)],(r,615))
        sand(wet,l,r,'948963','726f5c',13)
        trees(edge,l+33,r-45,105,['284933','3c643f','698142'],.6)
        trees(edge*.44+wet*.56,l+22,r-32,73,['284e3b','527036','889442'],.28)
        trees(wet-8,l+1,r-46,26,['486434','92a54a','567137'],.04)
    for x,h in [(57,367),(173,294),(275,233),(374,184),(1736,254),(1860,335),(1987,423)]:
        pine(x,wet[x]-38,h,'193d37')
    return wet
def coast():
    # Low islands leave the middle of the horizon completely open.
    for a,b,h,c in [(1240,1690,50,'7fa2af'),(1490,2050,103,'678998'),(124,728,59,'7e9da6'),(955,1148,15,'9aacb3')]:
        edge=rough([(a,Y+3),(a+(b-a)*.22,Y-h*.44),(a+(b-a)*.39,Y-h),(a+(b-a)*.64,Y-h*.6),(b,Y+3)],[(30,h*.09),(6,2)])
        poly(c,(a,Y+2),*[(x,edge[x]) for x in range(a,min(W,b))],(b,Y+2))
    wet=np.full(W,Y,dtype=float)
    for a,b,points in [(0,617,[(0,427),(110,436),(221,481),(349,488),(460,522),(498,558),(617,610)]),
                      (1642,2047,[(1642,610),(1739,580),(1783,540),(1843,575),(1977,532),(2047,522)])]:
        edge=rough(points,[(38,7),(12,3),(3,1.6)])
        cliff=rough([(a,16 if not a else 0),(b,0 if not a else 12)],[(31,1.8)])
        wet[a:b+1]+=np.maximum(0,cliff[a:b+1])
        poly('354955',(a,628),*[(x,edge[x]) for x in range(a,b+1)],(b,628))
        for j in range(2):
            for x in range(a,b-8,9):
                h=max(0,wet[x]-edge[x])
                y=wet[x]-h*R(.55,.95)/(1+j)
                v=R(.68,1.44)
                w=R(7,38)
                u=R(-.12,.27)*h
                poly(color('56626a',v),(x,y+5),(x+w*.41,y-7),(x+w,y),(x+w+u,wet[x]),(x+u,wet[x]))
                poly(color('344653',v),(x+w*.41,y-7),(x+w,y),(x+w+u,wet[x]),(x+w*.46+u,wet[x]-h*.14))
                line(color('939489',v),1.4,(x,y+4),(x+w*.41,y-7))
        for x in range(a,b-3,3):
            if edge[x]<Y-22:
                oval(color('526645',R(.72,1.36)),x,edge[x]+4,6,R(4,14))
                oval(color('839152',R(.8,1.36)),x,edge[x],6,R(2,6))
        for x in range(a,b,11):roc(x,wet[x],R(8,24),R(4,21),color('364a53',R(.8,1.4)))
    # Whitewashed keeper's cottage and a tapered striped light.
    box('e0d3af',238,447,305,477)
    poly('734637',(226,450),(245,431),(289,431),(310,450))
    box('375363',252,454,261,464)
    for h in range(120):
        f=h/120
        r=21-10*f
        y=483-h
        c='b14c35' if 50<h<75 else 'f4ead2'
        line(c,1,(334-r,y),(334+r,y))
        line(color(c,.62),1,(334+r*.18,y),(334+r,y))
        line(color(c,.84),1,(334-r*.28,y),(334+r*.18,y))
    for y in [389,437,465]:box('375363',331,y,335,y+7)
    box('293f48',316,359,352,365)
    box('ffb146',324,339,344,358)
    for x in [323,330,340,345]:line('273c45',1.8,(x,339),(x,358))
    poly('713e34',(317,339),(334,326),(351,339))
    line('203e42',1.5,(334,328),(334,314))
    line('263e45',1.4,(316,359),(316,352),(352,352),(352,359))
    for x in range(311,369,4):oval('5a703e',x,483+R(-4,4),5,5)
    for x,y,w,h in [(644,616,32,19),(728,613,17,9),(1610,615,26,13),(1537,614,13,8)]:
        roc(x,y,w,h,'415765')
        wet[x-w:x+w+1]=y
    return wet

for name,paint,seed in [('estuary',broad,703),('stream',stream,721),('coast',coast,751)]:
    rng=random.Random(seed)
    R=rng.uniform
    noise=np.random.default_rng(seed)
    im=Image.new('RGBA',(W*S,H*S))
    d=ImageDraw.Draw(im)
    wet=paint()
    data=np.array(im.resize((W,H),Image.Resampling.LANCZOS))
    grain=noise.normal(0,2,(H,W,1))
    data[:,:,:3]=np.where(data[:,:,3:]>0,np.clip(data[:,:,:3]+grain,0,255),0)
    data[-1,:,0]=np.round(np.clip(wet-Y,0,255))
    data[-1,:,3]=255
    Image.fromarray(data).save(OUT/(name+'.png'))
    print(name,wet.min(),wet.max())
