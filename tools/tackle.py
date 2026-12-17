"""Original tackle and bait illustrations. Four columns, 160 px per item."""
from pathlib import Path
from PIL import Image, ImageDraw
from math import cos, sin, tau
import random

OUT=Path(__file__).resolve().parents[1]/"assets"
rng=random.Random(208)
S=4
N=160
atlas=Image.new("RGBA",(N*4,N*9))
def xy(points):
    return [(round(x*S),round(y*S)) for x,y in points]
def start():
    global pic,d
    pic=Image.new("RGBA",(N*S,N*S))
    d=ImageDraw.Draw(pic)
def ring(x,y,a,b,fill,edge=None,w=1):
    d.ellipse(xy([(x-a,y-b),(x+a,y+b)]),fill,edge,round(w*S))
def path(c,w,*pts):
    d.line(xy(pts),fill=c,width=round(S*w),joint="curve")
def shape(c,*pts):
    d.polygon(xy(pts),fill=c)
def stamp(i):
    atlas.alpha_composite(pic.resize((N,N),Image.Resampling.LANCZOS),(i%4*N,i//4*N))
def blob(x,y,r,colors):
    for a,b,dx,dy,c in zip([1,.91,.75,.39],[.91,.79,.67,.21],[0,0,-.08,-.29],[0,-.06,-.12,-.39],colors):
        ring(x+r*dx,y+r*dy,a*r,b*r,c)
def point(x,y,r,t):
    return (x+cos(t)*r,y+sin(t)*r)
# Flour dough and crumbs.
start()
for x,y,r in [(58,62,40),(102,90,41),(54,111,27),(125,126,8),(95,137,5),(18,98,5)]:
    blob(x,y,r,["#8b562d","#cf955d","#f2cc8a","#fff2c3"])
    for _ in range(int(r)):
        a,b=point(x,y,r*rng.random()*.77,rng.random()*tau)
        ring(a,b,r*.036,r*.026,rng.choice(["#c48349","#ffedbf"]))
stamp(0)
# Sweetcorn kernels.
start()
for x,y in [(56,47),(100,53),(34,89),(116,99),(73,97)]:
    shape("#a05719",(x-23,y-10),(x+22,y-10),(x+13,y+28),(x-12,y+30))
    shape("#ed8e0f",(x-20,y-9),(x+21,y-9),(x+10,y+26),(x-11,y+24))
    ring(x,y-6,24,19,"#ffbf14","#b66b15",2)
    ring(x-4,y-10,17,11,"#ffdd36")
    ring(x-9,y-14,8,4,"#fff7aa")
    path("#fff09a",4,(x-14,y+4),(x-7,y+20),(x+1,y+26))
    ring(x,y+27,7,4,"#fbeac0")
stamp(1)
# Rough groundbait with broken grains and pellets.
start()
for x,y,r in [(61,65,43),(105,86,38),(54,105,31),(95,130,8),(132,124,6),(18,86,5)]:
    blob(x,y,r,["#533118","#93522c","#bb7237","#e4a359"])
    for _ in range(round(r*4)):
        a,b=point(x,y,r*rng.random()**.45,rng.random()*tau)
        ring(a,b,rng.uniform(1,4),rng.uniform(1,4),rng.choice(["#763916","#e8a05d","#d7842b","#9d5422","#ffcf66","#562e17"]))
stamp(2)
# Curled shrimp, segmented shell, legs and antennae.
start()
for k in range(3):
    path("#963820",2,(52,58+k*3),(23,48+k*7),(9,77+k*5),(18,93+k*5))
shape("#c6492c",(89,123),(54,103),(55,118),(41,122),(62,138))
for i in range(9,-1,-1):
    a=-2.09+i*.43
    x,y=point(77,84,42,a)
    r=27-1.55*i
    path("#b3482c",2,(x,y),(x-19,y+5),(x-27,y+15))
    blob(x,y,r,["#9d3523","#d95532","#fa925a","#ffdb9d"])
shape("#df6136",(12,29),(63,41),(48,66))
ring(41,48,7,7,"#31232b")
ring(39,46,2,2,"white")
for k in range(3):path("#b44820",2,(42,62),(36+k*5,83),(26+k*6,89))
stamp(3)
# Snail with spiral shell and soft foot.
start()
blob(70,78,58,["#472e25","#7b492b","#ab673a","#f9c26a"])
pts=[(70+(5+.52*k)*cos(k*.165),76+(5+.48*k)*sin(k*.165)) for k in range(96)]
path("#553329",7,*pts)
path("#efac59",3,*[(x,y-4) for x,y in pts])
ring(100,97,34,29,"#422524","#e8b265",5)
blob(111,111,25,["#723923","#bd5a2d","#e48240","#ffd3a0"])
path("#98441f",10,(110,117),(133,126),(145,117))
stamp(4)
# Bloodworms with light-catching segments.
start()
for x,y,p,q in [(53,65,38,1.3),(100,87,35,-.8),(59,105,27,.5),(88,50,26,3.7)]:
    pts=[point(x,y,p,q+i*.08) for i in range(60)]
    path("#702236",16,*pts)
    path("#de3540",11,*pts)
    path("#ff9365",3,*[(a-2,b-2) for a,b in pts])
    for i in range(1,60,4):path("#961e2b",2,point(x,y,p-6,q+i*.08),point(x,y,p+6,q+i*.08))
    ring(*pts[0],8,8,"#631f22")
stamp(5)
# A single tapered, segmented earthworm with a pale saddle.
start()
spine=[]
for pts in [((18,116),(12,22),(78,158),(91,96)),
            ((91,96),(106,27),(27,86),(52,43)),
            ((52,43),(73,9),(155,33),(134,89))]:
    for j in range(90):
        t=j/90
        weights=((1-t)**3,3*t*(1-t)**2,3*t*t*(1-t),t**3)
        spine.append(tuple(sum(w*p[k] for w,p in zip(weights,pts)) for k in [0,1]))
for shrink,offset,base,band in [(1,0,"#6c3336","#723d34"),(.82,1,"#ce695c","#f0ac83"),(.38,3,"#fc9c89","#ffe1ad")]:
    for i,(x,y) in enumerate(spine):
        saddle=211<=i<229
        r=(min(12,3+i*.19,6+(270-i)*.19)+(2 if saddle else 0))*shrink
        ring(x-offset,y-offset,r,r,band if saddle else base)
for i in range(8,len(spine)-4,5):
    if 210<=i<=230:continue
    x,y=spine[i]
    dx,dy=spine[i+1][0]-x,spine[i+1][1]-y
    scale=min(9,2+i*.19,5+(270-i)*.19)/(dx*dx+dy*dy)**.5
    path("#9f4341",1.3,(x-dy*scale,y+dx*scale),(x+dy*scale,y-dx*scale))
stamp(25)
# Split graphite handle and guides.
start()
path("#162838",9,(12,145),(145,11))
path("#4c8594",3,(10,144),(143,10))
for x,y,r in [(86,71,10),(111,46,8),(136,21,6)]:
    ring(x+11,y+10,r,r,None,"#132e39",4)
    path("#22ac9f",5,(x-5,y-4),(x+5,y+5))
for x,y,w in [(17,139,37),(64,92,13)]:
    path("#172939",23,(x,y),(x+w,y-w))
    path("#456378",7,(x-5,y-5),(x+w-5,y-w-5))
    for j in range(3,w,5):path("#294455",2,(x+j-7,y-j-7),(x+j+7,y-j+7))
    for j in [0,w]:
        path("#10948f",6,(x+j-8,y-j-8),(x+j+8,y-j+8))
        path("#62ffdc",2,(x+j-7,y-j-7),(x+j-1,y-j-1))
stamp(6)
# Quiet reel in a three-quarter view.
start()
path("#213346",14,(54,20),(100,20),(91,60),(120,88))
path("#89abb2",4,(61,16),(106,16),(98,45))
for i in range(36):
    ring(28+i,79,15,33,"#416474" if i in (0,1,33,34) else "#22a59c")
    if i%4==0:path("#86ecd9",2,(27+i,53),(27+i,104))
for x in [23,59]:
    ring(x,77,10,36,"#bbd5d3","#263a51",4)
path("#415363",4,(26,52),(20,30),(40,28),(72,47))
for r,c in [(44,"#182735"),(40,"#9ebbc0"),(35,"#47697a"),(23,"#172b3c"),(17,"#15baa9"),(10,"#cdece4")]:
    ring(88,85,r,r,c)
for k in range(10):ring(*point(88,85,29,k*tau/10),5,5,"#122633")
path("#253545",11,(88,85),(109,123),(133,112))
path("#b6d3d3",4,(88,83),(109,120),(133,110))
path("#162839",14,(126,99),(142,127))
stamp(7)
def stem(x,y,b,c,w):
    path("#142d39",w+3,(x,y),(x,b))
    path(c,w,(x,y),(x,b))
    path("#fff4c2",1.7,(x-w*.25,y),(x-w*.25,b))
# Probe with receiver housing and sonar waves.
start()
for side in [-1,1]:
    for radius in (38,54):
        path("#109689",5,*[(80+side*radius*cos(t/20),66+radius*sin(t/20)) for t in range(-13,14)])
stem(80,13,147,"#4e707d",8)
ring(80,77,27,44,"#142a3a")
ring(80,62,23,27,"#468895")
ring(80,59,18,19,"#112c35")
ring(80,59,12,12,"#73fff2")
path("#f6b740",7,(56,90),(104,90))
path("#7dcac8",4,(60,99),(100,99))
stamp(8)
# Four profiles. Tip at y=12, nominal waterline at y=140.
start()
stem(80,12,146,"#e4f3e9",10)
stem(80,12,53,"#ff3711",13)
blob(80,111,25,["#671f12","#cd3111","#ff3711","#ffbd6a"])
path("#ffd985",5,(55,109),(105,109))
stamp(12)
start()
stem(80,13,146,"#b06f24",10)
ring(80,22,11,11,"#ffc436","#7e4827",3)
for y in (35,48):path("#ffd653",6,(73,y),(87,y))
for r,c in [(38,"#562e20"),(34,"#da7717"),(31,"#ffc436")]:
    ring(80,94,r,r,c)
ring(67,79,10,6,"#fff8bc")
path("#743a14",9,(44,100),(116,100))
path("#ffe489",3,(44,99),(116,99))
ring(80,132,13,5,"#773a12")
stamp(13)
start()
stem(80,12,147,"#f8ddaf",7)
for y in [18,34,50]:stem(80,y-6,y+6,"#20ebcc",9)
for r,c in [(21,"#133a48"),(17,"#0a928a"),(13,"#20ebcc")]:
    shape(c,(80,49),(80+r,103),(80,141),(80-r,103))
shape("#9ffff2",(80,60),(69,104),(76,112))
path("#e3d691",5,(61,105),(99,105))
stamp(14)
start()
stem(80,16,145,"#723947",9)
for y in (24,49):
    ring(80,y,12,12,"#ff6cab","#893751",2)
    ring(76,y-4,4,4,"#ffefde")
for k in range(5):
    a=k*tau/5-.5*tau/2
    x,y=point(80,100,23,a)
    ring(x,y,19,19,"#ff6cab","#a12d56",3)
    ring(x-4,y-6,9,6,"#ffacd4")
ring(80,100,15,15,"#ffc048","#973e30",3)
ring(77,97,5,5,"#fff2ad")
stamp(15)
# Side profiles of the bamboo pole, tripod, glowing fork, and seat boxes.
seats=Image.open(OUT/'seats.png')
# Use the actual shoreline pieces for the silhouettes.
for model in (1,2,3):
    sheet=Image.open(OUT/f"rig-{model}.png")
    for slot in (3,4):
        start()
        left=(3+model)*400
        piece=sheet.crop((940,0,1140,290)) if slot==3 else seats.crop((left,0,left+400,400))
        if slot==4:
            # Drop the soft ground shadow from the shop thumbnail.
            piece.putalpha(piece.getchannel("A").point(lambda a:0 if a<187 else a))
        piece=piece.crop(piece.getchannel("A").point(lambda a:255 if a>90 else 0).getbbox())
        if slot==3:
            piece=piece.resize((round(piece.width*1.32),piece.height))
            if model==1:piece=piece.rotate(-32,expand=True,resample=Image.Resampling.BICUBIC)
        scale=142*S/max(piece.size)
        w,h=round(piece.width*scale),round(piece.height*scale)
        pic.alpha_composite(piece.resize((w,h),Image.Resampling.LANCZOS),((N*S-w)//2,(N*S-h)//2))
        stamp(9+slot-3 if model==1 else 16+slot-1+(model-2)*5)
# Cork and bamboo with leather binding, and a crimson float rod with a continuous cork grip.
for ember in (False,True):
    start()
    path("#38272a",10,(13,145),(146,12))
    path("#e34e2c" if ember else "#c78738",6,(12,144),(145,11))
    for x in (85,111,135):
        ring(x+10,169-x,8,8,None,"#343f42",4)
        path("#eeac51" if ember else "#295d58",6,(x-5,153-x),(x+5,163-x))
    for x0,x1 in [(13,73)]:
        path("#362638",23,(x0,158-x0),(x1,158-x1))
        path("#b47641" if ember else "#dfa551",18,(x0,158-x0),(x1,158-x1))
        for x in range(x0+2,x1,5):
            path("#93502f" if ember else "#9b6128",2,(x-7,151-x),(x+7,165-x))
        for x in (x0,x1):path("#a42924" if ember else "#234337",6,(x-9,149-x),(x+9,167-x))
    stamp(20 if ember else 11)
# Marine spinning reels and inland pole sets.
for model,(dark,paint,trim) in enumerate([
        ("#162839","#22ac9f","#96f3e1"),("#442f23","#c78738","#edb050"),("#392430","#b43e2c","#ffb855")]):
    sheet=Image.open(OUT/f"rig-{model+1}.png")
    if model>0:
        start()
        piece=sheet.crop((940,300,1140,480))
        piece=piece.crop(piece.getbbox())
        pic.alpha_composite(piece.resize((140*S,135*S),Image.Resampling.LANCZOS),(10*S,12*S))
        stamp(16 if model==1 else 21)
    start()
    shape(dark,(7,140),(139,12),(145,18),(20,153))
    path(paint,4,(14,140),(142,14))
    path("#b6462d",4,(140,16),(146,9),(154,13))
    for x in (80,107,131):
        path(dark,7,(x-5,151-x),(x+5,161-x))
        path(trim,3,(x-5,151-x),(x+5,161-x))
    path(dark,23,(14,142),(66,90))
    for x in range(14,67,4):
        path(paint,2,(x-7,149-x),(x+7,163-x))
    for x in (15,19,59,64):
        path(trim,2,(x-8,148-x),(x+8,164-x))
    stamp(26+2*model)
    start()
    accent=["#19afae","#e38f2f","#9170d0"][model]
    for j in range(24):
        c=accent if j in (1,2,3,20,21,22,23) else "#b8c8bc" if j%3 else "#45585c"
        ring(80,97-j,70 if j<5 or j>18 else 66,38,c)
    for r,c in [(68,accent),(60,"#182f39"),(54,"#39505a"),(42,"#172d33"),(23,accent),(17,"#172b33")]:
        ring(80,73,r,r*.55,c)
    for k in range(10-model*2):
        a=tau*k/(10-model*2)
        ring(80+34*cos(a),73+18*sin(a),5+model,3+model,accent)
    path("#ffe4ab",3,(23,87),(135,60))
    ring(37,84,5,4,"#ef872c")
    path("#314144",8,(112,107),(126,132))
    path("#ebb360",3,(112,107),(126,132))
    stamp(27+2*model)
for i,paint in enumerate(["#ff3711","#ffc436","#20ebcc","#ff6cab"]):
    start()
    ring(80,87,60,52,"#1a3342")
    ring(80,82,58,51,paint)
    if i==2:shape(paint,(80,9),(130,55),(30,55))
    if i==3:
        for x in (58,102):ring(x,42,23,24,paint)
    ring(57,57,15,9,"#fff4d6")
    path("#243741",13,(22,92),(65,100),(94,100),(137,92))
    path("#fff2af",4,(22,89),(65,97),(94,97),(137,89))
    stamp(32+i)
# Twin locator and violet vane.
start()
stem(80,13,147,"#486a67",9)
ring(80,85,23,37,"#1d3741")
for x in (54,106):
    ring(x,59,26,24,"#f7bd36","#193b41",6)
    ring(x-4,55,11,10,"#ffe791")
    ring(x-7,52,5,4,"white")
path("#e7af3b",6,(60,96),(100,96))
stamp(17)
start()
stem(80,14,146,"#594594",9)
for sign in [-1,1]:
    shape("#473370",(80,96),(80+sign*59,25),(80+sign*44,83),(80,110))
    shape("#a585d9",(80,96),(80+sign*53,34),(80+sign*24,74))
blob(80,84,29,["#43346d","#8252af","#ceb1ed","#fff0ff"])
stamp(22)
atlas.save(OUT/"tackle.png")
# Small enamel dish at the foot of the rod, with the selected bait.
bowls=Image.new("RGBA",(7*96,60))
for i,icon in enumerate([0,1,2,3,4,5,25]):
    start()
    ring(83,118,74,18,"#16171973")
    for y,w,c in [(100,57,"#1e2d32"),(94,64,"#5b7978"),(88,67,"#d6d1ae"),(84,68,"#2d4951"),(80,68,"#e0e2c5"),(80,61,"#29352d")]:
        ring(80,y,w,17,c)
    food=atlas.crop((icon%4*N,icon//4*N,(icon%4+1)*N,(icon//4+1)*N))
    if icon==25:
        pic.alpha_composite(food.resize((S*132,S*70)),(14*S,27*S))
    else:
        for j,x in enumerate((26,68,49)):
            pic.alpha_composite(food.resize((S*64,S*50)),(x*S,(36+j*5)*S))
    bowls.alpha_composite(pic.resize((96,96),Image.Resampling.LANCZOS).crop((0,22,96,82)),(i*96,0))
bowls.save(OUT/"bait-dishes.png")
