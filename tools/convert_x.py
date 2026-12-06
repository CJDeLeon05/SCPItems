"""A DirectX text .x model (SCP: Containment Breach's items, Regalis11/scpcb, CC BY-SA 3.0) -> game prop.
Joins every Mesh (frame transforms applied), splits vertices per face corner where MeshNormals index differently,
scales the longest (or a chosen) axis to a size, stands it on y=0, centred. DirectX .x is left-handed with clockwise
front faces, like Unity, so nothing is mirrored and the winding stays.

python convert_x.py <model.x> <texture> <out dir> <name> <axis:size, e.g. y:0.25> [albedo px] [outward]
"outward" is for a closed, roughly convex lump whose faces wind both ways (SCP-148's ingot): every face is turned to
face away from the middle and shaded flat."""
import os, re, struct, sys
import numpy as np
from PIL import Image

NUM = re.compile(r"-?\d+(?:\.\d+)?(?:[eE][-+]?\d+)?")


def block(s, start):
    """The text inside the braces that open at or after start, and the index after the closing brace."""
    i = s.index("{", start); depth = 0
    for j in range(i, len(s)):
        if s[j] == "{": depth += 1
        elif s[j] == "}":
            depth -= 1
            if depth == 0: return s[i + 1:j], j + 1
    raise ValueError("unbalanced braces")


def nums(text):
    return [float(x) for x in NUM.findall(text)]


def faces(vals, at):
    n = int(vals[at]); at += 1; out = []
    for _ in range(n):
        k = int(vals[at]); out.append([int(v) for v in vals[at + 1:at + 1 + k]]); at += 1 + k
    return out, at


def read(path):
    s = open(path, encoding="latin-1").read()
    s = re.sub(r"template\s+\w+\s*\{[^{}]*\}", "", s)     # drop the template declarations
    parts = []

    def walk(text, M):
        pos = 0
        while True:
            m = re.search(r"\b(Frame|Mesh|FrameTransformMatrix)\b[^{]*\{", text[pos:])
            if not m: return
            kind = m.group(1); body, end = block(text, pos + m.start())
            if kind == "FrameTransformMatrix":
                M[:] = np.array(nums(body)[:16]).reshape(4, 4) @ M   # row-vector convention: local * parent
            elif kind == "Frame":
                walk(body, np.array(M))
            else:
                mesh(body, M)
            pos = end

    def mesh(body, M):
        head = body.split("MeshNormals")[0].split("MeshTextureCoords")[0].split("MeshMaterialList")[0]
        v = nums(head); n = int(v[0]); P = np.array(v[1:1 + 3 * n]).reshape(-1, 3)
        F, _ = faces(v, 1 + 3 * n)
        NN = NF = None
        if "MeshNormals" in body:
            nb, _ = block(body, body.index("MeshNormals")); w = nums(nb); k = int(w[0])
            NN = np.array(w[1:1 + 3 * k]).reshape(-1, 3); NF, _ = faces(w, 1 + 3 * k)
        UV = np.zeros((n, 2))
        if "MeshTextureCoords" in body:
            tb, _ = block(body, body.index("MeshTextureCoords")); w = nums(tb); k = int(w[0])
            UV = np.array(w[1:1 + 2 * k]).reshape(-1, 2)
        verts, norms, uvs, tris = [], [], [], []
        for fi, f in enumerate(F):
            corner = []
            for ci, vi in enumerate(f):
                verts.append(P[vi]); uvs.append(UV[vi])
                norms.append(NN[NF[fi][ci]] if NN is not None else (0, 0, 0))
                corner.append(len(verts) - 1)
            for t in range(1, len(corner) - 1): tris.append((corner[0], corner[t], corner[t + 1]))
        P2 = np.c_[np.array(verts), np.ones(len(verts))] @ M
        N2 = np.array(norms) @ M[:3, :3]
        parts.append((P2[:, :3], N2, np.array(uvs), np.array(tris)))

    walk(s, np.eye(4))
    return parts


if __name__ == "__main__":
    src, tex, OUT, NAME, FIT = sys.argv[1:6]
    ALB = int(sys.argv[6]) if len(sys.argv) > 6 else 512
    P, N, UV, I = [], [], [], []
    for p, n, uv, i in read(src):
        I.append(i + sum(len(x) for x in P)); P.append(p); N.append(n); UV.append(uv)
    P, N, UV, I = np.vstack(P), np.vstack(N), np.vstack(UV), np.vstack(I)
    if len(sys.argv) > 7 and sys.argv[7] == "outward":
        mid = P.mean(0)
        f = np.cross(P[I[:, 1]] - P[I[:, 0]], P[I[:, 2]] - P[I[:, 0]])
        flip = (f * (P[I].mean(1) - mid)).sum(1) < 0
        I[flip] = I[flip][:, [0, 2, 1]]
        P, UV = P[I].reshape(-1, 3), UV[I].reshape(-1, 2)          # a vertex per corner: flat faces
        f = np.cross(P[1::3] - P[0::3], P[2::3] - P[0::3])
        N = np.repeat(f, 3, axis=0); I = np.arange(len(P)).reshape(-1, 3)
    if not np.any(N):   # no normals in the file: smooth ones from the faces
        f = np.cross(P[I[:, 1]] - P[I[:, 0]], P[I[:, 2]] - P[I[:, 0]])
        for k in range(3): np.add.at(N, I[:, k], f)
    N = N / np.maximum(np.linalg.norm(N, axis=1, keepdims=True), 1e-9)
    axis, size = FIT.split(":"); ax = "xyz".index(axis)
    P = P * (float(size) / np.ptp(P[:, ax]))
    lo, hi = P.min(0), P.max(0)
    P -= np.array([(lo[0] + hi[0]) / 2, lo[1], (lo[2] + hi[2]) / 2])
    UVu = np.c_[UV[:, 0], 1 - UV[:, 1]]       # .x v runs down the image; Unity's runs up
    with open(os.path.join(OUT, NAME + ".mesh"), "wb") as fh:
        fh.write(struct.pack("<ii", len(P), I.size))
        for a in (P, N, UVu): fh.write(a.astype(np.float32).tobytes())
        fh.write(I.astype(np.int32).tobytes())
    Image.open(tex).convert("RGB").resize((ALB, ALB), Image.LANCZOS).save(os.path.join(OUT, NAME + "_albedo.png"))
    print(NAME + ":", len(P), "verts,", len(I), "tris; size", np.ptp(P, 0).round(3))
