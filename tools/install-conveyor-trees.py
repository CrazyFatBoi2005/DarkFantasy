#!/usr/bin/env python3
"""Install the two licensed models from a locally acquired Pizza Doggy pack."""
import argparse
import hashlib
import json
from pathlib import Path
import shutil
import subprocess


MODELS = {
    "pizza-doggy-trees-1": ("tree_rt_1.glb", "b3ac69a1637e46e7a1543c1d82d855e8ea87f680a0beb0abccfa8536b13bcbd9"),
    "pizza-doggy-trees-2": ("dead_tree_rt_1.glb", "d1f667d745e7ff8fc63e0e8933daa6daf5ea66e374d8b3d91fb024871ebd353b"),
}
PROJECT = Path(__file__).resolve().parents[1]
DESTINATION = PROJECT / "Assets/Game/Art/FranksConveyorCatalog/Resources/FranksConveyorPizzaDoggy"


def shared_cache():
    result = subprocess.run(
        ["git", "rev-parse", "--path-format=absolute", "--git-common-dir"],
        cwd=PROJECT, text=True, capture_output=True, check=False,
    )
    if result.returncode != 0:
        return None  # Exported project without Git metadata.
    return Path(result.stdout.strip()) / "darkfantasy-local-assets" / DESTINATION.name


def install(files, folder):
    folder.mkdir(parents=True, exist_ok=True)
    for source in files:
        shutil.copyfile(source, folder / source.name)


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("catalog", type=Path, help="Path to the team catalog.json containing the acquired models")
    catalog = parser.parse_args().catalog
    catalog = catalog.resolve()
    root = catalog.parent
    try:
        entries = {entry["id"]: entry.get("path") for entry in json.loads(catalog.read_text())}
        files = []
        for key, (filename, digest) in MODELS.items():
            source = (root / entries[key]).resolve()
            if source.name != filename or not source.is_relative_to(root):
                raise ValueError(f"Unexpected catalog path for {key}")
            if hashlib.sha256(source.read_bytes()).hexdigest() != digest:
                raise ValueError(f"Expected the tested Low Res model {filename} from Retro Tree Pack v1.0")
            files.append(source)
        install(files, DESTINATION)
        cache = shared_cache() if shutil.which("git") else None
        if cache is not None:
            install(files, cache)
    except (OSError, ValueError, KeyError, TypeError) as error:
        parser.exit(1, f"{error}\n")
    print(f"Installed {len(files)} models locally. Open or refresh the Unity project.")
    if cache is not None:
        print(f"Saved verified local copies for linked worktrees: {cache}")


if __name__ == "__main__":
    main()
