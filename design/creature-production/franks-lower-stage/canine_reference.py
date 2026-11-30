"""Extract normalized left-side joint elevation samples from the PLOS ONE S1 DogS trials.
uv run --with scipy python canine_reference.py /path/to/S1_Dataset.zip
Catavitello, Ivanenko and Lacquaniti (2015), doi:10.1371/journal.pone.0133936.s001, CC BY 4.0.
"""
import csv
import io
from pathlib import Path
import sys
from zipfile import ZipFile

import numpy as np
from scipy.io import loadmat


def extract(zip_path):
    with ZipFile(zip_path) as archive:
        animal = loadmat(io.BytesIO(archive.read("S1_DataSet/Dogs Data/DogS.mat")),
                         simplify_cells=True)["dogdata"]
    result = Path(__file__).with_name("canine-reference.csv")
    with result.open("w", newline="") as out:
        writer = csv.writer(out, lineterminator="\n")
        writer.writerow(("gait", "fraction", "scapula", "fore_hand", "hind_hock", "fore_reach", "hind_reach"))
        for name, action in (("walking", "Walk"), ("trotting", "Trot")):
            profiles = []
            for part, toe, hip in (("forelimb","DPF","SHO"), ("hindlimb","DPH","GTR")):
                leg = animal[name][part]
                if isinstance(leg, list):
                    leg = leg[0]
                markers = {marker["label"]: marker for marker in leg["P"]}
                reach = markers[toe]["X"] - markers[hip]["X"]
                curves = []
                # Mean of three consecutive fully marked strides; each is aligned by its own touchdown.
                for start, toe_off, end in leg["cp"][1:4] - 1:
                    frames = np.linspace(start, end, 33)
                    names = ("scapula", "hand") if part == "forelimb" else ("foot",)
                    rows = [np.interp(frames,np.arange(len(leg[key])),leg[key]) for key in names]
                    span = max(.001, abs(reach[start] - reach[toe_off]))
                    rows.append((np.interp(frames,np.arange(len(reach)),reach)-reach[toe_off])/span)
                    # Remove trial endpoint drift; first and last samples must be the same periodic pose.
                    curves.append([row-(row[-1]-row[0])*np.linspace(0,1,len(row)) for row in rows])
                profiles.append(np.mean(curves, axis=0))
            fore, hind = profiles
            for i in range(32):
                writer.writerow((action, i/32, *[round(float(track[i]),4) for track in
                                                  (fore[0],fore[1],hind[0],fore[2],hind[1])]))


if __name__ == "__main__":
    extract(sys.argv[1])
