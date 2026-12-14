# Original mid-engine supercar for the Unity port (no real make: Italian-style proportions only - low nose,
# cab-forward glasshouse, side intakes ahead of wide rear haunches, ducktail, quad tail lamps).
# The body is lofted from cross-sections (half body, mirrored), subdivided, and the wheel arches are cut out.
# Layout matches the game's car GLBs: glTF +Z forward, origin on the ground midway between the axles, wheel pivots
# wheelpiv_0_F / 1_F / 2 / 3 with spinning children wheel_*, body paint material "paint".
# Usage: python3 supercar.py -- <out.glb> [<wheel.glb>]
import bpy, bmesh, sys, math
from mathutils import Vector, Matrix

args = sys.argv[sys.argv.index('--') + 1:]
OUT = args[0]; WHEEL = args[1] if len(args) > 1 else None
L, W, WB, WR = 4.56, 1.99, 2.66, 0.36
SF = 0.215                                   # front axle position along the body (0 = nose)
SR = SF + WB / L

def ss(a, b, x):
    t = max(0.0, min(1.0, (x - a) / (b - a))); return t * t * (3 - 2 * t)
def keyed(keys, s):
    if s <= keys[0][0]: return keys[0][1]
    for (s0, v0), (s1, v1) in zip(keys, keys[1:]):
        if s <= s1:
            t = (s - s0) / (s1 - s0); t = t * t * (3 - 2 * t); return v0 + (v1 - v0) * t
    return keys[-1][1]
def bump(c, w, s): return math.exp(-((s - c) / w) ** 2)

Y0 = -L / 2 + (SF + SR) / 2 * L
def y_of(s): return -L / 2 + s * L - Y0          # front (s = 0) towards -Y = glTF +Z

def hw(s):   # half width of the body sides: fenders swell over the wheels, the rear haunches are the widest
    w = keyed([(0, .66), (.05, .84), (.2, .93), (.34, .925), (.5, .9), (.66, .955), (.8, .995), (.93, .975), (1, .9)], s)
    return w * W / 2 / .995
def zb(s): return keyed([(0, .22), (.05, .15), (.93, .15), (1, .30)], s)
def belt(s):  # shoulder line, with fender crowns over both axles
    return keyed([(0, .40), (.06, .53), (.2, .63), (.36, .67), (.55, .73), (.72, .82), (.9, .84), (1, .80)], s) + .17 * bump(SF, .085, s) + .06 * bump(SR, .09, s)
def top(s):   # centre line: nose, hood, steep windscreen, roof, buttress, engine deck, ducktail
    return keyed([(0, .42), (.05, .56), (.2, .69), (.33, .745), (.365, .79), (.47, 1.10), (.545, 1.155), (.62, 1.13),
                  (.70, 1.02), (.78, .925), (.9, .91), (.965, .935), (1, .86)], s)
def cab(s): return ss(.33, .39, s) * (1 - ss(.66, .76, s))
def intake(s): return ss(.585, .615, s) * (1 - ss(.685, .71, s))

def section(s):
    h, b0, bt, tp, c = hw(s), zb(s), belt(s), top(s), cab(s)
    pin = 1 - .085 * intake(s)
    pts = [(0, b0), (h * .86, b0), (h * .985, b0 + .09), (h * pin, b0 + (bt - b0) * .55), (h * .975, bt)]
    deck5, deck6 = (h * .78, bt + (tp - bt) * .5), (h * .42, bt + (tp - bt) * .9)
    cab5, cab6 = (min(h * .9, .8), bt + .035), (.57, tp - .055)
    lerp = lambda a, b, t: (a[0] + (b[0] - a[0]) * t, a[1] + (b[1] - a[1]) * t)
    pts += [lerp(deck5, cab5, c), lerp(deck6, cab6, c), (0, tp)]
    return pts

def face_mat(s, k):
    c = cab(s)
    if k == 0: return 'under'
    if k == 1: return 'trim' if (s < .045 or s > .935 or .26 < s < .74) else 'paint'
    if k == 2:
        if s < .035 or s > .962: return 'trim'
        return 'paint'
    if k == 3:
        if s > .972: return 'tail'
        if .025 < s < .075: return 'light'
        if intake(s) > .5: return 'intake'
        return 'paint'
    if k == 4:
        if c > .5 and .40 < s < .67: return 'glass'
        return 'paint'
    if k == 5:
        if c > .5 and .375 < s < .695: return 'glass'
        return 'paint'
    if k == 6:
        if .365 < s < .47 or .625 < s < .70: return 'glass'
        if .76 < s < .88: return 'louvre'
        return 'paint'
    return 'paint'

