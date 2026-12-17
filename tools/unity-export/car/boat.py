# Original speedboat for the Unity port: V hull lofted from sections, deck, windscreen, two seats, outboard motor.
# glTF +Z forward, origin at the waterline mid-length, body paint material "paint" (recoloured per boat).
# Usage: python3 boat.py -- <out.glb>
import bpy, bmesh, sys, math
OUT = sys.argv[sys.argv.index('--') + 1]
bpy.ops.wm.read_factory_settings(use_empty=True)
def mat(name, col, metal=0., rough=.5, alpha=1.):
    m = bpy.data.materials.new(name); m.use_nodes = True; b = m.node_tree.nodes['Principled BSDF']
    b.inputs['Base Color'].default_value = (*col, 1); b.inputs['Metallic'].default_value = metal; b.inputs['Roughness'].default_value = rough
    if alpha < 1:
        b.inputs['Alpha'].default_value = alpha
        if hasattr(m, 'surface_render_method'): m.surface_render_method = 'BLENDED'
    return m
M = {'paint': mat('paint', (.04, .25, .55), .3, .25), 'hull': mat('hull', (.92, .93, .95), .1, .3), 'deck': mat('deck', (.55, .42, .3), 0, .7),
     'seat': mat('seat', (.9, .88, .82), 0, .6), 'trim': mat('trim', (.03, .03, .035), .3, .4), 'glass': mat('glass', (.05, .07, .09), .2, .05, .55),
     'chrome': mat('chrome', (.8, .8, .82), 1, .15)}
ORDER = list(M.keys()); mi = {k: i for i, k in enumerate(ORDER)}
L, W = 6.2, 2.3
def y_of(s): return -L / 2 + s * L      # bow at s=0 -> -Y (glTF +Z)
def ss(a, b, x):
    t = max(0., min(1., (x - a) / (b - a))); return t * t * (3 - 2 * t)
N = 40; rows = []; bm = bmesh.new()
for i in range(N + 1):
    s = i / N
    hw = W / 2 * (.12 + .88 * ss(0, .42, s)) * (1 - .06 * ss(.9, 1, s))
    keel = -.55 * (1 - .35 * s) + .25 * (1 - ss(0, .25, s))     # deep V forward, flatter aft, rising bow
    chine = -.18 + .12 * (1 - ss(0, .3, s))
    gun = .42 + .25 * (1 - ss(0, .35, s))                          # gunwale (sheer line) higher at the bow
    pts = [(0, keel), (hw * .55, (keel + chine) / 2 - .02), (hw, chine), (hw * 1.02, (chine + gun) / 2), (hw * .98, gun), (hw * .8, gun + .02), (0, gun + .02 + .05 * (1 - s))]
    rows.append([bm.verts.new((x, y_of(s), z)) for x, z in pts])
K = len(rows[0])
for i in range(N):
    for k in range(K - 1):
        f = bm.faces.new((rows[i][k], rows[i][k + 1], rows[i + 1][k + 1], rows[i + 1][k]))
        f.material_index = mi['hull'] if k < 2 else mi['paint'] if k < 4 else mi['deck']
f = bm.faces.new(rows[-1]); f.material_index = mi['hull']
me = bpy.data.meshes.new('hull'); bm.to_mesh(me); bm.free()
hull = bpy.data.objects.new('hull', me); bpy.context.scene.collection.objects.link(hull)
for m in M.values(): me.materials.append(m)
bpy.context.view_layer.objects.active = hull; hull.select_set(True)
bpy.ops.object.mode_set(mode='EDIT'); bpy.ops.mesh.select_all(action='SELECT'); bpy.ops.mesh.normals_make_consistent(inside=False); bpy.ops.object.mode_set(mode='OBJECT')
mo = hull.modifiers.new('m', 'MIRROR'); mo.use_mirror_merge = True; mo.use_clip = True
su = hull.modifiers.new('s', 'SUBSURF'); su.levels = 2
bpy.ops.object.modifier_apply(modifier='m'); bpy.ops.object.modifier_apply(modifier='s')
for p in hull.data.polygons: p.use_smooth = True
parts = [hull]
def box(name, size, loc, m, bevel=0., rot=(0, 0, 0)):
    bpy.ops.mesh.primitive_cube_add(size=1, location=loc, rotation=rot); o = bpy.context.active_object; o.name = name; o.scale = size
    bpy.ops.object.transform_apply(scale=True, rotation=True)
    if bevel: b = o.modifiers.new('b', 'BEVEL'); b.width = bevel; b.segments = 3; bpy.ops.object.modifier_apply(modifier='b')
    o.data.materials.append(m); parts.append(o); return o
# cockpit floor, console, windscreen, seats, rear bench, motor
box('cockpit', (W * .78, L * .42, .05), (0, y_of(.6), .28), M['deck'])
box('console', (.7, .45, .55), (.25, y_of(.45), .55), M['hull'], .05)
box('windscreen', (W * .82, .04, .38), (0, y_of(.38), .86), M['glass'], .02, rot=(math.radians(-28), 0, 0))
box('wheel_helm', (.3, .04, .3), (.25, y_of(.47) + .05, .9), M['trim'], .01, rot=(math.radians(-50), 0, 0))
for x in (.25, -.4): box('seat', (.5, .5, .2), (x, y_of(.55), .5), M['seat'], .06); box('seatback', (.5, .12, .5), (x, y_of(.6), .72), M['seat'], .05)
box('bench', (W * .7, .5, .25), (0, y_of(.84), .48), M['seat'], .06)
box('motor', (.42, .55, .7), (0, y_of(1) + .25, .62), M['trim'], .08)
box('motor_cap', (.44, .58, .22), (0, y_of(1) + .25, 1.02), M['paint'], .08)
box('leg', (.12, .18, .85), (0, y_of(1) + .3, -.05), M['trim'], .03)
for sx in (1, -1): box('rail', (.03, L * .3, .03), (sx * W * .42, y_of(.2), .78), M['chrome'], .01)
root = bpy.data.objects.new('boat', None); bpy.context.scene.collection.objects.link(root)
for o in parts: o.parent = root
bpy.ops.export_scene.gltf(filepath=OUT, export_format='GLB', export_yup=True, export_apply=True)
print('wrote', OUT, sum(len(p.vertices) - 2 for o in parts for p in o.data.polygons), 'tris')
