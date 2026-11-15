"""Encode eight native Unity poses as a one-second, eight-fps closeup loop."""
from pathlib import Path
from PIL import Image
import json

root = Path(__file__).resolve().parent
images = [Image.open(root / "cycle" / f"frame-{i:03d}.png").convert("RGB") for i in range(8)]
strip = Image.new("RGB", (images[0].width * 8, images[0].height))
for i, frame in enumerate(images): strip.paste(frame, (i * frame.width, 0))
palette = strip.quantize(colors=256, method=Image.Quantize.MEDIANCUT, dither=Image.Dither.NONE)
frames = [frame.quantize(palette=palette, dither=Image.Dither.NONE) for frame in images]
output = root / "raven-wingbeat-smooth-8fps.gif"
frames[0].save(output, save_all=True, append_images=frames[1:], duration=[120, 130] * 4, loop=0, disposal=2, optimize=False)
with Image.open(output) as gif:
    duration = 0
    for i in range(gif.n_frames):
        gif.seek(i)
        duration += gif.info["duration"]
    assert gif.n_frames == 8 and duration == 1000
    report = {"source_frames": 8, "pose_fps": 8, "gif_frames": gif.n_frames, "gif_duration_ms": duration,
              "size": list(gif.size), "bytes": output.stat().st_size, "travel_locked_for_rig_review": True}
(root / "cycle-report.json").write_text(json.dumps(report, indent=2) + "\n")
print(json.dumps(report))
