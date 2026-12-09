"""Pack multi-part SCP: Secret Laboratory models (Northwood Studios, CC BY-SA 3.0) for SCPItems.
Usage: python pack_sl2.py <out dir> <item> [<item> ...]
Each output part is one .mesh (same format as pack_sl.py) plus its own _albedo/_normal png (or a flat colour).
Parts of one item share one origin and scale, and keep their places relative to each other
(taken from the pickup prefab that holds all of them)."""
import UnityPy, struct, sys, os, subprocess, tempfile, numpy as np
from PIL import Image
from UnityPy.helpers.MeshHelper import MeshHandler
from UnityPy.export import AudioClipConverter
D = "Z:/SteamLibrary/steamapps/common/SCP Secret Laboratory/SCPSL_Data/"
FILES = ["resources.assets", "sharedassets1.assets", "sharedassets2.assets"]
Z_UP = [[1, 0, 0], [0, 0, 1], [0, -1, 0]]   # SL's Blender-exported meshes: z up, facing -y

GAP = (0.0, -0.17, 0.0)
AX_3X = [[0, 0, -1], [1, 0, 0], [0, -1, 0]]   # barrel down -y -> +z, top along +x -> +y
AX_JB = [[-1, 0, 0], [0, 0, 1], [0, 1, 0]]    # head along +z -> +y
AX_A7 = [[1, 0, 0], [0, 0, 1], [0, -1, 0]]   # barrel down -y -> +z, top along +z -> +y
AX_COM = [[-1, 0, 0], [0, 0, 1], [0, 1, 0]]   # barrel along +y -> +z
AX_HID = [[-1, 0, 0], [0, 0, 1], [0, 1, 0]]   # emitters along +y -> +z, handle on top

