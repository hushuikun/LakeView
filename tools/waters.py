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
def hardwood(x,y,h,c,r):
    # Forked limbs carry staggered sprays of leaves, with gaps between limbs.
    u=r.uniform
    lean=u(-.13,.13)*h
    bark=color(c,.48)
    trunk=(x+lean*.4,y-h*.33)
    line(bark,h*.043,(x,y),trunk,(x+lean,y-h*.78))
    line(color(c,.84),h*.009,(x-h*.014,y),trunk)
    sprays=[]
    detailed=h>=55 or name=="stream"
    limbs=10 if detailed else 6
    for j in range(limbs):
        t=j/limbs
        side=(-1)**j
        a=x+lean+side*h*u(.16,.39)*(1-t*t)
        b=y-h*(.44+.5*t+u(-.058,.055))
        fork=(x+lean*.7+(a-x)*.53,b+h*.14)
        line(bark,h*.016,(x+lean*.6,y-h*(.25+.43*t)),fork,(a,b))
        for k in range(4):
            px=a+u(-.11,.11)*h
            py=b+u(-.09,.07)*h
            line(bark,h*.007,fork,(px,py))
            sprays.append((px,py,h*u(.07,.155),u(.62,.93)+.16*t))
    for a,b,w,shade in sprays:
        for j in range(12 if detailed else 6):
            dx=u(-1,1)
            dy=u(-1,1)*max(0,1-dx*dx)**.5
            px,py=a+w*dx,b+w*dy*.76
            size=w*u(.23,.63)
            tone=shade-.14*dx-.21*dy+u(-.06,.08)
            pts=[]
            for k in range(13):
                radius=size*u(.53,1.24)
                pts.append((px+radius*cos(k*.483),py+radius*.76*sin(k*.483)))
            poly(color(c,tone),*pts)
            for k in range(5 if detailed else 2):
                lx,ly=px+size*u(-1,.62),py-size*u(.03,1)
                v=size*u(.13,.48)
                poly(color(c,tone*u(1.05,1.42)),(lx-v,ly),(lx,ly-v*.84),(lx+v,ly-v*.3),(lx,ly+v*.4))

def trees(edge,start,stop,scale,swatches,conifers=.4):
    x=start
    while x<stop:
        h=scale*R(.36,1.2)
        y=edge[int(x)]
        c=color(rng.choice(swatches),R(.8,1.1))
        if R(0,1)<conifers:pine(x,y,h,c)
        elif (scale>=45 and name=='stream') or (scale>=30 and name=='estuary'):
            hardwood(x,y,h,c,random.Random(int(x*153+y)))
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
def pylons():
    for x in (1325,1928):
        k=bridge_scale(x)
        yield x,k,round(606+51*k)

def bridge_scale(x):
    return .24+.00168*(x-946)

