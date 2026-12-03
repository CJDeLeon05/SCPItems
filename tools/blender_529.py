"""SCP-529, Josie the half-cat, made from "3d modelling my cat: Fripouille" by guillaume bolis
(https://sketchfab.com/3d-models/3d-modelling-my-cat-fripouille-0ab14bf98e754f8d90fe1bf1c84ca66c, CC BY 4.0).
Changes: recoloured from orange to a grey tabby, cut in half behind the shoulders (the fur fades to black at the cut),
front legs split off as their own parts, scaled, re-baked.

Run headless:  blender --background --factory-startup --python blender_529.py -- <scene.gltf> <out dir> [preview dir]
Writes scp529_body / scp529_legL / scp529_legR (.mesh, _albedo.png, _normal.png) and scp529_layout.txt (the leg
pivots, which the plugin reads). Game coordinates: metres, y up, front +z; Blender here is x, y = front, z = up."""
import bpy, bmesh, math, os, struct, sys
import numpy as np
from mathutils import Vector

argv = sys.argv[sys.argv.index("--") + 1:]
SRC, OUT = argv[0], argv[1]
PREV = argv[2] if len(argv) > 2 else None
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import gltf_skinned

HEIGHT = 0.32          # floor to ear tips, metres
BODY_TEX, LEG_TEX = 1024, 512

for o in list(bpy.data.objects): bpy.data.objects.remove(o)
sc = bpy.context.scene

# ---------------------------------------------------------------- load, stand her up, scale
body = [p for p in gltf_skinned.load(SRC, raw=True) if "frip" in p["name"]][0]
P = body["P"]
# The raw mesh is stored at an angle. Up: from her white underside to her orange back. Forward: away from the tail tip.
img = bpy.data.images.load(body["tex"])
w, h = img.size
px = np.empty(w * h * 4, np.float32); img.pixels.foreach_get(px); px = px.reshape(h, w, 4)
uv = np.clip(body["UV"], 0, 1)
col = px[((1 - uv[:, 1]) * (h - 1)).astype(int), (uv[:, 0] * (w - 1)).astype(int), :3]   # linear
white = col.mean(1) > 0.45
orange = (col[:, 0] - col[:, 2] > 0.12) & ~white
c = P.mean(0)
up = P[orange].mean(0) - P[white].mean(0); up /= np.linalg.norm(up)
tip = P[np.argmax(np.linalg.norm(P - c, axis=1))]
fwd = c - tip; fwd -= up * fwd.dot(up); fwd /= np.linalg.norm(fwd)
right = np.cross(fwd, up)                                   # (right, fwd, up) is right-handed: nothing mirrored
Q = P - c
V = np.c_[Q @ right, Q @ fwd, Q @ up]
k = HEIGHT / (V[:, 2].max() - V[:, 2].min())
V *= k
V[:, 2] -= V[:, 2].min()
V[:, 0] -= (V[:, 0].max() + V[:, 0].min()) / 2
# The colour guess at "up" leaves her tipped nose-up or nose-down: level her so the lowest point of the front half
# and of the back half (not counting the tail) sit on the floor together, then re-fit the height.
for _ in range(3):
    tip = V[np.argmax(np.linalg.norm(V - V.mean(0), axis=1))]
    notail = np.linalg.norm(V - tip, axis=1) > 0.12
    cy = V[notail, 1].mean()
    fr = V[notail & (V[:, 1] > cy)]; bk = V[notail & (V[:, 1] < cy)]
    A = fr[np.argmin(fr[:, 2])]; B = bk[np.argmin(bk[:, 2])]
    ang = math.atan2(A[2] - B[2], A[1] - B[1])
    ca, sa = math.cos(-ang), math.sin(-ang)
    y, z = V[:, 1].copy(), V[:, 2].copy()
    V[:, 1] = ca * y - sa * z; V[:, 2] = sa * y + ca * z
    V *= HEIGHT / (V[:, 2].max() - V[:, 2].min())
    V[:, 2] -= V[:, 2].min()
    print("levelled by %.2f degrees" % math.degrees(ang))

