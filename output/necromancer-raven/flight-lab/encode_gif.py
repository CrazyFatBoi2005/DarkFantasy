"""Encode native Unity frames; run after RavenFlightLabBuilder's movie command."""
from pathlib import Path
from PIL import Image
import json,shutil
root=Path(__file__).resolve().parent
paths=[root/"frames"/f"frame-{i:03d}.png" for i in range(800)]
assert all(p.is_file() for p in paths)
with Image.open(paths[0]) as first: width,height=first.size
strip=Image.new("RGB",(width*4,height))
for j,i in enumerate([0,120,240,320]):
 with Image.open(paths[i]) as source:strip.paste(source.convert("RGB"),(j*width,0))
palette=strip.quantize(colors=256,method=Image.Quantize.MEDIANCUT,dither=Image.Dither.NONE)
frames=[]
for path in paths:
 with Image.open(path) as source:frames.append(source.convert("RGB").quantize(palette=palette,dither=Image.Dither.NONE))
out=root/"raven-tree-flight-smooth-8fps.gif"
frames[0].save(out,save_all=True,append_images=frames[1:],duration=[20 if i%2==0 else 30 for i in range(800)],loop=0,disposal=2,optimize=False)
with Image.open(out) as gif:
 duration=0
 for i in range(gif.n_frames):gif.seek(i);duration+=gif.info.get("duration",0)
 assert duration==20000
 report={"source_frames":800,"capture_fps":40,"pose_fps":8,"gif_frames":gif.n_frames,"gif_duration_ms":duration,"size":list(gif.size),"bytes":out.stat().st_size}
 (root/"gif-report.json").write_text(json.dumps(report,indent=2)+"\n")
shutil.copy2(out,root/"raven-tree-flight.gif")
print(json.dumps(report))
