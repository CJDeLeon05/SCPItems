"""SCP-999 in Blender: a slumped, lumpy orange slime blob, with fine wet ripples and bubbles baked into a normal map.
Run headless:  blender --background --factory-startup --python blender_999.py -- <out dir> [preview dir]
Writes scp999.mesh (the mod's mesh format: Unity space, y up), scp999_albedo.png and scp999_normal.png, and
optional preview renders. The low mesh keeps about 2,000 vertices: the mod jiggles it on the CPU every frame."""
import bpy, bmesh, math, os, random, struct, sys
from mathutils import Vector, noise

argv = sys.argv[sys.argv.index("--") + 1:] if "--" in sys.argv else []
OUT = argv[0] if argv else "."
PREV = argv[1] if len(argv) > 1 else None
SIZE = (0.30, 0.19)          # width, height in metres (like the old blob)
TEX = 1024
random.seed(999)

# ---------------------------------------------------------------- the shape
LUMPS = []
for i in range(9):           # soft lumps round the sides, so it bulges rather than peaks
    a, z = i * math.tau / 9 + random.uniform(-0.3, 0.3), random.uniform(-0.15, 0.55)
    r = math.sqrt(max(0.0, 1 - z * z))
    LUMPS.append((Vector((r * math.cos(a), r * math.sin(a), z)), random.uniform(0.05, 0.12), random.uniform(0.12, 0.25)))
LUMPS.append((Vector((0.3, -0.25, 0.75)).normalized(), 0.1, 0.18))   # a gentle rise, off centre

def smooth(t): t = min(1.0, max(0.0, t)); return t * t * (3 - 2 * t)

def base(d):
    """Unit direction -> point on the slumped blob (before scaling)."""
    r = 1.0
    for c, amp, w in LUMPS: r += amp * math.exp(-(1 - d.dot(c)) / w)
    r += 0.04 * noise.noise(d * 2.3)
    p = d * r
    # Slump: the underside flattens and the bottom bulges outwards like settling jelly.
    if p.z < 0: p.z *= 0.2
    else: p.z = p.z * (0.85 - 0.15 * p.z)              # a rounder, sagging top
    spread = 1 + 0.25 * (1 - smooth((p.z + 0.15) / 0.8))
    p.x *= spread; p.y *= spread
    return p

def fine(p, n):
    """Small wet detail for the high mesh only: ripples and a few bubbles under the skin."""
    rip = 0.006 * noise.noise(p * 8.0) + 0.0025 * noise.noise(p * 20.0)
    cell = noise.voronoi(p * 7.0)
    dist = cell[0][0]
    bub = 0.012 * max(0.0, 1 - dist / 0.09) ** 2
    return p + n * (rip + bub)

def make(name, seg, rings, detail):
    me = bpy.data.meshes.new(name)
    bm = bmesh.new()
    # An icosphere: no poles, so no pinched star where the rows of a UV sphere meet.
    bmesh.ops.create_icosphere(bm, subdivisions=seg, radius=1.0)
    for v in bm.verts: v.co = base(v.co.normalized())
    if detail:
        bm.normal_update()
        for v in bm.verts: v.co = fine(v.co, v.normal)
    bm.to_mesh(me); bm.free()
    for p in me.polygons: p.use_smooth = True
    ob = bpy.data.objects.new(name, me)
    bpy.context.scene.collection.objects.link(ob)
    return ob

for o in list(bpy.data.objects): bpy.data.objects.remove(o)
low = make("SCP-999", 5, 0, False)       # 2,562 verts before UV seams
high = make("SCP-999 high", 8, 0, True)  # about 160,000: only for baking

# Scale both to size, resting on the floor.
def fit(ob, k, dz):
    for v in ob.data.vertices: v.co = Vector((v.co.x * k[0], v.co.y * k[0], v.co.z * k[1] + dz))
xs = [v.co.x for v in low.data.vertices] + [v.co.y for v in low.data.vertices]; zs = [v.co.z for v in low.data.vertices]
k = (SIZE[0] / (max(xs) - min(xs)), SIZE[1] / (max(zs) - min(zs)))
dz = -min(zs) * k[1]
fit(low, k, dz); fit(high, k, dz)

# UVs for the low mesh.
bpy.context.view_layer.objects.active = low
for o in bpy.data.objects: o.select_set(o == low)
bpy.ops.object.mode_set(mode="EDIT"); bpy.ops.mesh.select_all(action="SELECT")
bpy.ops.uv.smart_project(angle_limit=math.radians(70), island_margin=0.01)
bpy.ops.object.mode_set(mode="OBJECT")

