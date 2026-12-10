# Converts the exported world.json/env.json into the flat files WorldLoader.cs reads.
import json, os, sys
d = sys.argv[1]
w = json.load(open(os.path.join(d, 'world.json'))); e = json.load(open(os.path.join(d, 'env.json')))
flat = [v for b in w['boxes'] for v in b]
json.dump({'N': w['N'], 'WS': w['WS'], 'scale': w['scale'], 'lo': w['lo'], 'hi': w['hi'], 'boxStride': 6, 'boxes': flat},
          open(os.path.join(d, 'colliders.json'), 'w'), separators=(',', ':'))
env = {'skyTop': e['sky']['top'], 'skyHor': e['sky']['hor'], 'sunDir': e['sky']['sunDir'], 'night': e['sky']['night'], 'tw': e['sky']['tw'],
       'fogColor': e['fog']['c'], 'fogNear': e['fog']['near'], 'fogFar': e['fog']['far'], 'waterFogNear': e['water']['fogNear'], 'waterFogFar': e['water']['fogFar'],
       'exposure': e['exposure'], 'hemiSky': e['hemi']['sky'], 'hemiGround': e['hemi']['ground'], 'hemiIntensity': e['hemi']['i'],
       'sunColor': e['sun']['c'], 'sunIntensity': e['sun']['i'], 'sunLightDir': e['sun']['dir'], 'fov': e['cam']['fov'], 'near': e['cam']['near'], 'far': e['cam']['far'],
       'spawn': [e['spawn']['x'], e['spawn']['y'], e['spawn']['z']], 'spawnYaw': e['spawn']['ry'], 'waterLevel': e['WL'], 'worldHalf': w['WS']}
json.dump(env, open(os.path.join(d, 'env.json'), 'w'), indent=1)
os.remove(os.path.join(d, 'world.json'))
