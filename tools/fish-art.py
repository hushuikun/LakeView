"""Original field-guide plates. Rebuild once with Pillow and NumPy."""
from PIL import Image,ImageDraw,ImageColor,ImageFilter
import sys,random,math,numpy as np
from pathlib import Path
root = Path(__file__).resolve().parents[1]
D = root / "assets"
if '--plates-only' not in sys.argv and not (root / "dist/day.png").exists():
    raise SystemExit("Generate dist/day.png first with .\\build.ps1 -Test -Gpu")
records=[r.split('|') for r in (D/'fish.txt').read_text(encoding='utf-8-sig').splitlines()]
palette="""3d5353 b9bf9c a17842
4d452d d7aa47 c05831
2c5448 96ae72 526549
162d3c 5b7480 364952
416076 bfdada 67869c
263b46 91a5a4 334d57
273f4d c5b682 af6134
164659 b2d6e1 b3b79f
2c5060 c2d7d1 526a6c
3b515c 94bcc6 d04b2d
1a5065 d28e7f ea6540
1a4c64 73c4b6 d65d46
3d3924 d3a332 937024
262c32 75796c 465051
253533 707749 424939
3d4833 d1af57 92823b
24423b 9eb265 596441
2f473e 86a791 b95c45
982e1c f98935 e2572d
353a3c b8ab76 a87e40
3a5f61 c0cac1 71846c
423b2c a39054 a27b47
4c3825 b68d44 886235
152c34 56675c 314644
324e50 9eb1ac 776657
4a3b25 ba9753 99552e
2d4635 778653 9a7031
244238 99a752 d04826
373b22 888141 52402e
674221 b7924b b26432
455973 dee8f2 d58a48
154659 4ed4be c6933d
902d31 f3ae3a a52624
14173e 277ab6 65459d""".splitlines()
S=3
W,H=320,156
def col(h):return ImageColor.getrgb('#'+h)
def mix(a,b,k):return tuple(round(v*(1-k)+w*k) for v,w in zip(a,b))
def path(p):return [(round(x*S),round(y*S)) for x,y in p]
def ln(p,c,w=1):draw.line(path(p),fill=c,width=max(1,round(w*S)),joint='curve')
def poly(p,c):draw.polygon(path(p),fill=c)
def dot(x,y,r,c,b=None):
    b=r if b is None else b
    draw.ellipse(path([(x-r,y-b),(x+r,y+b)]),fill=c)
def curve(a,b,c,n=22):
    return [tuple((1-i/n)**2*x+2*(1-i/n)*(i/n)*y+(i/n)**2*z for x,y,z in zip(a,b,c)) for i in range(n+1)]
def fin(p):
    poly(p,fincol)
    ln(p+[p[0]],dark,1.2)
    for i in range(1,len(p)-1):
        for u in np.linspace(0,1,5,endpoint=False):
            a,b=p[i:i+2]
            end=(a[0]+u*(b[0]-a[0]),a[1]+u*(b[1]-a[1]))
            ln([p[0],end],mix(fincol,light,.36) if u>0 else dark,.7)
