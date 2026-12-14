# Radiance .hdr -> RGBM sky PNG + small radiance table + sun direction (for the Unity realistic sky)
import sys, json, numpy as np
from PIL import Image
src, out = sys.argv[1], sys.argv[2]
b = open(src, 'rb').read()
i = b.index(b'\n\n') + 2
line_end = b.index(b'\n', i); dims = b[i:line_end].split(); H, W = int(dims[1]), int(dims[3]); p = line_end + 1
img = np.zeros((H, W, 4), np.uint8)
for y in range(H):
    assert b[p] == 2 and b[p+1] == 2; p += 4
    for c in range(4):
        x = 0
        while x < W:
            n = b[p]; p += 1
            if n > 128:
                n -= 128; img[y, x:x+n, c] = b[p]; p += 1
            else:
                img[y, x:x+n, c] = np.frombuffer(b[p:p+n], np.uint8); p += n
            x += n
e = img[..., 3].astype(np.int32)
f = np.where(e > 0, np.ldexp(1.0, e - 136), 0.0)
rgb = img[..., :3].astype(np.float64) * f[..., None]
# sun: brightest region
lum = rgb @ [0.2126, 0.7152, 0.0722]
sy, sx = np.unravel_index(np.argmax(lum), lum.shape)
u, v = (sx + .5) / W, (sy + .5) / H
phi = (u - .5) * 2 * np.pi; theta = (.5 - v) * np.pi
sun = [float(np.cos(theta) * np.sin(phi)), float(np.sin(theta)), float(np.cos(theta) * np.cos(phi))]
sunmask = lum > lum.max() * 0.05
sun_rgb = (rgb[sunmask].sum(0) / max(1, sunmask.sum())).tolist()
# sky without the sun disc (the directional light supplies it), clamped
sky = rgb.copy(); cap = np.percentile(lum, 99.0) * 1.5
over = lum > cap; sky[over] *= (cap / lum[over])[:, None]
# RGBM, range 8 (shader: rgb * a * 8), stored linear
M = 8.0
m = np.clip(sky.max(-1) / M, 1e-6, 1); m = np.ceil(m * 255) / 255
enc = np.dstack([np.clip(sky / (m[..., None] * M), 0, 1), m])
Image.fromarray((enc * 255 + .5).astype(np.uint8), 'RGBA').resize((2048, 1024), Image.LANCZOS).save(out + '/sky_rgbm.png', optimize=True)
# 32x16 radiance table (with sun clamped) for ambient spherical harmonics, plus solid angles
th, tw = 16, 32
small = sky.reshape(th, H // th, tw, W // tw, 3).mean((1, 3))
json.dump({'w': tw, 'h': th, 'rgb': [round(float(x), 5) for x in small.reshape(-1)], 'sun': sun, 'sunRgb': sun_rgb, 'skyMeanLum': float((sky @ [0.2126, 0.7152, 0.0722]).mean())}, open(out + '/sky.json', 'w'))
print('sun dir', sun, 'sun rgb', sun_rgb, 'mean sky lum', float(lum.mean()), 'cap', cap)