# ---------------------------------------------------------------- colour (procedural, then baked)
def slime_material(name, img=None):
    m = bpy.data.materials.new(name); m.use_nodes = True
    nt = m.node_tree; N = nt.nodes; Lk = nt.links
    bsdf = N.get("Principled BSDF")
    tc = N.new("ShaderNodeTexCoord")
    sep = N.new("ShaderNodeSeparateXYZ"); Lk.new(tc.outputs["Object"], sep.inputs[0])
    nz = N.new("ShaderNodeTexNoise"); nz.inputs["Scale"].default_value = 18.0; nz.inputs["Detail"].default_value = 6.0
    Lk.new(tc.outputs["Object"], nz.inputs["Vector"])
    ramp = N.new("ShaderNodeValToRGB")
    ramp.color_ramp.elements[0].position = 0.3; ramp.color_ramp.elements[0].color = (0.75, 0.09, 0.0, 1)
    ramp.color_ramp.elements[1].position = 0.75; ramp.color_ramp.elements[1].color = (1.0, 0.25, 0.01, 1)
    Lk.new(nz.outputs["Fac"], ramp.inputs["Fac"])
    # Deeper orange low down, glowing paler near the top.
    hgt = N.new("ShaderNodeMapRange"); hgt.inputs["From Min"].default_value = 0.0; hgt.inputs["From Max"].default_value = SIZE[1]
    Lk.new(sep.outputs["Z"], hgt.inputs["Value"])
    mix = N.new("ShaderNodeMix"); mix.data_type = "RGBA"; mix.blend_type = "MULTIPLY"
    Lk.new(hgt.outputs["Result"], mix.inputs["Factor"])
    Lk.new(ramp.outputs["Color"], mix.inputs[6])          # the orange...
    mix.inputs[7].default_value = (0.8, 0.5, 0.35, 1)       # ...darkened towards the bottom
    hgt2 = N.new("ShaderNodeMath"); hgt2.operation = "SUBTRACT"; hgt2.inputs[0].default_value = 1.0
    Lk.new(hgt.outputs["Result"], hgt2.inputs[1])
    Lk.new(hgt2.outputs[0], mix.inputs["Factor"])
    # Little pale bubbles.
    vor = N.new("ShaderNodeTexVoronoi"); vor.inputs["Scale"].default_value = 30.0
    Lk.new(tc.outputs["Object"], vor.inputs["Vector"])
    bub = N.new("ShaderNodeMapRange"); bub.inputs["From Min"].default_value = 0.08; bub.inputs["From Max"].default_value = 0.0
    Lk.new(vor.outputs["Distance"], bub.inputs["Value"])
    mix2 = N.new("ShaderNodeMix"); mix2.data_type = "RGBA"
    Lk.new(bub.outputs["Result"], mix2.inputs["Factor"])
    Lk.new(mix.outputs[2], mix2.inputs[6])
    mix2.inputs[7].default_value = (1.0, 0.5, 0.08, 1)
    Lk.new(mix2.outputs[2], bsdf.inputs["Base Color"])
    bsdf.inputs["Roughness"].default_value = 0.25
    if img is not None:
        t = N.new("ShaderNodeTexImage"); t.image = img; N.active = t
    return m

albedo = bpy.data.images.new("scp999_albedo", TEX, TEX, alpha=False)
normal = bpy.data.images.new("scp999_normal", TEX, TEX, alpha=False, float_buffer=False)
normal.colorspace_settings.name = "Non-Color"
mat_low = slime_material("slime low", albedo)
low.data.materials.append(mat_low)
high.data.materials.append(slime_material("slime high"))

sc = bpy.context.scene
sc.render.engine = "CYCLES"
sc.cycles.device = "CPU"
sc.cycles.samples = 16
bk = sc.render.bake

def select_bake(selected_to_active):
    for o in bpy.data.objects: o.select_set(o == low or (selected_to_active and o == high))
    bpy.context.view_layer.objects.active = low

def target(img):
    for n in mat_low.node_tree.nodes:
        if n.type == "TEX_IMAGE": n.image = img; mat_low.node_tree.nodes.active = n