# ---------------------------------------------------------------- find the legs and where to cut
tail_tip = V[np.argmax(np.linalg.norm(V - V.mean(0), axis=1))]
foot = (V[:, 2] < 0.015) & (np.linalg.norm(V - tail_tip, axis=1) > 0.1)     # the tail hangs nearly to the floor
fy = np.sort(V[foot, 1]); gap = np.argmax(np.diff(fy))                         # front and back paws: the biggest gap
front_y, back_y = fy[gap + 1:].mean(), fy[:gap + 1].mean()
FRONT_BACK = fy[gap + 1]                              # the back edge of the front paws
# Belly: the lowest point of the torso on the centre line, between the front and back legs.
belly = V[(np.abs(V[:, 0]) < 0.006) & (V[:, 1] < FRONT_BACK - 0.01) & (V[:, 1] > fy[gap] + 0.01)]
LEG_TOP = belly[:, 2].min()
CUT = front_y - 0.45 * (front_y - back_y)           # through the middle of her, a little nearer the front
print("front feet y %.3f, back feet y %.3f, cut y %.3f, leg top %.3f, scale %.6f" % (front_y, back_y, CUT, LEG_TOP, k))
# Shift so that the cut is at game z = -0.12 like before (the plugin's colliders were sized around that).
V[:, 1] += -0.12 - CUT; CUT = -0.12

# ---------------------------------------------------------------- the source mesh, welded, with its UVs
me = bpy.data.meshes.new("fripouille")
I = body["I"].reshape(-1, 3)
me.from_pydata([tuple(v) for v in V], [], [tuple(t) for t in I])
src_uv = me.uv_layers.new(name="src")
for l in me.loops: src_uv.data[l.index].uv = (uv[l.vertex_index][0], 1 - uv[l.vertex_index][1])
cat = bpy.data.objects.new("scp529_body", me); sc.collection.objects.link(cat)
bm = bmesh.new(); bm.from_mesh(me)
bmesh.ops.remove_doubles(bm, verts=bm.verts, dist=1e-5)
# Part of her face is inside-out in the source (Sketchfab draws both sides, so it never shows there; the game culls
# back faces and you'd see through her head). Turn every shell's faces outward.
bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
bm.to_mesh(me); bm.free()
for p in me.polygons: p.use_smooth = True

# ---------------------------------------------------------------- recolour: orange tabby -> grey tabby
def recolour(src):
    a = np.empty(src.size[0] * src.size[1] * 4, np.float32); src.pixels.foreach_get(a); a = a.reshape(-1, 4)
    rgb = a[:, :3]
    mx, mn = rgb.max(1), rgb.min(1)
    sat = np.where(mx > 1e-5, (mx - mn) / np.maximum(mx, 1e-5), 0)
    r, g, b = rgb[:, 0], rgb[:, 1], rgb[:, 2]
    # Orange-ish: red strongest, blue weakest, clearly saturated. Pink (pads, nose) has blue close to green: left alone.
    orangeness = np.clip((sat - 0.08) / 0.15, 0, 1) * (r >= g) * np.clip((g - b) / np.maximum(r - b, 1e-5) * 8, 0, 1)
    lum = 0.2126 * r + 0.7152 * g + 0.0722 * b
    grey = np.stack([lum * 1.25, lum * 1.2, lum * 1.12], 1)               # a faintly warm grey, a touch lighter
    rgb[:] = rgb * (1 - orangeness[:, None]) + grey * orangeness[:, None]
    out = bpy.data.images.new("fur grey", src.size[0], src.size[1])
    out.pixels.foreach_set(a.ravel())
    return out

fur = recolour(img)
nimg = bpy.data.images.load(body["ntex"]); nimg.colorspace_settings.name = "Non-Color"

def lin(c): return tuple(((v / 255) / 12.92 if v / 255 <= 0.04045 else ((v / 255 + 0.055) / 1.055) ** 2.4) for v in c)

def source_material():
    m = bpy.data.materials.new("fur"); m.use_nodes = True
    T = m.node_tree; Nd = T.nodes; L = T.links; b = Nd.get("Principled BSDF")
    uvn = Nd.new("ShaderNodeUVMap"); uvn.uv_map = "src"
    ta = Nd.new("ShaderNodeTexImage"); ta.image = fur; L.new(uvn.outputs["UV"], ta.inputs["Vector"])
    tn = Nd.new("ShaderNodeTexImage"); tn.image = nimg; L.new(uvn.outputs["UV"], tn.inputs["Vector"])
    nm = Nd.new("ShaderNodeNormalMap"); nm.uv_map = "src"
    L.new(tn.outputs["Color"], nm.inputs["Color"]); L.new(nm.outputs["Normal"], b.inputs["Normal"])
    # Fade to black towards the cut (Blender y is game z).
    tc = Nd.new("ShaderNodeTexCoord"); sep = Nd.new("ShaderNodeSeparateXYZ"); L.new(tc.outputs["Object"], sep.inputs[0])
    mr = Nd.new("ShaderNodeMapRange")
    mr.inputs["From Min"].default_value = CUT + 0.035; mr.inputs["From Max"].default_value = CUT + 0.002
    L.new(sep.outputs["Y"], mr.inputs["Value"])
    mx = Nd.new("ShaderNodeMix"); mx.data_type = "RGBA"
    L.new(mr.outputs["Result"], mx.inputs["Factor"]); L.new(ta.outputs["Color"], mx.inputs[6])
    mx.inputs[7].default_value = lin((14, 14, 16)) + (1,)
    L.new(mx.outputs[2], b.inputs["Base Color"])
    return m

