"""Models for the SCP wiki items that SCP: SL doesn't have, built from rounded primitives.
Usage: python make_props.py <out dir> [name ...]
Each prop is <name>.mesh (same format as pack_sl.py), <name>_albedo.png and <name>_normal.png.
Every primitive gets its own area of the texture (its own UV chart) painted with a procedural material
(cardboard, rubber, brushed metal, plush, leather, concrete...), and the normal map is made from the same
material's height. Boxes have rounded edges and cylinders bevelled rims, with smooth normals.
Metres, y up, base on y = 0, front facing +z. Sizes match the old flat-colour props (make_props_flat.py)."""
import struct, sys, os, numpy as np
from PIL import Image

# =============================================================================== noise

def _hash(xi, yi, seed):
    h = (xi.astype(np.int64) * 374761393 + yi.astype(np.int64) * 668265263 + seed * 1442695041) & 0xFFFFFFFF
    h = ((h ^ (h >> 13)) * 1274126177) & 0xFFFFFFFF
    return ((h ^ (h >> 16)) & 0xFFFF) / 65535.0

def vnoise(x, y, seed=0):
    xi, yi = np.floor(x), np.floor(y); fx, fy = x - xi, y - yi
    fx = fx * fx * (3 - 2 * fx); fy = fy * fy * (3 - 2 * fy)
    xi = xi.astype(np.int64); yi = yi.astype(np.int64)
    a, b = _hash(xi, yi, seed), _hash(xi + 1, yi, seed)
    c, d = _hash(xi, yi + 1, seed), _hash(xi + 1, yi + 1, seed)
    return (a + (b - a) * fx) * (1 - fy) + (c + (d - c) * fx) * fy

def fbm(x, y, seed=0, octaves=5):
    s, amp, tot = 0.0, 1.0, 0.0
    for o in range(octaves):
        s = s + vnoise(x * 2 ** o, y * 2 ** o, seed + o * 31) * amp; tot += amp; amp *= 0.5
    return s / tot

def cells(x, y, seed=0):
    """Distance to the nearest jittered point (worley), 0..~1."""
    xi, yi = np.floor(x).astype(np.int64), np.floor(y).astype(np.int64)
    best = np.full(x.shape, 9.0)
    for dx in (-1, 0, 1):
        for dy in (-1, 0, 1):
            px = xi + dx + _hash(xi + dx, yi + dy, seed); py = yi + dy + _hash(xi + dx, yi + dy, seed + 7)
            best = np.minimum(best, np.hypot(x - px, y - py))
    return best

def mix(a, b, t): t = np.clip(t, 0, 1)[..., None]; return a * (1 - t) + b * t

def ss(e0, e1, x): t = np.clip((x - e0) / (e1 - e0), 0, 1); return t * t * (3 - 2 * t)

# =============================================================================== materials
# Each returns albedo (h, w, 3) in 0..1 and height (h, w) in roughly 0..1, from X, Y in metres and the chart's own U, V.

def C(rgb): return np.array(rgb, float) / 255.0

def m_cardboard(X, Y, U, V, base, s):
    n = fbm(X * 30, Y * 30, s); fib = fbm(X * 300, Y * 300, s + 3, 3)
    flute = 0.5 + 0.5 * np.sin(Y * 2 * np.pi / 0.008)
    col = base * (0.88 + 0.14 * n + 0.05 * fib)[..., None]
    stains = ss(0.68, 0.8, fbm(X * 9, Y * 9, s + 9))
    col = mix(col, base * 0.72, stains * 0.5)
    return col, 0.3 * fib + 0.05 * flute + 0.2 * n

def m_print(X, Y, U, V, base, s):
    n = fbm(X * 120, Y * 120, s, 3)
    return base * (0.92 + 0.1 * n)[..., None], 0.1 * n

def m_sauce(X, Y, U, V, base, s):
    n = fbm(X * 50, Y * 50, s); d = ss(0.6, 0.75, fbm(X * 90, Y * 90, s + 4))
    col = mix(base * (0.85 + 0.25 * n)[..., None], base * 0.55, d)
    burnt = ss(0.72, 0.85, fbm(X * 40, Y * 40, s + 8))
    col = mix(col, C((70, 25, 18)), burnt * 0.8)
    return col, n * 0.6 + d * 0.3

def m_cheese(X, Y, U, V, base, s):
    n = fbm(X * 40, Y * 40, s); c = cells(X * 45, Y * 45, s + 2)
    blister = ss(0.18, 0.05, c) * ss(0.45, 0.65, fbm(X * 25, Y * 25, s + 5))
    col = base * (0.9 + 0.18 * n)[..., None]
    col = mix(col, C((215, 140, 50)), ss(0.55, 0.75, fbm(X * 18, Y * 18, s + 6)) * 0.6)
    col = mix(col, C((150, 80, 30)), blister)
    return col, 0.6 * n + 0.5 * blister

def m_crust(X, Y, U, V, base, s):
    n = fbm(X * 35, Y * 35, s); spots = ss(0.6, 0.8, fbm(X * 70, Y * 70, s + 1))
    col = base * (0.8 + 0.35 * n)[..., None]
    col = mix(col, C((110, 60, 25)), spots * 0.7)
    flour = ss(0.78, 0.9, vnoise(X * 400, Y * 400, s + 2))
    col = mix(col, C((235, 220, 190)), flour * 0.6)
    return col, n * 0.8 + spots * 0.2

def m_plastic(X, Y, U, V, base, s):
    n = fbm(X * 80, Y * 80, s, 3); speck = ss(0.92, 0.97, vnoise(X * 700, Y * 700, s + 1))
    col = base * (0.95 + 0.07 * n)[..., None] * (1 - 0.15 * speck)[..., None]
    return col, 0.04 * n

def m_bristle(X, Y, U, V, base, s):
    tuft = cells(X * 900, Y * 900, s)
    tip = ss(0.35, 0.1, tuft)
    col = base * (0.7 + 0.3 * tip)[..., None]
    col = mix(col, C((90, 160, 220)), ss(0.5, 0.7, vnoise(X * 120, Y * 120, s + 1)) * 0.35)
    return col, tip

def m_lens(X, Y, U, V, base, s):
    g = np.clip(V, 0, 1)
    col = base * (0.75 + 0.4 * g)[..., None]
    smudge = ss(0.6, 0.85, fbm(X * 60, Y * 60, s))
    col = mix(col, np.minimum(base * 1.4 + 0.1, 1), smudge * 0.3)
    return col, 0 * g

def m_rubber(X, Y, U, V, base, s):
    n = fbm(X * 25, Y * 25, s); grain = vnoise(X * 900, Y * 900, s + 1)
    wear = ss(0.62, 0.8, fbm(X * 12, Y * 12, s + 3))
    col = base * (0.8 + 0.25 * n + 0.08 * grain)[..., None]
    col = mix(col, base * 1.35, wear * 0.5)
    return col, 0.35 * grain + 0.3 * n

def m_metal(X, Y, U, V, base, s):
    brush = fbm(X * 3, Y * 600, s, 3); n = fbm(X * 30, Y * 30, s + 1)
    scr = ss(0.94, 0.985, vnoise(X * 4 + Y * 300, Y * 2 - X * 20, s + 4))
    col = base * (0.82 + 0.18 * brush + 0.1 * n)[..., None]
    col = mix(col, np.minimum(base * 1.4, 1), scr * 0.6)
    grime = ss(0.6, 0.85, fbm(X * 10, Y * 10, s + 5))
    col = mix(col, base * 0.5, grime * 0.4)
    return col, 0.25 * brush - 0.4 * scr

def m_glass(X, Y, U, V, base, s):
    g = np.clip(U * 0.4 + V * 0.6, 0, 1)
    col = base * (0.7 + 0.6 * g)[..., None]
    return col, 0 * g

def m_plush(X, Y, U, V, base, s):
    fur = vnoise(X * 1100, Y * 1100, s); clump = fbm(X * 160, Y * 160, s + 1, 3); n = fbm(X * 20, Y * 20, s + 2)
    col = base * (0.72 + 0.22 * fur + 0.18 * clump + 0.1 * n)[..., None]
    # Stitches along the chart's edges (the seams of each patch).
    edge = np.minimum(np.minimum(U, 1 - U), np.minimum(V, 1 - V))
    seam = ss(0.035, 0.012, edge)
    dash = (np.sin((U + V) * 140) > 0.2).astype(float)
    col = mix(col, base * 0.45, seam * 0.6)
    col = mix(col, C((225, 215, 190)), seam * dash * ss(0.03, 0.015, np.abs(edge - 0.02) + 0.01) * 0.8)
    return col, 0.4 * fur + 0.4 * clump - 0.5 * seam

def m_leather(X, Y, U, V, base, s):
    c = cells(X * 160, Y * 160, s); n = fbm(X * 15, Y * 15, s + 1)
    crease = ss(0.25, 0.05, np.abs(fbm(X * 25, Y * 25, s + 2) - 0.5))
    wear = ss(0.62, 0.82, fbm(X * 8, Y * 8, s + 3))
    col = base * (0.75 + 0.2 * np.clip(c, 0, 1) + 0.15 * n)[..., None]
    col = mix(col, base * 0.55, crease * 0.6)
    col = mix(col, np.minimum(base * 1.5 + 0.05, 1), wear * 0.35)
    return col, 0.5 * np.clip(c, 0, 1) - 0.4 * crease

def m_pages(X, Y, U, V, base, s):
    lines = vnoise(X * 6, Y * 450, s)
    n = fbm(X * 20, Y * 20, s + 1)
    col = base * (0.9 + 0.05 * lines + 0.08 * n)[..., None]
    age = ss(0.4, 0.95, np.maximum(np.abs(U - 0.5), np.abs(V - 0.5)) * 2)
    col = mix(col, C((190, 160, 110)), age * 0.35)
    return col, 0.25 * lines

def m_goldfoil(X, Y, U, V, base, s):
    n = fbm(X * 200, Y * 200, s, 3); worn = ss(0.62, 0.78, fbm(X * 50, Y * 50, s + 1))
    col = base * (0.85 + 0.3 * n)[..., None]
    col = mix(col, C((110, 25, 30)), worn * 0.6)
    return col, 0.3 * n

