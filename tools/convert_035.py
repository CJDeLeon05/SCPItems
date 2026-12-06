"""SCP-035's mask, cut out of SCP: Containment Breach's GFX/npcs/035.b3d (Regalis11/scpcb, CC BY-SA 3.0): the model is
the victim's body with the mask on its face, one mesh with two textures. The mask is the part drawn with 035.jpg.
Turned to face +z (the game's front), scaled to a height, centred on its middle (so it can sit on a face).

python convert_035.py <035.b3d> <035.jpg> <out dir> [height m]"""
import os, struct, sys
import numpy as np
from PIL import Image
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import convert_066

src, tex, OUT = sys.argv[1:4]
height = float(sys.argv[4]) if len(sys.argv) > 4 else 0.22
b = open(src, "rb").read()
names = [x.decode("latin-1") for x in b[b.index(b"TEXS") + 8:].split(b"\0")[:4]]
P, N, UV, I, _ = next(p for p in convert_066.read(src) if p[4] == 2)   # brush 2 is 035.jpg's
used = np.unique(I); remap = np.full(len(P), -1); remap[used] = np.arange(len(used))
P, N, UV, I = P[used], N[used], UV[used], remap[I]
P = P * np.array([-1, 1, -1]); N = N * np.array([-1, 1, -1])     # half a turn: its face looked down -z
P = P * (height / np.ptp(P[:, 1]))
P -= (P.min(0) + P.max(0)) / 2
UVu = np.c_[UV[:, 0], 1 - UV[:, 1]]
with open(os.path.join(OUT, "scp035.mesh"), "wb") as fh:
    fh.write(struct.pack("<ii", len(P), I.size))
    for a in (P, N, UVu): fh.write(a.astype(np.float32).tobytes())
    fh.write(I.astype(np.int32).tobytes())
Image.open(tex).convert("RGB").resize((512, 512), Image.LANCZOS).save(os.path.join(OUT, "scp035_albedo.png"))
print("scp035:", len(P), "verts,", len(I), "tris; size", np.ptp(P, 0).round(3))
