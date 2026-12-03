"""SCP-504's crate and tomatoes.
Crate: "Small Vegetable Crate" by THunter (https://sketchfab.com/3d-models/small-vegetable-crate-b24a2b9978844b1d9a29484c99a11fdb),
CC BY 4.0. Changes: rescaled, "SCP-504" stencilled on the long sides, re-baked.
Tomato: "Tomato" by Claudiu (https://sketchfab.com/3d-models/tomato-4489b8ec5bc14761a2ddc05241e580af), CC BY 4.0.
Changes: rescaled, reduced from 24k to about 1k triangles, its detail baked into small textures.

blender --background --factory-startup --python blender_504.py -- <crate scene.gltf> <tomato scene.gltf> <decal dir> <out dir> [preview dir]
Writes scp504.mesh/_albedo/_normal, scp504_tomato.mesh/_albedo/_normal and scp504_layout.txt (x y z radius per tomato,
bottom first, in the crate model's space). Game: metres, y up, front +z; Blender here: x, y = front, z = up."""
import bpy, bmesh, math, os, struct, sys
import numpy as np
from mathutils import Vector

argv = sys.argv[sys.argv.index("--") + 1:]
CRATE, TOMATO, DEC, OUT = argv[:4]
PREV = argv[4] if len(argv) > 4 else None
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import gltf_skinned

LENGTH = 0.5          # crate, end to end
TR = 0.037            # tomato mesh: half its width (the game scales each one by radius / TR)
for o in list(bpy.data.objects): bpy.data.objects.remove(o)
sc = bpy.context.scene
rng = np.random.default_rng(504)
def lin(c): return tuple(((v / 255) / 12.92 if v / 255 <= 0.04045 else ((v / 255 + 0.055) / 1.055) ** 2.4) for v in c)
def to_blender(P): return np.c_[P[:, 0], -P[:, 2], P[:, 1]]          # glTF y up -> Blender z up (a rotation: nothing mirrors)

def make_obj(name, V, I, UV, mat):
    me = bpy.data.meshes.new(name)
    me.from_pydata([tuple(p) for p in V], [], [tuple(t) for t in I.reshape(-1, 3)])
    uvl = me.uv_layers.new(name="src")
    for l in me.loops: uvl.data[l.index].uv = (UV[l.vertex_index][0], 1 - UV[l.vertex_index][1])
    for p in me.polygons: p.use_smooth = True
    me.materials.append(mat)
    ob = bpy.data.objects.new(name, me); sc.collection.objects.link(ob)
    return ob

def tex_mat(name, part, rough=0.6, extra=None):
    m = bpy.data.materials.new(name); m.use_nodes = True
    T = m.node_tree; Nd = T.nodes; L = T.links; b = Nd.get("Principled BSDF")
    uvn = Nd.new("ShaderNodeUVMap"); uvn.uv_map = "src"
    t = Nd.new("ShaderNodeTexImage"); t.image = bpy.data.images.load(part["tex"]); L.new(uvn.outputs["UV"], t.inputs["Vector"])
    col = t.outputs["Color"]
    if extra: col = extra(T, col)
    L.new(col, b.inputs["Base Color"])
    if part.get("ntex"):
        n = Nd.new("ShaderNodeTexImage"); n.image = bpy.data.images.load(part["ntex"]); n.image.colorspace_settings.name = "Non-Color"
        L.new(uvn.outputs["UV"], n.inputs["Vector"])
        nm = Nd.new("ShaderNodeNormalMap"); nm.uv_map = "src"; L.new(n.outputs["Color"], nm.inputs["Color"]); L.new(nm.outputs["Normal"], b.inputs["Normal"])
    b.inputs["Roughness"].default_value = rough
    return m

def uv_unwrap(obj):
    bk = obj.data.uv_layers.new(name="bake"); obj.data.uv_layers.active = bk
    bpy.ops.object.select_all(action="DESELECT"); obj.select_set(True); bpy.context.view_layer.objects.active = obj
    bpy.ops.object.mode_set(mode="EDIT"); bpy.ops.mesh.select_all(action="SELECT")
    bpy.ops.uv.smart_project(angle_limit=math.radians(66), island_margin=0.004)
    bpy.ops.object.mode_set(mode="OBJECT")

