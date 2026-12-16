"""Run after build.ps1 -Test -Gpu and dist/Checks.exe --reel."""
from pathlib import Path
from PIL import Image

root = Path(__file__).resolve().parents[1] / "dist"
def grid(name, images):
    out = Image.new("RGB", (1600,900))
    for index, path in enumerate(images):
        with Image.open(root / (path+".png")) as picture:
            out.paste(picture.convert("RGB").resize((800,450),Image.Resampling.LANCZOS),
                      (800*(index%2),450*(index//2)))
    out.save(root / (name+".jpg"), quality=94, subsampling=0)

grid("preview",["spring","fall","rain","night"])
grid("seasons",["spring","day","fall","snow"])
frames=[]
for i in range(144):
    with Image.open(root / "frames" / ("%03d.png" % i)) as im:
        frames.append(im.convert("RGB"))
frames[0].save(root/"LakeView.webp",save_all=True,append_images=frames[1:],duration=[62,63]*72,
               loop=0,quality=87,method=3)
with Image.open(root/"LakeView.webp") as movie:
    assert movie.n_frames==144
    for i in (0,47,48,95,96,143):
        movie.seek(i)
        assert movie.convert("RGB").getbbox()
    print("Verified",movie.size,movie.n_frames,"frames")
