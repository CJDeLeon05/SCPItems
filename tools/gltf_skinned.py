"""Load a skinned glTF's meshes at their bind pose as plain numpy arrays (positions skinned through the joints, so
models whose raw vertices sit in odd bone spaces come out right). Used by blender_529.py; no Blender needed."""
import json, os, struct
import numpy as np

CT = {5120: np.int8, 5121: np.uint8, 5122: np.int16, 5123: np.uint16, 5125: np.uint32, 5126: np.float32}
NC = {"SCALAR": 1, "VEC2": 2, "VEC3": 3, "VEC4": 4, "MAT4": 16}

def _node_matrix(n):
    if "matrix" in n: return np.array(n["matrix"], dtype=np.float64).reshape(4, 4).T
    M = np.eye(4)
    if "scale" in n: M = np.diag(list(n["scale"]) + [1.0]) @ M
    if "rotation" in n:
        x, y, z, w = n["rotation"]
        R = np.array([[1 - 2 * (y * y + z * z), 2 * (x * y - z * w), 2 * (x * z + y * w)],
                      [2 * (x * y + z * w), 1 - 2 * (x * x + z * z), 2 * (y * z - x * w)],
                      [2 * (x * z - y * w), 2 * (y * z + x * w), 1 - 2 * (x * x + y * y)]])
        Rm = np.eye(4); Rm[:3, :3] = R; M = Rm @ M
    if "translation" in n:
        T = np.eye(4); T[:3, 3] = n["translation"]; M = T @ M
    return M

def load(path, raw=False, prescale=None):
    """prescale: {mesh name substring: factor} applied to raw positions before skinning (fixes unit mix-ups)."""
    g = json.load(open(path, encoding="utf-8"))   # glTF is always UTF-8 (names can be Cyrillic and so on)
    base = os.path.dirname(path)
    bufs = [open(os.path.join(base, b["uri"]), "rb").read() for b in g["buffers"]]

    def acc(i):
        a = g["accessors"][i]; v = g["bufferViews"][a["bufferView"]]
        dt = CT[a["componentType"]]; n = NC[a["type"]]
        off = v.get("byteOffset", 0) + a.get("byteOffset", 0)
        stride = v.get("byteStride", 0); item = np.dtype(dt).itemsize * n
        raw = bufs[v["buffer"]]
        if stride and stride != item:
            out = np.stack([np.frombuffer(raw, dt, n, off + k * stride) for k in range(a["count"])])
        else:
            out = np.frombuffer(raw, dt, a["count"] * n, off).reshape(a["count"], n)
        if a.get("normalized"): out = out.astype(np.float64) / np.iinfo(dt).max
        return out

    # World matrices of every node.
    parent = {}
    for i, n in enumerate(g["nodes"]):
        for c in n.get("children", []): parent[c] = i
    world = {}
    def W(i):
        if i not in world: world[i] = (W(parent[i]) if i in parent else np.eye(4)) @ _node_matrix(g["nodes"][i])
        return world[i]

    parts = []
    for i, n in enumerate(g["nodes"]):
        if "mesh" not in n: continue
        for p in g["meshes"][n["mesh"]]["primitives"]:
            at = p["attributes"]
            P = acc(at["POSITION"]).astype(np.float64)
            N = acc(at["NORMAL"]).astype(np.float64)
            UV = acc(at["TEXCOORD_0"]).astype(np.float64) if "TEXCOORD_0" in at else np.zeros((len(P), 2))
            I = acc(p["indices"]).reshape(-1).astype(np.int64)
            if raw:
                M = np.broadcast_to(np.eye(4), (len(P), 4, 4))
            elif "skin" in n:
                s = g["skins"][n["skin"]]
                ibm = acc(s["inverseBindMatrices"]).reshape(-1, 4, 4).transpose(0, 2, 1).astype(np.float64)
                J = np.stack([W(j) @ ibm[k] for k, j in enumerate(s["joints"])])
                jt = acc(at["JOINTS_0"]).astype(np.int64); wt = acc(at["WEIGHTS_0"]).astype(np.float64)
                wt = wt / np.maximum(wt.sum(1, keepdims=True), 1e-9)
                M = np.einsum("vk,vkij->vij", wt, J[jt])
            else:
                M = np.broadcast_to(W(i), (len(P), 4, 4))
            for key, k in (prescale or {}).items():
                if key in g["meshes"][n["mesh"]]["name"]: P = P * k
            Ph = np.concatenate([P, np.ones((len(P), 1))], 1)
            P2 = np.einsum("vij,vj->vi", M, Ph)[:, :3]
            N2 = np.einsum("vij,vj->vi", M[:, :3, :3], N); N2 /= np.maximum(np.linalg.norm(N2, axis=1, keepdims=True), 1e-9)
            mat = g["materials"][p["material"]] if "material" in p else {}
            tex = None
            bc = mat.get("pbrMetallicRoughness", {}).get("baseColorTexture")
            if bc is not None: tex = os.path.join(base, g["images"][g["textures"][bc["index"]]["source"]]["uri"])
            ntex = None
            if "normalTexture" in mat: ntex = os.path.join(base, g["images"][g["textures"][mat["normalTexture"]["index"]]["source"]]["uri"])
            nscale = ((mat.get("normalTexture") or {}).get("extensions") or {}).get("KHR_texture_transform", {}).get("scale", [1, 1])
            parts.append(dict(name=g["meshes"][n["mesh"]]["name"], P=P2, N=N2, UV=UV, I=I, tex=tex, ntex=ntex,
                              alpha=mat.get("alphaMode", "OPAQUE"), nscale=nscale,
                              color=mat.get("pbrMetallicRoughness", {}).get("baseColorFactor", [1, 1, 1, 1]),
                              rough=mat.get("pbrMetallicRoughness", {}).get("roughnessFactor", 1.0)))
    return parts

if __name__ == "__main__":
    import sys
    for p in load(sys.argv[1]):
        print(p["name"], len(p["P"]), "verts", len(p["I"]) // 3, "tris", p["P"].min(0).round(3), p["P"].max(0).round(3), p["tex"], p["alpha"])
