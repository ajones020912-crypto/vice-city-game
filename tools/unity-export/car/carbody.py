# Original car bodies for the Unity port (no real makes): supercar (Italian-style mid-engine proportions: low nose,
# cab-forward glasshouse, side intakes ahead of wide rear haunches, ducktail, quad tail lamps), sedan, taxi, suv.
# Each body is lofted from cross-sections (half body, mirrored), subdivided, and the wheel arches are cut out.
# Layout matches the game's car GLBs: glTF +Z forward, origin on the ground midway between the axles, wheel pivots
# wheelpiv_0_F / 1_F / 2 / 3 with spinning children wheel_*, body paint material "paint".
# Usage: python3 carbody.py -- <kind> <out.glb> [<wheel.glb>]
import bpy, bmesh, sys, math
from mathutils import Vector, Matrix

args = sys.argv[sys.argv.index('--') + 1:]
KIND, OUT = args[0], args[1]; WHEEL = args[2] if len(args) > 2 else None

def ss(a, b, x):
    t = max(0.0, min(1.0, (x - a) / (b - a))); return t * t * (3 - 2 * t)
def keyed(keys, s):
    if s <= keys[0][0]: return keys[0][1]
    for (s0, v0), (s1, v1) in zip(keys, keys[1:]):
        if s <= s1:
            t = (s - s0) / (s1 - s0); t = t * t * (3 - 2 * t); return v0 + (v1 - v0) * t
    return keys[-1][1]
def bump(c, w, s): return math.exp(-((s - c) / w) ** 2)

SEDAN = dict(L=4.78, W=1.86, WB=2.80, WR=.335, SF=.19, TW=.235, paint=(.06, .16, .32),
    hw=[(0, .80), (.05, .93), (.18, .985), (.5, 1.0), (.82, .99), (.95, .95), (1, .87)],
    zb=[(0, .30), (.05, .22), (.94, .22), (1, .36)],
    belt=[(0, .60), (.05, .70), (.18, .78), (.33, .85), (.6, .89), (.85, .92), (1, .88)], bumps=(.025, .02),
    top=[(0, .66), (.05, .76), (.2, .83), (.315, .90), (.335, .95), (.45, 1.40), (.53, 1.46), (.66, 1.44), (.75, 1.28),
         (.80, 1.06), (.85, 1.02), (.96, 1.0), (1, .90)],
    cab=(.31, .37, .76, .83), cab5=.80, cab6=.62,
    side4=(.375, .755), side5=(.35, .775), pillars=[(.54, .565)], roofglass=[(.335, .45), (.665, .80)],
    head=(.015, .06, (3, 4)), tail=(.958, (3, 4)), rocker=None, grille=.03, rear=.988, louvre=[], intake=None)
