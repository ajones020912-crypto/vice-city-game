# Browser game → Unity world export

Re-run this whenever the browser game's world changes, so the Unity version picks it up.
It loads the game headlessly (Playwright + Chromium), bakes the static world into 1 km tiles, compresses them
and writes everything to `unity/Assets/StreamingAssets/World/`.

```bash
cd tools/unity-export && npm install && cd ../..
python3 -m http.server 8765 &          # serve the repo root
python3 tools/unity-export/make-export-page.py
cd tools/unity-export
node run-export.js raw                  # world tiles (GLB, uncompressed) -> raw/
node compress.mjs raw out               # Draco + shared textures -> out/tiles, out/tex, out/index.json
node run-cols.js out                    # height field + building boxes -> out/heights.bin, out/world.json
node run-sky.js out                     # sky/water/light values + textures -> out/env.json, out/*.png
node run-cars.js out                    # car models + handling + parked cars -> out/cars/
rm -f out/cars/*.raw.glb                # only cars.json (handling + parked list) is used now
node run-ai.js out                      # road network + characters + recolourable cars -> out/ai/
for f in out/ai/humans/*.raw.glb out/ai/cars/*.raw.glb; do node cchar.mjs $f ${f%.raw.glb}.glb && rm $f; done
node run-player.js out && node cchar.mjs out/player.glb out/ai/humans/player.glb && rm out/player.glb
node run-map.js out && python3 tile-map.py out   # minimap tiles -> out/ai/map/
node run-grass.js out                   # where the 3D grass grows -> out/real/grass.bin (GrassField)
python3 finalize.py out
node run-bdetail.js out/real               # building detail boxes (js/building-detail.js) -> out/real/bdetail.bin
rm -rf ../../unity/Assets/StreamingAssets/World && cp -r out ../../unity/Assets/StreamingAssets/World
```

All the scripts load `http://localhost:8765/_x.html`.

Building details only (parapets, ledges, balconies, roof gear) can be refreshed without a full export, as long as the
world itself hasn't changed (the script checks the boxes against `World/colliders.json`):

```bash
python3 -m http.server 8765 &
node tools/unity-export/run-bdetail.js unity/Assets/StreamingAssets/World/real
```

## Trees

Oaks, pines and bald cypresses come from the browser game's `js/hq-trees.js` (palms keep `palm.glb` / `palms.json`):

```bash
cd tools/unity-export/trees
node export_trees.js /tmp/trees                  # needs the repo served on :8765
python3 make_trees_glb.py /tmp/trees ../../../unity/Assets/StreamingAssets/World/real/trees.glb
cp /tmp/trees/trees.json /tmp/trees/palms.json ../../../unity/Assets/StreamingAssets/World/real/   # palms.json replaces palm/record_palms.js
```
