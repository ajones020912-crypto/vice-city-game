// HQ_TREES_V1: high-quality trees. The world generator used to bake every palm, oak, pine, cypress and mangrove into
// the merged scenery chunks as a handful of cones and icospheres. It now only records where each tree stands
// (VCTrees.add) and this file draws them: procedural models with a painted bark/leaf atlas (alpha-cut leaves),
// two levels of detail, wind with rolling gusts, and GPU instancing so thousands of trees cost a couple of dozen draw calls.
// The seeded scenery RNG is never touched here, so the rest of the world is generated exactly as before.
(function(root){
 'use strict';
 const TAU=Math.PI*2,S=2048,PAD=6;
 // deterministic little RNG for model building and per-tree variation (independent of the game's rnd())
 function mul(seed){let a=seed>>>0;return()=>{a=(a+0x6D2B79F5)>>>0;let t=a;t=Math.imul(t^t>>>15,t|1);t^=t+Math.imul(t^t>>>7,t|61);return((t^t>>>14)>>>0)/4294967296}}
 const hash=(x,z)=>{let h=Math.imul((x*73.1)|0,0x27d4eb2d)^Math.imul((z*91.7)|0,0x165667b1);h=Math.imul(h^h>>>15,0x85ebca6b);return(h^h>>>13)>>>0};
 const norm=v=>{const l=Math.hypot(v[0],v[1],v[2])||1;return[v[0]/l,v[1]/l,v[2]/l]};
 const add=(a,b,k=1)=>[a[0]+b[0]*k,a[1]+b[1]*k,a[2]+b[2]*k];
 const cross=(a,b)=>[a[1]*b[2]-a[2]*b[1],a[2]*b[0]-a[0]*b[2],a[0]*b[1]-a[1]*b[0]];
 const lerp=(a,b,t)=>a+(b-a)*t;

 // ---------------- texture atlas ----------------
 // [x, y, w, h] in pixels of a 2048 x 2048 atlas (canvas y down; v = y / S)
 const R={
  palmBark:[0,0,256,1024],oakBark:[256,0,256,1024],pineBark:[512,0,128,1024],cypBark:[640,0,128,1024],
  frond:[768,0,1280,300],dead:[768,320,1280,300],
  shaft:[768,660,96,96],nut:[880,660,96,96],oakCore:[992,660,96,96],pineCore:[1104,660,96,96],cypCore:[1216,660,96,96],mangCore:[1328,660,96,96],
  oakLeaf:[0,1040,512,512],pineBranch:[512,1040,512,512],cypLeaf:[1024,1040,512,512],moss:[1552,1040,240,640],mangLeaf:[1800,1040,240,240]
 };
 function paintAtlas(){
  const cv=document.createElement('canvas');cv.width=cv.height=S;const x=cv.getContext('2d'),r=mul(99);
  const rgb=(c,a=1)=>`rgba(${c[0]|0},${c[1]|0},${c[2]|0},${a})`;
  const jit=(c,k)=>[c[0]*(1+(r()-.5)*k),c[1]*(1+(r()-.5)*k),c[2]*(1+(r()-.5)*k)];
  const clip=(reg,fn)=>{x.save();x.beginPath();x.rect(reg[0],reg[1],reg[2],reg[3]);x.clip();fn(...reg);x.restore()};
  const speckle=(reg,n,c,k,sz)=>clip(reg,(X,Y,W,H)=>{for(let i=0;i<n;i++){x.fillStyle=rgb(jit(c,k),.35+r()*.5);x.fillRect(X+r()*W,Y+r()*H,sz*(.5+r()),sz*(.5+r()))}});
  // palm bark: grey-brown trunk with raised leaf-scar rings and fine vertical fibres
  clip(R.palmBark,(X,Y,W,H)=>{x.fillStyle=rgb([118,104,88]);x.fillRect(X,Y,W,H);
   for(let i=0;i<900;i++){x.strokeStyle=rgb(jit([128,112,94],.35),.5);x.lineWidth=1+r()*2;const px=X+r()*W,py=Y+r()*H;x.beginPath();x.moveTo(px,py);x.lineTo(px+(r()-.5)*3,py+8+r()*26);x.stroke()}
   for(let yy=Y;yy<Y+H;yy+=34+r()*10){const wob=r()*6;x.fillStyle=rgb(jit([72,62,52],.2),.85);x.fillRect(X,yy+wob,W,4+r()*3);
    x.fillStyle=rgb(jit([164,150,128],.15),.7);x.fillRect(X,yy+wob+6,W,6+r()*4);
    for(let k=0;k<10;k++){x.fillStyle=rgb([84,72,60],.6);x.fillRect(X+r()*W,yy+wob+2,10+r()*30,2)}}});
  speckle(R.palmBark,2500,[100,90,78],.5,3);
  // oak bark: dark furrowed bark
  clip(R.oakBark,(X,Y,W,H)=>{x.fillStyle=rgb([74,62,50]);x.fillRect(X,Y,W,H);
   for(let i=0;i<70;i++){let px=X+r()*W,py=Y-20;x.strokeStyle=rgb(jit([38,32,27],.3),.9);x.lineWidth=2+r()*5;x.beginPath();x.moveTo(px,py);while(py<Y+H+20){py+=14+r()*20;px+=(r()-.5)*10;x.lineTo(px,py)}x.stroke()}
   for(let i=0;i<600;i++){x.fillStyle=rgb(jit([110,98,84],.3),.4);x.fillRect(X+r()*W,Y+r()*H,3+r()*8,10+r()*30)}});
  speckle(R.oakBark,1800,[60,70,50],.6,3);
  // pine bark: reddish-brown plates
  clip(R.pineBark,(X,Y,W,H)=>{x.fillStyle=rgb([70,46,34]);x.fillRect(X,Y,W,H);
   for(let i=0;i<260;i++){x.fillStyle=rgb(jit([132,84,58],.35),.95);const w=14+r()*30,h=20+r()*44;x.fillRect(X+r()*W-w/2,Y+r()*H-h/2,w,h)}});
  // cypress bark: grey-tan stringy strips
  clip(R.cypBark,(X,Y,W,H)=>{x.fillStyle=rgb([112,96,82]);x.fillRect(X,Y,W,H);
   for(let i=0;i<220;i++){x.strokeStyle=rgb(jit(r()<.5?[150,132,112]:[78,66,58],.25),.8);x.lineWidth=1+r()*3;let px=X+r()*W,py=Y+r()*H;x.beginPath();x.moveTo(px,py);x.lineTo(px+(r()-.5)*6,py+40+r()*120);x.stroke()}});
  // palm frond: rachis along x (base at left), leaflets on both sides swept towards the tip
  const frond=(reg,green,tip)=>clip(reg,(X,Y,W,H)=>{const cy=Y+H/2;
   for(const side of[-1,1])for(let i=0;i<92;i++){const t=.05+.94*i/92+(r()-.5)*.006;if(r()<.05)continue;
    const prof=Math.pow(Math.sin(Math.PI*(.1+.88*t)),.7),L=H*.47*prof*(.85+.2*r()),ang=(48+r()*16)*Math.PI/180;
    const x0=X+t*W,y0=cy+side*4,x1=x0+Math.cos(ang)*L,y1=y0+side*Math.sin(ang)*L,wid=H*.024*(.7+.5*prof);
    const g=jit(green,.25),dx=x1-x0,dy=y1-y0,ln=Math.hypot(dx,dy),nx=-dy/ln,ny=dx/ln;
    x.fillStyle=rgb(g);x.beginPath();for(let k=0;k<=12;k++){const u=k/12,ww=wid*Math.pow(Math.sin(Math.PI*Math.min(1,u*1.05)),.6)*(1-.85*u*u*u);x.lineTo(x0+dx*u+nx*ww,y0+dy*u+ny*ww+side*7*u*u)}
    for(let k=12;k>=0;k--){const u=k/12,ww=wid*Math.pow(Math.sin(Math.PI*Math.min(1,u*1.05)),.6)*(1-.85*u*u*u);x.lineTo(x0+dx*u-nx*ww,y0+dy*u-ny*ww+side*7*u*u)}x.fill();
    if(r()<.4){x.strokeStyle=rgb(jit(tip,.2));x.lineWidth=wid*1.2;x.beginPath();x.moveTo(x0+dx*.82,y0+dy*.82+side*5);x.lineTo(x1,y1+side*7);x.stroke()}
    x.strokeStyle=rgb([g[0]*1.35,g[1]*1.25,g[2]*1.2],.8);x.lineWidth=1.4;x.beginPath();x.moveTo(x0,y0);x.lineTo(x0+dx*.9,y0+dy*.9+side*5);x.stroke()}
   x.strokeStyle=rgb(tip);x.lineWidth=9;x.beginPath();x.moveTo(X,cy);x.lineTo(X+W,cy);x.stroke();
   x.strokeStyle=rgb([tip[0]*1.2,tip[1]*1.2,tip[2]*1.2]);x.lineWidth=3;x.beginPath();x.moveTo(X,cy-2);x.lineTo(X+W,cy-2);x.stroke()});
  frond(R.frond,[64,112,42],[128,124,70]);frond(R.dead,[138,108,64],[160,128,82]);
  // solid patches (crown shaft, coconuts, inner crown cores)
  for(const [k,c] of[['shaft',[92,96,52]],['nut',[70,64,24]],['oakCore',[42,70,30]],['pineCore',[30,52,32]],['cypCore',[84,104,56]],['mangCore',[34,62,30]]]){
   const g=R[k];x.fillStyle=rgb(c);x.fillRect(g[0],g[1],g[2],g[3]);speckle(g,300,c,.6,6)}
  // broadleaf cluster: hundreds of small leaves, denser and darker in the middle
  const leafCluster=(reg,base,n,lw,lh)=>clip(reg,(X,Y,W,H)=>{const cx=X+W/2,cy=Y+H/2,rad=W*.47;
   for(let i=0;i<n;i++){const a=r()*TAU,d=Math.pow(r(),.6)*rad,px=cx+Math.cos(a)*d,py=cy+Math.sin(a)*d*.95;
    const sh=.62+.5*(1-d/rad)*0+.45*r(),c=jit([base[0]*sh,base[1]*sh,base[2]*sh],.2);
    x.save();x.translate(px,py);x.rotate(r()*TAU);x.fillStyle=rgb(c);x.beginPath();x.ellipse(0,0,lw*(.7+.5*r()),lh*(.7+.5*r()),0,0,TAU);x.fill();
    x.strokeStyle=rgb([c[0]*.7,c[1]*.7,c[2]*.7],.6);x.lineWidth=1;x.beginPath();x.moveTo(-lw,0);x.lineTo(lw,0);x.stroke();x.restore()}
   for(let i=0;i<14;i++){x.strokeStyle=rgb([70,58,44],.9);x.lineWidth=2;const a=r()*TAU;x.beginPath();x.moveTo(cx,cy);x.lineTo(cx+Math.cos(a)*rad*.7,cy+Math.sin(a)*rad*.7);x.stroke()}});
  leafCluster(R.oakLeaf,[70,112,46],1500,13,7);leafCluster(R.mangLeaf,[52,98,40],650,11,6);
  // pine branch: twig along x, bundles of needles fanning out, shorter towards the tip
  clip(R.pineBranch,(X,Y,W,H)=>{const cy=Y+H/2;
   for(let i=0;i<520;i++){const t=r(),px=X+8+t*(W-20),spread=H*.46*(1-t*.55)*(.4+.6*r()),a=(r()-.5)*2.4;
    const g=jit([42,82,44],.35);x.strokeStyle=rgb(g);x.lineWidth=1.6;x.beginPath();x.moveTo(px,cy+(r()-.5)*6);x.lineTo(px+Math.cos(a)*spread*.4+spread*.25,cy+Math.sin(a)*spread);x.stroke()}
   x.strokeStyle=rgb([88,62,40]);x.lineWidth=5;x.beginPath();x.moveTo(X,cy);x.lineTo(X+W*.9,cy);x.stroke()});
  // bald cypress: feathery flat sprays of soft light-green needles
  clip(R.cypLeaf,(X,Y,W,H)=>{const cx=X+W/2,cy=Y+H/2;
   for(let s=0;s<75;s++){const a=r()*TAU,d=r()*W*.32,sx=cx+Math.cos(a)*d,sy=cy+Math.sin(a)*d,b=r()*TAU,L=50+r()*90;
    for(let k=0;k<22;k++){const u=k/22,px=sx+Math.cos(b)*L*u,py=sy+Math.sin(b)*L*u;for(const sd of[-1,1]){const g=jit([92,124,58],.3);x.strokeStyle=rgb(g);x.lineWidth=1.6;x.beginPath();x.moveTo(px,py);x.lineTo(px+Math.cos(b+sd*1.3)*9*(1-u*.5),py+Math.sin(b+sd*1.3)*9*(1-u*.5));x.stroke()}}
    x.strokeStyle=rgb([96,80,60]);x.lineWidth=1.5;x.beginPath();x.moveTo(sx,sy);x.lineTo(sx+Math.cos(b)*L,sy+Math.sin(b)*L);x.stroke()}});
  // Spanish moss: grey-green strands hanging from the top edge
  clip(R.moss,(X,Y,W,H)=>{for(let i=0;i<70;i++){let px=X+8+r()*(W-16),py=Y;const L=H*(.2+.75*r()*r());x.strokeStyle=rgb(jit([118,126,100],.2),.95);x.lineWidth=1+r()*1.2;x.beginPath();x.moveTo(px,py);
   while(py<Y+L){py+=10;px+=(r()-.5)*7;x.lineTo(px,py)}x.stroke()}});
  // bleed leaf colours into the transparent texels so mipmaps don't get dark fringes
  const img=x.getImageData(0,0,S,S),d=img.data;let ar=0,ag=0,ab=0,an=0;
  for(let i=0;i<d.length;i+=4)if(d[i+3]>200){ar+=d[i];ag+=d[i+1];ab+=d[i+2];an++}
  const fill=[ar/an*.6,ag/an*.75,ab/an*.5];
  for(let i=0;i<d.length;i+=4)if(d[i+3]<8){d[i]=fill[0];d[i+1]=fill[1];d[i+2]=fill[2];d[i+3]=0}
  return img;
 }
 const uvR=(reg,s,t)=>[(reg[0]+PAD+s*(reg[2]-2*PAD))/S,(reg[1]+PAD+t*(reg[3]-2*PAD))/S];

 // ---------------- geometry builder ----------------
 class GB{
  constructor(){this.p=[];this.n=[];this.u=[];this.c=[];this.l=[];this.i=[];this.v=0}
  vert(p,n,uv,c,leaf){this.p.push(p[0],p[1],p[2]);const m=norm(n);this.n.push(m[0],m[1],m[2]);this.u.push(uv[0],uv[1]);this.c.push(c,c,c);this.l.push(leaf);return this.v++}
  tri(a,b,c){this.i.push(a,b,c)}
  // tube along a path of {c:[x,y,z], r}
  tube(path,sides,reg,leaf=0,shade=(t)=>1){let len=0;const L=[0];for(let k=1;k<path.length;k++){len+=Math.hypot(...[0,1,2].map(j=>path[k].c[j]-path[k-1].c[j]));L.push(len)}
   const base=this.v;let prevSide=null;
   for(let k=0;k<path.length;k++){const a=path[Math.max(0,k-1)].c,b=path[Math.min(path.length-1,k+1)].c,tan=norm([b[0]-a[0],b[1]-a[1],b[2]-a[2]]);
    let side=prevSide?norm(cross(cross(tan,prevSide),tan)):norm(cross(tan,Math.abs(tan[1])>.9?[1,0,0]:[0,1,0]));prevSide=side;const up=cross(side,tan);
    for(let s=0;s<=sides;s++){const a2=s/sides*TAU,d=add([side[0]*Math.cos(a2),side[1]*Math.cos(a2),side[2]*Math.cos(a2)],up,Math.sin(a2));
     this.vert(add(path[k].c,d,path[k].r),d,uvR(reg,s/sides,Math.min(1,L[k]/Math.max(len,1e-3))),shade(k/(path.length-1)),leaf)}}
   for(let k=0;k<path.length-1;k++)for(let s=0;s<sides;s++){const a=base+k*(sides+1)+s,b=a+sides+1;this.tri(a,b,a+1);this.tri(a+1,b,b+1)}}
  // flat card: centre, half-extent vectors ax (along s) and ay (along t)
  card(c,ax,ay,reg,n,shade,leaf=1,n2){const v0=this.vert(add(add(c,ax,-1),ay,-1),n,uvR(reg,0,1),shade,leaf),v1=this.vert(add(add(c,ax,1),ay,-1),n2||n,uvR(reg,1,1),shade,leaf),
   v2=this.vert(add(add(c,ax,1),ay,1),n2||n,uvR(reg,1,0),shade,leaf),v3=this.vert(add(add(c,ax,-1),ay,1),n,uvR(reg,0,0),shade,leaf);this.tri(v0,v1,v2);this.tri(v0,v2,v3)}
  // low-poly ellipsoid filled with a solid patch of the atlas
  blob(T,c,rx,ry,rz,reg,detail,shadeFn,leaf=1,rand){const g=new T.IcosahedronGeometry(1,detail),pa=g.attributes.position,uv=uvR(reg,.5,.5),seen=new Map(),idx=[];
   for(let k=0;k<pa.count;k++){const px=pa.getX(k),py=pa.getY(k),pz=pa.getZ(k),key=px.toFixed(3)+','+py.toFixed(3)+','+pz.toFixed(3);let vi=seen.get(key);
    if(vi===undefined){const j=rand?1+(rand()-.5)*.28:1,p=[c[0]+px*rx*j,c[1]+py*ry*j,c[2]+pz*rz*j];vi=this.vert(p,[px/rx,py/ry,pz/rz],uv,shadeFn(py),leaf);seen.set(key,vi)}idx.push(vi)}
   for(let k=0;k<idx.length;k+=3)this.tri(idx[k],idx[k+1],idx[k+2]);g.dispose()}
  geometry(T){const g=new T.BufferGeometry();g.setAttribute('position',new T.Float32BufferAttribute(this.p,3));g.setAttribute('normal',new T.Float32BufferAttribute(this.n,3));
   g.setAttribute('uv',new T.Float32BufferAttribute(this.u,2));g.setAttribute('color',new T.Float32BufferAttribute(this.c,3));g.setAttribute('aLeaf',new T.Float32BufferAttribute(this.l,1));
   g.setIndex(this.v>65535?new T.Uint32BufferAttribute(this.i,1):new T.Uint16BufferAttribute(this.i,1));g.computeBoundingSphere();return g}
 }
 // a leaf card somewhere on the surface of a crown cluster, normal pointing away from the crown centre
 function leafCards(gb,r,ctr,rx,ry,rz,crown,n,size,reg,shadeOf,flat=0){
  for(let i=0;i<n;i++){const a=r()*TAU,e=Math.asin(r()*2-1)*(1-flat*.5),k=.55+.5*r();
   const p=[ctr[0]+Math.cos(a)*Math.cos(e)*rx*k,ctr[1]+Math.sin(e)*ry*k,ctr[2]+Math.sin(a)*Math.cos(e)*rz*k];
   const out=norm([p[0]-crown[0],(p[1]-crown[1])*1.2+.35,p[2]-crown[2]]);
   let ax=norm([r()-.5,(r()-.5)*(1-flat),r()-.5]),ay=norm(cross(out,ax));if(flat){ay=norm([ay[0],ay[1]*(1-flat),ay[2]])}ax=norm(cross(ay,out));
   const sz=size*(.8+.4*r());gb.card(p,[ax[0]*sz/2,ax[1]*sz/2,ax[2]*sz/2],[ay[0]*sz/2,ay[1]*sz/2,ay[2]*sz/2],reg,out,shadeOf(p))}
 }

 // ---------------- species ----------------
 // Every model stands on its origin. Sizes match the old baked trees at scale 1 so the world keeps its look.
 const SP={};
 // Palm: trunk bending 1.1 m towards +X, crown at 7 m (like the old palm and Unity's palm.glb).
 SP.palm={variants:3,build(T,v,lod){const r=mul(11+v*7),gb=new GB(),H=7,bend=1.1,axis=t=>[bend*t*t,H*t,0];
  const rings=lod?5:20,sides=lod?5:10,path=[];for(let k=0;k<=rings;k++){const t=k/rings;path.push({c:axis(t),r:.3-.13*t+.16*Math.exp(-t*16)})}
  gb.tube(path,sides,R.palmBark,0,t=>.78+.28*t);
  const top=axis(1);gb.tube([{c:add(top,[0,-.3,0]),r:.21},{c:add(top,[0,.15,0]),r:.3},{c:add(top,[0,.5,0]),r:.27},{c:add(top,[0,.8,0]),r:.08}],lod?5:9,R.shaft,0,()=>.9);
  const frond=(reg,az,elev,L,droop,width,fold,seg)=>{const dir=[Math.cos(az),0,Math.sin(az)],lat=[-Math.sin(az),0,Math.cos(az)];let p=add(top,[dir[0]*.15,.62,dir[2]*.15]),th=elev;const ds=L/seg,base=gb.v;
   for(let s=0;s<=seg;s++){const u=s/seg,fwd=[dir[0]*Math.cos(th),Math.sin(th),dir[2]*Math.cos(th)],up=norm(cross(lat,fwd)),w=width*(.25+.75*Math.min(1,u*6)),f=fold*(.6+.4*u),sh=.62+.45*u;
    for(const a of[-1,0,1]){const q=add(add(p,lat,a*w*Math.cos(f)),up,-Math.abs(a)*w*Math.sin(f));gb.vert(q,add(up,dir,.35),uvR(reg,u,.5+.5*a),sh,1)}
    p=add(p,fwd,ds);th-=droop*ds*(.4+1.6*u)}
   for(let s=0;s<seg;s++){const a=base+s*3,b=a+3;gb.tri(a,b,a+1);gb.tri(a+1,b,b+1);gb.tri(a+1,b+1,a+2);gb.tri(a+2,b+1,b+2)}};
  const n=lod?9:14+v;for(let i=0;i<n;i++){const tier=(i*7)%n/n;frond(R.frond,i/n*TAU+(r()-.5)*.3,(70-78*tier+(r()-.5)*14)*Math.PI/180,3.9+r()*.8,.18+r()*.12+.1*tier,.85+r()*.15,(18+r()*12)*Math.PI/180,lod?4:11)}
  if(!lod){for(let i=0;i<2+v%2;i++)frond(R.dead,r()*TAU,(-62+r()*16)*Math.PI/180,2.8+r()*.6,.08,.6,.7,6);
   for(let c=0;c<5+v;c++){const a=c/(5+v)*TAU+r()*.3;gb.blob(T,add(top,[Math.cos(a)*.3,.18+r()*.14,Math.sin(a)*.3]),.13,.15,.13,R.nut,0,()=>.9,0)}}
  return gb}};
 // Oak (Florida live oak): short trunk, a few spreading limbs, broad crown of leaf clusters. Crown about 7 m wide.
 SP.oak={variants:3,build(T,v,lod){const r=mul(31+v*13),gb=new GB(),crown=[0,4.6,0];
  gb.tube([{c:[0,-.2,0],r:.5},{c:[0,.3,0],r:.36},{c:[0,1.4,0],r:.3},{c:[.05,2.3,0],r:.27}],lod?5:9,R.oakBark,0,t=>.8+.2*t);
  const nl=4+(v%2),cl=[[0,5.7,0,1.9,1.2,1.9]];
  for(let i=0;i<nl;i++){const a=i/nl*TAU+r()*.7,d=1.9+r()*.8,y=3.9+r()*1.1,end=[Math.cos(a)*d,y,Math.sin(a)*d];
   gb.tube([{c:[0,2.1,0],r:.2},{c:[end[0]*.45,lerp(2.1,y,.6)+.25,end[2]*.45],r:.14},{c:end,r:.07}],lod?4:6,R.oakBark,0,()=>.75);
   cl.push([end[0],y+.35,end[2],1.55+r()*.5,1.05+r()*.3,1.55+r()*.5])}
  const shade=p=>Math.min(1.08,.5+.62*Math.max(0,(p[1]-2.4)/4.2)+.1*Math.hypot(p[0],p[2])/3.4);
  for(const [x,y,z,rx,ry,rz] of cl){gb.blob(T,[x,y,z],rx*(lod?.78:.66),ry*(lod?.78:.66),rz*(lod?.78:.66),R.oakCore,lod?0:1,py=>.55+.4*(py*.5+.5),1,r);
   leafCards(gb,r,[x,y,z],rx,ry,rz,crown,lod?6:32,lod?2.5:1.6,R.oakLeaf,shade)}
  return gb}};
 // Pine: straight trunk with whorls of drooping needle branches, conical. Model is 6.6 m tall at h = 7.
 SP.pine={variants:2,build(T,v,lod){const r=mul(51+v*5),gb=new GB(),Ht=6.6;
  gb.tube([{c:[0,-.1,0],r:.27},{c:[0,1.2,0],r:.22},{c:[0,Ht*.6,0],r:.14},{c:[0,Ht,0],r:.03}],lod?4:7,R.pineBark,0,()=>.85);
  const tiers=lod?6:13;
  for(let k=0;k<tiers;k++){const t=k/(tiers-1),y=1.1+t*(Ht-1.5),L=(2.4*Math.pow(1-t,.9)+.35)*(.9+.2*r()),nb=lod?5:9,off=r()*TAU;
   for(let b=0;b<nb;b++){const a=off+b/nb*TAU+(r()-.5)*.4,dir=[Math.cos(a),0,Math.sin(a)],lat=[-dir[2],0,dir[0]],w=Math.max(.35,L*.42),p0=[dir[0]*.1,y,dir[2]*.1],
     p1=add(p0,[dir[0]*L*.55,L*.08,dir[2]*L*.55]),p2=add(p0,[dir[0]*L,-L*.28,dir[2]*L]),sh=.55+.5*t,nn=add(dir,[0,1.4,0],.6);
    const q=(p,s)=>[gb.vert(add(p,lat,-w),nn,uvR(R.pineBranch,s,0),sh,1),gb.vert(add(p,lat,w),nn,uvR(R.pineBranch,s,1),sh,1)];
    const A=q(p0,0),Bq=q(p1,.55),C=q(p2,1);gb.tri(A[0],Bq[0],A[1]);gb.tri(A[1],Bq[0],Bq[1]);gb.tri(Bq[0],C[0],Bq[1]);gb.tri(Bq[1],C[0],C[1])}}
  // dark inner cone so the tree reads as solid from a distance
  const cs=lod?6:9,base=gb.v;for(const [y,rad] of[[1.0,1.5],[Ht*.55,.9],[Ht+.15,.02]])for(let s=0;s<=cs;s++){const a=s/cs*TAU;gb.vert([Math.cos(a)*rad,y,Math.sin(a)*rad],[Math.cos(a),.6,Math.sin(a)],uvR(R.pineCore,.5,.5),.6+.15*y/Ht,1)}
  for(let k=0;k<2;k++)for(let s=0;s<cs;s++){const a=base+k*(cs+1)+s,b=a+cs+1;gb.tri(a,b,a+1);gb.tri(a+1,b,b+1)}
  return gb}};
 // Bald cypress: flared buttress, tall trunk, flat open crown of feathery sprays, Spanish moss. 9.5 m at h = 9.5.
 SP.cypress={variants:2,build(T,v,lod){const r=mul(71+v*3),gb=new GB(),Ht=9.5;
  gb.tube([{c:[0,-.3,0],r:1.05},{c:[0,.4,0],r:.8},{c:[0,1.3,0],r:.46},{c:[0,3.5,0],r:.33},{c:[.1,Ht-.6,0],r:.2},{c:[.15,Ht+.6,0],r:.05}],lod?5:10,R.cypBark,0,t=>.8+.2*t);
  if(!lod)for(let i=0;i<5;i++){const a=r()*TAU,d=1.4+r()*1.2,h=.35+r()*.35;gb.tube([{c:[Math.cos(a)*d,-.1,Math.sin(a)*d],r:.16},{c:[Math.cos(a)*d,h,Math.sin(a)*d],r:.05}],5,R.cypBark,0,()=>.8)}
  const cl=[[0,Ht+.5,0,2.4,.8,2.4]],nc=lod?3:5;
  for(let i=0;i<nc;i++){const a=i/nc*TAU+r(),d=1.4+r()*1.3,y=Ht*(.62+.3*r()),end=[Math.cos(a)*d,y,Math.sin(a)*d];
   gb.tube([{c:[0,y-1.2,0],r:.13},{c:end,r:.05}],lod?3:5,R.cypBark,0,()=>.75);cl.push([end[0],y+.2,end[2],1.6+r()*.6,.6+r()*.25,1.6+r()*.6])}
  const crown=[0,Ht*.85,0],shade=p=>.62+.42*Math.min(1,Math.max(0,(p[1]-Ht*.55)/(Ht*.5)));
  for(const [x,y,z,rx,ry,rz] of cl){if(lod)gb.blob(T,[x,y,z],rx*.45,ry*.45,rz*.45,R.cypCore,0,py=>.7+.3*(py*.5+.5),1,r);
   leafCards(gb,r,[x,y,z],rx,ry,rz,crown,lod?6:36,lod?2.6:1.8,R.cypLeaf,shade,.6);
   if(!lod)for(let m=0;m<2;m++){const a=r()*TAU,d=rx*(.3+.6*r()),L=1+r()*1.1,c=[x+Math.cos(a)*d,y-.2-L/2,z+Math.sin(a)*d],b=r()*Math.PI;
    gb.card(c,[Math.cos(b)*.28,0,Math.sin(b)*.28],[0,L/2,0],R.moss,[Math.sin(b),.2,-Math.cos(b)],.85,1)}}
  return gb}};
 // Red mangrove: arching prop roots and a low dense dome of glossy leaves (Key Lento canals).
 SP.mangrove={variants:2,build(T,v,lod){const r=mul(91+v),gb=new GB(),crown=[0,2.6,0];
  gb.tube([{c:[0,.9,0],r:.17},{c:[0,2.4,0],r:.12}],lod?4:6,R.oakBark,0,()=>.6);
  const nr=lod?5:12;for(let i=0;i<nr;i++){const a=i/nr*TAU+r()*.5,d=1.1+r()*.9,h=.9+r()*.5;gb.tube([{c:[0,h+.3,0],r:.06},{c:[Math.cos(a)*d*.4,h+.35,Math.sin(a)*d*.4],r:.055},{c:[Math.cos(a)*d*.85,h*.55,Math.sin(a)*d*.85],r:.05},{c:[Math.cos(a)*d,-.4,Math.sin(a)*d],r:.05}],lod?3:4,R.oakBark,0,()=>.55)}
  const shade=p=>.55+.5*Math.max(0,(p[1]-2.2)/2);
  for(const [x,y,z,rx,ry,rz] of[[0,2.8,0,2.3,1.1,2.1],[1.1,2.4,.6,1.6,.9,1.4],[-1,2.45,-.7,1.6,.9,1.4],[.2,2.3,-1.2,1.4,.8,1.3]]){gb.blob(T,[x,y,z],rx*.8,ry*.8,rz*.8,R.mangCore,lod?0:1,py=>.55+.4*(py*.5+.5),1,r);
   leafCards(gb,r,[x,y,z],rx,ry,rz,crown,lod?5:16,lod?2.2:1.5,R.mangLeaf,shade)}
  return gb}};

 // ---------------- instances ----------------
 const list=[];   // [species, x, y, z, sx, sy, rot, [tint r, g, b], tag]
 const VCTrees={list,ready:false,dirty:false,
  // rot is the yaw (radians, three.js rotation.y); tint multiplies the leaf colour
  add(type,x,y,z,s=1,sy=1,rot=0,tint,tag){if(!SP[type])return;const t=[type,x,y,z,s,s*sy,rot,tint||[1,1,1],tag];list.push(t);this.dirty=true;return t},
  // drop the trees matching pred (onRemove gets each one, e.g. to take its collision box away)
  remove(pred,onRemove){for(let i=list.length-1;i>=0;i--)if(pred(list[i])){onRemove&&onRemove(list[i]);list.splice(i,1);this.dirty=true}},
  count(){const c={};for(const t of list)c[t[0]]=(c[t[0]]||0)+1;return c}};
 let T,parent,mat,depth,uTime={value:0},meshes=[],cells=[],inst=[],lastKey='',frust,projM,sphere;
 const LOD0=[55,95,140,190];  // metres of full-detail trees by quality (Low, Medium, High, Ultra)
 function patch(sh,isDepth){sh.uniforms.uTime=uTime;
  sh.vertexShader=sh.vertexShader.replace('#include <common>','#include <common>\nattribute float aLeaf;\nattribute vec3 iTint;\nuniform float uTime;'+(isDepth?'':'\nvarying float vLeafTint;'))
   .replace('#include <begin_vertex>',`#include <begin_vertex>
 #ifdef USE_INSTANCING
  float ph=instanceMatrix[3][0]*.071+instanceMatrix[3][2]*.053;
 #else
  float ph=0.;
 #endif
  // WIND_V2: a steady sea breeze from the south-east with gusts that roll across the map. The whole tree leans and
  // rocks with height^2, leaves and frond tips flutter harder in a gust. Direction is turned into model space.
 #ifdef USE_INSTANCING
  vec3 wpos=vec3(instanceMatrix[3][0],0.,instanceMatrix[3][2]);
  vec3 wW=vec3(.8,0.,-.6),wdir=normalize(vec3(dot(instanceMatrix[0].xyz,wW),0.,dot(instanceMatrix[2].xyz,wW)));
 #else
  vec3 wpos=vec3(0.);vec3 wdir=vec3(.8,0.,-.6);
 #endif
  float roll=dot(wpos.xz,vec2(.8,-.6))*.018-uTime*.9;
  float gust=.35+.65*smoothstep(-.2,1.,sin(roll)*.6+sin(roll*.37+1.7)*.4);
  float hh=max(transformed.y,0.)/7.,h2=hh*hh;
  float rock=sin(uTime*1.6+ph)*.55+sin(uTime*2.9+ph*1.7)*.2;
  vec2 side=vec2(-wdir.z,wdir.x);
  vec2 sway=wdir.xz*(.1+.32*gust+.14*gust*rock)*h2+side*sin(uTime*1.2+ph*2.1)*.06*gust*h2;
  float fl=aLeaf*(sin(uTime*5.3+ph*3.+transformed.x*1.9+transformed.z*1.4)*.7+sin(uTime*8.1+transformed.y*2.3)*.3)*(.04+.11*gust)*hh;
  transformed.xz+=sway+vec2(fl,fl*.6);transformed.y+=fl*.7-length(sway)*.12;`);
  if(!isDepth)sh.vertexShader=sh.vertexShader.replace('#include <color_vertex>','#include <color_vertex>\n vColor.xyz*=mix(vec3(1.),iTint,aLeaf);');
 }
 function build(){
  T=root.THREE;const img=paintAtlas(),tex=new T.DataTexture(img.data,S,S,T.RGBAFormat);
  tex.flipY=false;tex.generateMipmaps=true;tex.minFilter=T.LinearMipmapLinearFilter;tex.magFilter=T.LinearFilter;tex.anisotropy=4;tex.encoding=T.sRGBEncoding;tex.needsUpdate=true;
  mat=new T.MeshStandardMaterial({map:tex,vertexColors:true,alphaTest:.42,side:T.DoubleSide,roughness:.82,metalness:0,envMapIntensity:.35});
  mat.onBeforeCompile=sh=>patch(sh,false);mat.customProgramCacheKey=()=>'vctrees';
  depth=new T.MeshDepthMaterial({depthPacking:T.RGBADepthPacking,map:tex,alphaTest:.42,side:T.DoubleSide});
  depth.onBeforeCompile=sh=>patch(sh,true);depth.customProgramCacheKey=()=>'vctrees-depth';
  frust=new T.Frustum();projM=new T.Matrix4();sphere=new T.Sphere();
  const m=new T.Matrix4(),q=new T.Quaternion(),e=new T.Euler(),p=new T.Vector3(),sc=new T.Vector3(),groups=new Map();
  // group by species and model variant
  inst=list.map(t=>{const sp=SP[t[0]],h=hash(t[1],t[3]),key=t[0]+(h%sp.variants);let g=groups.get(key);if(!g){g={sp:t[0],v:h%sp.variants,n:0};groups.set(key,g)}g.n++;
   e.set(0,t[6],0);q.setFromEuler(e);m.compose(p.set(t[1],t[2],t[3]),q,sc.set(t[4],t[5],t[4]));return{g,x:t[1],y:t[2],z:t[3],m:Float32Array.from(m.elements),tint:t[7]}});
  for(const g of groups.values()){g.mesh=[0,1].map(lod=>{const geo=SP[g.sp].build(T,g.v,lod).geometry(T);const ia=new T.InstancedBufferAttribute(new Float32Array(g.n*3),3);ia.setUsage(T.DynamicDrawUsage);geo.setAttribute('iTint',ia);
    const im=new T.InstancedMesh(geo,mat,g.n);im.instanceMatrix.setUsage(T.DynamicDrawUsage);im.count=0;im.frustumCulled=false;im.customDepthMaterial=depth;im.castShadow=lod===0;im.receiveShadow=true;im.matrixAutoUpdate=false;
    im.name='trees-'+g.sp+g.v+'-lod'+lod;parent.add(im);meshes.push(im);return im})}
  // 120 m cells for culling
  const cm=new Map();for(const it of inst){const k=Math.floor(it.x/120)+','+Math.floor(it.z/120);let c=cm.get(k);if(!c){c={items:[],x0:1e9,x1:-1e9,y0:1e9,y1:-1e9,z0:1e9,z1:-1e9};cm.set(k,c)}c.items.push(it);
   c.x0=Math.min(c.x0,it.x);c.x1=Math.max(c.x1,it.x);c.z0=Math.min(c.z0,it.z);c.z1=Math.max(c.z1,it.z);c.y0=Math.min(c.y0,it.y);c.y1=Math.max(c.y1,it.y)}
  cells=[...cm.values()].map(c=>({items:c.items,cx:(c.x0+c.x1)/2,cy:(c.y0+c.y1)/2+6,cz:(c.z0+c.z1)/2,r:Math.hypot(c.x1-c.x0,c.y1-c.y0+14,c.z1-c.z0)/2+9}));
  VCTrees.ready=true;VCTrees.dirty=false;lastKey='';
 }
 function clear(){for(const im of meshes){parent.remove(im);im.geometry.dispose();im.dispose&&im.dispose()}meshes=[];cells=[];inst=[]}
 // call every frame with the render camera
 VCTrees.update=function(camera,quality=2,time=0,far=1400){
  if(!parent||!list.length)return;if(this.dirty){if(this.ready)clear();build()}
  uTime.value=time;
  const cp=camera.position,key=[cp.x,cp.y,cp.z].map(v=>Math.round(v*2)).join()+'|'+camera.quaternion.toArray().map(v=>Math.round(v*60)).join()+'|'+quality+'|'+Math.round(far/20);
  if(key===lastKey)return;lastKey=key;
  camera.updateMatrixWorld();projM.multiplyMatrices(camera.projectionMatrix,camera.matrixWorldInverse);frust.setFromProjectionMatrix(projM);
  const r0=LOD0[quality]??140,r02=r0*r0,f2=far*far;
  for(const im of meshes)im.count=0;
  for(const c of cells){const dx=c.cx-cp.x,dz=c.cz-cp.z,d=Math.hypot(dx,dz)-c.r;if(d>far)continue;sphere.center.set(c.cx,c.cy,c.cz);sphere.radius=c.r;if(!frust.intersectsSphere(sphere))continue;
   for(const it of c.items){const ex=it.x-cp.x,ez=it.z-cp.z,d2=ex*ex+ez*ez;if(d2>f2)continue;const im=it.g.mesh[d2<r02?0:1],n=im.count++;
    im.instanceMatrix.array.set(it.m,n*16);const ta=im.geometry.attributes.iTint.array;ta[n*3]=it.tint[0];ta[n*3+1]=it.tint[1];ta[n*3+2]=it.tint[2]}}
  for(const im of meshes){if(!im.count)continue;im.instanceMatrix.updateRange.offset=0;im.instanceMatrix.updateRange.count=im.count*16;im.instanceMatrix.needsUpdate=true;
   const ta=im.geometry.attributes.iTint;ta.updateRange.offset=0;ta.updateRange.count=im.count*3;ta.needsUpdate=true}
  for(const im of meshes)if(/lod0$/.test(im.name))im.castShadow=quality>0;
 };
 VCTrees.attach=function(group){parent=group;this.dirty=true};
 VCTrees.group=()=>parent;
 VCTrees.variantOf=t=>hash(t[1],t[3])%SP[t[0]].variants;
 // tools/unity-export/trees: the same models and atlas for the Unity version (raw RGBA as base64, geometry as arrays)
 VCTrees.exportModels=function(kinds=['oak','pine','cypress','mangrove']){const T3=root.THREE,img=paintAtlas(),d=img.data;let bin='';
  for(let i=0;i<d.length;i+=0x8000)bin+=String.fromCharCode.apply(null,d.subarray(i,i+0x8000));
  const models={};for(const k of kinds)for(let v=0;v<SP[k].variants;v++)for(const lod of[0,1]){const g=SP[k].build(T3,v,lod);models[k+v+'_lod'+lod]={p:g.p,n:g.n,u:g.u,c:g.c.filter((_,i)=>i%3===0),l:g.l,i:g.i}}
  return{size:S,rgba:btoa(bin),models}};
 VCTrees.stats=function(){const o={total:list.length,drawn:0,lod0:0,lod1:0,meshes:meshes.length};for(const im of meshes){o.drawn+=im.count;o[/lod0$/.test(im.name)?'lod0':'lod1']+=im.count}return o};
 root.VCTrees=VCTrees;
})(typeof window!=='undefined'?window:globalThis);
