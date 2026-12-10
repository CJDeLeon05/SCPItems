"""SCP-448's scary head from Swan's "Clown Head - Halloween 3D Model" (Sketchfab, CC BY 4.0; see CREDITS.md).

python convert_448_scary.py <scene.gltf> <assets dir> 1

The shipped head was first cut to a quarter of its triangles (Blender, Decimate ratio 0.25, re-exported as glTF).

Fits the head into the space the happy head takes (scp448_happy.mesh, already in the assets): same height, the
same top and centre, facing +z. Writes scp448_scary.mesh and its albedo, with a flat normal map so it isn't palette-shaded."""
import gzip, os, struct, sys
import numpy as np
from PIL import Image
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import gltf_skinned

SRC, OUT = sys.argv[1:3]
turns = int(sys.argv[3]) if len(sys.argv) > 3 else 0

def read_mesh(path):
    b = open(path, "rb").read()
    if b[:2] == b"\x1f\x8b": b = gzip.decompress(b)
    nv, ni = struct.unpack("<ii", b[:8])
    return np.frombuffer(b, "<f4", nv * 3, 8).reshape(-1, 3)

H = read_mesh(os.path.join(OUT, "scp448_happy.mesh"))
hlo, hhi = H.min(0), H.max(0)
p = gltf_skinned.load(SRC)[0]
P, N, UV, I = p["P"].copy(), p["N"].copy(), p["UV"], p["I"].reshape(-1, 3)
# glTF -> game: mirror x, then quarter turns about y to face +z.
P[:, 0] *= -1; N[:, 0] *= -1; I = I[:, [0, 2, 1]]
for _ in range(turns % 4):
    P = np.c_[P[:, 2], P[:, 1], -P[:, 0]]; N = np.c_[N[:, 2], N[:, 1], -N[:, 0]]
lo, hi = P.min(0), P.max(0)
s = (hhi[1] - hlo[1]) * 1.1 / (hi[1] - lo[1])                        # the happy head with its hat, a little bigger
P = (P - np.array([(lo[0] + hi[0]) / 2, hi[1], (lo[2] + hi[2]) / 2])) * s
P += np.array([(hlo[0] + hhi[0]) / 2, hhi[1], (hlo[2] + hhi[2]) / 2])
img = Image.open(p["tex"]).convert("RGB").resize((512, 512), Image.LANCZOS)
img.save(os.path.join(OUT, "scp448_scary_albedo.png"))
Image.new("RGB", (4, 4), (128, 128, 255)).save(os.path.join(OUT, "scp448_scary_normal.png"))
with open(os.path.join(OUT, "scp448_scary.mesh"), "wb") as fh:
    fh.write(struct.pack("<ii", len(P), I.size))
    for a in (P, N, np.c_[UV[:, 0], 1 - UV[:, 1]]): fh.write(a.astype(np.float32).tobytes())
    fh.write(I.astype(np.int32).tobytes())
print(f"scp448_scary: {len(P)} verts, {len(I)} tris, {P.min(0).round(3)} .. {P.max(0).round(3)}")
