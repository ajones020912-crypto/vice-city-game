# Rocketbox mocap clip (MIT) -> joint rotations for the game rig made by rb2glb.py.
# rb2glb gives every joint an identity rest rotation (bones upright, arms hanging down), so a clip is retargeted
# through world-space deltas: D(b) = R_anim(b) * R_down(b)^-1, where R_down is the bone's world rotation in the
# arms-down pose rb2glb baked into the mesh; the joint's local rotation is D(parent)^-1 * D(b).
# Output (glTF axes): {name, fps, speed (m/s, 0 for idle), bones[], rot[frame][bone*4] xyzw, hip[frame*3]}.
# Usage: python rb_anim.py -- <avatar.fbx> <clip.fbx> <out.json> <name>
import bpy, sys, os, math, json
from mathutils import Vector, Matrix, Quaternion
args = sys.argv[sys.argv.index('--') + 1:]
avatar, clip, out, name = args[:4]
bpy.ops.wm.read_factory_settings(use_empty=True)

def load(path):
    before = set(bpy.data.objects)
    bpy.ops.import_scene.fbx(filepath=path)
    new = [o for o in bpy.data.objects if o not in before]
    arm = next(o for o in new if o.type == 'ARMATURE')
    meshes = [o for o in new if o.type == 'MESH']
    for o in new:
        if o.type == 'EMPTY': bpy.data.objects.remove(o)
    return arm, meshes

av, avmesh = load(avatar)
av.animation_data_clear()
for o in avmesh: o.animation_data_clear()
bpy.ops.object.select_all(action='DESELECT')
for o in [av] + avmesh: o.select_set(True)
bpy.context.view_layer.objects.active = av
bpy.ops.object.transform_apply(location=True, rotation=True, scale=True)
B = lambda n: av.pose.bones.get('Bip01 ' + n)
foot = av.data.bones['Bip01 L Foot']; fwd = (foot.tail_local - foot.head_local); fwd.z = 0; fwd.normalize()
s_av = 1.0
zs = [(m.matrix_world @ v.co).z for m in avmesh for v in m.data.vertices]
if max(zs) - min(zs) > 3: s_av = 0.01

# arms-down pose exactly as rb2glb.py
bpy.ops.object.mode_set(mode='POSE')
def point_down(nm, child, outv):
    pb = B(nm); bpy.context.view_layer.update()
    head = pb.head.copy(); tip = B(child).head.copy()
    d = (tip - head).normalized(); t = Vector((0, 0, -1)) + outv
    q = d.rotation_difference(t.normalized())
    pb.matrix = Matrix.Translation(head) @ q.to_matrix().to_4x4() @ Matrix.Translation(-head) @ pb.matrix
    bpy.context.view_layer.update()
for sd in ('L', 'R'):
    lat = B(sd + ' UpperArm').head.copy(); lat.z = 0; lat = lat - lat.project(fwd); lat.normalize()
    point_down(sd + ' UpperArm', sd + ' Forearm', lat * 0.035)
    point_down(sd + ' Forearm', sd + ' Hand', lat * 0.02 + fwd * 0.06)
bpy.context.view_layer.update()
SKIP = ('Nub', 'Eye', 'Jaw', 'Lip', 'Mouth', 'Tongue', 'Masseter', 'Caninus', 'Cheek', 'brow', 'Nose', 'Footsteps')
bones = [b.name for b in av.data.bones if not any(k in b.name for k in SKIP)]
Rdown = {n: (av.matrix_world @ av.pose.bones[n].matrix).to_quaternion() for n in bones}
pelvis_down = (av.matrix_world @ av.pose.bones['Bip01 Pelvis'].head)
bpy.ops.object.mode_set(mode='OBJECT')
# game-rig parents (rb2glb hangs the thighs off the pelvis)
def parent(n):
    if n.endswith(' Thigh'): return 'Bip01 Pelvis'
    p = av.data.bones[n].parent
    while p is not None and p.name not in Rdown: p = p.parent
    return p.name if p else None

