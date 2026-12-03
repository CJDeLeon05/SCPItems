"""Pack SCP: Secret Laboratory assets (Northwood Studios, CC BY-SA 3.0) for SCPItems.
Usage: python pack_sl.py <out dir> <item>   (item: 268 | 018)
Outputs: <name>.mesh (int nv, int ni, float3 pos, float3 nrm, float2 uv, int idx; metres, Unity axes),
         <name>_albedo.png / _normal.png (512 px), <sound>.pcm (mono s16le 24 kHz)."""
import UnityPy, struct, sys, os, subprocess, tempfile, numpy as np
from PIL import Image
from UnityPy.helpers.MeshHelper import MeshHandler
from UnityPy.export import AudioClipConverter
D = "Z:/SteamLibrary/steamapps/common/SCP Secret Laboratory/SCPSL_Data/"
FILES = ["resources.assets", "sharedassets1.assets", "sharedassets2.assets"]

ITEMS = {
    "268": dict(mesh="268", name="scp268", axes=[[-1,0,0],[0,0,1],[0,1,0]], width=0.20, base_at_floor=True,
                albedo="SCP268Mat_BaseColorMap", normal="SCP268Mat_NormalMap",
                sounds={"SCP_268_Use":"scp268_use","SCP_268_Invis_Activate":"scp268_on","SCP_268_Invis_End":"scp268_off","SCP_268_Equip":"scp268_equip"}),
    "207": dict(mesh="Mesh_207_LOD0", name="scp207", axes=[[1,0,0],[0,0,1],[0,-1,0]], height=0.45, base_at_floor=True,
                behind_glass=[0.17, 0.03, 0.01],   # SL's cola colour (liquid shader _SideColor)
                albedo="Mat_207_AlbedoTransparency", normal="Mat_207_Normal",
                sounds={"207_Use": "scp207_use", "207_Equip": "scp207_equip"}),
    "500": dict(mesh="pill", name="scp500", axes=[[1,0,0],[0,0,-1],[0,1,0]], width=0.07, base_at_floor=True,   # lying on its side
                albedo="pill_low_SCP 500_AlbedoTransparency", normal="pill_low_SCP 500_Normal",
                sounds={"SCP_500_Use": "scp500_use", "SCP_500_Equip": "scp500_equip"}),
    # The bowl from SL's 330 room: one mesh, split into the bowl and its candies (each with its own material).
    "330": dict(mesh="Mesh_330_LOD0", name="scp330", axes=[[1,0,0],[0,0,1],[0,-1,0]], width=0.5, base_at_floor=True,
                parts={"scp330_bowl": ([0], "Mat_330Bowl"), "scp330_candy": ([1, 2], "330Candies")},
                sounds={"Candy_Eat": "scp330_eat", "Candy_Crunch": "scp330_crunch", "Grab_Candy": "scp330_grab",
                        "RED CANDY": "scp330_red", "GreenCandy": "scp330_green", "rainbow candy prismatic": "scp330_rainbow",
                        "EVIL_CANDY_LAUGH_1": "scp330_evil"},
                trim={"scp330_green": 3.0, "scp330_rainbow": 3.0, "scp330_red": 3.0}),
    # Single SL candies (all share the bowl's candy texture, scp330_candy_*.png). Packed with: pack_sl.py <out> 330c
    **{f"330c_{c}": dict(mesh=m, name=f"scp330_{c}", axes=[[1,0,0],[0,0,1],[0,-1,0]], longest=0.22, base_at_floor=True, sounds={})
       for c, m in (("red", "Mesh_CandyRed_LOD0"), ("green", " Mesh_CandyGreen_LOD0"), ("yellow", "Mesh_CandyYellow_LOD0"),
                    ("blue", " Mesh_CandyBlue_LOD0"), ("rainbow", " Mesh_CandyRainbow_LOD0"), ("pink", " Mesh_CandyPink_LOD0"))},
    "018": dict(mesh="Mesh_018_LOD0", name="scp018", axes=[[1,0,0],[0,1,0],[0,0,1]], width=0.22, base_at_floor=False,
                albedo="Mat_018_AlbedoTransparency", normal="Mat_018_Normal",
                sounds={**{f"018_Bounce_{l}_{i}": f"scp018_{l.lower()}{i}" for l in ("Low","Med","High") for i in range(1,6)}}),
}

