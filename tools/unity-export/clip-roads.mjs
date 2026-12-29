// Cuts road surface (asphalt and paint) out of the baked world tiles without a full re-export, for stretches the browser
// game no longer paints: under the expressways (HWY_LIFT) and roads that were removed for overlapping another.
//   node clip-roads.mjs old-roads.json new-roads.json [--dry] [--clear boxes.json]
// --clear also removes whatever stands inside the given [x0,z0,x1,z1] footprints (buildings and poles in a new road).
// Both files are {roads:[{o,c,a,b,w,type}]}, as dumped from window.__vc.__exp.roads before and after the change; the new
// one marks lifted roads with lo / hi.
import {NodeIO} from '@gltf-transform/core';import {ALL_EXTENSIONS} from '@gltf-transform/extensions';import {draco,weld,prune} from '@gltf-transform/functions';
import draco3d from 'draco3dgltf';import fs from 'fs';import path from 'path';
const [,,OLD,NEW]=process.argv,DRY=process.argv.includes('--dry'),CLEAR=process.argv.includes('--clear')?JSON.parse(fs.readFileSync(process.argv[process.argv.indexOf('--clear')+1])):[],W=path.resolve(path.dirname(new URL(import.meta.url).pathname),'../../unity/Assets/StreamingAssets/World');
const old=JSON.parse(fs.readFileSync(OLD)).roads,now=JSON.parse(fs.readFileSync(NEW)).roads;
const strips=[];
for(const r of old){if(r.kl)continue;
 const same=now.filter(n=>n.o===r.o&&Math.abs(n.c-r.c)<.6);
 // what is still painted of this road: the new roads on its line, less any lifted span
 let kept=[];for(const n of same){const parts=n.lo===undefined?[[n.a,n.b]]:[[n.a,n.lo],[n.hi,n.b]];kept.push(...parts.filter(([a,b])=>b>a))}
 kept.sort((p,q)=>p[0]-q[0]);const gone=[];let at=r.a;for(const [a,b] of kept){if(a>at+.5&&at<r.b)gone.push([at,Math.min(a,r.b)]);at=Math.max(at,b)}if(r.b>at+.5)gone.push([at,r.b]);
 if(r.o==='h'&&r.c===360&&gone.length)gone[0][0]=Math.max(gone[0][0],-1400);
 if(gone.length)strips.push({h:r.o==='h',c:r.c,hw:r.w/2,gone});
}
console.log('strips',strips.length,JSON.stringify(strips.filter(s=>s.hw>10)));
const io=new NodeIO().registerExtensions(ALL_EXTENSIONS).registerDependencies({'draco3d.encoder':await draco3d.createEncoderModule(),'draco3d.decoder':await draco3d.createDecoderModule()});
const idx=JSON.parse(fs.readFileSync(path.join(W,'index.json')));const stats={};let changed=0,total=0;
for(const t of idx.tiles){const file=path.join(W,'tiles','tile_'+t.k+'.gltf');
 const near=CLEAR.some(([x0,z0,x1,z1])=>x1>t.min[0]&&x0<t.max[0]&&z1>t.min[2]&&z0<t.max[2])||strips.some(s=>{const [lo,hi,a,b]=s.h?[t.min[2],t.max[2],t.min[0],t.max[0]]:[t.min[0],t.max[0],t.min[2],t.max[2]];return s.c+s.hw>lo&&s.c-s.hw<hi&&s.gone.some(([g0,g1])=>g1>a&&g0<b)});
 if(!near)continue;
 const doc=await io.read(file);let dirty=0;
 for(const mesh of doc.getRoot().listMeshes())for(const prim of mesh.listPrimitives()){
  const m=prim.getMaterial(),surf=m?.getExtras()?.citySurface,paint=!surf&&m&&!m.getBaseColorTexture();
  const road=surf==='asphalt'||paint;
  if(!road&&!CLEAR.length)continue;
  const sem=prim.listSemantics(),att=sem.map(s=>prim.getAttribute(s)),pos=prim.getAttribute('POSITION'),ind=prim.getIndices();
  const N=ind?ind.getCount():pos.getCount(),out=att.map(()=>[]),tmp=[];let hit=0;
  const vert=i=>att.map(a=>a.getElement(i,[]));
  const P=sem.indexOf('POSITION');
  const emit=v=>v.forEach((e,k)=>out[k].push(e));
  for(let i=0;i<N;i+=3){const tri=[0,1,2].map(j=>vert(ind?ind.getScalar(i+j):i+j)),ps=tri.map(v=>v[P]);
   let polys=[tri];
   if(CLEAR.some(([x0,z0,x1,z1])=>ps.every(p=>p[0]>=x0&&p[0]<=x1&&p[2]>=z0&&p[2]<=z1&&p[1]>.1))){hit++;continue}
   if(road&&ps.every(p=>p[1]>.02&&p[1]<.1))for(const s of strips){const lat=s.h?2:0,al=s.h?0:2;
    if(!ps.every(p=>Math.abs(p[lat]-s.c)<=s.hw+.08))continue;
    for(const [g0,g1] of s.gone){const next=[];for(const poly of polys){const v=poly.map(q=>q[P][al]);
      if(Math.max(...v)<=g0+.05||Math.min(...v)>=g1-.05){next.push(poly);continue}
      hit++;for(const [sign,limit] of [[1,g0],[-1,g1]]){const kept=[];   // keep what lies before g0, and after g1
        for(let j=0;j<poly.length;j++){const A=poly[j],B=poly[(j+1)%poly.length],da=sign*(limit-A[P][al]),db=sign*(limit-B[P][al]);
         if(da>=0)kept.push(A);if(da*db<0){const u=da/(da-db);kept.push(A.map((e,k)=>e.map((x,c)=>x+(B[k][c]-x)*u)))}}
        if(kept.length>2&&Math.max(...kept.map(q=>q[P][al]))-Math.min(...kept.map(q=>q[P][al]))>.1)next.push(kept)}
     }polys=next}
   }
   // the western stub of the old z=360 highway becomes the continuation of the z=340 one
   for(let p=0;p<polys.length;p++)if(polys[p].every(q=>q[P][0]<=-1399.9&&Math.abs(q[P][2]-360)<=13.08&&q[P][1]>.02&&q[P][1]<.1)){hit++;polys[p]=polys[p].map(q=>q.map((e,k)=>k===P?[e[0],e[1],e[2]-20]:e))}
   for(const poly of polys)for(let j=1;j<poly.length-1;j++){emit(poly[0]);emit(poly[j]);emit(poly[j+1])}
  }
  if(!hit)continue;dirty+=hit;const key=(surf||'other');stats[key]=(stats[key]||0)+hit;
  if(!out[P].length){prim.dispose();continue}
  att.forEach((a,k)=>{const n=a.getElementSize(),Ctor=a.getArray().constructor,na=doc.createAccessor().setType(a.getType()).setNormalized(a.getNormalized()).setBuffer(a.getBuffer()).setArray(new Ctor(out[k].length*n));
   out[k].forEach((e,i)=>na.setElement(i,e));prim.setAttribute(sem[k],na)});
  const count=out[P].length;prim.setIndices(doc.createAccessor().setType('SCALAR').setBuffer(pos.getBuffer()).setArray(count>65535?Uint32Array.from({length:count},(_, i)=>i):Uint16Array.from({length:count},(_, i)=>i)));
 }
 if(!dirty)continue;changed++;total+=dirty;
 if(DRY)continue;
 // same encoding as compress.mjs; textures stay the shared files in World/tex
 await doc.transform(weld(),prune(),draco({method:'edgebreaker',quantizePosition:16,quantizeNormal:8,quantizeTexcoord:12,quantizeColor:8}));
 const before=JSON.parse(fs.readFileSync(file)).images||[];
 const texByHash=new Map(before.map(i=>[path.basename(i.uri),i.uri]));
 for(const tx of doc.getRoot().listTextures())tx.setURI('../tex/'+path.basename(tx.getURI()));
 const json=await io.writeJSON(doc,{basename:'tile_'+t.k});
 let bytes=0;for(const [uri,data] of Object.entries(json.resources)){if(/\.(png|jpg)$/.test(uri))continue;fs.writeFileSync(path.join(W,'tiles',uri),data);bytes+=data.length}
 for(const im of json.json.images||[]){const u=texByHash.get(path.basename(im.uri));if(!u)throw Error('lost texture name '+im.uri);im.uri=u}
 fs.writeFileSync(file,JSON.stringify(json.json));t.bytes=bytes;
}
if(!DRY)fs.writeFileSync(path.join(W,'index.json'),JSON.stringify(idx));
console.log('tiles changed',changed,'triangles cut',total,JSON.stringify(stats));
