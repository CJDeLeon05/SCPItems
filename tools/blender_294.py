"""SCP-294 in Blender: a coffee vending machine with a QWERTY keyboard, a display and a real cup alcove.
Run headless:  blender --background --factory-startup --python blender_294.py -- <out dir> [preview dir]
Writes scp294.mesh (the mod's format: Unity space, y up, front +z), scp294_albedo.png, scp294_normal.png.

The layout matches the plugin's colliders and pour stream exactly (game metres, y up, front +z):
built at x -0.4..0.4, y 0..1.6, z -0.3..0.3; alcove x -0.04..0.28, y 0.47..0.77, z 0.1..0.3;
drip tray centred (0.12, 0.4725, 0.27), 0.34 square, so the model's bounds still reach z 0.44; nozzle opening at
(0.12, 0.692, 0.19).

Blender works z up; the export swaps y and z, which also converts right-handed to left-handed, so nothing ends up mirrored. Everything here is placed in game
coordinates through G() so the layout comes out right, and text reads the same as in Blender."""
import bpy, bmesh, math, os, struct, sys
from mathutils import Vector

argv = sys.argv[sys.argv.index("--") + 1:] if "--" in sys.argv else []
OUT = argv[0] if argv else "."
PREV = argv[1] if len(argv) > 1 else None
TEX = 2048
U = 1.4      # exported 1.4x: about 1.12 m wide, 2.24 m tall, so it still fits REPO's narrowest doors (about 1.34 x 2.77 m) upright

def G(x, y, z): return Vector((x, z, y))          # game (x, y up, z front) -> Blender (x, y front, z up)
def GS(sx, sy, sz): return Vector((sx, sz, sy))

for o in list(bpy.data.objects): bpy.data.objects.remove(o)

# ---------------------------------------------------------------- materials (sRGB colours in, linear inside)
def lin(c): return tuple(((v / 255) / 12.92 if v / 255 <= 0.04045 else ((v / 255 + 0.055) / 1.055) ** 2.4) for v in c)

MATS = {}
def mat(name, rgb, rough=0.5, metal=0.0, bump=0.0, bump_scale=300.0, emit=None):
    if name in MATS: return MATS[name]
    m = bpy.data.materials.new(name); m.use_nodes = True
    N = m.node_tree.nodes; L = m.node_tree.links; b = N.get("Principled BSDF")
    b.inputs["Base Color"].default_value = lin(rgb) + (1,)
    b.inputs["Roughness"].default_value = rough; b.inputs["Metallic"].default_value = metal
    if emit:
        b.inputs["Emission Color"].default_value = lin(emit) + (1,); b.inputs["Emission Strength"].default_value = 1.0
    if bump > 0:
        nz = N.new("ShaderNodeTexNoise"); nz.inputs["Scale"].default_value = bump_scale; nz.inputs["Detail"].default_value = 4
        bp = N.new("ShaderNodeBump"); bp.inputs["Strength"].default_value = bump; bp.inputs["Distance"].default_value = 0.0005
        L.new(nz.outputs["Fac"], bp.inputs["Height"]); L.new(bp.outputs["Normal"], b.inputs["Normal"])
    MATS[name] = m
    return m

PAINT = mat("paint", (214, 203, 176), 0.45, bump=0.08, bump_scale=900)      # cream enamel paint, a faint orange peel
PANEL = mat("panel", (58, 60, 66), 0.4, 0.6, bump=0.05, bump_scale=1500)    # dark brushed panel
STEEL = mat("steel", (170, 172, 176), 0.3, 1.0, bump=0.04, bump_scale=2000)
LINING = mat("lining", (42, 42, 46), 0.35, 0.8)
KEYS = mat("keys", (232, 228, 214), 0.35)
INK = mat("ink", (28, 28, 30), 0.6)
SCREEN = mat("screen", (128, 168, 112), 0.15)                             # old pale-green LCD
GLOW = mat("glow", (24, 44, 26), 0.3)                                    # dark LCD segments
RED = mat("red", (160, 38, 32), 0.4)
WHITE = mat("white", (240, 236, 226), 0.5)
BLACK = mat("black", (22, 22, 24), 0.7)
VOID = mat("void", (8, 8, 9), 0.9)

