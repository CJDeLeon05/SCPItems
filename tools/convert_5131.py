"""SCP: Containment Breach's SCP-513-1 (GFX/npcs/bll.b3d + bll.jpg, Regalis11/scpcb, CC BY-SA 3.0) -> game model.
The model is stored in a T-pose, so it's posed at one frame of its own idle animation (Containment Breach plays
frames 2-74 while it stands): bones, bone weights and keyframes are read from the .b3d and the mesh is skinned once.
Then it's scaled to a height, stood on y=0 and centred. It has no normal map, so a flat one is written.

python convert_5131.py <bll.b3d> <bll.jpg> <out dir> [height m] [frame]"""
import os, struct, sys
import numpy as np
from PIL import Image


def quat_mat(w, x, y, z):
    n = np.sqrt(w * w + x * x + y * y + z * z) or 1.0
    w, x, y, z = w / n, x / n, y / n, z / n
    return np.array([[1 - 2 * (y * y + z * z), 2 * (x * y - z * w), 2 * (x * z + y * w)],
                     [2 * (x * y + z * w), 1 - 2 * (x * x + z * z), 2 * (y * z - x * w)],
                     [2 * (x * z - y * w), 2 * (y * z + x * w), 1 - 2 * (x * x + y * y)]])


def trs(p, s, q):
    # Blitz3D's quaternions turn the other way round from the usual convention (its w is negated).
    M = np.eye(4); M[:3, :3] = quat_mat(-q[0], q[1], q[2], q[3]) @ np.diag(s); M[:3, 3] = p
    return M


def sample(keys, frame, rest):
    """Value of one channel at `frame`: linear between the keys either side (quaternions nlerped)."""
    if not keys: return rest
    keys = sorted(keys)
    if frame <= keys[0][0]: return keys[0][1]
    for (f0, v0), (f1, v1) in zip(keys, keys[1:]):
        if f0 <= frame <= f1:
            t = 0 if f1 == f0 else (frame - f0) / (f1 - f0)
            v0, v1 = np.array(v0), np.array(v1)
            if len(v0) == 4 and np.dot(v0, v1) < 0: v1 = -v1
            v = v0 + (v1 - v0) * t
            return v / np.linalg.norm(v) if len(v) == 4 else v
    return keys[-1][1]


