"""SCP: Containment Breach's SCP-066 (GFX/npcs/scp-066.b3d, Regalis11/scpcb, CC BY-SA 3.0) -> game prop.
Reads the Blitz3D .b3d (static, bind pose), joins every mesh, scales it to a height, stands it on y=0, centred.
Blitz3D axes are Unity's (x right, y up, z forward, left-handed), so nothing is mirrored and the winding stays as it is.

python convert_066.py <scp-066.b3d> <diffuse.jpg> <normal.png> <out dir> [height m]"""
import os, struct, sys
import numpy as np
from PIL import Image


def quat_mat(w, x, y, z):
    return np.array([[1 - 2 * (y * y + z * z), 2 * (x * y - z * w), 2 * (x * z + y * w)],
                     [2 * (x * y + z * w), 1 - 2 * (x * x + z * z), 2 * (y * z - x * w)],
                     [2 * (x * z - y * w), 2 * (y * z + x * w), 1 - 2 * (x * x + y * y)]])


def read(path):
    b = open(path, "rb").read()
    out = []   # (P, N, UV, I, brush) in model space

    def cstr(o):
        e = b.index(b"\0", o)
        return b[o:e].decode("latin-1"), e + 1

    def chunks(o, end):
        while o + 8 <= end:
            tag = b[o:o + 4].decode("latin-1"); n = struct.unpack_from("<i", b, o + 4)[0]
            yield tag, o + 8, o + 8 + n
            o += 8 + n

    def node(o, end, parent):
        name, o = cstr(o)
        px, py, pz, sx, sy, sz, rw, rx, ry, rz = struct.unpack_from("<10f", b, o); o += 40
        M = np.eye(4)
        M[:3, :3] = quat_mat(rw, rx, ry, rz) @ np.diag([sx, sy, sz]); M[:3, 3] = (px, py, pz)
        W = parent @ M
        for tag, s, e in chunks(o, end):
            if tag == "MESH": mesh(s, e, W)
            elif tag == "NODE": node(s, e, W)

    def mesh(o, end, W):
        o += 4   # brush id
        P = N = UV = None; tris = []
        for tag, s, e in chunks(o, end):
            if tag == "VRTS":
                flags, sets, size = struct.unpack_from("<3i", b, s); s += 12
                per = 3 + (3 if flags & 1 else 0) + (4 if flags & 2 else 0) + sets * size
                a = np.frombuffer(b[s:e], np.float32).reshape(-1, per)
                P = a[:, :3]; k = 3
                if flags & 1: N = a[:, 3:6]; k = 6
                if flags & 2: k += 4
                UV = a[:, k:k + 2] if sets else np.zeros((len(a), 2), np.float32)
            elif tag == "TRIS":
                tris.append((struct.unpack_from("<i", b, s)[0], np.frombuffer(b[s + 4:e], np.int32).reshape(-1, 3)))
        I = np.vstack([t for _, t in tris])
        P = (np.c_[P, np.ones(len(P))] @ W.T)[:, :3]
        if N is None:
            N = np.zeros_like(P)
            f = np.cross(P[I[:, 1]] - P[I[:, 0]], P[I[:, 2]] - P[I[:, 0]])
            for k in range(3): np.add.at(N, I[:, k], f)
        else:
            N = N @ np.linalg.inv(W[:3, :3])
        N = N / np.maximum(np.linalg.norm(N, axis=1, keepdims=True), 1e-9)
        for brush, t in tris: out.append((P, N, UV, t, brush))   # one part per brush (texture); vertices shared

    assert b[:4] == b"BB3D", "not a .b3d"
    for tag, s, e in chunks(12, len(b)):
        if tag == "NODE": node(s, e, np.eye(4))
    return out


if __name__ == "__main__":
    src, dif, nrm, OUT = sys.argv[1:5]
    height = float(sys.argv[5]) if len(sys.argv) > 5 else 0.3
    parts = read(src)
    P, N, UV, I = [], [], [], []
    for p, n, uv, i, _ in parts:
        I.append(i + sum(len(x) for x in P)); P.append(p); N.append(n); UV.append(uv)
    P, N, UV, I = np.vstack(P), np.vstack(N), np.vstack(UV), np.vstack(I)
    P = P * (height / np.ptp(P[:, 1]))
    lo, hi = P.min(0), P.max(0)
    P -= np.array([(lo[0] + hi[0]) / 2, lo[1], (lo[2] + hi[2]) / 2])
    UVu = np.c_[UV[:, 0], 1 - UV[:, 1]]       # Blitz3D v runs down the image; Unity's runs up
    with open(os.path.join(OUT, "scp066.mesh"), "wb") as fh:
        fh.write(struct.pack("<ii", len(P), I.size))
        for a in (P, N, UVu): fh.write(a.astype(np.float32).tobytes())
        fh.write(I.astype(np.int32).tobytes())
    Image.open(dif).convert("RGB").resize((512, 512), Image.LANCZOS).save(os.path.join(OUT, "scp066_albedo.png"))
    Image.open(nrm).convert("RGB").resize((256, 256), Image.LANCZOS).save(os.path.join(OUT, "scp066_normal.png"))
    print("scp066:", len(parts), "meshes,", len(P), "verts,", len(I), "tris; size", np.ptp(P, 0).round(3))
