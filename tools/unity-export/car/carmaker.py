# Procedural car models for the Unity port (original designs, no real makes): sedan, taxi, suv, supercar.
# Run with Blender's Python module:  python3 carmaker.py -- <type> <out.glb>
# Layout matches the game's car GLBs: glTF +Z forward, +Y up, origin on the ground midway between the axles,
# wheel pivots wheelpiv_0_F (front right, +X) / wheelpiv_1_F / wheelpiv_2 (rear right) / wheelpiv_3 with spinning
# children wheel_*, body paint material "paint" (recoloured per car by CarController).
import bpy, bmesh, sys, math
from mathutils import Vector, Matrix

args = sys.argv[sys.argv.index('--') + 1:]
KIND, OUT = args[0], args[1]

def ss(a, b, x):
    t = max(0.0, min(1.0, (x - a) / (b - a))); return t * t * (3 - 2 * t)
def keyed(keys, s):
    if s <= keys[0][0]: return keys[0][1]
    for (s0, v0), (s1, v1) in zip(keys, keys[1:]):
        if s <= s1:
            t = (s - s0) / (s1 - s0); t = t * t * (3 - 2 * t); return v0 + (v1 - v0) * t
    return keys[-1][1]

# ---------------------------------------------------------------- designs
SPEC = {
 'sedan': dict(L=4.7, W=1.86, wb=2.75, wr=0.34, tw=0.215, clear=0.17,
   top=[(0, .60), (.035, .71), (.18, .78), (.31, .86), (.70, .89), (.80, .92), (.965, .87), (1, .70)],
   cab=(.31, .465, .675, .815), roof=1.45, prof='sedan'),
 'taxi': dict(L=4.7, W=1.86, wb=2.75, wr=0.34, tw=0.215, clear=0.17,
   top=[(0, .60), (.035, .71), (.18, .78), (.31, .86), (.70, .89), (.80, .92), (.965, .87), (1, .70)],
   cab=(.31, .465, .675, .815), roof=1.45, prof='sedan', taxi=True),
 'suv': dict(L=4.8, W=1.96, wb=2.9, wr=0.38, tw=0.245, clear=0.25,
   top=[(0, .80), (.03, .93), (.17, 1.01), (.29, 1.07), (.93, 1.09), (.975, 1.02), (1, .86)],
   cab=(.29, .405, .915, .985), roof=1.80, prof='suv', rails=True),
 'supercar': dict(L=4.5, W=1.94, wb=2.68, wr=0.35, tw=0.27, clear=0.11,
   top=[(0, .40), (.05, .53), (.20, .63), (.355, .76), (.62, .86), (.80, .86), (.955, .82), (1, .58)],
   cab=(.355, .52, .60, .80), roof=1.16, prof='super', wing=True),
}[KIND]
L, W, WB, WR, TW, CL = SPEC['L'], SPEC['W'], SPEC['wb'], SPEC['wr'], SPEC['tw'], SPEC['clear']
PROF = {  # body cross-section: (x fraction of half width, z fraction of height from sill to top)
 'sedan': [(0, 0), (.78, 0), (.95, .05), (1, .22), (1, .56), (.985, .80), (.93, .96), (.6, 1.0), (0, 1.02)],
 'suv':   [(0, 0), (.86, 0), (.985, .04), (1, .18), (1, .74), (.99, .93), (.92, 1.0), (0, 1.01)],
 'super': [(0, 0), (.80, 0), (.96, .07), (1, .30), (.99, .62), (.95, .84), (.82, .97), (.45, 1.02), (0, 1.03)],
}[SPEC['prof']]

def y_of(s): return -L / 2 + s * L          # front at s = 0 (Blender -Y = glTF +Z)
def hw(s):
    e = min(1, s / .1, (1 - s) / .1) ** .5
    w = W / 2 * (.84 + .16 * e)
    if KIND == 'supercar': w *= 1 + .035 * ss(.5, .75, s) - .03 * ss(.75, 1, s)
    return w
def yb(s): return CL + .07 * (1 - min(1, s / .07, (1 - s) / .07))
def yt(s): return keyed(SPEC['top'], s)