# Colour: from the low mesh's own procedural material.
target(albedo); select_bake(False)
bk.use_pass_direct = False; bk.use_pass_indirect = False; bk.use_pass_color = True
bk.margin = 8
bpy.ops.object.bake(type="DIFFUSE", pass_filter={"COLOR"}, use_selected_to_active=False, margin=8)
# Normals: the high mesh's ripples and bubbles onto the low one.
target(normal); select_bake(True)
bpy.ops.object.bake(type="NORMAL", use_selected_to_active=True, cage_extrusion=0.02, max_ray_distance=0.05, margin=8)

for img in (albedo, normal):
    img.filepath_raw = os.path.join(OUT, img.name + ".png"); img.file_format = "PNG"; img.save()

# ---------------------------------------------------------------- export (Unity: y up, flipped winding)
me = low.data
me.calc_loop_triangles()
uvl = me.uv_layers.active.data
verts, index, keymap = [], [], {}
for tri in me.loop_triangles:
    ids = []
    for li, vi in zip(tri.loops, tri.vertices):
        co = me.vertices[vi].co; n = me.vertices[vi].normal; uv = uvl[li].uv
        key = (vi, round(uv.x, 5), round(uv.y, 5))
        if key not in keymap:
            keymap[key] = len(verts)
            verts.append(((co.x, co.z, co.y), (n.x, n.z, n.y), (uv.x, uv.y)))
        ids.append(keymap[key])
    index += [ids[0], ids[2], ids[1]]          # swapping y and z mirrors the mesh: reverse the winding
with open(os.path.join(OUT, "scp999.mesh"), "wb") as fh:
    fh.write(struct.pack("<ii", len(verts), len(index)))
    for k in range(3):
        for v in verts: fh.write(struct.pack("<3f" if k < 2 else "<2f", *v[k]))
    fh.write(struct.pack("<%di" % len(index), *index))
print("SCP-999:", len(verts), "verts,", len(index) // 3, "tris")

# ---------------------------------------------------------------- previews
if PREV:
    os.makedirs(PREV, exist_ok=True)
    high.hide_render = True
    m = bpy.data.materials.new("preview"); m.use_nodes = True
    N = m.node_tree.nodes; b = N.get("Principled BSDF")
    ta = N.new("ShaderNodeTexImage"); ta.image = albedo
    tn = N.new("ShaderNodeTexImage"); tn.image = normal
    nm = N.new("ShaderNodeNormalMap")
    m.node_tree.links.new(ta.outputs["Color"], b.inputs["Base Color"])
    m.node_tree.links.new(tn.outputs["Color"], nm.inputs["Color"])
    m.node_tree.links.new(nm.outputs["Normal"], b.inputs["Normal"])
    b.inputs["Roughness"].default_value = 0.22
    low.data.materials[0] = m
    bpy.ops.mesh.primitive_plane_add(size=3)
    floor = bpy.context.active_object
    fm = bpy.data.materials.new("floor"); fm.use_nodes = True
    fm.node_tree.nodes.get("Principled BSDF").inputs["Base Color"].default_value = (0.3, 0.3, 0.32, 1)
    floor.data.materials.append(fm)
    bpy.ops.object.light_add(type="AREA", location=(0.6, -0.6, 1.0)); L = bpy.context.active_object
    L.data.energy = 40; L.data.size = 0.8; L.rotation_euler = (math.radians(40), 0, math.radians(45))
    bpy.ops.object.light_add(type="POINT", location=(-0.6, 0.5, 0.4)); bpy.context.active_object.data.energy = 15
    sc.world = bpy.data.worlds.new("w"); sc.world.color = (0.05, 0.05, 0.06)
    bpy.ops.object.camera_add(); cam = bpy.context.active_object; sc.camera = cam
    sc.render.resolution_x, sc.render.resolution_y = 640, 480
    sc.cycles.samples = 64
    sc.view_settings.view_transform = "Standard"   # show the colours as they are (AgX washes orange out to pink)
    for i, (az, el) in enumerate(((-35, 22), (140, 15), (60, 55))):
        a, e = math.radians(az), math.radians(el); d = 0.75
        cam.location = (d * math.cos(e) * math.sin(a), -d * math.cos(e) * math.cos(a), 0.09 + d * math.sin(e))
        direction = Vector((0, 0, 0.08)) - cam.location
        cam.rotation_euler = direction.to_track_quat("-Z", "Y").to_euler()
        sc.render.filepath = os.path.join(PREV, f"scp999_{i}.png")
        bpy.ops.render.render(write_still=True)
