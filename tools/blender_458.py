"""SCP-458's box and the slices it gives.
Box: "Pizza Box Blank" by Scott VanArsdale (https://sketchfab.com/3d-models/pizza-box-blank-d589d532b2f64855be79403cfa0bf373),
CC BY 4.0. Slice: "Plain Pizza Slice" by inciprocal (https://sketchfab.com/3d-models/plain-pizza-slice-486238438ec64c3cb64d607a30d1a9e6),
CC BY 4.0. Changes: rescaled and turned, textures reduced.

blender --background --factory-startup --python blender_458.py -- <box scene.gltf> <slice scene.gltf> <out dir> [preview dir]
Writes scp458_box and scp458_slice (.mesh, _albedo.png, _normal.png). Game: metres, y up; Blender here: z up, y = game front.
The slice lies flat with its tip toward -z (game) and the crust toward +z."""
import bpy, math, os, struct, sys
import numpy as np
from mathutils import Vector

argv = sys.argv[sys.argv.index("--") + 1:]
BOX, SLICE, OUT = argv[:3]
PREV = argv[3] if len(argv) > 3 else None
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import gltf_skinned

BOX_WIDTH = 0.42      # a large pizza box
SLICE_LENGTH = 0.2    # tip to crust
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

def seat(V, k):
    """Scale by k, centre on x/y, base on the floor."""
    V = V * k; lo, hi = V.min(0), V.max(0)
    return V - np.array([(lo[0] + hi[0]) / 2, (lo[1] + hi[1]) / 2, lo[2]])

objs = {}
# ---- the box
b = gltf_skinned.load(BOX)[0]
V = to_blender(b["P"]); lo, hi = V.min(0), V.max(0)
V = seat(V, BOX_WIDTH / max(hi[0] - lo[0], hi[1] - lo[1]))
objs["scp458_box"] = make_obj("scp458_box", V, b["I"], b["UV"])
shrink(b["tex"], "scp458_box_albedo", 1024); shrink(b["ntex"], "scp458_box_normal", 1024, True)

# ---- the slice (its colour map sits in the spec/gloss extension, so it's found by name)
s = gltf_skinned.load(SLICE)[0]
V = to_blender(s["P"])
V = np.c_[-V[:, 1], V[:, 0], V[:, 2]]                         # tip (-x in the file) round to -y, crust to +y
lo, hi = V.min(0), V.max(0)
V = seat(V, SLICE_LENGTH / (hi[1] - lo[1]))
objs["scp458_slice"] = make_obj("scp458_slice", V, s["I"], s["UV"])
tdir = os.path.join(os.path.dirname(SLICE), "textures")
shrink(os.path.join(tdir, "fd_pizza4Cheese_diffuse.jpeg"), "scp458_slice_albedo", 512)
shrink(s["ntex"], "scp458_slice_normal", 512, True)

for name, o in objs.items(): export(o, name)

if PREV:
    os.makedirs(PREV, exist_ok=True)
    def preview_mat(name, rough):
        pm = bpy.data.materials.new(name); pm.use_nodes = True
        Nd = pm.node_tree.nodes; bs = Nd.get("Principled BSDF"); L = pm.node_tree.links
        uvn = Nd.new("ShaderNodeUVMap"); uvn.uv_map = "src"
        ta = Nd.new("ShaderNodeTexImage"); ta.image = bpy.data.images.load(os.path.join(OUT, name + "_albedo.png")); L.new(uvn.outputs["UV"], ta.inputs["Vector"])
        tn = Nd.new("ShaderNodeTexImage"); tn.image = bpy.data.images.load(os.path.join(OUT, name + "_normal.png")); L.new(uvn.outputs["UV"], tn.inputs["Vector"])
        tn.image.colorspace_settings.name = "Non-Color"
        nm = Nd.new("ShaderNodeNormalMap"); nm.uv_map = "src"
        L.new(ta.outputs["Color"], bs.inputs["Base Color"]); L.new(tn.outputs["Color"], nm.inputs["Color"]); L.new(nm.outputs["Normal"], bs.inputs["Normal"])
        bs.inputs["Roughness"].default_value = rough
        return pm
    objs["scp458_box"].data.materials.append(preview_mat("scp458_box", 0.85))
    objs["scp458_slice"].data.materials.append(preview_mat("scp458_slice", 0.5))
    objs["scp458_slice"].location = (0.38, 0.05, 0)
    bpy.ops.mesh.primitive_plane_add(size=4); fl = bpy.context.active_object
    fm = bpy.data.materials.new("floor"); fm.use_nodes = True
    fm.node_tree.nodes.get("Principled BSDF").inputs["Base Color"].default_value = (0.25, 0.25, 0.27, 1); fl.data.materials.append(fm)
    bpy.ops.object.light_add(type="AREA", location=(0.6, 0.8, 1.0)); Lt = bpy.context.active_object
    Lt.data.energy = 90; Lt.data.size = 0.8; Lt.rotation_euler = (Vector((0.15, 0, 0)) - Lt.location).to_track_quat("-Z", "Y").to_euler()
    bpy.ops.object.light_add(type="POINT", location=(-0.6, 0.4, 0.5)); bpy.context.active_object.data.energy = 15
    sc.world = bpy.data.worlds.new("w"); sc.world.color = (0.1, 0.1, 0.11)
    sc.view_settings.view_transform = "Standard"
    sc.render.engine = "CYCLES"; sc.cycles.device = "CPU"; sc.cycles.samples = 48
    bpy.ops.object.camera_add(); cam = bpy.context.active_object; sc.camera = cam
    sc.render.resolution_x, sc.render.resolution_y = 800, 560
    for i, (loc, look, lens) in enumerate((((0.6, 0.9, 0.7), (0.15, 0, 0.02), 40), ((0.55, 0.3, 0.2), (0.38, 0.05, 0.01), 70))):
        cam.location = loc; cam.data.lens = lens
        cam.rotation_euler = (Vector(look) - Vector(loc)).to_track_quat("-Z", "Y").to_euler()
        sc.render.filepath = os.path.join(PREV, f"scp458_{i}.png")
        bpy.ops.render.render(write_still=True)
