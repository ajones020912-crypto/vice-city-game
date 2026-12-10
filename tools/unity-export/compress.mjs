import {NodeIO} from '@gltf-transform/core';import {ALL_EXTENSIONS} from '@gltf-transform/extensions';import {dedup,draco,prune} from '@gltf-transform/functions';
import draco3d from 'draco3dgltf';import fs from 'fs';import path from 'path';import crypto from 'crypto';
const [,,IN,OUT]=process.argv;fs.mkdirSync(path.join(OUT,'tiles'),{recursive:true});fs.mkdirSync(path.join(OUT,'tex'),{recursive:true});
const io=new NodeIO().registerExtensions(ALL_EXTENSIONS).registerDependencies({'draco3d.encoder':await draco3d.createEncoderModule(),'draco3d.decoder':await draco3d.createDecoderModule()});
const idx=JSON.parse(fs.readFileSync(path.join(IN,'raw-index.json')));const out=[];const texSeen=new Set();
for(const r of idx){const doc=await io.read(path.join(IN,'tile_'+r.k+'.glb'));
 await doc.transform(dedup(),prune(),draco({method:'edgebreaker',quantizePosition:16,quantizeNormal:8,quantizeTexcoord:12,quantizeColor:8}));
 for(const t of doc.getRoot().listTextures()){const img=t.getImage();const h=crypto.createHash('sha1').update(img).digest('hex').slice(0,16);const ext=t.getMimeType()==='image/jpeg'?'jpg':'png';
  const name=h+'.'+ext;if(!texSeen.has(name)){fs.writeFileSync(path.join(OUT,'tex',name),img);texSeen.add(name)}t.setURI('../tex/'+name)}
 // bounds
 let mn=[1e9,1e9,1e9],mx=[-1e9,-1e9,-1e9];for(const m of doc.getRoot().listMeshes())for(const p of m.listPrimitives()){const a=p.getAttribute('POSITION');const lo=a.getMin([]),hi=a.getMax([]);for(let i=0;i<3;i++){mn[i]=Math.min(mn[i],lo[i]);mx[i]=Math.max(mx[i],hi[i])}}
 const json=await io.writeJSON(doc,{basename:'tile_'+r.k});
 // drop images from resources (already written to tex/), write gltf + bin
 for(const [uri,data] of Object.entries(json.resources)){if(uri.startsWith('../tex/'))continue;fs.writeFileSync(path.join(OUT,'tiles',uri),data)}
 fs.writeFileSync(path.join(OUT,'tiles','tile_'+r.k+'.gltf'),JSON.stringify(json.json));
 const sz=Object.entries(json.resources).filter(([u])=>!u.startsWith('../tex/')).reduce((s,[,d])=>s+d.length,0);
 out.push({k:r.k,verts:r.verts,min:mn,max:mx,bytes:sz});process.stdout.write(r.k+':'+(sz/1e6).toFixed(2)+' ')}
fs.writeFileSync(path.join(OUT,'index.json'),JSON.stringify({tileSize:1000,origin:-8000,tiles:out}));console.log('\ntex',texSeen.size);