# ---------------------------------------------------------------- building blocks
def box(name, c, s, m, bevel=0.004, seg=2):
    bpy.ops.mesh.primitive_cube_add(size=1, location=G(*c))
    o = bpy.context.active_object; o.name = name; o.scale = GS(*s)
    bpy.ops.object.transform_apply(scale=True)
    o.data.materials.append(m)
    if bevel > 0:
        md = o.modifiers.new("bevel", "BEVEL"); md.width = bevel; md.segments = seg; md.limit_method = "ANGLE"
    return o

def cyl(name, c, r1, r2, h, m, axis="y", seg=32, bevel=0.0):
    bpy.ops.mesh.primitive_cone_add(vertices=seg, radius1=r1, radius2=r2, depth=h, location=G(*c))
    o = bpy.context.active_object; o.name = name
    if axis == "z": o.rotation_euler = (math.radians(-90), 0, 0)       # along game z (out of the front)
    bpy.ops.object.transform_apply(rotation=True)
    o.data.materials.append(m)
    if bevel > 0:
        md = o.modifiers.new("bevel", "BEVEL"); md.width = bevel; md.segments = 2; md.limit_method = "ANGLE"
    for p in o.data.polygons: p.use_smooth = True
    return o

def cut(target, cutter, mat_inside=None):
    """Boolean difference; the new faces take mat_inside."""
    if mat_inside is not None and mat_inside.name not in [m.name for m in cutter.data.materials]:
        cutter.data.materials.append(mat_inside)
    md = target.modifiers.new("cut", "BOOLEAN"); md.operation = "DIFFERENCE"; md.object = cutter; md.solver = "EXACT"
    md.material_mode = "TRANSFER"
    target.modifiers.move(len(target.modifiers) - 1, 0)     # cut first, then bevel
    cutter.hide_render = True; cutter.hide_set(True)
    return md

def text(name, s, c, size, m, align="CENTER", depth=0.0006):
    """Flat text on the front (facing game +z); it reads the same in game."""
    bpy.ops.object.text_add(location=G(*c))
    o = bpy.context.active_object; o.name = name
    o.data.body = s; o.data.size = size; o.data.extrude = depth
    o.data.align_x = align; o.data.align_y = "CENTER"
    o.rotation_euler = (math.radians(90), 0, math.radians(180))      # stand it up, facing Blender +y (game front)
    # Not mirrored: the y/z swap also turns Blender's right-handed space into Unity's left-handed one, so text reads the same in game.
    o.data.materials.append(m)
    return o

parts, decals = [], []

# Body: one cabinet with the alcove cut out of it, cream paint, bevelled edges.
body = box("body", (0, 0.8, 0), (0.8, 1.6, 0.6), PAINT, bevel=0.012, seg=3)
alc = box("alcove cutter", (0.12, 0.62, 0.25), (0.32, 0.3, 0.32), LINING, bevel=0)
cut(body, alc, LINING)
parts.append(body)
# Kick plate and a top cap.
parts.append(box("plinth", (0, 0.03, 0.005), (0.76, 0.06, 0.6), BLACK, bevel=0.004))
parts.append(box("top cap", (0, 1.585, 0), (0.8, 0.03, 0.6), PANEL, bevel=0.006))
# Alcove: a steel frame round the opening, the drip tray with a slotted grate, and the spout.
for c, s in (((0.12, 0.783, 0.302), (0.36, 0.024, 0.012)), ((-0.052, 0.62, 0.302), (0.016, 0.33, 0.012)), ((0.292, 0.62, 0.302), (0.016, 0.33, 0.012))):
    parts.append(box("alcove frame", c, s, STEEL, bevel=0.003))
tray = box("drip tray", (0.12, 0.4725, 0.27), (0.34, 0.025, 0.34), STEEL, bevel=0.004)
for i in range(7):
    slot = box("slot cutter", (0.12, 0.485, 0.135 + i * 0.045), (0.28, 0.02, 0.012), VOID, bevel=0)
    cut(tray, slot, VOID)
