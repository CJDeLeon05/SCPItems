"""SCP-348's bowl and its soup.
"Bowl of lamb stew" by mickeymoose1204 (https://sketchfab.com/3d-models/bowl-of-lamb-stew-9c6709fe8eee4bf1b225ddf24d2b8965),
CC BY 4.0. Changes: rescaled, textures reduced.

blender --background --factory-startup --python blender_348.py -- <scene.gltf> <out dir> [preview dir]
Writes scp348.mesh/_albedo/_normal (the bowl) and scp348_soup.mesh/_albedo/_normal (the stew), both in the same model space.
Game: metres, y up; Blender here: z up."""
import bpy, math, os, struct, sys
import numpy as np
from mathutils import Vector

argv = sys.argv[sys.argv.index("--") + 1:]
SRC, OUT = argv[:2]
PREV = argv[2] if len(argv) > 2 else None
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import gltf_skinned

RADIUS = 0.105        # the bowl, rim to centre
for o in list(bpy.data.objects): bpy.data.objects.remove(o)
sc = bpy.context.scene
def to_blender(P): return np.c_[P[:, 0], -P[:, 2], P[:, 1]]          # glTF y up -> Blender z up (a rotation: nothing mirrors)

def make_obj(name, V, I, UV):
    me = bpy.data.meshes.new(name)
    me.from_pydata([tuple(p) for p in V], [], [tuple(t) for t in I.reshape(-1, 3)])
    uvl = me.uv_layers.new(name="src")
    for l in me.loops: uvl.data[l.index].uv = (UV[l.vertex_index][0], 1 - UV[l.vertex_index][1])
    for p in me.polygons: p.use_smooth = True
    ob = bpy.data.objects.new(name, me); sc.collection.objects.link(ob)
    return ob

def shrink(path, name, size, normal=False):
    img = bpy.data.images.load(path)
    if normal: img.colorspace_settings.name = "Non-Color"
    img.scale(size, size)
    img.filepath_raw = os.path.join(OUT, name + ".png"); img.file_format = "PNG"; img.save()
    return img

def export(obj, name):
    m = obj.data; m.calc_loop_triangles(); uvl = m.uv_layers["src"].data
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
bowl = next(p for p in parts if "001" in p["name"]); stew = next(p for p in parts if p is not bowl)
bV = to_blender(bowl["P"]); lo, hi = bV.min(0), bV.max(0)
centre = np.array([(lo[0] + hi[0]) / 2, (lo[1] + hi[1]) / 2, lo[2]])
k = RADIUS / (max(hi[0] - lo[0], hi[1] - lo[1]) / 2)
objs = {}
for name, p, size in (("scp348", bowl, 1024), ("scp348_soup", stew, 512)):
    V = (to_blender(p["P"]) - centre) * k
    ob = objs[name] = make_obj(name, V, p["I"], p["UV"])
    shrink(p["tex"], name + "_albedo", size); shrink(p["ntex"], name + "_normal", size, True)
    export(ob, name)

# The bowl's inside, to fit the soup's drop: inner radius at each height (inward-facing points nearest the axis per band).
V = np.array([v.co[:] for v in objs["scp348"].data.vertices]); N = np.array([v.normal[:] for v in objs["scp348"].data.vertices])
r = np.hypot(V[:, 0], V[:, 1]); inward = (V[:, 0] * N[:, 0] + V[:, 1] * N[:, 1]) < 0
for z in np.arange(0, V[:, 2].max() + 0.005, 0.01):
    m = inward & (np.abs(V[:, 2] - z) < 0.005)
    if m.any(): print("inner z %.3f  r %.3f" % (z, r[m].max()))
S = np.array([v.co[:] for v in objs["scp348_soup"].data.vertices])
print("soup z %.3f..%.3f  r %.3f" % (S[:, 2].min(), S[:, 2].max(), np.hypot(S[:, 0], S[:, 1]).max()))

if PREV:
    os.makedirs(PREV, exist_ok=True)
    def preview_mat(name, rough):
        pm = bpy.data.materials.new(name); pm.use_nodes = True
        Nd = pm.node_tree.nodes; b = Nd.get("Principled BSDF"); L = pm.node_tree.links
        uvn = Nd.new("ShaderNodeUVMap"); uvn.uv_map = "src"
        ta = Nd.new("ShaderNodeTexImage"); ta.image = bpy.data.images.load(os.path.join(OUT, name + "_albedo.png")); L.new(uvn.outputs["UV"], ta.inputs["Vector"])
        tn = Nd.new("ShaderNodeTexImage"); tn.image = bpy.data.images.load(os.path.join(OUT, name + "_normal.png")); L.new(uvn.outputs["UV"], tn.inputs["Vector"])
        tn.image.colorspace_settings.name = "Non-Color"
        nm = Nd.new("ShaderNodeNormalMap"); nm.uv_map = "src"
        L.new(ta.outputs["Color"], b.inputs["Base Color"]); L.new(tn.outputs["Color"], nm.inputs["Color"]); L.new(nm.outputs["Normal"], b.inputs["Normal"])
        b.inputs["Roughness"].default_value = rough
        return pm
    objs["scp348"].data.materials.append(preview_mat("scp348", 0.75))
    objs["scp348_soup"].data.materials.append(preview_mat("scp348_soup", 0.5))
    bpy.ops.mesh.primitive_plane_add(size=4); fl = bpy.context.active_object
    fm = bpy.data.materials.new("floor"); fm.use_nodes = True
    fm.node_tree.nodes.get("Principled BSDF").inputs["Base Color"].default_value = (0.25, 0.25, 0.27, 1); fl.data.materials.append(fm)
    bpy.ops.object.light_add(type="AREA", location=(0.5, 0.6, 0.8)); Lt = bpy.context.active_object
    Lt.data.energy = 60; Lt.data.size = 0.6; Lt.rotation_euler = (Vector((0, 0, 0.05)) - Lt.location).to_track_quat("-Z", "Y").to_euler()
    bpy.ops.object.light_add(type="POINT", location=(-0.5, 0.3, 0.4)); bpy.context.active_object.data.energy = 12
    sc.world = bpy.data.worlds.new("w"); sc.world.color = (0.1, 0.1, 0.11)
    sc.view_settings.view_transform = "Standard"
    sc.render.engine = "CYCLES"; sc.cycles.device = "CPU"; sc.cycles.samples = 48
    bpy.ops.object.camera_add(); cam = bpy.context.active_object; sc.camera = cam
    sc.render.resolution_x, sc.render.resolution_y = 700, 600
    for i, (loc, show_soup) in enumerate((((0.3, 0.45, 0.35), True), ((0.25, -0.4, 0.15), True), ((0.2, 0.3, 0.4), False))):
        objs["scp348_soup"].hide_render = not show_soup
        cam.location = loc; cam.data.lens = 50
        cam.rotation_euler = (Vector((0, 0, 0.05)) - Vector(loc)).to_track_quat("-Z", "Y").to_euler()
        sc.render.filepath = os.path.join(PREV, f"scp348_{i}.png")
        bpy.ops.render.render(write_still=True)
