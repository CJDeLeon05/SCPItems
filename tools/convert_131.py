"""SCP-131's eye pods: "SCP-131-A (Not Rigged)" and "SCP-131-B (Not Rigged)" by rosytoonz (https://sketchfab.com/rosytoonz),
CC BY 4.0. Changes: the see-through cornea left out, the eyeball split off so it can turn, scaled down, texture reduced.

python convert_131.py <A scene.gltf> <B scene.gltf> <out dir>
Writes scp131a_body, scp131b_body (body + wheel) and scp131_eye (shared). Game: metres, y up, the eye looking +z.
Prints the eyeball's centre for the code's pivot."""
import os, struct, sys
import numpy as np
from PIL import Image
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import gltf_skinned

A, B, OUT = sys.argv[1:4]
HEIGHT = 0.33
WHEEL, EYE, BODY = 0, 1, 3      # part 2 is the cornea shell

def save(name, parts, k, off, tex_from):
    P, N, UV, I = [], [], [], []
    for p in parts:
        I.append(p["I"].reshape(-1, 3) + sum(len(x) for x in P)); P.append(p["P"]); N.append(p["N"]); UV.append(p["UV"])
    P, N, UV, I = np.vstack(P), np.vstack(N), np.vstack(UV), np.vstack(I)
    # glTF -> game: (x, y, -z) mirrors, so turn half round as well -> (-x, y, z); winding swapped for the mirror
    P = P * np.array([-1, 1, 1]) * k - off; N = N * np.array([-1, 1, 1]); I = I[:, [0, 2, 1]]
    UVg = np.c_[UV[:, 0], 1 - UV[:, 1]]
    with open(os.path.join(OUT, name + ".mesh"), "wb") as fh:
        fh.write(struct.pack("<ii", len(P), I.size))
        for a in (P, N, UVg): fh.write(a.astype(np.float32).tobytes())
        fh.write(I.astype(np.int32).tobytes())
    Image.open(tex_from["tex"]).convert("RGB").resize((1024, 1024), Image.LANCZOS).save(os.path.join(OUT, name + "_albedo.png"))
    Image.open(tex_from["ntex"]).convert("RGB").resize((512, 512), Image.LANCZOS).save(os.path.join(OUT, name + "_normal.png"))
    print(name + ":", len(P), "verts,", len(I), "tris; min", P.min(0).round(3), "max", P.max(0).round(3))

pa, pb = gltf_skinned.load(A), gltf_skinned.load(B)
allP = np.vstack([pa[i]["P"] for i in (WHEEL, EYE, BODY)]) * np.array([-1, 1, 1])
k = HEIGHT / np.ptp(allP[:, 1])
lo, hi = allP.min(0) * k, allP.max(0) * k
off = np.array([(lo[0] + hi[0]) / 2, lo[1], (lo[2] + hi[2]) / 2])
save("scp131a_body", [pa[BODY], pa[WHEEL]], k, off, pa[BODY])
save("scp131b_body", [pb[BODY], pb[WHEEL]], k, off, pb[BODY])
save("scp131_eye", [pa[EYE]], k, off, pa[EYE])
E = pa[EYE]["P"] * np.array([-1, 1, 1]) * k - off
print("eye centre", ((E.min(0) + E.max(0)) / 2).round(4), "radius", (np.ptp(E, 0) / 2).round(4))