def broad():
    ridge([(0,425),(350,482),(830,453),(1200,530),(1680,448),(2048,460)],'8eaeaf','e7e2bc')
    ridge([(0,488),(300,518),(700,552),(1150,508),(1350,550),(1710,510),(2048,461)],'638b94','b1cbc0',.63)
    # Sunlit waterfront towers behind a long cable-stayed bridge.
    for layer in range(2):
        for j in range(155):
            x=rng.randrange(300,1550)
            h=(14+107*np.exp(-((x-785)/218)**2)+42*np.exp(-((x-390)/197)**2))*R(.37,1.14)/(1+layer*.9)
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
    # Setbacks, glass fins and staggered roof lights on the waterfront.
    city=random.Random(1975)
    for x,h,w in [(485,58,30),(582,83,32),(646,111,26),(730,83,29),(858,97,35),(916,76,26),(995,52,38)]:
        top=607-h
        glass=city.choice(['60818c','819aa2','536e80'])
        for inset,dy in [(7,-12),(4,-5),(0,0)]:
            box(glass,x+inset,top+dy,x+w-inset,607)
            line('bdc9bc',1,(x+inset,top+dy),(x+w-inset,top+dy))
        box(color(glass,.78),x+w*.71,top+1,x+w,607)
        for j in range(2,w-1,5):
            line(color(glass,1.32),.9,(x+j,top+2),(x+j,605))
            for y in range(top+4,602,6):
                if city.random()<.23:box(city.choice(['ffd794','ffc070','f5ac5b']),x+j,y,x+j+2,y+1)
    for x,h in [(697,169),(765,199),(814,134)]:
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
    # The deck and tower bases converge at the same vanishing point.
    wet=np.full(W,Y,dtype=float)
    def deck(x):return 606-61*bridge_scale(x)
    for x in [951,985,1034,1100,1190]:
        k=bridge_scale(x)
        y=deck(x)
        box('395761',x-6*k,y,x+6*k,Y)
        box('a1ac9c',x-6*k,y,x-2*k,Y)
        box('354e58',x-11*k,604,x+11*k,Y)
    for x,k,base in pylons():
        y=deck(x)
        # Water between the pylon legs is below the panorama's horizon.
        box('638589',x-34*k,Y,x+34*k,base)
        for j in range(16):
            u=R(-33,18)*k
            v=R(Y,base)
            line(color('73989a',R(.77,1.14)),1,(x+u,v),(x+u+11*k,v))
        for side in (-1,1):
            span=193 if x==1325 and side>0 else 410 if x==1928 and side<0 else 208*k
            for j in range(1,19):
                a=x+side*6*k
                b=x+side*(18*k+(span-18*k)*j/18)
                line('b8c4bb',1.45*k,(a,y-(94+j*5)*k),(b,deck(b)))
                line('506972',.74*k,(a+k,y-(94+j*5)*k),(b+k,deck(b)))
            a=x+side*6*k
            b=x+side*22*k
            top=y-191*k
            poly('385464',(a-4*k,top),(a+4*k,top),(b+7*k,base),(b-7*k,base))
            line('d3cfb6',3*k,(a-2*k,top),(b-4*k,base-6*k))
            oval('ff9230',a,top-1,1.6*k,1.4*k)
        for off,width in [(-144,10),(-60,14),(32,20)]:
            box('526874',x-width*k,y+off*k,x+width*k,y+(off+5)*k)
        # Leave the channel between tower legs open. Pier caps are
        # composited in the bank layer over the moving water.
        wet[round(x-34*k):round(x+34*k)]=base
        wet[round(x-14*k):round(x+14*k)]=Y

    for off,c in [(10,'314856'),(4,'9b7155'),(1,'e8cf9e')]:
        poly(c,(946,deck(946)),(W,deck(W)),(W,deck(W)+off*bridge_scale(W)),(946,deck(946)+off*bridge_scale(946)))
    x=946
    while x<W:
        k=bridge_scale(x)
        y=deck(x)
        line('354e59',1.35*k,(x,y),(x,y-10*k),(x+3*k,y-10*k))
        oval('ffad52',x+3*k,y-10*k,1.55*k,k)
        x+=39*k
    # Side view along an uninterrupted opposite bank.
    edge=rough([(0,495),(166,538),(405,595),(587,609)],[(32,6),(6,2)])
    poly('375e4a',(0,611),*zip(X[:587],edge[:587]),(587,611))
    for x in range(0,580,2):
        y=608+2*sin(.048*x)
        oval(color('758268',R(.62,1.19)),x,y,4,R(1,3))
    for i in range(4):
        trees(edge+(609-edge)*(.23*i),0,556-41*i,47-5*i,['345548','486e4b','647a4d'],.22)
    # Break up the grassy slope down to the shingle waterline.
    for x in range(0,527,2):
        depth=max(2,37-.072*x+6*sin(.033*x))
        for j in range(11):
            y=606-R(0,depth)
            oval(color('687746',R(.58,1.19)),x,y,R(1,5),R(.7,2.8))
        if x%8==0:
            hardwood(x,607-R(0,depth*.49),R(.45,1.35)*depth,
                     color(rng.choice(['305340','56683a','496137'])),rng)
    trees(np.full(W,611),820,985,22,['385b48','6c8149'])
    return wet
