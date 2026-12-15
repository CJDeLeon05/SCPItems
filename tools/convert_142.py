"""SCP-142 from doomsentinel's "Vintage Slot Machine" (Sketchfab, CC BY 4.0; see CREDITS.md).

python convert_142.py <scene.gltf> <out dir>

The source is one mesh. Split into the parts Scp142.cs animates: the three reels (the faces textured with the reel
strip, grouped by x), the lever (the piece standing out past the cabinet's side) and the body (the rest). The machine
stands on a wooden stand built here (scp142_stand, with the bet tray on its front). Game: metres, y up, front +z.
Prints the constants Scp142.cs uses."""
import os, struct, sys
import numpy as np
from PIL import Image
HERE = os.path.dirname(os.path.abspath(__file__)); sys.path.insert(0, HERE)
import gltf_skinned
import make_props as mp

SRC, OUT = sys.argv[1:3]
STAND, HEIGHT = 0.62, 0.74            # the stand's height, the machine's
src = gltf_skinned.load(SRC)[0]
Image.MAX_IMAGE_PIXELS = None

P = src["P"] * np.array([-1, 1, 1]); N = src["N"] * np.array([-1, 1, 1])   # glTF -> game (a mirror; triangles flip below)
I = src["I"].reshape(-1, 3)[:, [0, 2, 1]]
P = P * (HEIGHT / np.ptp(P[:, 1]))
lo, hi = P.min(0), P.max(0)
P -= np.array([(lo[0] + hi[0]) / 2, lo[1] - STAND, (lo[2] + hi[2]) / 2])
UV = np.c_[src["UV"][:, 0], 1 - src["UV"][:, 1]]
if P[np.argmax(np.abs(N[:, 2]) * (P[:, 2] > 0))][2] < 0: pass


def pieces(I):
    key = np.round(P / 1e-4).astype(np.int64)
    _, w = np.unique(key, axis=0, return_inverse=True); w = w.ravel()
    par = np.arange(w.max() + 1)
    def f(x):
        while par[x] != x: par[x] = par[par[x]]; x = par[x]
        return x
    for a, b, c in w[I]:
        for u, v in ((a, b), (b, c)):
            ru, rv = f(u), f(v)
            if ru != rv: par[ru] = rv
    root = np.array([f(x) for x in range(len(par))])[w][I[:, 0]]
    return [np.where(root == r)[0] for r in np.unique(root)]


# Pieces: the reels are the three drums textured from the reel strip (the texture's left edge); the lever is the piece
# furthest out at the side; everything else is the body.
uvs = src["UV"]
comps = pieces(I)
reel_groups, lever_t = [], None
for comp in comps:
    vi = np.unique(I[comp])
    if len(comp) >= 20 and uvs[vi, 0].max() < 0.07 and np.ptp(P[vi, 1]) > 0.15: reel_groups.append(comp)
assert len(reel_groups) == 3, len(reel_groups)
reel_t = np.concatenate(reel_groups)
lever_t = min(comps, key=lambda c: P[np.unique(I[c]), 0].min())
taken = np.zeros(len(I), bool); taken[reel_t] = True; taken[lever_t] = True
body_t = np.where(~taken)[0]
# centre on the cabinet (not counting the lever)
bq = P[np.unique(I[body_t])]
P -= np.array([(bq[:, 0].min() + bq[:, 0].max()) / 2, 0.0, (bq[:, 2].min() + bq[:, 2].max()) / 2])
body_xmax = np.abs(P[np.unique(I[body_t]), 0]).max()
cx = None


def write(name, tris, tex=True):
    idx = np.unique(I[tris]); remap = -np.ones(len(P), np.int64); remap[idx] = np.arange(len(idx))
    with open(os.path.join(OUT, name + ".mesh"), "wb") as fh:
        fh.write(struct.pack("<ii", len(idx), tris.size * 3))
        for a in (P[idx], N[idx], UV[idx]): fh.write(a.astype(np.float32).tobytes())
        fh.write(remap[I[tris]].astype(np.int32).tobytes())
    q = P[idx]; print(f"{name}: {len(idx)} verts, {len(tris)} tris, {q.min(0).round(3)} .. {q.max(0).round(3)}")
    return q


