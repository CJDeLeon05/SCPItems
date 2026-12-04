"""Trim SCP-914's packed meshes to a tidier, boxier outline (run after pack_914.py).
Usage: python trim_914.py <assets dir>
Each section (the two booths and the centre body) gets a box; any vertex outside it is pulled back onto it. That flattens
the sloping booth roofs, the caps and leaning posts on the centre's corners, and the centre's back where it sticks out
past the booths. Mesh units, as packed (before the plugin's squeeze)."""
import struct, sys, os
import numpy as np

PARTS = ["scp914_12", "scp914_10", "scp914_11", "scp914_14", "scp914_15", "scp914_2"]
SPLIT = 0.6                       # |x| above this is a booth
BOOTH = dict(x=(-1.533, 1.533), y=(0.0, 1.49), z=(-0.28, 0.236))
CENTRE = dict(x=(-0.6, 0.6), y=(0.0, 1.30), z=(-0.28, 0.515))


def trim(path):
    b = bytearray(open(path, "rb").read())
    nv, ni = struct.unpack_from("<ii", b, 0)
    V = np.frombuffer(bytes(b), np.float32, nv * 3, 8).reshape(-1, 3).copy()
    booth = np.abs(V[:, 0]) > SPLIT
    moved = 0
    for mask, box in ((booth, BOOTH), (~booth, CENTRE)):
        for k, a in enumerate("xyz"):
            lo, hi = box[a]
            col = V[mask, k]
            c = np.clip(col, lo, hi)
            moved += int((c != col).sum())
            V[mask, k] = c
    b[8:8 + nv * 12] = V.astype(np.float32).tobytes()
    open(path, "wb").write(b)
    return moved


if __name__ == "__main__":
    d = sys.argv[1]
    for p in PARTS:
        print(p, trim(os.path.join(d, p + ".mesh")), "coordinates pulled in")