parts.append(tray)
parts.append(box("spout mount", (0.12, 0.75, 0.19), (0.08, 0.035, 0.08), STEEL, bevel=0.006))
parts.append(cyl("nozzle", (0.12, 0.7125, 0.19), 0.009, 0.013, 0.04, STEEL, seg=24, bevel=0.0015))
parts.append(cyl("nozzle hole", (0.12, 0.6915, 0.19), 0.006, 0.006, 0.002, VOID, seg=16))

# Control panel: a dark inset plate on the upper front.
parts.append(box("panel", (-0.07, 1.2, 0.305), (0.48, 0.42, 0.012), PANEL, bevel=0.006))
# Display: an inset dark-green screen with a glowing prompt.
parts.append(box("screen bezel", (-0.12, 1.355, 0.313), (0.32, 0.085, 0.006), BLACK, bevel=0.003))
parts.append(box("screen", (-0.12, 1.355, 0.3165), (0.3, 0.068, 0.002), SCREEN, bevel=0))
decals.append(text("prompt", "ENTER YOUR DRINK", (-0.12, 1.355, 0.3178), 0.022, GLOW))
# Keyboard: number row, QWERTY rows and a space bar, white keys with black letters.
rows = ["1234567890", "QWERTYUIOP", "ASDFGHJKL", "ZXCVBNM"]
pitch, key = 0.029, 0.024
for r, letters in enumerate(rows):
    y = 1.27 - r * 0.031
    x0 = -0.12 - (len(letters) - 1) * pitch / 2 - r * 0.006      # game +x is the viewer's left: rows run from +x, stagger to -x
    for i, ch in enumerate(reversed(letters)):
        x = x0 + i * pitch
        parts.append(box("key", (x, y, 0.316), (key, key, 0.01), KEYS, bevel=0.003))
        decals.append(text("key " + ch, ch, (x, y, 0.3214), 0.014, INK))
parts.append(box("space", (-0.12, 1.27 - 4 * 0.031, 0.316), (0.16, key, 0.01), KEYS, bevel=0.003))
# Coin slot and the cup-size buttons on the right.
parts.append(box("coin plate", (0.24, 1.25, 0.31), (0.09, 0.16, 0.012), STEEL, bevel=0.004))
parts.append(box("coin slot", (0.24, 1.29, 0.3165), (0.008, 0.045, 0.004), VOID, bevel=0.001))
parts.append(box("coin return", (0.24, 1.205, 0.3165), (0.05, 0.03, 0.004), BLACK, bevel=0.002))
decals.append(text("price", "50c", (0.24, 1.33, 0.3166), 0.018, INK))
# Header: a red band with the number.
parts.append(box("header", (0, 1.49, 0.303), (0.72, 0.1, 0.008), RED, bevel=0.004))
decals.append(text("title", "SCP-294", (0, 1.49, 0.3075), 0.06, WHITE))
# Lower front: a service door outline and a vent.
parts.append(box("door seam", (0, 0.25, 0.3005), (0.7, 0.004, 0.002), BLACK, bevel=0))
for i in range(5):
    parts.append(box("vent", (0, 0.11 + i * 0.022, 0.3012), (0.36, 0.008, 0.003), BLACK, bevel=0.001))
decals.append(text("warning", "HOT DRINKS", (-0.2, 0.62, 0.301), 0.022, INK))

# ---------------------------------------------------------------- turn everything into meshes, join
def realise(objs):
    bpy.ops.object.select_all(action="DESELECT")
    for o in objs: o.hide_set(False); o.select_set(True)
    bpy.context.view_layer.objects.active = objs[0]
    bpy.ops.object.convert(target="MESH")
    return bpy.context.selected_objects

def join(objs, name):
    bpy.ops.object.select_all(action="DESELECT")
    for o in objs: o.select_set(True)
    bpy.context.view_layer.objects.active = objs[0]
    bpy.ops.object.join()
    o = bpy.context.active_object; o.name = name
    return o

parts = realise(parts)
decals = realise(decals)
cutters = [o for o in bpy.data.objects if "cutter" in o.name]
for o in cutters: bpy.data.objects.remove(o)
final = join(parts, "SCP-294")
for p in final.data.polygons: p.use_smooth = False
# High: the final mesh plus the text, only for baking.
high = final.copy(); high.data = final.data.copy(); high.name = "SCP-294 high"
bpy.context.scene.collection.objects.link(high)
high = join([high] + decals, "SCP-294 high")

