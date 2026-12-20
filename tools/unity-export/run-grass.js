// Bakes where the browser game's 3D grass grows (js/grass.js) into out/real/grass.bin for Unity's GrassField.
// Usage (repo root served on :8765, see README.md):  node run-grass.js out
// grass.bin (little-endian):
//   "VCG2", int32 cellCount, float32 cellSize (16), int32 texels per side (4), 256 x 3 bytes palette (linear colour x 255)
//   then per cell: int16 cx, int16 cz (game cell index = floor(x / 16), floor(z / 16)), byte tint (palette index, the
//   cell's average colour), byte n (1 when every texel is the same, else 16), n code bytes (row by row, +x then +z)
//   code: 0 none, 1 wild grass, 2 swamp sawgrass, 3 + k lawn whose top is k cm above the ground.
const {chromium}=require('playwright');const fs=require('fs');const path=require('path');
// average colour of the cell's grass texels, as the nearest palette entry
function avgTint(idx,pal){let r=0,g=0,b=0;for(const i of idx){r+=pal[i*3];g+=pal[i*3+1];b+=pal[i*3+2]}const n=idx.length||1;r/=n;g/=n;b/=n;
 let best=0,bd=1e9;for(let i=0;i<256;i++){const d=(pal[i*3]-r)**2+(pal[i*3+1]-g)**2+(pal[i*3+2]-b)**2;if(d<bd){bd=d;best=i}}return best}
(async()=>{const OUT=process.argv[2]||'out';fs.mkdirSync(path.join(OUT,'real'),{recursive:true});
 const b=await chromium.launch({args:['--use-angle=swiftshader','--enable-unsafe-swiftshader','--ignore-gpu-blocklist']});
 const p=await b.newPage({viewport:{width:500,height:300}});
 await p.goto('http://localhost:8765/index.html',{timeout:500000});
 await p.waitForFunction(()=>window.G&&G.grass&&G.grass.bakeCells,null,{timeout:550000,polling:500});
 const pal=await p.evaluate(()=>G.grass.palette());
 const cells=[];const R=500,STRIP=25;   // the map is cells -500..499 on each axis (16 km / 16 m)
 for(let cz=-R;cz<R;cz+=STRIP){
  const part=await p.evaluate(([a,b,c,d])=>G.grass.bakeCells(a,b,c,d),[-R,cz,R,cz+STRIP]);
  for(const c of part)cells.push(c);
  process.stdout.write(`\rrows ${cz+R+STRIP}/${2*R}  cells ${cells.length}   `);
 }
 const buf=Buffer.alloc(16+768+cells.length*22);let o=0;
 buf.write('VCG2',0,'ascii');o=4;buf.writeInt32LE(cells.length,o);o+=4;buf.writeFloatLE(16,o);o+=4;buf.writeInt32LE(4,o);o+=4;
 for(const v of pal)buf[o++]=Math.max(0,Math.min(255,Math.round(v*255)));
 for(const [cx,cz,code,tint] of cells){buf.writeInt16LE(cx,o);o+=2;buf.writeInt16LE(cz,o);o+=2;
  const used=tint.filter((t,i)=>code[i]);buf[o++]=avgTint(used,pal);
  if(code.every(v=>v===code[0])){buf[o++]=1;buf[o++]=code[0]}else{buf[o++]=16;for(const v of code)buf[o++]=v}}
 const bin=buf.subarray(0,o);fs.writeFileSync(path.join(OUT,'real','grass.bin'),bin);
 console.log(`\nwrote ${path.join(OUT,'real','grass.bin')}: ${cells.length} cells, ${(bin.length/1048576).toFixed(2)} MB`);
 await b.close();
})();
