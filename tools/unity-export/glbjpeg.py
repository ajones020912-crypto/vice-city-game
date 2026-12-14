# Re-encode a GLB's opaque PNG textures as JPEG (and cap their size); repacks the binary chunk.
import sys, json, struct, io
from PIL import Image
src, dst = sys.argv[1], sys.argv[2]; cap = int(sys.argv[3]) if len(sys.argv) > 3 else 1024
b = open(src, 'rb').read(); l = struct.unpack('<I', b[12:16])[0]; j = json.loads(b[20:20 + l])
bl = struct.unpack('<I', b[20 + l:24 + l])[0]; binc = b[28 + l:28 + l + bl]
views = [bytes(binc[v.get('byteOffset', 0):v.get('byteOffset', 0) + v['byteLength']]) for v in j['bufferViews']]
for im in j.get('images', []):
    vi = im['bufferView']; pic = Image.open(io.BytesIO(views[vi])); pic.load()
    if max(pic.size) > cap: pic = pic.resize((cap, cap * pic.size[1] // pic.size[0]), Image.LANCZOS)
    opaque = pic.mode not in ('RGBA', 'LA') or pic.getchannel('A').getextrema()[0] == 255
    out = io.BytesIO()
    if opaque: pic.convert('RGB').save(out, 'JPEG', quality=84, optimize=True); im['mimeType'] = 'image/jpeg'
    else: pic.save(out, 'PNG', optimize=True); im['mimeType'] = 'image/png'
    views[vi] = out.getvalue()
blob = b''
for v, data in zip(j['bufferViews'], views):
    blob += b'\0' * ((4 - len(blob) % 4) % 4); v['byteOffset'] = len(blob); v['byteLength'] = len(data); blob += data
blob += b'\0' * ((4 - len(blob) % 4) % 4); j['buffers'][0]['byteLength'] = len(blob)
js = json.dumps(j, separators=(',', ':')).encode(); js += b' ' * ((4 - len(js) % 4) % 4)
o = b'glTF' + struct.pack('<II', 2, 12 + 8 + len(js) + 8 + len(blob)) + struct.pack('<I', len(js)) + b'JSON' + js + struct.pack('<I', len(blob)) + b'BIN\0' + blob
open(dst, 'wb').write(o); print(dst, len(o))