# ---------------------------------------------------------------- materials
bpy.ops.wm.read_factory_settings(use_empty=True)
def mat(name, col, metal=0.0, rough=0.5, alpha=1.0, emit=None, emit_s=0.0, double=False):
    m = bpy.data.materials.new(name); m.use_nodes = True
    b = m.node_tree.nodes.get('Principled BSDF')
    b.inputs['Base Color'].default_value = (*col, 1); b.inputs['Metallic'].default_value = metal; b.inputs['Roughness'].default_value = rough
    if alpha < 1:
        b.inputs['Alpha'].default_value = alpha
        if hasattr(m, 'surface_render_method'): m.surface_render_method = 'BLENDED'
        if hasattr(m, 'blend_method'): m.blend_method = 'BLEND'
    if emit:
        b.inputs['Emission Color'].default_value = (*emit, 1); b.inputs['Emission Strength'].default_value = emit_s
    m.use_backface_culling = not double
    return m
M = dict(
    paint=mat('paint', (.55, .55, .56), .55, .26),
    trim=mat('trim', (.018, .018, .02), 0, .62, double=True),
    glass=mat('glass', (.012, .015, .02), 0, .03, alpha=.55, double=True),
    chrome=mat('chrome', (.8, .8, .82), 1, .12),
    rubber=mat('rubber', (.022, .022, .024), 0, .86),
    rim=mat('rim', (.62, .63, .65), .9, .28),
    rimdark=mat('rimdark', (.05, .05, .055), .6, .45),
    disc=mat('disc', (.25, .25, .26), .8, .45),
    headlight=mat('headlight', (.9, .92, .95), 0, .05, emit=(1, .97, .9), emit_s=2.5),
    taillight=mat('taillight', (.5, .02, .03), 0, .1, emit=(1, .05, .05), emit_s=1.6),
    plate=mat('plate', (.85, .85, .82), 0, .5),
)
if SPEC.get('taxi'): M['sign'] = mat('sign', (1, .9, .45), 0, .4, emit=(1, .85, .4), emit_s=1.2); M['checker'] = mat('checker', (.02, .02, .02), 0, .5)

def new_obj(name, bm, mats):
    me = bpy.data.meshes.new(name); bm.to_mesh(me); bm.free()
    o = bpy.data.objects.new(name, me); bpy.context.scene.collection.objects.link(o)
    for m in mats: o.data.materials.append(m)
    return o
def apply_mod(o, typ, **kw):
    md = o.modifiers.new(typ, typ)
    for k, v in kw.items(): setattr(md, k, v)
    bpy.context.view_layer.objects.active = o; bpy.ops.object.modifier_apply(modifier=md.name)
    return o
def smooth(o):
    for p in o.data.polygons: p.use_smooth = True

# ---------------------------------------------------------------- body (lofted, subdivided, arches cut)
NS = 40
bm = bmesh.new(); rings = []
for i in range(NS + 1):
    s = i / NS; h = hw(s); b0 = yb(s); t0 = yt(s); y = y_of(s)
    right = [(fx * h, b0 + fz * (t0 - b0)) for fx, fz in PROF]
    ring = right + [(-x, z) for (x, z) in reversed(right[1:-1])]
    rings.append([bm.verts.new((x, y, z)) for x, z in ring])
n = len(rings[0])
for a, b in zip(rings, rings[1:]):
    for k in range(n):
        bm.faces.new((a[k], a[(k + 1) % n], b[(k + 1) % n], b[k]))
bm.faces.new(list(reversed(rings[0]))); bm.faces.new(rings[-1])
bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
body = new_obj('Body', bm, [M['paint']])
# crease lengthwise edges along the shoulder (profile points 5-6) and sill (points 1-2) so the body keeps character lines
sharp = {1, 2, len(PROF) - 3, len(PROF) - 2}
nP = len(PROF); idx_sharp = set()
for k in sharp: idx_sharp |= {k, (2 * (nP - 1) - k) % n}
me = body.data
cre = me.attributes.new('crease_edge', 'FLOAT', 'EDGE') if 'crease_edge' not in me.attributes else me.attributes['crease_edge']
for e in me.edges:
    a, b = e.vertices; ra, ka = divmod(a, n); rb, kb = divmod(b, n)
    if ka == kb and ka in idx_sharp and a < (NS + 1) * n and b < (NS + 1) * n: cre.data[e.index].value = .85
    if ra == rb and ra in (0, NS): cre.data[e.index].value = .6
