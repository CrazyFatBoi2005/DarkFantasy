"""Check fresh native proofs and fully decode the delivered MP4 files."""
import csv
import hashlib
import json
from pathlib import Path
import re
import subprocess
import xml.etree.ElementTree as ET

ROOT = Path(__file__).resolve().parents[2]
OUT = ROOT / "output/revival-vfx"
MEDIA = ROOT / "docs/team/tasks/nxvermind/media/revival-vfx-and-hold-ui"
FFMPEG = OUT / "tools/imageio-ffmpeg-0.6.0/imageio_ffmpeg/binaries/ffmpeg-win-x86_64-v7.1.exe"
pose = ROOT / "Assets/Game/Scripts/Skeleton/SkeletonRevivePose.cs"
tests = ET.parse(OUT / "editmode-tests.xml").getroot()
assert tests.attrib["result"] == "Passed" and tests.attrib["failed"] == "0"
report = {"unity": "6000.5.10f1", "editmode": tests.attrib,
          "pose_sha256": hashlib.sha256(pose.read_bytes()).hexdigest(), "scenes": {}}
for scene in ("lab", "farm"):
    proof = OUT / f"{scene}-result.txt"
    assert proof.stat().st_mtime > pose.stat().st_mtime, f"Stale {scene} proof"
    assert proof.read_text(encoding="utf-8").startswith("PASS:")
    with (OUT / scene / "frames.csv").open(newline="", encoding="utf-8") as source:
        frames = list(csv.DictReader(source))
    assert any(float(row["progress"]) == 1 for row in frames), f"Missing success frame: {scene}"
    expected = float(frames[-1]["gameTime"]) - float(frames[0]["gameTime"]) + .25
    videos = []
    for view in ("helper", "side"):
        video = MEDIA / f"{scene}-{view}-v2.mp4"
        assert video.stat().st_mtime >= proof.stat().st_mtime, f"Stale {video.name}"
        probe = subprocess.run([str(FFMPEG), "-hide_banner", "-i", str(video)], capture_output=True, text=True)
        assert "h264" in probe.stderr and "960x540" in probe.stderr
        match = re.search(r"Duration: (\d+):(\d+):(\d+\.\d+)", probe.stderr)
        assert match, video.name
        hours, minutes, seconds = map(float, match.groups())
        duration = hours * 3600 + minutes * 60 + seconds
        assert abs(duration - expected) < .2, (video.name, duration, expected)
        decode = subprocess.run([str(FFMPEG), "-v", "error", "-nostats", "-progress", "pipe:1",
                                 "-i", str(video), "-f", "null", "NUL"], capture_output=True, text=True)
        assert decode.returncode == 0 and not decode.stderr.strip(), (video.name, decode.stderr)
        decoded = re.findall(r"^frame=(\d+)", decode.stdout, re.M)
        assert decoded and int(decoded[-1]) > 0
        videos.append({"file": video.name, "seconds": duration, "decoded_frames": int(decoded[-1]),
                       "bytes": video.stat().st_size, "sha256": hashlib.sha256(video.read_bytes()).hexdigest()})
    report["scenes"][scene] = {"result": "PASS", "native_frames": len(frames), "videos": videos}
(OUT / "media-verification.json").write_text(json.dumps(report, indent=2) + "\n", encoding="utf-8")
for scene, data in report["scenes"].items():
    print(f"{scene}: PASS, {data['native_frames']} native frames; " +
          ", ".join(f"{v['file']} {v['seconds']:.2f}s, decode PASS" for v in data["videos"]))
