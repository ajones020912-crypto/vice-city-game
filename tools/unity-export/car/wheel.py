# Detailed road wheel for every car (CarController swaps it in for the models' own wheels):
# tyre (revolved profile: rounded sidewall, shoulder, tread grooves), five double-spoke alloy rim with a deep lip,
# hub cap and lug nuts, brake disc. Axle along glTF X, outer face +X, tyre radius 0.345 m, width 0.25 m.
# Usage: python wheel.py -- <out.glb>
import bpy, bmesh, math, sys
from mathutils import Vector, Matrix
out = sys.argv[sys.argv.index('--') + 1]
bpy.ops.wm.read_factory_settings(use_empty=True)

def mat(name, col, metal, rough):
    m = bpy.data.materials.new(name); m.use_nodes = True
    p = m.node_tree.nodes['Principled BSDF']
    p.inputs['Base Color'].default_value = (*col, 1); p.inputs['Metallic'].default_value = metal; p.inputs['Roughness'].default_value = rough
    return m
RUB = mat('tyre', (0.018, 0.018, 0.02), 0, 0.82)
RIM = mat('rim', (0.62, 0.63, 0.65), 1, 0.28)
DARK = mat('rimdark', (0.05, 0.05, 0.055), 0.6, 0.5)
DISC = mat('disc', (0.33, 0.32, 0.31), 1, 0.45)
CAL = mat('caliper', (0.55, 0.04, 0.03), 0, 0.35)

def revolve(name, prof, material, seg=72, smooth=True):
    # prof: [(x along axle, radius)], revolved around X
    bm = bmesh.new(); rings = []
    for i in range(seg):
        a = 2 * math.pi * i / seg; ca, sa = math.cos(a), math.sin(a)
        rings.append([bm.verts.new((x, r * ca, r * sa)) for x, r in prof])
    for i in range(seg):
        A, B = rings[i], rings[(i + 1) % seg]
        for k in range(len(prof) - 1):
            bm.faces.new((A[k], A[k + 1], B[k + 1], B[k]))
    me = bpy.data.meshes.new(name); bm.to_mesh(me); bm.free()
    o = bpy.data.objects.new(name, me); bpy.context.collection.objects.link(o)
    me.materials.append(material)
    for f in me.polygons: f.use_smooth = smooth
    return o

# tyre: inner bead -> sidewall bulge -> shoulder -> tread with 3 grooves -> back, both sides
W = 0.125
side = [(0.112, 0.236), (0.121, 0.25), (0.128, 0.272), (0.127, 0.295), (0.122, 0.315), (0.114, 0.33), (0.104, 0.34)]
tread = [(0.092, 0.345), (0.07, 0.345), (0.066, 0.336), (0.058, 0.336), (0.054, 0.345), (0.018, 0.345), (0.014, 0.336),
         (-0.014, 0.336), (-0.018, 0.345), (-0.054, 0.345), (-0.058, 0.336), (-0.066, 0.336), (-0.07, 0.345), (-0.092, 0.345)]
prof = side + tread + [(-x, r) for x, r in reversed(side)]
tyre = revolve('tyre', prof, RUB, 96)

# rim: outer lip, barrel (dark), inner well
rim_lip = revolve('rimlip', [(0.118, 0.226), (0.121, 0.236), (0.112, 0.238), (0.104, 0.229), (0.098, 0.218)], RIM, 72)
barrel = revolve('barrel', [(0.098, 0.218), (0.06, 0.212), (-0.1, 0.212), (-0.11, 0.232)], DARK, 48)
back = revolve('back', [(-0.06, 0.0), (-0.06, 0.212)], DARK, 48)         # closes the wheel behind the brake

# hub + cap
hub = revolve('hub', [(0.072, 0.0), (0.072, 0.06), (0.084, 0.058), (0.09, 0.05), (0.094, 0.03), (0.095, 0.0)], RIM, 48)
cap = revolve('cap', [(0.0955, 0.0), (0.0955, 0.022), (0.093, 0.026)], DARK, 32)

