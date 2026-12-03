"""SCP-063's toothbrush: "Toothbrush.5" by IR4jeckkkkkk (https://sketchfab.com/3d-models/toothbrush5-2f4bd3002b2e456c99abee54b488967d),
CC BY 4.0. Changes: laid flat, rescaled, its four parts baked into one small texture.

blender --background --factory-startup --python blender_063.py -- <scene.gltf> <out dir> [roll degrees]
Writes scp063.mesh/_albedo/_normal: lying along game z with the head at +z, bristles up. Blender here: z up, y = game z."""
import bpy, bmesh, math, os, struct, sys
import numpy as np
from mathutils import Vector

argv = sys.argv[sys.argv.index("--") + 1:]
SRC, OUT = argv[:2]
ROLL = float(argv[2]) if len(argv) > 2 else 0.0      # turn about its length so the bristles face up
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import gltf_skinned

LENGTH = 0.19
for o in list(bpy.data.objects): bpy.data.objects.remove(o)
sc = bpy.context.scene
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

parts = gltf_skinned.load(SRC)
allP = np.vstack([to_blender(p["P"]) for p in parts])
lo, hi = allP.min(0), allP.max(0); centre = (lo + hi) / 2
long_axis = int(np.argmax(hi - lo))
print("long axis", "xyz"[long_axis], (hi - lo).round(2))
k = LENGTH / (hi - lo)[long_axis]
c_, s_ = math.cos(math.radians(ROLL)), math.sin(math.radians(ROLL))
objs = []
for i, p in enumerate(parts):
    V = (to_blender(p["P"]) - centre) * k
    if long_axis == 2: V = np.c_[V[:, 0], V[:, 2], -V[:, 1]]      # stand -> lie: its length onto y
    elif long_axis == 0: V = np.c_[-V[:, 1], V[:, 0], V[:, 2]]
    V = np.c_[V[:, 0] * c_ - V[:, 2] * s_, V[:, 1], V[:, 0] * s_ + V[:, 2] * c_]   # roll about y
    objs.append(make_obj("p%d" % i, V, p["I"], p["UV"], tex_mat("m%d" % i, p, rough=0.5)))
# Head toward +y: the head is the bulkier end.
allV = np.vstack([np.array([v.co[:] for v in o.data.vertices]) for o in objs])
ys = allV[:, 1]; ends = (allV[ys > 0.6 * ys.max()], allV[ys < 0.6 * ys.min()])
if np.ptp(ends[1][:, 2]) * np.ptp(ends[1][:, 0]) > np.ptp(ends[0][:, 2]) * np.ptp(ends[0][:, 0]):
    for o in objs:
        for v in o.data.vertices: v.co.x, v.co.y = -v.co.x, -v.co.y
bpy.ops.object.select_all(action="DESELECT")
for o in objs: o.select_set(True)
bpy.context.view_layer.objects.active = objs[0]; bpy.ops.object.join()
brush = bpy.context.active_object; brush.name = "scp063"
V = np.array([v.co[:] for v in brush.data.vertices]); zmin = V[:, 2].min()
for v in brush.data.vertices: v.co.z -= zmin
uv_unwrap(brush)
bake(brush, "scp063", 512)
export(brush, "scp063")
