# Blender (bpy) conversion of Khronos CarConcept (CC-BY 4.0) into the game's car layout:
# glTF +Z forward, +Y up, wheel pivots wheelpiv_<i>[_F] with spinning children wheel_<i>[_F], origin midway between
# the axles on the ground, body paint material "paint" (recoloured per car). Khronos logo texture removed.
import bpy, sys, math, mathutils, bmesh
args = sys.argv[sys.argv.index('--') + 1:]
src, out, L_target, wb_target = args[0], args[1], float(args[2]), float(args[3])
bpy.ops.wm.read_factory_settings(use_empty=True)
bpy.ops.import_scene.gltf(filepath=src)
objs = [o for o in bpy.context.scene.objects]
def by(name): return bpy.data.objects.get(name)
# 1) drop heavy / logo / hidden parts
drop = ['BodyWindshieldWipers', 'License Plate', 'InteriorPedalAccel', 'InteriorPedalAccelArm', 'InteriorPedalBrake', 'InteriorPedalBrakeArm',
        'InteriorSteeringEmblem', 'BodyHoodInterior01', 'BodyHoodInterior02', 'BodyHoodUnder', 'InteriorRearHatch', 'Engine', 'Axles', 'InteriorCage']
for n in drop:
    o = by(n)
    if o: bpy.data.objects.remove(o, do_unlink=True)
# any material still sampling the Khronos logo: replace the image with a flat dark colour
for m in bpy.data.materials:
    if not m.use_nodes: continue
    for nd in list(m.node_tree.nodes):
        if nd.type == 'TEX_IMAGE' and nd.image and 'Khronos' in nd.image.name:
            for l in list(nd.outputs[0].links):
                sock = l.to_socket
                m.node_tree.links.remove(l)
                if hasattr(sock, 'default_value') and len(getattr(sock, 'default_value', [])) == 4: sock.default_value = (0.05, 0.05, 0.055, 1)
            m.node_tree.nodes.remove(nd)
for im in list(bpy.data.images):
    if 'Khronos' in im.name: bpy.data.images.remove(im)
# the tyre sidewall texture carries the Khronos / 3D Commerce logos: replace it with plain dark rubber
for im in bpy.data.images:
    if 'Tireside_C' in im.name:
        w, h = im.size; im.pixels[:] = [0.12, 0.12, 0.12, 1.0] * (w * h); im.update()
# 2) materials: paint / trim / glass
for m in bpy.data.materials:
    n = m.name
    if n.startswith('Paint 1'): m.name = 'paint'
    elif n.startswith('Paint 2'): m.name = 'trim'
for o in bpy.context.scene.objects:
    if o.type != 'MESH': continue
    for s in o.material_slots:
        if s.material and s.material.name.startswith('paint.'): s.material = bpy.data.materials['paint']
glass = bpy.data.materials.get('Glass')
if glass and glass.use_nodes:
    b = next((n for n in glass.node_tree.nodes if n.type == 'BSDF_PRINCIPLED'), None)
    if b:
        for k in ('Transmission Weight', 'Transmission'):
            if k in b.inputs: b.inputs[k].default_value = 0
        b.inputs['Base Color'].default_value = (0.02, 0.025, 0.03, 1)
        b.inputs['Alpha'].default_value = 0.42
        b.inputs['Roughness'].default_value = 0.02
        b.inputs['Metallic'].default_value = 0.0
    glass.blend_method = 'BLEND' if hasattr(glass, 'blend_method') else None
trim = bpy.data.materials.get('trim')
if trim and trim.use_nodes:
    b = next((n for n in trim.node_tree.nodes if n.type == 'BSDF_PRINCIPLED'), None)
    if b:
        for l in list(b.inputs['Base Color'].links): trim.node_tree.links.remove(l)
        b.inputs['Base Color'].default_value = (0.025, 0.027, 0.03, 1)
# 3) simplify dense meshes
def decimate(o, ratio):
    md = o.modifiers.new('dec', 'DECIMATE'); md.ratio = ratio
    bpy.context.view_layer.objects.active = o; bpy.ops.object.modifier_apply(modifier=md.name)