def stream():
    # Three ridges open into the head of the valley, beyond the bridge.
    ridge([(0,257),(368,395),(695,226),(827,272),(1054,140),(1480,365),
           (1770,245),(W,308)],'87a5af','e5e7d4',1.66)
    ridge([(0,336),(430,452),(900,318),(1125,400),(1390,352),(W,142)],
          '5c8589','c5dac6',1.18)
    ridge([(0,394),(490,512),(941,392),(1330,535),(1910,303),(W,309)],
          '416965','94b098')
    distant=rough([(0,482),(425,548),(920,452),(1310,533),(W,378)],[(35,9),(8,3)])
    fill(distant,'557968')
    trees(distant,0,W-1,36,['406957','5a8066'],.83)
    # Overlapping wooded points conceal the upstream turn. The signed
    # waterline below lets the renderer animate all the way into the arch.
    for y in range(515,615):
        line(color('527169',1.06-(y-515)*.002),1,(188,y),(646,y))
    for points,base,leaf in [
        ([(202,579),(340,536),(430,550),(540,555),(620,573)],'53746a','698357'),
        ([(187,602),(228,565),(332,563),(441,575),(486,577)],'3e614f','5f8043'),
        ([(453,566),(536,558),(582,553),(644,571)],'3b5c47','527137')]:
        edge=rough(points,[(17,2.4),(4,.8)])
        lo,hi=points[0][0],points[-1][0]
        poly(base,(lo,502),*zip(X[lo:hi],edge[lo:hi]),(hi,502))
        trees(edge-5,lo,hi,31,[base,leaf],.71)
        for x in range(lo,hi,3):
            oval(color(leaf,R(.73,1.19)),x,edge[x]-4,4,R(2,7))
            line(color('96a583',R(.61,1.1)),.85,(x,edge[x]),(x+4,edge[x]))
    wet=rough([(0,752),(119,699),(208,619),(228,611),(582,611),(700,651),
               (880,694),(1040,711),(1350,676),(1570,663),(1810,698),(2047,682)],
              [(46,3.5),(7,1.75)])
    wet=np.maximum(Y,wet)
    # A low wooded spur divides two visible stretches of the same river.
    # Behind it the water enters from the left under the arch.
    inlet=rough([(220,611),(290,593),(378,587),(425,581),(453,572),
                 (454,546),(506,553),(535,569),(558,598),(592,611)],[(12,.81),(4,.42)])
    wet[220:593]=inlet[220:593]
    gravel=random.Random(812)
    for x in range(209,600):
        y=wet[x]
        left=x<454
        top=y-(8+max(0,450-x)*.115 if left else 12)
        line('365443' if left else '52736a',2,(x,top-3 if left else 512),(x,y))
        line(color('857c62',gravel.uniform(.8,1.12)),2,(x,y-4),(x,y-1))
        if x%3==0:
            for j in range(4):
                oval(color('536d37' if left else '587959',gravel.uniform(.65,1.25)),x,
                     gravel.uniform(top,y-5),gravel.uniform(2,6),gravel.uniform(2,6))
            oval(color('a59776',gravel.uniform(.61,1.25)),x,y-2,gravel.uniform(1,5),gravel.uniform(.5,2))
    # Distant treeline continues behind both spans without a vertical seam.
    for x in range(284,546,2):
        base=np.interp(x,[275,307,342,391,453,506,545],[559,543,536,538,546,553,580])
        for j in range(6):
            oval(color('496852',gravel.uniform(.71,1.28)),x,base-gravel.uniform(4,38),
                 gravel.uniform(2,7),gravel.uniform(4,10))
        line(color('a8ab89',gravel.uniform(.64,.98)),1,(x,base-1),(x+3,base-1))
    for x in range(310,540,9):
        base=np.interp(x,[307,342,391,453,506,545],[543,536,538,546,553,580])
        hardwood(x,base-1,gravel.uniform(14,31),color('496953'),random.Random(2*x))
    for x in range(290,448,6):
        h=(450-x)*.105+6
        hardwood(x,wet[x]-3,h,color('526738'),random.Random(x))
    for x in range(250,406,7):
        pine(x,wet[x]-8,R(17,46)*(415-x)/135+12,'2d513d')
    # Alternating wooded headlands and open shingle. Keep the exit on
    # the right clear, with no continuous wall of trees across the water.
    for l,r,points in [(0,222,[(0,405),(129,535),(222,608)]),
                       (582,W-1,[(582,602),(722,548),(983,554),(1250,587),
                                 (1467,577),(1765,429),(W,524)])]:
        edge=rough(points,[(41,11),(9,4)])
        edge=np.minimum(edge,wet-3)
        mid=edge+(wet-edge)*(.53+.17*np.sin(X*.012))
        poly('8c8668',*zip(X[l:r+1],edge[l:r+1]),*zip(X[l:r+1][::-1],wet[l:r+1][::-1]))
        sand(wet,l,r,'aa9a78','797666',10)
        poly('536334',*zip(X[l:r+1],edge[l:r+1]),*zip(X[l:r+1][::-1],mid[l:r+1][::-1]))
        for x in range(l,r,3):
            h=wet[x]-mid[x]
            y=mid[x]+R(0,1)*h
            w=R(1,7)
            oval(color('96896e',R(.58,1.4)),x,y,w,w*.32)
            if h>18 and rng.random()<.085:
                roc(x,y,R(9,25),R(4,14),color('706957',R(.67,1.24)))
            if h>12:
                oval(color('718043',R(.71,1.22)),x,mid[x],5,R(2,9))
    # Open meadow between the stands of trees, with low scrub following
    # the slope instead of a straight hedge at the waterline.
    for x in range(720,2048,3):
        for _ in range(4):
            y=R(edge[x],mid[x])
            oval(color('708340',R(.68,1.25)),x,y,R(1,7),R(.4,2.3))
    for l,r in [(963,1110),(1270,1360),(1430,1505),(1882,2047)]:
        trees(mid-3,l,r,29,['476134','637934','8b9545'],.11)
    for l,r,h in [(0,182,140),(637,855,77),(818,1100,104),(1180,1290,49),
                  (1509,1695,111),(1662,1924,178),(1902,2047,104)]:
        trees(edge if l else wet-139,l,r,h,['294e40','436b49','668243'],.72)
        trees(wet-48,l,r,h*.39,['37563a','607739','798e46'],.23)
    for x,h in [(1690,171),(1842,198),(1998,137),(2040,196)]:
        hardwood(x,edge[x]+11,h,color('44603a'),random.Random(x))
    for x,h in [(768,149),(827,227),(921,187),(1613,194),(1781,308),(1949,221)]:
        pine(x,wet[x]-67,h,'21483e')
    # A complete single span, including both springings and the soffit.
    def arch(x):
        return 629-.029*(x-197)-123*max(0,1-((x-399)/211)**2)**.5
    def walk(x):return 454+.00055*(x-421)**2-.035*(x-421)
    xs=list(range(48,777,2))
    for offset,c in [(14,'394942'),(0,'908570')]:
        poly(c,*[(x,walk(x)) for x in xs],*[(x,arch(x)+offset) for x in xs[::-1]])
    for y in range(461,621,8):
        for x in range(54+y%15,770,18):
            if walk(x)+4<y<arch(x)-16:
                box(color('a3987f',R(.75,1.13)),x-8.4,y-3.6,x+8.4,y+3.6)
    def point(t,k):
        x=399+(211+k)*cos(t)
        return x,629-.029*(x-197)-(123+k)*sin(t)
    for a in np.linspace(0,pi,49,endpoint=False):
        poly(color('c2b18b',R(.76,1.12)),point(a,0),point(a+.061,0),point(a+.061,15),point(a,15))
    for x in range(52,767,26):
        y=walk(x)
        box('6f6856',x-2,y-15,x+2,y+1)
        box('c9b88e',x-3,y-16,x+3,y-14)
    for off,c,w in [(0,'494c42',5),(-3,'e4cc9a',2),(-12,'776545',2)]:
        line(c,w,*[(x,walk(x)+off) for x in xs])
    for x in list(range(104,209,6))+list(range(600,743,6)):
        roc(x,wet[x],R(5,18),R(6,18),color('726956',R(.8,1.2)))
    for l,r in [(1,174),(630,826)]:
        trees(wet-60,l,r,111,['2e5141','486937','687a3d'],.53)
        trees(wet-16,l,r,48,['4e6232','748639'],.11)
    for x,h in [(17,354),(88,245),(161,159)]:
        pine(x,wet[x]-45,h,'173d35')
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

