// Exports what the Unity version needs for traffic and pedestrians -> OUT/ai/
//  roads.json: road network (roads, intersections, traffic-light heads, regions, shore line, speed limits)
//  humans/<design>.raw.glb: each character design with named rig joints (hips, spine, headP, shL/elL, shR/elR,
//  hpL/knL, hpR/knR, gun_*) and materials named after their role (skin, shirt, pants, hair, shoe) for recolouring
//  cars/<type>.raw.glb: one model per car type with the body paint material named "paint" for recolouring
const {chromium}=require('playwright');const fs=require('fs');const path=require('path');
(async()=>{const OUT=path.join(process.argv[2],'ai');fs.mkdirSync(path.join(OUT,'humans'),{recursive:true});fs.mkdirSync(path.join(OUT,'cars'),{recursive:true});
const b=await chromium.launch();const p=await b.newPage({viewport:{width:500,height:300}});
p.on('pageerror',e=>console.log('PAGEERR',e.message));
await p.goto('http://localhost:8765/_x.html',{timeout:500000,waitUntil:'commit'});
await p.waitForFunction(()=>/World ready/.test((document.getElementById('loadmsg')||{}).textContent||''),null,{timeout:550000,polling:500});
await p.evaluate(()=>document.getElementById('start').click());await p.waitForTimeout(3000);await p.evaluate(()=>{const G=window.__vc;G.endIntro&&G.endIntro();for(let i=0;i<5;i++)G.tick(1/30)});
await p.addScriptTag({path:path.join(__dirname,'node_modules/three/examples/js/exporters/GLTFExporter.js')});
const net=await p.evaluate(()=>{const G=window.__vc,X=G.__exp,R=X.roads,N=X.nodes;const ri=new Map(R.map((r,i)=>[r,i])),ni=new Map(N.map((n,i)=>[n,i]));
 const r2=v=>Math.round(v*1000)/1000;
 const roads=R.map(r=>({o:r.o,c:r2(r.c),a:r2(r.a),b:r2(r.b),w:r2(r.w),type:r.type,sig:!!r.sig,...(r.lift?{lo:r.lift.lo,hi:r.lift.hi,rise:r.lift.rise,approach:r.lift.approach}:{}),cross:r.cross.filter(c=>ni.has(c.node)&&ri.has(c.other)).map(c=>({p:r2(c.p),n:ni.get(c.node),o:ri.get(c.other)}))}));
 const nodes=N.map(n=>({x:r2(n.x),z:r2(n.z),sig:!!n.sig,off:r2(Number.isFinite(n.off)?n.off:0),h:ri.has(n.h)?ri.get(n.h):-1,v:ri.has(n.v)?ri.get(n.v):-1,e:n.edges.filter(e=>ni.has(e.to)&&ri.has(e.road)).flatMap(e=>[ni.get(e.to),ri.get(e.road),e.dir,r2(e.len)])}));
 // traffic-light heads, same placement as buildSignals()
 const heads=[];for(const nd of (G.sigNodes||[])){if(!ni.has(nd))continue;for(const axis of['h','v'])for(const dir of[1,-1]){if(!X.sigHeadNeeded(nd,axis,dir))continue;
  const hx=axis==='h'?nd.x+dir*(nd.v.hw+1.8):nd.x-dir*nd.v.w*.25,hz=axis==='h'?nd.z+dir*nd.h.w*.25:nd.z+dir*(nd.h.hw+1.8),nx=axis==='h'?-dir:0,nz=axis==='v'?-dir:0;
  heads.push({n:ni.get(nd),axis,x:r2(hx+nx*.223),z:r2(hz+nz*.223),y:5.7,a:r2(Math.atan2(nx,nz))})}}
 const shore=[];for(let x=-8000;x<=8000;x+=20)shore.push(r2(X.shoreZ(x)));
 return {roads,nodes,heads,regions:X.REGIONS.map(r=>({n:r[0],x0:r[1],z0:r[2],x1:r[3],z1:r[4]})),shore:{x0:-8000,dx:20,z:shore},lim:X.LIM,cyc:X.CYC}});
fs.writeFileSync(path.join(OUT,'roads.json'),JSON.stringify(net));console.log('roads',net.roads.length,'nodes',net.nodes.length,'heads',net.heads.length);
if(process.env.ROADS_ONLY){await b.close();return}
// avenues.json: the downtown diagonals, roundabout and bayfront drive (AvenueTraffic.cs drives them)
const av=await p.evaluate(()=>window.__vc.__exp.dt2);if(av)fs.writeFileSync(path.join(OUT,'avenues.json'),JSON.stringify(av));console.log('avenues',!!av);
const exportGlb=async(fnSrc,arg)=>p.evaluate(async([src,arg])=>{const fn=eval(src);const g=fn(arg);const sc=new THREE.Scene();sc.add(g);sc.updateMatrixWorld(true);
 const buf=await new Promise(res=>new THREE.GLTFExporter().parse(sc,res,{binary:true,maxTextureSize:1024,onlyVisible:false}));
 const u8=new Uint8Array(buf);let s='';for(let i=0;i<u8.length;i+=0x8000)s+=String.fromCharCode.apply(null,u8.subarray(i,i+0x8000));return btoa(s)},[fnSrc,arg]);
// characters
const humanSrc=`(id=>{const X=window.__vc.__exp;const h=X.makeHuman({design:id,skin:0xc98e68,shirt:0x456b78,pants:0x283a58,hair:0x24170f});
 h.position.set(0,0,0);h.rotation.set(0,0,0);const u=h.userData;
 u.hips.name='hips';u.spine.name='spine';if(u.headP)u.headP.name='headP';u.A[0].sh.name='shL';u.A[0].el.name='elL';u.A[1].sh.name='shR';u.A[1].el.name='elR';
 u.Lg[0].hp.name='hpL';u.Lg[0].kn.name='knL';u.Lg[1].hp.name='hpR';u.Lg[1].kn.name='knR';if(u.gun)u.gun.name='gun';
 for(const k in (u.guns||{})){u.guns[k].name='gun_'+k;u.guns[k].visible=true}
 const named=new Map();for(const k in (u.m||{}))if(u.m[k]&&u.m[k].isMaterial)named.set(u.m[k],k);
 h.traverse(o=>{if(!o.isMesh)return;const ms=Array.isArray(o.material)?o.material:[o.material];o.material=ms.map(m=>{const c=m.clone();c.name=named.get(m)||m.name||'';for(const k of['map','normalMap','roughnessMap','emissiveMap'])if(c[k]&&c[k].image&&!(c[k].image instanceof HTMLCanvasElement||c[k].image instanceof HTMLImageElement))c[k]=null;return c});if(o.material.length===1)o.material=o.material[0]});
 return h})`;
const designs=['tourist','office','jogger','fisherman','officer','harbor','jasonC','luciaC'];
for(const d of designs){const r=await exportGlb(humanSrc,d);fs.writeFileSync(path.join(OUT,'humans',d+'.raw.glb'),Buffer.from(r,'base64'));process.stdout.write(d+' ')}
// cars, one per type with named paint
const carSrc=`(tk=>{const X=window.__vc.__exp,t=X.CAR_TYPES[tk];const col=t.colors[0];const v=X.makeCarVisual(tk,col);const g=v.g;g.position.set(0,0,0);g.rotation.set(0,0,0);v.ch.name='chassis';
 (v.wheels||[]).forEach((w,n)=>{if(w.piv)w.piv.name='wheelpiv_'+n+(w.front?'_F':'');if(w.w)w.w.name='wheel_'+n+(w.front?'_F':'')});if(v.beam)v.beam.visible=false;
 const seen=new Map();g.traverse(o=>{if(!o.isMesh||!o.material||Array.isArray(o.material))return;let m=seen.get(o.material);if(!m){m=o.material.clone();if(m.map&&m.map.image&&m.map.image.data)m.map=null;if(m.isMeshPhysicalMaterial&&m.clearcoat===1&&o.material.map&&m.color.getHex()===0xffffff){m.name='paint';m.map=null;m.color.setHex(col)}seen.set(o.material,m)}o.material=m});
 g.traverse(o=>{if(!o.visible)o.parent&&o.parent.remove(o)});return g})`;
const types=await p.evaluate(()=>{const CT=window.__vc.__exp.CAR_TYPES;return Object.keys(CT).filter(k=>!CT[k].aircraft&&!CT[k].boat)});
for(const tk of types){const r=await exportGlb(carSrc,tk);fs.writeFileSync(path.join(OUT,'cars',tk+'.raw.glb'),Buffer.from(r,'base64'));process.stdout.write(tk+' ')}
console.log('\ndone');await b.close()})();