DESIGNS = {
 'supercar': dict(L=4.56, W=1.99, WB=2.66, WR=.36, SF=.215, TW=.29, paint=(.55, .02, .015),
    hw=[(0, .66), (.05, .84), (.2, .93), (.34, .925), (.5, .9), (.66, .955), (.8, .995), (.93, .975), (1, .9)],
    zb=[(0, .22), (.05, .15), (.93, .15), (1, .30)],
    belt=[(0, .40), (.06, .53), (.2, .63), (.36, .67), (.55, .73), (.72, .82), (.9, .84), (1, .80)], bumps=(.17, .06),
    top=[(0, .42), (.05, .56), (.2, .69), (.33, .745), (.365, .79), (.47, 1.10), (.545, 1.155), (.62, 1.13),
         (.70, 1.02), (.78, .925), (.9, .91), (.965, .935), (1, .86)],
    cab=(.33, .39, .66, .76), cab5=.80, cab6=.57,
    side4=(.40, .67), side5=(.375, .695), pillars=[], roofglass=[(.365, .47), (.625, .70)],
    head=(.025, .075, (3,)), tail=(.972, (3,)), rocker=(.26, .74), grille=.035, rear=.962, louvre=[(.76, .88)],
    intake=(.585, .615, .685, .71)),
 'sedan': SEDAN,
 'taxi': dict(SEDAN, paint=(.95, .68, .05)),
 'suv': dict(L=4.85, W=1.95, WB=2.90, WR=.385, SF=.185, TW=.255, paint=(.12, .13, .14),
    hw=[(0, .86), (.04, .95), (.15, .99), (.5, 1.0), (.9, .99), (1, .94)],
    zb=[(0, .44), (.04, .37), (.95, .37), (1, .46)],
    belt=[(0, .86), (.05, .98), (.18, 1.05), (.33, 1.09), (.7, 1.13), (1, 1.11)], bumps=(.02, .02),
    top=[(0, .92), (.04, 1.05), (.18, 1.13), (.30, 1.19), (.325, 1.24), (.41, 1.74), (.47, 1.80), (.9, 1.79), (.955, 1.72),
         (.985, 1.32), (1, 1.14)],
    cab=(.30, .35, .955, .99), cab5=.86, cab6=.70,
    side4=(.35, .93), side5=(.335, .945), pillars=[(.525, .55), (.755, .78)], roofglass=[(.325, .41), (.958, .985)],
    head=(.008, .045, (3, 4)), tail=(.972, (3, 4)), rocker=(0, 1), grille=.025, rear=.99, louvre=[], intake=None),
}
D = DESIGNS[KIND]
L, W, WB, WR, SF, TW = D['L'], D['W'], D['WB'], D['WR'], D['SF'], D['TW']
SR = SF + WB / L
Y0 = -L / 2 + (SF + SR) / 2 * L
def y_of(s): return -L / 2 + s * L - Y0          # front (s = 0) towards -Y = glTF +Z
def hw(s): return keyed(D['hw'], s) * W / 2 / max(v for _, v in D['hw'])
def zb(s): return keyed(D['zb'], s)
def belt(s): return keyed(D['belt'], s) + D['bumps'][0] * bump(SF, .085, s) + D['bumps'][1] * bump(SR, .09, s)
def top(s): return keyed(D['top'], s)
def cab(s): a0, a1, b0, b1 = D['cab']; return ss(a0, a1, s) * (1 - ss(b0, b1, s))
def intake(s):
    if not D['intake']: return 0
    a0, a1, b0, b1 = D['intake']; return ss(a0, a1, s) * (1 - ss(b0, b1, s))

def section(s):
    h, b0, bt, tp, c = hw(s), zb(s), belt(s), top(s), cab(s)
    pin = 1 - .085 * intake(s)
    pts = [(0, b0), (h * .86, b0), (h * .985, b0 + .09), (h * pin, b0 + (bt - b0) * .55), (h * .975, bt)]
    deck5, deck6 = (h * .78, bt + (tp - bt) * .5), (h * .42, bt + (tp - bt) * .9)
    cab5, cab6 = (min(h * .92, D['cab5']), bt + .035), (D['cab6'], tp - .055)
    lerp = lambda a, b, t: (a[0] + (b[0] - a[0]) * t, a[1] + (b[1] - a[1]) * t)
    pts += [lerp(deck5, cab5, c), lerp(deck6, cab6, c), (0, tp)]
    return pts

