"""SCP-2295, the patchwork bear, made from the white bear in "Teddy bears" by hectopod
(https://sketchfab.com/3d-models/teddy-bears-e84b12b4ac20402aaf4d40f2219cd0e2, CC BY 4.0).
Changes: only the white bear, no bow; repainted as patchwork (fabric patches in different colours and weaves, stitched
seams, a red heart patch on the chest), scaled, re-baked.

Run headless:  blender --background --factory-startup --python blender_2295.py -- <scene.gltf> <out dir> [preview dir]
Writes scp2295.mesh, scp2295_albedo.png, scp2295_normal.png. Game coordinates: metres, y up, front +z;
Blender here is x, y = front, z = up (the export swaps y and z, and that also flips handedness, so nothing mirrors)."""
import bpy, bmesh, math, os, struct, sys
import numpy as np
from mathutils import Vector

argv = sys.argv[sys.argv.index("--") + 1:]
SRC, OUT = argv[0], argv[1]
PREV = argv[2] if len(argv) > 2 else None
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import gltf_skinned

HEIGHT = 0.42          # sitting, floor to the top of the ears
TEX = 1024
PATCH = 0.08           # rough size of a patch, metres

for o in list(bpy.data.objects): bpy.data.objects.remove(o)
sc = bpy.context.scene

def lin(c): return tuple(((v / 255) / 12.92 if v / 255 <= 0.04045 else ((v / 255 + 0.055) / 1.055) ** 2.4) for v in c)

# ---------------------------------------------------------------- load the white bear, face her forward, scale
parts = [p for p in gltf_skinned.load(SRC) if p["name"].startswith("bear.002")]
kind = lambda p: "fabric" if "fabric" in p["name"] else "nose" if "Nose" in p["name"] else "eyes" if "eyes" in p["name"] else "mouth"
body = next(p for p in parts if kind(p) == "fabric"); nose = next(p for p in parts if kind(p) == "nose")
c = body["P"].mean(0)
up = np.array([0.0, 1.0, 0.0])                                     # glTF is y up
f = nose["P"].mean(0) - c; f[1] = 0; fwd = f / np.linalg.norm(f)
right = np.cross(fwd, up)
for p in parts:
    Q = p["P"] - c
    p["V"] = np.c_[Q @ right, Q @ fwd, Q @ up]
    p["VN"] = np.c_[p["N"] @ right, p["N"] @ fwd, p["N"] @ up]
allV = np.concatenate([p["V"] for p in parts])
k = HEIGHT / (allV[:, 2].max() - allV[:, 2].min())
lo = allV.min(0); hi = allV.max(0)
shift = np.array([-(lo[0] + hi[0]) / 2, -(lo[1] + hi[1]) / 2, -lo[2]])
for p in parts: p["V"] = p["V"] * k + shift * k

# ---------------------------------------------------------------- materials
NSCALE = body["nscale"][0]
nimg = bpy.data.images.load(body["ntex"]); nimg.colorspace_settings.name = "Non-Color"

def plain(name, rgb, rough=0.9):
    m = bpy.data.materials.new(name); m.use_nodes = True
    b = m.node_tree.nodes.get("Principled BSDF")
    b.inputs["Base Color"].default_value = tuple(rgb[:3]) + (1,); b.inputs["Roughness"].default_value = rough
    return m

# Chest: the front-most point of the body on the centre line at chest height; the heart patch goes there.
bv = body["V"]
band = (np.abs(bv[:, 0]) < 0.015) & (bv[:, 2] > 0.36 * HEIGHT) & (bv[:, 2] < 0.5 * HEIGHT)
chest = bv[band][np.argmax(bv[band][:, 1])]
print("chest", chest.round(3))

PALETTE = [(196, 160, 118), (160, 96, 96), (128, 150, 120), (98, 122, 160), (206, 170, 84), (130, 98, 130),
           (222, 208, 186), (176, 120, 80)]

