const {chromium}=require('playwright');const fs=require('fs');const path=require('path');
(async()=>{const OUT=process.argv[2];fs.mkdirSync(OUT,{recursive:true});
const b=await chromium.launch({args:['--js-flags=--max-old-space-size=6000']});const p=await b.newPage({viewport:{width:500,height:300}});
p.on('console',m=>{if(m.type()==='warning'||m.type()==='error')console.log('page',m.type(),m.text().slice(0,200))});
await p.goto('http://localhost:8765/_x.html',{timeout:500000,waitUntil:'commit'});
await p.waitForFunction(()=>/World ready/.test((document.getElementById('loadmsg')||{}).textContent||''),null,{timeout:550000,polling:500});
for(const f of['node_modules/three/examples/js/utils/BufferGeometryUtils.js','node_modules/three/examples/js/exporters/GLTFExporter.js','page-export.js'])await p.addScriptTag({path:path.join(__dirname,f)});
const prep=await p.evaluate(()=>window.__exportPrep(1000));console.log(JSON.stringify(prep.stats),prep.tiles.length,'tiles');
const index=[];
for(const k of prep.tiles){const r=await p.evaluate(k=>window.__exportTile(k),k);const buf=Buffer.from(r.b64,'base64');fs.writeFileSync(path.join(OUT,'tile_'+k+'.glb'),buf);index.push({k,verts:r.verts,bytes:buf.length});process.stdout.write(k+':'+(buf.length/1e6).toFixed(1)+'MB ')}
fs.writeFileSync(path.join(OUT,'raw-index.json'),JSON.stringify(index));console.log('\ndone');await b.close()})();