# UVs on the final mesh.
bpy.ops.object.select_all(action="DESELECT"); final.select_set(True); bpy.context.view_layer.objects.active = final
bpy.ops.object.mode_set(mode="EDIT"); bpy.ops.mesh.select_all(action="SELECT")
bpy.ops.uv.smart_project(angle_limit=math.radians(60), island_margin=0.004)
bpy.ops.object.mode_set(mode="OBJECT")
# Texel density: the front's small print (keys, screen, labels) gets most of the texture; the plain sides,
# back, top and the inside of the alcove get far less.  Shrink those islands, then repack keeping relative sizes.
import bmesh as _bm
bm = _bm.new(); bm.from_mesh(final.data); uvk = bm.loops.layers.uv.active
from collections import defaultdict
def busy(f):
    c = f.calc_center_median(); n = f.normal          # Blender coords: y = game front, z = up
    return n.y > 0.5 and c.y > 0.295 and 1.0 < c.z < 1.56
islands = []                                         # flood faces that share UVs
seen = set()
for f in bm.faces:
    if f.index in seen: continue
    stack = [f]; isl = []; seen.add(f.index)
    while stack:
        g = stack.pop(); isl.append(g)
        for l in g.loops:
            for l2 in l.vert.link_loops:
                h = l2.face
                if h.index in seen: continue
                if (l2[uvk].uv - l[uvk].uv).length < 1e-6: seen.add(h.index); stack.append(h)
    islands.append(isl)
for isl in islands:
    k = 1.0 if any(busy(f) for f in isl) else 0.3
    if k == 1.0: continue
    cs = [l[uvk].uv.copy() for f in isl for l in f.loops]
    c = sum(cs, cs[0] * 0) / len(cs)
    done = set()
    for f in isl:
        for l in f.loops:
            l[uvk].uv = c + (l[uvk].uv - c) * k
bm.to_mesh(final.data); bm.free()
bpy.ops.object.mode_set(mode="EDIT"); bpy.ops.mesh.select_all(action="SELECT")
bpy.ops.uv.pack_islands(rotate=True, scale=True, margin=0.002)
bpy.ops.object.mode_set(mode="OBJECT")

# ---------------------------------------------------------------- bake
sc = bpy.context.scene
sc.render.engine = "CYCLES"; sc.cycles.device = "CPU"; sc.cycles.samples = 16
albedo = bpy.data.images.new("scp294_albedo", TEX, TEX)
normal = bpy.data.images.new("scp294_normal", TEX, TEX); normal.colorspace_settings.name = "Non-Color"
ao = bpy.data.images.new("scp294_ao", TEX, TEX); ao.colorspace_settings.name = "Non-Color"

def target(img):
    for m in final.data.materials:
        N = m.node_tree.nodes
        t = N.get("bake target") or N.new("ShaderNodeTexImage")
        t.name = "bake target"; t.image = img; N.active = t

# The final mesh shares its materials with the high one; give it its own copies so the bake targets don't leak.
for i, m in enumerate(final.data.materials): final.data.materials[i] = m.copy()

def bake(kind, img, from_high, **kw):
    target(img)
    bpy.ops.object.select_all(action="DESELECT")
    final.select_set(True)
    if from_high: high.select_set(True)
    bpy.context.view_layer.objects.active = final
    bpy.ops.object.bake(type=kind, use_selected_to_active=from_high, cage_extrusion=0.004, max_ray_distance=0.012, margin=6, **kw)

bake("DIFFUSE", albedo, True, pass_filter={"COLOR"})
bake("NORMAL", normal, True)
sc.cycles.samples = 64
bake("AO", ao, False)

# Darken the albedo a little in creases (AO), then save.
import numpy as np
A = np.array(albedo.pixels[:]).reshape(-1, 4); O = np.array(ao.pixels[:]).reshape(-1, 4)
A[:, :3] *= (0.55 + 0.45 * O[:, :1])
albedo.pixels[:] = A.ravel().tolist()
for img in (albedo, normal):
    img.filepath_raw = os.path.join(OUT, img.name + ".png"); img.file_format = "PNG"; img.save()

