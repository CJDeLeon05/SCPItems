"""SCP-789-J: the toilet out of SCP: Containment Breach's WC room (room2toilets_opt.rmesh), as a game prop.

python convert_789.py <room2toilets_opt.rmesh> <metal.jpg> <out dir> [height m]
Takes the metal surface's triangles inside the first toilet's box, turns it so the tank is at the back (-z), scales it to a
height, stands it on y=0 and centres it. RMesh is Blitz3D: left-handed, y up, like Unity, so positions and winding carry
straight over; only v flips. No normal map, so a flat one is written."""
import os, struct, sys
import numpy as np
from PIL import Image

def read_rmesh(path):
    b = open(path, "rb").read(); o = 0
    def i():
        nonlocal o; v = struct.unpack_from("<i", b, o)[0]; o += 4; return v
    def s():
        nonlocal o; n = i(); v = b[o:o + n].decode("latin1"); o += n; return v
    s(); surfs = []
    for _ in range(i()):
        tex = []
        for _ in range(2):
            fl = b[o]; o += 1; tex.append(s() if fl else "")
        nv = i(); V = np.frombuffer(b, np.dtype([("p", "<3f4"), ("uv", "<2f4"), ("lm", "<2f4"), ("c", "u1", 3)]), nv, o); o += V.itemsize * nv
        nt = i(); T = np.frombuffer(b, "<i4", nt * 3, o).reshape(-1, 3); o += 12 * nt
        surfs.append((tex[1], V["p"].astype(np.float64), V["uv"].astype(np.float64), T))
    return surfs

src, tex, OUT = sys.argv[1:4]
height = float(sys.argv[4]) if len(sys.argv) > 4 else 0.9
lo, hi = np.array([840, -1, -200]), np.array([1000, 200, 0])          # the toilet nearest the door
P, UV, I = [], [], []
for name, V, uv, T in read_rmesh(src):
    if name != "metal.jpg": continue
    keep = T[np.all((V[T] >= lo) & (V[T] <= hi), axis=(1, 2))]
    if not len(keep): continue
    used, inv = np.unique(keep, return_inverse=True)
    I.append(inv.reshape(-1, 3) + sum(len(p) for p in P)); P.append(V[used]); UV.append(uv[used])
P, UV, I = np.vstack(P), np.vstack(UV), np.vstack(I)

# Tank at the back: the tallest part's side of the box goes to -z.
c = (P.min(0) + P.max(0)) / 2
top = P[P[:, 1] > P[:, 1].max() - 10].mean(0) - c
yaw = np.arctan2(top[0], top[2])          # turn so `top` points along -z
ang = np.pi - yaw
R = np.array([[np.cos(ang), 0, np.sin(ang)], [0, 1, 0], [-np.sin(ang), 0, np.cos(ang)]])
P = (P - c) @ R.T
P *= height / np.ptp(P[:, 1])
mn, mx = P.min(0), P.max(0)
P -= np.array([(mn[0] + mx[0]) / 2, mn[1], (mn[2] + mx[2]) / 2])

N = np.zeros_like(P)
f = np.cross(P[I[:, 1]] - P[I[:, 0]], P[I[:, 2]] - P[I[:, 0]])
for k in range(3): np.add.at(N, I[:, k], f)
N /= np.maximum(np.linalg.norm(N, axis=1, keepdims=True), 1e-9)
UVu = np.c_[UV[:, 0], 1 - UV[:, 1]]
with open(os.path.join(OUT, "scp789j.mesh"), "wb") as fh:
    fh.write(struct.pack("<ii", len(P), I.size))
    for a in (P, N, UVu): fh.write(a.astype(np.float32).tobytes())
    fh.write(I.astype(np.int32).tobytes())
Image.open(tex).convert("RGB").resize((512, 512), Image.LANCZOS).save(os.path.join(OUT, "scp789j_albedo.png"))
Image.new("RGB", (8, 8), (128, 128, 255)).save(os.path.join(OUT, "scp789j_normal.png"))
print(f"scp789j: {len(P)} verts, {len(I)} tris; size {np.ptp(P, 0).round(3)}; tank was at {top.round(0)}; uv range {UV.min(0).round(2)}..{UV.max(0).round(2)}")