ITEMS = {
    "1509": dict(axes=[[0, 0, -1], [-1, 0, 0], [0, 1, 0]], longest=0.8, parts={   # blade along -x -> +y (point up), handle at the bottom
        "scp1509": dict(src=[("SCP1509_LOD0", 0)], albedo="SCP1509_Albedo", normal="SCP1509_Normal")},
        textures={"scp1509_blood_albedo": "SCP1509_Albedo_Blood"},
        sounds={"1509 NEW STAB SOUND": "scp1509_stab1", "1509 NEW STAB SOUND 2": "scp1509_stab2", "1509 NEW STAB SOUND 3": "scp1509_stab3"}),
    "1576": dict(axes=[[1, 0, 0], [0, 1, 0], [0, 0, 1]], longest=0.5, parts={
        "scp1576_body": dict(src=[("Mesh_1576_LOD0", 0)], albedo="Mat_1576_AlbedoTransparency", normal="Mat_1576_Normal"),
        "scp1576_belt": dict(src=[("Mesh_1576_LOD0", 1)], albedo="Mat_1576Belt_AlbedoTransparency", normal="Mat_1576Belt_Normal")},
        sounds={"1576_crank": "scp1576_crank", "1576_record_on": "scp1576_on", "1576_record_off": "scp1576_off",
                "1576_Loop_main": "scp1576_loop", "1576_Equip": "scp1576_equip"}),
    "244": dict(axes=[[1, 0, 0], [0, 1, 0], [0, 0, 1]], height=0.4, parts={
        "scp244a_jar": dict(src=[("SCP_244_A_Jar", 1), ("SCP_244_A_Cap", 1)], albedo="SCP_244_A_mat_AlbedoTransparency", normal="SCP_244_A_mat_Normal"),
        "scp244a_orn": dict(src=[("SCP_244_A_Jar", 0), ("SCP_244_A_Cap", 0)], albedo="SCP_244_Ornaments_AlbedoTransparency", normal="SCP_244_Ornaments_Normal")},
        sounds={"244Emit3": "scp244_emit", "244Pressure": "scp244_pressure"}, trim={"scp244_emit": 6.0}),
    "244b": dict(axes=[[1, 0, 0], [0, 1, 0], [0, 0, 1]], height=0.4, parts={
        "scp244b_jar": dict(src=[("SCP_244_B_Jar", 1), ("SCP_244_B_Tap", 1)], albedo="SCP_244_B_mat_AlbedoTransparency", normal="SCP_244_B_mat_Normal"),
        "scp244b_orn": dict(src=[("SCP_244_B_Jar", 0), ("SCP_244_B_Tap", 0)], albedo="SCP_244_Ornaments_AlbedoTransparency", normal="SCP_244_Ornaments_Normal")},
        sounds={}),
    "2176": dict(axes=Z_UP, longest=0.16, parts={
        "scp2176_base": dict(src=[("2176_Base_Mesh_LODO", 0)], albedo="bulb_Material.004_AlbedoTransparency", normal="bulb_Material.004_Normal"),
        "scp2176_glass": dict(src=[("2176_Glass_Mesh_LODO", 0)], color=(0.78, 0.86, 0.80))},
        sounds={"LightBulbDrop": "scp2176_drop", "LightBulbThrowLights": "scp2176_lights", "LightBulbAmbiance": "scp2176_hum"}, trim={"scp2176_hum": 4.0, "scp2176_drop": 3.0, "scp2176_lights": 4.0}),
    "1853": dict(axes=Z_UP, height=0.24, parts={
        "scp1853_body": dict(src=[("LOD0_Mesh_1853", 0)], albedo="Mat_1853_AlbedoTransparency", normal="Mat_1853_Normal"),
        "scp1853_glass": dict(src=[("LOD0_Mesh_1853", 1)], color=(0.55, 0.70, 0.55)),
        "scp1853_liquid": dict(src=[("LOD0_Mesh_1853_Liquid", 0)], color=(0.20, 0.75, 0.15))},
        sounds={"1853_Use": "scp1853_use", "1853_Equip": "scp1853_equip", "1853_Danger_Increase": "scp1853_danger",
                "1853_Subtle_Heartbeat": "scp1853_heartbeat"}, trim={"scp1853_heartbeat": 1.3, "scp1853_danger": 3.0}),
    # Weapons. Guns point down +z with the grip under them; the Jailbird stands along +y (handle at the bottom).
    "3x": dict(axes=AX_3X, longest=0.62, parts={
        "x3_back": dict(src=[("X-3_LOD0", 0)], albedo="back_AlbedoTransparency", normal="back_Normal"),
        "x3_front": dict(src=[("X-3_LOD0", 1)], albedo="front_AlbedoTransparency", normal="front_Normal"),
        "x3_parts": dict(src=[("X-3_LOD0", 2)], albedo="parts_AlbedoTransparency", normal="parts_Normal")},
        sounds={"3x_single_shot": "x3_shot", "3x_reload": "x3_reload", "3x_draw": "x3_draw", "3x_pickup": "x3_pickup",
                "SingleDisruptorTracer": "x3_tracer", "3x_select_single": "x3_click"},
        trim={"x3_reload": 3.2, "x3_pickup": 1.6}),
    "jailbird": dict(axes=AX_JB, longest=0.95, parts={
        "jailbird": dict(src=[("Mesh_Jailbird", 0)], albedo="Mat_Jailbird_AlbedoTransparency", normal="Mat_Jailbird_Normal")},
        textures={"jailbird_emission": "Mat_Jailbird_Emission"},
        sounds={"Charge_Start_fixed": "jb_charge_start", "Charge_Run_fixed": "jb_charge_run", "Charge_Swing_fixed": "jb_charge_swing",
                "Normal_Swing": "jb_swing", "Charged_Discard": "jb_discard", "Equip No Charge": "jb_nocharge"},
        trim={"jb_charge_start": 2.2}),
    "microhid": dict(axes=AX_HID, longest=0.75, parts={
        "microhid_teslas": dict(src=[("MicroHID", 0)],
                                albedo="MicroHID_Teslas_BaseMap", normal="MicroHID_Teslas_Normal"),
        "microhid_mecha": dict(src=[("MicroHID", 1)], albedo="MicroHID_MechaParts_BaseMap", normal="MicroHID_MechaParts_Normal"),
        "microhid_body": dict(src=[("MicroHID", 2)], albedo="MicroHID_Structure_BaseMap", normal="MicroHID_Structure_Normal")},
        sounds={"WindUpLight": "hid_windup", "FireLight": "hid_fire", "WindUpBroken": "hid_winddown", "overcharge": "hid_overcharge"},
        loop={"hid_fire": (2.0, 6.5)}),
    # Easter-egg guns from SCP-914: the A7 (handgun base) and COM-45 (shotgun base).
    "a7": dict(axes=AX_A7, longest=0.6, posed_smr="A7_Material", parts={
        "a7": dict(src=[("Mesh_A7.001", 0)], albedo="Mat_A7_AlbedoTransparency", normal="Mat_A7_Normal")},
        sounds={"A7Fire": "a7_fire", "A7Draw": "a7_draw"}),
    "com45": dict(axes=AX_COM, longest=0.36, parts={
        "com45": dict(src=[("ruger", 0), ("ruger_barrel", 0), ("ruger_mag", 0), ("ruger_slide'", 0), ("ruger_chamberindicator", 0)],
                      albedo="COM15_AlbedoTransparency", normal="COM15_Normal")},
        sounds={"COM15 Firing": "com45_fire", "COM15 SlidePull": "com45_pump", "COM15 Equip": "com45_equip"}),
    # SCP-079 from its containment room (sharedassets2). Small: one CRT with its face. Large: the whole bank.
    # Afterwards: cap_holes.py scp079l_crt.mesh x 0.2 and cap_holes.py scp079l_main.mesh x 0.15 (SL left their sides open).
    "079s": dict(axes=Z_UP, height=0.45, filters="sharedassets2.assets", parts={
        "scp079s_crt": dict(src=[("079MainCrt_lp.002", 0, 0)], albedo="SCP079 game_079Main_AlbedoTransparency", normal="SCP079 game_079Main_Normal"),
        "scp079s_face": dict(src=[("079Crt_lp.001", 0, 0)], albedo="079_Eye_Emission_Brighter")},
        textures={"scp079_eye_red": "079_Eye_Emission_Red"}, sounds={}),
    # Cropped (fractions of the desk's bounds, x and z) to the CRT and the computer under it.
    "079l": dict(axes=Z_UP, height=0.9, crop=(0.21, 0.505, 0.16, 1.0), filters="sharedassets2.assets", parts={
        "scp079l_main": dict(src=[("079Main_lp.001", 0)], albedo="SCP079 game_079Main_AlbedoTransparency", normal="SCP079 game_079Main_Normal"),
        # In the room the CRT stands on a shelf; here it sits down on the computer (metres, after scaling).
        "scp079l_crt": dict(src=[("079MainCrt_lp.002", 0, 0)], shift=GAP, albedo="SCP079 game_079Main_AlbedoTransparency", normal="SCP079 game_079Main_Normal"),
        "scp079l_face": dict(src=[("079Crt_lp.001", 0, 0)], shift=GAP, albedo="079_Eye_Emission_Brighter")},
        sounds={}),
    # SCP-106 (the Old Man), skinned: baked into the pose saved in his prefab (hunched, arms down).
    # His saved pose is mid-stride and leans forward ~13 degrees, which looks like he's tipping over when he stands
    # still: "upright" shears most of that lean out (feet stay put, the hunch of his head and shoulders stays).
    "106": dict(axes=Z_UP, height=2.05, posed_smr="Larry", upright=0.85, parts={
        "scp106": dict(src=[("LOWpoly", 0)], albedo="106_AlbedoTransparency", normal="106_Normal")},
        sounds={"106_breathing": "scp106_breath", "106 subtle jumpscare": "scp106_sting"}, trim={"scp106_breath": 8.0}),
}

