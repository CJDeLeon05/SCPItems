"""SCP-261 from RackRibs' "Vending Machine" (Sketchfab, CC BY 4.0; see CREDITS.md).

python convert_261.py <scene.gltf> <out dir> [turn]

Two parts: scp261 (the printed cabinet) and scp261_base (its plain dark plinth, given a flat dark texture).
"turn" = quarter turns about y to bring the front to +z. Game: metres, y up, 1.85 m tall, base at y 0, centred.
Prints the size, for Scp261.cs's PlaceHalf."""
import os, struct, sys
import numpy as np
from PIL import Image
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import gltf_skinned

SRC, OUT = sys.argv[1:3]
TURN = int(sys.argv[3]) if len(sys.argv) > 3 else 0
HEIGHT = 1.85
prims = gltf_skinned.load(SRC)

allP = np.vstack([p["P"] for p in prims]) * np.array([-1, 1, 1])
S = HEIGHT / np.ptp(allP[:, 1])


def game(P, N):
    P = P * np.array([-1, 1, 1]); N = N * np.array([-1, 1, 1])       # glTF -> game: a mirror (triangles flip below)
    for _ in range(TURN % 4):                                         # a quarter turn about y: (x, z) -> (z, -x)
        P = np.c_[P[:, 2], P[:, 1], -P[:, 0]]; N = np.c_[N[:, 2], N[:, 1], -N[:, 0]]
    return P * S, N


lo = np.min([game(p["P"], p["N"])[0].min(0) for p in prims], 0)
hi = np.max([game(p["P"], p["N"])[0].max(0) for p in prims], 0)
centre = np.array([(lo[0] + hi[0]) / 2, lo[1], (lo[2] + hi[2]) / 2])

for prim, name in zip(prims, ("scp261", "scp261_base")):
    P, N = game(prim["P"], prim["N"]); P = P - centre
    I = prim["I"].reshape(-1, 3)[:, [0, 2, 1]]
    # this model's UVs already run up the image (its photo comes out upside down with the usual flip)
    UV = np.c_[prim["UV"][:, 0], prim["UV"][:, 1]] if prim.get("UV") is not None else np.zeros((len(P), 2))
    if prim.get("tex"):
        Image.open(prim["tex"]).convert("RGB").resize((1024, 1024), Image.LANCZOS).save(os.path.join(OUT, name + "_albedo.png"))
    else:
        c = tuple(int(255 * min(1.0, max(0.0, v)) ** (1 / 2.2)) for v in (prim.get("color") or (0.02, 0.02, 0.02))[:3])
        Image.new("RGB", (16, 16), c).save(os.path.join(OUT, name + "_albedo.png"))
    # a flat normal map: without one the game treats it as a flat-colour prop and draws the photo blocky
    Image.new("RGB", (16, 16), (128, 128, 255)).save(os.path.join(OUT, name + "_normal.png"))
    with open(os.path.join(OUT, name + ".mesh"), "wb") as fh:
        fh.write(struct.pack("<ii", len(P), I.size))
        for a in (P, N, UV): fh.write(a.astype(np.float32).tobytes())
        fh.write(I.astype(np.int32).tobytes())
    print(f"{name}: {len(P)} verts, {len(I)} tris, {P.min(0).round(3)} .. {P.max(0).round(3)}")
print("size", (hi - lo).round(3))
