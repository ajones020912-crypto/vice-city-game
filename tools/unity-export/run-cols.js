const {chromium}=require('playwright');const fs=require('fs');const path=require('path');
(async()=>{const OUT=process.argv[2];fs.mkdirSync(OUT,{recursive:true});
const b=await chromium.launch();const p=await b.newPage({viewport:{width:500,height:300}});
await p.goto('http://localhost:8765/_x.html',{timeout:500000,waitUntil:'commit'});
await p.waitForFunction(()=>/World ready/.test((document.getElementById('loadmsg')||{}).textContent||''),null,{timeout:550000,polling:500});
const r=await p.evaluate(()=>{const G=window.__vc;const {heightAt,colAll,WS}=G.__exp;
 // terrain: sample heightAt on a 2049x2049 grid over the 16 km map (includes decks/runways)
 const N=2049,W=WS*2,out=new Int16Array(N*N);let lo=1e9,hi=-1e9;
 for(let j=0;j<N;j++)for(let i=0;i<N;i++){const x=-WS+i*W/(N-1),z=-WS+j*W/(N-1);const h=heightAt(x,z);lo=Math.min(lo,h);hi=Math.max(hi,h);out[j*N+i]=Math.round(h*20)}
 const u8=new Uint8Array(out.buffer);let s='';for(let i=0;i<u8.length;i+=0x8000)s+=String.fromCharCode.apply(null,u8.subarray(i,i+0x8000));
 const boxes=colAll.map(c=>[+c.x0.toFixed(2),+c.z0.toFixed(2),+c.x1.toFixed(2),+c.z1.toFixed(2),+(c.h||0).toFixed(2),+heightAt((c.x0+c.x1)/2,(c.z0+c.z1)/2).toFixed(2)]);
 const sc=G.scene,lights=sc.children.filter(l=>l.isLight&&l.intensity>0).map(l=>({t:l.type,c:'#'+l.color.getHexString(),i:l.intensity,g:l.groundColor?'#'+l.groundColor.getHexString():null,p:l.position.toArray()}));
 return {N,WS,scale:.05,lo,hi,b64:btoa(s),boxes,spawn:{x:G.pl.x,y:G.pl.y,z:G.pl.z},fog:{c:'#'+sc.fog.color.getHexString(),near:sc.fog.near,far:sc.fog.far},lights,exposure:G.renderer?G.renderer.toneMappingExposure:null,
  waterY:typeof WATER_Y!=='undefined'?WATER_Y:null}});
fs.writeFileSync(path.join(OUT,'heights.bin'),Buffer.from(r.b64,'base64'));delete r.b64;
fs.writeFileSync(path.join(OUT,'world.json'),JSON.stringify(r));console.log('boxes',r.boxes.length,'h',r.lo,r.hi,'spawn',JSON.stringify(r.spawn),JSON.stringify(r.lights),r.exposure,JSON.stringify(r.fog));await b.close()})();
