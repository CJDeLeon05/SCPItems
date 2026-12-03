"""Pack SCP-914 from SCP: Secret Laboratory's 914 room (Northwood Studios, CC BY-SA 3.0) for SCPItems.
Usage: python pack_914.py <out dir> [scale]
SL builds the machine into the room's brush mesh: this keeps the central body and the two booths, drops the
pipes, posts and ceiling rails between them, and slides the booths in against the body so it's shorter.
One part per SL material (scp914_<n>), plus the knob and start button as their own parts (they turn/press).
Writes scp914_layout.txt: intake, output, knob and button positions (metres) for the plugin."""
import UnityPy, os, sys, numpy as np
from PIL import Image
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from pack_sl2 import mesh_arrays, normals, write, local, q2m
from UnityPy.helpers.MeshHelper import MeshHandler
D = "Z:/SteamLibrary/steamapps/common/SCP Secret Laboratory/SCPSL_Data/"
ROOM_GO = 30428                      # LCZ_914 / Map_LC_914 / default
SKIP = {0, 3, 6, 8, 9, 16}           # walls, doors, ceiling, white panelling, floors
DOOR_TOP, POST = 0.54, 0.06           # metres, after scaling
CENTRE, OUT_BOOTH, IN_BOOTH = (-275, 280), (-1000, -505), (470, 1000)

def comps(go):
    out = {}
    for c in go.m_Component:
        try: x = (c.component if hasattr(c, "component") else c).read()
        except Exception: continue
        out[x.object_reader.type.name] = x
    return out

def tex_of(mat, prop):
    for k, v in mat.m_SavedProperties.m_TexEnvs:
        if k == prop and v.m_Texture and v.m_Texture.path_id:
            try: return v.m_Texture.read()
            except Exception: return None
    return None

# Final size (metres): wide like REPO's Dinosaur, deep enough to still go through a door side-on, and stood up taller
# than SL's long, low machine (boxes stretch fine; the knob and button keep their shape).
TARGET = np.array([3.1, 1.6, 1.1])

