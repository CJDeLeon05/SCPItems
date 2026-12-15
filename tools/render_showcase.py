"""Showcase pictures for the README: every item with a model, on an SL-style display (a containment plinth, a glass
case for the small things, a low striped platform for the big machines), rendered from the game's own .mesh files.

blender -b -P render_showcase.py -- <assets dir> <out dir> [only id,id,...]

Game meshes are metres, y up, left-handed. Export from Blender swapped y/z and reversed the winding, so the way back is
game (x, y, z) -> Blender (x, z, y) with the winding reversed again. The game's front (+z) faces Blender's +y.
"""
import bpy, bmesh, math, os, struct, sys
from mathutils import Vector, Euler, Matrix

argv = sys.argv[sys.argv.index("--") + 1:]
ASSETS, OUT = argv[0], argv[1]
ONLY = set(argv[2].split(",")) if len(argv) > 2 else None
os.makedirs(OUT, exist_ok=True)

def read_layout(name):
    p = os.path.join(ASSETS, name)
    return [l.split() for l in open(p).read().splitlines() if l.strip()] if os.path.exists(p) else []

# id, label, mode, parts. A part is a name or (name, game offset, euler deg, scale).
# mode: "small" (close up on a cushion), "case" (plinth + glass case), "open" (plinth only), "weapon" (a low stand the gun fills, side-on), "floor" (platform, real size)
TOMATOES = [("scp504_tomato", (float(f[0]), float(f[1]), float(f[2])), ((i * 37) % 24 - 12, i * 47, (i * 53) % 24 - 12), float(f[3]) / 0.037)
            for i, f in enumerate(read_layout("scp504_layout.txt"))]
SQ = (0.72, 1.3, 1.0)       # SCP-914 is squeezed narrower and taller in game
SMALL = {}   # how big the close-ups are, where not the usual 0.28 m
ITEMS = [
    # shop
    ("microhid", "MICRO H.I.D.", "weapon", ["microhid_teslas", "microhid_mecha", "microhid_body"], (0, 0, 90)),
    ("x3", "3-X PARTICLE DISRUPTOR", "weapon", ["x3_back", "x3_front", "x3_parts"], (0, 0, 90)),
    ("jailbird", "JAILBIRD", "weapon", ["jailbird"], (0, 90, 0)),
    ("a7", "A7", "weapon", ["a7"], (0, 0, 90)),
    ("com45", "COM-45", "weapon", ["com45"], (0, 0, 90)),
    ("scp018", "SCP-018", "case", ["scp018"], (0, 0, 0)),
    ("scp207", "SCP-207", "case", ["scp207"], (0, 0, 0)),
    ("scp500", "SCP-500", "case", ["scp500"], (0, 0, 0)),
    ("scp268", "SCP-268", "case", ["scp268"], (0, 0, 0)),
    ("scp178", "SCP-178", "case", ["scp178"], (0, 0, 0)),
    ("scp1499", "SCP-1499", "case", ["scp1499"], (0, 0, 0)),
    ("scp1056", "SCP-1056", "open", ["scp1056"], (0, 0, 0)),
    ("scp1025", "SCP-1025", "case", ["scp1025"], (0, 0, 0)),
    ("scp1576", "SCP-1576", "open", ["scp1576_body", "scp1576_belt"], (0, 0, 0)),
    ("scp1853", "SCP-1853", "case", ["scp1853_body", "scp1853_glass", "scp1853_liquid"], (0, 0, 0)),
    ("scp662", "SCP-662", "case", ["scp662"], (0, 0, 0)),
    ("scp244b", "SCP-244-B", "case", ["scp244b_jar", "scp244b_orn"], (0, 0, 0)),
    # loot
    ("scp019", "SCP-019", "open", ["scp019"], (0, 0, 0)),
    ("scp063", "SCP-063", "small", ["scp063"], (0, 0, 0)),
    ("scp079", "SCP-079", "open", ["scp079s_crt", "scp079s_face"], (0, 0, 0)),
    ("scp079l", "SCP-079", "floor", [("scp079l_main", (0, 0, 0), (0, 0, 0), 1.4), ("scp079l_crt", (0, 0, 0), (0, 0, 0), 1.4), ("scp079l_face", (0, 0, 0), (0, 0, 0), 1.4)], (0, 0, 0)),
    ("scp131", "SCP-131", "open", [("scp131a_body", (0.17, 0, 0), (0, -15, 0), 1), ("scp131_eye", (0.17, 0, 0), (0, -15, 0), 1),
                                   ("scp131b_body", (-0.17, 0, 0), (0, 15, 0), 1), ("scp131_eye", (-0.17, 0, 0), (0, 15, 0), 1)], (0, 0, 0)),
    ("scp1162", "SCP-1162", "floor", [("scp1162", (0, 0, 0), (0, 0, 0), 1.35)], (0, 0, 0)),
    ("scp2176", "SCP-2176", "case", ["scp2176_base", "scp2176_glass"], (0, 0, 0)),
    ("scp2295", "SCP-2295", "case", ["scp2295"], (0, 0, 0)),
    ("scp244a", "SCP-244-A", "open", ["scp244a_jar", "scp244a_orn"], (0, 0, 0)),
    ("scp294", "SCP-294", "floor", ["scp294"], (0, 0, 0)),
    ("scp330", "SCP-330", "open", ["scp330_bowl", "scp330_candy"], (0, 0, 0)),   # scp330_candy is SL's whole pile, made to sit in the bowl as it is
    ("scp348", "SCP-348", "case", ["scp348", "scp348_soup"], (0, 0, 0)),
    ("scp427", "SCP-427", "small", ["scp427"], (0, 0, 0)),
    ("scp458", "SCP-458", "open", ["scp458_box", ("scp458_slice", (0.0, 0.0, 0.0), (0, 0, 0), 1)], (0, 0, 0)),
    ("scp504", "SCP-504", "open", ["scp504"] + TOMATOES, (0, 0, 0)),
    ("scp066", "SCP-066", "open", ["scp066"], (0, 0, 0)),
    ("scp012", "SCP-012", "open", ["scp012"], (0, 0, 0)),
    ("scp035", "SCP-035", "case", ["scp035"], (0, 0, 0)),
    ("scp148", "SCP-148", "case", ["scp148"], (0, 0, 0)),
    ("scp513", "SCP-513", "case", ["scp513"], (0, 0, 0)),
    ("scp529", "SCP-529", "open", ["scp529_body", "scp529_legL", "scp529_legR"], (0, 0, 0)),
    ("scp789j", "SCP-789-J", "open", ["scp789j"], (0, 0, 0)),
    ("scp714", "SCP-714", "ring", ["scp714"], (0, 0, 0)),
    ("scp914", "SCP-914", "floor", [(p, (0, 0, 0), (0, 0, 0), SQ) for p in ("scp914_12", "scp914_10", "scp914_11", "scp914_14", "scp914_15", "scp914_2")]
        + [("scp914_button", (-0.0126 * 0.72, 0.6342 * 1.3, 0.5093), (0, 0, 0), 2.0)], (0, 0, 0)),
    ("scp999", "SCP-999", "open", ["scp999"], (0, 0, 0)),
    ("scp3788", "SCP-3788", "weapon", ["scp3788"], (0, 0, 90)),
    ("scp871", "SCP-871", "case", ["scp871"], (0, 0, 0)),
    ("scp142", "SCP-142", "floor", ["scp142_stand", "scp142_body", "scp142_reel0", "scp142_reel1", "scp142_reel2", "scp142_lever"], (0, 0, 0)),
]

