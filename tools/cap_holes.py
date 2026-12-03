"""Close the open sides of a game .mesh: SL models built against walls (SCP-079's bank and CRT) have no faces where
nothing was meant to be seen. Each boundary loop facing along the given axis and at least MIN m across is ear-clipped
shut, facing outward, in the flat colour of the loop's first texel.

python cap_holes.py <mesh> <axis x|y|z> [min size m]     (rewrites the mesh in place; run after pack_sl2.py)"""
import struct, sys
import numpy as np
from collections import Counter

path, AX = sys.argv[1], "xyz".index(sys.argv[2])
MIN = float(sys.argv[3]) if len(sys.argv) > 3 else 0.2
b = open(path, "rb").read(); nv, ni = struct.unpack("<ii", b[:8]); o = 8
P = np.frombuffer(b, "<f4", nv * 3, o).reshape(-1, 3).copy(); o += nv * 12
N = np.frombuffer(b, "<f4", nv * 3, o).reshape(-1, 3).copy(); o += nv * 12
UV = np.frombuffer(b, "<f4", nv * 2, o).reshape(-1, 2).copy(); o += nv * 8
I = np.frombuffer(b, "<i4", ni, o).reshape(-1, 3).copy()

key = {}; wid = np.array([key.setdefault(tuple(np.round(p, 4)), len(key)) for p in P])
first = {}
for i, w in enumerate(wid): first.setdefault(w, i)
E = Counter(); nxt = {}
for t in wid[I]:
    for a, c in ((t[0], t[1]), (t[1], t[2]), (t[2], t[0])): E[tuple(sorted((a, c)))] += 1; nxt.setdefault(a, []).append(c)
# Boundary half-edges, in the direction the faces wind them.
half = {}
for t in wid[I]:
    for a, c in ((t[0], t[1]), (t[1], t[2]), (t[2], t[0])):
        if E[tuple(sorted((a, c)))] == 1: half.setdefault(a, []).append(c)

def ear_clip(pts2):
    idx = list(range(len(pts2))); tris = []
    area = sum(pts2[i][0] * pts2[(i + 1) % len(pts2)][1] - pts2[(i + 1) % len(pts2)][0] * pts2[i][1] for i in range(len(pts2)))
    if area < 0: idx.reverse()
    def inside(p, a, b, c):
        d = lambda u, v, w: (u[0] - w[0]) * (v[1] - w[1]) - (v[0] - w[0]) * (u[1] - w[1])
        s1, s2, s3 = d(p, a, b), d(p, b, c), d(p, c, a)
        return (s1 > 0 and s2 > 0 and s3 > 0)
    guard = 0
    while len(idx) > 3 and guard < 10000:
        guard += 1
        for k in range(len(idx)):
            i0, i1, i2 = idx[k - 1], idx[k], idx[(k + 1) % len(idx)]
            a, b_, c = pts2[i0], pts2[i1], pts2[i2]
            if (b_[0] - a[0]) * (c[1] - a[1]) - (b_[1] - a[1]) * (c[0] - a[0]) <= 1e-12: continue
            if any(inside(pts2[j], a, b_, c) for j in idx if j not in (i0, i1, i2)): continue
            tris.append((i0, i1, i2)); idx.pop(k); break
        else:
            break
    if len(idx) == 3: tris.append(tuple(idx))
    return tris

centre = P.mean(0); used = set(); newP, newN, newUV, newI = [], [], [], []
for s in list(half):
    if s in used: continue
    loop = [s]; used.add(s); cur = s
    while True:
        nx = [c for c in half.get(cur, []) if c not in used or (c == s and len(loop) > 2)]
        if not nx: break
        cur = nx[0]
        if cur == s: break
        loop.append(cur); used.add(cur)
    pos = np.array([P[first[w]] for w in loop])
    ext = np.ptp(pos, 0)
    if len(loop) < 4 or sorted(ext)[1] < MIN or ext[AX] > 0.1: continue      # small, or not facing along the axis
    n = np.zeros(3); n[AX] = 1.0
    if np.dot(pos.mean(0) - centre, n) < 0: n = -n                         # outward
    u, v = [i for i in range(3) if i != AX]
    tris = ear_clip([(p[u], p[v]) for p in pos])
    base = nv + sum(len(x) for x in newP)
    T = np.array(tris) + base
    # Wind so the face normal points outward.
    a, b_, c = pos[tris[0][0]], pos[tris[0][1]], pos[tris[0][2]]
    if np.dot(np.cross(b_ - a, c - a), n) < 0: T = T[:, [0, 2, 1]]
    newP.append(pos); newN.append(np.tile(n, (len(pos), 1))); newUV.append(np.tile(UV[first[loop[0]]], (len(pos), 1))); newI.append(T)
    print("capped a loop of", len(loop), "at", pos.mean(0).round(3), "facing", n)

if newP:
    P = np.vstack([P] + newP); N = np.vstack([N] + newN); UV = np.vstack([UV] + newUV); I = np.vstack([I] + newI)
    with open(path, "wb") as fh:
        fh.write(struct.pack("<ii", len(P), I.size))
        for arr in (P, N, UV): fh.write(arr.astype(np.float32).tobytes())
        fh.write(I.astype(np.int32).tobytes())
