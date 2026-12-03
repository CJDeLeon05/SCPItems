"""SCP-1162's wall: "Horror-hole in the wall" by denis_cliofas (https://sketchfab.com/denis_cliofas), CC BY 4.0.
Changes: the floor and the lower tiles cut away to leave a block of wall around the hole, a plain plaster back and
sides added so it can be carried around, scaled down, texture reduced.

python convert_1162.py <scene.gltf> <out dir>
Writes scp1162.mesh/_albedo/_normal. Game: metres, y up, the hole facing +z. Prints where the hole ends up."""
import os, struct, sys
import numpy as np
from PIL import Image
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import gltf_skinned

SRC, OUT = sys.argv[1:3]
WIDTH = 0.82          # game width of the block
CUT = 0.82            # source height below which the wall is cut away (the hole starts at about 0.97)

p = gltf_skinned.load(SRC)[0]
P, N, UV, I = p["P"].copy(), p["N"].copy(), p["UV"].copy(), p["I"].reshape(-1, 3)
a, b, c = P[I[:, 0]], P[I[:, 1]], P[I[:, 2]]
fn = np.cross(b - a, c - a); fn /= np.linalg.norm(fn, axis=1, keepdims=True) + 1e-12
ctr = (a + b + c) / 3

# The wall stands at z about -0.45 facing +z; the tube runs back from it; the floor lies out in front.
keep = (ctr[:, 2] < -0.40) & (P[I].max(1)[:, 1] > CUT)
I = I[keep]
used = np.unique(I)
P[used, 1] = np.maximum(P[used, 1], CUT)           # what straddles the cut is pulled up onto it

# Hole: from the tube's faces (everything behind the wall plane).
tube = (ctr[keep][:, 2] < -0.50)
T = P[np.unique(I[tube])]
hole_lo, hole_hi = T.min(0), T.max(0)

# The block's box: the wall's extent, back to the end of the tube.
W = P[used]
lo = np.array([W[:, 0].min(), CUT, W[:, 2].min() - 0.01]); hi = np.array([W[:, 0].max(), W[:, 1].max(), W[:, 2].max()])
front = np.median(P[np.unique(I[~tube])][:, 2])
# A plaster texel for the added faces: the middle of a tube face's UVs.
plaster_uv = UV[I[tube]].mean(1)[len(T) // 3]

extra_P, extra_N, extra_I = [], [], []
def quad(c0, c1, c2, c3, n):
    base = len(P) + sum(len(x) for x in extra_P)
    extra_P.append(np.array([c0, c1, c2, c3])); extra_N.append(np.tile(n, (4, 1)))
    extra_I.append(np.array([[0, 1, 2], [0, 2, 3]]) + base)
x0, y0, z0 = lo; x1, y1, z1 = hi; zf = front - 0.002   # sides run from just behind the tiles to the back
# glTF winding is counter-clockwise seen from outside.
quad((x0, y0, z0), (x0, y1, z0), (x1, y1, z0), (x1, y0, z0), (0, 0, -1))      # back
quad((x0, y0, zf), (x0, y1, zf), (x0, y1, z0), (x0, y0, z0), (-1, 0, 0))      # left
quad((x1, y0, z0), (x1, y1, z0), (x1, y1, zf), (x1, y0, zf), (1, 0, 0))       # right
quad((x0, y1, z0), (x0, y1, zf), (x1, y1, zf), (x1, y1, z0), (0, 1, 0))       # top
quad((x0, y0, zf), (x0, y0, z0), (x1, y0, z0), (x1, y0, zf), (0, -1, 0))      # bottom
EP = np.vstack(extra_P)
P = np.vstack([P, EP]); N = np.vstack([N, np.vstack(extra_N)]); UV = np.vstack([UV, np.tile(plaster_uv, (len(EP), 1))])
I = np.vstack([I, np.vstack(extra_I)])

# Check the added quads face outward (glTF counter-clockwise from outside).
for q in extra_I:
    t = q[0]; n = np.cross(P[t[1]] - P[t[0]], P[t[2]] - P[t[0]]); cen = P[t].mean(0); mid = (lo + hi) / 2
    if np.dot(n, cen - mid) < 0: q[:] = q[:, [0, 2, 1]]
I = np.vstack([I[:-len(extra_I) * 2], np.vstack(extra_I)])

# Drop the vertices nothing uses, then glTF -> game: (-x, y, z) with the winding swapped for the mirror.
used = np.unique(I); remap = -np.ones(len(P), int); remap[used] = np.arange(len(used))
P, N, UV, I = P[used], N[used], UV[used], remap[I]
k = WIDTH / np.ptp(P[:, 0])
def to_game(V): return V * np.array([-1, 1, 1])
P = to_game(P) * k; N = to_game(N); I = I[:, [0, 2, 1]]
off = np.array([(P[:, 0].min() + P[:, 0].max()) / 2, P[:, 1].min(), (P[:, 2].min() + P[:, 2].max()) / 2])
P -= off
hl = to_game(hole_lo) * k - off; hh = to_game(hole_hi) * k - off
hlo, hhi = np.minimum(hl, hh), np.maximum(hl, hh)

im = Image.open(p["tex"]).convert("RGB").resize((1024, 1024), Image.LANCZOS); im.save(os.path.join(OUT, "scp1162_albedo.png"))
Image.open(p["ntex"]).convert("RGB").resize((512, 512), Image.LANCZOS).save(os.path.join(OUT, "scp1162_normal.png"))
UVg = np.c_[UV[:, 0], 1 - UV[:, 1]]
with open(os.path.join(OUT, "scp1162.mesh"), "wb") as fh:
    fh.write(struct.pack("<ii", len(P), I.size))
    for a in (P, N, UVg): fh.write(a.astype(np.float32).tobytes())
    fh.write(I.astype(np.int32).tobytes())
print("scp1162:", len(P), "verts,", len(I), "tris; min", P.min(0).round(3), "max", P.max(0).round(3))
print("hole min", hlo.round(3), "max", hhi.round(3), "front z", round(float((front * k) - off[2]), 3))
