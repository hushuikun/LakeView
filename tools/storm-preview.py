"""Run after Checks.exe --gpu and Checks.exe --storm-reel."""
from pathlib import Path
from PIL import Image, ImageStat
root = Path(__file__).resolve().parents[1] / "dist"
images = []
for index in range(120):
    with Image.open(root / "storm-frames" / ("%03d.png" % index)) as shot:
        images.append(shot.convert("RGB"))
images[0].save(root/"Storm.webp", save_all=True, append_images=images[1:],
               duration=50, loop=0, quality=86, method=3)
with Image.open(root/"Storm.webp") as movie:
    assert movie.n_frames == 120 and movie.size == (800,450)
    levels=[]
    for n in range(movie.n_frames):
        movie.seek(n)
        levels.append(ImageStat.Stat(movie.convert("L")).mean[0])
    print("Mean frame luma (min, max, peak frame):", min(levels), max(levels), levels.index(max(levels)))
    assert levels[60] > levels[55]+8 and levels[60] < 190
    assert max(levels[67:72]) > levels[66] + 2
    print("Verified",movie.size,movie.n_frames,"frames")
panel = Image.new("RGB",(1600,900))
for i, name in enumerate(["shower", "storm-calm", "thunder", "strike-night"]):
    with Image.open(root/(name+".png")) as shot:
        panel.paste(shot.convert("RGB").resize((800,450), Image.Resampling.LANCZOS), (i%2*800,i//2*450))
panel.save(root/"storm-comparison.jpg", quality=94, subsampling=0)