def m_gold(X, Y, U, V, base, s):
    n = fbm(X * 60, Y * 60, s); scr = ss(0.95, 0.99, vnoise(X * 900 + Y * 40, Y * 8, s + 2))
    tarnish = ss(0.55, 0.8, fbm(X * 30, Y * 30, s + 3))
    col = base * (0.82 + 0.3 * n)[..., None]
    col = mix(col, base * 0.5, tarnish * 0.5)
    col = mix(col, np.minimum(base * 1.3 + 0.1, 1), scr * 0.7)
    return col, 0.2 * n - 0.3 * scr

def m_enamel(X, Y, U, V, base, s):
    n = fbm(X * 50, Y * 50, s, 3); chip = ss(0.82, 0.9, fbm(X * 70, Y * 70, s + 1))
    col = base * (0.93 + 0.1 * n)[..., None]
    col = mix(col, C((70, 70, 72)), chip * 0.7)
    return col, 0.05 * n - 0.3 * chip

def m_paint(X, Y, U, V, base, s):
    """Painted metal: wear at chips, rust in the low spots, grime."""
    n = fbm(X * 12, Y * 12, s); fine = fbm(X * 120, Y * 120, s + 1, 3)
    chip = ss(0.7, 0.76, fbm(X * 22, Y * 22, s + 2))
    rust = ss(0.62, 0.82, fbm(X * 9, Y * 9, s + 3)) * ss(0.5, 0.65, fbm(X * 55, Y * 55, s + 4))
    streak = ss(0.55, 0.8, fbm(X * 40, Y * 3, s + 5))
    col = base * (0.85 + 0.15 * n + 0.06 * fine)[..., None]
    col = mix(col, base * 0.62, streak * 0.4)
    col = mix(col, C((150, 150, 150)), chip * 0.8)
    col = mix(col, C((115, 55, 25)), rust * 0.85)
    return col, 0.15 * fine + 0.2 * n - 0.35 * chip - 0.2 * rust

def m_brass(X, Y, U, V, base, s):
    brush = fbm(X * 3, Y * 400, s, 3); n = fbm(X * 25, Y * 25, s + 1)
    patina = ss(0.62, 0.8, fbm(X * 15, Y * 15, s + 2))
    col = base * (0.8 + 0.2 * brush + 0.15 * n)[..., None]
    col = mix(col, C((80, 115, 90)), patina * 0.55)
    return col, 0.2 * brush + 0.2 * patina

def m_concrete(X, Y, U, V, base, s):
    n = fbm(X * 6, Y * 6, s); fine = fbm(X * 60, Y * 60, s + 1, 4)
    pits = ss(0.12, 0.04, cells(X * 120, Y * 120, s + 2)) * ss(0.4, 0.7, vnoise(X * 120, Y * 120, s + 3))
    speck = vnoise(X * 500, Y * 500, s + 4)
    crack = ss(0.02, 0.0, np.abs(fbm(X * 4, Y * 4, s + 5) - 0.5)) * ss(0.5, 0.7, fbm(X * 3, Y * 3, s + 6))
    col = base * (0.78 + 0.22 * n + 0.12 * fine + 0.08 * (speck - 0.5))[..., None]
    col = mix(col, base * 0.45, pits * 0.8 + crack * 0.9)
    water = ss(0.6, 0.8, fbm(X * 3, Y * 18, s + 7))
    col = mix(col, base * 0.7, water * 0.35)
    return col, 0.3 * fine + 0.2 * n - 0.6 * pits - 0.6 * crack

def m_void(X, Y, U, V, base, s):
    n = fbm(X * 20, Y * 20, s)
    return base * (0.6 + 0.6 * n)[..., None], 0.3 * n

def m_clay(X, Y, U, V, base, s):
    """Old terracotta: mottled, worn glaze, dark grime in the hollows."""
    n = fbm(X * 8, Y * 8, s); fine = fbm(X * 90, Y * 90, s + 1, 4)
    glaze = ss(0.45, 0.6, fbm(X * 5, Y * 5, s + 2))
    crack = ss(0.015, 0.0, np.abs(fbm(X * 6, Y * 6, s + 3) - 0.5)) * ss(0.55, 0.7, fbm(X * 4, Y * 4, s + 4))
    col = base * (0.8 + 0.2 * n + 0.08 * fine)[..., None]
    col = mix(col, base * 0.55, (1 - glaze) * 0.35)
    col = mix(col, C((40, 28, 20)), crack * 0.9)
    return col, 0.25 * fine + 0.15 * n - 0.5 * crack

def m_wood(X, Y, U, V, base, s):
    """Rough crate planks: grain along U, knots, splinters."""
    grain = fbm(X * 3, Y * 60, s, 4); fine = fbm(X * 40, Y * 300, s + 1, 3)
    knot = ss(0.08, 0.0, cells(X * 6, Y * 6, s + 2)) * ss(0.6, 0.75, vnoise(X * 6, Y * 6, s + 3))
    col = base * (0.75 + 0.3 * grain + 0.1 * fine)[..., None]
    col = mix(col, base * 0.45, knot)
    return col, 0.3 * grain + 0.15 * fine - 0.4 * knot

def m_tomato(X, Y, U, V, base, s):
    n = fbm(X * 30, Y * 30, s, 3); blush = ss(0.4, 0.7, fbm(X * 6, Y * 6, s + 1))
    col = mix(base * (0.92 + 0.12 * n)[..., None], C((200, 120, 30)), blush * 0.25)
    return col, 0.03 * n

def m_jelly(X, Y, U, V, base, s):
    n = fbm(X * 10, Y * 10, s, 3); bub = ss(0.1, 0.03, cells(X * 40, Y * 40, s + 1)) * ss(0.5, 0.7, vnoise(X * 40, Y * 40, s + 2))
    col = base * (0.9 + 0.15 * n)[..., None]
    col = mix(col, base * 1.25, bub * 0.6)
    return np.clip(col, 0, 1), 0.05 * n + 0.15 * bub

def m_tabby(X, Y, U, V, base, s):
    """Tabby fur: soft noise, dark wavy stripes."""
    n = fbm(X * 30, Y * 30, s, 3); hair = fbm(X * 400, Y * 60, s + 1, 2)
    stripe = ss(0.55, 0.75, 0.5 + 0.5 * np.sin(Y * 90 + 6 * fbm(X * 8, Y * 8, s + 2)))
    col = base * (0.85 + 0.2 * n + 0.08 * hair)[..., None]
    col = mix(col, base * 0.35, stripe * 0.75)
    return np.clip(col, 0, 1), 0.06 * hair + 0.04 * stripe

MATS = dict(cardboard=(m_cardboard, 2.5), print=(m_print, 1), sauce=(m_sauce, 3), cheese=(m_cheese, 4), crust=(m_crust, 4),
            plastic=(m_plastic, 1), bristle=(m_bristle, 6), lens=(m_lens, 0), rubber=(m_rubber, 3), metal=(m_metal, 2), glass=(m_glass, 0),
            plush=(m_plush, 5), leather=(m_leather, 4), pages=(m_pages, 2), goldfoil=(m_goldfoil, 2), gold=(m_gold, 2),
            enamel=(m_enamel, 1.5), paint=(m_paint, 3), brass=(m_brass, 2), concrete=(m_concrete, 5), void=(m_void, 1),
            clay=(m_clay, 3), wood=(m_wood, 2), tomato=(m_tomato, 3), jelly=(m_jelly, 2), tabby=(m_tabby, 3))

# =============================================================================== mesh building

class Prop:
    def __init__(self, atlas=512):
        self.atlas = atlas
        self.V, self.N, self.UV, self.I, self.CH = [], [], [], [], []
        self.charts = []   # (w metres, h metres, material, rgb, seed)

    def chart(self, w, h, mat, rgb):
        self.charts.append((max(w, 1e-4), max(h, 1e-4), mat, C(rgb), len(self.charts) * 17 + 3))
        return len(self.charts) - 1

    def add(self, V, N, UV, I, chart, M=None):
        V = np.asarray(V, float); N = np.asarray(N, float)
        if M is not None:
            V = V @ M[:3, :3].T + M[:3, 3]
            Nm = np.linalg.inv(M[:3, :3]).T; N = N @ Nm.T
        N = N / np.maximum(np.linalg.norm(N, axis=1, keepdims=True), 1e-9)
        base = sum(len(v) for v in self.V)
        self.V.append(V); self.N.append(N); self.UV.append(np.asarray(UV, float)); self.CH.append(np.full(len(V), chart))
        self.I.append(np.asarray(I, np.int64) + base)

    # ---------------------------------------------------------------- atlas
    def pack(self, pad):
        S = self.atlas
        area = sum(w * h for w, h, *_ in self.charts)
        d = np.sqrt(S * S * 0.8 / area)
        for _ in range(200):
            rects, x, y, row = [], pad, pad, 0; ok = True
            sizes = [(max(4, int(np.ceil(w * d))), max(4, int(np.ceil(h * d)))) for w, h, *_ in self.charts]
            sizes = [(min(a, S - 2 * pad), min(b, S - 2 * pad)) for a, b in sizes]
            order = sorted(range(len(sizes)), key=lambda i: -sizes[i][1])
            rects = [None] * len(sizes)
            for i in order:
                w, h = sizes[i]
                if x + w + pad > S: x = pad; y += row + 2 * pad; row = 0
                if y + h + pad > S: ok = False; break
                rects[i] = (x, y, w, h); x += w + 2 * pad; row = max(row, h)
            if ok: return rects, d
            d *= 0.95
        raise RuntimeError("atlas too small")

    def save(self, out, name, keep=False):
        """keep: leave the vertices where they were built (parts of one model that must line up); otherwise the
        mesh is centred on x and z with its base at y 0."""
        S = self.atlas; pad = 3 if S >= 512 else 2
        rects, d = self.pack(pad)
        alb = np.zeros((S, S, 3)); hgt = np.zeros((S, S)); bump = np.zeros((S, S))
        for ci, (w, h, mat, rgb, seed) in enumerate(self.charts):
            x0, y0, cw, chh = rects[ci]
            cols = np.arange(x0 - pad, x0 + cw + pad); rows = np.arange(y0 - pad, y0 + chh + pad)
            cols = cols[(cols >= 0) & (cols < S)]; rows = rows[(rows >= 0) & (rows < S)]
            cc, rr = np.meshgrid(cols, rows)
            U = (cc - x0 + 0.5) / cw; Vv = (rr - y0 + 0.5) / chh   # local chart coords (V downwards in the image)
            Vup = 1 - Vv
            ox, oy = (seed * 0.731) % 7.0, (seed * 0.377) % 5.0
            X = ox + U * w; Y = oy + Vup * h
            f, strength = MATS[mat]
            col, ht = f(X, Y, U, Vup, rgb, seed)
            alb[rr, cc] = np.clip(col, 0, 1); hgt[rr, cc] = ht; bump[rr, cc] = strength
        # Height to tangent-space normals (u = right, v = up the image).
        gx = np.gradient(hgt, axis=1); gy = -np.gradient(hgt, axis=0)
        k = bump * (S / 512.0) * 0.9
        n = np.dstack([-gx * k, -gy * k, np.ones_like(hgt)])
        n /= np.linalg.norm(n, axis=2, keepdims=True)
        Image.fromarray((alb * 255 + 0.5).astype(np.uint8)).save(f"{out}/{name}_albedo.png", optimize=True)
        Image.fromarray(((n * 0.5 + 0.5) * 255 + 0.5).astype(np.uint8)).save(f"{out}/{name}_normal.png", optimize=True)

        V = np.vstack(self.V); N = np.vstack(self.N); I = np.concatenate(self.I)
        UV = np.vstack(self.UV); CH = np.concatenate(self.CH)
        R = np.array(rects, float)[CH]
        u = (R[:, 0] + np.clip(UV[:, 0], 0, 1) * R[:, 2]) / S
        v = 1 - (R[:, 1] + (1 - np.clip(UV[:, 1], 0, 1)) * R[:, 3]) / S
        lo, hi = V.min(0), V.max(0)
        if not keep: V = V - np.array([(lo[0] + hi[0]) / 2, lo[1], (lo[2] + hi[2]) / 2])
        with open(f"{out}/{name}.mesh", "wb") as fh:
            fh.write(struct.pack("<ii", len(V), len(I)))
            for a in (V, N, np.c_[u, v]): fh.write(a.astype("<f4").tobytes())
            fh.write(I.astype("<i4").tobytes())
        print(f"{name}: {len(V)} verts, {len(I) // 3} tris, size {(hi - lo).round(3)}, {len(self.charts)} charts, {d:.0f} px/m")

