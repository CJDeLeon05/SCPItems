"""SCP-427's locket: "Locket Necklace" by Chrismueck (https://sketchfab.com/3d-models/locket-necklace-f506b4a0cc9346f9acd9d7fff508382e),
CC BY 4.0, itself based on "Silver Locket Necklace" by Heledahn (https://sketchfab.com/3d-models/silver-locket-necklace-faa03daeacf741d59c3d2de3e3e4ea6e),
CC BY 4.0. Changes: taken off the neck and laid flat (chain loop on the floor, locket lying face up at its front),
the locket enlarged, the chain's see-through gaps painted dark, texture reduced.

python convert_427.py <scene.gltf> <out dir>
Writes scp427.mesh/_albedo/_normal. Game: metres, y up, the locket at the front (+z)."""
import os, struct, sys
import numpy as np
from PIL import Image
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import gltf_skinned

SRC, OUT = sys.argv[1:3]
PENDANT = 1.6          # the locket itself, bigger than life
CHAIN_FLAT = 0.25      # how much of the chain's sag is kept once it's lying down

p = gltf_skinned.load(SRC)[0]
P, N, UV, I = p["P"].copy(), p["N"].copy(), p["UV"].copy(), p["I"].reshape(-1, 3)

# ---- pieces: weld by position (UV seams split vertices), then connected parts
keys = {}; w = np.array([keys.setdefault(tuple(np.round(v, 5)), len(keys)) for v in P])
par = list(range(len(keys)))
def find(a):
    while par[a] != a: par[a] = par[par[a]]; a = par[a]
    return a
for t in I:
    for a, b in ((t[0], t[1]), (t[1], t[2])):
        ra, rb = find(w[a]), find(w[b])
        if ra != rb: par[ra] = rb
comp = np.array([find(x) for x in w])
sizes = {c: np.ptp(P[comp == c], 0).max() for c in np.unique(comp)}
chain = comp == max(sizes, key=sizes.get)
pend = ~chain                                    # the locket and the little ring that holds it

def rot_x(V, deg, about):
    a = np.radians(deg); c, s = np.cos(a), np.sin(a)
    V = V - about
    return np.c_[V[:, 0], V[:, 1] * c - V[:, 2] * s, V[:, 1] * s + V[:, 2] * c] + about

# ---- chain: tip the loop level (it rises toward the back of the neck), then let most of the sag out
C = P[chain]
front = C[np.argmax(C[:, 2])]; back = C[np.argmin(C[:, 2])]
tilt = np.degrees(np.arctan2(back[1] - front[1], front[2] - back[2]))
tilt = min((tilt, -tilt), key=lambda t: abs(rot_x(back[None], t, front)[0, 1] - front[1]))   # whichever way brings the back down
P[chain] = rot_x(C, tilt, front); N[chain] = rot_x(N[chain], tilt, np.zeros(3))
C = P[chain]; P[chain, 1] = front[1] + (C[:, 1] - front[1]) * CHAIN_FLAT
N[chain] = N[chain] * np.array([CHAIN_FLAT, 1, CHAIN_FLAT])   # squashing y: normals scale by the inverse, i.e. x and z by CHAIN_FLAT
N[chain] /= np.linalg.norm(N[chain], axis=1, keepdims=True)

# ---- locket: swing it up from hanging to lying face up, pointing forward from where it hangs
Q = P[pend]; top = Q[np.argmax(Q[:, 1])]
P[pend] = (rot_x(Q, -90, top) - top) * PENDANT + top
N[pend] = rot_x(N[pend], -90, np.zeros(3))
# Sit it on the chain's front.
P[pend] += front - top + np.array([0, 0.002, 0])

# ---- glTF -> game: (x, y, -z) mirrors, so turn half round as well -> (-x, y, z); winding stays as the source's
P = P * np.array([-1, 1, 1]); N = N * np.array([-1, 1, 1])
I = I[:, [0, 2, 1]]                             # the x flip mirrors: swap winding to keep faces outward
lo, hi = P.min(0), P.max(0)
P -= np.array([(lo[0] + hi[0]) / 2, lo[1], (lo[2] + hi[2]) / 2])

# ---- texture: no see-through in game, so the chain's gaps become dark shadow between the links
im = Image.open(p["tex"]).convert("RGBA").resize((1024, 1024), Image.LANCZOS)
a = np.asarray(im).astype(np.float32) / 255
rgb = a[..., :3] * np.array([0.78, 0.79, 0.82])                  # white -> silver
gap = np.array([0.12, 0.12, 0.13])
rgb = rgb * a[..., 3:] + gap * (1 - a[..., 3:])
Image.fromarray((rgb * 255).round().astype(np.uint8)).save(os.path.join(OUT, "scp427_albedo.png"))
Image.open(p["ntex"]).convert("RGB").resize((512, 512), Image.LANCZOS).save(os.path.join(OUT, "scp427_normal.png"))

UVg = np.c_[UV[:, 0], 1 - UV[:, 1]]          # glTF v runs down the image; Unity's runs up
with open(os.path.join(OUT, "scp427.mesh"), "wb") as fh:
    fh.write(struct.pack("<ii", len(P), I.size))
    fh.write(P.astype(np.float32).tobytes()); fh.write(N.astype(np.float32).tobytes()); fh.write(UVg.astype(np.float32).tobytes())
    fh.write(I.astype(np.int32).tobytes())
print("scp427:", len(P), "verts,", len(I), "tris; min", P.min(0).round(3), "max", P.max(0).round(3), "chain tilt", round(tilt, 1))
