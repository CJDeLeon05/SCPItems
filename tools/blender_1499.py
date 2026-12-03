"""SCP-1499, the gas mask, made from "Russian GP-5 Gas Mask - (Filter Damaged)" by MattMakesSwords
(https://sketchfab.com/3d-models/russian-gp-5-gas-mask-filter-damaged-a4cea22eddbf4e3fa7dd8d622642e635, CC BY 4.0).
Changes: posed upright and scaled; "SCP-1499" stencilled on the filter, a glint on the lenses, a Foundation inventory
tag hung from the hose on a cord; re-baked.

Run decals_1499.py first, then headless:
  blender --background --factory-startup --python blender_1499.py -- <scene.gltf> <decal dir> <out dir> [preview dir]
Writes scp1499.mesh, scp1499_albedo.png, scp1499_normal.png. Game coordinates: metres, y up, front +z;
Blender here is x, y = front, z = up. Game +x is the viewer's left when facing the front, so text runs toward -x."""
import bpy, bmesh, math, os, struct, sys
import numpy as np
from mathutils import Vector, Matrix

argv = sys.argv[sys.argv.index("--") + 1:]
SRC, DEC, OUT = argv[0], argv[1], argv[2]
PREV = argv[3] if len(argv) > 3 else None
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import gltf_skinned

HEIGHT = 0.36          # top of the hood to the bottom of the filter
TEX = 1024

for o in list(bpy.data.objects): bpy.data.objects.remove(o)
sc = bpy.context.scene

def lin(c): return tuple(((v / 255) / 12.92 if v / 255 <= 0.04045 else ((v / 255 + 0.055) / 1.055) ** 2.4) for v in c)

# ---------------------------------------------------------------- load, face forward (glTF +z -> Blender +y), scale
part = gltf_skinned.load(SRC)[0]
G = part["P"]; V = np.c_[-G[:, 0], G[:, 2], G[:, 1]]
GN = part["N"]; VN = np.c_[-GN[:, 0], GN[:, 2], GN[:, 1]]
k = HEIGHT / (V[:, 2].max() - V[:, 2].min())
lo, hi = V.min(0), V.max(0)
V = (V - np.array([(lo[0] + hi[0]) / 2, (lo[1] + hi[1]) / 2, lo[2]])) * k

# Which bits are which, from the source texture's colour under each vertex.
src_img = bpy.data.images.load(part["tex"]); w, h = src_img.size
px = np.empty(w * h * 4, np.float32); src_img.pixels.foreach_get(px); px = px.reshape(h, w, 4)
UV = part["UV"]
cols = px[np.clip(((1 - UV[:, 1]) * h).astype(int), 0, h - 1), np.clip((UV[:, 0] * w).astype(int), 0, w - 1), :3]
r, g, b = cols[:, 0], cols[:, 1], cols[:, 2]
filt = (g > r * 1.05) & (g > b * 1.4)                  # olive can
hose = (r > g * 1.5) & (r > b * 1.5) & (V[:, 2] > 0.25 * HEIGHT)   # brown neck (the can has rust of the same colour lower down)
lens = (cols.max(1) < 0.03)
for name, m in (("filter", filt), ("hose", hose), ("lens", lens)):
    print(name, m.sum(), "verts; min", V[m].min(0).round(3), "max", V[m].max(0).round(3), "mean", V[m].mean(0).round(3))
F_lo, F_hi = V[filt].min(0), V[filt].max(0); Fc = (F_lo + F_hi) / 2
H_c = V[hose].mean(0); H_lo, H_hi = V[hose].min(0), V[hose].max(0)
lensL = V[lens & (V[:, 0] > 0)].mean(0); lensR = V[lens & (V[:, 0] < 0)].mean(0)
print("lenses", lensL.round(3), lensR.round(3))

# ---------------------------------------------------------------- mask material: source texture + our paint
nimg = bpy.data.images.load(part["ntex"]); nimg.colorspace_settings.name = "Non-Color"
sten = bpy.data.images.load(os.path.join(DEC, "stencil_1499.png"))

