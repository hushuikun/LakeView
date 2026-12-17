"""Produce Steam store art from the game's native 4K capture. Run after Checks --store-media."""
import os
from pathlib import Path
from PIL import Image, ImageDraw, ImageFont, ImageFilter, ImageOps

root = Path(__file__).resolve().parents[1]
media = root / 'dist/steam/media'
fonts = Path(os.environ['WINDIR']) / 'Fonts'
titles = {'en-US':'Four Seasons Fishing', 'zh-CN':'四时闲钓', 'zh-TW':'四時閒釣'}
sizes = {'store-header':(920,430), 'store-main':(1232,706), 'store-small':(462,174),
         'store-vertical':(748,896), 'library-header':(920,430), 'library-capsule':(600,900)}
art = Image.open(media / 'key-art.png').convert('RGB')
assert art.size == (3840,2160)
white, gold, ink = '#fff8e8', '#ffdb8a', '#10303b'

def logo(code):
    layer = Image.new('RGBA',(2600,1500))
    d = ImageDraw.Draw(layer)
    def label(name, text, width, y, color, track=0):
        f = ImageFont.truetype(str(fonts / name),300)
        text_width = f.getlength(text)
        f = ImageFont.truetype(str(fonts / name),round(300*(width-track*(len(text)-1))/text_width))
        x = (2600-f.getlength(text)-track*(len(text)-1))/2
        kw = dict(font=f, fill=color, stroke_width=7, stroke_fill=ink, anchor='ls')
        if not track:
            d.text((x,y),text,**kw)
        else:
            for char in text:
                d.text((x,y),char,**kw)
                x += f.getlength(char)+track
    if code == 'en-US':
        label('georgiab.ttf','FOUR SEASONS',2370,342,white,23)
        label('georgiaz.ttf','Fishing',2330,1045,gold)
    else:
        label('simkai.ttf',titles[code],2420,930,white)
    # A two-tone float resting on the baseline of the wordmark.
    x,y = (505,1255) if code=='en-US' else (1300,1135)
    for offset,width in [(0,295),(52,180)]:
        d.ellipse((x-width,y+offset-19,x+width,y+offset+19),fill=ink)
        d.ellipse((x-width+8,y+offset-13,x+width-8,y+offset+13),fill=gold)
    d.line((x,y,x+73,y-198),fill=ink,width=25)
    d.line((x,y,x+73,y-198),fill=white,width=12)
    d.ellipse((x-44,y-134,x+100,y+10),fill=white,outline=ink,width=9)
    d.pieslice((x-36,y-126,x+92,y+2),198,378,fill='#f15e36')
    shadow = Image.new('RGBA',layer.size,(0,20,34))
    shadow.putalpha(layer.getchannel('A').filter(ImageFilter.GaussianBlur(16)))
    shadow.alpha_composite(layer,(0,-9))
    img = shadow.crop(shadow.getbbox())
    return ImageOps.contain(img,(1280,720),Image.Resampling.LANCZOS)

def capsule(size, mark, small):
    w,h = [v*2 for v in size]
    portrait = h>w
    base = ImageOps.fit(art,(w,h),centering=(.98 if portrait else .5,.65))
    # Shade the sky above the rod in vertical crops, and the left shore in wide crops.
    length = h if portrait else w
    mask = Image.new('L',(length,1))
    mask.putdata([int((185 if small else 156)*max(0,1-(i/length/(.66 if portrait else .86))**2))
                  for i in range(length)])
    if portrait:
        mask = mask.transpose(Image.Transpose.ROTATE_270)
    base.paste(ink,(0,0,w,h),mask.resize((w,h)))
    scale = .94 if portrait else .80 if small else .57
    label = ImageOps.contain(mark,(int(w*scale),int(h*(.52 if portrait else .96))),Image.Resampling.LANCZOS)
    cx,cy = (.5,.253) if portrait else (.46,.49) if small else (.321,.425)
    base.paste(label,(round(w*cx-label.width/2),round(h*cy-label.height/2)),label)
    return base.resize(size,Image.Resampling.LANCZOS)

def save(im,path):
    im.save(path,quality=96)
    with Image.open(path) as check:
        assert check.size == im.size
        check.verify()

hero = art.crop((0,340,3840,1580))
save(hero,media/'library-hero.png')
icon = Image.open(root/'assets/LakeView.ico').convert('RGBA')
assert icon.size==(256,256)
save(icon,media/'shortcut.png')
square = Image.new('RGB',icon.size,ink)
square.paste(icon,mask=icon)
save(square.resize((184,184),Image.Resampling.LANCZOS),media/'app-icon.jpg')
board = Image.new('RGB',(1200,945),'#10202b')
for row,code in enumerate(titles):
    out = media/code
    out.mkdir(exist_ok=True)
    mark = logo(code)
    assert mark.width == 1280 or mark.height == 720
    save(mark,out/'library-logo.png')
    for name,size in sizes.items():
        im = capsule(size,mark,name=='store-small')
        save(im,out/(name+'.png'))
        if name in ('store-main','library-capsule','store-small'):
            box,x = {'store-main':((516,296),10),'library-capsule':((196,294),540),
                     'store-small':((438,166),750)}[name]
            board.paste(ImageOps.contain(im,box),(x,10+row*315))
            if name=='store-small':
                board.paste(im.resize((120,45),Image.Resampling.LANCZOS),(750,200+row*315))
                board.paste(im.resize((184,69),Image.Resampling.LANCZOS),(895,200+row*315))
save(board,media/'preview.jpg')
print('Verified three capsule sets, logos, hero and icons')
