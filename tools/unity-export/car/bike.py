# Original motorbikes for the Unity port: a sport bike, a scooter and a dirt bike, built from simple solids.
# glTF +Z forward (Blender -Y), origin on the ground at mid-wheelbase. Wheels are separate nodes named wheel_f /
# wheel_r with their origin at the hub (CarController spins them about X); the front fork is "wheelpiv_fork_F" so it
# steers. Body paint uses a material named "paint" (recoloured per bike).
# Usage: python3 bike.py -- <sport|scooter|dirt> <out.glb> [preview.png]
import bpy, bmesh, sys, math
args = sys.argv[sys.argv.index('--') + 1:]
KIND, OUT = args[0], args[1]
PREVIEW = args[2] if len(args) > 2 else None
bpy.ops.wm.read_factory_settings(use_empty=True)

def mat(name, col, metal=0., rough=.5):
    m = bpy.data.materials.new(name); m.use_nodes = True; b = m.node_tree.nodes['Principled BSDF']
    b.inputs['Base Color'].default_value = (*col, 1); b.inputs['Metallic'].default_value = metal; b.inputs['Roughness'].default_value = rough
    return m
M = {'paint': mat('paint', (.75, .05, .12), .35, .25), 'black': mat('black', (.02, .02, .022), .2, .5), 'tyre': mat('tyre', (.025, .025, .025), 0, .85),
     'chrome': mat('chrome', (.85, .85, .87), 1, .12), 'alloy': mat('alloy', (.45, .46, .48), .9, .3), 'seat': mat('seat', (.05, .045, .04), 0, .7),
     'glass': mat('glass', (.08, .1, .12), .2, .05), 'light': mat('light', (1, .95, .85), 0, .2), 'red': mat('redlight', (.8, .02, .02), 0, .3),
     'white': mat('whitepl', (.9, .9, .9), .1, .4)}
M['light'].node_tree.nodes['Principled BSDF'].inputs['Emission Color'].default_value = (1, .95, .8, 1)
M['light'].node_tree.nodes['Principled BSDF'].inputs['Emission Strength'].default_value = 2

S = {
    'sport':   dict(wb=1.42, rf=.31, rr=.31, tw=.12, tyreF=.12, tyreR=.17, seat=.82, rake=24),
    'scooter': dict(wb=1.30, rf=.22, rr=.22, tw=.10, tyreF=.10, tyreR=.11, seat=.78, rake=26),
    'dirt':    dict(wb=1.48, rf=.37, rr=.35, tw=.09, tyreF=.09, tyreR=.12, seat=.95, rake=26),
}[KIND]
WB = S['wb']; FY, RY = -WB / 2, WB / 2          # Blender -Y is forward
parts = []

def obj_from_bm(bm, name, m):
    me = bpy.data.meshes.new(name); bm.to_mesh(me); bm.free()
    o = bpy.data.objects.new(name, me); bpy.context.scene.collection.objects.link(o); me.materials.append(m); parts.append(o); return o

def box(name, size, loc, m, bevel=0., rot=(0, 0, 0)):
    bpy.ops.mesh.primitive_cube_add(size=1, location=loc, rotation=rot); o = bpy.context.active_object; o.name = name; o.scale = size
    bpy.ops.object.transform_apply(scale=True, rotation=True)
    if bevel: b = o.modifiers.new('b', 'BEVEL'); b.width = bevel; b.segments = 3; bpy.ops.object.modifier_apply(modifier='b')
    o.data.materials.append(m); parts.append(o); return o

def cyl(name, r, depth, loc, m, rot=(0, 0, 0), verts=20):
    bpy.ops.mesh.primitive_cylinder_add(radius=r, depth=depth, location=loc, rotation=rot, vertices=verts)
    o = bpy.context.active_object; o.name = name; bpy.ops.object.transform_apply(rotation=True)
    o.data.materials.append(m); parts.append(o); return o

def tube(name, a, b, r, m, verts=10):
    ax, ay, az = a; bx, by, bz = b; dx, dy, dz = bx - ax, by - ay, bz - az; L = math.sqrt(dx * dx + dy * dy + dz * dz)
    bpy.ops.mesh.primitive_cylinder_add(radius=r, depth=L, location=((ax + bx) / 2, (ay + by) / 2, (az + bz) / 2), vertices=verts)
    o = bpy.context.active_object; o.name = name
    o.rotation_mode = 'QUATERNION'
    from mathutils import Vector
    o.rotation_quaternion = Vector((0, 0, 1)).rotation_difference(Vector((dx, dy, dz)).normalized())
    bpy.ops.object.transform_apply(rotation=True); o.data.materials.append(m); parts.append(o); return o

def blob(name, size, loc, m, rot=(0, 0, 0)):
    bpy.ops.mesh.primitive_uv_sphere_add(radius=1, location=loc, rotation=rot, segments=24, ring_count=12)
    o = bpy.context.active_object; o.name = name; o.scale = size; bpy.ops.object.transform_apply(scale=True, rotation=True)
    for p in o.data.polygons: p.use_smooth = True
    o.data.materials.append(m); parts.append(o); return o

