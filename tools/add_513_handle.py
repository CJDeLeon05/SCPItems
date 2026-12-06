"""Gives SCP-513's cowbell (from convert_x.py, CB's 513.x) the strap loop a cowbell hangs by: a round metal arch over
the ridge on its top, along the ridge, textured with the bell's own metal. Runs once on the converted mesh (it checks
the vertex count so it can't add a second loop).

python add_513_handle.py <scp513.mesh>"""
import struct, sys
import numpy as np

path = sys.argv[1]
b = open(path, "rb").read()
n, m = struct.unpack("<ii", b[:8]); o = 8
if n != 1632: sys.exit("scp513.mesh has %d vertices, not CB's 1632: the loop is already on it?" % n)
P = np.frombuffer(b[o:o + n * 12], np.float32).reshape(-1, 3).copy(); o += n * 12
N = np.frombuffer(b[o:o + n * 12], np.float32).reshape(-1, 3).copy(); o += n * 12
UV = np.frombuffer(b[o:o + n * 8], np.float32).reshape(-1, 2).copy(); o += n * 8
I = np.frombuffer(b[o:o + m * 4], np.int32).reshape(-1, 3).copy()

top = P[:, 1].max()
uv = UV[P[:, 1] > top - 0.005].mean(0)          # the metal on its top
R, r = 0.032, 0.0055                             # the arch's radius (to the tube's middle) and the tube's
A, S = 20, 8                                     # segments along the arch, around the tube
HP, HN, HI = [], [], []
for i in range(A + 1):
    t = np.pi * i / A                            # 0..pi: from one end of the ridge, over, to the other
    c = np.array([0.0, top - 0.004 + R * np.sin(t), R * np.cos(t)])
    out = np.array([0.0, np.sin(t), np.cos(t)])  # away from the arch's middle
    side = np.array([1.0, 0.0, 0.0])
    for j in range(S):
        a = 2 * np.pi * j / S
        d = out * np.cos(a) + side * np.sin(a)
        HP.append(c + d * r); HN.append(d)
for i in range(A):
    for j in range(S):
        a, b2 = i * S + j, i * S + (j + 1) % S
        c2, d2 = a + S, b2 + S
        HI += [(a, c2, b2), (b2, c2, d2)]
HP, HN, HI = np.array(HP), np.array(HN), np.array(HI)
# Front faces outward (the cross product of a triangle's edges along its normal, as Unity works them out).
f = np.cross(HP[HI[:, 1]] - HP[HI[:, 0]], HP[HI[:, 2]] - HP[HI[:, 0]])
flip = (f * HN[HI].mean(1)).sum(1) < 0
HI[flip] = HI[flip][:, [0, 2, 1]]

P = np.vstack([P, HP]); N = np.vstack([N, HN]); UV = np.vstack([UV, np.tile(uv, (len(HP), 1))]); I = np.vstack([I, HI + n])
with open(path, "wb") as fh:
    fh.write(struct.pack("<ii", len(P), I.size))
    for a in (P, N, UV): fh.write(a.astype(np.float32).tobytes())
    fh.write(I.astype(np.int32).tobytes())
print("scp513: +%d verts for the loop; now %d verts, %d tris, top at %.3f m" % (len(HP), len(P), len(I), P[:, 1].max()))