def T(pos=(0, 0, 0), rot=(0, 0, 0), scale=(1, 1, 1)):
    rx, ry, rz = np.radians(rot)
    Rx = np.array([[1, 0, 0], [0, np.cos(rx), -np.sin(rx)], [0, np.sin(rx), np.cos(rx)]])
    Ry = np.array([[np.cos(ry), 0, np.sin(ry)], [0, 1, 0], [-np.sin(ry), 0, np.cos(ry)]])
    Rz = np.array([[np.cos(rz), -np.sin(rz), 0], [np.sin(rz), np.cos(rz), 0], [0, 0, 1]])
    M = np.eye(4); M[:3, :3] = Ry @ Rx @ Rz @ np.diag(scale); M[:3, 3] = pos
    return M

def _scale(M): return np.linalg.norm(M[:3, :3], axis=0)

def box(p, size, mat, rgb, M=np.eye(4), r=None, k=3):
    """A box with rounded edges and corners (radius r), each face its own chart."""
    half = np.asarray(size, float) / 2
    if r is None: r = 0.12 * half.min()
    r = min(r, 0.95 * half.min())
    inner = half - r
    for axis in range(3):
        a1, a2 = (axis + 1) % 3, (axis + 2) % 3
        for sgn in (-1, 1):
            # Grid across the face, dense near the edges where it curves away.
            def ticks(h):
                if r <= 1e-6: return np.array([-h, h])
                e = np.linspace(0, r, k + 1)
                return np.unique(np.r_[-h + e, h - e[::-1]])
            ta, tb = ticks(half[a1]), ticks(half[a2])
            if sgn < 0: tb = tb[::-1]
            V, N, UV = [], [], []
            for j, b in enumerate(tb):
                for i, a in enumerate(ta):
                    q = np.zeros(3); q[axis] = sgn * half[axis]; q[a1] = a; q[a2] = b
                    c = np.clip(q, -inner, inner); d = q - c; L = np.linalg.norm(d)
                    nrm = d / L if L > 1e-9 else np.eye(3)[axis] * sgn
                    V.append(c + nrm * r if r > 1e-6 else q); N.append(nrm)
                    UV.append(((a + half[a1]) / (2 * half[a1]), (b - tb[0]) / (tb[-1] - tb[0])))
            na = len(ta); I = []
            for j in range(len(tb) - 1):
                for i in range(na - 1):
                    a0 = j * na + i; b0 = a0 + na
                    I += [a0, b0, b0 + 1, a0, b0 + 1, a0 + 1]
            # Keep triangles facing out.
            V0 = np.array(V); tri = np.array(I[:3])
            fn = np.cross(V0[tri[1]] - V0[tri[0]], V0[tri[2]] - V0[tri[0]])
            if np.dot(fn, np.eye(3)[axis] * sgn) < 0: I = [I[t + o] for t in range(0, len(I), 3) for o in (0, 2, 1)]
            sc = _scale(M)
            ch = p.chart(2 * half[a1] * sc[a1], 2 * half[a2] * sc[a2], mat, rgb)
            p.add(V, N, UV, I, ch, M)

def lathe(p, profile, mat, rgb, M=np.eye(4), seg=32):
    """Spin a (radius, y) profile round the y axis. Normals from the profile's tangent; one chart."""
    P = np.asarray(profile, float)
    seglen = np.linalg.norm(np.diff(P, axis=0), axis=1); L = np.r_[0, np.cumsum(seglen)]
    T_ = np.gradient(P, axis=0); T_ /= np.maximum(np.linalg.norm(T_, axis=1, keepdims=True), 1e-9)
    Np = np.c_[T_[:, 1], -T_[:, 0]]   # (dr, dy) -> outward (dy, -dr)
    V, N, UV = [], [], []
    for j in range(seg + 1):
        a = 2 * np.pi * j / seg; c, s = np.cos(a), np.sin(a)
        for i, (rr, y) in enumerate(P):
            V.append([rr * c, y, rr * s]); N.append([Np[i, 0] * c, Np[i, 1], Np[i, 0] * s])
            UV.append((j / seg, L[i] / L[-1]))
    n = len(P); I = []
    for j in range(seg):
        for i in range(n - 1):
            a0 = j * n + i; b0 = a0 + n
            I += [a0, a0 + 1, b0 + 1, a0, b0 + 1, b0]
    sc = _scale(M)
    ch = p.chart(2 * np.pi * P[:, 0].max() * max(sc[0], sc[2]), L[-1] * sc[1], mat, rgb)
    p.add(V, N, UV, I, ch, M)

def rounded_profile(pts, b, steps=4):
    """A polyline with every inner corner rounded off by up to b (quadratic bezier)."""
    pts = [np.asarray(q, float) for q in pts]; out = [pts[0]]
    for i in range(1, len(pts) - 1):
        A, P, Cc = pts[i - 1], pts[i], pts[i + 1]
        da, dc = A - P, Cc - P
        bb = min(b, 0.45 * np.linalg.norm(da), 0.45 * np.linalg.norm(dc))
        s0 = P + da / np.linalg.norm(da) * bb; s1 = P + dc / np.linalg.norm(dc) * bb
        for t in np.linspace(0, 1, steps + 1):
            out.append((1 - t) ** 2 * s0 + 2 * (1 - t) * t * P + t * t * s1)
    out.append(pts[-1])
    return out

def cyl(p, r0, r1, h, mat, rgb, M=np.eye(4), seg=32, bevel=None, caps=True):
    """A frustum along +y from 0 to h, with bevelled rims."""
    if bevel is None: bevel = min(0.15 * min(max(r0, r1), h), 0.006)
    pts = []
    if caps and r0 > 0: pts += [(0, 0), (r0 * 0.5, 0)]
    pts += [(r0, 0), (r1, h)]
    if caps and r1 > 0: pts += [(r1 * 0.5, h), (0, h)]
    prof = rounded_profile(pts, bevel) if bevel > 0 else pts
    # Extra rings on the flat runs keep the triangles even.
    dense = [prof[0]]
    for q in prof[1:]:
        q = np.asarray(q); last = np.asarray(dense[-1]); n = max(1, int(np.linalg.norm(q - last) / max(h, r0, r1) * 4))
        for t in np.linspace(0, 1, n + 1)[1:]: dense.append(last + (q - last) * t)
    lathe(p, dense, mat, rgb, M, seg)

def sphere(p, r, mat, rgb, M=np.eye(4), seg=32, rings=20):
    V, N, UV = [], [], []
    for j in range(rings + 1):
        th = np.pi * j / rings
        for i in range(seg + 1):
            ph = 2 * np.pi * i / seg; n = [np.sin(th) * np.cos(ph), np.cos(th), np.sin(th) * np.sin(ph)]
            V.append(np.array(n) * r); N.append(n); UV.append((i / seg, 1 - j / rings))
    I = []
    for j in range(rings):
        for i in range(seg):
            a = j * (seg + 1) + i; b = a + seg + 1; I += [a, a + 1, b + 1, a, b + 1, b]
    sc = _scale(M)
    ch = p.chart(2 * np.pi * r * max(sc[0], sc[2]), np.pi * r * sc[1], mat, rgb)
    p.add(V, N, UV, I, ch, M)

def torus(p, R, r, mat, rgb, M=np.eye(4), seg=48, side=12):
    """In the xz plane."""
    V, N, UV = [], [], []
    for i in range(seg + 1):
        u = 2 * np.pi * i / seg; cu, su = np.cos(u), np.sin(u)
        for j in range(side + 1):
            v = 2 * np.pi * j / side; n = np.array([np.cos(v) * cu, np.sin(v), np.cos(v) * su])
            V.append(np.array([R * cu, 0, R * su]) + n * r); N.append(n); UV.append((i / seg, j / side))
    I = []
    for i in range(seg):
        for j in range(side):
            a = i * (side + 1) + j; b = a + side + 1; I += [a, b, b + 1, a, b + 1, a + 1]
    sc = _scale(M).max()
    ch = p.chart(2 * np.pi * R * sc, 2 * np.pi * r * sc, mat, rgb)
    p.add(V, N, UV, I, ch, M)