def bake(obj, name, size, sources=None):
    """Bake colour and normal into obj's "bake" UVs, from its own materials or (sources) from other objects."""
    sc.render.engine = "CYCLES"; sc.cycles.device = "CPU"; sc.cycles.samples = 8
    sc.render.bake.use_pass_direct = False; sc.render.bake.use_pass_indirect = False
    albedo = bpy.data.images.new(name + "_albedo", size, size)
    normal = bpy.data.images.new(name + "_normal", size, size); normal.colorspace_settings.name = "Non-Color"
    targets = []
    for m in obj.data.materials:
        t = m.node_tree.nodes.new("ShaderNodeTexImage"); m.node_tree.nodes.active = t; targets.append(t)
    bpy.ops.object.select_all(action="DESELECT")
    for s in sources or []: s.select_set(True)
    obj.select_set(True); bpy.context.view_layer.objects.active = obj
    kw = dict(use_selected_to_active=True, cage_extrusion=0.003, max_ray_distance=0.008) if sources else {}
    for img, kind, extra in ((albedo, "DIFFUSE", dict(pass_filter={"COLOR"})), (normal, "NORMAL", {})):
        for t in targets: t.image = img
        bpy.ops.object.bake(type=kind, margin=8, **kw, **extra)
        img.filepath_raw = os.path.join(OUT, img.name + ".png"); img.file_format = "PNG"; img.save()
    return albedo, normal

