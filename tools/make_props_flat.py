"""Simple models for the SCP wiki items that SCP: SL doesn't have, built from primitives.
Usage: python make_props.py <out dir>
Each prop is <name>.mesh (same format as pack_sl.py) and <name>_albedo.png, a small palette that the
vertices' UVs point into (one flat colour per primitive). Metres, y up, base on y = 0, front facing +z."""
import struct, sys, os, numpy as np
from PIL import Image

class Prop:
    def __init__(self): self.V, self.N, self.UV, self.I, self.cols = [], [], [], [], []

    def colour(self, rgb):
        rgb = tuple(int(c * 255) if isinstance(c, float) else c for c in rgb)
        if rgb not in self.cols: self.cols.append(rgb)
        return self.cols.index(rgb)

    def add(self, V, N, I, rgb, M=None):
        V = np.asarray(V, float); N = np.asarray(N, float)
        if M is not None:
            V = V @ M[:3, :3].T + M[:3, 3]
            Nm = np.linalg.inv(M[:3, :3]).T; N = N @ Nm.T
            N /= np.maximum(np.linalg.norm(N, axis=1, keepdims=True), 1e-9)
        k = self.colour(rgb); base = sum(len(v) for v in self.V)
        self.V.append(V); self.N.append(N); self.UV.append(np.full((len(V), 2), float(k))); self.I.append(np.asarray(I) + base)

    def save(self, out, name):
        V = np.vstack(self.V); N = np.vstack(self.N); I = np.concatenate(self.I).astype(np.int64)
        lo, hi = V.min(0), V.max(0)
        V = V - np.array([(lo[0] + hi[0]) / 2, lo[1], (lo[2] + hi[2]) / 2])
        n = len(self.cols); cell = 4; W = cell * n
        img = Image.new("RGB", (W, cell))
        for i, c in enumerate(self.cols): img.paste(c, (i * cell, 0, (i + 1) * cell, cell))
        UV = np.vstack(self.UV); UV = np.c_[(UV[:, 0] + 0.5) / n, np.full(len(UV), 0.5)]
        img.save(f"{out}/{name}_albedo.png")
        with open(f"{out}/{name}.mesh", "wb") as fh:
            fh.write(struct.pack("<ii", len(V), len(I)))
            for a in (V, N, UV): fh.write(a.astype("<f4").tobytes())
            fh.write(I.astype("<i4").tobytes())
        print(name, len(V), "verts", (hi - lo).round(3))

def T(pos=(0, 0, 0), rot=(0, 0, 0), scale=(1, 1, 1)):
    rx, ry, rz = np.radians(rot)
    Rx = np.array([[1, 0, 0], [0, np.cos(rx), -np.sin(rx)], [0, np.sin(rx), np.cos(rx)]])
    Ry = np.array([[np.cos(ry), 0, np.sin(ry)], [0, 1, 0], [-np.sin(ry), 0, np.cos(ry)]])
    Rz = np.array([[np.cos(rz), -np.sin(rz), 0], [np.sin(rz), np.cos(rz), 0], [0, 0, 1]])
    M = np.eye(4); M[:3, :3] = Ry @ Rx @ Rz @ np.diag(scale); M[:3, 3] = pos
    return M

def box(p, size, rgb, M=np.eye(4)):
    sx, sy, sz = np.asarray(size) / 2; V, N, I = [], [], []
    for axis in range(3):
        for sgn in (-1, 1):
            n = np.zeros(3); n[axis] = sgn
            u = np.zeros(3); u[(axis + 1) % 3] = 1; v = np.cross(n, u)
            c = n * np.array([sx, sy, sz]); hu = u * np.array([sx, sy, sz]); hv = v * np.array([sx, sy, sz])
            b = len(V); V += [c - hu - hv, c + hu - hv, c + hu + hv, c - hu + hv]; N += [n] * 4
            I += [b, b + 2, b + 1, b, b + 3, b + 2]
    p.add(V, N, I, rgb, M)