def wedge(p, length, width, h, mat, rgb, M=np.eye(4), n=8, droop=0.0):
    """A slice: tip at the origin pointing -z, crust edge at z = length. Top subdivided (and gently bumped)."""
    pts = np.array([[0, 0, 0], [-width / 2, 0, length], [width / 2, 0, length]])
    def grid(y, up):
        V, UV, I = [], [], []; idx = {}
        for a in range(n + 1):
            for b in range(n + 1 - a):
                w0 = 1 - (a + b) / n; q = w0 * pts[0] + a / n * pts[1] + b / n * pts[2]
                yy = y + (droop * np.sin(np.pi * q[2] / length) * (1 - (2 * q[0] / width) ** 2) if up else 0)
                idx[(a, b)] = len(V); V.append([q[0], yy, q[2]])
                UV.append((q[0] / width + 0.5, q[2] / length))
        for a in range(n):
            for b in range(n - a):
                t = [idx[(a, b)], idx[(a + 1, b)], idx[(a, b + 1)]]
                I += t if not up else [t[0], t[2], t[1]]
                if b < n - a - 1:
                    t2 = [idx[(a + 1, b)], idx[(a + 1, b + 1)], idx[(a, b + 1)]]
                    I += t2 if not up else [t2[0], t2[2], t2[1]]
        return V, UV, I
    for y, up in ((h, True), (0, False)):
        V, UV, I = grid(y, up)
        # Check winding against the face direction.
        Va = np.array(V); t = I[:3]; fn = np.cross(Va[t[1]] - Va[t[0]], Va[t[2]] - Va[t[0]])
        if (fn[1] > 0) != up: I = [I[k + o] for k in range(0, len(I), 3) for o in (0, 2, 1)]
        ch = p.chart(width, length, mat, rgb)
        p.add(V, [[0, 1 if up else -1, 0]] * len(V), UV, I, ch, M)
    for a, c in ((0, 1), (1, 2), (2, 0)):
        e = pts[c] - pts[a]; nn = np.cross([0, 1, 0], e); nn /= np.linalg.norm(nn)
        nn = -nn if np.dot(nn, pts[a] - pts.mean(0)) < 0 else nn
        V = [pts[a], pts[c], pts[c] + [0, h, 0], pts[a] + [0, h, 0]]
        I = [0, 2, 1, 0, 3, 2]
        fn = np.cross(V[2] - V[0], V[1] - V[0])
        if np.dot(fn, nn) < 0: I = [0, 1, 2, 0, 2, 3]
        ch = p.chart(np.linalg.norm(e), h, mat, rgb)
        p.add(V, [nn] * 4, [(0, 0), (1, 0), (1, 1), (0, 1)], I, ch, M)

BLACK, WHITE = (25, 25, 28), (235, 235, 230)

# =============================================================================== the props (same sizes as before)

def pizza_box(out):
    p = Prop(512); s = 0.42
    box(p, (s, 0.05, s), "cardboard", (196, 160, 112), T((0, 0.025, 0)), r=0.004)
    cyl(p, 0.12, 0.12, 0.002, "print", (190, 40, 35), T((0, 0.05, 0)), seg=40, bevel=0.0008)
    box(p, (0.16, 0.003, 0.03), "print", WHITE, T((0, 0.0515, 0.0)), r=0.001)
    seam = (120, 95, 62)
    for z in (-1, 1): box(p, (s + 0.002, 0.003, 0.003), "cardboard", seam, T((0, 0.036, z * (s / 2))), r=0.0005)    # where the lid closes
    for x in (-1, 1): box(p, (0.003, 0.003, s + 0.002), "cardboard", seam, T((x * (s / 2), 0.036, 0)), r=0.0005)
    box(p, (0.1, 0.012, 0.004), "cardboard", seam, T((0, 0.03, s / 2 + 0.001)), r=0.001)    # the finger tab
    p.save(out, "scp458_box")

def pizza_slice(out):
    p = Prop(512); L, W = 0.2, 0.15
    wedge(p, L, W, 0.012, "cheese", (238, 200, 95), T((0, 0, -L / 2)), n=10, droop=0.002)
    box(p, (W, 0.022, 0.025), "crust", (190, 120, 55), T((0, 0.011, L / 2)), r=0.009)
    for x, z in ((0, 0.0), (-0.03, 0.05), (0.03, 0.05), (0, -0.04)):
        cyl(p, 0.016, 0.0155, 0.004, "sauce", (170, 40, 30), T((x, 0.012, z)), seg=20, bevel=0.0018)
    p.save(out, "scp458_slice")

def glasses(out):
    p = Prop(256); w = 0.15
    box(p, (w, 0.045, 0.006), "plastic", WHITE, T((0, 0.0225, 0)), r=0.0025)
    box(p, (0.05, 0.03, 0.007), "lens", (200, 30, 30), T((-0.035, 0.024, 0)), r=0.0025)
    box(p, (0.05, 0.03, 0.007), "lens", (30, 70, 210), T((0.035, 0.024, 0)), r=0.0025)
    for x in (-w / 2, w / 2): box(p, (0.004, 0.012, 0.15), "plastic", WHITE, T((x, 0.035, -0.075)), r=0.0015)
    p.save(out, "scp178")

def gas_mask(out):
    p = Prop(512); rubber = (88, 98, 80)
    sphere(p, 0.13, "rubber", rubber, T((0, 0.15, 0), scale=(0.95, 1.15, 0.85)), seg=40, rings=24)
    for x in (-0.05, 0.05):
        cyl(p, 0.038, 0.038, 0.02, "metal", (60, 60, 60), T((x, 0.19, 0.095), rot=(90, 0, 0)), bevel=0.004)
        cyl(p, 0.03, 0.03, 0.022, "glass", (30, 45, 55), T((x, 0.19, 0.096), rot=(90, 0, 0)), bevel=0.002)
    cyl(p, 0.035, 0.03, 0.05, "rubber", (70, 70, 72), T((0, 0.07, 0.1), rot=(70, 0, 0)), bevel=0.005)
    cyl(p, 0.05, 0.05, 0.09, "metal", (95, 100, 90), T((0, 0.04, 0.16), rot=(80, 0, 0)), seg=36, bevel=0.008)
    p.save(out, "scp1499")

def bear(out):
    p = Prop(512); pat = [(150, 110, 75), (120, 90, 140), (90, 130, 110), (170, 140, 90), (140, 80, 80)]
    sphere(p, 0.11, "plush", pat[0], T((0, 0.17, 0), scale=(1, 1.2, 0.9)))
    sphere(p, 0.085, "plush", pat[3], T((0, 0.33, 0.01)))
    sphere(p, 0.03, "plush", pat[1], T((-0.06, 0.4, 0)), seg=20, rings=12)
    sphere(p, 0.03, "plush", pat[2], T((0.06, 0.4, 0)), seg=20, rings=12)
    sphere(p, 0.035, "plush", pat[4], T((0, 0.31, 0.075), scale=(1, 0.8, 0.8)), seg=24, rings=14)
    sphere(p, 0.011, "enamel", BLACK, T((0, 0.32, 0.1)), seg=16, rings=10)
    for x in (-0.03, 0.03): sphere(p, 0.01, "enamel", BLACK, T((x, 0.35, 0.075)), seg=16, rings=10)
    for x, c in ((-0.11, pat[2]), (0.11, pat[1])): sphere(p, 0.04, "plush", c, T((x, 0.2, 0.02), scale=(0.8, 1.4, 0.8)), seg=24, rings=14)
    for x, c in ((-0.055, pat[4]), (0.055, pat[2])): sphere(p, 0.045, "plush", c, T((x, 0.05, 0.03), scale=(0.9, 1, 1.2)), seg=24, rings=14)
    box(p, (0.05, 0.045, 0.01), "plush", (200, 30, 40), T((0.035, 0.22, 0.095)), r=0.004)
    box(p, (0.07, 0.02, 0.03), "plush", (40, 60, 160), T((0, 0.265, 0.07)), r=0.006)
    p.save(out, "scp2295")

def book(out):
    p = Prop(512)
    box(p, (0.17, 0.07, 0.24), "leather", (110, 25, 30), T((0, 0.035, 0)), r=0.006)
    box(p, (0.16, 0.06, 0.235), "pages", (232, 225, 205), T((0.006, 0.035, 0)), r=0.002)
    box(p, (0.1, 0.002, 0.03), "goldfoil", (205, 175, 80), T((0, 0.0705, 0.05)), r=0.0008)
    p.save(out, "scp1025")

def toothbrush(out):
    p = Prop(256)
    box(p, (0.014, 0.012, 0.19), "plastic", (150, 200, 235), T((0, 0.006, 0)), r=0.0045)
    box(p, (0.012, 0.018, 0.03), "bristle", WHITE, T((0, 0.021, 0.075)), r=0.0015, k=2)
    p.save(out, "scp063")

def locket(out):
    p = Prop(256); gold = (215, 170, 60)
    cyl(p, 0.035, 0.035, 0.014, "gold", gold, T((0, 0.0, 0), scale=(1, 1, 1.3)), seg=40, bevel=0.005)
    cyl(p, 0.026, 0.026, 0.002, "gold", (230, 200, 120), T((0, 0.014, 0), scale=(1, 1, 1.3)), seg=40, bevel=0.0008)
    torus(p, 0.009, 0.0025, "gold", gold, T((0, 0.008, -0.05), rot=(0, 0, 90)), seg=24, side=10)
    torus(p, 0.08, 0.002, "gold", (200, 160, 70), T((0, 0.007, -0.13)), seg=72, side=8)
    p.save(out, "scp427")

def resizer(out):
    p = Prop(512); chrome = (200, 205, 210)
    cyl(p, 0.05, 0.05, 0.05, "metal", chrome, T((0, 0, 0)), seg=40, bevel=0.006)
    cyl(p, 0.04, 0.04, 0.003, "enamel", WHITE, T((0, 0.05, 0)), seg=40, bevel=0.001)
    box(p, (0.004, 0.002, 0.035), "enamel", BLACK, T((0, 0.0535, 0.012)), r=0.0008)
    cyl(p, 0.008, 0.008, 0.012, "plastic", (200, 30, 30), T((0.05, 0.025, 0), rot=(0, 0, -90)), seg=20, bevel=0.002)
    box(p, (0.2, 0.004, 0.16), "metal", (150, 150, 150), T((0, 0.002, 0.15)), r=0.0015)
    for i in range(-4, 5): box(p, (0.002, 0.006, 0.16), "metal", (110, 110, 110), T((i * 0.022, 0.003, 0.15)), r=0.0008, k=2)
    p.save(out, "scp1056")