apply_mod(body, 'SUBSURF', levels=2, render_levels=2)
wheel_pos = []
for fz, sideless in ((-WB / 2, 'F'), (WB / 2, 'R')):
    for sx in (1, -1): wheel_pos.append((sx * (W / 2 - TW / 2 - .03), fz, WR, sideless))
for (wx, wy, wz, _) in wheel_pos[::2]:
    bpy.ops.mesh.primitive_cylinder_add(vertices=48, radius=WR + .075, depth=W + .6, location=(0, wy, wz), rotation=(0, math.pi / 2, 0))
    cut = bpy.context.active_object
    md = body.modifiers.new('arch', 'BOOLEAN'); md.operation = 'DIFFERENCE'; md.object = cut; md.solver = 'EXACT'
    bpy.context.view_layer.objects.active = body; bpy.ops.object.modifier_apply(modifier=md.name)
    bpy.data.objects.remove(cut, do_unlink=True)
smooth(body)

# wheel wells: dark liners inside the arches, side skirts and bumpers in black trim
parts = []
for (wx, wy, wz, _) in wheel_pos:
    bpy.ops.mesh.primitive_cylinder_add(vertices=32, radius=WR + .07, depth=W * .34, end_fill_type='NOTHING',
                                        location=(math.copysign(W / 2 - W * .17 - .02, wx), wy, wz), rotation=(0, math.pi / 2, 0))
    o = bpy.context.active_object; o.data.materials.append(M['trim']); parts.append(o)
def box(name, size, loc, m, bevel=0.0, rot=(0, 0, 0)):
    bpy.ops.mesh.primitive_cube_add(size=1, location=loc, rotation=rot); o = bpy.context.active_object; o.name = name
    o.scale = size; bpy.ops.object.transform_apply(scale=True, rotation=True)
    if bevel: apply_mod(o, 'BEVEL', width=bevel, segments=3)
    o.data.materials.append(m); smooth(o); parts.append(o); return o