def main(out, scale_override=None):
    os.makedirs(out, exist_ok=True)
    env = UnityPy.load(D + "sharedassets2.assets")
    objs = {o.path_id: o for o in env.objects}
    room = comps(objs[ROOM_GO].read())
    mesh = room["MeshFilter"].m_Mesh.read(); mats = [m.read() for m in room["MeshRenderer"].m_Materials]
    h = MeshHandler(mesh); h.process()
    V = np.array(h.m_Vertices, float).reshape(-1, 3)
    UV = np.array(h.m_UV0, float).reshape(-1, 2)[:len(V)]
    tris = h.get_triangles()
    within = lambda P, r: (P[:, :, 0] >= r[0]).all(1) & (P[:, :, 0] <= r[1]).all(1)
    pieces = {}   # sub -> list of (T, group)
    for i, t in enumerate(tris):
        if i in SKIP: continue
        T = np.array(t); P = V[T]; c = P.mean(1)
        ok = (c[:, 2] < -360) & (P[:, :, 1] < 500).all(1) & (np.abs(c[:, 0]) < 1000)
        for g, r in (("centre", CENTRE), ("out", OUT_BOOTH), ("in", IN_BOOTH)):
            k = ok & within(P, r)
            if k.any(): pieces.setdefault(i, []).append((T[k], g))
    def span(g):
        xs = np.concatenate([V[T][:, :, 0].ravel() for L in pieces.values() for T, gg in L if gg == g]); return xs.min(), xs.max()
    c0, c1 = span("centre"); o0, o1 = span("out"); i0, i1 = span("in")
    shift = {"centre": 0.0, "out": c0 - o1, "in": c1 - i0}
    print("centre", c0, c1, "out booth", o0, o1, "in booth", i0, i1, "shift", shift)
    # The knob and start button, in the room mesh's space.
    extra = {}
    root_tr = room["Transform"]
    for ch in root_tr.m_Children:
        t = ch.read(); go = t.m_GameObject.read(); n = go.m_Name
        if n in ("Knob SCP-914", "Start SCP-914"):
            cs = comps(go); M = local(t)
            m = cs["MeshFilter"].m_Mesh.read()
            Vk, UVk, Ik = mesh_arrays(m, 0, M)
            extra["scp914_knob" if n.startswith("Knob") else "scp914_button"] = (Vk, UVk, Ik, cs["MeshRenderer"].m_Materials[0].read(), M[:3, 3].copy())
    # Gather everything, apply shifts, find bounds.
    parts = {}
    for i, L in pieces.items():
        Vs, UVs, Is, off = [], [], [], 0
        for T, g in L:
            used = np.unique(T); remap = -np.ones(len(V), np.int64); remap[used] = np.arange(len(used))
            Vp = V[used] + np.array([shift[g], 0, 0]); Vs.append(Vp); UVs.append(UV[used]); Is.append(remap[T].ravel() + off); off += len(used)
        parts[f"scp914_{i}"] = (np.vstack(Vs), np.vstack(UVs), np.concatenate(Is), mats[i])
    for k, (Vk, UVk, Ik, mat, _) in extra.items(): parts[k] = (Vk, UVk, Ik, mat)
    allV = np.vstack([p[0] for p in parts.values()]); lo, hi = allV.min(0), allV.max(0)
    size = hi - lo
    # SL faces the panel down +z with the intake at +x: keep that.
    s = scale_override if scale_override else 0.95 / size[2]       # about 0.95 m deep: fits through a door side-on
    origin = np.array([(lo[0] + hi[0]) / 2, lo[1], (lo[2] + hi[2]) / 2])
    print("SL size", size.round(0), "-> metres", (size * s).round(3), "scale", round(s, 6))
    booths = [tuple(sorted(((a + shift[g]) - origin[0]) * s for a in r)) for g, r in (("in", (i0, i1)), ("out", (o0, o1)))]
    texdone = {}
    for name, (Vp, UVp, Ip, mat) in parts.items():
        Vm = (Vp - origin) * s
        if name in ("scp914_knob", "scp914_button"):
            pivot = (extra[name][4] - origin) * s; Vm = Vm - pivot    # its own origin at its pivot
        else:
            # Widen each booth's doorway: SL's is about 0.3 m wide here, too narrow for most loot. Take out the
            # front wall under the lintel, keeping the corner posts.
            T = Ip.reshape(-1, 3); c = Vm[T].mean(1); drop = np.zeros(len(T), bool)
            for b0, b1 in booths: drop |= (c[:, 2] > 0.12) & (c[:, 1] < DOOR_TOP) & (c[:, 0] > b0 + POST) & (c[:, 0] < b1 - POST)
            if drop.any():
                T = T[~drop]; used = np.unique(T); remap = -np.ones(len(Vm), np.int64); remap[used] = np.arange(len(used))
                Vm, UVp, Ip = Vm[used], UVp[used], remap[T].ravel()
        k = TARGET / (size * s)
        Vm = Vm * (np.full(3, k[0] * 1.3) if name in ("scp914_knob", "scp914_button") else k)
        write(f"{out}/{name}.mesh", Vm, normals(Vm, Ip), UVp, Ip)
        alb = tex_of(mat, "_MainTex"); nrm = tex_of(mat, "_BumpMap")
        col = None
        for k, v in mat.m_SavedProperties.m_Colors:
            if k == "_Color": col = v
        if alb is not None:
            img = alb.image.convert("RGB")
            if max(img.size) > 512: img = img.resize((512, 512), Image.LANCZOS)
            if col is not None and (col.r, col.g, col.b) != (1, 1, 1):
                a = np.array(img, float) * np.array([col.r, col.g, col.b]); img = Image.fromarray(np.clip(a, 0, 255).astype("uint8"))
            img.save(f"{out}/{name}_albedo.png", optimize=True)
        else:
            c = (col.r, col.g, col.b) if col is not None else (0.6, 0.6, 0.6)
            Image.new("RGB", (8, 8), tuple(int(255 * x) for x in c)).save(f"{out}/{name}_albedo.png")
        if nrm is not None: nrm.image.convert("RGB").resize((512, 512), Image.LANCZOS).save(f"{out}/{name}_normal.png", optimize=True)
        # SL's brush textures repeat many times across a face. Without a normal map the plugin would load the albedo as a
        # flat-colour palette (clamped, unfiltered), which smears instead of repeating: give it a flat one.
        else: Image.new("RGB", (4, 4), (128, 128, 255)).save(f"{out}/{name}_normal.png")
        print(name, mat.m_Name, len(Vm), "verts", len(Ip) // 3, "tris", "albedo" if alb is not None else "colour", "normal" if nrm is not None else "")
    # Where things are, for the plugin (metres, model space).
    def m(p): return (np.array(p, float) - origin) * s
    lay = {
        "intake": m([(i0 + i1) / 2 + shift["in"], 0, -640]),
        "output": m([(o0 + o1) / 2 + shift["out"], 0, -640]),
        "knob": (extra["scp914_knob"][4] - origin) * s,
        "button": (extra["scp914_button"][4] - origin) * s,
        "size": size * s,
    }
    k = TARGET / (size * s)
    for key in ("intake", "output", "knob", "button", "size"): lay[key] = lay[key] * k
    lay["stretch"] = k
    with open(f"{out}/scp914_layout.txt", "w") as fh:
        for k, v in lay.items(): fh.write(k + " " + " ".join(f"{x:.4f}" for x in v) + chr(10)); print(k, v.round(3))
    print("parts:", ", ".join(f'"{n}"' for n in parts))

if __name__ == "__main__":
    main(sys.argv[1], float(sys.argv[2]) if len(sys.argv) > 2 else None)