# ---------------------------------------------------------------- export (y and z swapped, winding reversed)
me = final.data
me.calc_loop_triangles()
uvl = me.uv_layers.active.data
verts, index, keymap = [], [], {}
for tri in me.loop_triangles:
    ids = []
    n = tri.normal
    for li, vi in zip(tri.loops, tri.vertices):
        co = me.vertices[vi].co; uv = uvl[li].uv
        key = (vi, round(uv.x, 5), round(uv.y, 5), round(n.x, 3), round(n.y, 3), round(n.z, 3))   # flat shading
        if key not in keymap:
            keymap[key] = len(verts); verts.append(((co.x * U, co.z * U, co.y * U), (n.x, n.z, n.y), (uv.x, uv.y)))
        ids.append(keymap[key])
    index += [ids[0], ids[2], ids[1]]
with open(os.path.join(OUT, "scp294.mesh"), "wb") as fh:
    fh.write(struct.pack("<ii", len(verts), len(index)))
    for k in range(3):
        for v in verts: fh.write(struct.pack("<3f" if k < 2 else "<2f", *v[k]))
    fh.write(struct.pack("<%di" % len(index), *index))
P = np.array([v[0] for v in verts])
print("SCP-294:", len(verts), "verts,", len(index) // 3, "tris; bounds", P.min(0).round(3), P.max(0).round(3))

# ---------------------------------------------------------------- previews (what the game shows)
if PREV:
    os.makedirs(PREV, exist_ok=True)
    high.hide_render = True
    pm = bpy.data.materials.new("preview"); pm.use_nodes = True
    N = pm.node_tree.nodes; b = N.get("Principled BSDF")
    ta = N.new("ShaderNodeTexImage"); ta.image = albedo
    tn = N.new("ShaderNodeTexImage"); tn.image = normal
    nm = N.new("ShaderNodeNormalMap")
    pm.node_tree.links.new(ta.outputs["Color"], b.inputs["Base Color"])
    pm.node_tree.links.new(tn.outputs["Color"], nm.inputs["Color"]); pm.node_tree.links.new(nm.outputs["Normal"], b.inputs["Normal"])
    b.inputs["Roughness"].default_value = 0.45
    final.data.materials.clear(); final.data.materials.append(pm)
    bpy.ops.mesh.primitive_plane_add(size=6); fl = bpy.context.active_object
    fm = bpy.data.materials.new("floor"); fm.use_nodes = True
    fm.node_tree.nodes.get("Principled BSDF").inputs["Base Color"].default_value = (0.25, 0.25, 0.27, 1); fl.data.materials.append(fm)
    bpy.ops.object.light_add(type="AREA", location=(1.2, 2.0, 2.4)); Lt = bpy.context.active_object
    Lt.data.energy = 300; Lt.data.size = 1.5; Lt.rotation_euler = (math.radians(-40), math.radians(20), math.radians(150))
    bpy.ops.object.light_add(type="POINT", location=(-1.2, 1.5, 1.0)); bpy.context.active_object.data.energy = 60
    sc.world = bpy.data.worlds.new("w"); sc.world.color = (0.08, 0.08, 0.09)
    sc.view_settings.view_transform = "Standard"
    bpy.ops.object.camera_add(); cam = bpy.context.active_object; sc.camera = cam
    sc.render.resolution_x, sc.render.resolution_y = 600, 800
    sc.cycles.samples = 48
    shots = (((0.9, 2.6, 1.3), (0, 0, 0.8), 35), ((-1.3, 2.2, 1.0), (0, 0, 0.75), 35), ((-0.12, 0.75, 1.25), (-0.1, 0.3, 1.25), 50))
    for i, (loc, look, lens) in enumerate(shots):
        cam.location = loc; cam.data.lens = lens
        cam.rotation_euler = (Vector(look) - Vector(loc)).to_track_quat("-Z", "Y").to_euler()
        sc.render.filepath = os.path.join(PREV, f"scp294_{i}.png")
        bpy.ops.render.render(write_still=True)