# ---------------------------------------------------------------- loading
def load_mesh(name):
    b = open(os.path.join(ASSETS, name + ".mesh"), "rb").read()
    nv, ni = struct.unpack("<ii", b[:8]); o = 8
    P = struct.unpack(f"<{nv*3}f", b[o:o + nv * 12]); o += nv * 12
    N = struct.unpack(f"<{nv*3}f", b[o:o + nv * 12]); o += nv * 12
    UV = struct.unpack(f"<{nv*2}f", b[o:o + nv * 8]); o += nv * 8
    I = struct.unpack(f"<{ni}i", b[o:o + ni * 4])
    verts = [(P[3*i], P[3*i+2], P[3*i+1]) for i in range(nv)]
    faces = [(I[3*t], I[3*t+2], I[3*t+1]) for t in range(ni // 3)]
    me = bpy.data.meshes.new(name)
    me.from_pydata(verts, [], faces)
    uvl = me.uv_layers.new(name="UV")
    for poly in me.polygons:
        for li in poly.loop_indices:
            vi = me.loops[li].vertex_index
            uvl.data[li].uv = (UV[2*vi], UV[2*vi+1])
    me.normals_split_custom_set_from_vertices([(N[3*i], N[3*i+2], N[3*i+1]) for i in range(nv)])
    me.validate(); me.update()
    # vertices no face uses (left over from conversions) would throw the bounds off
    bm = bmesh.new(); bm.from_mesh(me)
    loose = [v for v in bm.verts if not v.link_faces]
    if loose: bmesh.ops.delete(bm, geom=loose, context="VERTS"); bm.to_mesh(me)
    bm.free(); me.update()
    return me

def tex(path, closest=False, data=False):
    img = bpy.data.images.load(path, check_existing=True)
    if data: img.colorspace_settings.name = "Non-Color"
    return img, closest

mats = {}
def part_material(part):
    if part in mats: return mats[part]
    m = bpy.data.materials.new(part); m.use_nodes = True
    nt = m.node_tree; bsdf = nt.nodes["Principled BSDF"]
    alb = os.path.join(ASSETS, part + "_albedo.png")
    nrm = os.path.join(ASSETS, part + "_normal.png")
    emi = os.path.join(ASSETS, part + "_emission.png")
    palette = not os.path.exists(nrm)
    if os.path.exists(alb):
        t = nt.nodes.new("ShaderNodeTexImage"); t.image = bpy.data.images.load(alb, check_existing=True)
        if palette: t.interpolation = "Closest"
        nt.links.new(t.outputs["Color"], bsdf.inputs["Base Color"])
        if part.endswith("_face"):
            nt.links.new(t.outputs["Color"], bsdf.inputs["Emission Color"]); bsdf.inputs["Emission Strength"].default_value = 2.5
    if os.path.exists(nrm):
        t = nt.nodes.new("ShaderNodeTexImage"); t.image = bpy.data.images.load(nrm, check_existing=True)
        t.image.colorspace_settings.name = "Non-Color"
        nm = nt.nodes.new("ShaderNodeNormalMap"); nm.inputs["Strength"].default_value = 0.8
        nt.links.new(t.outputs["Color"], nm.inputs["Color"]); nt.links.new(nm.outputs["Normal"], bsdf.inputs["Normal"])
    if os.path.exists(emi):
        t = nt.nodes.new("ShaderNodeTexImage"); t.image = bpy.data.images.load(emi, check_existing=True)
        nt.links.new(t.outputs["Color"], bsdf.inputs["Emission Color"]); bsdf.inputs["Emission Strength"].default_value = 3.0
    bsdf.inputs["Roughness"].default_value = 0.55
    if "glass" in part:
        bsdf.inputs["Transmission Weight"].default_value = 1.0
        bsdf.inputs["Roughness"].default_value = 0.05
        bsdf.inputs["Alpha"].default_value = 0.35
    mats[part] = m
    return m

def flat(name, rgba, rough=0.5, metal=0.0, alpha=1.0, transmission=0.0, emit=0.0):
    m = bpy.data.materials.new(name); m.use_nodes = True
    b = m.node_tree.nodes["Principled BSDF"]
    b.inputs["Base Color"].default_value = rgba
    b.inputs["Roughness"].default_value = rough; b.inputs["Metallic"].default_value = metal
    b.inputs["Alpha"].default_value = alpha; b.inputs["Transmission Weight"].default_value = transmission
    if emit: b.inputs["Emission Color"].default_value = rgba; b.inputs["Emission Strength"].default_value = emit
    return m

def grimy(name, c1, c2, scale=5.0, rough=(0.45, 0.8), metal=0.0, bump=0.25, stripes=None):
    """Worn, dirty surfaces: two colours mixed by noise (or planks/stripes), patchy shine and a little bump."""
    m = bpy.data.materials.new(name); m.use_nodes = True
    nt = m.node_tree; b = nt.nodes["Principled BSDF"]
    tc = nt.nodes.new("ShaderNodeTexCoord")
    n = nt.nodes.new("ShaderNodeTexNoise"); n.inputs["Scale"].default_value = scale; n.inputs["Detail"].default_value = 8.0
    nt.links.new(tc.outputs["Object"], n.inputs["Vector"])
    fac = n.outputs["Fac"]
    if stripes:
        w = nt.nodes.new("ShaderNodeTexWave"); w.wave_type = "BANDS"; w.bands_direction = stripes[0]
        w.inputs["Scale"].default_value = stripes[1]; w.inputs["Distortion"].default_value = stripes[2]
        nt.links.new(tc.outputs["Object"], w.inputs["Vector"])
        mx = nt.nodes.new("ShaderNodeMath"); mx.operation = "MULTIPLY"
        nt.links.new(w.outputs["Fac"], mx.inputs[0]); nt.links.new(n.outputs["Fac"], mx.inputs[1])
        ad = nt.nodes.new("ShaderNodeMath"); ad.operation = "MULTIPLY_ADD"; ad.inputs[1].default_value = 1.4; ad.inputs[2].default_value = 0.1
        nt.links.new(mx.outputs[0], ad.inputs[0]); fac = ad.outputs[0]
    mix = nt.nodes.new("ShaderNodeMix"); mix.data_type = "RGBA"
    mix.inputs["A"].default_value = c1; mix.inputs["B"].default_value = c2
    nt.links.new(fac, mix.inputs["Factor"]); nt.links.new(mix.outputs["Result"], b.inputs["Base Color"])
    mr = nt.nodes.new("ShaderNodeMapRange"); mr.inputs["To Min"].default_value = rough[0]; mr.inputs["To Max"].default_value = rough[1]
    nt.links.new(n.outputs["Fac"], mr.inputs["Value"]); nt.links.new(mr.outputs["Result"], b.inputs["Roughness"])
    b.inputs["Metallic"].default_value = metal
    if bump:
        bp = nt.nodes.new("ShaderNodeBump"); bp.inputs["Strength"].default_value = bump; bp.inputs["Distance"].default_value = 0.01
        nt.links.new(fac, bp.inputs["Height"]); nt.links.new(bp.outputs["Normal"], b.inputs["Normal"])
    return m

def hazard_material():
    m = bpy.data.materials.new("hazard"); m.use_nodes = True
    nt = m.node_tree; b = nt.nodes["Principled BSDF"]
    tc = nt.nodes.new("ShaderNodeTexCoord"); sep = nt.nodes.new("ShaderNodeSeparateXYZ")
    add = nt.nodes.new("ShaderNodeMath"); add.operation = "ADD"
    sc = nt.nodes.new("ShaderNodeMath"); sc.operation = "MULTIPLY"; sc.inputs[1].default_value = 14.0
    fr = nt.nodes.new("ShaderNodeMath"); fr.operation = "FRACT"
    gt = nt.nodes.new("ShaderNodeMath"); gt.operation = "GREATER_THAN"; gt.inputs[1].default_value = 0.5
    mix = nt.nodes.new("ShaderNodeMix"); mix.data_type = "RGBA"
    mix.inputs["A"].default_value = (0.02, 0.02, 0.02, 1); mix.inputs["B"].default_value = (0.85, 0.62, 0.05, 1)
    nt.links.new(tc.outputs["Object"], sep.inputs[0])
    nt.links.new(sep.outputs["X"], add.inputs[0]); nt.links.new(sep.outputs["Z"], add.inputs[1])
    s2 = nt.nodes.new("ShaderNodeMath"); s2.operation = "ADD"
    nt.links.new(add.outputs[0], s2.inputs[0]); nt.links.new(sep.outputs["Y"], s2.inputs[1])
    nt.links.new(s2.outputs[0], sc.inputs[0]); nt.links.new(sc.outputs[0], fr.inputs[0]); nt.links.new(fr.outputs[0], gt.inputs[0])
    nt.links.new(gt.outputs[0], mix.inputs["Factor"])
    # scuffed: darkened in patches
    nz = nt.nodes.new("ShaderNodeTexNoise"); nz.inputs["Scale"].default_value = 18.0; nz.inputs["Detail"].default_value = 6.0
    nt.links.new(tc.outputs["Object"], nz.inputs["Vector"])
    mul = nt.nodes.new("ShaderNodeMix"); mul.data_type = "RGBA"; mul.blend_type = "MULTIPLY"; mul.inputs["Factor"].default_value = 0.75
    nt.links.new(mix.outputs["Result"], mul.inputs["A"]); nt.links.new(nz.outputs["Color"], mul.inputs["B"])
    nt.links.new(mul.outputs["Result"], b.inputs["Base Color"])
    b.inputs["Roughness"].default_value = 0.7
    return m

# ---------------------------------------------------------------- scene
def reset():
    bpy.ops.wm.read_factory_settings(use_empty=True)
    mats.clear()
    sc = bpy.context.scene
    sc.render.engine = "CYCLES"
    sc.cycles.samples = 160; sc.cycles.use_denoising = True
    try:
        prefs = bpy.context.preferences.addons["cycles"].preferences
        prefs.compute_device_type = "OPTIX"; prefs.get_devices()
        for d in prefs.devices: d.use = True
        sc.cycles.device = "GPU"
    except Exception as e: print("cycles on cpu:", e)
    sc.render.resolution_x = sc.render.resolution_y = 720
    sc.render.film_transparent = False
    try: sc.view_settings.view_transform = "AgX"
    except TypeError: sc.view_settings.view_transform = "Filmic"
    try: sc.eevee.taa_render_samples = 64
    except AttributeError: pass
    for k in ("use_raytracing", "use_shadows"):
        if hasattr(sc.eevee, k): setattr(sc.eevee, k, True)
    w = bpy.data.worlds.new("w"); sc.world = w; w.use_nodes = True
    w.node_tree.nodes["Background"].inputs["Color"].default_value = (0.004, 0.005, 0.007, 1)
    w.node_tree.nodes["Background"].inputs["Strength"].default_value = 1.0

def box(name, size, loc, mat, bevel=0.0):
    bpy.ops.mesh.primitive_cube_add(size=1, location=loc)
    o = bpy.context.object; o.name = name; o.scale = size
    bpy.ops.object.transform_apply(scale=True)
    if bevel:
        mod = o.modifiers.new("b", "BEVEL"); mod.width = bevel; mod.segments = 3
    o.data.materials.append(mat)
    for p in o.data.polygons: p.use_smooth = False
    return o

def label(text, loc, size, mat, rot=(math.radians(90), 0, math.radians(180))):
    bpy.ops.object.text_add(location=loc, rotation=rot)
    t = bpy.context.object; t.data.body = text; t.data.size = size
    t.data.align_x = "CENTER"; t.data.align_y = "CENTER"; t.data.extrude = 0.001
    font = "C:/Windows/Fonts/bahnschrift.ttf"
    if os.path.exists(font): t.data.font = bpy.data.fonts.load(font, check_existing=True)
    t.data.materials.append(mat)
    return t

def room(width, floor_z=0.0):
    """A REPO-ish manor room: worn plank floor, striped wallpaper over a dark wood dado, hazy air."""
    planks = grimy("planks", (0.05, 0.028, 0.014, 1), (0.13, 0.075, 0.035, 1), scale=3.0, rough=(0.35, 0.7), bump=0.3, stripes=("X", 7.0, 1.5))
    paper = grimy("wallpaper", (0.035, 0.055, 0.045, 1), (0.075, 0.1, 0.07, 1), scale=2.0, rough=(0.7, 0.9), bump=0.08, stripes=("X", 22.0, 0.3))
    dado = grimy("dado", (0.03, 0.017, 0.01, 1), (0.08, 0.045, 0.022, 1), scale=4.0, rough=(0.3, 0.6), bump=0.2, stripes=("Z", 2.0, 4.0))
    back = -max(1.4, width * 1.0)
    box("floor", (30, 30, 0.1), (0, 0, floor_z - 0.05), planks)
    box("wall", (30, 0.1, 12), (0, back, 6), paper)
    box("dado", (30, 0.14, 1.0), (0, back + 0.05, 0.5), dado)
    box("rail", (30, 0.18, 0.05), (0, back + 0.06, 1.02), dado, 0.01)
    box("wallL", (0.1, 30, 12), (-max(2.2, width * 1.6), 0, 6), paper)
    box("dadoL", (0.14, 30, 1.0), (-max(2.2, width * 1.6) + 0.05, 0, 0.5), dado)
    w = bpy.context.scene.world
    vol = w.node_tree.nodes.new("ShaderNodeVolumePrincipled")
    vol.inputs["Density"].default_value = 0.012; vol.inputs["Anisotropy"].default_value = 0.4
    w.node_tree.links.new(vol.outputs["Volume"], w.node_tree.nodes["World Output"].inputs["Volume"])

def lights(target, size):
    def area(name, loc, energy, s, color=(1, 1, 1)):
        d = bpy.data.lights.new(name, "AREA"); d.energy = energy; d.size = s; d.color = color
        o = bpy.data.objects.new(name, d); bpy.context.collection.objects.link(o); o.location = loc
        dirv = (Vector(target) - Vector(loc)).normalized()
        o.rotation_euler = dirv.to_track_quat("-Z", "Y").to_euler()
    k = max(size, 0.6)
    # REPO's rooms: dark, one warm hanging lamp, cold light from somewhere else, a flashlight-ish kick from the front
    hang = target[2] + 1.5 * k
    lamp = Vector((target[0] + 0.25 * k, target[1] - 0.15 * k, hang))
    d = bpy.data.lights.new("lamp", "SPOT"); d.energy = (700 if size < 1 else 380) * k * k; d.spot_size = math.radians(70); d.spot_blend = 0.8
    d.color = (1.0, 0.62, 0.3); d.shadow_soft_size = 0.05
    o = bpy.data.objects.new("lamp", d); bpy.context.collection.objects.link(o); o.location = lamp
    bpy.ops.mesh.primitive_cone_add(radius1=0.16 * k, radius2=0.04 * k, depth=0.14 * k, location=lamp + Vector((0, 0, 0.06 * k)))
    bpy.context.object.data.materials.append(grimy("shade", (0.05, 0.06, 0.04, 1), (0.1, 0.1, 0.07, 1), metal=0.6))
    bpy.ops.mesh.primitive_uv_sphere_add(radius=0.03 * k, location=lamp + Vector((0, 0, 0.01 * k)))
    bpy.context.object.data.materials.append(flat("bulb", (1.0, 0.7, 0.4, 1), emit=25.0))
    bpy.ops.mesh.primitive_cylinder_add(radius=0.004, depth=3.0, location=lamp + Vector((0, 0, 1.6 * k)))
    bpy.context.object.data.materials.append(flat("cord", (0.02, 0.02, 0.02, 1)))
    area("cold", (target[0] - 2.4 * k, target[1] + 0.6 * k, target[2] + 1.0 * k), 120 * k * k, 1.2 * k, (0.35, 0.55, 1.0))
    area("front", (target[0] + 0.8 * k, target[1] + 2.4 * k, target[2] + 0.3 * k), (110 if size < 1 else 30) * k * k, 0.4 * k, (1.0, 0.95, 0.85))

def dial_914(root):
    """SCP-914's dial as the game builds it: a brass plate with the settings, a dark knob, its pointer at 1:1."""
    cx, cy, z = -0.0122 * 0.72, 0.7733 * 1.3, 0.53          # game coords, the knob's centre
    m = bpy.data.materials.new("dial"); m.use_nodes = True
    nt = m.node_tree; b = nt.nodes["Principled BSDF"]
    t = nt.nodes.new("ShaderNodeTexImage"); t.image = bpy.data.images.load(os.path.join(ASSETS, "scp914_dial_albedo.png"), check_existing=True)
    nt.links.new(t.outputs["Color"], b.inputs["Base Color"]); b.inputs["Metallic"].default_value = 0.6; b.inputs["Roughness"].default_value = 0.4
    w, h = 0.48, 0.36
    me = bpy.data.meshes.new("plate")
    gy = cy + 0.06; gz = z + 0.002
    # Blender (x, y=game z, z=game y); seen from +y the viewer's right is -x, so u runs toward -x
    me.from_pydata([(cx + w/2, gz, gy - h/2), (cx - w/2, gz, gy - h/2), (cx - w/2, gz, gy + h/2), (cx + w/2, gz, gy + h/2)], [], [(0, 1, 2, 3)])
    uv = me.uv_layers.new()
    for i, c in enumerate([(0, 0), (1, 0), (1, 1), (0, 1)]): uv.data[i].uv = c
    me.materials.append(m)
    o = bpy.data.objects.new("plate", me); bpy.context.collection.objects.link(o); o.parent = root
    knob = flat("knob", (0.13, 0.11, 0.09, 1), rough=0.4, metal=0.3)
    bpy.ops.mesh.primitive_cylinder_add(radius=0.075, depth=0.025, location=(cx, z + 0.028, cy), rotation=(math.radians(90), 0, 0))
    c = bpy.context.object; c.data.materials.append(knob); c.parent = root
    bpy.ops.mesh.primitive_cube_add(size=1, location=(cx, z + 0.045, cy + 0.04))
    p = bpy.context.object; p.scale = (0.02, 0.012, 0.08); p.data.materials.append(flat("ptr", (0.92, 0.88, 0.75, 1), rough=0.5)); p.parent = root
    return [o, c, p]

def build_item(parts, rot):
    objs = []
    for p in parts:
        if isinstance(p, str): name, off, eul, s = p, (0, 0, 0), (0, 0, 0), 1.0
        else: name, off, eul, s = p
        me = load_mesh(name); o = bpy.data.objects.new(name, me); bpy.context.collection.objects.link(o)
        me.materials.append(part_material(name))
        # game euler (x, y, z) degrees about game axes -> Blender: game y is Blender z, game z is Blender y (mirrored handedness)
        o.rotation_mode = "YXZ"
        o.rotation_euler = (math.radians(-eul[0]), math.radians(-eul[2]), math.radians(-eul[1]))
        sv = s if isinstance(s, tuple) else (s, s, s)
        o.location = (off[0], off[2], off[1]); o.scale = (sv[0], sv[2], sv[1])
        objs.append(o)
    root = bpy.data.objects.new("item", None); bpy.context.collection.objects.link(root)
    for o in objs: o.parent = root
    root.rotation_euler = tuple(math.radians(a) for a in rot)
    bpy.context.view_layer.update()
    return root, objs

def bounds(objs):
    lo = Vector((1e9,) * 3); hi = Vector((-1e9,) * 3)
    for o in objs:
        pts = [v.co for v in o.data.vertices] if o.type == "MESH" else [Vector(c) for c in o.bound_box]
        for c in pts:
            w = o.matrix_world @ c
            lo = Vector(map(min, lo, w)); hi = Vector(map(max, hi, w))
    return lo, hi

def frame(lo, hi, yaw=28, pitch=16, fov=32, margin=1.12):
    centre = (lo + hi) / 2; size = (hi - lo)
    cam_d = bpy.data.cameras.new("cam"); cam_d.lens_unit = "FOV"; cam_d.angle = math.radians(fov)
    cam = bpy.data.objects.new("cam", cam_d); bpy.context.collection.objects.link(cam)
    bpy.context.scene.camera = cam
    d = Vector((math.sin(math.radians(yaw)) * math.cos(math.radians(pitch)), math.cos(math.radians(yaw)) * math.cos(math.radians(pitch)), math.sin(math.radians(pitch))))
    r = size.length / 2 * margin
    dist = r / math.sin(math.radians(fov) / 2)
    cam.location = centre + d * dist
    cam.rotation_euler = (-d).to_track_quat("-Z", "Y").to_euler()
    cam_d.clip_end = 200
    return centre

def ring_shot(root, objs, metal, dark, white, signtxt, velvet):
    """A ring at its real size (under 3 cm): stood in an open ring box on the plinth with a paper tag, shot up close."""
    H = 1.0
    box("plinth", (0.4, 0.4, H - 0.06), (0, 0, (H - 0.06) / 2), metal, 0.01)
    box("top", (0.44, 0.44, 0.04), (0, 0, H - 0.02), dark, 0.006)
    leather = grimy("leather", (0.035, 0.012, 0.014, 1), (0.07, 0.025, 0.028, 1), scale=60.0, rough=(0.35, 0.6), bump=0.05)
    bw, bh = 0.06, 0.032
    box("ringbox", (bw, bw, bh), (0, 0, H + bh / 2), leather, 0.004)
    bpy.ops.mesh.primitive_cube_add(size=1, location=(0, 0.002, H + bh + 0.002))
    c = bpy.context.object; c.scale = (bw - 0.008, bw - 0.012, 0.012); bpy.ops.object.transform_apply(scale=True)
    mod = c.modifiers.new("b", "BEVEL"); mod.width = 0.005; mod.segments = 5
    c.data.materials.append(velvet); bpy.ops.object.shade_smooth()
    cushion_top = H + bh + 0.008
    box("slit", (0.032, 0.0035, 0.004), (0, 0.002, cushion_top - 0.0015), flat("slit", (0.01, 0.0, 0.0, 1), rough=0.9))
    # the lid, opened back past upright, velvet on its inside
    lid = box("lid", (bw, 0.012, bw), (0, 0, 0), leather, 0.004)
    pad = box("lidpad", (bw - 0.008, 0.002, bw - 0.008), (0, 0.007, 0), velvet)
    hinge = bpy.data.objects.new("hinge", None); bpy.context.collection.objects.link(hinge)
    hinge.location = (0, -bw / 2, H + bh)
    for o in (lid, pad): o.parent = hinge; o.location.z += bw / 2; o.location.y += 0.006
    hinge.rotation_euler = (math.radians(-12), 0, 0)
    # the ring, upright in the slit, its lower part sunk into the cushion
    bpy.context.view_layer.update(); lo, hi = bounds(objs)
    root.location += Vector((-(lo.x + hi.x) / 2, 0.002 - (lo.y + hi.y) / 2, cushion_top - 0.007 - lo.z))
    bpy.context.view_layer.update(); lo, hi = bounds(objs)
    # a paper tag on a string, lying beside the box
    ang = math.radians(-18)
    # (Blender +x is the viewer's left here, so the tag goes at -x to sit on the right, and the text turns to face the camera)
    tag = box("tag", (0.05, 0.024, 0.0008), (0, 0, 0), white, 0.0003)        # (box() bakes its location in, so place it after)
    tag.location = (-0.066, 0.034, H + 0.0004); tag.rotation_euler = (0, 0, ang)
    t = label("SCP-714", (0, 0, 0), 0.0135, signtxt, rot=(0, 0, math.pi)); t.data.extrude = 0.0001
    t.parent = tag; t.location = (0, 0, 0.0006)
    room(1.0)
    ctr = (lo + hi) / 2
    target = frame(Vector((-0.1, -0.045, H)), Vector((0.035, 0.05, H + 0.07)), yaw=22, pitch=32, fov=30, margin=0.92)
    cam = bpy.context.scene.camera
    focus = bpy.data.objects.new("focus", None); bpy.context.collection.objects.link(focus); focus.location = ctr
    cam.data.dof.use_dof = True; cam.data.dof.focus_object = focus; cam.data.dof.aperture_fstop = 6.0
    lights(target, 0.6)

def render(item):
    iid, text, mode, parts, rot = item
    reset()
    root, objs = build_item(parts, rot)
    if iid == "scp914": objs += dial_914(root); bpy.context.view_layer.update()
    lo, hi = bounds(objs)
    size = hi - lo
    metal = grimy("metal", (0.045, 0.047, 0.05, 1), (0.11, 0.085, 0.06, 1), scale=6.0, rough=(0.3, 0.75), metal=0.75, bump=0.15)
    dark = grimy("dark", (0.025, 0.025, 0.028, 1), (0.07, 0.055, 0.04, 1), scale=9.0, rough=(0.35, 0.7), metal=0.6, bump=0.1)
    white = grimy("paper", (0.26, 0.24, 0.2, 1), (0.4, 0.38, 0.32, 1), scale=12.0, rough=(0.7, 0.9), bump=0.05)
    signtxt = flat("sign", (0.02, 0.02, 0.02, 1), rough=0.6)
    velvet = grimy("velvet", (0.12, 0.012, 0.015, 1), (0.25, 0.03, 0.035, 1), scale=25.0, rough=(0.85, 1.0), bump=0.1)
    hz = hazard_material()
    if mode == "floor":
        # real size, on a low striped platform
        root.location -= Vector(((lo.x + hi.x) / 2, (lo.y + hi.y) / 2, lo.z - 0.08))
        bpy.context.view_layer.update(); lo, hi = bounds(objs); size = hi - lo
        w, d = size.x + 0.5, size.y + 0.5
        box("deck", (w, d, 0.08), (0, 0, 0.04), dark, 0.005)
        box("stripeF", (w, 0.12, 0.081), (0, d / 2 - 0.06, 0.04), hz)
        sw = min(1.3, w * 0.55)
        sign = box("sign", (sw, 0.02, 0.34), (0, d / 2 + 0.25, 0.25), white, 0.004)
        box("post", (0.04, 0.04, 0.1), (0, d / 2 + 0.24, 0.05), dark)
        label(text, (0, d / 2 + 0.262, 0.25), min(0.2, sw / max(6, len(text)) * 1.6), signtxt)
        room(max(w, d))
        bpy.context.view_layer.update()
        lo2, hi2 = bounds(objs + [sign]); lo2.z = min(lo2.z, 0.0)
        target = frame(lo2, hi2, yaw=28, pitch=12, margin=1.0)
        lights(target, max(size.x, size.y, size.z))
    elif mode == "ring":
        ring_shot(root, objs, metal, dark, white, signtxt, velvet)
    else:
        m = max(size.x, size.y, size.z)
        if mode == "weapon": k = 0.62 / m                                          # the gun is the picture
        elif mode == "small": k = SMALL.get(iid, 0.28) / m                                         # a close look at something tiny
        elif mode == "case": k = min(0.3 / m, max(1.5, 0.12 / m))
        else: k = min(0.45 / m, max(1.5, 0.2 / m))
        root.scale = (k, k, k); bpy.context.view_layer.update()
        lo, hi = bounds(objs); size = hi - lo
        H = 1.0                                     # plinth height
        if mode == "weapon": px, pw = size.x + 0.06, max(0.26, size.y + 0.1)       # a stand no bigger than the gun
        elif mode == "small": px = pw = max(0.3, size.x + 0.1, size.y + 0.1) if iid not in SMALL else 0.26
        else: pw = px = max(0.3, size.x + 0.1, size.y + 0.1)
        box("plinth", (px, pw, H - 0.06), (0, 0, (H - 0.06) / 2), metal, 0.01)
        box("plinth_base", (px + 0.06, pw + 0.06, 0.06), (0, 0, 0.03), dark, 0.005)
        box("band", (px + 0.004, pw + 0.004, 0.06), (0, 0, 0.16), hz)
        box("top", (px + 0.04, pw + 0.04, 0.04), (0, 0, H - 0.04), dark, 0.006)
        # the name plate: big enough to read once the picture is shrunk and blocky
        lines = text.split("\n") if "\n" in text else ([text] if len(text) <= 12 else text.rsplit(" ", 1))
        longest = max(len(l) for l in lines)
        sw = min(max(px * 0.92, 0.3), 0.56)
        ts = min(0.075, sw / longest * 1.65)
        sy = ts * (1.05 * len(lines)) + 0.04
        sz = H - 0.04 - sy / 2 - 0.02
        box("sign", (sw, 0.01, sy), (0, pw / 2 + 0.005, sz), white, 0.002)
        label("\n".join(lines), (0, pw / 2 + 0.011, sz), ts, signtxt)
        sign_bottom = sz - sy / 2
        rest = H - 0.02
        if mode == "small":
            bpy.ops.mesh.primitive_cube_add(size=1, location=(0, 0, rest + 0.025))
            c = bpy.context.object; c.scale = (pw - 0.04, pw - 0.04, 0.05); bpy.ops.object.transform_apply(scale=True)
            mod = c.modifiers.new("b", "BEVEL"); mod.width = 0.022; mod.segments = 5          # a plump square cushion
            c.data.materials.append(velvet); bpy.ops.object.shade_smooth()
            rest += 0.045
        root.location += Vector((-(lo.x + hi.x) / 2, -(lo.y + hi.y) / 2, rest - lo.z))
        bpy.context.view_layer.update()
        top = rest + size.z
        if mode == "case":
            ch = size.z + 0.08
            glass = flat("glass", (0.85, 0.9, 0.9, 1), rough=0.12, alpha=0.1, transmission=1.0)
            box("glass", (pw - 0.02, pw - 0.02, ch), (0, 0, H + ch / 2), glass)
            fr = box("frame", (pw - 0.02, pw - 0.02, ch), (0, 0, H + ch / 2), dark)
            wf = fr.modifiers.new("w", "WIREFRAME"); wf.thickness = 0.01
            box("lid", (pw + 0.02, pw + 0.02, 0.025), (0, 0, H + ch + 0.0125), dark, 0.004)
            top = H + ch + 0.025
        room(1.0)
        if mode == "small":
            lo2 = Vector((-pw / 2, -pw / 2, sign_bottom - 0.02)); hi2 = Vector((pw / 2, pw / 2, top + 0.01))
            target = frame(lo2, hi2, yaw=18, pitch=40, margin=0.95)
        elif mode == "weapon":
            lo2 = Vector((-px / 2, -pw / 2, sign_bottom - 0.02)); hi2 = Vector((px / 2, pw / 2, top + 0.01))
            target = frame(lo2, hi2, yaw=22, pitch=14, margin=1.02)
        else:
            lo2 = Vector((-px / 2, -pw / 2, sign_bottom - 0.02)); hi2 = Vector((px / 2, pw / 2, top + 0.02))
            target = frame(lo2, hi2, yaw=24, pitch=18, margin=1.02)
        lights(target, 0.6)
    bpy.context.scene.render.filepath = os.path.join(OUT, iid + ".png")   # (the README uses 480 px JPEGs made from these)
    bpy.ops.render.render(write_still=True)
    print("rendered", iid)

for it in ITEMS:
    if ONLY and it[0] not in ONLY: continue
    try: render(it)
    except Exception as e: print("FAILED", it[0], repr(e))