def flat_material(name, rgb):
    m = bpy.data.materials.new(name); m.use_nodes = True
    m.node_tree.nodes.get("Principled BSDF").inputs["Base Color"].default_value = lin(rgb) + (1,)
    return m

me.materials.append(source_material())                        # 0: fur
me.materials.append(flat_material("void", (14, 14, 16)))      # 1: the cut
me.materials.append(flat_material("joint", (150, 146, 140)))  # 2: where a leg meets the body (mostly hidden)

# ---------------------------------------------------------------- eyes: the model's own are a separate mesh, so new ones
# go in the sockets, which are the dark patches on the front of the head.
# Sockets: points on the front of the face that sit well behind their neighbours (seen from the front).
nose_z = V[np.argmax(V[:, 1]), 2]                       # the nose is her frontmost point; the eyes are above it
face = np.where((V[:, 1] > V[:, 1].max() - 0.05) & (V[:, 2] > nose_z + 0.006))[0]
F2 = V[face]
depth = np.zeros(len(face))
for i, p in enumerate(F2):
    near = np.hypot(F2[:, 0] - p[0], F2[:, 2] - p[2]) < 0.008
    depth[i] = F2[near, 1].max() - p[1]
head = np.zeros(len(V), bool); head[face[(depth > 0.004) & (np.abs(F2[:, 0]) > 0.006)]] = True
eyes, EYES = [], []
for sgn in (-1, 1):
    side = (np.sign(F2[:, 0]) == sgn) & (np.abs(F2[:, 0]) > 0.006)
    if not side.any(): continue
    dmax = depth[side].max()
    hole = F2[side & (depth > 0.3 * dmax)]                    # the socket, seen from the front
    cx, cz = hole[:, 0].mean(), hole[:, 2].mean()
    EYE_R = float(np.clip(np.percentile(np.hypot(hole[:, 0] - cx, hole[:, 2] - cz), 90) * 0.8, 0.006, 0.0095)); cz -= 0.004
    deep = hole
    # Sit the eyeball so its front is just behind the rim, at the socket's front.
    front = F2[side & (np.hypot(F2[:, 0] - cx, F2[:, 2] - cz) < EYE_R * 1.3)][:, 1].max()
    ctr = Vector((cx, front - EYE_R * 1.3, cz))
    pts = deep
    print("eye", sgn, "centre", tuple(round(x, 4) for x in ctr), "radius %.4f" % EYE_R, len(pts), "dark verts")
    bpy.ops.mesh.primitive_uv_sphere_add(segments=24, ring_count=12, radius=EYE_R, location=ctr)
    eyes.append(bpy.context.active_object); EYES.append(ctr.copy())

