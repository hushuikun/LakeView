"""Encode the offscreen gameplay sequence. No audio, desktop recording or player files."""
import argparse
import os
from pathlib import Path
import re
import shutil
import subprocess

root = Path(__file__).resolve().parents[1]
os.chdir(root)
media = root/'dist/steam/media'
ffmpeg = shutil.which('ffmpeg') or next(Path('dist/video-deps').glob('imageio_ffmpeg/binaries/ffmpeg*.exe'),None)
if not ffmpeg:
    raise SystemExit('Install FFmpeg or see docs/steam-release.md')
parser = argparse.ArgumentParser()
parser.add_argument('languages',nargs='+',choices=['en-US','zh-CN','zh-TW'])

def encode(code):
    target = media/code
    work = target/'draft.mp4'
    graph = ('[1:v]scale=960:-1,format=rgba,fade=t=in:st=25:d=0.7:alpha=1[title];'
             '[0:v][title]overlay=shortest=1:x=100:y=(H-h)/2-80:enable=gte(t\\,25),'
             'fade=t=out:st=28.5:d=0.5,format=yuv420p')
    cmd = [ffmpeg,'-hide_banner','-loglevel','error','-y','-f','image2pipe','-framerate','30',
           '-vcodec','bmp','-i','pipe:0','-loop','1','-framerate','30','-i',target/'library-logo.png',
           '-filter_complex',graph,'-an','-c:v','libx264','-preset','veryfast','-threads','4',
           '-b:v','12M','-maxrate','16M','-bufsize','24M','-movflags','+faststart',work]
    with subprocess.Popen(['dist/Checks.exe','--store-media','--movie',code],stdout=subprocess.PIPE) as capture:
        try:
            subprocess.run(cmd,stdin=capture.stdout,check=True)
        finally:
            capture.stdout.close()
        if capture.wait():
            raise RuntimeError('Renderer failed')
    # Decode the entire movie, including the last GOP. Reject truncated renders.
    test = subprocess.run([ffmpeg,'-hide_banner','-xerror','-i',work,'-progress','pipe:1',
                           '-f','null','-'],capture_output=True,check=True)
    info = test.stderr.decode(errors='replace')
    frames = int(re.findall(rb'frame=(\d+)',test.stdout)[-1])
    if frames!=870 or not all(s in info for s in ('1920x1080','30 fps','h264','yuv420p')):
        raise RuntimeError((frames,info))
    work.replace(target/'gameplay.mp4')
    print('PASS',code,frames,'frames',next(line.strip() for line in info.splitlines() if 'Video: h264' in line),flush=True)

for language in parser.parse_args().languages:
    encode(language)