an, _ = load(clip)
act = an.animation_data.action
f0, f1 = int(act.frame_range[0]), int(act.frame_range[1])
fps = bpy.context.scene.render.fps
sc = bpy.context.scene
sc.frame_set(f0); base = an.matrix_world.copy()
align = Matrix.Identity(4)                  # both skeletons import into the same world frame
ang = math.atan2(fwd.x, -fwd.y)
Rz = Quaternion((0, 0, 1), ang)             # rb2glb turns the character to face -Y (glTF +Z)
A = Matrix(((1, 0, 0), (0, 0, 1), (0, -1, 0)))   # Blender -> glTF axes
def to_gltf_q(q):
    m = A @ (Rz @ q @ Rz.inverted()).to_matrix() @ A.transposed(); g = m.to_quaternion(); return [g.x, g.y, g.z, g.w]
def to_gltf_v(v):
    v = Rz.to_matrix() @ v; return list(A @ v)

# pass 1: the clips keep their root motion; the pelvis path gives the walking direction and speed
path = []
for f in range(f0, f1 + 1):
    sc.frame_set(f); path.append((an.matrix_world @ an.pose.bones['Bip01 Pelvis'].head).copy())
disp = path[-1] - path[0]; disp.z = 0
moving = disp.length > 0.2 and 'idle' not in name
speed = disp.length / ((f1 - f0) / fps) if moving else 0.0
dirv = disp.normalized() if moving else fwd.copy()
Cq = dirv.rotation_difference(fwd)          # turn the clip so it walks where the model faces
frames, hips, lfoot = [], [], []
for f in range(f0, f1 + 1):
    sc.frame_set(f)
    W = {}
    for n in bones:
        pb = an.pose.bones.get(n)
        W[n] = (align @ an.matrix_world @ pb.matrix).to_quaternion() if pb else Rdown[n]
    D = {n: W[n] @ Rdown[n].inverted() for n in bones}
    row = []
    for n in bones:
        p = parent(n)
        L = (D[p].inverted() @ D[n]) if p else Cq @ D[n]
        row += to_gltf_q(L)
    frames.append(row)
    i = f - f0
    ph = path[i] - (path[0] + (path[-1] - path[0]) * (i / (f1 - f0)) if moving else path[0]) + path[0]
    hips.append(to_gltf_v(Cq.to_matrix() @ (ph - pelvis_down)))
    lf = align @ an.matrix_world @ an.pose.bones['Bip01 L Foot'].head
    rf = align @ an.matrix_world @ an.pose.bones['Bip01 R Foot'].head
    lfoot.append((lf, rf))
# the clip loops: drop a duplicated last frame
def qd(a, b): return sum(abs(x - y) for x, y in zip(a, b))
if len(frames) > 2 and qd(frames[0], frames[-1]) < 0.02 * len(bones): frames.pop(); hips.pop(); lfoot.pop()
n = len(frames)
if moving:
    # start the cycle where the left foot is furthest forward (relative to the pelvis)
    k0 = max(range(n), key=lambda i: (lfoot[i][0] - lfoot[i][1]).dot(dirv))
    frames = frames[k0:] + frames[:k0]; hips = hips[k0:] + hips[:k0]
mh = [sum(h[i] for h in hips) / n for i in range(3)]
hips = [[h[0] - mh[0], h[1], h[2] - mh[2]] for h in hips]
names = {'Bip01 Pelvis': 'hips', 'Bip01 Spine': 'spine', 'Bip01 Head': 'headP', 'Bip01 R UpperArm': 'shL', 'Bip01 R Forearm': 'elL',
         'Bip01 L UpperArm': 'shR', 'Bip01 L Forearm': 'elR', 'Bip01 R Thigh': 'hpL', 'Bip01 R Calf': 'knL', 'Bip01 L Thigh': 'hpR', 'Bip01 L Calf': 'knR'}
R4 = lambda a: [round(x, 4) for x in a]
json.dump({'name': name, 'fps': fps, 'speed': round(speed, 3), 'bones': [names.get(b, b) for b in bones],
           'rot': [R4(r) for r in frames], 'hip': [R4(h) for h in hips]}, open(out, 'w'), separators=(',', ':'))
print('clip', name, 'frames', n, 'bones', len(bones), 'speed', round(speed, 2), 'hipY range', min(h[1] for h in hips), max(h[1] for h in hips))