def export(obj, name):
    m = obj.data; m.calc_loop_triangles(); uvl = m.uv_layers["bake"].data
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
    with open(os.path.join(OUT, name + ".mesh"), "wb") as fh:
        fh.write(struct.pack("<ii", len(verts), len(index)))
        for kk in range(3):
            for v in verts: fh.write(struct.pack("<3f" if kk < 2 else "<2f", *v[kk]))
        fh.write(struct.pack("<%di" % len(index), *index))
    A = np.array([v[0] for v in verts])
    print(name + ":", len(verts), "verts,", len(index) // 3, "tris; min", A.min(0).round(3), "max", A.max(0).round(3))

# ================================================================ the crate
cp = gltf_skinned.load(CRATE)[0]
V = to_blender(cp["P"]); N = to_blender(cp["N"])
# The model sits turned in its file: square it up using the direction its boards run (most side faces point along x or y).
side = N[np.abs(N[:, 2]) < 0.3, :2]
ang = np.arctan2(side[:, 1], side[:, 0])
best = max(np.linspace(0, np.pi / 2, 900, endpoint=False), key=lambda a: np.cos(4 * (ang - a)).sum())
c_, s_ = np.cos(-best), np.sin(-best); Rz = np.array([[c_, -s_, 0], [s_, c_, 0], [0, 0, 1]])
V = V @ Rz.T; N = N @ Rz.T
if np.ptp(V[:, 1]) > np.ptp(V[:, 0]): V = V[:, [1, 0, 2]] * [1, -1, 1]; N = N[:, [1, 0, 2]] * [1, -1, 1]   # long side along x
print("crate turned by", round(math.degrees(best), 1), "degrees")
lo, hi = V.min(0), V.max(0)
s = LENGTH / (hi[0] - lo[0])
V = (V - np.array([(lo[0] + hi[0]) / 2, (lo[1] + hi[1]) / 2, lo[2]])) * s
lo, hi = V.min(0), V.max(0)
rim = hi[2]
floor = min(z for z in np.unique(V[N[:, 2] > 0.9, 2].round(4)) if z > 0.002)       # top of the bottom boards
# Inside of the walls: the slats' inner faces, the ones nearest the outside (skips the corner posts).
def inner(axis):
    m = (N[:, axis] * np.sign(V[:, axis]) < -0.9) & (V[:, 2] > floor + 0.02)
    return np.abs(V[m, axis]).max()
inx, iny = inner(0), inner(1)
print("crate", (hi - lo).round(3), "floor", round(floor, 4), "rim", round(rim, 3), "inside half", round(inx, 3), round(iny, 3))

sten = bpy.data.images.load(os.path.join(DEC, "stencil_504.png"))
def stencil(T, col):
    """SCP-504 in worn black paint across the slats of both long sides."""
    Nd = T.nodes; L = T.links
    def op(kind, a, b=None):
        n = Nd.new("ShaderNodeMath"); n.operation = kind
        for i, v in enumerate((a, b)):
            if v is None: continue
            if isinstance(v, (int, float)): n.inputs[i].default_value = v
            else: L.new(v, n.inputs[i])
        return n.outputs[0]
    tc = Nd.new("ShaderNodeTexCoord")
    xyz = Nd.new("ShaderNodeSeparateXYZ"); L.new(tc.outputs["Object"], xyz.inputs[0]); X, Y, Z = xyz.outputs
    gn = Nd.new("ShaderNodeSeparateXYZ"); L.new(tc.outputs["Normal"], gn.inputs[0])
    sw = LENGTH * 0.62; sh = sw / 4; cz = rim * 0.5
    side = op("SIGN", gn.outputs["Y"])                                  # +1 front, -1 back
    # From the front the viewer's left is +x; from the back it's -x. u runs left to right as they see it.
    u = op("ADD", op("DIVIDE", op("MULTIPLY", op("MULTIPLY", X, -1.0), side), sw), 0.5)
    v = op("DIVIDE", op("SUBTRACT", Z, cz - sh / 2), sh)
    cv = Nd.new("ShaderNodeCombineXYZ"); L.new(u, cv.inputs[0]); L.new(v, cv.inputs[1])
    st = Nd.new("ShaderNodeTexImage"); st.image = sten; st.extension = "CLIP"; L.new(cv.outputs[0], st.inputs["Vector"])
    outside = op("GREATER_THAN", op("ABSOLUTE", Y), float(iny) + 0.004)
    facing = op("GREATER_THAN", op("ABSOLUTE", gn.outputs["Y"]), 0.7)
    wear = Nd.new("ShaderNodeTexNoise"); wear.inputs["Scale"].default_value = 90; wear.inputs["Detail"].default_value = 6
    L.new(tc.outputs["Object"], wear.inputs["Vector"])
    chipped = op("GREATER_THAN", wear.outputs["Fac"], 0.36)
    paint = op("MULTIPLY", op("MULTIPLY", op("MULTIPLY", st.outputs["Alpha"], outside), facing), op("MULTIPLY", chipped, 0.88))
    mx = Nd.new("ShaderNodeMix"); mx.data_type = "RGBA"; mx.clamp_factor = True
    L.new(paint, mx.inputs["Factor"]); L.new(col, mx.inputs[6]); mx.inputs[7].default_value = lin((26, 22, 20)) + (1,)
    return mx.outputs[2]

crate = make_obj("scp504", V, cp["I"], cp["UV"], tex_mat("crate", cp, rough=0.85, extra=stencil))
uv_unwrap(crate)
bake(crate, "scp504", 1024)
export(crate, "scp504")

# ================================================================ the tomato
tparts = gltf_skinned.load(TOMATO)
body = next(p for p in tparts if "body" in p["name"])
bV = to_blender(body["P"]); blo, bhi = bV.min(0), bV.max(0)
centre = np.array([(blo[0] + bhi[0]) / 2, (blo[1] + bhi[1]) / 2, (blo[2] + bhi[2]) / 2])
k = TR / (max(bhi[0] - blo[0], bhi[1] - blo[1]) / 2)
hiobjs, lowobjs = [], []
targets = {"body": 900, "stem": 80, "leaves": 500}
for p in tparts:
    kind = "body" if "body" in p["name"] else "stem" if "stem" in p["name"] else "leaves"
    PV = (to_blender(p["P"]) - centre) * k
    low = make_obj("low_" + kind, PV, p["I"], p["UV"], tex_mat("t_" + kind, p, rough=0.35 if kind == "body" else 0.7))
    # The source is split along its UV seams: weld them first, or reducing it tears the seams open (UVs stay per corner).
    bm = bmesh.new(); bm.from_mesh(low.data); bmesh.ops.remove_doubles(bm, verts=bm.verts, dist=0.0002); bm.to_mesh(low.data); bm.free()
    d = low.modifiers.new("dec", "DECIMATE"); d.ratio = min(1.0, targets[kind] / len(low.data.polygons))
    bpy.ops.object.select_all(action="DESELECT"); low.select_set(True); bpy.context.view_layer.objects.active = low
    bpy.ops.object.modifier_apply(modifier="dec")
    lowobjs.append(low)
bpy.ops.object.select_all(action="DESELECT")
for o in lowobjs: o.select_set(True)
bpy.context.view_layer.objects.active = lowobjs[0]; bpy.ops.object.join()
tom = bpy.context.active_object; tom.name = "scp504_tomato"
uv_unwrap(tom)
t_alb, t_nrm = bake(tom, "scp504_tomato", 512)
export(tom, "scp504_tomato")

# ================================================================ how they sit in the crate: layers, bottom first
layout = []
R0, R1 = 0.044, 0.05                 # big beefsteak tomatoes: about 40 to a crate
gap = 2 * R1 - 0.004
for layer in range(3):
    z0 = floor + R1 * 0.82 + layer * 0.072
    off = (gap / 2) if layer % 2 else 0.0
    xs = np.arange(-inx + R1 + off, inx - R1 + 1e-4, gap); ys = np.arange(-iny + R1 + off, iny - R1 + 1e-4, gap)
    xs = xs - (xs.mean() if len(xs) else 0); ys = ys - (ys.mean() if len(ys) else 0)
    for x in xs:
        for y in ys:
            if layer == 2 and (x / inx) ** 2 + (y / iny) ** 2 > 0.5: continue        # the heap rounds off on top
            r = rng.uniform(R0, R1)
            j = (R1 - r) * 0.8                                                       # smaller ones can sit a bit off grid
            layout.append((x + rng.uniform(-j, j), z0 - (R1 - r) * 0.82, y + rng.uniform(-j, j), r))
with open(os.path.join(OUT, "scp504_layout.txt"), "w") as f:
    for x, z, y, r in layout: f.write(f"{x:.4f} {z:.4f} {y:.4f} {r:.4f}\n")      # game axes: x, y up, z front
print("tomatoes:", len(layout), "top at", round(max(l[1] + l[3] * 0.82 for l in layout), 3), "rim", round(rim, 3))

# ================================================================ previews (baked textures only, as in game)
if PREV:
    os.makedirs(PREV, exist_ok=True)
    def preview_mat(name, alb, nrm, rough):
        pm = bpy.data.materials.new(name); pm.use_nodes = True
        Nd = pm.node_tree.nodes; b = Nd.get("Principled BSDF")
        uvn = Nd.new("ShaderNodeUVMap"); uvn.uv_map = "bake"
        ta = Nd.new("ShaderNodeTexImage"); ta.image = alb; pm.node_tree.links.new(uvn.outputs["UV"], ta.inputs["Vector"])
        tn = Nd.new("ShaderNodeTexImage"); tn.image = nrm; pm.node_tree.links.new(uvn.outputs["UV"], tn.inputs["Vector"])
        nm = Nd.new("ShaderNodeNormalMap"); nm.uv_map = "bake"
        pm.node_tree.links.new(ta.outputs["Color"], b.inputs["Base Color"])
        pm.node_tree.links.new(tn.outputs["Color"], nm.inputs["Color"]); pm.node_tree.links.new(nm.outputs["Normal"], b.inputs["Normal"])
        b.inputs["Roughness"].default_value = rough
        return pm
    c_alb = bpy.data.images.load(os.path.join(OUT, "scp504_albedo.png")); c_nrm = bpy.data.images.load(os.path.join(OUT, "scp504_normal.png"))
    c_nrm.colorspace_settings.name = "Non-Color"
    crate.data.materials.clear(); crate.data.materials.append(preview_mat("pc", c_alb, c_nrm, 0.85))
    tom.data.materials.clear(); tom.data.materials.append(preview_mat("pt", t_alb, t_nrm, 0.3))
    for i, (x, z, y, r) in enumerate(layout):
        o = bpy.data.objects.new("t%d" % i, tom.data); sc.collection.objects.link(o)
        o.location = (x, y, z); o.scale = (r / TR,) * 3; o.rotation_euler = (0, 0, i * math.radians(47))
    tom.location = (0.45, 0.25, TR * 0.82)
    bpy.ops.mesh.primitive_plane_add(size=4); fl = bpy.context.active_object
    fm = bpy.data.materials.new("floor"); fm.use_nodes = True
    fm.node_tree.nodes.get("Principled BSDF").inputs["Base Color"].default_value = (0.25, 0.25, 0.27, 1); fl.data.materials.append(fm)
    bpy.ops.object.light_add(type="AREA", location=(0.8, 1.0, 1.2)); Lt = bpy.context.active_object
    Lt.data.energy = 120; Lt.data.size = 0.8; Lt.rotation_euler = (Vector((0, 0, 0.1)) - Lt.location).to_track_quat("-Z", "Y").to_euler()
    bpy.ops.object.light_add(type="POINT", location=(-0.7, 0.5, 0.6)); bpy.context.active_object.data.energy = 25
    sc.world = bpy.data.worlds.new("w"); sc.world.color = (0.1, 0.1, 0.11)
    sc.view_settings.view_transform = "Standard"
    bpy.ops.object.camera_add(); cam = bpy.context.active_object; sc.camera = cam
    sc.render.resolution_x, sc.render.resolution_y = 700, 600
    sc.cycles.samples = 48
    shots = (((0.55, 0.95, 0.6), (0.05, 0, 0.08), 40), ((-0.15, -1.1, 0.35), (0, 0, 0.08), 40), ((0.5, 0.42, 0.1), (0.45, 0.25, 0.035), 90))
    for i, (loc, look, lens_) in enumerate(shots):
        cam.location = loc; cam.data.lens = lens_
        cam.rotation_euler = (Vector(look) - Vector(loc)).to_track_quat("-Z", "Y").to_euler()
        sc.render.filepath = os.path.join(PREV, f"scp504_{i}.png")
        bpy.ops.render.render(write_still=True)