def machine914(out):
    p = Prop(1024); metal, dark, brass, booth = (120, 115, 105), (40, 38, 36), (175, 145, 70), (95, 100, 105)
    box(p, (0.9, 1.1, 0.5), "paint", metal, T((0, 0.55, 0)), r=0.025)
    for x in (-0.65, 0.65):   # intake (left) and output (right): open-fronted booths
        box(p, (0.42, 0.9, 0.03), "paint", booth, T((x, 0.45, -0.21)), r=0.008)
        box(p, (0.40, 0.86, 0.005), "void", dark, T((x, 0.45, -0.193)), r=0.001)
        for sx in (-0.195, 0.195): box(p, (0.03, 0.9, 0.45), "paint", booth, T((x + sx, 0.45, 0)), r=0.008)
        box(p, (0.42, 0.04, 0.45), "paint", booth, T((x, 0.88, 0)), r=0.008)
        box(p, (0.42, 0.04, 0.45), "metal", (70, 72, 75), T((x, 0.02, 0)), r=0.006)
        box(p, (0.36, 0.05, 0.02), "brass", brass, T((x, 0.83, 0.225)), r=0.005)
    cyl(p, 0.18, 0.18, 0.04, "brass", brass, T((0, 0.65, 0.25), rot=(90, 0, 0)), seg=48, bevel=0.01)
    cyl(p, 0.15, 0.15, 0.045, "enamel", WHITE, T((0, 0.65, 0.25), rot=(90, 0, 0)), seg=48, bevel=0.004)
    box(p, (0.02, 0.13, 0.01), "enamel", BLACK, T((0, 0.7, 0.3), rot=(0, 0, 30)), r=0.003)
    for i, x in enumerate(np.linspace(-0.25, 0.25, 5)): box(p, (0.07, 0.03, 0.01), "enamel", (220, 210, 180), T((x, 0.92, 0.252)), r=0.003)
    for x in (-0.3, 0.3): cyl(p, 0.07, 0.07, 0.03, "brass", brass, T((x, 0.3, 0.25), rot=(90, 0, 0)), seg=32, bevel=0.008)
    p.save(out, "scp914")

def hole1162(out):
    p = Prop(1024); wall = (170, 165, 150)
    box(p, (0.8, 0.12, 0.25), "concrete", wall, T((0, 0.06, 0)), r=0.012)
    box(p, (0.8, 0.12, 0.25), "concrete", wall, T((0, 0.68, 0)), r=0.012)
    box(p, (0.25, 0.5, 0.25), "concrete", wall, T((-0.275, 0.37, 0)), r=0.012)
    box(p, (0.25, 0.5, 0.25), "concrete", wall, T((0.275, 0.37, 0)), r=0.012)
    box(p, (0.3, 0.5, 0.02), "void", (15, 15, 18), T((0, 0.37, -0.1)), r=0.002)   # the dark inside of the hole
    box(p, (0.82, 0.03, 0.27), "concrete", (120, 115, 105), T((0, 0.745, 0)), r=0.008)
    p.save(out, "scp1162")

def urn019(out):
    """SCP-019, the Monster Pot: a big old clay urn with a dark mouth and two handles."""
    p = Prop(1024); clay, band = (168, 92, 58), (70, 45, 32)
    prof = rounded_profile([(0.0, 0.0), (0.17, 0.0), (0.19, 0.02), (0.29, 0.22), (0.31, 0.38), (0.26, 0.56), (0.15, 0.68),
                            (0.13, 0.72), (0.17, 0.78), (0.16, 0.8), (0.12, 0.78), (0.0, 0.76)], 0.03)
    lathe(p, prof, "clay", clay, seg=48)
    cyl(p, 0.124, 0.124, 0.004, "void", (12, 10, 10), T((0, 0.773, 0)), seg=40, bevel=0.001)   # the dark mouth
    for y, r in ((0.3, 0.302), (0.44, 0.296)):
        torus(p, r, 0.008, "clay", band, T((0, y, 0)), seg=64, side=8)
    for side in (-1, 1):
        torus(p, 0.075, 0.016, "clay", clay, T((side * 0.25, 0.56, 0), rot=(90, 0, 0)), seg=24, side=10)
    p.save(out, "scp019")

def crate504(out):
    """SCP-504: an open wooden crate heaped with tomatoes."""
    p = Prop(1024); wood, rng = (150, 110, 70), np.random.default_rng(504)
    W, D, H, t = 0.46, 0.32, 0.22, 0.018
    box(p, (W, t, D), "wood", wood, T((0, t / 2, 0)), r=0.003)
    for y in (0.045, 0.115, 0.185):
        for z in (-1, 1): box(p, (W, 0.055, t), "wood", wood, T((0, y, z * (D / 2 - t / 2))), r=0.003)
        for x in (-1, 1): box(p, (t, 0.055, D - 2 * t), "wood", wood, T((x * (W / 2 - t / 2), y, 0)), r=0.003)
    for x in (-1, 1):
        for z in (-1, 1): box(p, (0.03, H, 0.03), "wood", (120, 85, 55), T((x * (W / 2 - 0.015), H / 2, z * (D / 2 - 0.015))), r=0.004)
    n = 0; layout = []
    for layer, y0 in ((0, 0.06), (1, 0.12), (2, 0.18)):
        cols, rows = (5, 3) if layer < 2 else (4, 2)
        for i in range(cols):
            for j in range(rows):
                if layer == 2 and rng.random() < 0.25: continue
                x = (i - (cols - 1) / 2) * 0.08 + rng.uniform(-0.01, 0.01) + (0.04 if layer == 1 else 0) * (j % 2)
                z = (j - (rows - 1) / 2) * 0.085 + rng.uniform(-0.01, 0.01)
                if abs(x) > W / 2 - 0.05: continue
                r = rng.uniform(0.033, 0.04)
                layout.append((x, y0 + rng.uniform(0, 0.012), z, r))   # each tomato is its own object in game, so they can go one by one
                n += 1
    # Keep the crate's bounds as they were with the tomatoes in it (the game centres the model on them).
    p.save(out, "scp504")
    with open(os.path.join(out, "scp504_layout.txt"), "w") as f:
        for x, y, z, r in layout: f.write(f"{x:.4f} {y:.4f} {z:.4f} {r:.4f}" + chr(10))
    q = Prop(256)   # one tomato, radius 1 unit = 0.037 m, centred at its middle
    sphere(q, 0.037, "tomato", (200, 30, 22), T(scale=(1, 0.82, 1)), seg=16, rings=10)
    cyl(q, 0.008, 0.004, 0.012, "plush", (60, 110, 40), T((0, 0.037 * 0.8, 0)), seg=8)
    q.save(out, "scp504_tomato")

def bowl348(out):
    """SCP-348, 'A Gift from Dad': a plain white enamel bowl with a blue rim, and its soup (a separate part, shown when full)."""
    p = Prop(512)
    prof = rounded_profile([(0.0, 0.0), (0.045, 0.0), (0.05, 0.008), (0.085, 0.04), (0.1, 0.075), (0.104, 0.08), (0.098, 0.082),
                            (0.093, 0.075), (0.078, 0.042), (0.045, 0.014), (0.0, 0.012)], 0.006)
    cream, blue = (240, 232, 214), (52, 82, 150)   # a warm glazed home bowl, not a white enamel one
    lathe(p, prof, "clay", cream, seg=48)                                            # stoneware, not enamel: no metal shine
    cyl(p, 0.125, 0.125, 0.014, "wood", (150, 105, 62), T((0, -0.007, 0)), seg=48, bevel=0.004)   # a wooden trivet under it
    torus(p, 0.101, 0.003, "enamel", blue, T((0, 0.081, 0)), seg=48, side=8)          # painted rim
    torus(p, 0.094, 0.0015, "enamel", blue, T((0, 0.066, 0)), seg=48, side=6)         # a thin line below it
    torus(p, 0.047, 0.004, "clay", (205, 195, 175), T((0, 0.003, 0)), seg=40, side=8)   # the foot ring
    import math
    for i in range(12):   # little painted flowers round the outside
        a = i * math.tau / 12; r = 0.0915
        sphere(p, 0.0045, "enamel", blue, T((r * math.cos(a), 0.054, r * math.sin(a))), seg=10, rings=6)
    p.save(out, "scp348")
    q = Prop(256)
    cyl(q, 0.088, 0.088, 0.003, "sauce", (190, 120, 55), T((0, 0.064, 0)), seg=40, bevel=0.001)
    for x, z in ((0.03, 0.01), (-0.02, 0.03), (0.0, -0.035), (-0.04, -0.01)):
        sphere(q, 0.009, "crust", (220, 190, 120), T((x, 0.067, z), scale=(1, 0.5, 1)), seg=12, rings=6)
    q.save(out, "scp348_soup")

def blob999(out):
    """SCP-999: a soft orange blob, a little lumpy."""
    p = Prop(512); orange = (245, 135, 30)
    sphere(p, 0.14, "jelly", orange, T((0, 0.085, 0), scale=(1, 0.62, 1.05)), seg=40, rings=24)
    sphere(p, 0.075, "jelly", orange, T((0.05, 0.13, -0.03), scale=(1, 0.8, 1)), seg=24, rings=14)
    sphere(p, 0.06, "jelly", orange, T((-0.06, 0.12, 0.04), scale=(1, 0.8, 1)), seg=24, rings=14)
    p.save(out, "scp999")

