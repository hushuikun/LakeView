"""Generate original multi-resolution LakeView icons and a taskbar preview with Pillow."""
from pathlib import Path
from PIL import Image, ImageDraw
import math
import struct
import io

root = Path(__file__).resolve().parents[1]
sizes = (16, 20, 24, 32, 40, 48, 64, 96, 128, 256)

def icon(n, bite=False):
    k = 8 if n <= 64 else 4
    s = n*k
    img = Image.new("RGBA",(s,s))
    d = ImageDraw.Draw(img)
    def point(x,y):
        return (round(x*s/100),round(y*s/100))
    def circle(x,y,r,c):
        d.ellipse([point(x-r,y-r),point(x+r,y+r)],fill=c)
    def wave(y,amp,phase,color):
        d.polygon([point(x,y+amp*math.sin(x*.063+phase)) for x in range(-1,102)]+
                  [point(101,101),point(-1,101)],color)
    def blend(a,b,u):
        return tuple(round(x*(1-u)+y*u) for x,y in zip(a,b))
    for y in range(s):
        c=blend((212,45,59),(255,122,48),y/s) if bite else blend((7,49,76),(0,148,157),y/s)
        d.line((0,y,s,y),fill=c)
    if bite:
        d.rounded_rectangle([point(43,15),point(57,53)],radius=round(s*.07),fill="#fffaf0")
        circle(50,67,7.5,"#fffaf0")
        wave(87,4,1.6,"#ffd694")
    else:
        circle(64,30,13 if n>=24 else 14,"#ffde94")
        # A folded mountain ridge and a single light reflected wave.
        d.polygon([point(x,y) for x,y in [(0,61),(31,26),(57,54),(77,38),(103,61),(101,100),(0,100)]],"#60e5c2")
        d.polygon([point(x,y) for x,y in [(31,26),(57,54),(73,65),(30,64),(40,50)]],"#17b6ae")
        wave(59,6,2.15,"#effff6")
        wave(69,6,2.15,"#007d94")
        wave(82,5,1.15,"#34d7d2")
    mask=Image.new("L",(s,s))
    ImageDraw.Draw(mask).ellipse((k*.16,k*.16,s-1-k*.16,s-1-k*.16),fill=255)
    img.putalpha(mask)
    return img.resize((n,n),Image.Resampling.LANCZOS)

def write(name,bite):
    parts=[]
    offset=6+16*len(sizes)
    header=struct.pack("<HHH",0,1,len(sizes))
    for n in sizes:
        out=io.BytesIO()
        icon(n,bite).save(out,format="PNG")
        data=out.getvalue()
        header+=struct.pack("<BBBBHHII",n%256,n%256,0,0,1,32,len(data),offset)
        parts.append(data)
        offset+=len(data)
    (root/'assets'/name).write_bytes(header+b''.join(parts))

write('LakeView.ico',False)
write('Bite.ico',True)
(root/'dist').mkdir(exist_ok=True)
preview=Image.new("RGB",(536,188),"#f4f7fa")
d=ImageDraw.Draw(preview)
d.rectangle((268,0,536,188),fill="#1c242d")
for offset in (0,268):
    for x,n,bite in [(34,88,False),(146,88,True),(57,16,False),(87,20,False),(122,24,False),(173,16,True),(205,20,True)]:
        tile=icon(n,bite)
        preview.paste(tile,(x+offset,29 if n>32 else 147-n//2),tile)
preview.save(root/'dist/tray-preview.png')
