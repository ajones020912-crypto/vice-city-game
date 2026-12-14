# Microsoft Rocketbox avatar (MIT) -> game-rig GLB for the Unity port.
# The game's HumanRig drives joints named hips / spine / headP / shL elL shR elR / hpL knL hpR knR whose rest
# rotation is identity (local Euler angles are written directly), arms hanging down, facing +Z (glTF), feet at 0.
# Usage: python rb2glb.py -- <avatar.fbx> <textures dir> <out.glb> [texture size]
import bpy, sys, os, math
from mathutils import Vector, Matrix
args = sys.argv[sys.argv.index('--') + 1:]
fbx, texdir, out = args[0], args[1], args[2]
size = int(args[3]) if len(args) > 3 else 1024
bpy.ops.wm.read_factory_settings(use_empty=True)
bpy.ops.import_scene.fbx(filepath=fbx)
for o in list(bpy.data.objects):
    if o.type == 'EMPTY': bpy.data.objects.remove(o)
for o in bpy.data.objects: o.animation_data_clear()
for a in list(bpy.data.actions): bpy.data.actions.remove(a)
arm = next(o for o in bpy.data.objects if o.type == 'ARMATURE')
mesh = next(o for o in bpy.data.objects if o.type == 'MESH')
bpy.ops.object.select_all(action='SELECT'); bpy.context.view_layer.objects.active = arm
bpy.ops.object.transform_apply(location=True, rotation=True, scale=True)

# scale to metres (feet at 0, ~1.8 m tall)
zs = [(mesh.matrix_world @ v.co).z for v in mesh.data.vertices]
h = max(zs) - min(zs); s = 1.0 if h < 3 else 0.01
if s != 1.0:
    for o in (arm, mesh): o.scale = (s, s, s)
    bpy.ops.object.transform_apply(location=False, rotation=False, scale=True)
zs = [(mesh.matrix_world @ v.co).z for v in mesh.data.vertices]; z0 = min(zs)
for o in (arm, mesh): o.location.z -= z0
bpy.ops.object.transform_apply(location=True, rotation=False, scale=False)

B = lambda n: arm.pose.bones.get('Bip01 ' + n)
# facing: the toes point forward
foot = arm.data.bones['Bip01 L Foot']; fwd = (foot.tail_local - foot.head_local); fwd.z = 0; fwd.normalize()
print('forward', fwd)

# 1) pose the arms straight down (the game rig's rest pose), bake it into the mesh, make it the rest pose
bpy.context.view_layer.objects.active = arm; bpy.ops.object.mode_set(mode='POSE')
def point_down(name, child, out):
    pb = B(name); bpy.context.view_layer.update()
    head = pb.head.copy(); tip = B(child).head.copy()
    d = (tip - head).normalized()
    side = Vector((d.x, d.y, 0)); 
    t = Vector((0, 0, -1)) + out
    q = d.rotation_difference(t.normalized())
    pb.matrix = Matrix.Translation(head) @ q.to_matrix().to_4x4() @ Matrix.Translation(-head) @ pb.matrix
    bpy.context.view_layer.update()
for sd in ('L', 'R'):
    lat = B(sd + ' UpperArm').head.copy(); lat.z = 0; lat = lat - lat.project(fwd); lat.normalize()
    point_down(sd + ' UpperArm', sd + ' Forearm', lat * 0.035)
    point_down(sd + ' Forearm', sd + ' Hand', lat * 0.02 + fwd * 0.06)
bpy.ops.object.mode_set(mode='OBJECT')
dg = bpy.context.evaluated_depsgraph_get()
baked = bpy.data.meshes.new_from_object(mesh.evaluated_get(dg), preserve_all_data_layers=True, depsgraph=dg)
old = mesh.data; mesh.data = baked; bpy.data.meshes.remove(old)
bpy.context.view_layer.objects.active = arm; bpy.ops.object.mode_set(mode='POSE')
bpy.ops.pose.select_all(action='SELECT'); bpy.ops.pose.armature_apply(selected=False)
bpy.ops.object.mode_set(mode='OBJECT')

# 2) identity-oriented joints: every bone points straight up with no roll; legs hang off the pelvis
# the game rig's "L" joints sit at -X in glTF (the character's right), so Rocketbox's R side gets the L names
REN = {'Pelvis': 'hips', 'Spine': 'spine', 'Head': 'headP', 'R UpperArm': 'shL', 'R Forearm': 'elL', 'L UpperArm': 'shR', 'L Forearm': 'elR',
       'R Thigh': 'hpL', 'R Calf': 'knL', 'L Thigh': 'hpR', 'L Calf': 'knR'}
