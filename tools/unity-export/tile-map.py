# Splits out/ai/map.png (from run-map.js) into 1024 px tiles out/ai/map/<row>_<col>.png for the Unity minimap.
import json, os, sys
from PIL import Image
out = sys.argv[1] if len(sys.argv) > 1 else 'out'
d = os.path.join(out, 'ai')
os.makedirs(os.path.join(d, 'map'), exist_ok=True)
# run-map.js writes either one map.png or four quadrants map_q<row><col>.png (the detailed 16384 px map)
parts = [(f, int(f[5]), int(f[6])) for f in os.listdir(d) if f.startswith('map_q') and f.endswith('.png')] or [('map.png', 0, 0)]
for f, qr, qc in parts:
    im = Image.open(os.path.join(d, f)).convert('RGB'); n = im.size[0] // 1024
    for r in range(n):
        for c in range(n):
            im.crop((c * 1024, r * 1024, c * 1024 + 1024, r * 1024 + 1024)).save(os.path.join(d, 'map', f'{qr * n + r}_{qc * n + c}.png'), optimize=True)
    os.remove(os.path.join(d, f))
Image.open(os.path.join(d, 'mapfar.png')).convert('RGB').save(os.path.join(d, 'mapfar.png'), optimize=True)
m = json.load(open(os.path.join(d, 'map.json'))); m['near']['tile'] = 1024; json.dump(m, open(os.path.join(d, 'map.json'), 'w'))