def eye_material():
    """Drawn in the shader (then baked), so the eyeballs can stay low-poly: a green-yellow iris, a vertical slit
    pupil and a dark rim, centred on each eye as seen from the front."""
    m = bpy.data.materials.new("eye"); m.use_nodes = True
    T = m.node_tree; Nd = T.nodes; L = T.links
    def op(kind, a, b=None):
        n = Nd.new("ShaderNodeMath"); n.operation = kind
        for i, v in enumerate((a, b)):
            if v is None: continue
            if isinstance(v, (int, float)): n.inputs[i].default_value = v
            else: L.new(v, n.inputs[i])
        return n.outputs[0]
    tc = Nd.new("ShaderNodeTexCoord"); sep = Nd.new("ShaderNodeSeparateXYZ"); L.new(tc.outputs["Object"], sep.inputs[0])
    ex = sum(abs(e.x) for e in EYES) / len(EYES); ez = sum(e.z for e in EYES) / len(EYES)
    qx = op("SUBTRACT", op("ABSOLUTE", sep.outputs["X"]), ex)            # across the eye
    qy = op("SUBTRACT", sep.outputs["Z"], ez)                             # up the eye
    r = op("DIVIDE", op("SQRT", op("ADD", op("MULTIPLY", qx, qx), op("MULTIPLY", qy, qy))), EYE_R)
    iris = Nd.new("ShaderNodeMix"); iris.data_type = "RGBA"
    L.new(op("DIVIDE", op("SUBTRACT", r, 0.15), 0.6), iris.inputs["Factor"]); iris.clamp_factor = True
    iris.inputs[6].default_value = lin((200, 205, 90)) + (1,); iris.inputs[7].default_value = lin((110, 150, 50)) + (1,)
    t = op("DIVIDE", qy, 0.8 * EYE_R)
    half_w = op("MULTIPLY", op("SUBTRACT", 1.0, op("MULTIPLY", t, t)), 0.12 * EYE_R)
    pupil = op("MULTIPLY", op("LESS_THAN", op("ABSOLUTE", qx), half_w), op("LESS_THAN", op("ABSOLUTE", t), 1.0))
    mp = Nd.new("ShaderNodeMix"); mp.data_type = "RGBA"
    L.new(pupil, mp.inputs["Factor"]); L.new(iris.outputs[2], mp.inputs[6]); mp.inputs[7].default_value = lin((8, 8, 8)) + (1,)
    mr = Nd.new("ShaderNodeMix"); mr.data_type = "RGBA"
    L.new(op("GREATER_THAN", r, 0.88), mr.inputs["Factor"]); L.new(mp.outputs[2], mr.inputs[6]); mr.inputs[7].default_value = lin((30, 28, 26)) + (1,)
    L.new(mr.outputs[2], Nd.get("Principled BSDF").inputs["Base Color"])
    return m

me.materials.append(eye_material())                           # 3: eyes

# ---------------------------------------------------------------- cut off the back half, split off the front legs
def bisect(bm, co, no, clear_outer=False, clear_inner=False):
    geom = bm.verts[:] + bm.edges[:] + bm.faces[:]
    r = bmesh.ops.bisect_plane(bm, geom=geom, plane_co=co, plane_no=no, clear_outer=clear_outer, clear_inner=clear_inner)
    return [e for e in r["geom_cut"] if isinstance(e, bmesh.types.BMEdge)]

def cap(bm, edges, mat):
    if not edges: return
    r = bmesh.ops.holes_fill(bm, edges=edges, sides=0)
    for f in r["faces"]: f.material_index = mat
    bmesh.ops.triangulate(bm, faces=r["faces"])

bm = bmesh.new(); bm.from_mesh(me)
cap(bm, bisect(bm, Vector((0, CUT, 0)), Vector((0, 1, 0)), clear_inner=True), 1)
bisect(bm, Vector((0, 0, LEG_TOP)), Vector((0, 0, 1)))
bm.to_mesh(me); bm.free()

def split_legs():
    """Faces wholly below the leg top become two leg objects (L at -x, as the plugin expects); every split is capped."""
    bm = bmesh.new(); bm.from_mesh(me); bm.faces.ensure_lookup_table()
    legs = {}
    for f in bm.faces:
        if max(v.co.z for v in f.verts) <= LEG_TOP + 1e-5:
            cx = sum(v.co.x for v in f.verts) / len(f.verts)
            legs.setdefault("L" if cx < 0 else "R", set()).add(f.index)
    bm.free()
    out = {}
    for name, keep in legs.items():
        o = cat.copy(); o.data = me.copy(); o.name = "scp529_leg" + name; sc.collection.objects.link(o)
        b2 = bmesh.new(); b2.from_mesh(o.data); b2.faces.ensure_lookup_table()
        bmesh.ops.delete(b2, geom=[f for f in b2.faces if f.index not in keep], context="FACES")
        cap(b2, [e for e in b2.edges if e.is_boundary], 2)
        b2.to_mesh(o.data); b2.free()
        out[name] = o
    allidx = set().union(*legs.values())
    b3 = bmesh.new(); b3.from_mesh(me); b3.faces.ensure_lookup_table()
    bmesh.ops.delete(b3, geom=[f for f in b3.faces if f.index in allidx], context="FACES")
    cap(b3, [e for e in b3.edges if e.is_boundary], 2)
    b3.to_mesh(me); b3.free()
    return out

legs = split_legs()
for e in eyes:
    for m in me.materials: e.data.materials.append(m)
    for p in e.data.polygons: p.material_index = 3; p.use_smooth = True
if eyes:
    bpy.ops.object.select_all(action="DESELECT")
    for o in [cat] + eyes: o.select_set(True)
    bpy.context.view_layer.objects.active = cat
    bpy.ops.object.join()
