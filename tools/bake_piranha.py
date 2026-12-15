"""The Mutant Piranha's skin is cut into hundreds of patches, which show once the model is simplified: make the simple model
first, unwrap it afresh and bake the full model's colours and bumps onto it. The result goes to blender_titan.py.

blender -b -P bake_piranha.py -- <scene.gltf> <out.gltf> <triangles>"""
import bpy, bmesh, math, sys
SRC, OUT, TRIS = sys.argv[sys.argv.index("--") + 1:][:3]; TRIS = int(TRIS)
bpy.ops.wm.read_factory_settings(use_empty=True); bpy.ops.import_scene.gltf(filepath=SRC)
high = [o for o in bpy.context.scene.objects if o.type == "MESH" and o.data.materials]
for o in high: W = o.matrix_world.copy(); o.parent = None; o.matrix_world = W
bpy.context.view_layer.update()
# The file splits the body in two where it ran out of vertex numbers: weld it, or the halves tear apart when simplified.
by = {}
for o in high: by.setdefault(o.data.materials[0], []).append(o)
high = []
for group in by.values():
    bpy.ops.object.select_all(action="DESELECT")
    for o in group: o.select_set(True)
    bpy.context.view_layer.objects.active = group[0]
    if len(group) > 1: bpy.ops.object.join()
    bpy.ops.object.transform_apply(location=True, rotation=True, scale=True); high.append(group[0])
big = max(max(o.dimensions) for o in high); total = sum(len(o.data.polygons) for o in high); lows = []
for o in high:
    c = o.copy(); c.data = o.data.copy(); bpy.context.scene.collection.objects.link(c); c.data.materials.clear()
    bm = bmesh.new(); bm.from_mesh(c.data); bmesh.ops.remove_doubles(bm, verts=bm.verts, dist=2e-5 * big); bm.to_mesh(c.data); bm.free()
    bpy.context.view_layer.objects.active = c
    if c.data.has_custom_normals: bpy.ops.mesh.customdata_custom_splitnormals_clear()
    small = len(o.data.polygons) < 20000
    d = c.modifiers.new("d", "DECIMATE"); d.ratio = min(1, TRIS * (2 if small else 1) / total); bpy.ops.object.modifier_apply(modifier="d"); lows.append(c)
bpy.ops.object.select_all(action="DESELECT")
for c in lows: c.select_set(True)
bpy.context.view_layer.objects.active = low = lows[0]; bpy.ops.object.join(); bpy.ops.object.transform_apply(location=True, rotation=True, scale=True)
while len(low.data.uv_layers): low.data.uv_layers.remove(low.data.uv_layers[0])
low.data.uv_layers.new(name="UVMap"); low.data.shade_smooth()
bpy.ops.object.mode_set(mode="EDIT"); bpy.ops.mesh.select_all(action="SELECT"); bpy.ops.uv.smart_project(angle_limit=math.radians(66), island_margin=0.004); bpy.ops.object.mode_set(mode="OBJECT")
mat = bpy.data.materials.new("piranha"); mat.use_nodes = True; low.data.materials.append(mat); nt = mat.node_tree
for p in low.data.polygons: p.material_index = 0
sc = bpy.context.scene; sc.render.engine = "CYCLES"; sc.cycles.samples = 4; sc.render.bake.use_selected_to_active = True
sc.render.bake.cage_extrusion = big * 0.006; sc.render.bake.max_ray_distance = big * 0.02; sc.render.bake.margin = 12
bsdf = next(n for n in nt.nodes if n.type == "BSDF_PRINCIPLED")
def target(name, data):
    im = bpy.data.images.new(name, 1024, 1024); im.colorspace_settings.name = "Non-Color" if data else "sRGB"
    n = nt.nodes.new("ShaderNodeTexImage"); n.image = im; nt.nodes.active = n; return im, n
bpy.ops.object.select_all(action="DESELECT")
for o in high: o.select_set(True)
low.select_set(True); bpy.context.view_layer.objects.active = low
nim, nn = target("piranha_normal", True); bpy.ops.object.bake(type="NORMAL")
for m in {o.data.materials[0] for o in high}:                     # the colour itself, with no light on it
    b = next(n for n in m.node_tree.nodes if n.type == "BSDF_PRINCIPLED"); out = next(n for n in m.node_tree.nodes if n.type == "OUTPUT_MATERIAL")
    e = m.node_tree.nodes.new("ShaderNodeEmission"); src = b.inputs["Base Color"]
    if src.links: m.node_tree.links.new(src.links[0].from_socket, e.inputs[0])
    else: e.inputs[0].default_value = src.default_value
    m.node_tree.links.new(e.outputs[0], out.inputs[0])
aim, an = target("piranha_albedo", False); bpy.ops.object.bake(type="EMIT")
nt.links.new(an.outputs[0], bsdf.inputs["Base Color"]); nm = nt.nodes.new("ShaderNodeNormalMap"); nt.links.new(nn.outputs[0], nm.inputs["Color"]); nt.links.new(nm.outputs[0], bsdf.inputs["Normal"])
for im in (nim, aim): im.pack()
for o in high: bpy.data.objects.remove(o)
bpy.ops.object.select_all(action="DESELECT"); low.select_set(True)
bpy.ops.export_scene.gltf(filepath=OUT, export_format="GLTF_SEPARATE", use_selection=True); print("baked", len(low.data.polygons), "tris")
