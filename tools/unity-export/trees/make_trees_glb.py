# Builds trees.glb for the Unity version from export_trees.js output: one node per model (oak0_lod0, pine1_lod1, ...),
# two primitives each - bark (opaque) and leaves (alpha-cut, double-sided) - sharing the browser game's atlas.
# COLOR_0 carries the baked crown shading. Usage: python3 make_trees_glb.py <dir with export output> <out.glb>
import sys, json, struct, io
import numpy as np
from PIL import Image
src, dst = sys.argv[1], sys.argv[2]
J = json.load(open(src + '/trees_models.json')); S = J['size']
atlas = Image.frombytes('RGBA', (S, S), open(src + '/trees_atlas.rgba', 'rb').read())
bio = io.BytesIO(); atlas.save(bio, 'PNG'); png = bio.getvalue()
bin_ = bytearray(); views = []; acc = []
def view(data, target=None):
    while len(bin_) % 4: bin_.append(0)
    views.append({'buffer': 0, 'byteOffset': len(bin_), 'byteLength': len(data), **({'target': target} if target else {})}); bin_.extend(data); return len(views) - 1
def accessor(arr, typ, comp, target):
    a = {'bufferView': view(arr.tobytes(), target), 'componentType': comp, 'count': len(arr), 'type': typ}
    if typ == 'VEC3': a['min'] = arr.min(0).tolist(); a['max'] = arr.max(0).tolist()
    acc.append(a); return len(acc) - 1
img = view(png)
mats = [{'name': 'tree_bark', 'pbrMetallicRoughness': {'baseColorTexture': {'index': 0}, 'metallicFactor': 0, 'roughnessFactor': 0.9}},
        {'name': 'tree_leaf', 'pbrMetallicRoughness': {'baseColorTexture': {'index': 0}, 'metallicFactor': 0, 'roughnessFactor': 0.75}, 'alphaMode': 'MASK', 'alphaCutoff': 0.42, 'doubleSided': True}]
meshes = []; nodes = []
for name, m in J['models'].items():
    P = np.array(m['p'], np.float32).reshape(-1, 3); N = np.array(m['n'], np.float32).reshape(-1, 3)
    U = np.array(m['u'], np.float32).reshape(-1, 2); C = np.array(m['c'], np.float32); L = np.array(m['l'], np.float32)
    I = np.array(m['i'], np.uint32).reshape(-1, 3)
    col = np.stack([C, C, C, np.ones_like(C)], 1).astype(np.float32)
    leafTri = L[I[:, 0]] > 0.5
    prims = []
    for mi, sel in ((0, ~leafTri), (1, leafTri)):
        T = I[sel]
        if not len(T): continue
        used = np.unique(T); remap = np.zeros(len(P), np.uint32); remap[used] = np.arange(len(used), dtype=np.uint32)
        prims.append({'attributes': {'POSITION': accessor(P[used], 'VEC3', 5126, 34962), 'NORMAL': accessor(N[used], 'VEC3', 5126, 34962),
                                     'TEXCOORD_0': accessor(U[used], 'VEC2', 5126, 34962), 'COLOR_0': accessor(col[used], 'VEC4', 5126, 34962)},
                      'indices': accessor(remap[T].reshape(-1), 'SCALAR', 5125, 34963), 'material': mi})
    meshes.append({'name': name, 'primitives': prims}); nodes.append({'name': name, 'mesh': len(meshes) - 1})
    print(name, len(P), 'verts', len(I), 'tris')
gl = {'asset': {'version': '2.0', 'generator': 'vice-city trees'}, 'scene': 0, 'scenes': [{'nodes': list(range(len(nodes)))}], 'nodes': nodes, 'meshes': meshes,
      'materials': mats, 'textures': [{'source': 0, 'sampler': 0}], 'images': [{'bufferView': img, 'mimeType': 'image/png'}],
      'samplers': [{'magFilter': 9729, 'minFilter': 9987, 'wrapS': 33071, 'wrapT': 33071}], 'accessors': acc, 'bufferViews': views, 'buffers': [{'byteLength': 0}]}
while len(bin_) % 4: bin_.append(0)
gl['buffers'][0]['byteLength'] = len(bin_)
js = json.dumps(gl, separators=(',', ':')).encode(); js += b' ' * ((4 - len(js) % 4) % 4)
glb = struct.pack('<III', 0x46546C67, 2, 12 + 8 + len(js) + 8 + len(bin_)) + struct.pack('<II', len(js), 0x4E4F534A) + js + struct.pack('<II', len(bin_), 0x004E4942) + bytes(bin_)
open(dst, 'wb').write(glb); print(dst, len(glb))