parts = {"scp529_body": cat, **{o.name: o for o in legs.values()}}

# Leg pivots: the centre of each leg's top, in game coordinates (x, y up, z front).
layout = []
for name, o in sorted(legs.items()):
    top = [v.co for v in o.data.vertices if v.co.z > LEG_TOP - 0.004]
    cx = sum(v.x for v in top) / len(top); cz = sum(v.y for v in top) / len(top)
    layout.append("%s %.4f %.4f %.4f" % (o.name, cx, LEG_TOP, cz))
open(os.path.join(OUT, "scp529_layout.txt"), "w").write("\n".join(layout) + "\n")
print("\n".join(layout))

# ---------------------------------------------------------------- bake each part into its own texture
sc.render.engine = "CYCLES"; sc.cycles.device = "CPU"; sc.cycles.samples = 8
sc.render.bake.use_pass_direct = False; sc.render.bake.use_pass_indirect = False
results = {}
for name, o in parts.items():
    tex = BODY_TEX if name.endswith("body") else LEG_TEX
    bpy.ops.object.select_all(action="DESELECT"); o.select_set(True); bpy.context.view_layer.objects.active = o
    bk = o.data.uv_layers.new(name="bake"); o.data.uv_layers.active = bk
    bpy.ops.object.mode_set(mode="EDIT"); bpy.ops.mesh.select_all(action="SELECT")
    bpy.ops.uv.smart_project(angle_limit=math.radians(66), island_margin=0.004)
    bpy.ops.object.mode_set(mode="OBJECT")
    albedo = bpy.data.images.new(name + "_albedo", tex, tex)
    normal = bpy.data.images.new(name + "_normal", tex, tex); normal.colorspace_settings.name = "Non-Color"
    targets = []
    for i, m in enumerate(o.data.materials):
        m2 = m.copy(); o.data.materials[i] = m2
        t = m2.node_tree.nodes.new("ShaderNodeTexImage"); m2.node_tree.nodes.active = t; targets.append(t)
    for img_, kind, kw in ((albedo, "DIFFUSE", dict(pass_filter={"COLOR"})), (normal, "NORMAL", {})):
        for t in targets: t.image = img_
        bpy.ops.object.bake(type=kind, margin=8, **kw)
        img_.filepath_raw = os.path.join(OUT, img_.name + ".png"); img_.file_format = "PNG"; img_.save()
    results[name] = (o, albedo, normal)

# ---------------------------------------------------------------- export (game: x, y up, z front; winding reversed)
def export(o, name):
    m = o.data; m.calc_loop_triangles(); uvl = m.uv_layers["bake"].data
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

for name, (o, a, n) in results.items(): export(o, name)

# ---------------------------------------------------------------- previews (what the game shows)
if PREV:
    os.makedirs(PREV, exist_ok=True)
    for name, (o, a, n) in results.items():
        pm = bpy.data.materials.new("preview " + name); pm.use_nodes = True
        Nd = pm.node_tree.nodes; b = Nd.get("Principled BSDF")
        uvn = Nd.new("ShaderNodeUVMap"); uvn.uv_map = "bake"
        ta = Nd.new("ShaderNodeTexImage"); ta.image = a; pm.node_tree.links.new(uvn.outputs["UV"], ta.inputs["Vector"])
        tn = Nd.new("ShaderNodeTexImage"); tn.image = n; pm.node_tree.links.new(uvn.outputs["UV"], tn.inputs["Vector"])
        nm = Nd.new("ShaderNodeNormalMap"); nm.uv_map = "bake"
        pm.node_tree.links.new(ta.outputs["Color"], b.inputs["Base Color"])
        pm.node_tree.links.new(tn.outputs["Color"], nm.inputs["Color"]); pm.node_tree.links.new(nm.outputs["Normal"], b.inputs["Normal"])
        b.inputs["Roughness"].default_value = 0.8
        o.data.materials.clear(); o.data.materials.append(pm)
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
    shots = (((0.35, 0.5, 0.3), (0, 0.0, 0.16), 50), ((-0.6, -0.2, 0.28), (0, -0.02, 0.15), 50),
             ((0.0, 0.45, 0.28), (0, 0.1, 0.24), 85))
    for i, (loc, look, lens) in enumerate(shots):
        cam.location = loc; cam.data.lens = lens
        cam.rotation_euler = (Vector(look) - Vector(loc)).to_track_quat("-Z", "Y").to_euler()
        sc.render.filepath = os.path.join(PREV, f"scp529_{i}.png")
        bpy.ops.render.render(write_still=True)
