"""SCP-448 from Tesni Evans' "Jack-In-The-Box" (Sketchfab, CC BY 4.0; see CREDITS.md).

python convert_448.py <scene.gltf> <out dir>

The source is one mesh in its popped pose, so it is split by connected pieces into the six parts Scp448.cs animates:
box (with its front badge), lid (turned shut), crank, spring (popped length, compressed in game), and the head
(head, ruff, hat, pompom) moved down into the box. The scary head comes from convert_448_scary.py.
Game: metres, y up, box 0.15 m, base at y 0, centred. Prints the pivot constants Scp448.cs uses."""
import os, struct, sys
import numpy as np
from PIL import Image, ImageEnhance
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import gltf_skinned

SRC, OUT = sys.argv[1:3]
prims = gltf_skinned.load(SRC)


def pieces(p):
    """Connected pieces of a primitive (vertices welded by position): list of triangle index arrays."""
    P, I = p["P"], p["I"].reshape(-1, 3)
    key = np.round(P / (np.ptp(P, 0).max() * 1e-4)).astype(np.int64)
    _, w = np.unique(key, axis=0, return_inverse=True); w = w.ravel()
    par = np.arange(w.max() + 1)
    def f(x):
        while par[x] != x: par[x] = par[par[x]]; x = par[x]
        return x
    for a, b, c in w[I]:
        for u, v in ((a, b), (b, c)):
            ru, rv = f(u), f(v)
            if ru != rv: par[ru] = rv
    root = np.array([f(x) for x in range(len(par))])[w]
    tri_root = root[I[:, 0]]
    return [I[tri_root == r] for r in np.unique(tri_root)]


src = prims[0]
P0 = src["P"]
parts = {"box": [], "lid": [], "spring": [], "head": []}
for tris in pieces(src):
    q = P0[np.unique(tris)]
    lo, hi = q.min(0), q.max(0)
    if hi[0] < -0.005 and lo[1] > 0.015: parts["lid"].append(tris)          # the open lid, standing up at -x
    elif lo[1] > 0.025: parts["head"].append(tris)                          # head, ruff, hat, pompom
    elif len(np.unique(tris)) > 4000: parts["spring"].append(tris)          # the dense coil
    else: parts["box"].append(tris)                                          # box and the badge on its front
assert all(parts.values()), {k: len(v) for k, v in parts.items()}

# Source frame: box centre and size, so everything is placed relative to the box.
bq = P0[np.unique(np.vstack(parts["box"]))]
blo, bhi = bq.min(0), bq.max(0)
centre = np.array([(blo[0] + bhi[0]) / 2, blo[1], (blo[2] + bhi[2]) / 2])
S = 0.15 / (bhi[1] - blo[1])


def to_game(P, N):
    """glTF -> game: mirror x (the handedness change), then turn a quarter about y so the lid's hinge is at the back
    (-z) and the crank on the side. A proper rotation after the one mirror, so triangles flip once."""
    P = (P - centre) * S
    P = P * np.array([-1, 1, 1]); N = N * np.array([-1, 1, 1])
    # quarter turn: +x -> -z, -z -> -x  (x, z) -> (z, -x)
    P = np.c_[P[:, 2], P[:, 1], -P[:, 0]]; N = np.c_[N[:, 2], N[:, 1], -N[:, 0]]
    return P, N


def rot_axis(P, axis, ang, about):
    c, s = np.cos(ang), np.sin(ang)
    x, y, z = axis
    R = np.array([[c + x * x * (1 - c), x * y * (1 - c) - z * s, x * z * (1 - c) + y * s],
                  [y * x * (1 - c) + z * s, c + y * y * (1 - c), y * z * (1 - c) - x * s],
                  [z * x * (1 - c) - y * s, z * y * (1 - c) + x * s, c + z * z * (1 - c)]])
    return (P - about) @ R.T + about, R