def plate(i,shape):
    global draw,fincol,dark,light
    rng=random.Random(i+302)
    dark,body,fincol=map(col,palette[i].split())
    light=mix(body,(255,249,224),.79)
    image=Image.new('RGBA',(W*S,H*S))
    draw=ImageDraw.Draw(image)
    deep=[46,37,30,22,31,21,38,15,11,27][shape]*(.91+.045*(i%5))
    snout=[23,19,17,12,13,7,17,13,9,16][shape]
    base=253 if shape!=8 else 290
    def axis(t):
        return 80+(math.sin(t*7.7-1.1)*22+math.sin(t*12)*6 if shape==8 else
            (math.sin(t*6-1)*8 if shape==7 else (-6 if i in [8,14,15,26] else 6)*(1-t)**4+3*math.sin(t*4)))
    def x(t):return snout+t*(base-snout)
    def radius(t):
        return deep*(.19+.81*math.sin(t*math.pi)**.56)*(1.28-.59*t) if shape!=8 else deep*(1.27-t**3)
    def side(t,k):return (x(t),axis(t)+radius(t)*k)
    ts=np.linspace(0,1,120)
    upper=[side(t,-1.08) for t in ts]
    lower=[side(t,.9) for t in ts]
    # The upper and lower lips meet at a small notch. Carry the forehead
    # and chin into the body along the existing contour's tangent.
    carp=i in (1,29,30)
    bottom=carp or i in (12,20,21)
    rising=i in (4,5,7,8,9,10,13,14,15,16,26,31)
    long_jaw=shape in (5,6,8,9) or i in (8,13)
    pike=i==26
    gape=39 if pike else 31 if long_jaw else 22 if rising or shape==4 else 14
    if shape in (7,8):gape=16
    if i in (4,5,10):gape=17
    lift=-.46 if i==8 else -.28 if rising else .20 if bottom else -.025
    mx=snout+3
    my=axis(0)+lift*min(deep,24)+(5.5 if shape==8 else 0)
    lip=(mx,my)
    reach=3.7 if bottom else -3.5 if rising else .7
    thick=min(2.6,deep*.105)
    if carp:thick=3.2
    if shape in (7,8):
        thick=2
        reach=1.2
    top=(mx-2.7-min(0,reach),my-thick)
    chin=(mx-2.6+max(0,reach),my+thick)
    def profile(edge,tip,sign):
        end=16 if shape==8 else 24 if pike else 21
        a,b=edge[end],edge[end+1]
        slope=(b[1]-a[1])/(b[0]-a[0])
        dx=a[0]-tip[0]
        dy=a[1]-tip[1]
        # Shape the bridge and cheek independently. Eels need a horizontal
        # brow even when the spine bends steeply down behind the eye.
        hx=.36 if pike else .08 if shape in (4,7,8) else .19 if sign<0 else .10
        hy=.10 if pike and sign<0 else .64 if shape in (4,7,8) or sign>0 else .46
        if pike and sign>0:hx=.18
        rise=dy*hy
        if sign<0 and shape==8:rise=-9
        if sign<0 and shape==7:rise=-6
        if sign<0 and i in (4,5,13,14):rise=dy*.74
        def point(u):
            v=1-u
            return (tip[0]+dx*(3*v*v*u*hx+3*v*u*u*.62+u**3),
                    tip[1]+3*v*v*u*rise+3*v*u*u*(dy-.38*dx*slope)+u**3*dy)
        rim=curve(lip,(tip[0]-2.25,my+sign*.25),tip,8)
        return rim+[point(j/28) for j in range(1,28)]+edge[end:]
    upper=profile(upper,top,-1)
    lower=profile(lower,chin,1)
    tail=axis(1)
    if i==33:
        # Split silk tail and long, translucent pelvic streamers.
        for sign in [-1,1]:
            for k in range(19):
                u=k/18
                p=curve((237,tail+sign*u*8),(281,tail+sign*(13+u*29)),
                        (281+u*34,tail+sign*(4+u*54)))
                ln(p,mix((74,54,156),(106,242,239),u),3.8)
                if k%4==0: ln(p,(255,222,154),.69)
            for k in range(4):
                ln(curve(side(.38,sign*.82),(160,80+sign*(90-k*4)),(244+k*9,80+sign*(42-k*3))),
                   (255,216,129) if k==0 else (103,212,248),1.6)
    elif shape==8:
        p=[side(t,-1.38) for t in ts[36:]]+lower[::-1]
        poly(p,fincol)
    elif shape in [5,7] or i==13:
        p=curve((242,tail-7),(312,tail-37),(303,tail))+curve((303,tail),(311,tail+35),(242,tail+6))
        poly(p,fincol);ln(p,dark)
        for d in range(-14,15,3):ln([(245,tail),(300-abs(d)*.38,tail+d)],mix(light,fincol,.34),.86)
    else:
        fork=275 if shape not in [6,9] else 297
        h=deep*.5+14
        fin([(240,tail),(268,tail-h*.64),(307,tail-h),(fork,tail),(305,tail+h),(272,tail+h*.71)])
    if shape in [6] or i==31:
        p=[side(.25,-.76)]
        for k in range(14):
            t=.26+k*.037
            p.extend([side(t,-(1.12+(15+8*math.sin(k*.38))/radius(t))),side(t+.017,-1.37)])
        fin(p+[side(.82,-.8)])
    elif shape not in [7,8]:
        t=.64 if i==26 else .33 if shape in [1,4,5] else .43
        end=.90 if shape==5 else .68 if shape in [1,4] else t+.21
        p=[side(t,-.86),(x(t)+8,side(t,-1)[1]-16-i%8),(x(t)+26,side(t,-1)[1]-12),side(end,-1.31),side(end+.035,-.75)]
        fin(p)
        if shape==9:fin([side(.78,-.84),side(.83,-1.75),side(.86,-.74)])
    if shape!=8:
        fin([side(.61,.72),side(.74,1.71),side(.86,1.11),side(.81,.44)])
        fin([side(.39,.68),side(.5,1.47),side(.48,.63)])
    # Shape the colour wash to the local curvature of each body section.
    mask=Image.new('L',image.size)
    ImageDraw.Draw(mask).polygon(path(upper+lower[::-1]),fill=255)
    yy,xx=np.mgrid[:H*S,:W*S]/S
    u=(xx-snout)/(base-snout)
    level=(yy-np.interp(u,ts,[axis(t) for t in ts]))/np.interp(u,ts,[radius(t) for t in ts])
    arr=np.stack([np.interp(level,[-1.08,-.75,-.03,.58,.9],[a,.72*a+.28*b,b,c,.88*c]) for a,b,c in zip(dark,body,light)],axis=2)
    arr+=np.random.default_rng(i).normal(0,4,level.shape)[:,:,None]
    skin=Image.fromarray(arr.clip(0,255).astype('uint8'))
    draw=ImageDraw.Draw(skin,'RGBA')
    if shape not in [4,7,8]:
        for j in range(9):
            for k in range(6,31):
                t=(k+.5*(j%2))/31
                if t>=1:continue
                a,b=side(t,-.81+.19*j)
                ln([(a-3,b-2),(a,b),(a-3,b+2)],(*light,89),.68)
                ln([(a-2,b-2),(a+1,b),(a-2,b+2)],(*dark,78),.62)
    if i in [9,10,15,17,27,31]:
        for j in range(7):
            t=.23+j*.095
            c=dark if i!=10 else col("136b8c")
            poly([side(t,-1.2),side(t+.066,-1.2),side(t+.023,.6 if j%2 else .25)],(*c,180))
    if i in [7,9,11,16,19,24,32]:
        c=col("e14b6e") if i in [9,24,32] else dark
        # Feather the leading edge into the gill cover.
        for j in range(18,28):
            ln([side(ts[j],.06),side(ts[j+1],.06)],(*c,15*(j-17)),deep*.31)
        ln([side(t,.06) for t in ts[28:]],(*c,150),deep*.31)
    if i in [5,12,13,14,15,21,22,24,25,26,29,30,31,32]:
        for k in range(8 if i==30 else 80 if shape==9 else 34):
            t=rng.uniform(.14,.98)
            a,b=side(t,rng.uniform(-.93,.32))
            r=rng.uniform(1,2.65) if shape==9 else rng.uniform(1.5,7)
            c=light if i in [26,29,31,32] else col('d65825') if i==30 or i==25 and k%3==0 else dark
            if i==30:r*=2.9
            height=r*rng.uniform(.54,1.15)
            if t<=.21 and b>=axis(t)-.58*radius(t):continue
            if i==25:dot(a,b,r+1.1,light)
            dot(a,b,r,(*c,194),height)
    if i==33:
        constellation=[side(t,s) for t,s in [( .27,-.42),(.36,-.14),(.47,-.56),(.54,.06),(.68,-.18),(.79,.18)]]
        ln(constellation,(253,212,133),.7)
        for j,(a,b) in enumerate(constellation):
            r=5 if j in (0,2,4) else 3
            poly([(a,b-r*1.4),(a+1,b-1),(a+r,b),(a+1,b+1),(a,b+r*1.4),(a-1,b+1),(a-r,b),(a-1,b-1)],(255,230,157))
            dot(a,b,1.2,(255,255,241))
        for _ in range(90):
            dot(*side(rng.uniform(.22,.97),rng.uniform(-1,.45)),rng.uniform(.23,.83),(201,254,255))
    image.paste(skin,mask=mask)
    draw=ImageDraw.Draw(image)
    ln(upper,dark,1.4);ln(lower,mix(dark,body,.56),.95)
    if shape!=8:
        g=.24 if shape!=6 else .285
        ln(curve(side(g,-.72),side(g+.06,.38),side(g-.066,.79)),dark,1.5)
        ln(curve(side(g-.013,-.58),side(g+.044,.36),side(g-.076,.75)),light,1)
        fin([side(g,.21),side(g+.173,.46),side(g+.127,.79),side(g+.048,.65)])
    # Let the mouth follow the local axis, including the bend of the eels.
    corner=(mx+gape,axis(gape/(base-snout))+min(deep*.23,5.5))
    if bottom:corner=(corner[0],my-1.8)
    if i==8:corner=(corner[0],corner[1]+1.2)
    if shape==8:corner=(corner[0],corner[1]+1.8)
    arc=(mx+gape*.56,my+.64*(corner[1]-my)+(1.5 if bottom else .5 if rising else 1.8))
    seam=curve(lip,arc,corner)
    shade=mix(dark,(26,23,21),.5)
    if shape not in (7,8) and not pike:
        # Narrow band of reflected light along the lower jaw.
        jaw=curve((chin[0]+2,chin[1]+1.5),(mx+gape*.55,corner[1]+6),side(.154,.66))
        ln(jaw,mix(body,light,.73),1.1)
    ln([(a,b+1.4) for a,b in seam[:-3]],mix(body,light,.74),1.5)
    ln(seam,shade,1.65 if long_jaw or carp else 1.32)
    ln(seam[16:],mix(dark,body,.23),.95)
    if carp or i in (0,2,6,17,18,28):
        ln(curve(top,(mx+1,my-thick-1.2),(mx+5,my-thick-.4)),mix(body,light,.57),1.34)
        ln(curve(chin,(mx+3,my+thick+1.8),(mx+6,my+thick+1.3)),mix(dark,body,.68),.95)
    ln(upper[2:8],mix(body,dark,.56),1.2)
    ln(lower[2:8],mix(body,dark,.35),1.05)
    if long_jaw or bottom:
        a,b=corner
        ln(curve((a-1.7,b-.3),(a+3,b-.4),(a+2.7,b+2.8)),mix(body,dark,.53),.86)
    if shape in [4,7] or carp:
        # Each barbel has its own root and a tapered, swept tip.
        for j in range(3 if shape==4 else 2):
            a,b=seam[5+j*6]
            length=([11,30,58] if shape==4 else [7,19])[j]
            drop=([16,29,23] if shape==4 else [13,24])[j]
            end=(a+length,b+min(deep*.89,drop))
            whisker=curve((a,b),(a-10+j*5,end[1]-7+j*6),end)
            ln(whisker[:8],shade,1.45)
            ln(whisker[7:15],shade,1.0)
            ln(whisker[14:],shade,.68)
    eye_t=.17 if pike else .135 if long_jaw else .108
    if shape in (7,8):eye_t=.094
    a,b=side(eye_t,-.36 if i not in (4,5) else -.045)
    r=2.7+deep*.054
    if shape in (4,7,8):r*=.64
    if pike:r*=.89
    nose_x=mx+(a-mx)*.45
    nose_y=(my+b)*.5-r*.48
    if shape not in (7,8):
        dot(nose_x,nose_y+.65,1.34,mix(body,light,.54),.74)
        dot(nose_x,nose_y,1.14,shade,.66)
    dot(a,b+.55,r+1.5,mix(body,light,.48))
    dot(a,b-.25,r+1.12,dark)
    dot(a,b,r,mix(body,(245,188,89),.67))
    dot(a,b-.35,r*.72,(15,28,34))
    dot(a-r*.29,b-r*.42,r*.205,(255,255,239))
    return image.resize((480,234),Image.Resampling.LANCZOS)
sheet=Image.new('RGBA',(480*3,234*((len(records)+2)//3)))
for i,row in enumerate(records):
    assert i==int(row[10])
    sheet.paste(plate(i,int(row[-1])),(480*(i%3),234*(i//3)))
sheet.save(D/'fish.png')
sheet.resize((540,round(sheet.height*.375))).save(root/'dist/plates.png')
if '--plates-only' in sys.argv: raise SystemExit()
# A banner from the actual LakeView landscape.
sky=Image.open(root/'dist/day.png').convert('RGB').crop((0,241,1600,619))
sky.resize((1552,366),Image.Resampling.LANCZOS).save(D/'fishing-banner.jpg',quality=94)