def q2m(q):
    x, y, z, w = q.x, q.y, q.z, q.w
    return np.array([[1-2*(y*y+z*z), 2*(x*y-z*w), 2*(x*z+y*w)], [2*(x*y+z*w), 1-2*(x*x+z*z), 2*(y*z-x*w)], [2*(x*z-y*w), 2*(y*z+x*w), 1-2*(x*x+y*y)]])

def local(t):
    M = np.eye(4); s = t.m_LocalScale
    M[:3, :3] = q2m(t.m_LocalRotation) * np.array([s.x, s.y, s.z]); p = t.m_LocalPosition; M[:3, 3] = [p.x, p.y, p.z]
    return M

def chain(t):
    """World matrix and the root transform's path id."""
    M = local(t); f = t.m_Father; root = t
    while f and f.path_id:
        root = f.read(); M = local(root) @ M; f = root.m_Father
    return M, root.m_GameObject.path_id

def go_transform(go):
    for c in go.m_Component:
        comp = c.component if hasattr(c, "component") else c
        try:
            o = comp.read()
            if o.object_reader.type.name == "Transform": return o
        except Exception: pass
    return None

def mesh_arrays(mesh, sub, M=None, skin=None):
    h = MeshHandler(mesh); h.process()
    V = np.array(h.m_Vertices, float).reshape(-1, 3)
    UV = np.array(h.m_UV0 or [0.0] * (len(V) * 2), float).reshape(-1, 2)[:len(V)]
    if skin is not None: V = skin(h, V)
    tris = h.get_triangles()
    I = np.array([i for tri in tris[sub] for i in tri], np.int64)
    if M is not None: V = V @ M[:3, :3].T + M[:3, 3]
    used = np.unique(I); remap = -np.ones(len(V), np.int64); remap[used] = np.arange(len(used))
    return V[used], UV[used], remap[I]