def riverstone(x,y,w,h,tone,wet=False):
    # Bake a rounded, eroded height field into the atlas. Keep the
    # silhouette, light, fissures and water stain in the same coordinates.
    L,T=round((x-w*1.55)*S),round((y-h*1.34)*S)
    yy,xx=np.mgrid[:round(h*1.94*S),:round(w*3.1*S)]
    u=(xx+L-x*S)/(w*S)
    v=(yy+T-y*S)/(h*S)
    def grain(n):
        a=noise.uniform(-1,1,(n,n*2)).astype('float32')
        return np.asarray(Image.fromarray(a).resize((u.shape[1],u.shape[0]),Image.Resampling.BICUBIC))
    coarse,medium,fine=grain(4),grain(11),grain(31)
    fleck=noise.normal(0,1,u.shape)
    lean=R(-.26,.26)
    a=u+lean*(v+.36)+.08*coarse
    b=v+.24+.11*u*lean+.047*coarse
    radius=abs(a)**R(2.0,3.3)+abs(b/.72)**R(1.95,2.55)
    relief=1-radius+.16*coarse+.048*medium+.014*fine
    z=np.sqrt(np.maximum(0,relief))
    dy,dx=np.gradient(z)
    dx*=w*S*.64
    dy*=h*S*.68
    diffuse=np.clip((.6+.6*dx+.93*dy)/np.sqrt(1+dx*dx+dy*dy),0,1)
    stain=np.clip(1.1+v*3.9+.24*medium,0,1)
    fracture=np.abs(np.sin(4.4*a+2.8*b+R(0,6)+.33*coarse+.12*medium))
    level=.53+.8*diffuse+.16*coarse+.092*medium+.065*fine+.046*fleck
    level-=.17*np.exp(-fracture*fracture*160)*np.maximum(0,coarse+.35)
    level*=1-stain*(.42 if wet else .23)
    rgb=np.array(color(tone))*level[:,:,None]
    moss=np.clip((coarse+.35*medium-.4-.66*v)*1.7,0,1)
    rgb+=moss[:,:,None]*np.array([-7,9,-23])
    cut=.015+.044*medium+.026*fine-.1*a*a if wet else .32+.024*medium-.17*a*a
    solid=(relief>0)&(v<cut)
    shadow=np.exp(-((u-.12)/.95)**2-((v-.04)/(.24 if wet else .38))**2)
    base=np.where(solid[:,:,None],rgb,[19,45,42] if wet else [35,29,19])
    alpha=np.where(solid,255,shadow*186)
    tile=np.dstack((base,alpha)).clip(0,255).astype('uint8')
    im.alpha_composite(Image.fromarray(tile),(L,T))

