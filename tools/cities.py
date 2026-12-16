"""Build the offline city index from GeoNames cities5000, admin1 and countryInfo plus CLDR windowsZones."""
from pathlib import Path
import ctypes
import gzip
import re
import xml.etree.ElementTree as ET
from zipfile import ZipFile

root = Path(__file__).resolve().parents[1]
source = root / 'dist/city-source'
zones = {zone: item.get("other") for item in
         ET.parse(source / 'windowsZones.xml').iter("mapZone") for zone in item.get("type").split()}
# CLDR uses older IANA aliases for these locations.
aliases = {
    'Asia/Kolkata':'Asia/Calcutta', 'Europe/Kyiv':'Europe/Kiev', 'Asia/Ho_Chi_Minh':'Asia/Saigon',
    'Asia/Yangon':'Asia/Rangoon', 'America/Indiana/Indianapolis':'America/Indianapolis',
    'Asia/Kathmandu':'Asia/Katmandu', 'America/Kentucky/Louisville':'America/Louisville',
    'Africa/Asmara':'Africa/Asmera','Atlantic/Faroe':'Atlantic/Faeroe','America/Nuuk':'America/Godthab',
    'Pacific/Pohnpei':'Pacific/Ponape','Pacific/Chuuk':'Pacific/Truk'
}
def zone_id(name):
    if name.startswith('America/Argentina/'):
        return 'Argentina Standard Time'
    return zones[aliases.get(name, name)]

def table(filename, col):
    lines = (source / filename).read_text(encoding='utf-8').splitlines()
    return {r[0]: r[col] for r in (line.split('\t') for line in lines if line and not line.startswith('#'))}

countries = table('countryInfo.txt', 4)
english_regions = table('admin1CodesASCII.txt', 1)
regions = table('admin1CodesASCII.txt', 1)
for pair in ('01安徽 02浙江 03江西 04江苏 05吉林 06青海 07福建 08黑龙江 09河南 10河北 11湖南 12湖北 '
             '13新疆 14西藏 15甘肃 16广西 18贵州 19辽宁 20内蒙古 21宁夏 22北京 23上海 24山西 '
             '25山东 26陕西 28天津 29云南 30广东 31海南 32四川 33重庆').split():
    regions['CN.' + pair[:2]] = pair[2:]

def simplified(name):
    dest = ctypes.create_unicode_buffer(2*len(name)+4)
    return dest.value if ctypes.windll.kernel32.LCMapStringW(0x0804,0x02000000,name,-1,dest,len(dest)) else name

def row(cols):
    ident, native, ascii_name, alt, lat, lon, _, kind, cc, _, province = cols[:11]
    chinese = [s for s in alt.split(',') if re.fullmatch(r'[\u3400-\u9fff]{2,18}',s)]
    names = list(dict.fromkeys(simplified(n) for n in chinese))
    display = native
    if cc == 'CN' and names:
        display = next((n for n in names if n.endswith('市') and n[:-1] in names), names[-1])
    keys = list(dict.fromkeys([native, ascii_name]+names+[n for n in alt.split(',') if n and '|' not in n]))
    return '\t'.join([ident,display,regions.get(cc+'.'+province,''),countries.get(cc,cc),
                      lat,lon,kind,cols[14],zone_id(cols[17]),native,english_regions.get(cc+'.'+province,''),cc,'|'.join(keys)])

with ZipFile(source/'cities5000.zip') as archive:
    rows = [row(line.decode('utf-8').strip('\r\n').split('\t')) for line in archive.open('cities5000.txt')]
assert len(rows)>60000
data = ('\n'.join(rows)+'\n').encode('utf-8')
(root/'vendor/cities.gz').write_bytes(gzip.compress(data,compresslevel=9,mtime=0))
print(len(rows), 'locations')