bpy.context.view_layer.objects.active = arm; bpy.ops.object.mode_set(mode='EDIT')
eb = arm.data.edit_bones
for b in eb: b.use_connect = False
for sd in ('L', 'R'): eb['Bip01 %s Thigh' % sd].parent = eb['Bip01 Pelvis']
for b in eb:
    b.tail = b.head + Vector((0, 0, 0.05)); b.roll = 0
bpy.ops.object.mode_set(mode='OBJECT')
for k, v in REN.items():
    bn = arm.data.bones.get('Bip01 ' + k)
    vg = mesh.vertex_groups.get('Bip01 ' + k)
    if bn: bn.name = v
    if vg: vg.name = v

# 3) face +Z in glTF (= -Y in Blender)
ang = math.atan2(fwd.x, -fwd.y)
for o in (arm, mesh): o.rotation_euler = (0, 0, ang)
bpy.context.view_layer.objects.active = arm; bpy.ops.object.select_all(action='SELECT')
bpy.ops.object.transform_apply(location=False, rotation=True, scale=False)
# rotating the armature object re-orients bones; force them upright again
bpy.ops.object.mode_set(mode='EDIT')
for b in arm.data.edit_bones: b.tail = b.head + Vector((0, 0, 0.05)); b.roll = 0
bpy.ops.object.mode_set(mode='OBJECT')

# 4) materials: colour + normal from the avatar's textures, downscaled; the hair/lash card uses alpha cut-out
def img(path):
    i = bpy.data.images.load(path); 
    if max(i.size) > size: i.scale(size, size)
    if 'opacity' not in path: i.file_format = 'JPEG'
    return i
for m in mesh.data.materials:
    base = m.name.split('.')[0]
    nt = m.node_tree; nt.nodes.clear()
    o = nt.nodes.new('ShaderNodeOutputMaterial'); p = nt.nodes.new('ShaderNodeBsdfPrincipled')
    nt.links.new(p.outputs[0], o.inputs[0])
    p.inputs['Roughness'].default_value = 0.62
    col = os.path.join(texdir, base + '_color.tga'); nrm = os.path.join(texdir, base + '_normal.tga')
    if os.path.exists(col):
        t = nt.nodes.new('ShaderNodeTexImage'); t.image = img(col)
        nt.links.new(t.outputs['Color'], p.inputs['Base Color'])
        if 'opacity' in base:
            nt.links.new(t.outputs['Alpha'], p.inputs['Alpha'])
            m.blend_method = 'CLIP' if hasattr(m, 'blend_method') else None
            m.alpha_threshold = 0.4 if hasattr(m, 'alpha_threshold') else None
            m.use_backface_culling = False
    if os.path.exists(nrm):
        t = nt.nodes.new('ShaderNodeTexImage'); t.image = img(nrm); t.image.colorspace_settings.name = 'Non-Color'
        n = nt.nodes.new('ShaderNodeNormalMap'); nt.links.new(t.outputs['Color'], n.inputs['Color']); nt.links.new(n.outputs['Normal'], p.inputs['Normal'])
bpy.ops.export_scene.gltf(filepath=out, export_format='GLB', export_skins=True, export_animations=False, export_yup=True,
                          export_image_format='AUTO', export_jpeg_quality=85, export_apply=False, use_selection=False,
                          export_def_bones=False, export_morph=False)
print('wrote', out, os.path.getsize(out))

# opaque hair/lash cards: alpha test instead of blending
import json, struct
b = bytearray(open(out, 'rb').read()); l = struct.unpack('<I', b[12:16])[0]; j = json.loads(b[20:20 + l])
for m in j['materials']:
    if m.get('alphaMode') == 'BLEND': m['alphaMode'] = 'MASK'; m['alphaCutoff'] = 0.4
js = json.dumps(j, separators=(',', ':')).encode(); js += b' ' * ((4 - len(js) % 4) % 4)
rest = b[20 + l:]
nb = b[:12] + struct.pack('<I', len(js)) + b'JSON' + js + rest
nb[8:12] = struct.pack('<I', len(nb)); open(out, 'wb').write(nb)
print('final', out, len(nb))