# Separate sandbars can overlap open water in the same screen column.
def shoals(name):
    global im,d
    im=Image.new('RGBA',(W*S,H*S))
    d=ImageDraw.Draw(im)
    def sandbar():
        # Raised willow grove tapering into low, partly submerged gravel bars.
        lip=rough([(31,653),(175,665),(324,677),(481,669),(566,658),(727,656),(863,645)],
                  [(38,3),(8,1.25),(3,.7)])
        height=np.interp(X,[31,127,238,326,392,534,659,742,863],[0,18,34,43,28,20,13,6,0])
        for x in range(31,863):
            y=lip[x]
            for j in range(4):
                a=int(R(20,86))
                v=y+R(0,12)
                d.line(path([(x,v),(x+R(3,17),v)]),(91,113,91,a),S*2)
            line('806d50',2,(x,y-height[x]),(x,y))
        for x in range(34,861,2):
            y=lip[x]
            h=height[x]
            for j in range(1+int(h*.52)):
                u=R(0,1)
                w=R(.6,6)
                oval(color('baaa86',R(.61,1.22)*(.72+.28*u)),x,y-u*h,w,w*R(.16,.39))
            if rng.random()<.13:
                w=R(1,9)
                roc(x,y+R(-4,3),w,w*.43,color('786e5a',R(.71,1.24)))
            if h>13 and sin(x*.022)+.5*cos(x*.051)>-.69:
                for j in range(9):
                    v=y-h*R(.56,1)
                    line(rng.choice(['576b35','899044','425031','a19752']),1.3,
                         (x,v),(x+R(-6,4),v-R(4,16)))
            if rng.random()<.23:
                line('a3b7a6',.74,(x,y+3),(x+R(3,17),y+3))
        for x,h in [(148,24),(181,38),(214,54),(251,36),(267,26),(318,33),
                    (343,21),(450,23),(475,36),(499,17),(592,19)]:
            hardwood(x,lip[x]-height[x]*.68,h,color(rng.choice(['3d5937','63753b','526536'])),rng)
        for x in range(95,603,3):
            if sin(.057*x)+cos(.031*x)<.1:continue
            y=lip[x]-height[x]*R(.37,.77)
            for j in range(5):
                line(rng.choice(['506533','758639','a39854']),1,(x,y),(x+R(-4,4),y-R(3,11)))
    if name=='stream':
        # Translucent gravel streambed. The surface shader refracts
        # this layer, while the bank and exposed rocks stay anchored.
        for _ in range(7900):
            x=rng.randrange(W)
            y=rng.randrange(714,H)
            shoal=(y-839+54*sin(x*.007)+21*cos(x*.016))/213
            if shoal<=0:continue
            alpha=int(min(97,71*shoal))
            w=R(2,16)*(.5+.68*shoal)
            h=w*R(.28,.61)
            c=color(rng.choice(['867c58','a79571','638776','456257']),R(.81,1.23))
            d.ellipse(path([(x-w,y-h),(x+w,y+h)]),c+(alpha,))
            d.ellipse(path([(x-w*.76,y-h),(x+w*.42,y-h*.34)]),color(c,1.37)+(alpha,))
        # Keep the near shore below the open current. Gravel, dark
        # boulders and patches of sedge break its silhouette.
        lip=rough([(0,817),(168,894),(327,943),(415,1019),(653,1093),(853,1158)],[(62,11),(14,4),(4,2)])
        poly('71654b',(0,H),*zip(X[:853],lip[:853]),(853,H))
        for i in range(3400):
            x=rng.randrange(842)
            if lip[x]>=H:continue
            y=R(lip[x],H)
            w=R(1,9)
            oval(color('928265',R(.53,1.41)),x,y,w,w*.39)
        rocks=[]
        for _ in range(205):
            x=rng.randrange(731)
            y=lip[x]+R(-4,155)
            if y>H+5:continue
            w=R(5,19)
            rocks.append((x,y,w,w*R(.44,.88)))
        for x,y,w,h in [(37,958,68,48),(152,1014,43,28),(228,996,27,19),
                        (306,1102,74,44),(416,1073,38,23),(574,1146,47,29)]:
            rocks.append((x,y,w,h))
        for x,y,w,h in sorted(rocks,key=lambda r:r[1]):
            riverstone(x,y,w,h,rng.choice(['756c5b','676961','746e65','535959','908777']))
        for x in range(0,648,3):
            y=lip[x]+39+18*sin(.026*x)+R(-8,11)
            if sin(.031*x)<-.37:continue
            for j in range(16):
                h=R(7,62)*(1-.0009*x)
                line(rng.choice(['53642c','96a33d','35462a','78823e']),1.65,(x,y),(x+R(-.41,.41)*h,y-h))
        for x,y,w,h in [(641,832,54,30),(711,845,25,14),(1264,882,35,20),(1312,871,17,10),
                        (265,766,32,18),(969,736,13,8),(1512,751,18,9)]:
            riverstone(x,y,w,h,rng.choice(['6b6c5d','757165','636961']),True)
            for j in range(9):
                u=x+R(-1,.93)*w
                v=y+R(-2,4)
                line('b1c8af',.9,(u,v),(u+w*.17,v))
    else:
        sandbar()
        for x,k,base in pylons():
            box('344855',x-34*k,base-12*k,x+34*k,base)
            box('849188',x-34*k,base-12*k,x+34*k,base-9*k)
            box('243941',x-34*k,base-3*k,x+34*k,base)
            for i in range(60):
                a=x+R(-34,33)*k
                line(color('4e625d',R(.58,1.13)),.76,(a,base-2*k),(a,base-R(3,8)*k))
                if i%4==0:line('a1b7ac',.8,(a,base),(a+R(1,7),base))
        for x,y,k,c in [(901,699,.72,'be4a2e'),(1412,697,1,'247259')]:
            oval('334e54',x,y,10*k,2*k)
            box(c,x-6*k,y-6*k,x+6*k,y)
            line('344349',2*k,(x,y-6*k),(x,y-24*k))
            poly(c,(x-5*k,y-17*k),(x+5*k,y-17*k),(x,y-25*k))
            box('f4d78b',x-2*k,y-27*k,x+2*k,y-25*k)
    layer=im.crop((0,H*S//2,W*S,H*S)).resize((1920,540),Image.Resampling.LANCZOS)
    # Drop the left foreground out of view without moving the seat or pole.
    bank=np.asarray(Image.open(OUT/'bare.png'))
    row,col=np.indices(bank.shape[:2])
    shift=np.rint(610*np.clip(1-col/1260,0,1)**1.3).astype(int)
    moved=bank[np.maximum(0,row-shift),col]
    moved[row<shift]=0
    layer.alpha_composite(Image.fromarray(moved))
    layer.save(OUT/(name+'-bank.png'))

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
    if name=="stream":data[-1,:,2]=np.round(np.clip(Y-wet,0,255))
    if name=='stream':
        # Additional visible span behind the spur, encoded relative to row 500.
        xs=np.arange(275,455)
        start=np.interp(xs,[275,307,342,391,453],[559,543,536,538,546])
        end=np.interp(xs,[275,307,342,391,441,453],[559,553,551,555,563,572])
        data[-2,xs,0]=np.round(start-500)
        data[-2,xs,1]=np.round(end-500)
        data[-2,xs,3]=255
    data[-1,:,3]=255
    Image.fromarray(data).save(OUT/(name+'.png'))
    if name!="coast":shoals(name)
    print(name,wet.min(),wet.max())
