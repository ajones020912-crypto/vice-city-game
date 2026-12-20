// Exports the helicopter and the jet ski (HELI_JETSKI_V1) for the Unity port, without re-exporting the other aircraft:
//   planes/helicopter_<colour>.glb  one per helipad livery (the browser's makeHeliVisual; rotor nodes keep their
//                                   names heli-rotor / heli-trot so Unity can spin them)
//   planes/planes.json              the helicopter's type is added to types, its helipads to pads and the helicopter
//                                   parked on each pad to parked (existing entries are kept)
//   ai/cars/jetski.glb              the jet ski (body paint material named "paint" so Unity recolours it)
// usage (repo served on :8765, _x.html made by make-export-page.py):
//   node tools/unity-export/run-heli-jetski.js unity/Assets/StreamingAssets/World
const {chromium}=require('playwright');const fs=require('fs');const path=require('path');
(async()=>{const W=process.argv[2];if(!W)throw new Error('usage: run-heli-jetski.js <World dir>');
const b=await chromium.launch();const p=await b.newPage({viewport:{width:500,height:300}});
await p.goto('http://localhost:8765/_x.html',{timeout:500000,waitUntil:'commit'});
await p.waitForFunction(()=>/World ready/.test((document.getElementById('loadmsg')||{}).textContent||''),null,{timeout:550000,polling:500});
await p.addScriptTag({path:path.join(__dirname,'node_modules/three/examples/js/exporters/GLTFExporter.js')});
const info=await p.evaluate(()=>{const G=window.__vc,X=G.__exp,t=X.CAR_TYPES.helicopter;
 const hex=c=>(c|0).toString(16).padStart(6,'0');
 return {type:{key:'helicopter',name:t.name,L:t.L,W:t.W,wb:t.wb,wr:t.wr,mass:t.mass,power:t.power,top:t.top,grip:t.grip,steer:t.steer,hp:t.hp,colors:t.colors.map(hex),heli:true,fly:X.flyCfg({tk:'helicopter',t})},
  pads:(G.helipads||[]).map(q=>({name:q.name,x:q.x,z:q.z,y:q.y,h:q.h,color:hex(q.col)}))}});
if(!info.pads.length)throw new Error('no helipads in the browser world');
async function glb(tk,col,paintName){return Buffer.from(await p.evaluate(async([tk,col,paintName])=>{const X=window.__vc.__exp;
  const v=X.makeCarVisual(tk,col);const g=v.g;g.position.set(0,0,0);g.rotation.set(0,0,0);if(v.ch)v.ch.name='chassis';
  g.traverse(o=>{if(!o.isMesh||!o.material||Array.isArray(o.material))return;
   if(o.material.map&&o.material.map.image&&o.material.map.image.data){o.material=o.material.clone();o.material.map=null}
   if(paintName&&o.material===v.pm){o.material=o.material.clone();o.material.map=null;o.material.name=paintName}});
  const sc=new THREE.Scene();sc.add(g);sc.updateMatrixWorld(true);
  const buf=await new Promise(res=>new THREE.GLTFExporter().parse(sc,res,{binary:true,maxTextureSize:1024,onlyVisible:true}));
  const u8=new Uint8Array(buf);let s='';for(let i=0;i<u8.length;i+=0x8000)s+=String.fromCharCode.apply(null,u8.subarray(i,i+0x8000));return btoa(s)},[tk,col,paintName]),'base64')}
const PJ=path.join(W,'ai/planes/planes.json'),pj=JSON.parse(fs.readFileSync(PJ,'utf8'));
for(const col of new Set(info.pads.map(q=>q.color))){fs.writeFileSync(path.join(W,'ai/planes','helicopter_'+col+'.glb'),await glb('helicopter',parseInt(col,16)));process.stdout.write('helicopter_'+col+' ')}
pj.types=pj.types.filter(t=>t.key!=='helicopter').concat([info.type]);
pj.parked=pj.parked.filter(q=>q.tk!=='helicopter').concat(info.pads.map(q=>({tk:'helicopter',color:q.color,x:q.x,y:q.y,z:q.z,h:q.h})));
pj.pads=info.pads.map(q=>({name:q.name,x:q.x,y:q.y,z:q.z}));
fs.writeFileSync(PJ,JSON.stringify(pj,null,1));
fs.writeFileSync(path.join(W,'ai/cars/jetski.glb'),await glb('jetski',0xffffff,'paint'));
console.log('jetski\npads',info.pads.map(q=>q.name).join(', '));await b.close()})();
