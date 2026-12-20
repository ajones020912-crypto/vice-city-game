// Dumps the browser game's tree models, leaf/bark atlas and tree spots for the Unity version.
// Serve the repo root on :8765 (python3 -m http.server 8765), then: node export_trees.js <outdir>
// Writes <outdir>/trees_models.json, trees_atlas.rgba, trees.json and palms.json (replaces palm/record_palms.js); make_trees_glb.py turns them into trees.glb.
const {chromium}=require('playwright'),fs=require('fs'),path=require('path');
(async()=>{const out=process.argv[2]||'.';const b=await chromium.launch({args:['--use-gl=swiftshader','--enable-webgl','--ignore-gpu-blocklist']});
 const p=await b.newPage({viewport:{width:800,height:500}});await p.goto('http://localhost:8765/index.html');
 await p.waitForFunction(()=>window.VCTrees&&VCTrees.list.length>0&&document.querySelector('#start')&&!document.querySelector('#start').disabled,null,{timeout:600000,polling:2000});
 const r=await p.evaluate(()=>{const e=VCTrees.exportModels();
  // [kind, x, groundY, z, scaleXZ, scaleY, yaw, model variant] in game coordinates (yaw = three.js rotation.y). Palms come from palms.json.
  const spots=VCTrees.list.filter(t=>t[0]!=='palm'&&t[0]!=='mangrove').map(t=>[t[0],+t[1].toFixed(2),+t[2].toFixed(2),+t[3].toFixed(2),+t[4].toFixed(3),+t[5].toFixed(3),+t[6].toFixed(4),VCTrees.variantOf(t)]);
  // palms.json for PalmField: [x, groundY, z, scale, rot] with rot the game's palm() angle (yaw = -rot); Key Lento's
  // palms (tagged 'kl', from its own builder) are left to the world tiles
  const palms=VCTrees.list.filter(t=>t[0]==='palm'&&t[8]!=='kl').map(t=>[+t[1].toFixed(2),+t[2].toFixed(2),+t[3].toFixed(2),+t[4].toFixed(3),+(-t[6]).toFixed(4)]);
  return{e,spots,palms}});
 fs.writeFileSync(path.join(out,'trees_models.json'),JSON.stringify({size:r.e.size,models:r.e.models}));
 fs.writeFileSync(path.join(out,'trees_atlas.rgba'),Buffer.from(r.e.rgba,'base64'));
 fs.writeFileSync(path.join(out,'trees.json'),JSON.stringify(r.spots));
 fs.writeFileSync(path.join(out,'palms.json'),JSON.stringify(r.palms));
 console.log('models',Object.keys(r.e.models).length,'spots',r.spots.length,'palms',r.palms.length);await b.close()})();