def patchwork():
    m = bpy.data.materials.new("patchwork"); m.use_nodes = True
    T = m.node_tree; Nd = T.nodes; L = T.links; bsdf = Nd.get("Principled BSDF")
    def op(kind, a, b=None, c=None):
        n = Nd.new("ShaderNodeMath"); n.operation = kind
        for i, v in enumerate((a, b, c)):
            if v is None: continue
            if isinstance(v, (int, float)): n.inputs[i].default_value = v
            else: L.new(v, n.inputs[i])
        return n.outputs[0]
    def mixc(fac, a, b):
        n = Nd.new("ShaderNodeMix"); n.data_type = "RGBA"; n.clamp_factor = True
        for sock, v in ((n.inputs["Factor"], fac), (n.inputs[6], a), (n.inputs[7], b)):
            if isinstance(v, tuple): sock.default_value = v
            elif isinstance(v, (int, float)): sock.default_value = v
            else: L.new(v, sock)
        return n.outputs[2]
    tc = Nd.new("ShaderNodeTexCoord")
    sep = Nd.new("ShaderNodeSeparateXYZ"); L.new(tc.outputs["Object"], sep.inputs[0])
    X, Y, Z = sep.outputs["X"], sep.outputs["Y"], sep.outputs["Z"]
    # Wobbly patch layout: Voronoi cells over the body, edges nudged by noise so they look hand-cut.
    nz = Nd.new("ShaderNodeTexNoise"); nz.inputs["Scale"].default_value = 30; L.new(tc.outputs["Object"], nz.inputs["Vector"])
    off = Nd.new("ShaderNodeVectorMath"); off.operation = "SCALE"; off.inputs["Scale"].default_value = 0.012
    L.new(nz.outputs["Color"], off.inputs[0])
    pos = Nd.new("ShaderNodeVectorMath"); pos.operation = "ADD"; L.new(tc.outputs["Object"], pos.inputs[0]); L.new(off.outputs[0], pos.inputs[1])
    def vor(feature):
        v = Nd.new("ShaderNodeTexVoronoi"); v.feature = feature; v.inputs["Scale"].default_value = 1 / PATCH
        v.inputs["Randomness"].default_value = 0.85; L.new(pos.outputs[0], v.inputs["Vector"]); return v
    cell = vor("F1"); edge = vor("DISTANCE_TO_EDGE")
    rnd = Nd.new("ShaderNodeSeparateColor"); L.new(cell.outputs["Color"], rnd.inputs[0])
    R, Gs, B = rnd.outputs[0], rnd.outputs[1], rnd.outputs[2]
    ramp = Nd.new("ShaderNodeValToRGB"); ramp.color_ramp.interpolation = "CONSTANT"
    els = ramp.color_ramp.elements
    while len(els) < len(PALETTE): els.new(0.5)
    for i, col in enumerate(PALETTE):
        els[i].position = i / len(PALETTE); els[i].color = lin(col) + (1,)
    L.new(R, ramp.inputs["Fac"])
    base = ramp.outputs["Color"]
    # Weaves: plain, gingham, stripes or polka dots, picked per patch.
    chk = Nd.new("ShaderNodeTexChecker"); chk.inputs["Scale"].default_value = 1 / 0.008
    chk.inputs["Color1"].default_value = (1, 1, 1, 1); chk.inputs["Color2"].default_value = (0.72, 0.72, 0.72, 1)
    L.new(tc.outputs["Object"], chk.inputs["Vector"])
    stripes = op("GREATER_THAN", op("SINE", op("MULTIPLY", op("ADD", X, op("MULTIPLY", Z, B)), 2 * math.pi / 0.01)), 0.3)
    dots_v = Nd.new("ShaderNodeTexVoronoi"); dots_v.inputs["Scale"].default_value = 1 / 0.012; dots_v.inputs["Randomness"].default_value = 0
    L.new(tc.outputs["Object"], dots_v.inputs["Vector"])
    dots = op("LESS_THAN", dots_v.outputs["Distance"], 0.28)
    is_g = op("MULTIPLY", op("GREATER_THAN", Gs, 0.45), op("LESS_THAN", Gs, 0.65))
    is_s = op("MULTIPLY", op("GREATER_THAN", Gs, 0.65), op("LESS_THAN", Gs, 0.82))
    is_d = op("GREATER_THAN", Gs, 0.82)
    gmul = Nd.new("ShaderNodeMix"); gmul.data_type = "RGBA"; gmul.blend_type = "MULTIPLY"; gmul.clamp_factor = True
    L.new(is_g, gmul.inputs["Factor"]); L.new(base, gmul.inputs[6]); L.new(chk.outputs["Color"], gmul.inputs[7])
    col = gmul.outputs[2]
    col = mixc(op("MULTIPLY", is_s, op("MULTIPLY", stripes, 0.35)), col, lin((240, 232, 214)) + (1,))
    col = mixc(op("MULTIPLY", is_d, dots), col, lin((240, 232, 214)) + (1,))
    # Heart patch on the chest (seen from the front): x and height relative to the chest, a classic heart curve.
    hs = 0.032
    u = op("DIVIDE", X, hs)
    v = op("DIVIDE", op("SUBTRACT", Z, float(chest[2]) + 0.006), hs)
    s2 = op("SUBTRACT", op("ADD", op("MULTIPLY", u, u), op("MULTIPLY", v, v)), 1.0)
    fh = op("SUBTRACT", op("MULTIPLY", op("MULTIPLY", s2, s2), s2), op("MULTIPLY", op("MULTIPLY", u, u), op("MULTIPLY", op("MULTIPLY", v, v), v)))
    front = op("GREATER_THAN", Y, float(chest[1]) - 0.03)
    heart = op("MULTIPLY", op("LESS_THAN", fh, 0.0), front)
    heart_rim = op("MULTIPLY", op("MULTIPLY", op("LESS_THAN", fh, 0.0), op("GREATER_THAN", fh, -0.025)), front)
    col = mixc(heart, col, lin((176, 34, 44)) + (1,))
    # Seams: a dark groove where patches meet, and a row of cream running stitches just inside each patch.
    d = edge.outputs["Distance"]
    groove = op("LESS_THAN", d, 0.014)
    dash = op("GREATER_THAN", op("SINE", op("MULTIPLY", op("ADD", op("ADD", X, Y), Z), 2 * math.pi / 0.007)), 0.1)
    stitch_band = op("MULTIPLY", op("GREATER_THAN", d, 0.04), op("LESS_THAN", d, 0.065))
    stitches = op("MAXIMUM", op("MULTIPLY", op("MULTIPLY", stitch_band, dash), op("SUBTRACT", 1.0, heart)), op("MULTIPLY", heart_rim, dash))
    col = mixc(op("MULTIPLY", groove, op("SUBTRACT", 1.0, heart)), col, lin((92, 78, 66)) + (1,))
    col = mixc(stitches, col, lin((236, 226, 200)) + (1,))
    L.new(col, bsdf.inputs["Base Color"])
    bsdf.inputs["Roughness"].default_value = 0.95
    # Relief: grooves sink, stitches and the heart stand up a little, over the fabric's own weave.
    uvn = Nd.new("ShaderNodeUVMap"); uvn.uv_map = "src"
    mp = Nd.new("ShaderNodeMapping"); mp.inputs["Scale"].default_value = (NSCALE, NSCALE, 1)
    L.new(uvn.outputs["UV"], mp.inputs["Vector"])
    tn = Nd.new("ShaderNodeTexImage"); tn.image = nimg; L.new(mp.outputs["Vector"], tn.inputs["Vector"])
    nm = Nd.new("ShaderNodeNormalMap"); nm.uv_map = "src"; L.new(tn.outputs["Color"], nm.inputs["Color"])
    height = op("ADD", op("ADD", op("MULTIPLY", groove, -1.0), op("MULTIPLY", stitches, 0.5)), op("MULTIPLY", heart, 0.4))
    bp = Nd.new("ShaderNodeBump"); bp.inputs["Strength"].default_value = 0.6; bp.inputs["Distance"].default_value = 0.0008
    L.new(height, bp.inputs["Height"]); L.new(nm.outputs["Normal"], bp.inputs["Normal"])
    L.new(bp.outputs["Normal"], bsdf.inputs["Normal"])
    return m

