"""SCP-3788 from Mattyew's "Super Soaker" (Sketchfab, CC BY 4.0; see CREDITS.md).

python convert_3788.py <scene.gltf> <out dir>

The source lies on its side: glTF +x is the muzzle, -z the top. Game: metres, y up, front +z, 0.5 m long, base at y 0.
Prints the nozzle for Scp3788.cs."""
import os, struct, sys
import numpy as np
from PIL import Image
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import gltf_skinned
SRC, OUT = sys.argv[1:3]
m = gltf_skinned.load(SRC)[0]
turn = lambda a: np.c_[a[:, 1], -a[:, 2], a[:, 0]]           # one mirror (the change of handedness): the winding flips below
P, N, I = turn(m["P"]), turn(m["N"]), m["I"].reshape(-1, 3)[:, [0, 2, 1]]
P = P * (0.5 / np.ptp(P[:, 2])); lo, hi = P.min(0), P.max(0)
P -= [(lo[0] + hi[0]) / 2, lo[1], (lo[2] + hi[2]) / 2]
UV = np.c_[m["UV"][:, 0], 1 - m["UV"][:, 1]]
with open(os.path.join(OUT, "scp3788.mesh"), "wb") as fh:
    fh.write(struct.pack("<ii", len(P), I.size))
    for a in (P, N, UV): fh.write(a.astype("<f4").tobytes())
    fh.write(I.astype("<i4").tobytes())
for k, t in (("albedo", m["tex"]), ("normal", m["ntex"])):
    Image.open(t).convert("RGB").resize((1024, 1024) if k == "albedo" else (512, 512), Image.LANCZOS).save(os.path.join(OUT, f"scp3788_{k}.png"))
tip = P[P[:, 2] > P[:, 2].max() - 0.01]
print("size", np.ptp(P, 0).round(3), "tris", len(I), "nozzle", ((tip.min(0) + tip.max(0)) / 2).round(4))
