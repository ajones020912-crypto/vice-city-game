// Exports the live expressway layout -> OUT/ai/expressways.json (route points, then pier and sign-gantry boxes as
// [x, y, z, sx, sy, sz, yaw]) for Expressways.cs. Serve the repo on :8765 and run make-export-page.py first.
const {chromium}=require('playwright');const fs=require('fs');const path=require('path');
(async()=>{const OUT=path.join(process.argv[2],'ai');fs.mkdirSync(OUT,{recursive:true});
const b=await chromium.launch();const p=await b.newPage({viewport:{width:500,height:300}});
p.on('pageerror',e=>console.log('PAGEERR',e.message));
await p.addInitScript(()=>{let lib;Object.defineProperty(window,'VCCityExpressways',{configurable:true,get:()=>lib,set:v=>{lib={...v,build:api=>{const piers=window.__piers=[];
 return v.build({...api,addCol:(x0,z0,x1,z1,h,tag)=>{if(tag==='expressway-pier')piers.push([(x0+x1)/2,(z0+z1)/2,api.heightAt((x0+x1)/2,(z0+z1)/2)]);return api.addCol(x0,z0,x1,z1,h,tag)}})}}}})});
await p.goto('http://localhost:8765/_x.html',{timeout:500000,waitUntil:'commit'});
await p.waitForFunction(()=>/World ready/.test((document.getElementById('loadmsg')||{}).textContent||''),null,{timeout:550000,polling:500});
const d=await p.evaluate(()=>{const E=window.__vc.cityExpressways,r3=v=>Math.round(v*1000)/1000;
 const routes=E.routes.map(r=>({id:r.id,name:r.name,width:r.width,ramp:!!r.ramp,length:r3(r.length),exit:r.exit?r.exit.number:'',pts:r.points.flatMap(q=>[q.x,q.y,q.z,q.nx,q.nz,q.s].map(r3))}));
 const boxes=[];
 for(const [x,z,base] of window.__piers){let top=null,best=1e9;for(const r of E.routes)for(const q of r.points){const d=(q.x-x)**2+(q.z-z)**2;if(d<best&&q.y>base+2.6){best=d;top=q.y-1.06}}
  if(top!==null)boxes.push(...[x,(base+top)/2,z,1.9,top-base,1.9,0].map(r3))}
 E.group.children.forEach(m=>{const g=m.geometry;if(!m.isMesh||m.isInstancedMesh||g.type!=='BoxGeometry'||g.parameters.width!==1)return;
  boxes.push(...[m.position.x,m.position.y,m.position.z,m.scale.x,m.scale.y,m.scale.z,m.rotation.y].map(r3))});
 return {routes,boxes}});
fs.writeFileSync(path.join(OUT,'expressways.json'),JSON.stringify(d));console.log('routes',d.routes.length,'boxes',d.boxes.length/7);await b.close()})();
