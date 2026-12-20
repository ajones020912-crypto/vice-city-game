// Renders the minimap image the way drawMini() draws it (radar background, building footprints, roads,
// expressways), already north-up (north = world -x): pixel column = (Z1 - z)/res, row = (x - X0)/res.
// -> OUT/ai/map.png + map.json {x0,z1,res,size}; a coarse whole-world version -> OUT/ai/mapfar.png
const {chromium}=require('playwright');const fs=require('fs');const path=require('path');
(async()=>{const OUT=path.join(process.argv[2],'ai');fs.mkdirSync(OUT,{recursive:true});
const b=await chromium.launch();const p=await b.newPage({viewport:{width:500,height:300}});
await p.goto('http://localhost:8765/_x.html',{timeout:500000,waitUntil:'commit'});
await p.waitForFunction(()=>/World ready/.test((document.getElementById('loadmsg')||{}).textContent||''),null,{timeout:550000,polling:500});
await p.evaluate(()=>document.getElementById('start').click());await p.waitForTimeout(3000);await p.evaluate(()=>{const G=window.__vc;G.endIntro&&G.endIntro();for(let i=0;i<5;i++)G.tick(1/30)});
const render=async(size,half,cx,cz,withDetail)=>p.evaluate(([size,half,cx,cz,withDetail])=>{const G=window.__vc,X=G.__exp,WS=X.WS;
 const c=document.createElement('canvas');c.width=c.height=size;const ctx=c.getContext('2d');const res=half*2/size,X0=cx-half,Z1=cz+half;
 const scale=1/res,project=(x,z)=>[(Z1-z)*scale,(x-X0)*scale];
 ctx.fillStyle='#1c4562';ctx.fillRect(0,0,size,size);
 const map=X.radarMap;if(map){const mk=map.width/(WS*2);ctx.save();ctx.translate(size/2,size/2);ctx.rotate(Math.PI/2);ctx.scale(scale/mk,scale/mk);ctx.translate(-(cx+WS)*mk,-(cz+WS)*mk);ctx.imageSmoothingEnabled=true;ctx.drawImage(map,0,0);ctx.restore()}
 {// land / water from the terrain height (the radar picture has no ground colour under the city); radar green = parks
  const N=2048,cell=half*2/N,L=new Float32Array(N*N),wl=X.WL;
  for(let r=0;r<N;r++){const x=X0+(r+.5)*cell;for(let c=0;c<N;c++){const z=Z1-(c+.5)*cell;L[r*N+c]=X.heightAt(x,z)-wl}}
  const land=(px,py)=>{const fx=Math.min(N-1.001,Math.max(0,px/size*N-.5)),fy=Math.min(N-1.001,Math.max(0,py/size*N-.5)),c0=fx|0,r0=fy|0,tx=fx-c0,ty=fy-r0;
   const v=(L[r0*N+c0]*(1-tx)+L[r0*N+c0+1]*tx)*(1-ty)+(L[(r0+1)*N+c0]*(1-tx)+L[(r0+1)*N+c0+1]*tx)*ty;return Math.min(1,Math.max(0,(v-.05)/.35))};
  const BAND=512;for(let y0=0;y0<size;y0+=BAND){const hh=Math.min(BAND,size-y0),im=ctx.getImageData(0,y0,size,hh),d=im.data;
  for(let i=0,p=0;i<d.length;i+=4,p++){const px=p%size,py=y0+(p/size|0);const r=d[i],g=d[i+1],b=d[i+2];const k=land(px+.5,py+.5);
   let lr=40,lg=45,lb=51;if(g>r+10&&g>b+4){lr=44;lg=62;lb=48}
   d[i]=Math.round(29+(lr-29)*k);d[i+1]=Math.round(67+(lg-67)*k);d[i+2]=Math.round(96+(lb-96)*k)}
  ctx.putImageData(im,0,y0)}}
 const wx0=X0,wx1=cx+half,wz0=cz-half,wz1=Z1;
 if(withDetail&&X.BLD){ctx.fillStyle='#3a424b';ctx.strokeStyle='#4a535d';ctx.lineWidth=.8;for(const b of X.BLD){if(b.x1<wx0||b.x0>wx1||b.z1<wz0||b.z0>wz1)continue;const q=project(b.x0,b.z1),w=(b.z1-b.z0)*scale,h=(b.x1-b.x0)*scale;ctx.fillRect(q[0],q[1],w,h);ctx.strokeRect(q[0],q[1],w,h)}}
 ctx.lineCap='round';ctx.lineJoin='round';
 for(const r of X.roads){const ax=r.o==='h'?r.a:r.c,az=r.o==='h'?r.c:r.a,bx=r.o==='h'?r.b:r.c,bz=r.o==='h'?r.c:r.b;const a=project(ax,az),b=project(bx,bz),path=()=>{ctx.beginPath();ctx.moveTo(a[0],a[1]);ctx.lineTo(b[0],b[1]);ctx.stroke()};ctx.strokeStyle='#15191d';ctx.lineWidth=r.w*scale+2.5;path();ctx.strokeStyle=r.type==='dirt'?'#7a6a50':r.type==='hwy'?'#e0b54e':'#8d99a3';ctx.lineWidth=Math.max(1.4,r.w*scale*.86);path()}
 try{const f=X.dt2Paint||window.dt2Paint;f&&f(ctx,project,scale,true)}catch(e){console.log('dt2Paint',e.message)}
 try{G.cityExpressways&&G.cityExpressways.paint(ctx,project,scale,true,[wx0,wz0,wx1,wz1])}catch(e){}
 return {png:c.toDataURL('image/png'),x0:X0,z1:Z1,res,size}},[size,half,cx,cz,withDetail]);
// the detailed map at 0.73 m per pixel (sharp on high-DPI screens): four 6 km quadrants of 8192 px, stitched by tile-map.py
for(const [qr,cx] of [[0,-3000],[1,3000]])for(const [qc,cz] of [[0,3000],[1,-3000]]){const q=await render(8192,3000,cx,cz,true);
 fs.writeFileSync(path.join(OUT,`map_q${qr}${qc}.png`),Buffer.from(q.png.split(',')[1],'base64'));console.log('quadrant',qr,qc)}
const near={x0:-6000,z1:6000,res:6000/8192,size:16384};
const far=await render(2048,8000,0,0,false);fs.writeFileSync(path.join(OUT,'mapfar.png'),Buffer.from(far.png.split(',')[1],'base64'));
fs.writeFileSync(path.join(OUT,'map.json'),JSON.stringify({near:{x0:near.x0,z1:near.z1,res:near.res,size:near.size},far:{x0:far.x0,z1:far.z1,res:far.res,size:far.size}}));
console.log('map done',near.res,far.res);await b.close()})();
