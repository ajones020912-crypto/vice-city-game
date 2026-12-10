const {chromium}=require('playwright');const fs=require('fs');const path=require('path');
(async()=>{const OUT=process.argv[2];const b=await chromium.launch();const p=await b.newPage({viewport:{width:500,height:300}});
await p.goto('http://localhost:8765/_x.html',{timeout:500000,waitUntil:'commit'});
await p.waitForFunction(()=>/World ready/.test((document.getElementById('loadmsg')||{}).textContent||''),null,{timeout:550000,polling:500});
await p.evaluate(()=>document.getElementById('start').click());await p.waitForTimeout(3000);
const r=await p.evaluate(()=>{const G=window.__vc,X=G.__exp;G.endIntro&&G.endIntro();for(let i=0;i<5;i++)G.tick(1/30);
 const toPng=(data,w,h)=>{const c=document.createElement('canvas');c.width=w;c.height=h;const ctx=c.getContext('2d');const im=ctx.createImageData(w,h);im.data.set(data);ctx.putImageData(im,0,0);return c.toDataURL('image/png').split(',')[1]};
 const dt=X.waterU.depthTex.value;const ct=X.skyU.cloudTex.value;let cloud;
 if(ct.image instanceof HTMLCanvasElement)cloud=ct.image.toDataURL('image/png').split(',')[1];else cloud=toPng(ct.image.data,ct.image.width,ct.image.height);
 const sc=G.scene;const hemi=sc.children.find(l=>l.isHemisphereLight),sun=sc.children.find(l=>l.isDirectionalLight);
 return {depth:toPng(dt.image.data,dt.image.width,dt.image.height),dw:dt.image.width,cloud,WL:X.WL,sky:{top:X.skyU.top.value.toArray(),hor:X.skyU.hor.value.toArray(),sunDir:X.skyU.sunDir.value.toArray(),night:X.skyU.night.value,tw:X.skyU.tw.value},
  fog:{c:sc.fog.color.toArray(),near:sc.fog.near,far:sc.fog.far},water:{fogNear:X.waterU.fogNear.value,fogFar:X.waterU.fogFar.value},exposure:X.renderer.toneMappingExposure,tone:X.renderer.toneMapping,
  hemi:{sky:hemi.color.toArray(),ground:hemi.groundColor.toArray(),i:hemi.intensity},sun:{c:sun.color.toArray(),i:sun.intensity,dir:sun.position.clone().sub(sun.target.position).normalize().toArray(),shadow:sun.castShadow},
  amb:sc.children.filter(l=>l.isAmbientLight).map(l=>[l.color.toArray(),l.intensity]),cam:{fov:G.camera?G.camera.fov:null,near:G.camera&&G.camera.near,far:G.camera&&G.camera.far},spawn:{x:G.pl.x,y:G.pl.y,z:G.pl.z,ry:G.pl.ry||G.pl.h||0}}});
fs.writeFileSync(path.join(OUT,'waterdepth.png'),Buffer.from(r.depth,'base64'));fs.writeFileSync(path.join(OUT,'clouds.png'),Buffer.from(r.cloud,'base64'));delete r.depth;delete r.cloud;
fs.writeFileSync(path.join(OUT,'env.json'),JSON.stringify(r,null,1));console.log(JSON.stringify(r));await b.close()})();
