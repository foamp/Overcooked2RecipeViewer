"""Normalize locally extracted sprites. No game pixels are embedded in this script."""
import argparse
import csv
import json
from pathlib import Path
from PIL import Image

p = argparse.ArgumentParser(description=__doc__)
p.add_argument("--input", required=True, type=Path)
p.add_argument("--output", required=True, type=Path)
p.add_argument("--alpha", required=True, type=Path)
a = p.parse_args()
source = a.input.resolve()
out = a.output.resolve()
if source == out:
    raise ValueError("Use a distinct output directory")
out.mkdir(parents=True, exist_ok=False)
index = json.loads((source / "index.json").read_text(encoding="utf8"))
hints = json.loads(Path(__file__).with_name("reference-size-hints.json").read_text(encoding="utf8"))
refs = {}
backgrounds = set()
def remember(obj, background=False):
    name = Path(obj["src"]).name
    if not name.startswith("s-") or not name.endswith(".png"):
        raise ValueError("Unexpected sprite name")
    refs.setdefault(name, []).append(obj)
    if background:
        backgrounds.add(name)
for obj in index["theme"].values():
    remember(obj, True)
for card in index["cards"].values():
    for tile in card["tiles"]:
        for obj in tile["main"] + tile["mod"]:
            remember(obj)
rows = []
for name, entries in sorted(refs.items()):
    with Image.open(source / name) as im:
        original = im.convert("RGBA")
    w, h = original.size
    # Preserve original nine-slice backdrops exactly. Other art only loses
    # fully transparent margins; for a small set of content-addressed sprites,
    # match the accepted v1.5.7 canvas size without cropping any visible pixels.
    box = original.getchannel("A").getbbox()
    if box is None:
        raise ValueError("Fully transparent recipe sprite: " + name)
    x, y, x2, y2 = box
    region = (max(0,x-2), max(0,y-2), min(w,x2+2), min(h,y2+2))
    image = original if name in backgrounds else original.crop(region)
    hint = hints.get(name)
    if hint and name not in backgrounds:
        tw, th = hint
        if (tw, th) == original.size:
            image = original
        elif image.size != (tw, th):
            # Keep every visible pixel and original aspect ratio. Center inside
            # the desired canvas; shrink only when necessary, never stretch.
            image = original.crop(box)
            inner = (max(1,tw-4),max(1,th-4))
            image.thumbnail(inner, Image.Resampling.LANCZOS)
            canvas = Image.new("RGBA", (tw,th))
            canvas.paste(image, ((tw-image.width)//2,(th-image.height)//2))
            image = canvas
    if image.size == original.size and image.tobytes() == original.tobytes():
        # Identical bytes preserve the precise native sprite encoding.
        (out / name).write_bytes((source / name).read_bytes())
    else:
        image.save(out / name, format="PNG", optimize=True)
    cw,ch=image.size
    visible=image.getchannel("A").point(lambda v: 255 if v>=16 else 0).getbbox()
    if visible is None:
        visible=image.getchannel("A").getbbox()
    vx,vy,vx2,vy2=visible
    changed=int(image.size!=original.size or image.tobytes()!=original.tobytes())
    rows.append([name,w,h,cw,ch,vx,vy,vx2-vx,vy2-vy,changed,int(name in backgrounds)])
    for entry in entries:
        entry["width"],entry["height"]=cw,ch
coin = source / "coin.png"
if not coin.is_file():
    raise ValueError("Please run extract_cards.py with --coin")
(out / "coin.png").write_bytes(coin.read_bytes())
(out / "index.json").write_text(json.dumps(index,ensure_ascii=False,separators=(",",":")),encoding="utf8")
a.alpha.parent.mkdir(parents=True,exist_ok=True)
with a.alpha.open("w",encoding="utf8",newline="") as f:
    writer=csv.writer(f)
    writer.writerow(("file","originalW","originalH","cropW","cropH","visibleX","visibleY","visibleW","visibleH","cropped","background"))
    writer.writerows(rows)
print("Normalized", len(rows), "locally extracted sprites;",sum(r[-2] for r in rows),"normalized dimensions; native coin retained.")