def read_posed(path, frame):
    b = open(path, "rb").read()
    assert b[:4] == b"BB3D", "not a .b3d"
    nodes = []   # dict(parent, rest (p,s,q), keys {pos,scl,rot}, bone [(vid, w)], mesh)

    def cstr(o):
        e = b.index(b"\0", o)
        return b[o:e].decode("latin-1"), e + 1

    def chunks(o, end):
        while o + 8 <= end:
            tag = b[o:o + 4].decode("latin-1"); n = struct.unpack_from("<i", b, o + 4)[0]
            yield tag, o + 8, o + 8 + n
            o += 8 + n

    def node(o, end, parent, mesh_owner):
        name, o = cstr(o)
        v = struct.unpack_from("<10f", b, o); o += 40
        me = dict(name=name, parent=parent, rest=(v[0:3], v[3:6], v[6:10]), keys=dict(pos=[], scl=[], rot=[]), bone=None, mesh=None)
        idx = len(nodes); nodes.append(me)
        for tag, s, e in chunks(o, end):
            if tag == "MESH": me["mesh"] = mesh(s, e); mesh_owner = idx
            elif tag == "BONE":
                a = np.frombuffer(b[s:e], dtype=np.dtype([("v", "<i4"), ("w", "<f4")]))
                me["bone"] = (a["v"].copy(), a["w"].copy())
            elif tag == "KEYS":
                flags = struct.unpack_from("<i", b, s)[0]; s += 4
                per = 4 + (12 if flags & 1 else 0) + (12 if flags & 2 else 0) + (16 if flags & 4 else 0)
                while s + per <= e:
                    f = struct.unpack_from("<i", b, s)[0]; k = s + 4
                    if flags & 1: me["keys"]["pos"].append((f, struct.unpack_from("<3f", b, k))); k += 12
                    if flags & 2: me["keys"]["scl"].append((f, struct.unpack_from("<3f", b, k))); k += 12
                    if flags & 4: me["keys"]["rot"].append((f, struct.unpack_from("<4f", b, k))); k += 16
                    s += per
            elif tag == "NODE": node(s, e, idx, mesh_owner)

    def mesh(o, end):
        o += 4
        P = N = UV = None; tris = []
        for tag, s, e in chunks(o, end):
            if tag == "VRTS":
                flags, sets, size = struct.unpack_from("<3i", b, s); s += 12
                per = 3 + (3 if flags & 1 else 0) + (4 if flags & 2 else 0) + sets * size
                a = np.frombuffer(b[s:e], np.float32).reshape(-1, per)
                P = a[:, :3].astype(np.float64); k = 3
                if flags & 1: N = a[:, 3:6].astype(np.float64); k = 6
                if flags & 2: k += 4
                UV = a[:, k:k + 2] if sets else np.zeros((len(a), 2), np.float32)
            elif tag == "TRIS":
                tris.append(np.frombuffer(b[s + 4:e], np.int32).reshape(-1, 3))
        return P, N, UV, np.vstack(tris)

    for tag, s, e in chunks(12, len(b)):
        if tag == "NODE": node(s, e, -1, None)

    def world(posed):
        W = []
        for n in nodes:
            p, s, q = n["rest"]
            if posed:
                p = sample(n["keys"]["pos"], frame, p); s = sample(n["keys"]["scl"], frame, s); q = sample(n["keys"]["rot"], frame, q)
            M = trs(p, s, q)
            W.append(M if n["parent"] < 0 else W[n["parent"]] @ M)
        return W

    Wb, Wp = world(False), world(True)
    mi = next(i for i, n in enumerate(nodes) if n["mesh"] is not None)
    P, N, UV, I = nodes[mi]["mesh"]
    Pb = (np.c_[P, np.ones(len(P))] @ Wb[mi].T)[:, :3]          # bind pose, model space
    out = np.zeros_like(Pb); wsum = np.zeros(len(Pb))
    for i, n in enumerate(nodes):
        if not n["bone"]: continue
        vid, w = n["bone"]
        S = Wp[i] @ np.linalg.inv(Wb[i])
        moved = (np.c_[Pb[vid], np.ones(len(vid))] @ S.T)[:, :3]
        np.add.at(out, vid, moved * w[:, None]); np.add.at(wsum, vid, w)
    free = wsum < 1e-6
    out[~free] /= wsum[~free, None]; out[free] = Pb[free]
    # Normals from the posed shape (smooth, shared vertices).
    Nn = np.zeros_like(out)
    f = np.cross(out[I[:, 1]] - out[I[:, 0]], out[I[:, 2]] - out[I[:, 0]])
    for k in range(3): np.add.at(Nn, I[:, k], f)
    Nn /= np.maximum(np.linalg.norm(Nn, axis=1, keepdims=True), 1e-9)
    return out, Nn, UV, I, sum(1 for n in nodes if n["bone"]), max((k[0] for n in nodes for k in n["keys"]["rot"]), default=0)


if __name__ == "__main__":
    src, dif, OUT = sys.argv[1:4]
    height = float(sys.argv[4]) if len(sys.argv) > 4 else 2.2
    frame = float(sys.argv[5]) if len(sys.argv) > 5 else 2
    P, N, UV, I, nb, last = read_posed(src, frame)
    P = P * (height / np.ptp(P[:, 1]))
    lo, hi = P.min(0), P.max(0)
    P -= np.array([(lo[0] + hi[0]) / 2, lo[1], (lo[2] + hi[2]) / 2])
    UVu = np.c_[UV[:, 0], 1 - UV[:, 1]]       # Blitz3D v runs down the image; Unity's runs up
    with open(os.path.join(OUT, "scp5131.mesh"), "wb") as fh:
        fh.write(struct.pack("<ii", len(P), I.size))
        for a in (P, N, UVu): fh.write(a.astype(np.float32).tobytes())
        fh.write(I.astype(np.int32).tobytes())
    Image.open(dif).convert("RGB").resize((512, 512), Image.LANCZOS).save(os.path.join(OUT, "scp5131_albedo.png"))
    Image.new("RGB", (8, 8), (128, 128, 255)).save(os.path.join(OUT, "scp5131_normal.png"))
    print(f"scp5131: frame {frame} of {last}, {nb} bones, {len(P)} verts, {len(I)} tris; size {np.ptp(P, 0).round(3)}")
