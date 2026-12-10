# Splits out/ai/map.png (from run-map.js) into 1024 px tiles out/ai/map/<row>_<col>.png for the Unity minimap.
import json, os, sys
from PIL import Image
out = sys.argv[1] if len(sys.argv) > 1 else 'out'
d = os.path.join(out, 'ai')
im = Image.open(os.path.join(d, 'map.png')).convert('RGB'); n = im.size[0] // 1024
os.makedirs(os.path.join(d, 'map'), exist_ok=True)
for r in range(n):
    for c in range(n):
        im.crop((c * 1024, r * 1024, c * 1024 + 1024, r * 1024 + 1024)).save(os.path.join(d, 'map', f'{r}_{c}.png'), optimize=True)
Image.open(os.path.join(d, 'mapfar.png')).convert('RGB').save(os.path.join(d, 'mapfar.png'), optimize=True)
os.remove(os.path.join(d, 'map.png'))
m = json.load(open(os.path.join(d, 'map.json'))); m['near']['tile'] = 1024; json.dump(m, open(os.path.join(d, 'map.json'), 'w'))
