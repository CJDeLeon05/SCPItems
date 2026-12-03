"""SCP-1056's scale: Scales "ТЮМЕНЬ" USSR by Gonya (https://sketchfab.com/3d-models/scales-ussr-9c60332ace274bd290fbc2bb3e64f992),
CC BY 4.0. Changes: rescaled, the dial's see-through glass left out (the game draws it solid), textures reduced.

blender --background --factory-startup --python blender_1056.py -- <scene.gltf> <out dir>
Writes scp1056.mesh/_albedo/_normal. Game: metres, y up; Blender here: z up."""
import bpy, math, os, struct, sys
import numpy as np
from mathutils import Vector

argv = sys.argv[sys.argv.index("--") + 1:]
SRC, OUT = argv[:2]
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import gltf_skinned

WIDTH = 0.30          # pan to pan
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

p = next(q for q in gltf_skinned.load(SRC) if "initialShadingGroup" in q["tex"])   # the body, not the dial glass
V = to_blender(p["P"]); lo, hi = V.min(0), V.max(0)
V = (V - np.array([(lo[0] + hi[0]) / 2, (lo[1] + hi[1]) / 2, lo[2]])) * (WIDTH / max(hi[0] - lo[0], hi[1] - lo[1]))
ob = make_obj("scp1056", V, p["I"], p["UV"])
shrink(p["tex"], "scp1056_albedo", 1024); shrink(p["ntex"], "scp1056_normal", 1024, True)
export(ob, "scp1056")
