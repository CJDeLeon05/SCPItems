"""What SCP-3788 spits out: three fish and a submarine, from Sketchfab models (all CC BY 4.0; see CREDITS.md).

blender -b -P blender_titan.py -- <scene.gltf> <out dir> <name> <length m> <triangles> <head end: +y or -y in Blender>

Parts are simplified together and their textures packed side by side (the biggest part gets most of the picture).
Game: metres, y up, nose to +z, base at y 0."""
import bpy, bmesh, math, os, struct, sys
import numpy as np
SRC, OUT, NAME, LENGTH, TRIS, HEAD = sys.argv[sys.argv.index("--") + 1:][:6]; LENGTH, TRIS = float(LENGTH), int(TRIS)
SIZE = 1024
bpy.ops.wm.read_factory_settings(use_empty=True); bpy.ops.import_scene.gltf(filepath=SRC)
bpy.context.scene.frame_set(0)
obs = [o for o in bpy.context.scene.objects if o.type == "MESH" and o.data.materials]
mats = []
for o in obs:
    if o.data.materials[0] not in mats: mats.append(o.data.materials[0])
area = {m: sum(p.area for o in obs if o.data.materials[0] == m for p in o.data.polygons) for m in mats}; mats.sort(key=lambda m: -area[m])
# The main texture fills the left 3/4 (or everything, alone); the small ones share a strip on the right.
if len(mats) == 1: cells = {mats[0]: (0, 0, SIZE, SIZE)}
else:
    n = len(mats) - 1; cells = {mats[0]: (0, 0, SIZE * 3 // 4, SIZE)}; cells.update({m: (SIZE * 3 // 4, i * (SIZE // n), SIZE // 4, SIZE // n) for i, m in enumerate(mats[1:])})
alb = np.ones((SIZE, SIZE, 3)) * .5; nrm = np.ones((SIZE, SIZE, 3)) * [.5, .5, 1.]
def image(mat, socket):
    b = next(x for x in mat.node_tree.nodes if x.type == "BSDF_PRINCIPLED"); todo = [l.from_node for l in b.inputs[socket].links]
    while todo:
        x = todo.pop()
        if x.type == "TEX_IMAGE": return x.image
        todo += [l.from_node for i in x.inputs for l in i.links]
def pixels(img, w, h):
    c = img.copy(); c.scale(w, h); return np.array(c.pixels[:]).reshape(h, w, -1)[..., :3]
for m, (x, y, w, h) in cells.items():
    a, t = image(m, "Base Color"), image(m, "Normal")
    if a: alb[y:y + h, x:x + w] = pixels(a, w, h)
    if t: nrm[y:y + h, x:x + w] = pixels(t, w, h)
def count(o): return sum(len(p.vertices) - 2 for p in o.data.polygons)
total = sum(count(o) for o in obs); Ps, Ns, Us = [], [], []
for o in obs:
    mat = o.data.materials[0]; before = count(o)
    if o.data.shape_keys: o.shape_key_clear()
    bm = bmesh.new(); bm.from_mesh(o.data); bmesh.ops.remove_doubles(bm, verts=bm.verts, dist=1e-5 * max(o.dimensions) / max(abs(s) for s in o.matrix_world.to_scale())); bm.to_mesh(o.data); bm.free()
    if o.data.has_custom_normals: bpy.context.view_layer.objects.active = o; bpy.ops.mesh.customdata_custom_splitnormals_clear()
    want = max(12, TRIS * before / total)
    if want < count(o): d = o.modifiers.new("d", "DECIMATE"); d.ratio = want / count(o); d.use_collapse_triangulate = True
    me = bpy.data.meshes.new_from_object(o.evaluated_get(bpy.context.evaluated_depsgraph_get()))
    me.shade_smooth(); me.set_sharp_from_angle(angle=math.radians(55)); me.calc_loop_triangles()
    W = o.matrix_world; R = W.to_3x3().inverted().transposed(); uv = me.uv_layers[0].data; cn = me.corner_normals; x, y, w, h = cells[mat]
    print(f"{o.name}: {before} -> {len(me.loop_triangles)}")
    for t in me.loop_triangles:
        order = (0, 1, 2) if W.determinant() < 0 else (0, 2, 1)
        u = np.array([uv[t.loops[j]].uv[:] for j in order]); u -= np.floor(u.mean(0)); u = np.clip(u, .002, .998)
        for j, q in zip(order, u):
            v = W @ me.vertices[t.vertices[j]].co; nn = (R @ cn[t.loops[j]].vector).normalized()
            Ps.append((v.x, v.z, v.y)); Ns.append((nn.x, nn.z, nn.y)); Us.append(((x + q[0] * w) / SIZE, (y + q[1] * h) / SIZE))
P, N = np.array(Ps), np.array(Ns)
if HEAD == "-y": P *= [-1, 1, -1]; N *= [-1, 1, -1]
P *= LENGTH / np.ptp(P[:, 2]); lo, hi = P.min(0), P.max(0); P -= [(lo[0] + hi[0]) / 2, lo[1], (lo[2] + hi[2]) / 2]
V = np.c_[P, N, np.array(Us)].astype("<f4"); V, idx = np.unique(V.round(5), axis=0, return_inverse=True); idx = idx.ravel()
with open(os.path.join(OUT, NAME + ".mesh"), "wb") as fh:
    fh.write(struct.pack("<ii", len(V), len(idx)))
    for a in (V[:, :3], V[:, 3:6], V[:, 6:]): fh.write(np.ascontiguousarray(a).tobytes())
    fh.write(idx.astype("<i4").tobytes())
def save(name, a):
    h, w = a.shape[:2]; im = bpy.data.images.new(name, w, h); im.pixels = np.dstack([a, np.ones((h, w))]).ravel().tolist()
    im.filepath_raw = os.path.join(OUT, name + ".png"); im.file_format = "PNG"; im.save()
save(NAME + "_albedo", alb); save(NAME + "_normal", nrm)
print(NAME, len(V), "verts", len(idx) // 3, "tris, size", np.ptp(P, 0).round(3), "hull top (95% of the vertices)", np.percentile(P[:, 1], [50, 80, 90, 95]).round(3))
