"""Encode the native camera frames using their recorded gameplay timestamps."""
import csv
from pathlib import Path
import subprocess
import sys

ROOT = Path(__file__).resolve().parents[2]
OUTPUT = ROOT / "output/revival-vfx"
MEDIA = ROOT / "docs/team/tasks/nxvermind/media/revival-vfx-and-hold-ui"
FFMPEG = OUTPUT / "tools/imageio-ffmpeg-0.6.0/imageio_ffmpeg/binaries/ffmpeg-win-x86_64-v7.1.exe"


def encode(mode: str, side: bool) -> None:
    with (OUTPUT / mode / "frames.csv").open(newline="", encoding="utf-8") as source:
        frames = list(csv.DictReader(source))
    if len(frames) < 2:
        raise RuntimeError(f"Not enough native frames: {mode}")
    folder = OUTPUT / (mode + ("-side" if side else ""))
    manifest = folder / "encode.ffconcat"
    lines = ["ffconcat version 1.0"]
    for index, frame in enumerate(frames):
        path = folder / f"frame-{int(frame['frame']):04d}.png"
        if not path.is_file():
            raise FileNotFoundError(path)
        duration = max(1 / 120, float(frames[index + 1]["gameTime"]) - float(frame["gameTime"])) if index + 1 < len(frames) else .25
        lines += [f"file '{path.as_posix()}'", "option framerate 1000", f"duration {duration:.6f}"]
    lines += [f"file '{path.as_posix()}'", "option framerate 1000"]
    manifest.write_text("\n".join(lines) + "\n", encoding="utf-8")
    target = MEDIA / f"{mode}-{'side' if side else 'helper'}-v2.mp4"
    clip_seconds = float(frames[-1]["gameTime"]) - float(frames[0]["gameTime"]) + .25
    run = subprocess.run([
        str(FFMPEG), "-hide_banner", "-loglevel", "warning", "-y",
        "-f", "concat", "-safe", "0", "-i", str(manifest),
        "-vf", "fps=30", "-t", f"{clip_seconds:.6f}", "-c:v", "libx264", "-preset", "medium",
        "-crf", "18", "-pix_fmt", "yuv420p", "-movflags", "+faststart", str(target),
    ], capture_output=True, text=True)
    if run.returncode:
        raise RuntimeError(run.stderr[-4000:])
    print(f"{target.name}: {len(frames)} native frames, {target.stat().st_size / 1_000_000:.2f} MB")


if __name__ == "__main__":
    MEDIA.mkdir(parents=True, exist_ok=True)
    scenes = sys.argv[1:] or ("lab", "farm")
    if any(scene not in ("lab", "farm") for scene in scenes):
        raise SystemExit("Scene must be lab or farm")
    for scene in scenes:
        for side_view in (False, True):
            encode(scene, side_view)
