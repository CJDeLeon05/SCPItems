"""SCP-871 from Polybyheart's "Strawberry cake" (Sketchfab, CC BY 4.0; see CREDITS.md).

blender -b -P blender_871.py -- <scene.gltf> <out dir>

Cut from 155k triangles to a few thousand (there can be dozens of cakes), the wafer sticks left off, every part's texture
packed in one atlas. Game: metres, y up, plate 0.2 m across, base at y 0."""
import bpy, bmesh, math, os, struct, sys
import numpy as np
SRC, OUT = sys.argv[sys.argv.index("--") + 1:][:2]
SKIP = {"Material.012"}                                       # the sticks
TARGET = {"Material.010": 1500, "Material.008": 900, "Material.001": 1100, "Material.009": 500, "Material.011": 420, "Material.003": 764,
          "Material.004": 900, "Material.005": 900, "Material.007": 700, "Material.006": 700}
bpy.ops.wm.read_factory_settings(use_empty=True); bpy.ops.import_scene.gltf(filepath=SRC)
obs = [o for o in bpy.context.scene.objects if o.type == "MESH" and o.data.materials[0].name not in SKIP]
GRID, CELL = 4, 256
atlas = np.ones((GRID * CELL, GRID * CELL, 3))
srgb = lambda c: np.where(c <= .0031308, c * 12.92, 1.055 * np.maximum(c, 0) ** (1 / 2.4) - .055)
Ps, Ns, Us, n = [], [], [], 0
for k, o in enumerate(obs):
    mat = o.data.materials[0]; bsdf = next(x for x in mat.node_tree.nodes if x.type == "BSDF_PRINCIPLED"); inp = bsdf.inputs["Base Color"]
    img = None; todo = [l.from_node for l in inp.links]
    while todo and not img:
        x = todo.pop(); img = x.image if x.type == "TEX_IMAGE" else None; todo += [l.from_node for i in x.inputs for l in i.links]
    if img:
        img.scale(CELL, CELL); px = np.array(img.pixels[:]).reshape(CELL, CELL, -1)[..., :3]        # bottom row first
    else: px = np.broadcast_to(srgb(np.array(inp.default_value[:3])), (CELL, CELL, 3))
    cx, cy = k % GRID, k // GRID; atlas[cy * CELL:(cy + 1) * CELL, cx * CELL:(cx + 1) * CELL] = px
    bm = bmesh.new(); bm.from_mesh(o.data); bmesh.ops.remove_doubles(bm, verts=bm.verts, dist=1e-4 * max(o.dimensions)); bm.to_mesh(o.data); bm.free()
    if o.data.has_custom_normals:
        bpy.context.view_layer.objects.active = o; bpy.ops.mesh.customdata_custom_splitnormals_clear()
    tris = sum(len(p.vertices) - 2 for p in o.data.polygons); want = TARGET.get(mat.name.split(".")[0] + "." + mat.name.split(".")[1] if "." in mat.name else mat.name, 200)
    if want < tris:
        d = o.modifiers.new("d", "DECIMATE"); d.ratio = want / tris; d.use_collapse_triangulate = True
    me = bpy.data.meshes.new_from_object(o.evaluated_get(bpy.context.evaluated_depsgraph_get()))
    me.shade_smooth(); me.set_sharp_from_angle(angle=math.radians(50)); me.calc_loop_triangles()
    W = o.matrix_world; R = W.to_3x3().inverted().transposed(); uv = me.uv_layers[0].data if me.uv_layers else None; cn = me.corner_normals
    uvs = [tuple(uv[l].uv) if uv else (.5, .5) for t in me.loop_triangles for l in t.loops]
    print(f"{mat.name}: {tris} -> {len(me.loop_triangles)} tris, uv {np.min(uvs, 0).round(2)} .. {np.max(uvs, 0).round(2)}", "tex" if img else "flat")
    flip = W.determinant() < 0
    for t in me.loop_triangles:
        order = (0, 1, 2) if flip else (0, 2, 1)
        u = np.array([uv[t.loops[j]].uv[:] if uv else (.5, .5) for j in order]); u -= np.floor(u.mean(0))     # tiled UVs: back into the first tile
        u = np.clip(u, .012, .988)
        for j, q in zip(order, u):
            v = W @ me.vertices[t.vertices[j]].co; nn = (R @ cn[t.loops[j]].vector).normalized()
            Ps.append((v.x, v.z, v.y)); Ns.append((nn.x, nn.z, nn.y)); Us.append(((cx + q[0]) / GRID, (cy + q[1]) / GRID))
P = np.array(Ps); P *= 0.2 / np.ptp(P[:, 0]); lo, hi = P.min(0), P.max(0); P -= [(lo[0] + hi[0]) / 2, lo[1], (lo[2] + hi[2]) / 2]
V = np.c_[P, np.array(Ns), np.array(Us)].astype("<f4"); V, idx = np.unique(V.round(5), axis=0, return_inverse=True); idx = idx.ravel()
with open(os.path.join(OUT, "scp871.mesh"), "wb") as fh:
    fh.write(struct.pack("<ii", len(V), len(idx)))
    for a in (V[:, :3], V[:, 3:6], V[:, 6:]): fh.write(np.ascontiguousarray(a).tobytes())
    fh.write(idx.astype("<i4").tobytes())
def save(name, a):
    h, w = a.shape[:2]; im = bpy.data.images.new(name, w, h); im.pixels = np.dstack([a, np.ones((h, w))]).ravel().tolist()
    im.filepath_raw = os.path.join(OUT, name + ".png"); im.file_format = "PNG"; im.save()
save("scp871_albedo", atlas); save("scp871_normal", np.broadcast_to(np.array([.5, .5, 1.]), (8, 8, 3)))   # flat: without one the game takes it for a palette
print("scp871:", len(V), "verts", len(idx) // 3, "tris, size", np.ptp(P, 0).round(3))
