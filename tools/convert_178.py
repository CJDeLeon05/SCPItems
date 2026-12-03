"""SCP-178's 3D glasses: "3D Red Cyan Anaglyph Glasses" by Val (https://sketchfab.com/3d-models/3d-red-cyan-anaglyph-glasses-b9303615ed5849b989ae5e19bfb8b389),
CC BY 4.0. Changes: turned round, every sheet given a back side, flat colours put in a small palette.

python convert_178.py <scene.gltf> <out dir>
Writes scp178.mesh and scp178_albedo.png (a palette: no normal map, so the game shows it crisp).
Game: metres, y up; the lenses face +z with the arms going back to -z, the red lens over the left eye (game -x)."""
import os, struct, sys
import numpy as np
from PIL import Image
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import gltf_skinned

SRC, OUT = sys.argv[1:3]
COLOURS = {"Object_0": (236, 232, 222),    # card, slightly off-white
           "Object_1": (20, 185, 205),     # cyan lens
           "Object_2": (205, 30, 30)}      # red lens
names = list(COLOURS)
pal = np.zeros((4, 4, 3), np.uint8)
for i, n in enumerate(names): pal[:, i] = COLOURS[n]
Image.fromarray(pal).save(os.path.join(OUT, "scp178_albedo.png"))

V, N, UV, I = [], [], [], []
for p in gltf_skinned.load(SRC):
    col = names.index(p["name"])
    P = p["P"] * np.array([-1.0, 1.0, 1.0])       # glTF -> game is (x, y, -z); turned half round -> (-x, y, z)
    uv = ((col + 0.5) / 4, 0.5)
    for t in p["I"].reshape(-1, 3):
        a, b, c = P[t]
        n = np.cross(b - a, c - a); L = np.linalg.norm(n)
        if L < 1e-12: continue
        n /= L
        for tri, nn in (((a, b, c), n), ((a, c, b), -n)):   # both sides: the card is a single sheet
            for v in tri:
                I.append(len(V)); V.append(v); N.append(nn); UV.append(uv)
V = np.array(V, np.float32); N = np.array(N, np.float32); UV = np.array(UV, np.float32)
with open(os.path.join(OUT, "scp178.mesh"), "wb") as fh:
    fh.write(struct.pack("<ii", len(V), len(I)))
    fh.write(V.tobytes()); fh.write(N.tobytes()); fh.write(UV.tobytes())
    fh.write(np.array(I, np.int32).tobytes())
red = V[np.isclose(UV[:, 0], 2.5 / 4)]
print("scp178:", len(V), "verts,", len(I) // 3, "tris; min", V.min(0).round(3), "max", V.max(0).round(3), "red lens x", red[:, 0].mean().round(3))
