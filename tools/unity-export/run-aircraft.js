// Exports the aircraft for the Unity port: one GLB per aircraft type/colour seen at the airport (makeCarVisual, the
// browser game's own models with their made-up liveries), the aircraft handling values (CAR_TYPES + flyCfg), the
// aircraft parked when the game starts, and the runways -> OUT/planes/
const {chromium}=require('playwright');const fs=require('fs');const path=require('path');
(async()=>{const OUT=path.join(process.argv[2],'planes');fs.mkdirSync(OUT,{recursive:true});
const b=await chromium.launch();const p=await b.newPage({viewport:{width:500,height:300}});
await p.goto('http://localhost:8765/_x.html',{timeout:500000,waitUntil:'commit'});
await p.waitForFunction(()=>/World ready/.test((document.getElementById('loadmsg')||{}).textContent||''),null,{timeout:550000,polling:500});
await p.evaluate(()=>document.getElementById('start').click());await p.waitForTimeout(3000);await p.evaluate(()=>{const G=window.__vc;G.endIntro&&G.endIntro();for(let i=0;i<20;i++)G.tick(1/30)});
await p.addScriptTag({path:path.join(__dirname,'node_modules/three/examples/js/exporters/GLTFExporter.js')});
const info=await p.evaluate(()=>{const G=window.__vc,X=G.__exp,CT=X.CAR_TYPES,cars=X.cars||G.cars;
 const air=Object.keys(CT).filter(k=>CT[k].aircraft&&k!=='fighterJet');
 const types=air.map(k=>{const t=CT[k],F=X.flyCfg({tk:k,t});return {key:k,name:t.name,L:t.L,W:t.W,wb:t.wb||4,wr:t.wr||.5,mass:t.mass,power:t.power||0,top:t.top,grip:t.grip||1,steer:t.steer||.5,hp:t.hp,
  colors:(t.colors||[0xffffff]).map(c=>c.toString(16).padStart(6,'0')),heli:!!t.heli,fly:F}});
 const parked=cars.filter(c=>c.t.aircraft&&c.tk!=='fighterJet').map(c=>({tk:c.tk,color:(c.color|0).toString(16).padStart(6,'0'),x:c.x,y:c.y,z:c.z,h:c.h}));
 const rw=(X.runwayDecks||[]).map(d=>({x0:d.x0,x1:d.x1,z0:d.z0,z1:d.z1,y:d.y}));
 const combos=new Set();for(const t of types)combos.add(t.key+'_'+t.colors[0]);for(const c of parked)combos.add(c.tk+'_'+c.color);
 const pads=(G.helipads||[]).map(q=>({name:q.name,x:q.x,y:q.y,z:q.z})); // HELI_JETSKI_V1
 return {types,parked,rw,pads,combos:[...combos]}});
console.log('types',info.types.map(t=>t.key).join(','),'parked',info.parked.length,'runways',info.rw.length);
for(const combo of info.combos){const r=await p.evaluate(async combo=>{const X=window.__vc.__exp;const i=combo.lastIndexOf('_'),tk=combo.slice(0,i),col=parseInt(combo.slice(i+1),16);
  const v=X.makeCarVisual(tk,col);const g=v.g;g.position.set(0,0,0);g.rotation.set(0,0,0);if(v.ch)v.ch.name='chassis';
  g.traverse(o=>{if(o.isMesh&&o.material&&!Array.isArray(o.material)&&o.material.map&&o.material.map.image&&o.material.map.image.data){o.material=o.material.clone();o.material.map=null}});
  const sc=new THREE.Scene();sc.add(g);sc.updateMatrixWorld(true);
  const buf=await new Promise(res=>new THREE.GLTFExporter().parse(sc,res,{binary:true,maxTextureSize:1024,onlyVisible:true}));
  const u8=new Uint8Array(buf);let s='';for(let i=0;i<u8.length;i+=0x8000)s+=String.fromCharCode.apply(null,u8.subarray(i,i+0x8000));return btoa(s)},combo);
 fs.writeFileSync(path.join(OUT,combo+'.glb'),Buffer.from(r,'base64'));process.stdout.write(combo+' ')}
fs.writeFileSync(path.join(OUT,'planes.json'),JSON.stringify({types:info.types,parked:info.parked,runways:info.rw,pads:info.pads},null,1));
console.log('\ndone');await b.close()})();