# five double spokes: tapered, dished (outer ends sit further out than the hub)
def spoke(angle, off):
    bm = bmesh.new()
    def sect(r, x, w, t):
        a = angle + off
        ca, sa = math.cos(a), math.sin(a)
        rad = Vector((0, ca, sa)); tan = Vector((0, -sa, ca))
        c = Vector((x, 0, 0)) + rad * r
        return [bm.verts.new(c + tan * (s * w / 2) + Vector((d * t / 2, 0, 0))) for s, d in ((-1, -1), (1, -1), (1, 1), (-1, 1))]
    secs = [sect(0.055, 0.083, 0.04, 0.024), sect(0.13, 0.096, 0.034, 0.022), sect(0.2, 0.106, 0.028, 0.02), sect(0.222, 0.104, 0.032, 0.022)]
    for A, B in zip(secs, secs[1:]):
        for k in range(4): bm.faces.new((A[k], A[(k + 1) % 4], B[(k + 1) % 4], B[k]))
    bm.faces.new(list(reversed(secs[0]))); bm.faces.new(secs[-1])
    me = bpy.data.meshes.new('spoke'); bm.to_mesh(me); bm.free()
    o = bpy.data.objects.new('spoke', me); bpy.context.collection.objects.link(o); me.materials.append(RIM)
    return o
spokes = [spoke(2 * math.pi * i / 5, s) for i in range(5) for s in (-0.075, 0.075)]

# lug nuts
nuts = []
for i in range(5):
    a = 2 * math.pi * (i + 0.5) / 5
    bpy.ops.mesh.primitive_cylinder_add(vertices=6, radius=0.009, depth=0.016, location=(0.094, 0.038 * math.cos(a), 0.038 * math.sin(a)), rotation=(0, math.pi / 2, 0))
    o = bpy.context.object; o.data.materials.append(DARK); nuts.append(o)

# brake disc (vented look: two faces and a dark gap) and caliper at the rear top
disc = revolve('disc', [(0.02, 0.07), (0.02, 0.175), (-0.008, 0.175), (-0.008, 0.07)], DISC, 64, False)
bm = bmesh.new()
for i in range(9):
    a = math.radians(95 + i * 7.5)
    for r in (0.15, 0.192):
        for x in (-0.02, 0.04): bm.verts.new((x, r * math.cos(a), r * math.sin(a)))
bm.verts.ensure_lookup_table(); V = bm.verts
for i in range(8):
    q = [V[(i * 4) + k] for k in range(4)]; n = [V[(i + 1) * 4 + k] for k in range(4)]
    # verts per step: (r0,x0),(r0,x1),(r1,x0),(r1,x1)
    for a, b in ((0, 1), (1, 3), (3, 2), (2, 0)):
        bm.faces.new((q[a], q[b], n[b], n[a]))
bm.faces.new((V[0], V[2], V[3], V[1])); bm.faces.new((V[32], V[33], V[35], V[34]))
me = bpy.data.meshes.new('caliper'); bm.to_mesh(me); bm.free()
cal = bpy.data.objects.new('caliper', me); bpy.context.collection.objects.link(cal); me.materials.append(CAL)

# one mesh, one node: tyre / rim / dark / disc / caliper submeshes
objs = [tyre, rim_lip, barrel, back, hub, cap, disc] + spokes + nuts
bpy.data.objects.remove(cal)   # the caliper would spin with the wheel
bpy.ops.object.select_all(action='DESELECT')
for o in objs: o.select_set(True)
bpy.context.view_layer.objects.active = tyre
bpy.ops.object.join()
w = bpy.context.object; w.name = 'wheel'
bpy.ops.object.mode_set(mode='EDIT'); bpy.ops.mesh.select_all(action='SELECT'); bpy.ops.mesh.normals_make_consistent(inside=False); bpy.ops.object.mode_set(mode='OBJECT')
mod = w.modifiers.new('ws', 'WEIGHTED_NORMAL'); mod.keep_sharp = True
print('tris', sum(len(p.vertices) - 2 for p in w.data.polygons))
bpy.ops.export_scene.gltf(filepath=out, export_format='GLB', export_yup=True, export_apply=True)
print('wrote', out)