def mask_mat():
    m = bpy.data.materials.new("mask"); m.use_nodes = True
    T = m.node_tree; Nd = T.nodes; L = T.links; bsdf = Nd.get("Principled BSDF")
    def op(kind, a, b=None):
        n = Nd.new("ShaderNodeMath"); n.operation = kind
        for i, v in enumerate((a, b)):
            if v is None: continue
            if isinstance(v, (int, float)): n.inputs[i].default_value = v
            else: L.new(v, n.inputs[i])
        return n.outputs[0]
    def mixc(fac, a, b_):
        n = Nd.new("ShaderNodeMix"); n.data_type = "RGBA"; n.clamp_factor = True
        for sock, v in ((n.inputs["Factor"], fac), (n.inputs[6], a), (n.inputs[7], b_)):
            if isinstance(v, (tuple, int, float)): sock.default_value = v
            else: L.new(v, sock)
        return n.outputs[2]
    uvn = Nd.new("ShaderNodeUVMap"); uvn.uv_map = "src"
    tex = Nd.new("ShaderNodeTexImage"); tex.image = src_img; L.new(uvn.outputs["UV"], tex.inputs["Vector"])
    tn = Nd.new("ShaderNodeTexImage"); tn.image = nimg; L.new(uvn.outputs["UV"], tn.inputs["Vector"])
    nm = Nd.new("ShaderNodeNormalMap"); nm.uv_map = "src"; L.new(tn.outputs["Color"], nm.inputs["Color"])
    sp = Nd.new("ShaderNodeSeparateColor"); L.new(tex.outputs["Color"], sp.inputs[0])
    R, Gc, B = sp.outputs
    tc = Nd.new("ShaderNodeTexCoord")
    xyz = Nd.new("ShaderNodeSeparateXYZ"); L.new(tc.outputs["Object"], xyz.inputs[0]); X, Y, Z = xyz.outputs
    gn = Nd.new("ShaderNodeSeparateXYZ"); L.new(tc.outputs["Normal"], gn.inputs[0])
    col = tex.outputs["Color"]
    # Stencil, projected from the front onto the can: u runs toward -x so it reads left to right from the front.
    sw = (F_hi[0] - F_lo[0]) * 0.78; sh = sw / 4
    u = op("DIVIDE", op("SUBTRACT", float(Fc[0] + sw / 2), X), sw)
    v = op("DIVIDE", op("SUBTRACT", Z, float(Fc[2] - sh / 2)), sh)
    cv = Nd.new("ShaderNodeCombineXYZ"); L.new(u, cv.inputs[0]); L.new(v, cv.inputs[1])
    st = Nd.new("ShaderNodeTexImage"); st.image = sten; st.extension = "CLIP"; L.new(cv.outputs[0], st.inputs["Vector"])
    olive = op("MULTIPLY", op("GREATER_THAN", op("SUBTRACT", Gc, op("MULTIPLY", R, 1.05)), 0.0),
               op("GREATER_THAN", op("SUBTRACT", Gc, op("MULTIPLY", B, 1.4)), 0.0))
    facing = op("GREATER_THAN", gn.outputs["Y"], 0.25)
    wear = Nd.new("ShaderNodeTexNoise"); wear.inputs["Scale"].default_value = 160; wear.inputs["Detail"].default_value = 6
    L.new(tc.outputs["Object"], wear.inputs["Vector"])
    chipped = op("GREATER_THAN", wear.outputs["Fac"], 0.38)
    paint = op("MULTIPLY", op("MULTIPLY", op("MULTIPLY", st.outputs["Alpha"], olive), facing), op("MULTIPLY", chipped, 0.9))
    col = mixc(paint, col, lin((214, 208, 186)) + (1,))
    # Lenses: smoky glass with one bright diagonal streak each.
    dark = op("LESS_THAN", op("MAXIMUM", op("MAXIMUM", R, Gc), B), 0.06)
    glint = None
    for c in (lensL, lensR):
        dx = op("SUBTRACT", X, float(c[0])); dz = op("SUBTRACT", Z, float(c[2]))
        band = op("LESS_THAN", op("ABSOLUTE", op("SUBTRACT", op("ADD", dx, dz), 0.006)), 0.0035)
        near = op("LESS_THAN", op("ADD", op("MULTIPLY", dx, dx), op("MULTIPLY", dz, dz)), 0.016 ** 2)
        g_ = op("MULTIPLY", band, near)
        glint = g_ if glint is None else op("MAXIMUM", glint, g_)
    col = mixc(op("MULTIPLY", dark, 0.55), col, lin((44, 54, 62)) + (1,))
    col = mixc(op("MULTIPLY", dark, op("MULTIPLY", glint, 0.8)), col, lin((190, 205, 214)) + (1,))
    L.new(col, bsdf.inputs["Base Color"])
    bsdf.inputs["Roughness"].default_value = 0.75
    L.new(nm.outputs["Normal"], bsdf.inputs["Normal"])
    return m