alb = Image.open(src["tex"]).convert("RGB"); nrm = Image.open(src["ntex"]).convert("RGB") if src.get("ntex") else None
def textures(name, px):
    alb.resize((px, px), Image.LANCZOS).save(os.path.join(OUT, name + "_albedo.png"))
    if nrm: nrm.resize((px, px), Image.LANCZOS).save(os.path.join(OUT, name + "_normal.png"))

Pb = write("scp142_body", body_t); textures("scp142_body", 1024)
reel_c = []
for k, g in enumerate(sorted(reel_groups, key=lambda g: P[np.unique(I[g]), 0].mean())):
    q = write(f"scp142_reel{k}", g); textures(f"scp142_reel{k}", 512)
    # the axle: the reel's centre in y and z (a drum turning about x)
    reel_c.append(((q[:, 0].min() + q[:, 0].max()) / 2, (q[:, 1].min() + q[:, 1].max()) / 2, (q[:, 2].min() + q[:, 2].max()) / 2))
Pl = write("scp142_lever", lever_t); textures("scp142_lever", 512)
side = np.sign(Pl[:, 0].mean())
hub = Pl[np.argsort(Pl[:, 1])[:20]]                                  # it turns about its lowest point, at the side
lever_at = (hub[:, 0].mean(), hub[:, 1].mean(), hub[:, 2].mean())

# the stand, and the bet tray on its front
top = Pb[:, 1].max(); w, d = np.ptp(Pb[:, 0]), np.ptp(Pb[:, 2])
wood, chrome, black = (90, 55, 30), (190, 190, 185), (25, 25, 28)
p = mp.Prop(512)
mp.box(p, (w + 0.04, STAND, d + 0.04), "wood", wood, mp.T((0, STAND / 2, (Pb[:, 2].min() + Pb[:, 2].max()) / 2)), r=0.02)
# the bet tray: a wooden shelf with a chrome rim on the front of the stand, under the payout cups
fz = (Pb[:, 2].min() + Pb[:, 2].max()) / 2 + (d + 0.04) / 2          # the stand's front
TW, TD, TY = 0.34, 0.22, 0.46                                       # width, depth, floor height
tz = fz + TD / 2 - 0.01
mp.box(p, (TW, 0.024, TD), "wood", wood, mp.T((0, TY - 0.012, tz)), r=0.006)
for sx in (-1, 1):
    mp.box(p, (0.012, 0.05, TD), "metal", chrome, mp.T((sx * (TW / 2 - 0.006), TY + 0.022, tz)), r=0.004)
    mp.box(p, (0.022, 0.10, 0.12), "wood", wood, mp.T((sx * 0.11, TY - 0.07, fz + 0.05)), r=0.004)      # brackets
mp.box(p, (TW, 0.05, 0.012), "metal", chrome, mp.T((0, TY + 0.022, fz + TD - 0.016)), r=0.004)
p.save(OUT, "scp142_stand", keep=True)

front = Pb[:, 2].max()
print("\n// for Scp142.cs")
print("ReelX = { " + ", ".join(f"{c[0]:.4f}f" for c in reel_c) + " }")
print(f"ReelY = {np.mean([c[1] for c in reel_c]):.4f}f, ReelZ = {np.mean([c[2] for c in reel_c]):.4f}f")
print(f"LeverAt = new Vector3({lever_at[0]:.4f}f, {lever_at[1]:.4f}f, {lever_at[2]:.4f}f)")
print(f"Hopper = new Vector3(0f, {TY + 0.1:.4f}f, {tz:.4f}f), tray {TW} x {TD}, floor {TY}")
print(f"Payout = new Vector3(0f, {STAND + 0.05:.4f}f, {front + 0.12:.4f}f)")
print(f"PlaceHalf = new Vector3({(w + 0.04) / 2 + 0.02:.3f}f, {(Pb[:, 1].max() + 0.05) / 2:.3f}f, {(d + 0.04) / 2 + 0.02:.3f}f)")
