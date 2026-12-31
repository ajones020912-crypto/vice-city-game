// Exports US 1's median, route signs and signal poles -> OUT/ai/us1.json for Us1.cs (they are newer than the baked
// world tiles). Boxes are [x, y, z, sx, sy, sz, colour, yaw]. Serve the repo on :8765 and run make-export-page.py first.
const {chromium}=require('playwright');const fs=require('fs');const path=require('path');
(async()=>{const OUT=path.join(process.argv[2],'ai');fs.mkdirSync(OUT,{recursive:true});
const b=await chromium.launch();const p=await b.newPage({viewport:{width:500,height:300}});
p.on('pageerror',e=>console.log('PAGEERR',e.message));
await p.goto('http://localhost:8765/_x.html',{timeout:500000,waitUntil:'commit'});
await p.waitForFunction(()=>/World ready/.test((document.getElementById('loadmsg')||{}).textContent||''),null,{timeout:550000,polling:500});
const d=await p.evaluate(()=>{const G=window.__vc,X=G.__exp,r3=v=>Math.round(v*1000)/1000,u=G.us1;
 const boxes=u.boxes.map(q=>[...q,0]);
 // the road west of the old city edge is not in the tiles: asphalt and lane paint for it
 boxes.push([-870,.03,-420,1260,.04,24,2,0]);
 for(let x=-1494;x<-246;x+=12)for(const d of[-6,6])boxes.push([x,.056,-420+d,5,.006,.18,3,0]);
 for(const d of[-1.5,1.5,-11.4,11.4])boxes.push([-870,.056,-420+d,1260,.006,.18,d*d<4?4:3,0]);
 // signal poles, arms and heads at the junctions that are new on US 1 (same placement as buildSignals())
 for(const nd of X.nodes){const main=nd.h.us1?nd.h:nd.v.us1?nd.v:null;if(!main||!nd.sig)continue;
  for(const axis of['h','v'])for(const dir of[1,-1]){if(!X.sigHeadNeeded(nd,axis,dir))continue;
   const hx=axis==='h'?nd.x+dir*(nd.v.hw+1.8):nd.x-dir*nd.v.w*.25,hz=axis==='h'?nd.z+dir*nd.h.w*.25:nd.z+dir*(nd.h.hw+1.8);
   const px=axis==='h'?hx:nd.x-dir*(nd.v.hw+1.8),pz=axis==='h'?nd.z+dir*(nd.h.hw+1.8):hz,nx=axis==='h'?-dir:0,nz=axis==='v'?-dir:0,yaw=Math.atan2(nx,nz);
   const span=Math.hypot(hx-px,hz-pz);
   boxes.push([px,4.07,pz,.26,8.15,.26,5,0],[(hx+px)/2,8.04,(hz+pz)/2,.18,.18,span+.4,5,Math.atan2(hx-px,hz-pz)],[hx,6.56,hz,.72,1.72,.36,6,yaw])}}
 return {boxes:boxes.flat().map(r3),signs:u.signs.flat().map(r3),palms:u.palms.map(q=>q.map(r3))}});
fs.writeFileSync(path.join(OUT,'us1.json'),JSON.stringify(d));console.log('boxes',d.boxes.length/8,'signs',d.signs.length/3,'palms',d.palms.length);await b.close()})();