def cyl(p, r0, r1, h, rgb, M=np.eye(4), seg=20, caps=True):
    """A frustum along +y from 0 to h."""
    V, N, I = [], [], []; a = np.linspace(0, 2 * np.pi, seg + 1)
    slope = (r0 - r1) / h if h else 0
    for i in range(seg + 1):
        c, s = np.cos(a[i]), np.sin(a[i]); n = np.array([c, slope, s]); n /= np.linalg.norm(n)
        V += [[r0 * c, 0, r0 * s], [r1 * c, h, r1 * s]]; N += [n, n]
    for i in range(seg):
        b = 2 * i; I += [b, b + 1, b + 3, b, b + 3, b + 2]
    if caps:
        for y, r, n in ((0, r0, [0, -1, 0]), (h, r1, [0, 1, 0])):
            if r <= 0: continue
            b = len(V); V.append([0, y, 0]); N.append(n)
            for i in range(seg + 1): V.append([r * np.cos(a[i]), y, r * np.sin(a[i])]); N.append(n)
            for i in range(seg): I += ([b, b + 1 + i, b + 2 + i] if n[1] < 0 else [b, b + 2 + i, b + 1 + i])
    p.add(V, N, I, rgb, M)

def sphere(p, r, rgb, M=np.eye(4), seg=16, rings=10):
    V, N, I = [], [], []
    for j in range(rings + 1):
        th = np.pi * j / rings
        for i in range(seg + 1):
            ph = 2 * np.pi * i / seg; n = [np.sin(th) * np.cos(ph), np.cos(th), np.sin(th) * np.sin(ph)]
            V.append(np.array(n) * r); N.append(n)
    for j in range(rings):
        for i in range(seg):
            a = j * (seg + 1) + i; b = a + seg + 1; I += [a, a + 1, b + 1, a, b + 1, b]
    p.add(V, N, I, rgb, M)

def torus(p, R, r, rgb, M=np.eye(4), seg=24, side=10):
    """In the xz plane."""
    V, N, I = [], [], []
    for i in range(seg + 1):
        u = 2 * np.pi * i / seg; cu, su = np.cos(u), np.sin(u)
        for j in range(side + 1):
            v = 2 * np.pi * j / side; n = np.array([np.cos(v) * cu, np.sin(v), np.cos(v) * su])
            V.append(np.array([R * cu, 0, R * su]) + n * r); N.append(n)
    for i in range(seg):
        for j in range(side):
            a = i * (side + 1) + j; b = a + side + 1; I += [a, b, b + 1, a, b + 1, a + 1]
    p.add(V, N, I, rgb, M)

def wedge(p, length, width, h, rgb, M=np.eye(4)):
    """A slice: tip at the origin pointing -z, crust edge at z = length."""
    pts = np.array([[0, 0, 0], [-width / 2, 0, length], [width / 2, 0, length]])
    V, N, I = [], [], []
    for y, n in ((h, [0, 1, 0]), (0, [0, -1, 0])):
        b = len(V); V += list(pts + [0, y, 0]); N += [n] * 3; I += ([b, b + 1, b + 2] if n[1] > 0 else [b, b + 2, b + 1])
    for a, c in ((0, 1), (1, 2), (2, 0)):
        e = pts[c] - pts[a]; n = np.cross([0, 1, 0], e); n /= np.linalg.norm(n); n = -n if np.dot(n, pts[a] - pts.mean(0)) < 0 else n
        b = len(V); V += [pts[a], pts[c], pts[c] + [0, h, 0], pts[a] + [0, h, 0]]; N += [n] * 4; I += [b, b + 2, b + 1, b, b + 3, b + 2]
    p.add(V, N, I, rgb, M)

BLACK, WHITE = (25, 25, 28), (235, 235, 230)

def pizza_box(out):
    p = Prop(); s = 0.42
    box(p, (s, 0.05, s), (196, 160, 112), T((0, 0.025, 0)))
    cyl(p, 0.12, 0.12, 0.002, (190, 40, 35), T((0, 0.05, 0)), seg=28)
    box(p, (0.16, 0.003, 0.03), WHITE, T((0, 0.0515, 0.0)))
    p.save(out, "scp458_box")