def wheel(name, y, r, tw, spokes):
    # tyre (torus) + rim + hub; origin at the hub so it spins about X
    bpy.ops.mesh.primitive_torus_add(major_radius=r - tw / 2, minor_radius=tw / 2, major_segments=40, minor_segments=12, location=(0, 0, 0), rotation=(0, math.pi / 2, 0))
    t = bpy.context.active_object; bpy.ops.object.transform_apply(rotation=True); t.data.materials.append(M['tyre'])
    for p in t.data.polygons: p.use_smooth = True
    bpy.ops.mesh.primitive_cylinder_add(radius=r - tw * .95, depth=tw * .55, rotation=(0, math.pi / 2, 0), vertices=32)
    rim = bpy.context.active_object; bpy.ops.object.transform_apply(rotation=True); rim.data.materials.append(M['alloy'])
    bpy.ops.mesh.primitive_cylinder_add(radius=.05, depth=tw * 1.4, rotation=(0, math.pi / 2, 0), vertices=16)
    hub = bpy.context.active_object; bpy.ops.object.transform_apply(rotation=True); hub.data.materials.append(M['alloy'])
    objs = [t, rim, hub]
    for k in range(spokes):
        a = k / spokes * math.pi * 2
        bpy.ops.mesh.primitive_cube_add(size=1, location=(0, math.cos(a) * (r - tw) * .5, math.sin(a) * (r - tw) * .5), rotation=(a, 0, 0))
        s = bpy.context.active_object; s.scale = (.03, .025, (r - tw) * .95); bpy.ops.object.transform_apply(scale=True, rotation=True)
        s.data.materials.append(M['alloy']); objs.append(s)
    bpy.ops.object.select_all(action='DESELECT')
    for o in objs: o.select_set(True)
    bpy.context.view_layer.objects.active = t; bpy.ops.object.join()
    t.name = name; t.location = (0, y, r)
    return t

rake = math.radians(S['rake'])
wf = wheel('wheel_f', FY, S['rf'], S['tyreF'], 5 if KIND == 'sport' else 6)
wr = wheel('wheel_r', RY, S['rr'], S['tyreR'], 5 if KIND == 'sport' else 6)
# front fork pivot: an empty at the steering head; fork legs + front wheel hang from it
head = (0, FY + .32 if KIND != 'scooter' else FY + .2, S['seat'] + (.12 if KIND == 'sport' else .2 if KIND == 'dirt' else .05))
piv = bpy.data.objects.new('wheelpiv_fork_F', None); bpy.context.scene.collection.objects.link(piv); piv.location = head
piv.rotation_euler = (-rake, 0, 0)
fork = []
for x in (-.085, .085):
    fork.append(tube('fork', (x, FY, S['rf']), (x, head[1], head[2]), .03 if KIND != 'dirt' else .035, M['chrome' if KIND != 'sport' else 'alloy']))
bar_z = head[2] + (.02 if KIND == 'sport' else .16)
fork.append(tube('bar', (-.36 if KIND != 'sport' else -.3, head[1] + .05, bar_z), (.36 if KIND != 'sport' else .3, head[1] + .05, bar_z), .016, M['black']))
for x in (-.33, .33) if KIND != 'sport' else (-.27, .27):
    fork.append(cyl('grip', .022, .11, (x * 1.05, head[1] + .05, bar_z), M['seat'], rot=(0, math.pi / 2, 0)))

# rear swingarm
for x in (-.1, .1): tube('swing', (x, RY, S['rr']), (x, .05, S['rr'] + .12), .028, M['alloy' if KIND != 'scooter' else 'black'])

if KIND == 'sport':
    # frame spars, tank, fairing with headlight and screen, seat, tail, exhaust, engine
    for x in (-.13, .13): tube('spar', (x, head[1] + .05, head[2] - .05), (x, .1, .45), .035, M['alloy'])
    box('engine', (.32, .45, .34), (0, -.05, .38), M['black'], .05)
    blob('tank', (.16, .3, .12), (0, -.1, .9), M['paint'])
    blob('fairing', (.16, .4, .17), (0, FY + .45, .8), M['paint'], rot=(math.radians(-22), 0, 0))
    for x in (-.12, .12): blob('sidepanel', (.05, .42, .16), (x, -.08, .6), M['paint'], rot=(math.radians(-10), 0, 0))
    blob('belly', (.14, .36, .07), (0, -.02, .25), M['paint'])
    box('screen', (.22, .2, .012), (0, FY + .3, .98), M['glass'], .006, rot=(math.radians(-58), 0, 0))
    for x in (-.05, .05): blob('lamp', (.04, .03, .03), (x, FY + .1, .8), M['light'])
    box('seat', (.24, .42, .07), (0, .3, .84), M['seat'], .03, rot=(math.radians(-6), 0, 0))
    blob('tail', (.1, .34, .07), (0, .6, .92), M['paint'], rot=(math.radians(-14), 0, 0))
    box('taillight', (.12, .02, .04), (0, .92, .93), M['red'], .01)
    tube('exhaust', (.12, .1, .28), (.15, .7, .55), .05, M['chrome'], 16)
    for x in (-.17, .17): box('peg', (.07, .03, .03), (x, .28, .36), M['alloy'])