for o in list(bpy.context.scene.objects):
    if o.type != 'MESH': continue
    nt = sum(len(p.vertices) - 2 for p in o.data.polygons)
    if 'Rim' in o.name: decimate(o, 0.12)
    elif 'BrakePad' in o.name: decimate(o, 0.15)
    elif o.name.startswith('Interior') and nt > 800: decimate(o, 0.3)
    elif 'Window' in o.name or 'windshield' in o.name.lower() or 'Rearwindow' in o.name: decimate(o, 0.3)
    elif nt > 8000: decimate(o, 0.3)
    elif nt > 3000: decimate(o, 0.45)
    elif nt > 1500: decimate(o, 0.6)
# 4) world-space bounds: the car's length axis and front
bpy.context.view_layer.update()
wheels = {n: by(n) for n in ('WheelFrontL', 'WheelFrontR', 'WheelRearL', 'WheelRearR')}
wc = {n: o.matrix_world.translation.copy() for n, o in wheels.items()}
front = (wc['WheelFrontL'] + wc['WheelFrontR']) / 2; rear = (wc['WheelRearL'] + wc['WheelRearR']) / 2
fwd = (front - rear); wb = fwd.length; fwd.normalize()
pts = []
for o in bpy.context.scene.objects:
    if o.type == 'MESH':
        for v in o.bound_box: pts.append(o.matrix_world @ mathutils.Vector(v))
zmin = min(p.z for p in pts)
print('wheelbase', wb, 'fwd', fwd, 'zmin', zmin)
# 5) root: centre between axles at ground level, rotate so front -> Blender -Y (glTF +Z), scale to the game wheelbase
root = bpy.data.objects.new('carRoot', None); bpy.context.scene.collection.objects.link(root)
centre = (front + rear) / 2; centre.z = zmin
yaw = math.atan2(fwd.x, -fwd.y)   # angle that turns fwd onto -Y
k = wb_target / wb
for o in list(bpy.context.scene.objects):
    if o.parent is None and o is not root:
        mw = o.matrix_world.copy(); o.parent = root; o.matrix_world = mw
root.matrix_world = (mathutils.Matrix.Scale(k, 4) @ mathutils.Matrix.Rotation(yaw, 4, 'Z') @ mathutils.Matrix.Translation(-centre))
bpy.context.view_layer.update()
# 6) wheel rigs: wheelpiv (steers) -> wheel (spins); brake pads stay on the pivot
names = {'WheelFrontR': '0_F', 'WheelFrontL': '1_F', 'WheelRearR': '2', 'WheelRearL': '3'}
for wn, idx in names.items():
    w = wheels[wn]; c = w.matrix_world.translation.copy()
    piv = bpy.data.objects.new('wheelpiv_' + idx, None); bpy.context.scene.collection.objects.link(piv)
    piv.parent = root; piv.matrix_world = mathutils.Matrix.Translation(c)
    spin = bpy.data.objects.new('wheel_' + idx, None); bpy.context.scene.collection.objects.link(spin)
    spin.parent = piv; spin.matrix_world = mathutils.Matrix.Translation(c)
    for ch in list(w.children):
        mw = ch.matrix_world.copy(); ch.parent = piv if 'BrakePad' in ch.name else spin; ch.matrix_world = mw
    print(wn, '->', idx, 'at', [round(x, 3) for x in c])
# glTF +X is Blender +X: check that wheel 0_F (game right-front, glTF x>0) is on +X
bpy.context.view_layer.update()
p0 = by('wheelpiv_0_F').matrix_world.translation
if p0.x < 0:
    for a, b in (('wheelpiv_0_F', 'wheelpiv_1_F'), ('wheelpiv_2', 'wheelpiv_3')):
        A, B = by(a), by(b); A.name, B.name = 'tmp', a; A.name = b
    for a, b in (('wheel_0_F', 'wheel_1_F'), ('wheel_2', 'wheel_3')):
        A, B = by(a), by(b); A.name, B.name = 'tmp', a; A.name = b
for w in wheels.values(): bpy.data.objects.remove(w, do_unlink=True)
# 7) textures: max 1024
for im in bpy.data.images:
    if im.size[0] > 1024: im.scale(1024, max(1, int(im.size[1] * 1024 / im.size[0])))
tris = sum(sum(len(p.vertices) - 2 for p in o.data.polygons) for o in bpy.context.scene.objects if o.type == 'MESH')
print('tris', tris, 'length', max(p.y for p in [root.matrix_world @ mathutils.Vector((0, 0, 0))]))
bpy.ops.export_scene.gltf(filepath=out, export_format='GLB', export_image_format='JPEG', export_jpeg_quality=85, export_apply=True,
                          export_animations=False, export_yup=True)
print('wrote', out)
