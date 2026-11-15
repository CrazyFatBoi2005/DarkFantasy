"""Copy only Raven-owned native outputs and validate the delivered package."""
from pathlib import Path
import argparse, hashlib, json, shutil, struct, tarfile
import xml.etree.ElementTree as ET

ROOT = Path(__file__).resolve().parents[3]
OUT = Path(__file__).resolve().parent
parser = argparse.ArgumentParser()
parser.add_argument("project", type=Path)
args = parser.parse_args()
live = args.project.resolve()
assert live != ROOT.resolve()
assert (live / "Assets/Game/Editor/RavenFlightLabBuilder.cs").is_file()
relative = set()
asset_root = "Assets/Game/Art/Models/NecromancerRaven"
relative.update(str(p.relative_to(live)).replace("\\", "/") for p in (live / asset_root).rglob("*") if p.is_file())
relative.add(asset_root + ".meta")
for name in ["Assets/Game/Editor/RavenFlightLabBuilder.cs", "Assets/Game/Editor/Tests/RavenFlightLabTests.cs",
             "Assets/Game/Scripts/Tests/RavenFlightLabPreview.cs", "Assets/Game/Prefabs/Raven_FlightLab.prefab",
             "Assets/Game/Scenes/Tests/RavenFlightLab.unity"]:
    relative.update([name, name + ".meta"])
evidence = ["unity-build.json", "editmode-tests.xml", "play-validation.json", "play-validation-initial.json", "RavenFlightLab.unitypackage"]
evidence += [p.name for p in (live / "output/necromancer-raven/flight-lab").glob("play*.png")]
evidence += ["frames/frame-%03d.png" % i for i in range(800)]
evidence += ["cycle/frame-%03d.png" % i for i in range(8)]
relative.update("output/necromancer-raven/flight-lab/" + name for name in evidence)
manifest = []
sha = lambda data: hashlib.sha256(data).hexdigest()
for name in sorted(relative):
    source, target = live / name, ROOT / name
    assert source.is_file(), name
    target.parent.mkdir(parents=True, exist_ok=True)
    shutil.copy2(source, target)
    digest = sha(source.read_bytes())
    assert sha(target.read_bytes()) == digest, name
    manifest.append({"path": name, "sha256": digest})
(OUT / "native-files-manifest.json").write_text(json.dumps(manifest, indent=2) + "\n")

package_assets = []
with tarfile.open(OUT / "RavenFlightLab.unitypackage", "r:gz") as package:
    for member in package.getmembers():
        if not member.name.endswith("/pathname"):
            continue
        name = package.extractfile(member).read().decode().rstrip("\0\n")
        assert name.startswith("Assets/"), name
        content = package.extractfile(member.name.rsplit("/", 1)[0] + "/asset").read()
        assert content == (ROOT / name).read_bytes(), name
        package_assets.append({"path": name, "sha256": sha(content)})
assert len(package_assets) == 12

def binary(path):
    data = path.read_bytes()
    offset = 20 + struct.unpack_from("<I", data, 12)[0]
    return data[offset + 8:offset + 8 + struct.unpack_from("<I", data, offset)[0]]

original = binary(ROOT / "output/necromancer-raven/meshy-v01/Raven-Meshy.glb")
rigged = binary(ROOT / "Assets/Game/Art/Models/NecromancerRaven/Raven_FlightRig.glb")
assert rigged[:len(original)] == original
tests = ET.parse(OUT / "editmode-tests.xml").getroot()
assert tests.attrib["result"] == "Passed" and int(tests.attrib["passed"]) == 13
play = json.loads((OUT / "play-validation.json").read_text())
assert play["passed"] and not play["errors"]
report = {"package_assets": package_assets, "asset_count": len(package_assets),
          "package_payloads_match_worktree": True, "original_meshy_binary_prefix_preserved": True,
          "native_editmode_passed": int(tests.attrib["passed"]), "native_play_passed": play["passed"],
          "native_files_copied": len(manifest)}
(OUT / "delivery-verification.json").write_text(json.dumps(report, indent=2) + "\n")
print(json.dumps({k: v for k, v in report.items() if k != "package_assets"}))