def pizza_slice(out):
    p = Prop(); L, W = 0.2, 0.15
    wedge(p, L, W, 0.012, (238, 200, 95), T((0, 0, -L / 2)))
    box(p, (W, 0.022, 0.025), (190, 120, 55), T((0, 0.011, L / 2)))
    for x, z in ((0, 0.0), (-0.03, 0.05), (0.03, 0.05), (0, -0.04)):
        cyl(p, 0.016, 0.016, 0.004, (170, 40, 30), T((x, 0.012, z)), seg=12)
    p.save(out, "scp458_slice")

def glasses(out):
    p = Prop(); w = 0.15
    box(p, (w, 0.045, 0.006), WHITE, T((0, 0.0225, 0)))
    box(p, (0.05, 0.03, 0.007), (200, 30, 30), T((-0.035, 0.024, 0)))
    box(p, (0.05, 0.03, 0.007), (30, 70, 210), T((0.035, 0.024, 0)))
    for x in (-w / 2, w / 2): box(p, (0.004, 0.012, 0.15), WHITE, T((x, 0.035, -0.075)))
    p.save(out, "scp178")

def gas_mask(out):
    p = Prop(); rubber = (88, 98, 80)
    sphere(p, 0.13, rubber, T((0, 0.15, 0), scale=(0.95, 1.15, 0.85)))
    for x in (-0.05, 0.05):
        cyl(p, 0.038, 0.038, 0.02, (60, 60, 60), T((x, 0.19, 0.095), rot=(90, 0, 0)))
        cyl(p, 0.03, 0.03, 0.022, (30, 45, 55), T((x, 0.19, 0.096), rot=(90, 0, 0)))
    cyl(p, 0.035, 0.03, 0.05, (70, 70, 72), T((0, 0.07, 0.1), rot=(70, 0, 0)))
    cyl(p, 0.05, 0.05, 0.09, (95, 100, 90), T((0, 0.04, 0.16), rot=(80, 0, 0)))
    p.save(out, "scp1499")

def bear(out):
    p = Prop(); pat = [(150, 110, 75), (120, 90, 140), (90, 130, 110), (170, 140, 90), (140, 80, 80)]
    sphere(p, 0.11, pat[0], T((0, 0.17, 0), scale=(1, 1.2, 0.9)))
    sphere(p, 0.085, pat[3], T((0, 0.33, 0.01)))
    sphere(p, 0.03, pat[1], T((-0.06, 0.4, 0)))
    sphere(p, 0.03, pat[2], T((0.06, 0.4, 0)))
    sphere(p, 0.035, pat[4], T((0, 0.31, 0.075), scale=(1, 0.8, 0.8)))
    sphere(p, 0.011, BLACK, T((0, 0.32, 0.1)))
    for x in (-0.03, 0.03): sphere(p, 0.01, BLACK, T((x, 0.35, 0.075)))
    for x, c in ((-0.11, pat[2]), (0.11, pat[1])): sphere(p, 0.04, c, T((x, 0.2, 0.02), scale=(0.8, 1.4, 0.8)))
    for x, c in ((-0.055, pat[4]), (0.055, pat[2])): sphere(p, 0.045, c, T((x, 0.05, 0.03), scale=(0.9, 1, 1.2)))
    box(p, (0.05, 0.045, 0.01), (200, 30, 40), T((0.035, 0.22, 0.095)))
    box(p, (0.07, 0.02, 0.03), (40, 60, 160), T((0, 0.265, 0.07)))
    p.save(out, "scp2295")

def book(out):
    p = Prop()
    box(p, (0.17, 0.07, 0.24), (110, 25, 30), T((0, 0.035, 0)))
    box(p, (0.16, 0.06, 0.235), (232, 225, 205), T((0.006, 0.035, 0)))
    box(p, (0.1, 0.002, 0.03), (205, 175, 80), T((0, 0.0705, 0.05)))
    p.save(out, "scp1025")

def toothbrush(out):
    p = Prop()
    box(p, (0.014, 0.012, 0.19), (150, 200, 235), T((0, 0.006, 0)))
    box(p, (0.012, 0.018, 0.03), WHITE, T((0, 0.021, 0.075)))
    p.save(out, "scp063")