def machine294(out):
    """SCP-294: a coffee vending machine with a keyboard and a cup alcove."""
    p = Prop(1024); body, dark, trim = (205, 195, 170), (25, 25, 28), (90, 90, 95)
    # The body is built around a real recess (x -0.04..0.28, y 0.47..0.77, 0.2 deep) so a cup fits inside it.
    box(p, (0.7, 0.47, 0.6), "paint", body, T((0, 0.235, 0)), r=0.006)            # below the alcove
    box(p, (0.7, 0.83, 0.6), "paint", body, T((0, 1.185, 0)), r=0.006)           # above it
    box(p, (0.7, 0.3, 0.4), "paint", body, T((0, 0.62, -0.1)), r=0.003)           # behind it
    box(p, (0.31, 0.3, 0.2), "paint", body, T((-0.195, 0.62, 0.2)), r=0.003)      # left of it
    box(p, (0.07, 0.3, 0.2), "paint", body, T((0.315, 0.62, 0.2)), r=0.003)       # right of it
    lining = (48, 48, 54)
    box(p, (0.32, 0.3, 0.006), "metal", lining, T((0.12, 0.62, 0.103)), r=0.001)  # alcove back wall
    for x in (-0.037, 0.277): box(p, (0.006, 0.3, 0.2), "metal", lining, T((x, 0.62, 0.2)), r=0.001)
    box(p, (0.32, 0.006, 0.2), "metal", lining, T((0.12, 0.767, 0.2)), r=0.001)  # alcove ceiling
    box(p, (0.34, 0.025, 0.34), "metal", trim, T((0.12, 0.4725, 0.27)), r=0.004)  # drip tray (sticks out a little)
    for i in range(6): box(p, (0.3, 0.004, 0.01), "void", dark, T((0.12, 0.486, 0.14 + i * 0.05)), r=0.001)   # grate slots
    box(p, (0.08, 0.035, 0.08), "metal", trim, T((0.12, 0.75, 0.19)), r=0.006)    # spout mount
    cyl(p, 0.013, 0.009, 0.04, "metal", (150, 150, 155), T((0.12, 0.695, 0.19)), seg=20, bevel=0.002)   # the nozzle
    cyl(p, 0.006, 0.006, 0.003, "void", dark, T((0.12, 0.692, 0.19)), seg=12, bevel=0.0005)          # its opening
    box(p, (0.24, 0.16, 0.02), "metal", trim, T((-0.12, 1.12, 0.305)), r=0.006, k=2)   # keyboard plate
    for i in range(4):
        for j in range(8):
            box(p, (0.022, 0.022, 0.012), "enamel", (225, 222, 210), T((-0.225 + j * 0.03, 1.07 + i * 0.033, 0.318)), r=0.003)
    box(p, (0.3, 0.07, 0.015), "lens", (40, 90, 60), T((-0.05, 1.36, 0.305)), r=0.004)   # display
    box(p, (0.06, 0.1, 0.02), "metal", trim, T((0.25, 1.12, 0.305)), r=0.006)            # coin slot
    box(p, (0.012, 0.05, 0.01), "void", dark, T((0.25, 1.13, 0.316)), r=0.002)
    box(p, (0.6, 0.08, 0.015), "print", (150, 50, 40), T((0, 1.5, 0.302)), r=0.004)      # header stripe
    p.save(out, "scp294")

def cup294(out):
    """A paper cup for SCP-294, and the drink in it (a separate part, tinted and shown when full)."""
    p = Prop(256)
    cyl(p, 0.033, 0.042, 0.1, "print", (240, 238, 230), T(), seg=32, bevel=0.002)
    torus(p, 0.042, 0.0025, "print", (240, 238, 230), T((0, 0.1, 0)), seg=32, side=6)
    p.save(out, "scp294_cup")
    q = Prop(128)
    cyl(q, 0.04, 0.04, 0.002, "plastic", (255, 255, 255), T((0, 0.088, 0)), seg=28, bevel=0.0005)
    q.save(out, "scp294_drink")

def ring714(out):
    """SCP-714: a jade ring."""
    p = Prop(256)
    torus(p, 0.011, 0.0032, "enamel", (70, 150, 100), T((0, 0.0142, 0), rot=(90, 0, 0)), seg=40, side=12)
    p.save(out, "scp714")

def bell662(out):
    """SCP-662: a brass butler's hand bell with a wooden handle."""
    p = Prop(256); brass, wood = (205, 160, 70), (95, 55, 28)
    cyl(p, 0.045, 0.024, 0.06, "metal", brass, T(), seg=40, bevel=0.003)
    sphere(p, 0.024, "metal", brass, T((0, 0.06, 0), scale=(1, 0.6, 1)), seg=32, rings=12)
    torus(p, 0.045, 0.004, "metal", brass, T((0, 0.003, 0)), seg=40, side=8)
    cyl(p, 0.009, 0.011, 0.07, "wood", wood, T((0, 0.07, 0)), seg=20, bevel=0.002)
    sphere(p, 0.016, "wood", wood, T((0, 0.145, 0)), seg=24, rings=12)
    p.save(out, "scp662")

def cat529(out):
    """SCP-529, Josie the half-cat: the front half of a grey tabby. The legs are their own parts (they swing in game)."""
    fur, belly, pink, green = (150, 140, 128), (205, 198, 185), (225, 150, 150), (120, 180, 60)
    p = Prop(512)
    box(p, (0.13, 0.12, 0.17), "tabby", fur, T((0, 0.18, -0.035)), r=0.045)          # chest and shoulders, cut off at the back
    sphere(p, 0.068, "tabby", fur, T((0, 0.185, 0.05), scale=(0.95, 0.95, 1)), seg=32, rings=16)
    sphere(p, 0.05, "plush", belly, T((0, 0.15, 0.08), scale=(0.9, 1, 0.6)), seg=24, rings=12)   # pale chest
    sphere(p, 0.066, "tabby", fur, T((0, 0.285, 0.115), scale=(1, 0.92, 0.95)), seg=32, rings=18)   # head
    sphere(p, 0.03, "plush", belly, T((0, 0.262, 0.168), scale=(1.15, 0.8, 0.9)), seg=20, rings=10)  # muzzle
    sphere(p, 0.007, "rubber", pink, T((0, 0.275, 0.19)), seg=12, rings=8)                         # nose
    for sx in (-1, 1):
        cyl(p, 0.024, 0.003, 0.05, "tabby", fur, T((sx * 0.036, 0.322, 0.105), rot=(-10, 0, -sx * 18)), seg=16)   # ears
        sphere(p, 0.011, "lens", green, T((sx * 0.026, 0.295, 0.168)), seg=16, rings=10)                          # eyes
        sphere(p, 0.005, "void", (10, 10, 10), T((sx * 0.026, 0.295, 0.177), scale=(0.5, 1.3, 0.5)), seg=10, rings=8)
    p.save(out, "scp529_body")
    for side, sx in (("L", -1), ("R", 1)):
        q = Prop(128)
        cyl(q, 0.016, 0.019, 0.14, "tabby", fur, T((sx * 0.04, 0.0, 0.06)), seg=16, bevel=0.004)
        sphere(q, 0.02, "plush", belly, T((sx * 0.04, 0.012, 0.066), scale=(1, 0.6, 1.25)), seg=16, rings=8)
        q.save(out, "scp529_leg" + side)

def pods131(out):
    """SCP-131-A (orange) and -B (yellow): teardrop pods on a wheel, with one big eye (eye and pupil are their own parts)."""
    for name, col in (("scp131a_body", (235, 120, 30)), ("scp131b_body", (240, 200, 40))):
        p = Prop(256)
        sphere(p, 0.1, "plastic", col, T((0, 0.13, 0)), seg=40, rings=20)
        cyl(p, 0.092, 0.006, 0.17, "plastic", col, T((0, 0.15, -0.01), rot=(-8, 0, 0)), seg=40)
        torus(p, 0.035, 0.012, "rubber", (40, 40, 40), T((0, 0.035, 0), rot=(0, 0, 90)), seg=24, side=10)   # the wheel
        p.save(out, name)
    q = Prop(256)
    sphere(q, 0.05, "enamel", (245, 245, 240), T((0, 0.15, 0.06), scale=(1, 1, 0.7)), seg=32, rings=16)
    q.save(out, "scp131_eye")
    r = Prop(128)
    sphere(r, 0.024, "lens", (15, 15, 20), T((0, 0.15, 0.092), scale=(1, 1, 0.45)), seg=24, rings=12)
    r.save(out, "scp131_pupil")

def lighter403(out):
    """SCP-403: a worn chrome petrol lighter, lid flipped open: case, lid, chimney with holes, flint wheel and wick."""
    p = Prop(256); chrome, dark, wick = (185, 185, 180), (60, 60, 58), (235, 225, 200)
    box(p, (0.038, 0.04, 0.013), "metal", chrome, T((0, 0.02, 0)), r=0.004)                                  # lower case
    box(p, (0.038, 0.017, 0.013), "metal", chrome, T((-0.0215, 0.05, 0), rot=(0, 0, -100)), r=0.004)      # lid, hinged open to the side
    box(p, (0.03, 0.017, 0.011), "metal", chrome, T((0.002, 0.0485, 0)), r=0.0015)                         # chimney
    for x in (-0.008, 0.0, 0.008):
        for y in (0.045, 0.052):
            for z in (-0.0056, 0.0056):
                box(p, (0.004, 0.004, 0.001), "void", dark, T((x + 0.002, y, z)), r=0.0008)                  # chimney holes
    cyl(p, 0.0045, 0.0045, 0.006, "metal", dark, T((0.0125, 0.059, -0.003), rot=(90, 0, 0)), seg=16)          # flint wheel
    cyl(p, 0.0018, 0.0015, 0.006, "pages", wick, T((0.0, 0.057, 0)), seg=10)                                  # wick
    p.save(out, "scp403")

def pogo677(out):
    """SCP-677: a worn silver pogo stick: rubber tip, plunger, spring, footpegs, main tube and a T handlebar with grips."""
    p = Prop(512); silver, dark, rubber, grip = (190, 192, 195), (70, 72, 75), (30, 30, 30), (40, 40, 45)
    cyl(p, 0.022, 0.018, 0.05, "rubber", rubber, T(), seg=20, bevel=0.004)                               # tip
    cyl(p, 0.011, 0.011, 0.3, "metal", silver, T((0, 0.05, 0)), seg=16)                                  # plunger
    for i in range(9):
        torus(p, 0.024, 0.0035, "metal", dark, T((0, 0.08 + i * 0.022, 0)), seg=24, side=8)               # spring
    cyl(p, 0.019, 0.019, 0.84, "metal", silver, T((0, 0.3, 0)), seg=20, bevel=0.003)                     # main tube
    box(p, (0.07, 0.012, 0.03), "metal", silver, T((0, 0.3, 0)), r=0.004)                                # footpeg bracket
    for sx in (-1, 1):
        box(p, (0.09, 0.02, 0.045), "rubber", rubber, T((sx * 0.08, 0.3, 0)), r=0.006)                   # footpegs
    cyl(p, 0.014, 0.014, 0.42, "metal", silver, T((0.21, 1.14, 0), rot=(0, 0, 90)), seg=16)               # handlebar (a cylinder grows along its own y: rotated, towards -x)
    for sx in (-1, 1):
        cyl(p, 0.019, 0.019, 0.11, "rubber", grip, T((sx * 0.155 + 0.055, 1.14, 0), rot=(0, 0, 90)), seg=16, bevel=0.004)   # grips
    box(p, (0.05, 0.004, 0.012), "pages", (230, 225, 210), T((0, 0.8, 0.0195)), r=0.001)                   # the engraved plate
    p.save(out, "scp677")

