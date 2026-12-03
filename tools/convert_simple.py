"""Straight glTF -> game prop: chosen parts joined, scaled to a size, standing on y=0 and centred, textures reduced.
Used for SCP-019 (vase), SCP-714 (ring) and SCP-662 (bell); see CREDITS.md for the models.

python convert_simple.py <scene.gltf> <out dir> <name> <parts, e.g. 0 or 0,1,2> <axis:size, e.g. y:0.8> [albedo px] [normal px] [upright]
"upright" stands a ring up: its axis (glTF y) turns to point along z.
Game: metres, y up."""
import os, struct, sys
import numpy as np
from PIL import Image
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import gltf_skinned

SRC, OUT, NAME, PARTS, FIT = sys.argv[1:6]
ALB = int(sys.argv[6]) if len(sys.argv) > 6 else 1024
NRM = int(sys.argv[7]) if len(sys.argv) > 7 else 512
UPRIGHT = len(sys.argv) > 8 and sys.argv[8] == "upright"

parts = gltf_skinned.load(SRC)
pick = [parts[int(i)] for i in PARTS.split(",")]
P, N, UV, I = [], [], [], []
for p in pick:
    I.append(p["I"].reshape(-1, 3) + sum(len(x) for x in P))
    P.append(p["P"]); N.append(p["N"]); UV.append(p["UV"])
P, N, UV, I = np.vstack(P), np.vstack(N), np.vstack(UV), np.vstack(I)

if UPRIGHT:   # (x, y, z) -> (x, -z, y): a proper rotation, so the winding is untouched
    P = np.c_[P[:, 0], -P[:, 2], P[:, 1]]; N = np.c_[N[:, 0], -N[:, 2], N[:, 1]]

# glTF -> game: (x, y, -z) mirrors, so turn half round as well -> (-x, y, z), and swap winding for the mirror
P = P * np.array([-1, 1, 1]); N = N * np.array([-1, 1, 1]); I = I[:, [0, 2, 1]]
axis, size = FIT.split(":"); ax = "xyz".index(axis)
P = P * (float(size) / np.ptp(P[:, ax]))
lo, hi = P.min(0), P.max(0)
P -= np.array([(lo[0] + hi[0]) / 2, lo[1], (lo[2] + hi[2]) / 2])

Image.open(pick[0]["tex"]).convert("RGB").resize((ALB, ALB), Image.LANCZOS).save(os.path.join(OUT, NAME + "_albedo.png"))
if pick[0].get("ntex"):
    Image.open(pick[0]["ntex"]).convert("RGB").resize((NRM, NRM), Image.LANCZOS).save(os.path.join(OUT, NAME + "_normal.png"))
UVg = np.c_[UV[:, 0], 1 - UV[:, 1]]          # glTF v runs down the image; Unity's runs up
with open(os.path.join(OUT, NAME + ".mesh"), "wb") as fh:
    fh.write(struct.pack("<ii", len(P), I.size))
    for a in (P, N, UVg): fh.write(a.astype(np.float32).tobytes())
    fh.write(I.astype(np.int32).tobytes())
print(NAME + ":", len(P), "verts,", len(I), "tris; size", np.ptp(P, 0).round(3))