def write(name, prim, tris, tex_px, move=None, tex_fn=None):
    idx = np.unique(tris); remap = -np.ones(len(prim["P"]), np.int64); remap[idx] = np.arange(len(idx))
    P, N = to_game(prim["P"][idx], prim["N"][idx])
    if move: P, N = move(P, N)
    UV = prim["UV"][idx]; I = remap[tris][:, [0, 2, 1]]
    img = Image.open(prim["tex"]).convert("RGB").resize((tex_px, tex_px), Image.LANCZOS)
    if tex_fn: img = tex_fn(img)
    img.save(os.path.join(OUT, name + "_albedo.png"))
    if prim.get("ntex"):
        Image.open(prim["ntex"]).convert("RGB").resize((tex_px, tex_px), Image.LANCZOS).save(os.path.join(OUT, name + "_normal.png"))
    UVg = np.c_[UV[:, 0], 1 - UV[:, 1]]
    with open(os.path.join(OUT, name + ".mesh"), "wb") as fh:
        fh.write(struct.pack("<ii", len(P), I.size))
        for a in (P, N, UVg): fh.write(a.astype(np.float32).tobytes())
        fh.write(I.astype(np.int32).tobytes())
    print(f"{name}: {len(P)} verts, {len(I)} tris, {P.min(0).round(3)} .. {P.max(0).round(3)}")
    return P


B = np.vstack(parts["box"])
Pb = write("scp448_box", src, B, 512)
top = Pb[:, 1].max()

# Lid: find its hinge (the edge nearest the box's back top) and swing it shut, flat on the box.
L = np.vstack(parts["lid"])
Pl, _ = to_game(P0[np.unique(L)], src["N"][np.unique(L)])
bottom = Pl[Pl[:, 1] < Pl[:, 1].min() + 0.004]
hinge = np.array([0.0, Pl[:, 1].min(), bottom[:, 2].mean()])
up = Pl[np.argmax(Pl[:, 1])] - hinge                                # hinge -> far edge, leaning back
shut = -np.arctan2(up[1], up[2])                                     # turn it forward to lie along +z
def close_lid(P, N):
    best = None
    for sgn in (1, -1):
        P2, R = rot_axis(P, (1.0, 0.0, 0.0), sgn * shut, hinge)
        if best is None or P2[:, 2].mean() > best[0][:, 2].mean(): best = (P2, R)
    P2, R = best
    P2[:, 1] += top - P2[:, 1].min()
    return P2, N @ R.T
Plid = write("scp448_lid", src, L, 256, close_lid)

# Spring: popped length; the game squeezes it from its base.
Sp = np.vstack(parts["spring"])
Psp = write("scp448_spring", src, Sp, 256)
sp_base, sp_top = Psp[:, 1].min(), Psp[:, 1].max()

# Head: folded down so its top sits just under the lid.
H = np.vstack(parts["head"])
Ph0, _ = to_game(P0[np.unique(H)], src["N"][np.unique(H)])
drop = Ph0[:, 1].max() - (top - 0.008)
def fold(P, N): return P - np.array([0.0, drop, 0.0]), N
write("scp448_happy", src, H, 512, fold)
def bloody(img):
    img = ImageEnhance.Color(img).enhance(0.25)
    img = ImageEnhance.Brightness(img).enhance(0.55)
    a = np.asarray(img).astype(float); a[..., 0] = np.minimum(255, a[..., 0] * 1.6 + 25); a[..., 2] *= 0.7
    return Image.fromarray(a.astype(np.uint8))
# The scary head is Swan's clown head: tools/convert_448_scary.py, run after this.

# Crank: its own primitive and texture.
cr = prims[1]
Pc = write("scp448_crank", cr, cr["I"].reshape(-1, 3), 256)
# axle: where it meets the box side
side_x = Pc[:, 0].mean()
axle = np.array([Pb[:, 0].max() if side_x > 0 else Pb[:, 0].min(), 0.0, 0.0])
near = Pc[np.argsort(np.abs(Pc[:, 0] - axle[0]))[:40]]
axle[1], axle[2] = near[:, 1].mean(), near[:, 2].mean()

spring_shut = (top - 0.105 - sp_base)
print("\n// for Scp448.cs")
print(f"LidHinge = new Vector3(0f, {hinge[1]:.4f}f, {hinge[2]:.4f}f)")
print(f"CrankAt = new Vector3({axle[0]:.4f}f, {axle[1]:.4f}f, {axle[2]:.4f}f)  // crank on the {'+' if side_x > 0 else '-'}x side")
print(f"SpringAt = new Vector3(0f, {sp_base:.4f}f, 0f); SpringLen = {sp_top - sp_base:.4f}f")
print(f"Rise = {drop:.4f}f")
