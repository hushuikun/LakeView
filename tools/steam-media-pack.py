"""Pack only reviewed store asset types, outside the game depot."""
from pathlib import Path
from zipfile import ZipFile
from PIL import Image

root = Path(__file__).resolve().parents[1]
media = root/'dist/steam/media'
archive = media.parent/'FourSeasonsFishing-Store.zip'
paths = []
shots = ['01-lake','02-carp-{}','03-stream','04-river','05-sea','06-stars','07-sunset','08-guide-{}','09-shop-{}']
board = Image.new('RGB',(1440,810))

def check(path, size):
    with Image.open(media/path) as im:
        if size and im.size != size:
            raise ValueError(path)
        if not size and ('A' not in im.getbands() or im.getchannel('A').getextrema()[0]!=0
                         or not (im.width==1280 or im.height==720)):
            raise ValueError(path)
        im.load()
    paths.append(path)

for path,size in [('shortcut.png',(256,256)),('app-icon.jpg',(184,184)),('library-hero.png',(3840,1240))]:
    check(path,size)
for language in ('en-US','zh-CN','zh-TW'):
    for name,size in [('store-header',(920,430)),('store-small',(462,174)),('store-main',(1232,706)),
                      ('store-vertical',(748,896)),('library-capsule',(600,900)),('library-header',(920,430)),
                      ('library-logo',None)]:
        check(language+'/'+name+'.png',size)
    paths.append(language+'/gameplay.mp4')
    for i,shot in enumerate(shots):
        path = 'screenshots/'+shot.format(language)+'.png'
        if path not in paths:
            check(path,(1920,1080))
        if language=='zh-CN':
            with Image.open(media/path) as im:
                board.paste(im.resize((480,270),Image.Resampling.LANCZOS),(i%3*480,i//3*270))
board.save(media/'screenshots-preview.jpg',quality=94)
with ZipFile(archive,'w') as z:
    for path in paths:
        z.write(media/path,path)
    z.write(root/'docs/steam-store.md','steam-store.md')
with ZipFile(archive) as z:
    if z.testzip() is not None or len(z.namelist())!=43:
        raise ValueError('Invalid media bundle')
print('PASS',archive)