MATS = {"fabric": patchwork(), "nose": plain("nose", lin((70, 46, 38)), 0.7),
        "mouth": plain("mouth", lin((40, 30, 26))), "eyes": plain("eyes", lin((12, 12, 14)), 0.2)}

# ---------------------------------------------------------------- build one mesh (nose and mouth thinned out)
objs = []
for p in parts:
    me = bpy.data.meshes.new(p["name"])
    I = p["I"].reshape(-1, 3)
    me.from_pydata([tuple(v) for v in p["V"]], [], [tuple(t) for t in I])
    uvl = me.uv_layers.new(name="src")
    for l in me.loops: uvl.data[l.index].uv = (p["UV"][l.vertex_index][0], 1 - p["UV"][l.vertex_index][1])
    me.materials.append(MATS[kind(p)])
    o = bpy.data.objects.new(p["name"], me); sc.collection.objects.link(o)
    bm = bmesh.new(); bm.from_mesh(me); bmesh.ops.remove_doubles(bm, verts=bm.verts, dist=1e-6); bm.to_mesh(me); bm.free()
    for poly in me.polygons: poly.use_smooth = True
    if kind(p) in ("nose", "mouth"):
        md = o.modifiers.new("dec", "DECIMATE"); md.ratio = 0.3
        bpy.context.view_layer.objects.active = o; bpy.ops.object.modifier_apply(modifier=md.name)
    objs.append(o)
