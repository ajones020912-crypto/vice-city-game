# Packs rb_anim.py clips into StreamingAssets/World/ai/real/anims.json for MocapLib.cs (flat arrays, Unity reads
# them with JsonUtility). Idle clips are trimmed, halved to 15 fps and cross-faded so they loop.
# Usage: python pack_anims.py <clip dir> <out.json>
import json, sys, math, os
src, out = sys.argv[1], sys.argv[2]
SETS = {'m_walk': 'm_walk_neutral_02', 'm_jog': 'm_run_neutral', 'm_sprint': 'm_run_fast_01', 'm_idle': 'm_idle_neutral_01',
        'f_walk': 'f_walk_neutral_02', 'f_jog': 'f_run_neutral', 'f_sprint': 'f_run_fast_01', 'f_idle': 'f_idle_neutral_01'}
def nlerp(a, b, t):
    if sum(x * y for x, y in zip(a, b)) < 0: b = [-x for x in b]
    q = [x + (y - x) * t for x, y in zip(a, b)]; n = math.sqrt(sum(x * x for x in q)) or 1
    return [x / n for x in q]
clips = []
for key, f in SETS.items():
    c = json.load(open(os.path.join(src, f + '.json')))
    rot, hip, fps = c['rot'], c['hip'], c['fps']
    if c['speed'] == 0:
        rot, hip, fps = rot[:240:2], hip[:240:2], fps // 2
        n, X = len(rot), 12
        for k in range(X):          # last frames ease into the first ones
            t = (k + 1) / (X + 1); i = n - X + k
            rot[i] = [v for b in range(len(c['bones'])) for v in nlerp(rot[i][b*4:b*4+4], rot[0][b*4:b*4+4], t)]
            hip[i] = [x + (y - x) * t for x, y in zip(hip[i], hip[0])]
    clips.append({'name': key, 'fps': fps, 'speed': c['speed'], 'frames': len(rot), 'bones': c['bones'],
                  'rot': [round(v, 4) for r in rot for v in r], 'hip': [round(v, 4) for h in hip for v in h]})
json.dump({'clips': clips}, open(out, 'w'), separators=(',', ':'))
print('wrote', out, os.path.getsize(out), [(c['name'], c['frames'], c['speed']) for c in clips])