def plain(name, rgb, rough=0.9):
    m = bpy.data.materials.new(name); m.use_nodes = True
    b = m.node_tree.nodes.get("Principled BSDF")
    b.inputs["Base Color"].default_value = lin(rgb) + (1,); b.inputs["Roughness"].default_value = rough
    return m

def tag_mat():
    m = bpy.data.materials.new("tag"); m.use_nodes = True
    Nd = m.node_tree.nodes; b = Nd.get("Principled BSDF")
    uvn = Nd.new("ShaderNodeUVMap"); uvn.uv_map = "src"
    t = Nd.new("ShaderNodeTexImage"); t.image = bpy.data.images.load(os.path.join(DEC, "tag_1499.png"))
    m.node_tree.links.new(uvn.outputs["UV"], t.inputs["Vector"]); m.node_tree.links.new(t.outputs["Color"], b.inputs["Base Color"])
    b.inputs["Roughness"].default_value = 0.85
    return m

# ---------------------------------------------------------------- mask mesh
me = bpy.data.meshes.new("mask")
I = part["I"].reshape(-1, 3)
me.from_pydata([tuple(p) for p in V], [], [tuple(t) for t in I])
uvl = me.uv_layers.new(name="src")
for l in me.loops: uvl.data[l.index].uv = (UV[l.vertex_index][0], 1 - UV[l.vertex_index][1])
me.materials.append(mask_mat())
mask = bpy.data.objects.new("mask", me); sc.collection.objects.link(mask)
for poly in me.polygons: poly.use_smooth = True

# ---------------------------------------------------------------- the tag: a card hanging at the viewer's right of the can
TW, TH, TT = 0.064, 0.036, 0.0016
hole = Vector((float(H_lo[0]) + 0.003, float(H_c[1]), float(H_hi[2]) - 0.002))       # where the cord leaves the hose
card_c = Vector((float(F_lo[0]) - TW / 2 + 0.002, float(Fc[1]) + 0.02, float(F_hi[2]) + 0.01 - TH / 2))   # beside the can, clear of it
tilt = Matrix.Rotation(math.radians(25), 4, "Z") @ Matrix.Rotation(math.radians(-6), 4, "Y")   # turned a little toward the viewer's right
bm = bmesh.new(); uvb = bm.loops.layers.uv.new("src")
bmesh.ops.create_cube(bm, size=1.0)
for vv in bm.verts: vv.co = Vector((vv.co.x * TW, vv.co.y * TT, vv.co.z * TH))
bm.normal_update()
for fc in bm.faces:
    for lp in fc.loops:
        if fc.normal.y > 0.9:            # front: the printed side; image left is +x (viewer's left)
            lp[uvb].uv = (0.5 - lp.vert.co.x / TW, 0.5 + lp.vert.co.z / TH)
        else:
            lp[uvb].uv = (0.97, 0.05)