def normals(V, I):
    N = np.zeros_like(V); T = I.reshape(-1, 3)
    fn = np.cross(V[T[:, 1]] - V[T[:, 0]], V[T[:, 2]] - V[T[:, 0]])
    for k in range(3): np.add.at(N, T[:, k], fn)
    return N / np.maximum(np.linalg.norm(N, axis=1, keepdims=True), 1e-9)

def write(path, V, N, UV, I):
    with open(path, "wb") as fh:
        fh.write(struct.pack("<ii", len(V), len(I)))
        for a in (V, N, UV): fh.write(a.astype("<f4").tobytes())
        fh.write(I.astype("<i4").tobytes())

def main(out, key):
    spec = ITEMS[key]; os.makedirs(out, exist_ok=True)
    meshes_wanted = {s[0] for p in spec["parts"].values() for s in p["src"]}
    texs_wanted = ({p.get(k) for p in spec["parts"].values() for k in ("albedo", "normal")} | set(spec.get("textures", {}).values())) - {None}
    meshes, texs, sounds, filters, smr = {}, {}, {}, {}, None
    for f in FILES:
        env = UnityPy.load(D + f)
        for o in env.objects:
            t = o.type.name
            if t == "Mesh":
                n = o.peek_name()
                if n in meshes_wanted and n not in meshes: meshes[n] = o.read()
            elif t == "Texture2D" and o.peek_name() in texs_wanted: texs[o.peek_name()] = o.read()
            elif t == "AudioClip" and o.peek_name() in spec["sounds"]: sounds[o.peek_name()] = o.read()
            elif t == "MeshFilter" and f == spec.get("filters", "resources.assets"):
                try:
                    mf = o.read(); mn = mf.m_Mesh.read().m_Name
                except Exception: continue
                if mn in meshes_wanted: filters.setdefault(mn, []).append(mf)
            elif t == "SkinnedMeshRenderer" and spec.get("posed_smr") and smr is None:
                try:
                    r = o.read()
                    if [m.read().m_Name for m in r.m_Materials] == [spec["posed_smr"]]: smr = r
                except Exception: pass
    # Where each part sits: pick one prefab root that holds every mesh of the item.
    place = {}
    if filters:
        by_root = {}
        for mn, fs in filters.items():
            for mf in fs:
                tr = go_transform(mf.m_GameObject.read())
                if tr is None: continue
                M, root = chain(tr)
                by_root.setdefault(root, {}).setdefault(mn, []).append(M)
        full = [r for r, d in by_root.items() if set(d) >= {m for m in meshes_wanted if m in filters}]
        if full:
            place = by_root[full[0]]
            place = {k: v[0] for k, v in place.items()} | {(k, i): m for k, v in place.items() for i, m in enumerate(v)}
            # Relative to the item's first mesh, so a tilted prefab (a held pose) doesn't tilt the model.
            first = next(s[0] for p in spec["parts"].values() for s in p["src"])
            if first in place:
                inv = np.linalg.inv(place[first]); place = {k: inv @ v for k, v in place.items()}
    skin = None
    if smr is not None:
        bones = [b.read() for b in smr.m_Bones]
        BP = [np.array([[bp.e00, bp.e01, bp.e02, bp.e03], [bp.e10, bp.e11, bp.e12, bp.e13], [bp.e20, bp.e21, bp.e22, bp.e23], [bp.e30, bp.e31, bp.e32, bp.e33]]) for bp in smr.m_Mesh.read().m_BindPose]
        rt = go_transform(smr.m_GameObject.read())
        Wr = np.linalg.inv(chain(rt)[0]) if rt is not None else np.eye(4)   # in the renderer's own space
        S = [Wr @ chain(b)[0] @ BP[i] for i, b in enumerate(bones)]
        meshes[spec["parts"][next(iter(spec["parts"]))]["src"][0][0]] = smr.m_Mesh.read()
        def skin(h, V):
            n = len(V); BI = np.array(h.m_BoneIndices).reshape(n, -1)
            BW = np.array(h.m_BoneWeights if h.m_BoneWeights is not None else [], float)
            BW = BW.reshape(n, -1) if BW.size == BI.size else np.ones_like(BI, float) * (np.arange(BI.shape[1]) == 0)   # one bone per vertex
            Vh = np.c_[V, np.ones(n)]; o = np.zeros((n, 3))
            for k in range(BI.shape[1]):
                for i in range(len(S)):
                    sel = (BI[:, k] == i) & (BW[:, k] > 0)
                    if sel.any(): o[sel] += BW[sel, k, None] * (Vh[sel] @ S[i].T)[:, :3]
            return o
    A = np.array(spec["axes"], float)
    built = {}
    for name, p in spec["parts"].items():
        Vs, UVs, Is, off = [], [], [], 0
        for src in p["src"]:
            mn, sub = src[0], src[1]
            M = place.get((mn, src[2])) if len(src) > 2 else place.get(mn)
            V, UV, I = mesh_arrays(meshes[mn], sub, M, skin)
            Vs.append(V); UVs.append(UV); Is.append(I + off); off += len(V)
        built[name] = (np.vstack(Vs) @ A.T, np.vstack(UVs), np.concatenate(Is))
    allV = np.vstack([b[0] for b in built.values()]); lo, hi = allV.min(0), allV.max(0)
    if "upright" in spec:
        # Fit the forward drift of the body's middle against height, and shear that much of it back.
        ys = np.linspace(lo[1], hi[1], 9); mids, zs = [], []
        for a_, b_ in zip(ys[:-1], ys[1:]):
            sel = (allV[:, 1] >= a_) & (allV[:, 1] < b_)
            if sel.sum() > 20: mids.append((a_ + b_) / 2); zs.append(allV[sel, 2].mean())
        slope = np.polyfit(mids, zs, 1)[0] * spec["upright"]
        print(f"  shearing out a lean of {np.degrees(np.arctan(slope)):.1f} degrees")
        built = {n: (V - np.outer(V[:, 1] - lo[1], [0, 0, slope]), UV, I) for n, (V, UV, I) in built.items()}
        allV = np.vstack([b[0] for b in built.values()]); lo, hi = allV.min(0), allV.max(0)
    if "crop" in spec:
        x0, x1, z0, z1 = spec["crop"]; ext = hi - lo
        for name, (V, UV, I) in list(built.items()):
            c = V[I.reshape(-1, 3)].mean(1); fx = (c[:, 0] - lo[0]) / ext[0]; fz = (c[:, 2] - lo[2]) / ext[2]
            keep = (fx >= x0) & (fx <= x1) & (fz >= z0) & (fz <= z1)
            T = I.reshape(-1, 3)[keep]; used = np.unique(T); remap = -np.ones(len(V), np.int64); remap[used] = np.arange(len(used))
            built[name] = (V[used], UV[used], remap[T].ravel())
        allV = np.vstack([b[0] for b in built.values()]); lo, hi = allV.min(0), allV.max(0)
    s = spec["height"] / (hi[1] - lo[1]) if "height" in spec else spec["longest"] / (hi - lo).max()
    origin = np.array([(lo[0] + hi[0]) / 2, lo[1], (lo[2] + hi[2]) / 2])
    for name, (V, UV, I) in built.items():
        V = (V - origin) * s + np.array(spec["parts"][name].get("shift", (0, 0, 0)))
        write(f"{out}/{name}.mesh", V, normals(V, I), UV, I)
        p = spec["parts"][name]
        if "color" in p:
            Image.new("RGB", (8, 8), tuple(int(c * 255) for c in p["color"])).save(f"{out}/{name}_albedo.png")
        for k in ("albedo", "normal"):
            if p.get(k) in texs: texs[p[k]].image.convert("RGB").resize((512, 512), Image.LANCZOS).save(f"{out}/{name}_{k}.png", optimize=True)
            elif p.get(k): print("  missing texture", p[k])
        print(name, len(V), "verts", len(I) // 3, "tris")
    for dst, src in spec.get("textures", {}).items():
        texs[src].image.convert("RGB").resize((512, 512), Image.LANCZOS).save(f"{out}/{dst}.png", optimize=True)
    print(key, "size", ((hi - lo) * s).round(3), "placed" if place else "unplaced")
    for src, dst in spec["sounds"].items():
        if src not in sounds: print("  missing sound", src); continue
        a = sounds[src]
        if not a.m_AudioData:
            r = a.m_Resource
            with open(D + os.path.basename(r.m_Source), "rb") as fh: fh.seek(r.m_Offset); a.m_AudioData = fh.read(r.m_Size)
        wav = next(iter(AudioClipConverter.extract_audioclip_samples(a).values()))
        tmp = tempfile.NamedTemporaryFile(suffix=".wav", delete=False); tmp.write(wav); tmp.close()
        trim = spec.get("trim", {}).get(dst)
        args = ["-t", str(trim), "-af", f"afade=t=out:st={trim - 0.6}:d=0.6"] if trim else []
        subprocess.run(["ffmpeg", "-v", "error", "-y", "-i", tmp.name, *args, "-ac", "1", "-ar", "24000", "-f", "s16le", f"{out}/{dst}.pcm"], check=True)
        os.unlink(tmp.name)
        if dst in spec.get("loop", {}):
            # Cut a steady stretch and crossfade its end into its start so it loops without a click.
            t0, t1 = spec["loop"][dst]; r = 24000; xf = int(r * 0.5)
            a = np.fromfile(f"{out}/{dst}.pcm", "<i2").astype(float)[int(t0 * r):int(t1 * r)]
            k = np.linspace(0, 1, xf)
            a[:xf] = a[:xf] * k + a[-xf:] * (1 - k)
            np.clip(a[:-xf], -32768, 32767).astype("<i2").tofile(f"{out}/{dst}.pcm")

if __name__ == "__main__":
    for k in sys.argv[2:]: main(sys.argv[1], k)