elif KIND == 'scooter':
    # step-through body: apron, floorboard, round rear body with the seat
    blob('apron', (.24, .14, .42), (0, FY + .3, .62), M['paint'], rot=(math.radians(14), 0, 0))
    box('floor', (.34, .62, .06), (0, -.02, .3), M['black'], .02)
    blob('body', (.27, .48, .27), (0, .38, .5), M['paint'])
    box('seat', (.27, .58, .1), (0, .28, .8), M['seat'], .05)
    blob('headset', (.18, .12, .1), (0, head[1] + .04, bar_z + .04), M['paint'])
    blob('lamp', (.08, .03, .07), (0, head[1] - .06, bar_z + .04), M['light'])
    blob('fender', (.12, .3, .1), (0, FY, S['rf'] + .14), M['paint'])
    box('taillight', (.14, .02, .05), (0, .88, .62), M['red'], .01)
    tube('exhaust', (.13, .2, .2), (.15, .62, .3), .04, M['chrome'], 16)
    box('rack', (.22, .2, .02), (0, .62, .9), M['chrome'], .01)
else:
    # dirt bike: thin frame, high fenders, number plate, slim seat, upswept pipe
    for x in (-.1, .1): tube('spar', (x, head[1] + .05, head[2] - .08), (x, .2, .35), .025, M['alloy'])
    tube('down', (0, head[1] + .05, head[2] - .12), (0, -.1, .3), .03, M['alloy'])
    box('engine', (.28, .36, .3), (0, -.02, .4), M['black'], .04)
    blob('tank', (.17, .28, .13), (0, -.12, .93), M['paint'])
    box('seat', (.2, .78, .08), (0, .3, .96), M['seat'], .03, rot=(math.radians(-4), 0, 0))
    for x in (-.11, .11): box('side', (.03, .3, .14), (x, .4, .86), M['paint'], .02)
    box('ffender', (.12, .4, .02), (0, FY - .04, S['rf'] * 2 + .05), M['white'], .01, rot=(math.radians(-6), 0, 0))
    box('rfender', (.15, .5, .025), (0, RY - .15, S['rr'] * 2 + .22), M['white'], .01, rot=(math.radians(14), 0, 0))
    box('plate', (.26, .03, .2), (0, head[1] - .08, head[2] - .02), M['white'], .02, rot=(math.radians(-20), 0, 0))
    tube('exhaust', (.12, .0, .45), (.14, .75, .78), .04, M['chrome'], 16)

# parent the fork, front wheel to the steering pivot (keeping world transforms)
for o in fork + [wf]:
    mw = o.matrix_world.copy(); o.parent = piv; o.matrix_world = mw

# join the static body parts into one mesh per material set (fewer draw calls)
body = [p for p in parts if p not in fork and p not in (wf, wr)]
bpy.ops.object.select_all(action='DESELECT')
for o in body: o.select_set(True)
bpy.context.view_layer.objects.active = body[0]; bpy.ops.object.join(); body[0].name = 'body'
bpy.ops.object.select_all(action='DESELECT')
for o in fork: o.select_set(True)
bpy.context.view_layer.objects.active = fork[0]; bpy.ops.object.join(); fork[0].name = 'fork'

if PREVIEW:
    sc = bpy.context.scene
    sc.render.engine = 'CYCLES'; sc.cycles.device = 'CPU'; sc.cycles.samples = 48; sc.cycles.use_denoising = True
    sc.render.resolution_x, sc.render.resolution_y = 900, 600
    w = bpy.data.worlds.new('w'); sc.world = w; w.use_nodes = True; w.node_tree.nodes['Background'].inputs[0].default_value = (.55, .62, .72, 1); w.node_tree.nodes['Background'].inputs[1].default_value = .8
    bpy.ops.mesh.primitive_plane_add(size=20); fl = bpy.context.active_object; fl.data.materials.append(mat('floor', (.35, .36, .38), 0, .8))
    sun = bpy.data.lights.new('sun', 'SUN'); sun.energy = 3.5; so = bpy.data.objects.new('sun', sun); sc.collection.objects.link(so); so.rotation_euler = (math.radians(40), math.radians(10), math.radians(-40))
    cam = bpy.data.cameras.new('c'); cam.lens = 50; co = bpy.data.objects.new('c', cam); sc.collection.objects.link(co); sc.camera = co
    co.location = (3.3, -2.3, 1.35)
    from mathutils import Vector
    co.rotation_euler = (Vector((0, 0, .55)) - co.location).to_track_quat('-Z', 'Y').to_euler()
    sc.render.filepath = PREVIEW; bpy.ops.render.render(write_still=True)
    fl.select_set(True); bpy.ops.object.select_all(action='DESELECT'); bpy.data.objects.remove(fl)

bpy.ops.object.select_all(action='SELECT')
for o in list(bpy.context.selected_objects):
    if o.type in ('LIGHT', 'CAMERA'): o.select_set(False)
bpy.ops.export_scene.gltf(filepath=OUT, export_format='GLB', use_selection=True, export_yup=True, export_apply=True)
print('wrote', OUT)
