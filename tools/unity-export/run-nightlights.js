// NIGHT_LIGHTS_V1 export: the streetlights, neon halos and roofline neon js/night-lights.js adds to the browser
// game, written for the Unity port (unity/Assets/Scripts/NightLights.cs) so both versions light up the same way.
//
//   python3 -m http.server 8765 &        (repo root)
//   node tools/unity-export/run-nightlights.js unity/Assets/StreamingAssets/World/real
//
// nightlights.bin (little endian), game coordinates (Unity flips x):
//   "NLT1", int32 lampCount, int32 haloCount, int32 roofCount
//   lamps: float32 x, y, z                       (streetlight head)
//   halos: float32 x, y, z, size, uint8 r, g, b, 0 (glow around a stretch of neon)
//   roof:  float32 x0, y0, z0, x1, y1, z1, uint8 r, g, b, 0 (roofline / corner neon tube boxes)
const {chromium}=require('playwright');const fs=require('fs');const path=require('path');
(async()=>{
 const OUT=process.argv[2]||'unity/Assets/StreamingAssets/World/real',URL=process.env.VC_URL||'http://localhost:8765/index.html';
 const b=await chromium.launch();const p=await b.newPage({viewport:{width:500,height:300}});
 await p.goto(URL,{timeout:500000,waitUntil:'commit'});
 await p.waitForFunction(()=>window.__nlExport&&window.__nlExport.lamps.length>0,null,{timeout:550000,polling:1000});
 const d=await p.evaluate(()=>window.__nlExport);
 await b.close();
 const nl=d.lamps.length/3,nh=d.halos.length/7,nr=d.roof.length/9;
 const buf=Buffer.alloc(16+nl*12+nh*20+nr*28);let w=0;
 buf.write('NLT1',0,'ascii');w=4;for(const n of[nl,nh,nr]){buf.writeInt32LE(n,w);w+=4}
 const f=v=>{buf.writeFloatLE(v,w);w+=4},c=v=>{buf.writeUInt8(Math.max(0,Math.min(255,Math.round(v*255))),w);w+=1};
 for(let i=0;i<nl;i++){f(d.lamps[i*3]);f(d.lamps[i*3+1]);f(d.lamps[i*3+2])}
 for(let i=0;i<nh;i++){const o=i*7;for(let k=0;k<4;k++)f(d.halos[o+k]);for(let k=4;k<7;k++)c(d.halos[o+k]);w++}
 for(let i=0;i<nr;i++){const o=i*9;for(let k=0;k<6;k++)f(d.roof[o+k]);for(let k=6;k<9;k++)c(d.roof[o+k]);w++}
 fs.mkdirSync(OUT,{recursive:true});fs.writeFileSync(path.join(OUT,'nightlights.bin'),buf);
 console.log('wrote',path.join(OUT,'nightlights.bin'),(buf.length/1048576).toFixed(2)+' MB',{lamps:nl,halos:nh,roof:nr});
})();