# ---------------------------------------------------------------- materials
bpy.ops.wm.read_factory_settings(use_empty=True)
def mat(name, col, metal=0.0, rough=0.5, alpha=1.0, emit=None, emit_s=0.0):
    m = bpy.data.materials.new(name); m.use_nodes = True
    b = m.node_tree.nodes.get('Principled BSDF')
    b.inputs['Base Color'].default_value = (*col, 1); b.inputs['Metallic'].default_value = metal; b.inputs['Roughness'].default_value = rough
    if alpha < 1:
        b.inputs['Alpha'].default_value = alpha
        if hasattr(m, 'surface_render_method'): m.surface_render_method = 'BLENDED'
        if hasattr(m, 'blend_method'): m.blend_method = 'BLEND'
    if emit:
        b.inputs['Emission Color'].default_value = (*emit, 1); b.inputs['Emission Strength'].default_value = emit_s
    return m
M = {'paint': mat('paint', (.55, .02, .015), .55, .22), 'trim': mat('trim', (.018, .018, .02), .2, .45),
     'under': mat('under', (.01, .01, .012), 0, .9), 'intake': mat('intake', (.006, .006, .007), 0, .7),
     'glass': mat('glass', (.008, .01, .012), .2, .04, alpha=.88), 'light': mat('light', (.35, .37, .4), .6, .08, emit=(.9, .95, 1), emit_s=.6),
     'tail': mat('tail', (.45, .01, .01), 0, .2, emit=(1, .05, .03), emit_s=1.2), 'louvre': mat('louvre', (.03, .03, .035), .3, .4),
     'interior': mat('interior', (.035, .03, .03), 0, .8), 'chrome': mat('chrome', (.8, .8, .82), 1, .15),
     'rubber': mat('rubber', (.02, .02, .022), 0, .85), 'liner': mat('liner', (.012, .012, .014), 0, .95)}
MAT_ORDER = list(M.keys())

def link(name, me):
    o = bpy.data.objects.new(name, me); bpy.context.scene.collection.objects.link(o); return o
def activate(o):
    bpy.ops.object.select_all(action='DESELECT'); o.select_set(True); bpy.context.view_layer.objects.active = o

# ---------------------------------------------------------------- body loft (right half, x >= 0)
N = 64
S = [0.5 - 0.5 * math.cos(math.pi * i / N) for i in range(N + 1)]      # denser at the nose and tail
bm = bmesh.new(); rows = []
for s in S:
    rows.append([bm.verts.new((x, y_of(s), z)) for x, z in section(s)])
K = len(rows[0])
mi = {n: i for i, n in enumerate(MAT_ORDER)}
for i in range(N):
    sm = (S[i] + S[i + 1]) / 2
    for k in range(K - 1):
        f = bm.faces.new((rows[i][k], rows[i][k + 1], rows[i + 1][k + 1], rows[i + 1][k]))
        f.material_index = mi[face_mat(sm, k)]
# nose and tail caps (half), so the mirrored body is closed
for row, mname in ((rows[0], 'trim'), (rows[-1], 'trim')):
    f = bm.faces.new(row); f.material_index = mi[mname]
me = bpy.data.meshes.new('body'); bm.to_mesh(me); bm.free()
body = link('body', me)
for m in M.values(): me.materials.append(m)
activate(body)
bpy.ops.object.mode_set(mode='EDIT'); bpy.ops.mesh.select_all(action='SELECT'); bpy.ops.mesh.normals_make_consistent(inside=False); bpy.ops.object.mode_set(mode='OBJECT')
mir = body.modifiers.new('mirror', 'MIRROR'); mir.use_clip = True; mir.use_mirror_merge = True
sub = body.modifiers.new('sub', 'SUBSURF'); sub.levels = 2; sub.render_levels = 2
bpy.ops.object.modifier_apply(modifier='mirror'); bpy.ops.object.modifier_apply(modifier='sub')

# wheel arches: cut, then a dark liner inside each
for s_ax in (SF, SR):
    y = y_of(s_ax)
    for sx in (1, -1):        # only the outer part of the body, so the cut never reaches the hood
        bpy.ops.mesh.primitive_cylinder_add(vertices=64, radius=WR + .04, depth=.6, location=(sx * (hw(s_ax) + .0), y, WR + .005), rotation=(0, math.pi / 2, 0))
        cut = bpy.context.active_object
        activate(body)
        bo = body.modifiers.new('arch', 'BOOLEAN'); bo.operation = 'DIFFERENCE'; bo.object = cut; bo.solver = 'EXACT'
        bpy.ops.object.modifier_apply(modifier='arch')
        bpy.data.objects.remove(cut)
    for sx in (1, -1):
        bm = bmesh.new(); seg = 40; r = WR + .045; x0, x1 = sx * (hw(s_ax) - .3), sx * (hw(s_ax) - .07)
        ring = []
        for j in range(seg + 1):
            a = math.pi * (-.12 + 1.24 * j / seg)                       # the upper part of a tube
            ring.append((bm.verts.new((x0, y + math.cos(a) * r, WR + .005 + math.sin(a) * r)), bm.verts.new((x1, y + math.cos(a) * r, WR + .005 + math.sin(a) * r))))
        for j in range(seg):
            a, b = ring[j], ring[j + 1]
            bm.faces.new((a[0], a[1], b[1], b[0]) if sx > 0 else (a[0], b[0], b[1], a[1]))
        lm = bpy.data.meshes.new('liner'); bm.to_mesh(lm); bm.free(); lo = link('liner', lm); lm.materials.append(M['liner'])

