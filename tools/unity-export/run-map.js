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
 ctx.fillStyle='#183a4f';ctx.fillRect(0,0,size,size);
 const map=X.radarMap;if(map){const mk=map.width/(WS*2);ctx.save();ctx.translate(size/2,size/2);ctx.rotate(Math.PI/2);ctx.scale(scale/mk,scale/mk);ctx.translate(-(cx+WS)*mk,-(cz+WS)*mk);ctx.imageSmoothingEnabled=true;ctx.drawImage(map,0,0);ctx.restore()}
 const wx0=X0,wx1=cx+half,wz0=cz-half,wz1=Z1;
 if(withDetail&&X.BLD){ctx.fillStyle='#52606c';ctx.strokeStyle='#33404b';ctx.lineWidth=.8;for(const b of X.BLD){if(b.x1<wx0||b.x0>wx1||b.z1<wz0||b.z0>wz1)continue;const q=project(b.x0,b.z1),w=(b.z1-b.z0)*scale,h=(b.x1-b.x0)*scale;ctx.fillRect(q[0],q[1],w,h);ctx.strokeRect(q[0],q[1],w,h)}}
 ctx.lineCap='round';ctx.lineJoin='round';
 for(const r of X.roads){const ax=r.o==='h'?r.a:r.c,az=r.o==='h'?r.c:r.a,bx=r.o==='h'?r.b:r.c,bz=r.o==='h'?r.c:r.b;const a=project(ax,az),b=project(bx,bz),path=()=>{ctx.beginPath();ctx.moveTo(a[0],a[1]);ctx.lineTo(b[0],b[1]);ctx.stroke()};ctx.strokeStyle='#14212b';ctx.lineWidth=r.w*scale+1.5;path();ctx.strokeStyle=r.type==='dirt'?'#8c8170':r.type==='hwy'?'#d4dde1':'#b5c2cc';ctx.lineWidth=Math.max(1,r.w*scale*.8);path();if(r.type==='hwy'){ctx.strokeStyle='#bda76d';ctx.lineWidth=Math.max(.7,scale*.65);path()}}
 try{G.cityExpressways&&G.cityExpressways.paint(ctx,project,scale,true,[wx0,wz0,wx1,wz1])}catch(e){}
 return {png:c.toDataURL('image/png'),x0:X0,z1:Z1,res,size}},[size,half,cx,cz,withDetail]);
const near=await render(8192,6000,0,0,true);fs.writeFileSync(path.join(OUT,'map.png'),Buffer.from(near.png.split(',')[1],'base64'));
const far=await render(2048,8000,0,0,false);fs.writeFileSync(path.join(OUT,'mapfar.png'),Buffer.from(far.png.split(',')[1],'base64'));
fs.writeFileSync(path.join(OUT,'map.json'),JSON.stringify({near:{x0:near.x0,z1:near.z1,res:near.res,size:near.size},far:{x0:far.x0,z1:far.z1,res:far.res,size:far.size}}));
console.log('map done',near.res,far.res);await b.close()})();