bmesh.ops.transform(bm, matrix=Matrix.Translation(card_c) @ tilt, verts=bm.verts)
tme = bpy.data.meshes.new("tag"); bm.to_mesh(tme); bm.free()
tme.materials.append(tag_mat())
tag = bpy.data.objects.new("tag", tme); sc.collection.objects.link(tag)
# Cord from the hose to the card's hole (at the card's left as you look at it, i.e. its +x end, top).
hole_on_card = Matrix.Translation(card_c) @ tilt @ Vector((TW / 2 - 0.004, 0, TH / 2 - 0.006))
a, z_ = hole, hole_on_card
d = z_ - a
bpy.ops.mesh.primitive_cylinder_add(vertices=8, radius=0.0011, depth=d.length, location=(a + z_) / 2)
cord = bpy.context.active_object
cord.rotation_euler = d.to_track_quat("Z", "Y").to_euler()
cord.data.materials.append(plain("cord", (62, 48, 36)))
cord.data.uv_layers.new(name="src")
bpy.ops.object.transform_apply(location=True, rotation=True, scale=True)
print("hole", tuple(round(x, 3) for x in hole), "card", tuple(round(x, 3) for x in card_c))

bpy.ops.object.select_all(action="DESELECT")
for o in (mask, tag, cord): o.select_set(True)
bpy.context.view_layer.objects.active = mask
bpy.ops.object.join()
obj = bpy.context.active_object; obj.name = "scp1499"

# ---------------------------------------------------------------- bake
bk = obj.data.uv_layers.new(name="bake"); obj.data.uv_layers.active = bk
bpy.ops.object.mode_set(mode="EDIT"); bpy.ops.mesh.select_all(action="SELECT")
bpy.ops.uv.smart_project(angle_limit=math.radians(66), island_margin=0.003)
bpy.ops.object.mode_set(mode="OBJECT")
sc.render.engine = "CYCLES"; sc.cycles.device = "CPU"; sc.cycles.samples = 8
sc.render.bake.use_pass_direct = False; sc.render.bake.use_pass_indirect = False
albedo = bpy.data.images.new("scp1499_albedo", TEX, TEX)
normal = bpy.data.images.new("scp1499_normal", TEX, TEX); normal.colorspace_settings.name = "Non-Color"
targets = []
for m in obj.data.materials:
    t = m.node_tree.nodes.new("ShaderNodeTexImage"); m.node_tree.nodes.active = t; targets.append(t)
for img, kind_, kw in ((albedo, "DIFFUSE", dict(pass_filter={"COLOR"})), (normal, "NORMAL", {})):
    for t in targets: t.image = img
    bpy.ops.object.bake(type=kind_, margin=8, **kw)
    img.filepath_raw = os.path.join(OUT, img.name + ".png"); img.file_format = "PNG"; img.save()

# ---------------------------------------------------------------- export (game: x, y up, z front; winding reversed)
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
with open(os.path.join(OUT, "scp1499.mesh"), "wb") as fh:
    fh.write(struct.pack("<ii", len(verts), len(index)))
    for kk in range(3):
        for v in verts: fh.write(struct.pack("<3f" if kk < 2 else "<2f", *v[kk]))
    fh.write(struct.pack("<%di" % len(index), *index))
A = np.array([v[0] for v in verts])
print("scp1499:", len(verts), "verts,", len(index) // 3, "tris; min", A.min(0).round(3), "max", A.max(0).round(3))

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
    b.inputs["Roughness"].default_value = 0.75
    obj.data.materials.clear(); obj.data.materials.append(pm)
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
    shots = (((0.35, 0.75, 0.35), (0, 0, 0.17), 45), ((-0.7, -0.5, 0.4), (0, 0, 0.17), 45),
             ((0.0, 0.5, 0.12), (float(Fc[0]) - 0.02, 0, float(Fc[2]) + 0.02), 85))
    for i, (loc, look, lens_) in enumerate(shots):
        cam.location = loc; cam.data.lens = lens_
        cam.rotation_euler = (Vector(look) - Vector(loc)).to_track_quat("-Z", "Y").to_euler()
        sc.render.filepath = os.path.join(PREV, f"scp1499_{i}.png")
        bpy.ops.render.render(write_still=True)