def locket(out):
    p = Prop(); gold = (215, 170, 60)
    cyl(p, 0.035, 0.035, 0.014, gold, T((0, 0.0, 0), scale=(1, 1, 1.3)), seg=28)
    cyl(p, 0.026, 0.026, 0.002, (230, 200, 120), T((0, 0.014, 0), scale=(1, 1, 1.3)), seg=24)
    torus(p, 0.009, 0.0025, gold, T((0, 0.008, -0.05), rot=(0, 0, 90)))
    torus(p, 0.08, 0.002, (200, 160, 70), T((0, 0.007, -0.13)), seg=40)
    p.save(out, "scp427")

def resizer(out):
    p = Prop(); chrome = (200, 205, 210)
    cyl(p, 0.05, 0.05, 0.05, chrome, T((0, 0, 0)), seg=28)
    cyl(p, 0.04, 0.04, 0.003, WHITE, T((0, 0.05, 0)), seg=28)
    box(p, (0.004, 0.002, 0.035), BLACK, T((0, 0.0535, 0.012)))
    cyl(p, 0.008, 0.008, 0.012, (200, 30, 30), T((0.05, 0.025, 0), rot=(0, 0, -90)))
    box(p, (0.2, 0.004, 0.16), (150, 150, 150), T((0, 0.002, 0.15)))
    for i in range(-4, 5): box(p, (0.002, 0.006, 0.16), (110, 110, 110), T((i * 0.022, 0.003, 0.15)))
    p.save(out, "scp1056")

def machine914(out):
    p = Prop(); metal, dark, brass, booth = (120, 115, 105), (40, 38, 36), (175, 145, 70), (95, 100, 105)
    box(p, (0.9, 1.1, 0.5), metal, T((0, 0.55, 0)))
    for x in (-0.65, 0.65):   # intake (left) and output (right): open-fronted booths
        box(p, (0.42, 0.9, 0.03), booth, T((x, 0.45, -0.21)))
        box(p, (0.40, 0.86, 0.005), dark, T((x, 0.45, -0.193)))
        for sx in (-0.195, 0.195): box(p, (0.03, 0.9, 0.45), booth, T((x + sx, 0.45, 0)))
        box(p, (0.42, 0.04, 0.45), booth, T((x, 0.88, 0)))
        box(p, (0.42, 0.04, 0.45), (70, 72, 75), T((x, 0.02, 0)))
        box(p, (0.36, 0.05, 0.02), brass, T((x, 0.83, 0.225)))
    cyl(p, 0.18, 0.18, 0.04, brass, T((0, 0.65, 0.25), rot=(90, 0, 0)), seg=32)
    cyl(p, 0.15, 0.15, 0.045, WHITE, T((0, 0.65, 0.25), rot=(90, 0, 0)), seg=32)
    box(p, (0.02, 0.13, 0.01), BLACK, T((0, 0.7, 0.3), rot=(0, 0, 30)))
    for i, x in enumerate(np.linspace(-0.25, 0.25, 5)): box(p, (0.07, 0.03, 0.01), (220, 210, 180), T((x, 0.92, 0.252)))
    for x in (-0.3, 0.3): cyl(p, 0.07, 0.07, 0.03, brass, T((x, 0.3, 0.25), rot=(90, 0, 0)), seg=16)
    p.save(out, "scp914")

def hole1162(out):
    p = Prop(); wall = (170, 165, 150)
    box(p, (0.8, 0.12, 0.25), wall, T((0, 0.06, 0)))
    box(p, (0.8, 0.12, 0.25), wall, T((0, 0.68, 0)))
    box(p, (0.25, 0.5, 0.25), wall, T((-0.275, 0.37, 0)))
    box(p, (0.25, 0.5, 0.25), wall, T((0.275, 0.37, 0)))
    box(p, (0.3, 0.5, 0.02), (15, 15, 18), T((0, 0.37, -0.1)))   # the dark inside of the hole
    box(p, (0.82, 0.03, 0.27), (120, 115, 105), T((0, 0.745, 0)))
    p.save(out, "scp1162")

if __name__ == "__main__":
    out = sys.argv[1]; os.makedirs(out, exist_ok=True)
    for f in (pizza_box, pizza_slice, glasses, gas_mask, bear, book, toothbrush, locket, resizer, machine914, hole1162): f(out)
