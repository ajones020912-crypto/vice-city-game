// BUILDING_DETAIL_V1 export: records every detail box js/building-detail.js adds to the city's buildings and writes
// them for the Unity port (unity/Assets/Scripts/BuildingDetail.cs), so both versions get the same parapets,
// ledges, balconies, fins, storefront piers and roof equipment.
//
//   python3 -m http.server 8765 &        (repo root)
//   node tools/unity-export/run-bdetail.js unity/Assets/StreamingAssets/World/real
//
// bdetail.bin (little endian), game coordinates (Unity flips x):
//   "BDT1", int32 cellSize, int32 cellCount
//   per cell: int16 cx, int16 cz, int32 boxCount, then per box 16 bytes:
//     uint16 x0, z0, x1, z1   ((v - cellOrigin + 50) * 100), cellOrigin = c * cellSize
//     uint16 y0, y1           (v * 100)
//     uint8 r, g, b, material (0 trim, 1 dark, 2 metal, 3 glass)
// It also checks the boxes against the exported building colliders (World/colliders.json), so a stale world
// export is caught before the details float next to the wrong buildings.
const {chromium}=require('playwright');const fs=require('fs');const path=require('path');
const CELL=200;
// pass "storefronts" as the second argument to export js/storefronts.js (storefronts.bin, same format, material 4 = lit)
const NAME=process.argv[3]==='storefronts'?'storefronts':'bdetail',KEY=NAME==='storefronts'?'__sf':'__bdet';
const YOFF=NAME==='storefronts'?5:0;   // heights are stored unsigned; some shop fronts stand just below zero
(async()=>{
 const OUT=process.argv[2]||'unity/Assets/StreamingAssets/World/real',URL=process.env.VC_URL||'http://localhost:8765/index.html';
 const b=await chromium.launch();const p=await b.newPage({viewport:{width:500,height:300}});
 await p.addInitScript(k=>{window[k+'Record']=true},KEY);
 await p.goto(URL,{timeout:500000,waitUntil:'commit'});
 await p.waitForFunction(k=>window[k+'List']&&window[k+'Stats']&&(k!=='__bdet'||window[k+'Stats'].meshes!==undefined),KEY,{timeout:550000,polling:1000});
 const {list,stats}=await p.evaluate(k=>({list:window[k+'List'],stats:window[k+'Stats']}),KEY);
 await b.close();
 const N=list.length/10;console.log('boxes',N,'minY',list.reduce((m,v,i)=>i%10===1?Math.min(m,v):m,1e9),'stats',JSON.stringify(stats));
 const cells=new Map();
 for(let i=0;i<N;i++){const o=i*10,cx=Math.floor((list[o]+list[o+3])/2/CELL),cz=Math.floor((list[o+2]+list[o+5])/2/CELL),k=cx+','+cz;
  if(!cells.has(k))cells.set(k,{cx,cz,ids:[]});cells.get(k).ids.push(i)}
 const q=(v,lo)=>{const r=Math.round((v-lo+50)*100);if(r<0||r>65535)throw new Error('box out of range '+v+' '+lo);return r};
 let bytes=12;for(const c of cells.values())bytes+=8+16*c.ids.length;
 const buf=Buffer.alloc(bytes);let w=0;buf.write('BDT1',0,'ascii');w=4;buf.writeInt32LE(CELL,w);w+=4;buf.writeInt32LE(cells.size,w);w+=4;
 for(const c of cells.values()){buf.writeInt16LE(c.cx,w);buf.writeInt16LE(c.cz,w+2);buf.writeInt32LE(c.ids.length,w+4);w+=8;
  const ox=c.cx*CELL,oz=c.cz*CELL;
  for(const i of c.ids){const o=i*10;
   buf.writeUInt16LE(q(list[o],ox),w);buf.writeUInt16LE(q(list[o+2],oz),w+2);buf.writeUInt16LE(q(list[o+3],ox),w+4);buf.writeUInt16LE(q(list[o+5],oz),w+6);
   buf.writeUInt16LE(Math.round(Math.max(0,list[o+1]+YOFF)*100),w+8);buf.writeUInt16LE(Math.round(Math.max(0,Math.min(655,list[o+4]+YOFF))*100),w+10);
   for(let k=0;k<3;k++)buf.writeUInt8(Math.max(0,Math.min(255,Math.round(list[o+6+k]*255))),w+12+k);buf.writeUInt8(list[o+9],w+15);w+=16}}
 fs.mkdirSync(OUT,{recursive:true});fs.writeFileSync(path.join(OUT,NAME+'.bin'),buf);
 console.log('wrote',path.join(OUT,NAME+'.bin'),(bytes/1048576).toFixed(2)+' MB',cells.size,'cells');
 // sanity check: storefront piers and plinths stand on the ground right against a building collider
 const colPath=path.join(OUT,'..','colliders.json');
 if(fs.existsSync(colPath)){const col=JSON.parse(fs.readFileSync(colPath,'utf8')),s=col.boxStride||6,bx=col.boxes,grid=new Map();
  for(let i=0;i<bx.length;i+=s){const k=Math.floor(bx[i]/50)+','+Math.floor(bx[i+1]/50);if(!grid.has(k))grid.set(k,[]);grid.get(k).push(i)}
  let tested=0,hit=0;
  for(let i=0;i<N&&tested<4000;i+=37){const o=i*10;if(list[o+1]>.01)continue;tested++;
   const x=(list[o]+list[o+3])/2,z=(list[o+2]+list[o+5])/2;let ok=false;
   for(let gx=-2;gx<=1&&!ok;gx++)for(let gz=-2;gz<=1&&!ok;gz++)for(const j of grid.get((Math.floor(x/50)+gx)+','+(Math.floor(z/50)+gz))||[])
    if(x>bx[j]-1.5&&x<bx[j+2]+1.5&&z>bx[j+1]-1.5&&z<bx[j+3]+1.5&&bx[j+4]>3){ok=true;break}
   if(ok)hit++}
  console.log(`collider check: ${hit}/${tested} ground-level detail boxes sit against an exported building`);
  if(tested&&hit/tested<.9){console.error('Most details do not match the exported world: re-run the full world export first.');process.exitCode=1}}
})();
