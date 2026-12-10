// Exports the shop / restaurant / safehouse interiors and their doors -> OUT/int/
//  <kind>.raw.glb: each interior room in its own local space (the game builds them side by side at x = 6000 + i*80)
//  interiors.json: doors in the world {x,z,kind,name,col,ret}, and per interior {kind,name,cx,cz,exit,counter,cols}
//  where cols are the room's collision boxes (walls, counters) relative to the room centre
const {chromium}=require('playwright');const fs=require('fs');const path=require('path');
(async()=>{const OUT=path.join(process.argv[2],'int');fs.mkdirSync(OUT,{recursive:true});
const b=await chromium.launch();const p=await b.newPage({viewport:{width:500,height:300}});
p.on('pageerror',e=>console.log('PAGEERR',e.message));
await p.goto('http://localhost:8765/_x.html',{timeout:500000,waitUntil:'commit'});
await p.waitForFunction(()=>/World ready/.test((document.getElementById('loadmsg')||{}).textContent||''),null,{timeout:550000,polling:500});
await p.evaluate(()=>document.getElementById('start').click());await p.waitForTimeout(3000);await p.evaluate(()=>{const G=window.__vc;G.endIntro&&G.endIntro();for(let i=0;i<5;i++)G.tick(1/30)});
await p.addScriptTag({path:path.join(__dirname,'node_modules/three/examples/js/exporters/GLTFExporter.js')});
const meta=await p.evaluate(()=>{const X=window.__vc.__exp,INT=X.INT,r2=v=>Math.round(v*100)/100;
 const doors=X.doors.map(d=>({x:r2(d.x),z:r2(d.z),kind:d.kind,name:d.name||X.SHOP_NAMES[d.kind]||d.kind,col:d.col||'#ffffff',rx:r2(d.ret.x),rz:r2(d.ret.z)}));
 const rooms=Object.values(INT).map(o=>{const cols=X.colAll.filter(c=>c.x0>=o.cx-11&&c.x1<=o.cx+11&&c.z0>=o.cz-8&&c.z1<=o.cz+8).map(c=>[r2(c.x0-o.cx),r2(c.z0-o.cz),r2(c.x1-o.cx),r2(c.z1-o.cz),r2(c.h||3)]).flat();
  return {kind:o.kind,name:X.SHOP_NAMES[o.kind]||o.kind,cx:o.cx,cz:o.cz,ex:r2(o.exit.x-o.cx),ez:r2(o.exit.z-o.cz),kx:r2(o.counter.x-o.cx),kz:r2(o.counter.z-o.cz),cols}});
 return {doors,rooms}});
// story missions: steps evaluated once (positions resolved), functions dropped
meta.missions=await p.evaluate(()=>window.__vc.__exp.MISSIONS.map(m=>({id:m.id,title:m.title,auto:!!m.auto,req:m.req||0,giver:m.giver||null,reward:m.reward,rep:m.rep,rel:m.rel||0,time:m.time||0,done:m.done||'',
 steps:m.steps().map(s=>({text:s.text,type:s.type||'go',pos:s.pos||null,r:s.r||0,car:!!s.car,needCar:!!s.needCar,boat:!!s.boat,need:s.need||'',tk:s.tk||'',color:s.color||0,h:s.h||0,n:s.n||0,weapon:!!s.weapon,near:s.near||null}))})));
fs.writeFileSync(path.join(OUT,'interiors.json'),JSON.stringify(meta));console.log('doors',meta.doors.length,'rooms',meta.rooms.length);
if(process.argv[3]!=="meta")for(const room of meta.rooms){
 const b64=await p.evaluate(async kind=>{const o=window.__vc.__exp.INT[kind],g=o.group;const parent=g.parent,pos=g.position.clone(),vis=g.visible;
  parent.remove(g);g.position.set(0,0,0);g.visible=true;const sc=new THREE.Scene();sc.add(g);sc.updateMatrixWorld(true);
  const buf=await new Promise(res=>new THREE.GLTFExporter().parse(sc,res,{binary:true,maxTextureSize:1024,onlyVisible:true}));
  sc.remove(g);g.position.copy(pos);g.visible=vis;parent.add(g);
  const u8=new Uint8Array(buf);let s='';for(let i=0;i<u8.length;i+=0x8000)s+=String.fromCharCode.apply(null,u8.subarray(i,i+0x8000));return btoa(s)},room.kind);
 fs.writeFileSync(path.join(OUT,room.kind+'.raw.glb'),Buffer.from(b64,'base64'));process.stdout.write(room.kind+' ')}
console.log();await b.close()})();
