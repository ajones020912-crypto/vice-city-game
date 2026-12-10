// Exports each ground car type (and every type+colour parked at the start) as GLB with named wheel nodes,
// plus the start-of-game parked car list and the CAR_TYPES handling values -> OUT/cars/
const {chromium}=require('playwright');const fs=require('fs');const path=require('path');
(async()=>{const OUT=path.join(process.argv[2],'cars');fs.mkdirSync(OUT,{recursive:true});
const b=await chromium.launch();const p=await b.newPage({viewport:{width:500,height:300}});
await p.goto('http://localhost:8765/_x.html',{timeout:500000,waitUntil:'commit'});
await p.waitForFunction(()=>/World ready/.test((document.getElementById('loadmsg')||{}).textContent||''),null,{timeout:550000,polling:500});
await p.evaluate(()=>document.getElementById('start').click());await p.waitForTimeout(3000);await p.evaluate(()=>{const G=window.__vc;G.endIntro&&G.endIntro();for(let i=0;i<10;i++)G.tick(1/30)});
await p.addScriptTag({path:path.join(__dirname,'node_modules/three/examples/js/exporters/GLTFExporter.js')});
const info=await p.evaluate(()=>{const G=window.__vc,X=G.__exp,CT=X.CAR_TYPES;const ground=Object.keys(CT).filter(k=>!CT[k].aircraft&&!CT[k].boat);
 const types={};for(const k of ground){const t=CT[k];types[k]={name:t.name,L:t.L,W:t.W,wb:t.wb,wr:t.wr,mass:t.mass,power:t.power,top:t.top,grip:t.grip,steer:t.steer,hp:t.hp,colors:(t.colors||[]).map(c=>c.toString(16).padStart(6,'0'))}}
 const parked=G.cars.filter(c=>c.mode==='parked'&&!c.t.aircraft&&!c.t.boat&&ground.includes(c.tk)).map(c=>({tk:c.tk,color:c.color.toString(16).padStart(6,'0'),x:c.x,y:c.y,z:c.z,h:c.h,mode:c.mode}));
 const combos=new Set();for(const k of ground)combos.add(k+'_'+types[k].colors[0]);for(const c of parked)combos.add(c.tk+'_'+c.color);
 return {types,parked,combos:[...combos]}});
console.log(Object.keys(info.types).join(','),'parked',info.parked.length,'models',info.combos.length);
for(const combo of info.combos){const r=await p.evaluate(async combo=>{const X=window.__vc.__exp;const i=combo.lastIndexOf('_'),tk=combo.slice(0,i),col=parseInt(combo.slice(i+1),16);
  const v=X.makeCarVisual(tk,col);const g=v.g;g.position.set(0,0,0);g.rotation.set(0,0,0);v.ch.name='chassis';
  (v.wheels||[]).forEach((w,n)=>{if(w.piv)w.piv.name='wheelpiv_'+n+(w.front?'_F':'');if(w.w)w.w.name='wheel_'+n+(w.front?'_F':'')});
  if(v.beam)v.beam.visible=false;g.traverse(o=>{if(o.isMesh&&o.material&&!Array.isArray(o.material)&&o.material.map&&o.material.map.image&&o.material.map.image.data){o.material=o.material.clone();o.material.map=null}});
  const sc=new THREE.Scene();sc.add(g);sc.updateMatrixWorld(true);
  const buf=await new Promise(res=>new THREE.GLTFExporter().parse(sc,res,{binary:true,maxTextureSize:512,onlyVisible:true}));
  const u8=new Uint8Array(buf);let s='';for(let i=0;i<u8.length;i+=0x8000)s+=String.fromCharCode.apply(null,u8.subarray(i,i+0x8000));return btoa(s)},combo);
 fs.writeFileSync(path.join(OUT,combo+'.raw.glb'),Buffer.from(r,'base64'));process.stdout.write(combo+' ')}
fs.writeFileSync(path.join(OUT,'cars.json'),JSON.stringify({types:Object.entries(info.types).map(([k,v])=>Object.assign({key:k},v)),parked:info.parked},null,1));
console.log('\ndone');await b.close()})();