bpy.ops.object.select_all(action="DESELECT")
for o in objs: o.select_set(True)
bpy.context.view_layer.objects.active = objs[0]
bpy.ops.object.join()
bear = bpy.context.active_object; bear.name = "scp2295"

# ---------------------------------------------------------------- bake
bk = bear.data.uv_layers.new(name="bake"); bear.data.uv_layers.active = bk
bpy.ops.object.mode_set(mode="EDIT"); bpy.ops.mesh.select_all(action="SELECT")
bpy.ops.uv.smart_project(angle_limit=math.radians(66), island_margin=0.003)
bpy.ops.object.mode_set(mode="OBJECT")
sc.render.engine = "CYCLES"; sc.cycles.device = "CPU"; sc.cycles.samples = 8
sc.render.bake.use_pass_direct = False; sc.render.bake.use_pass_indirect = False
albedo = bpy.data.images.new("scp2295_albedo", TEX, TEX)
normal = bpy.data.images.new("scp2295_normal", TEX, TEX); normal.colorspace_settings.name = "Non-Color"
targets = []
for m in bear.data.materials:
    t = m.node_tree.nodes.new("ShaderNodeTexImage"); m.node_tree.nodes.active = t; targets.append(t)
for img, kind_, kw in ((albedo, "DIFFUSE", dict(pass_filter={"COLOR"})), (normal, "NORMAL", {})):
    for t in targets: t.image = img
    bpy.ops.object.bake(type=kind_, margin=8, **kw)
    img.filepath_raw = os.path.join(OUT, img.name + ".png"); img.file_format = "PNG"; img.save()