def main(out, key):
    spec = ITEMS[key]; os.makedirs(out, exist_ok=True)
    found = {}
    for f in FILES:
        env = UnityPy.load(D + f)
        for o in env.objects:
            t = o.type.name
            if t not in ("Mesh", "Texture2D", "AudioClip", "Material"): continue
            n = o.peek_name()
            if t == "Mesh" and n == spec["mesh"]: found["mesh"] = o.read()
            elif t == "Mesh" and n in spec.get("extra", {}): found["extra:" + n] = o.read()
            elif t == "Texture2D" and n in (spec.get("albedo"), spec.get("normal")): found[n] = o.read()
            elif t == "Material" and n in [m for _, m in spec.get("parts", {}).values()]: found["mat:" + n] = o.read()
            elif t == "AudioClip" and n in spec["sounds"]: found[n] = (o.read(), f)
    def load(mesh, subs=None):
        h = MeshHandler(mesh); h.process()
        V = np.array(h.m_Vertices, float).reshape(-1, 3)
        UV = np.array(h.m_UV0 or [0.0] * (len(V) * 2), float).reshape(-1, 2)[:len(V)]
        tris = h.get_triangles()
        I = np.array([i for k, sm in enumerate(tris) if subs is None or k in subs for tri in sm for i in tri], np.int64)
        N = np.array(h.m_Normals or [], float)
        if N.size != V.size:   # missing or packed differently: rebuild smooth normals from the faces
            N = np.zeros_like(V); T = I.reshape(-1, 3)
            fn = np.cross(V[T[:,1]] - V[T[:,0]], V[T[:,2]] - V[T[:,0]])
            for k in range(3): np.add.at(N, T[:,k], fn)
            N /= np.maximum(np.linalg.norm(N, axis=1, keepdims=True), 1e-9)
        return V, N.reshape(-1, 3), UV, I
    def write(path, V, N, UV, I):
        with open(path, "wb") as fh:
            fh.write(struct.pack("<ii", len(V), len(I)))
            for a in (V, N, UV): fh.write(a.astype("<f4").tobytes())
            fh.write(I.astype("<i4").tobytes())
    M = np.array(spec["axes"], float)
    V, N, UV, I = load(found["mesh"]); V = V @ M.T; N = N @ M.T
    lo, hi = V.min(0), V.max(0)
    s = (spec["height"] / (hi[1] - lo[1]) if "height" in spec else
         spec["longest"] / (hi - lo).max() if "longest" in spec else spec["width"] / (hi[0] - lo[0]))
    origin = np.array([(lo[0]+hi[0])/2, lo[1] if spec["base_at_floor"] else (lo[1]+hi[1])/2, (lo[2]+hi[2])/2])
    if "parts" not in spec: write(f"{out}/{spec['name']}.mesh", (V - origin) * s, N, UV, I)
    print("mesh", len(V), "verts", len(I)//3, "tris, size", ((hi - lo) * s).round(3))
    for dst, (subs, matname) in spec.get("parts", {}).items():
        Vp, Np, UVp, Ip = load(found["mesh"], subs); Vp = Vp @ M.T; Np = Np @ M.T
        used = np.unique(Ip); remap = -np.ones(len(Vp), np.int64); remap[used] = np.arange(len(used))
        write(f"{out}/{dst}.mesh", (Vp[used] - origin) * s, Np[used], UVp[used], remap[Ip])
        mat = found["mat:" + matname]
        texs = {k: v.m_Texture.read() for k, v in mat.m_SavedProperties.m_TexEnvs if v.m_Texture and v.m_Texture.path_id}
        alb = texs.get("_BaseColorMap") or texs.get("_MainTex"); nrm = texs.get("_NormalMap")
        if alb: alb.image.convert("RGB").resize((512, 512), Image.LANCZOS).save(f"{out}/{dst}_albedo.png", optimize=True)
        if nrm: nrm.image.convert("RGB").resize((512, 512), Image.LANCZOS).save(f"{out}/{dst}_normal.png", optimize=True)
        print("part", dst, len(used), "verts", len(Ip)//3, "tris", "albedo" if alb else "-", "normal" if nrm else "-")
    for src, dst in spec.get("extra", {}).items():
        V2, N2, UV2, I2 = load(found["extra:" + src]); V2 = V2 @ M.T; N2 = N2 @ M.T
        write(f"{out}/{dst}.mesh", (V2 - origin) * s, N2, UV2, I2)
        print("extra", dst, len(V2), "verts")
    for key2, suffix in ((spec.get("albedo"), "albedo"), (spec.get("normal"), "normal")):
        if key2 not in found: continue
        img = found[key2].image.convert("RGBA")
        if suffix == "albedo" and "behind_glass" in spec:
            # REPO's item shader is opaque: show what's behind see-through glass by blending it in by (1 - alpha).
            a = np.asarray(img, float) / 255; k = (1 - a[..., 3:4]) * 0.85
            a[..., :3] = a[..., :3] * (1 - k) + np.array(spec["behind_glass"]) * k
            img = Image.fromarray((a * 255).clip(0, 255).astype(np.uint8))
        img.convert("RGB").resize((512, 512), Image.LANCZOS).save(f"{out}/{spec['name']}_{suffix}.png", optimize=True)
    for src, dst in spec["sounds"].items():
        if src not in found: print("missing sound", src); continue
        a, f = found[src]
        if not a.m_AudioData:
            r = a.m_Resource
            with open(D + os.path.basename(r.m_Source), "rb") as fh: fh.seek(r.m_Offset); a.m_AudioData = fh.read(r.m_Size)
        wav = next(iter(AudioClipConverter.extract_audioclip_samples(a).values()))
        tmp = tempfile.NamedTemporaryFile(suffix=".wav", delete=False); tmp.write(wav); tmp.close()
        trim = spec.get("trim", {}).get(dst)   # long loops become a short sting with a fade-out
        args = ["-t", str(trim), "-af", f"afade=t=out:st={trim - 0.6}:d=0.6"] if trim else []
        subprocess.run(["ffmpeg", "-v", "error", "-y", "-i", tmp.name, *args, "-ac", "1", "-ar", "24000", "-f", "s16le", f"{out}/{dst}.pcm"], check=True)
        os.unlink(tmp.name)
    print("sounds", len(spec["sounds"]))

if __name__ == "__main__":
    keys = [k for k in ITEMS if k.startswith("330c_")] if sys.argv[2] == "330c" else [sys.argv[2]]
    for k in keys: main(sys.argv[1], k)