def blob(name, size, loc, m, segs=16):
    bpy.ops.mesh.primitive_uv_sphere_add(segments=segs, ring_count=segs // 2, radius=1, location=loc); o = bpy.context.active_object
    o.name = name; o.scale = size; bpy.ops.object.transform_apply(scale=True); o.data.materials.append(m); smooth(o); parts.append(o); return o
# side skirts between the arches
for sx in (1, -1):
    box('Skirt', (.06, WB - 2 * WR - .25, .07), (sx * (hw(.5) - .02), 0, yb(.5) + .05), M['trim'], .02)
# bumper lips, grille, plate
box('FrontLip', (W * .82, .12, .07), (0, y_of(0) + .1, yb(.02) + .04), M['trim'], .02)
box('RearLip', (W * .8, .12, .08), (0, y_of(1) - .1, yb(.98) + .05), M['trim'], .02)
gz = yb(.02) + (yt(.02) - yb(.02)) * (.42 if KIND != 'supercar' else .3)
box('Grille', (W * (.46 if KIND != 'suv' else .58), .06, .13 if KIND != 'suv' else .22), (0, y_of(0) + .045, gz), M['trim'], .015)
box('Plate', (.52, .02, .12), (0, y_of(1) + .012, yb(.98) + (yt(.98) - yb(.98)) * .42), M['plate'], .005)
# lights
fs = .035; rs = .975
for sx in (1, -1):
    if KIND == 'supercar':
        box('Headlight', (.42, .1, .035), (sx * hw(fs) * .62, y_of(fs) + .02, yt(fs) - .05), M['headlight'], .012, rot=(0, 0, sx * -.25))
        box('Taillight', (.55, .05, .04), (sx * hw(rs) * .55, y_of(rs) + .07, yt(rs) - .06), M['taillight'], .015)
    else:
        blob('Headlight', (.23, .07, .065), (sx * hw(fs) * .7, y_of(fs) + .015, yt(fs) - .09), M['headlight'])
        box('Taillight', (.34, .05, .09 if KIND != 'suv' else .2), (sx * hw(rs) * .72, y_of(rs) + .06, yt(rs) - .1), M['taillight'], .02)
        box('Chrome', (.26, .02, .015), (sx * hw(.03) * .3, y_of(.03) - .005, gz + .09), M['chrome'], .004)

# ---------------------------------------------------------------- cabin (glass greenhouse with roof and pillars)
c0, c1, c2, c3 = SPEC['cab']; R = SPEC['roof']
def roof_z(s):
    belt = yt(s)
    if s < c1: return belt + (R - yt(c1)) * ss(c0, c1, s) * 1.0 + (yt(c1) - belt) * ss(c0, c1, s)
    if s > c2: return belt + (R - belt) * (1 - ss(c2, c3, s))
    return R - .012 * math.sin(math.pi * (s - c1) / max(.01, c2 - c1)) * -1
NC = 30
bm = bmesh.new(); rings = []; ringS = []
for i in range(NC + 1):
    s = c0 + (c3 - c0) * i / NC
    belt = yt(s) - .01; top = max(belt + .02, roof_z(s)); hh = top - belt
    cw0 = hw(s) * (.9 if KIND != 'suv' else .93); cw1 = hw(s) * (.72 if KIND != 'suv' else .86)
    pts = [(-cw0, belt), (-cw0 * .985, belt + .42 * hh), (-cw1 * 1.03, top - .08 * hh), (-cw1 * .86, top), (0, top + .012),
           (cw1 * .86, top), (cw1 * 1.03, top - .08 * hh), (cw0 * .985, belt + .42 * hh), (cw0, belt)]
    rings.append([bm.verts.new((x, y_of(s), z)) for x, z in pts]); ringS.append(s)
mid_b = c1 + (c2 - c1) * (.52 if KIND != 'suv' else .45)
for i, (a, b) in enumerate(zip(rings, rings[1:])):
    s = (ringS[i] + ringS[i + 1]) / 2
    for k in range(len(a) - 1):
        f = bm.faces.new((a[k], a[k + 1], b[k + 1], b[k]))
        side = k in (0, 1, 6, 7); corner = k in (2, 5); top = k in (3, 4)
        on_roof = c1 - .01 <= s <= c2 + .01
        if top and on_roof: f.material_index = 0                                   # roof: paint
        elif corner and (s < c1 + .01 or s > c2 - .01): f.material_index = 0       # A / C pillars
        elif corner and on_roof: f.material_index = 0                              # roof edge
        elif side and abs(s - mid_b) < .018: f.material_index = 1                  # B pillar (black)
        elif top and not on_roof and KIND == 'supercar' and s > c2: f.material_index = 2  # engine-cover glass
        else: f.material_index = 2
bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
cabin = new_obj('Cabin', bm, [M['paint'], M['trim'], M['glass']])
apply_mod(cabin, 'SUBSURF', levels=1, render_levels=1); smooth(cabin)
# mirrors
ms = c0 + .03
for sx in (1, -1):
    blob('Mirror', (.1, .05, .06), (sx * (hw(ms) * .9 + .1), y_of(ms), yt(ms) + .12), M['paint'], 12)
# extras
if SPEC.get('rails'):
    for sx in (1, -1):
        box('Rail', (.04, (c2 - c1) * L * 1.05, .04), (sx * hw(.6) * .7, y_of((c1 + c2) / 2), R + .05), M['trim'], .012)
if SPEC.get('taxi'):
    sm = (c1 + c2) / 2
    box('TaxiSign', (.62, .26, .17), (0, y_of(sm), R + .1), M['sign'], .03)
    box('TaxiSignBase', (.66, .3, .03), (0, y_of(sm), R + .01), M['trim'], .01)
    for sx in (1, -1):
        for j in range(16):
            s = .3 + j * .028
            box('Check', (.012, .14, .05), (sx * (hw(s) + .002), y_of(s) + .07, yb(s) + (yt(s) - yb(s)) * .62 + (.05 if j % 2 else 0)), M['checker'])
if SPEC.get('wing'):
    box('Wing', (W * .78, .26, .025), (0, y_of(.955), yt(.955) + .2), M['trim'], .01, rot=(-.08, 0, 0))
    for sx in (1, -1):
        box('WingPost', (.03, .1, .2), (sx * W * .26, y_of(.95), yt(.95) + .1), M['trim'], .008)
        blob('Intake', (.04, .32, .12), (sx * (hw(.62) - .005), y_of(.62), yb(.62) + (yt(.62) - yb(.62)) * .45), M['trim'], 12)

# ---------------------------------------------------------------- wheels
root = bpy.data.objects.new('car', None); bpy.context.scene.collection.objects.link(root)
names = ['0_F', '1_F', '2', '3']
for idx, (wx, wy, wz, fr) in zip(names, wheel_pos):
    piv = bpy.data.objects.new('wheelpiv_' + idx, None); bpy.context.scene.collection.objects.link(piv); piv.parent = root
    piv.location = (wx, wy, wz)
    spin = bpy.data.objects.new('wheel_' + idx, None); bpy.context.scene.collection.objects.link(spin); spin.parent = piv
    out = 1 if wx > 0 else -1
    side_r = WR * .17
    bpy.ops.mesh.primitive_torus_add(major_radius=WR - side_r, minor_radius=side_r, major_segments=48, minor_segments=14, location=(0, 0, 0), rotation=(0, math.pi / 2, 0))
    tire = bpy.context.active_object; tire.name = 'Tire'; bpy.ops.object.transform_apply(rotation=True)
    tire.scale = (TW / 2 / side_r, 1, 1); bpy.ops.object.transform_apply(scale=True)
    tire.data.materials.append(M['rubber']); smooth(tire)
    bpy.ops.mesh.primitive_cylinder_add(vertices=40, radius=WR * .69, depth=.02, location=(out * (TW / 2 - .035), 0, 0), rotation=(0, math.pi / 2, 0))
    face = bpy.context.active_object; face.name = 'RimBack'; bpy.ops.object.transform_apply(rotation=True); face.data.materials.append(M['rimdark'])
    bpy.ops.mesh.primitive_torus_add(major_radius=WR * .66, minor_radius=.022, major_segments=40, minor_segments=8,
                                     location=(out * (TW / 2 - .012), 0, 0), rotation=(0, math.pi / 2, 0))
    lip = bpy.context.active_object; lip.name = 'RimLip'; bpy.ops.object.transform_apply(rotation=True); lip.data.materials.append(M['rim']); smooth(lip)
    spokes = 10 if KIND == 'supercar' else 5 if KIND != 'suv' else 6
    for k in range(spokes):
        a = 2 * math.pi * k / spokes
        bpy.ops.mesh.primitive_cube_add(size=1, location=(out * (TW / 2 - .02), math.cos(a) * WR * .36, math.sin(a) * WR * .36), rotation=(-a, 0, 0))
        sp = bpy.context.active_object; sp.scale = (.035, .045 if spokes > 6 else .07, WR * .6); sp.rotation_euler = (a - math.pi / 2, 0, 0)
        bpy.ops.object.transform_apply(scale=True, rotation=True); apply_mod(sp, 'BEVEL', width=.008, segments=2)
        sp.data.materials.append(M['rim']); smooth(sp); sp.parent = spin; sp.matrix_parent_inverse = Matrix.Identity(4)
    bpy.ops.mesh.primitive_cylinder_add(vertices=20, radius=.075, depth=.05, location=(out * (TW / 2 - .01), 0, 0), rotation=(0, math.pi / 2, 0))
    hub = bpy.context.active_object; hub.name = 'Hub'; bpy.ops.object.transform_apply(rotation=True); hub.data.materials.append(M['rim'])
    bpy.ops.mesh.primitive_cylinder_add(vertices=32, radius=WR * .55, depth=.03, location=(out * (TW / 2 - .07), 0, 0), rotation=(0, math.pi / 2, 0))
    disc = bpy.context.active_object; disc.name = 'Disc'; bpy.ops.object.transform_apply(rotation=True); disc.data.materials.append(M['disc'])
    for o in (tire, face, lip, hub, disc): o.parent = spin; o.matrix_parent_inverse = Matrix.Identity(4)
for o in [body, cabin] + parts: o.parent = root

tris = sum(sum(len(p.vertices) - 2 for p in o.data.polygons) for o in bpy.context.scene.objects if o.type == 'MESH')
print('KIND', KIND, 'tris', tris)
bpy.ops.export_scene.gltf(filepath=OUT, export_format='GLB', export_yup=True, export_apply=True, export_animations=False)
print('wrote', OUT)