# ---------------------------------------------------------------- export (game: x, y up, z front; winding reversed)
m = bear.data; m.calc_loop_triangles(); uvl = m.uv_layers["bake"].data
verts, index, keymap = [], [], {}
for tri in m.loop_triangles:
    ids = []
    for li, vi in zip(tri.loops, tri.vertices):
        co = m.vertices[vi].co; n = m.vertices[vi].normal; u = uvl[li].uv
        key = (vi, round(u.x, 5), round(u.y, 5))
        if key not in keymap:
            keymap[key] = len(verts); verts.append(((co.x, co.z, co.y), (n.x, n.z, n.y), (u.x, u.y)))
        ids.append(keymap[key])
    index += [ids[0], ids[2], ids[1]]
with open(os.path.join(OUT, "scp2295.mesh"), "wb") as fh:
    fh.write(struct.pack("<ii", len(verts), len(index)))
    for kk in range(3):
        for v in verts: fh.write(struct.pack("<3f" if kk < 2 else "<2f", *v[kk]))
    fh.write(struct.pack("<%di" % len(index), *index))
A = np.array([v[0] for v in verts])
print("scp2295:", len(verts), "verts,", len(index) // 3, "tris; min", A.min(0).round(3), "max", A.max(0).round(3))

# ---------------------------------------------------------------- previews (what the game shows)
if PREV:
    os.makedirs(PREV, exist_ok=True)
    pm = bpy.data.materials.new("preview"); pm.use_nodes = True
    Nd = pm.node_tree.nodes; b = Nd.get("Principled BSDF")
    uvn = Nd.new("ShaderNodeUVMap"); uvn.uv_map = "bake"
    ta = Nd.new("ShaderNodeTexImage"); ta.image = albedo; pm.node_tree.links.new(uvn.outputs["UV"], ta.inputs["Vector"])
    tn = Nd.new("ShaderNodeTexImage"); tn.image = normal; pm.node_tree.links.new(uvn.outputs["UV"], tn.inputs["Vector"])
    nm = Nd.new("ShaderNodeNormalMap"); nm.uv_map = "bake"
    pm.node_tree.links.new(ta.outputs["Color"], b.inputs["Base Color"])
    pm.node_tree.links.new(tn.outputs["Color"], nm.inputs["Color"]); pm.node_tree.links.new(nm.outputs["Normal"], b.inputs["Normal"])
    b.inputs["Roughness"].default_value = 0.9
    bear.data.materials.clear(); bear.data.materials.append(pm)
    bpy.ops.mesh.primitive_plane_add(size=3); fl = bpy.context.active_object
    fm = bpy.data.materials.new("floor"); fm.use_nodes = True
    fm.node_tree.nodes.get("Principled BSDF").inputs["Base Color"].default_value = (0.25, 0.25, 0.27, 1); fl.data.materials.append(fm)
    bpy.ops.object.light_add(type="AREA", location=(0.5, 0.8, 0.9)); Lt = bpy.context.active_object
    Lt.data.energy = 50; Lt.data.size = 0.6; Lt.rotation_euler = (math.radians(-45), math.radians(20), math.radians(150))
    bpy.ops.object.light_add(type="POINT", location=(-0.5, 0.3, 0.4)); bpy.context.active_object.data.energy = 10
    sc.world = bpy.data.worlds.new("w"); sc.world.color = (0.1, 0.1, 0.11)
    sc.view_settings.view_transform = "Standard"
    bpy.ops.object.camera_add(); cam = bpy.context.active_object; sc.camera = cam
    sc.render.resolution_x, sc.render.resolution_y = 600, 600
    sc.cycles.samples = 48
    shots = (((0.4, 0.8, 0.4), (0, 0, 0.2), 45), ((-0.7, -0.5, 0.45), (0, 0, 0.2), 45), ((0.0, 0.6, 0.3), (0, 0, 0.22), 60))
    for i, (loc, look, lens) in enumerate(shots):
        cam.location = loc; cam.data.lens = lens
        cam.rotation_euler = (Vector(look) - Vector(loc)).to_track_quat("-Z", "Y").to_euler()
        sc.render.filepath = os.path.join(PREV, f"scp2295_{i}.png")
        bpy.ops.render.render(write_still=True)