def rocket1068(out):
    """SCP-1068: a metre-long white plastic model ICBM: body tube, nose cone, four fins, engine nozzle and a fuse."""
    p = Prop(512); white, grey, dark, fuse = (235, 235, 230), (170, 170, 165), (50, 50, 52), (150, 110, 60)
    cyl(p, 0.028, 0.03, 0.04, "metal", dark, T((0, 0.0, 0)), seg=20, bevel=0.003)                       # nozzle
    cyl(p, 0.045, 0.045, 0.62, "plastic", white, T((0, 0.04, 0)), seg=28, bevel=0.003)                   # first stage
    cyl(p, 0.046, 0.046, 0.012, "plastic", grey, T((0, 0.34, 0)), seg=28)                                 # stage ring
    cyl(p, 0.04, 0.04, 0.2, "plastic", white, T((0, 0.66, 0)), seg=28)                                    # second stage
    cyl(p, 0.04, 0.004, 0.2, "plastic", white, T((0, 0.86, 0)), seg=28)                                   # nose cone
    for a in (0, 90, 180, 270):
        box(p, (0.004, 0.11, 0.07), "plastic", grey, T((0, 0.1, 0), rot=(0, a, 0)) @ T((0, 0, 0.075)), r=0.002)   # fins
    box(p, (0.02, 0.36, 0.003), "print", (60, 60, 60), T((0, 0.45, 0.045)), r=0.001)                     # 'ATOM BUSTER' strip
    cyl(p, 0.0025, 0.0025, 0.09, "pages", fuse, T((0.02, 0.02, 0.0), rot=(0, 0, -65)), seg=8)                # fuse, out of the nozzle
    p.save(out, "scp1068")

def clock768(out):
    """SCP-768: a little travel alarm clock: case with a round face, hands, two bells and a hammer on top, little feet."""
    p = Prop(512); case, face, black, brass = (40, 42, 48), (235, 232, 220), (20, 20, 22), (200, 160, 70)
    box(p, (0.09, 0.09, 0.04), "plastic", case, T((0, 0.057, 0)), r=0.012)                             # case
    cyl(p, 0.036, 0.036, 0.003, "print", face, T((0, 0.057, 0.0185), rot=(90, 0, 0)), seg=32)           # face
    torus(p, 0.037, 0.003, "metal", brass, T((0, 0.057, 0.02), rot=(90, 0, 0)), seg=32, side=8)        # bezel
    for i in range(12):
        a = i * np.pi / 6
        box(p, (0.002, 0.006, 0.001), "void", black, T((np.sin(a) * 0.03, 0.057 + np.cos(a) * 0.03, 0.0225), rot=(0, 0, -i * 30)), r=0.0005)
    box(p, (0.002, 0.02, 0.001), "void", black, T((0.004, 0.064, 0.0235), rot=(0, 0, -25)), r=0.0005)      # hands
    box(p, (0.0015, 0.027, 0.001), "void", black, T((-0.009, 0.066, 0.024), rot=(0, 0, 40)), r=0.0005)
    for sx in (-1, 1):
        sphere(p, 0.02, "metal", brass, T((sx * 0.03, 0.108, 0), scale=(1, 0.7, 1)), seg=24, rings=10)   # bells
        cyl(p, 0.003, 0.003, 0.012, "metal", brass, T((sx * 0.03, 0.096, 0)), seg=8)
        cyl(p, 0.006, 0.006, 0.012, "plastic", black, T((sx * 0.033, 0.0, 0.0)), seg=12)                # feet
    cyl(p, 0.0025, 0.0025, 0.035, "metal", brass, T((0, 0.1, 0)), seg=8)                                  # hammer
    sphere(p, 0.005, "metal", brass, T((0, 0.135, 0)), seg=12, rings=8)
    p.save(out, "scp768")

def soaker3788(out):
    """SCP-3788: a big plastic pump-action water gun, front along +z: body, tank on top, pump under the barrel, grip."""
    p = Prop(512); green, orange, yellow, clear = (70, 190, 60), (245, 130, 30), (250, 210, 40), (150, 200, 230)
    box(p, (0.06, 0.08, 0.32), "plastic", green, T((0, 0.13, 0.02)), r=0.02)                              # body
    cyl(p, 0.012, 0.012, 0.14, "plastic", orange, T((0, 0.15, 0.18), rot=(90, 0, 0)), seg=20)             # barrel
    cyl(p, 0.018, 0.014, 0.03, "plastic", yellow, T((0, 0.15, 0.31), rot=(90, 0, 0)), seg=20, bevel=0.003)   # nozzle
    cyl(p, 0.022, 0.022, 0.1, "plastic", orange, T((0, 0.1, 0.17), rot=(90, 0, 0)), seg=20, bevel=0.004)  # pump
    cyl(p, 0.05, 0.05, 0.2, "glass", clear, T((0, 0.215, -0.08), rot=(90, 0, 0)), seg=28, bevel=0.01)     # tank
    cyl(p, 0.02, 0.02, 0.02, "plastic", orange, T((0, 0.265, -0.03)), seg=16)                              # tank cap
    box(p, (0.045, 0.12, 0.05), "plastic", orange, T((0, 0.06, -0.06), rot=(-15, 0, 0)), r=0.012)         # grip
    box(p, (0.012, 0.04, 0.03), "plastic", yellow, T((0, 0.08, -0.015)), r=0.004)                          # trigger
    box(p, (0.062, 0.02, 0.2), "print", yellow, T((0, 0.13, 0.04)), r=0.006)                               # stripe
    p.save(out, "scp3788")

SLOT_REEL_Y, SLOT_REEL_Z, SLOT_REELS_X = 1.05, 0.15, (-0.11, 0.0, 0.11)
SLOT_LEVER = (0.245, 0.98, 0.02)

def slot142(out):
    """SCP-142: a 1940s 'Black Beauty' slot machine on a stand, front along +z. Parts: cabinet, three reels (each spun
    about its own x axis through (x, SLOT_REEL_Y, SLOT_REEL_Z)) and the lever (pivots about x at SLOT_LEVER)."""
    black, chrome, red, wood, cream = (25, 25, 28), (190, 190, 185), (170, 30, 25), (90, 55, 30), (235, 228, 210)
    p = Prop(1024)
    box(p, (0.5, 0.7, 0.45), "wood", wood, T((0, 0.35, 0)), r=0.02)                                       # stand
    box(p, (0.46, 0.62, 0.4), "enamel", black, T((0, 1.01, 0)), r=0.03)                                   # cabinet
    for dy in (-1, 1):                                                                                     # window frame: bars round the reels
        box(p, (0.4, 0.02, 0.03), "metal", chrome, T((0, SLOT_REEL_Y + dy * 0.075, 0.205)), r=0.006)
    for dx in (-0.19, -0.055, 0.055, 0.19):
        box(p, (0.02, 0.17, 0.03), "metal", chrome, T((dx, SLOT_REEL_Y, 0.205)), r=0.006)
    box(p, (0.3, 0.14, 0.012), "metal", chrome, T((0, 1.24, 0.196)), r=0.006)                              # top badge
    box(p, (0.22, 0.05, 0.012), "enamel", red, T((0, 1.24, 0.203)), r=0.004)
    box(p, (0.32, 0.06, 0.14), "metal", chrome, T((0, 0.78, 0.24)), r=0.01)                                # payout tray
    box(p, (0.28, 0.02, 0.11), "void", black, T((0, 0.805, 0.25)), r=0.004)
    for sx in (-1, 1):
        box(p, (0.02, 0.36, 0.42), "metal", chrome, T((sx * 0.235, 1.02, 0)), r=0.008)                    # side trim
    box(p, (0.24, 0.02, 0.2), "metal", chrome, T((0, 1.33, -0.02)), r=0.006)                               # hopper on top: a tray
    for sx in (-1, 1):
        box(p, (0.012, 0.04, 0.2), "metal", chrome, T((sx * 0.114, 1.35, -0.02)), r=0.004)
    box(p, (0.24, 0.04, 0.012), "metal", chrome, T((0, 1.35, -0.114)), r=0.004)
    box(p, (0.24, 0.04, 0.012), "metal", chrome, T((0, 1.35, 0.074)), r=0.004)
    cyl(p, 0.03, 0.03, 0.03, "metal", chrome, T((0.23, SLOT_LEVER[1], SLOT_LEVER[2]), rot=(0, 0, -90)), seg=20)   # lever hub
    p.save(out, "scp142_body", keep=True)
    syms = [(200, 30, 30), (230, 190, 40), (20, 20, 20), (240, 230, 60), (120, 40, 140), (40, 160, 60)]   # cherry, bell, bar, lemon, plum, 7
    for i, x in enumerate(SLOT_REELS_X):
        q = Prop(256)
        cyl(q, 0.065, 0.065, 0.085, "print", cream, T((x + 0.0425, SLOT_REEL_Y, SLOT_REEL_Z), rot=(0, 0, 90)), seg=36)
        for k, col in enumerate(syms):
            a = k * 2 * np.pi / 6
            box(q, (0.05, 0.035, 0.006), "enamel", col, T((x, SLOT_REEL_Y + np.sin(a) * 0.066, SLOT_REEL_Z + np.cos(a) * 0.066), rot=(-np.degrees(a), 0, 0)), r=0.004)
        q.save(out, "scp142_reel%d" % i, keep=True)
    r = Prop(256)
    cyl(r, 0.012, 0.012, 0.3, "metal", chrome, T((SLOT_LEVER[0], SLOT_LEVER[1], SLOT_LEVER[2])), seg=16)
    sphere(r, 0.035, "enamel", red, T((SLOT_LEVER[0], SLOT_LEVER[1] + 0.31, SLOT_LEVER[2])), seg=24, rings=12)
    r.save(out, "scp142_lever", keep=True)