# cabin tub (dark, seen through the glass), mirrors, exhausts, splitter
parts = []
def box(name, size, loc, m, bevel=0.0, rot=(0, 0, 0)):
    bpy.ops.mesh.primitive_cube_add(size=1, location=loc, rotation=rot)
    o = bpy.context.active_object; o.name = name; o.scale = size; bpy.ops.object.transform_apply(scale=True, rotation=True)
    if bevel:
        bv = o.modifiers.new('b', 'BEVEL'); bv.width = bevel; bv.segments = 3; bpy.ops.object.modifier_apply(modifier='b')
    o.data.materials.append(m); parts.append(o); return o
box('tub', (1.5, (0.70 - .37) * L, .5), (0, y_of(.535), .62), M['interior'])
for sx in (1, -1):
    sm = .385
    box('mirror_arm', (.16, .05, .03), (sx * (hw(sm) * .8 + .08), y_of(sm), belt(sm) + .1), M['trim'], .008)
    box('mirror', (.07, .15, .085), (sx * (hw(sm) * .8 + .17), y_of(sm) + .02, belt(sm) + .14), M['paint'], .03)
    for dx in (.09, .2):
        bpy.ops.mesh.primitive_cylinder_add(vertices=24, radius=.045, depth=.12, location=(sx * dx, y_of(.99), zb(.99) + .09), rotation=(math.pi / 2, 0, 0))
        ex = bpy.context.active_object; ex.data.materials.append(M['chrome']); parts.append(ex)
    for k, dx in enumerate((.48, .7)):           # quad round tail lamps on the tail panel
        bpy.ops.mesh.primitive_cylinder_add(vertices=28, radius=.075, depth=.03, location=(sx * dx * hw(.99), y_of(1) + .01, belt(.99) - .1), rotation=(math.pi / 2, 0, 0))
        tl = bpy.context.active_object; tl.data.materials.append(M['tail']); parts.append(tl)
box('splitter', (W * .86, .22, .025), (0, y_of(.025), zb(.02) - .02), M['trim'], .006)

# ---------------------------------------------------------------- wheels (the game swaps in its detailed wheel)
root = bpy.data.objects.new('car', None); bpy.context.scene.collection.objects.link(root)
wheel_src = None
if WHEEL:
    before = set(bpy.data.objects); bpy.ops.import_scene.gltf(filepath=WHEEL)
    wheel_src = next(o for o in bpy.data.objects if o not in before and o.type == 'MESH')
    for o in [o for o in bpy.data.objects if o not in before and o != wheel_src]: bpy.data.objects.remove(o)
    wheel_src.parent = None; wheel_src.matrix_world = Matrix.Identity(4); bpy.context.scene.collection.objects.unlink(wheel_src) if wheel_src.name in bpy.context.scene.collection.objects else None
TW = .29
for idx, s_ax, sx in (('0_F', SF, 1), ('1_F', SF, -1), ('2', SR, 1), ('3', SR, -1)):
    wx = sx * (hw(s_ax) - TW / 2 - .035)
    piv = bpy.data.objects.new('wheelpiv_' + idx, None); bpy.context.scene.collection.objects.link(piv); piv.parent = root
    piv.location = (wx, y_of(s_ax), WR)
    spin = bpy.data.objects.new('wheel_' + idx, None); bpy.context.scene.collection.objects.link(spin); spin.parent = piv
    if wheel_src:
        w = link('wheel', wheel_src.data)
        sc = WR / .345; w.scale = (TW / .25 * (1 if sx > 0 else -1), sc, sc)       # wheel.glb: outer face +X
        w.parent = spin
    else:
        bpy.ops.mesh.primitive_cylinder_add(vertices=40, radius=WR, depth=TW, rotation=(0, math.pi / 2, 0))
        w = bpy.context.active_object; w.data.materials.append(M['rubber']); w.parent = spin; w.location = (0, 0, 0)
for o in [body] + parts + [o for o in bpy.data.objects if o.name.startswith('liner')]: o.parent = root
for o in [body] + parts:
    for p in o.data.polygons: p.use_smooth = o is body or p.use_smooth
mod = body.modifiers.new('wn', 'WEIGHTED_NORMAL'); mod.keep_sharp = True

tris = sum(sum(len(p.vertices) - 2 for p in o.data.polygons) for o in bpy.context.scene.objects if o.type == 'MESH')
print('supercar tris', tris)
bpy.ops.export_scene.gltf(filepath=OUT, export_format='GLB', export_yup=True, export_apply=True, export_animations=False)
print('wrote', OUT)