def inr(s, r): return r[0] < s < r[1]
def face_mat(s, k):
    c = cab(s)
    h0, h1, hk = D['head']; ts, tk = D['tail']
    if k == 0: return 'under'
    if k == 1: return 'trim' if (s < .045 or s > .935 or (D['rocker'] and inr(s, D['rocker']))) else 'paint'
    if k == 2: return 'trim' if (s < D['grille'] or s > D['rear']) else 'paint'
    if k in hk and h0 < s < h1: return 'light'
    if k in tk and s > ts: return 'tail'
    if k == 3: return 'intake' if intake(s) > .5 else 'paint'
    if k in (4, 5):
        lo, hi = D['side4'] if k == 4 else D['side5']
        if c > .5 and lo < s < hi and not any(inr(s, p) for p in D['pillars']): return 'glass'
        return 'paint'
    if k == 6:
        if any(inr(s, r) for r in D['roofglass']): return 'glass'
        if any(inr(s, r) for r in D['louvre']): return 'louvre'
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
M = {'paint': mat('paint', D['paint'], .55, .22), 'trim': mat('trim', (.018, .018, .02), .2, .45),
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
for row, mname in ((rows[0], 'trim'), (rows[-1], 'trim' if KIND == 'supercar' else 'paint')):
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
cs, ce = D['cab'][1], D['cab'][2]
box('tub', (W * .74, (ce - cs - .09) * L, .4), (0, y_of((cs + ce) / 2 - .01), belt(.5) - .06), M['interior'])
sm = D['side5'][0] + .02
for sx in (1, -1):
    box('mirror_arm', (.16, .05, .03), (sx * (hw(sm) * .8 + .08), y_of(sm), belt(sm) + .1), M['trim'], .008)
    box('mirror', (.07, .15, .085), (sx * (hw(sm) * .8 + .17), y_of(sm) + .02, belt(sm) + .14), M['paint'], .03)
if KIND == 'supercar':
    for sx in (1, -1):
        for dx in (.09, .2):
            bpy.ops.mesh.primitive_cylinder_add(vertices=24, radius=.045, depth=.12, location=(sx * dx, y_of(.99), zb(.99) + .09), rotation=(math.pi / 2, 0, 0))
            ex = bpy.context.active_object; ex.data.materials.append(M['chrome']); parts.append(ex)
        for dx in (.48, .7):           # quad round tail lamps on the tail panel
            bpy.ops.mesh.primitive_cylinder_add(vertices=28, radius=.075, depth=.03, location=(sx * dx * hw(.99), y_of(1) + .01, belt(.99) - .1), rotation=(math.pi / 2, 0, 0))
            tl = bpy.context.active_object; tl.data.materials.append(M['tail']); parts.append(tl)
    box('splitter', (W * .86, .22, .025), (0, y_of(.025), zb(.02) - .02), M['trim'], .006)
else:
    # bumpers' dark lower lips, door handles, exhaust
    box('lip_f', (W * .8, .12, .05), (0, y_of(.012), zb(.012) + .02), M['trim'], .01)
    for sx in (1, -1):
        for hs in ((.47, .66) if KIND != 'suv' else (.47, .68)):
            box('handle', (.02, .16, .035), (sx * (hw(hs) * .985 + .004), y_of(hs), belt(hs) - .07), M['trim'], .008)
    bpy.ops.mesh.primitive_cylinder_add(vertices=20, radius=.035, depth=.1, location=(.45, y_of(.995), zb(.99) + .05), rotation=(math.pi / 2, 0, 0))
    ex = bpy.context.active_object; ex.data.materials.append(M['chrome']); parts.append(ex)
if KIND == 'taxi':
    rs = .56
    box('taxi_sign', (.62, .26, .17), (0, y_of(rs), top(rs) + .09), M['light'], .03)
    box('taxi_base', (.68, .3, .03), (0, y_of(rs), top(rs) + .005), M['trim'], .01)
    for sx in (1, -1):
        for j in range(18):
            s0 = .40 + j * .022
            box('check', (.012, .1, .045), (sx * (hw(s0) * .99), y_of(s0) + .05, zb(s0) + (belt(s0) - zb(s0)) * .62 + (.045 if j % 2 else 0)), M['trim'])
if KIND == 'suv':
    for sx in (1, -1):
        box('rail', (.045, (.88 - .42) * L, .045), (sx * .58, y_of(.65), 1.83), M['trim'], .012)

# ---------------------------------------------------------------- wheels (the game swaps in its detailed wheel)
root = bpy.data.objects.new('car', None); bpy.context.scene.collection.objects.link(root)
wheel_src = None
if WHEEL:
    before = set(bpy.data.objects); bpy.ops.import_scene.gltf(filepath=WHEEL)
    wheel_src = next(o for o in bpy.data.objects if o not in before and o.type == 'MESH')
    for o in [o for o in bpy.data.objects if o not in before and o != wheel_src]: bpy.data.objects.remove(o)
    wheel_src.parent = None; wheel_src.matrix_world = Matrix.Identity(4); bpy.context.scene.collection.objects.unlink(wheel_src) if wheel_src.name in bpy.context.scene.collection.objects else None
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
print(KIND, 'tris', tris)
bpy.ops.export_scene.gltf(filepath=OUT, export_format='GLB', export_yup=True, export_apply=True, export_animations=False)
print('wrote', OUT)