def vend261(out):
    """SCP-261: a Japanese-style vending machine, front along +z, 0.8 wide, 1.8 tall. Drop slot at the bottom front."""
    p = Prop(1024); white, blue, dark, glass, red = (225, 228, 232), (40, 90, 170), (30, 32, 36), (160, 190, 210), (200, 40, 40)
    box(p, (0.8, 1.8, 0.6), "enamel", white, T((0, 0.9, 0)), r=0.02)                                    # body
    box(p, (0.62, 0.95, 0.02), "void", dark, T((-0.04, 1.2, 0.3)), r=0.005)                                # display, cans on show in front
    cols = [(220, 60, 50), (60, 150, 220), (240, 190, 40), (90, 180, 80), (240, 240, 240), (150, 80, 160)]
    for row in range(3):
        for i in range(6):
            cyl(p, 0.03, 0.03, 0.12, "print", cols[(i + row) % 6], T((-0.29 + i * 0.1, 0.83 + row * 0.3, 0.33)), seg=14)   # cans on show
            box(p, (0.04, 0.02, 0.012), "plastic", red, T((-0.29 + i * 0.1, 0.8 + row * 0.3, 0.37)), r=0.003)             # buttons, on a ledge
    for row in range(3):
        box(p, (0.62, 0.012, 0.08), "metal", (170, 170, 175), T((-0.04, 0.825 + row * 0.3, 0.34)), r=0.003)   # shelves
    box(p, (0.12, 0.5, 0.02), "metal", (170, 170, 175), T((0.33, 1.1, 0.305)), r=0.006)                    # coin panel
    box(p, (0.04, 0.08, 0.012), "void", dark, T((0.33, 1.2, 0.318)), r=0.003)                               # coin slot
    box(p, (0.8, 0.22, 0.03), "enamel", blue, T((0, 1.68, 0.3)), r=0.01)                                   # header
    box(p, (0.5, 0.06, 0.01), "print", white, T((0, 1.68, 0.318)), r=0.003)
    box(p, (0.5, 0.16, 0.04), "plastic", dark, T((-0.04, 0.3, 0.3)), r=0.01)                               # drop flap
    box(p, (0.8, 0.08, 0.6), "metal", dark, T((0, 0.04, 0)), r=0.01)                                       # base
    p.save(out, "scp261")

def snacks261(out):
    """SCP-261's snacks: a can of soda, a bag of crisps, an onigiri."""
    p = Prop(256)
    cyl(p, 0.033, 0.033, 0.12, "metal", (220, 70, 60), T(), seg=24, bevel=0.004)
    box(p, (0.068, 0.04, 0.069), "print", (250, 240, 220), T((0, 0.06, 0)), r=0.03)
    p.save(out, "scp261_soda")
    p = Prop(256)
    box(p, (0.16, 0.22, 0.06), "plastic", (240, 190, 40), T((0, 0.11, 0)), r=0.025)
    box(p, (0.1, 0.06, 0.062), "print", (200, 50, 40), T((0, 0.12, 0)), r=0.01)
    p.save(out, "scp261_crisps")
    p = Prop(256)
    sphere(p, 0.055, "plastic", (245, 245, 240), T((0, 0.05, 0), scale=(1, 0.95, 0.55)), seg=20, rings=10)
    box(p, (0.07, 0.05, 0.065), "print", (25, 40, 30), T((0, 0.022, 0)), r=0.006)
    p.save(out, "scp261_onigiri")

def pen485(out):
    """SCP-485: a black ballpoint click pen, standing on its end, button at the top."""
    p = Prop(256); black, chrome = (22, 22, 26), (200, 200, 200)
    cyl(p, 0.0055, 0.0055, 0.11, "plastic", black, T((0, 0.012, 0)), seg=16, bevel=0.001)
    cyl(p, 0.002, 0.0055, 0.012, "metal", chrome, T((0, 0, 0)), seg=16)                 # tip cone
    cyl(p, 0.0058, 0.0058, 0.012, "metal", chrome, T((0, 0.1, 0)), seg=16)               # band
    cyl(p, 0.0035, 0.0035, 0.012, "metal", chrome, T((0, 0.122, 0)), seg=12)             # button
    box(p, (0.003, 0.05, 0.004), "metal", chrome, T((0, 0.085, 0.0065)), r=0.001)        # clip
    p.save(out, "scp485")

def cake871(out):
    """SCP-871: a small round sponge cake with white icing and a strawberry, on a plate."""
    p = Prop(256)
    cyl(p, 0.1, 0.085, 0.012, "enamel", (240, 240, 236), T(), seg=36, bevel=0.003)                 # plate
    cyl(p, 0.065, 0.065, 0.06, "print", (225, 180, 110), T((0, 0.012, 0)), seg=32, bevel=0.004)    # sponge
    cyl(p, 0.067, 0.067, 0.012, "plastic", (250, 248, 240), T((0, 0.068, 0)), seg=32, bevel=0.005) # icing
    sphere(p, 0.016, "plastic", (210, 30, 40), T((0, 0.088, 0), scale=(1, 1.2, 1)), seg=14, rings=8)  # strawberry
    p.save(out, "scp871")

JACK_HEAD_Y, JACK_LID, JACK_CRANK = 0.065, (0, 0.15, -0.075), (0.078, 0.075, 0)

def jack448(out):
    """SCP-448: a tin jack-in-the-box, front along +z. Parts: box, lid (hinged about x at JACK_LID), crank (turns about x
    at JACK_CRANK), spring (y 0.01..0.11, stretched in game), and two heads (happy and scary), each centred at
    (0, JACK_HEAD_Y, 0) folded inside the box."""
    red, yellow, blue, white, dark = (200, 40, 40), (245, 200, 40), (40, 80, 180), (245, 240, 230), (20, 18, 20)
    p = Prop(512)
    box(p, (0.15, 0.15, 0.15), "paint", red, T((0, 0.075, 0)), r=0.006)
    for sx in (-1, 1):
        box(p, (0.004, 0.11, 0.11), "print", yellow, T((sx * 0.0755, 0.075, 0)), r=0.004)
        box(p, (0.11, 0.11, 0.004), "print", blue, T((0, 0.075, sx * 0.0755)), r=0.004)
    p.save(out, "scp448_box", keep=True)
    p = Prop(256)
    box(p, (0.156, 0.008, 0.156), "paint", red, T((0, 0.154, 0)), r=0.003)
    sphere(p, 0.008, "metal", yellow, T((0, 0.154, 0.08)), seg=10, rings=6)
    p.save(out, "scp448_lid", keep=True)
    p = Prop(256)
    cx, cy, cz = JACK_CRANK
    cyl(p, 0.005, 0.005, 0.02, "metal", (190, 190, 190), T((cx + 0.02, cy, cz), rot=(0, 0, 90)), seg=10)
    box(p, (0.006, 0.05, 0.01), "metal", (190, 190, 190), T((cx + 0.022, cy + 0.022, cz)), r=0.002)
    cyl(p, 0.007, 0.007, 0.02, "wood", yellow, T((cx + 0.025, cy + 0.045, cz), rot=(0, 0, -90)), seg=12)
    p.save(out, "scp448_crank", keep=True)
    p = Prop(256)
    for i in range(7):
        torus(p, 0.025, 0.003, "metal", (200, 200, 200), T((0, 0.015 + i * 0.015, 0)), seg=20, side=6)
    p.save(out, "scp448_spring", keep=True)
    hy = JACK_HEAD_Y
    p = Prop(256)    # happy
    sphere(p, 0.045, "paint", white, T((0, hy, 0)), seg=24, rings=14)
    sphere(p, 0.011, "paint", red, T((0, hy, 0.045)), seg=12, rings=8)                       # nose
    for sx in (-1, 1):
        sphere(p, 0.008, "paint", blue, T((sx * 0.017, hy + 0.015, 0.04)), seg=10, rings=6)   # eyes
        sphere(p, 0.01, "paint", (240, 140, 150), T((sx * 0.028, hy - 0.008, 0.033)), seg=10, rings=6)  # cheeks
    for k in range(7):
        a = np.radians(-50 + k * 100 / 6)
        box(p, (0.008, 0.004, 0.004), "paint", red, T((np.sin(a) * 0.024, hy - 0.018 - np.cos(a) * 0.006 + 0.006, 0.039 + 0.003 * np.cos(a)), rot=(0, 0, np.degrees(a))), r=0.0015)  # smile
    cyl(p, 0.04, 0.0, 0.06, "paint", yellow, T((0, hy + 0.035, 0), rot=(0, 0, 12)), seg=16)    # hat
    sphere(p, 0.009, "paint", red, T((-0.012, hy + 0.094, 0)), seg=10, rings=6)
    p.save(out, "scp448_happy", keep=True)
    p = Prop(256)    # scary
    sphere(p, 0.047, "paint", (200, 196, 185), T((0, hy, 0), scale=(0.95, 1.1, 1)), seg=24, rings=14)
    for sx in (-1, 1):
        sphere(p, 0.012, "void", dark, T((sx * 0.018, hy + 0.016, 0.036), scale=(1, 1.3, 0.6)), seg=12, rings=8)   # sockets
        sphere(p, 0.003, "paint", (255, 30, 20), T((sx * 0.018, hy + 0.014, 0.043)), seg=8, rings=5)                # pupils
    box(p, (0.05, 0.022, 0.012), "void", dark, T((0, hy - 0.02, 0.039)), r=0.004)                                  # mouth
    for k in range(6):
        for row, yy in ((1, -0.01), (-1, -0.03)):
            box(p, (0.004, 0.008, 0.004), "paint", white, T((-0.02 + k * 0.008, hy + yy + row * -0.003, 0.045), rot=(0, 0, 0)), r=0.001)  # teeth
    cyl(p, 0.04, 0.0, 0.06, "paint", (60, 30, 50), T((0, hy + 0.035, 0), rot=(0, 0, -18)), seg=16)                 # tattered hat
    p.save(out, "scp448_scary", keep=True)

ALL = dict(
           scp294_cup=cup294, scp403=lighter403, scp677=pogo677, scp1068=rocket1068, scp3788=soaker3788, scp261s=snacks261, scp485=pen485, scp871=cake871)   # scp294 itself: blender_294.py, scp142: convert_142.py, scp261: convert_261.py, scp448: convert_448.py, scp768: convert_simple.py, scp131: convert_131.py, scp1162: convert_1162.py, scp019/scp714/scp662: convert_simple.py, scp529: blender_529.py, scp2295: blender_2295.py, scp1499: blender_1499.py, scp504: blender_504.py + decals_504.py, scp348: blender_348.py, scp458: blender_458.py, scp178: convert_178.py, scp1025: blender_1025.py, scp063: blender_063.py, scp427: convert_427.py, scp1056: blender_1056.py

if __name__ == "__main__":
    out = sys.argv[1]; os.makedirs(out, exist_ok=True)
    for name, f in ALL.items():
        if len(sys.argv) <= 2 or name in sys.argv[2:]: f(out)
