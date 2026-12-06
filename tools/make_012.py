"""SCP-012's sheet of music: a thin sheet, lying flat, its top showing the unfinished score from SCP: Containment
Breach's GFX/map/scp-012_0..3.jpg (Regalis11/scpcb, CC BY-SA 3.0). Those four are the same desk atlas as the score
gets further written; the sheet in its top left corner is the one being written. Each stage is cut out as its own
texture (scp012_0..3_albedo.png), the sheet's mesh maps the whole texture.

python make_012.py <dir with scp-012_0..3.jpg> <out dir>"""
import os, struct, sys
import numpy as np
from PIL import Image

src, OUT = sys.argv[1:3]
W, L, T = 0.15, 0.30, 0.003          # metres: width (x), length (z), thickness (y)
CROP = (0.018, 0.105, 0.312, 0.705)  # the written sheet in the atlas: left, top, right, bottom (fractions)

for i in range(4):
    name = next(f for f in os.listdir(src) if f.endswith("scp-012_%d.jpg" % i))
    im = Image.open(os.path.join(src, name)).convert("RGB")
    w, h = im.size
    box = tuple(int(round(c * (w if k % 2 == 0 else h))) for k, c in enumerate(CROP))
    im.crop(box).resize((256, 512), Image.LANCZOS).save(os.path.join(OUT, "scp012_%d_albedo.png" % i))

P, N, UV, I = [], [], [], []
def quad(corners, n, uvs):
    b = len(P); P.extend(corners); N.extend([n] * 4); UV.extend(uvs); I.extend([b, b + 1, b + 2, b, b + 2, b + 3])
x, z, y = W / 2, L / 2, T
blank = [(0.02, 0.98)] * 4                                     # bare paper from the sheet's bottom edge
# top (+y): clockwise seen from above, the score reading up the sheet (+z is its top)
quad([(-x, y, -z), (-x, y, z), (x, y, z), (x, y, -z)], (0, 1, 0), [(0, 0), (0, 1), (1, 1), (1, 0)])
quad([(-x, 0, -z), (x, 0, -z), (x, 0, z), (-x, 0, z)], (0, -1, 0), blank)
quad([(-x, 0, -z), (-x, y, -z), (x, y, -z), (x, 0, -z)], (0, 0, -1), blank)
quad([(x, 0, z), (x, y, z), (-x, y, z), (-x, 0, z)], (0, 0, 1), blank)
quad([(-x, 0, z), (-x, y, z), (-x, y, -z), (-x, 0, -z)], (-1, 0, 0), blank)
quad([(x, 0, -z), (x, y, -z), (x, y, z), (x, 0, z)], (1, 0, 0), blank)
P, N, UV, I = np.array(P), np.array(N, float), np.array(UV), np.array(I)
with open(os.path.join(OUT, "scp012.mesh"), "wb") as fh:
    fh.write(struct.pack("<ii", len(P), I.size))
    for a in (P, N, UV): fh.write(a.astype(np.float32).tobytes())
    fh.write(I.astype(np.int32).tobytes())
print("scp012:", len(P), "verts,", len(I) // 3, "tris")
