// BUILDING_DETAIL_V1: more detailed buildings and materials (a step toward the look of modern shooters).
//
// 1. Materials: every facade texture gets a matching normal map and roughness/metalness map, made from the
//    facade's own pixels: windows sit recessed behind their frames and are glossy, walls are matte, brick
//    bricks stand out of their mortar. Lighting, the sky reflection and the sun now pick out each window.
// 2. Geometry: each city building made by building() gets real 3D detail that lines up with its facade
//    texture: roof parapets on coping, corner pilasters, storefront piers, cornices and plinths, and per style
//    deco eyebrow ledges and a centre fin, hotel balconies with glass rails, apartment balcony slabs, office
//    sun shades, curtain-wall mullion fins, brutalist floor slabs and warehouse loading canopies. Roofs get
//    stair bulkheads, AC units, vents and, on towers, a metal crown.
//    All of it is deterministic from each building's position (no rnd() calls, so the seeded world is
//    unchanged) and is baked into its own chunked meshes, which are hidden on Low and beyond a distance that
//    grows with the quality setting.
// The same list of detail boxes is exported for the Unity port (tools/unity-export/run-bdetail.js).
(function(){
 'use strict';
 const FLOOR=3.6;                       // facade textures: 4 floors / 4 bays per 14.4 m tile (wallQ per/vper)
 const MATS=['d_trim','d_dark','d_metal','d_glass'];
 const MAT_ID={d_trim:0,d_dark:1,d_metal:2,d_glass:3};
 const stats={buildings:0,boxes:0};
 let rec=null;                          // export: flat list [x0,y0,z0,x1,y1,z1,r,g,b,mat] when recording
 let T=null,bakeG=null,GEO=null,hash2=null;

 // ---------- materials ----------
 function lumOf(r,g,b){return .2126*r+.7152*g+.0722*b}
 // style -> [wall roughness, glass metalness, normal strength]
 const SURF={deco:[.82,.45,2.2],glass:[.5,.75,1.6],apt:[.84,.45,2.2],ware:[.55,.4,2.4],brick:[.9,.45,3.2],stone:[.86,.45,2.4],
  concrete:[.9,.45,2.4],mission:[.85,.45,2.2],hotel:[.8,.5,2.0],office:[.6,.55,1.8],store:[.6,.5,1.8]};
 function upgradeFacade(THREE,mat,style){
  try{
   const src=mat.map&&mat.map.image;if(!src||!src.getContext)return;
   const W=src.width,H=src.height,px=src.getContext('2d').getImageData(0,0,W,H).data,s=SURF[style]||SURF.apt;
   const hgt=new Float32Array(W*H),rough=new Float32Array(W*H),metal=new Float32Array(W*H);
   for(let i=0;i<W*H;i++){
    const r=px[i*4]/255,g=px[i*4+1]/255,b=px[i*4+2]/255,l=lumOf(r,g,b),mx=Math.max(r,g,b),mn=Math.min(r,g,b),sat=mx-mn;
    // window glass: blue-ish and darker than the walls, or simply dark
    const glass=(b>r+.035&&b>=g-.02&&l<.62)||l<.2;
    if(glass){hgt[i]=.05;rough[i]=.07;metal[i]=s[1]}
    else if(style==='brick'){hgt[i]=Math.min(1,.35+sat*3.2);rough[i]=s[0];metal[i]=0}
    else if(style==='ware'){hgt[i]=.55+.45*l;rough[i]=s[0];metal[i]=.55}
    else{hgt[i]=.6+.4*l;rough[i]=l>.9?s[0]*.75:s[0];metal[i]=0}
   }
   // soften (box blur) so the bevels read at a distance and plaster grain doesn't turn into noise; brick keeps its edges
   const rad=style==='brick'||style==='ware'?1:2,blur=new Float32Array(W*H),tmp=new Float32Array(W*H),n=2*rad+1;
   for(let y=0;y<H;y++)for(let x=0;x<W;x++){let a=0;for(let d=-rad;d<=rad;d++)a+=hgt[y*W+((x+d+W)%W)];tmp[y*W+x]=a/n}
   for(let y=0;y<H;y++)for(let x=0;x<W;x++){let a=0;for(let d=-rad;d<=rad;d++)a+=tmp[((y+d+H)%H)*W+x];blur[y*W+x]=a/n}
   const nc=document.createElement('canvas');nc.width=W;nc.height=H;const nx=nc.getContext('2d'),nd=nx.createImageData(W,H);
   const rc=document.createElement('canvas');rc.width=W;rc.height=H;const rx=rc.getContext('2d'),rd=rx.createImageData(W,H);
   const k=s[2];
   for(let y=0;y<H;y++)for(let x=0;x<W;x++){
    const i=y*W+x,hx=blur[y*W+(x+1)%W]-blur[y*W+(x-1+W)%W],hy=blur[((y+1)%H)*W+x]-blur[((y-1+H)%H)*W+x];
    // canvas y runs down, texture v runs up (flipY): dh/dv = -hy
    let n0=-hx*k,n1=hy*k,n2=1;const L=Math.hypot(n0,n1,n2);n0/=L;n1/=L;n2/=L;
    nd.data[i*4]=(n0*.5+.5)*255;nd.data[i*4+1]=(n1*.5+.5)*255;nd.data[i*4+2]=(n2*.5+.5)*255;nd.data[i*4+3]=255;
    rd.data[i*4]=255;rd.data[i*4+1]=rough[i]*255;rd.data[i*4+2]=metal[i]*255;rd.data[i*4+3]=255;
   }
   nx.putImageData(nd,0,0);rx.putImageData(rd,0,0);
   const mk=c=>{const t=new THREE.CanvasTexture(c);t.wrapS=t.wrapT=THREE.RepeatWrapping;t.anisotropy=8;t.minFilter=THREE.LinearMipmapLinearFilter;return t};
   mat.normalMap=mk(nc);mat.normalScale=new THREE.Vector2(1,1);
   const rm=mk(rc);mat.roughnessMap=rm;mat.metalnessMap=rm;mat.roughness=1;mat.metalness=1;
   mat.userData.bdetail=true;mat.needsUpdate=true;
  }catch(e){console.warn('BDET facade maps failed',style,e)}
 }
 function defineMats(THREE,defMat){
  defMat('d_trim',new THREE.MeshStandardMaterial({vertexColors:true,roughness:.8,metalness:0,envMapIntensity:.35}));
  defMat('d_dark',new THREE.MeshStandardMaterial({vertexColors:true,roughness:.7,metalness:.05,envMapIntensity:.4}));
  defMat('d_metal',new THREE.MeshStandardMaterial({vertexColors:true,roughness:.38,metalness:.75,envMapIntensity:.9}));
  defMat('d_glass',new THREE.MeshStandardMaterial({vertexColors:true,roughness:.06,metalness:.35,envMapIntensity:1.6}),false,true);
 }

 // ---------- geometry ----------
 function box(mat,x0,y0,z0,x1,y1,z1,col){
  if(x1<x0)[x0,x1]=[x1,x0];if(z1<z0)[z0,z1]=[z1,z0];if(y1<y0)[y0,y1]=[y1,y0];
  if(x1-x0<.01||y1-y0<.01||z1-z0<.01)return;
  bakeG(mat,GEO.box,(x0+x1)/2,y0,(z0+z1)/2,0,x1-x0,y1-y0,z1-z0,col);
  stats.boxes++;
  if(rec)rec.push(+x0.toFixed(3),+y0.toFixed(3),+z0.toFixed(3),+x1.toFixed(3),+y1.toFixed(3),+z1.toFixed(3),col[0],col[1],col[2],MAT_ID[mat]);
 }
 // a box against one face: a0..a1 along the face, y0..y1, out0..out1 from the wall plane outward
 function fbox(mat,f,a0,a1,y0,y1,o0,o1,col){
  if(f.ax==='x')box(mat,a0,y0,f.c+f.s*o0,a1,y1,f.c+f.s*o1,col);
  else box(mat,f.c+f.s*o0,y0,a0,f.c+f.s*o1,y1,a1,col);
 }
 function faces(t){return[
  {n:'s',ax:'x',c:t.z1,s:1,a0:t.x0,a1:t.x1,start:t.x0,dir:1},
  {n:'n',ax:'x',c:t.z0,s:-1,a0:t.x0,a1:t.x1,start:t.x1,dir:-1},
  {n:'e',ax:'z',c:t.x1,s:1,a0:t.z0,a1:t.z1,start:t.z1,dir:-1},
  {n:'w',ax:'z',c:t.x0,s:-1,a0:t.z0,a1:t.z1,start:t.z0,dir:1}]}
 // positions along a face where the texture repeats every `step` metres (the texture starts on whole tiles)
 function marks(f,step,inset){const out=[],len=f.a1-f.a0;for(let k=1;k*step<len-inset;k++){const a=f.start+f.dir*k*step;if(a>f.a0+inset&&a<f.a1-inset)out.push(a)}return out}
 const mix=(a,b,t)=>[a[0]+(b[0]-a[0])*t,a[1]+(b[1]-a[1])*t,a[2]+(b[2]-a[2])*t];

 function detailBuilding(p){
  const tiers=p.tiers;if(!tiers||!tiers.length)return;
  const st=p.style||'apt',H=p.H||10,R=k=>hash2(p.cx*1.37+k*17.13,p.cz*.73-k*9.71);
  const base=p.col||[.9,.88,.84],natural=st==='brick'||st==='concrete'||st==='stone';
  const trim=natural?[.86,.83,.77]:mix(base,[1,1,1],.62),dark=[.32,.33,.35],metal=[.62,.65,.68],metalD=[.28,.3,.33];
  const glassC=[.55,.72,.78],stone=[.78,.75,.7],terracotta=[.72,.4,.28];
  stats.buildings++;
  tiers.forEach((t,ti)=>{
   const top=ti===tiers.length-1,ys=t.store?4.5:t.y0,W=t.x1-t.x0,D=t.z1-t.z0;
   const F=faces(t),pz=t.coping?t.y1+.4:t.y1;           // parapets sit on the coping slab when there is one
   // ---- parapet (every tier top) ----
   if(st==='glass'){for(const f of F)fbox('d_metal',f,f.a0-.1,f.a1+.1,t.y1,t.y1+1.0,-.05,.12,metalD)}
   else if(st!=='ware'){const ph=st==='deco'?1.25:1.0;for(const f of F)fbox('d_trim',f,f.a0,f.a1,pz,pz+ph,-.1,.22,trim);
    // deco crown: a raised stepped centre on the street face of the top tier
    if(st==='deco'&&top&&W>10){const f=F[0],m=(f.a0+f.a1)/2,hw=W*.18;fbox('d_trim',f,m-hw,m+hw,pz+ph,pz+ph+1.6,-.1,.3,trim);fbox('d_trim',f,m-hw*.55,m+hw*.55,pz+ph+1.6,pz+ph+2.6,-.1,.3,trim)}}
   else{for(const f of F)fbox('d_metal',f,f.a0-.08,f.a1+.08,t.y1-.25,t.y1+.35,-.02,.1,metal)}
   // ---- corner pilasters ----
   if(st!=='glass'&&st!=='ware'&&st!=='office'){const pw=st==='deco'?.8:.6,o=.18;
    for(const[x,z]of[[t.x0,t.z0],[t.x1,t.z0],[t.x0,t.z1],[t.x1,t.z1]]){const sx=x===t.x0?-1:1,sz=z===t.z0?-1:1;
     box('d_trim',x-sx*(pw-o)/1,ys,z-sz*(pw-o),x+sx*o,pz,z+sz*o,trim)}}
   // ---- floor-aligned bands, per style ----
   const fl=[];for(let y=Math.ceil(ys/FLOOR)*FLOOR;y<t.y1-.5;y+=FLOOR)fl.push(y);
   for(const f of F){const len=f.a1-f.a0;if(len<4)continue;
    const longF=f.ax==='x'?W>=D:D>W;
    if(st==='deco'){for(const y of fl)if(y+3.05<t.y1-.4)fbox('d_trim',f,f.a0+.6,f.a1-.6,y+3.0,y+3.14,0,.5,trim)}
    else if(st==='hotel'&&longF){for(const y of fl){if(y+.6<ys+.5)continue;fbox('d_trim',f,f.a0+.3,f.a1-.3,y+.42,y+.6,0,1.3,trim);fbox('d_glass',f,f.a0+.3,f.a1-.3,y+.6,y+1.6,1.22,1.3,glassC);fbox('d_metal',f,f.a0+.3,f.a1-.3,y+1.6,y+1.66,1.2,1.32,metal)}}
    else if(st==='apt'&&longF){for(const y of fl){if(y+.7<ys+.5)continue;fbox('d_trim',f,f.a0+.4,f.a1-.4,y+.56,y+.72,0,.75,trim);fbox('d_metal',f,f.a0+.4,f.a1-.4,y+1.62,y+1.68,.68,.75,metalD)}}
    else if(st==='office'){for(const y of fl)fbox('d_metal',f,f.a0,f.a1,y+2.95,y+3.05,0,.75,metal)}
    else if(st==='glass'){for(const a of marks(f,FLOOR,.3))fbox('d_metal',f,a-.07,a+.07,ys,t.y1,0,.42,metalD)}
    else if(st==='concrete'){for(const y of fl)fbox('d_trim',f,f.a0,f.a1,y-.15,y+.15,0,.32,trim)}
    else if(st==='brick'||st==='stone'){for(const y of fl)if(y>ys+.1)fbox('d_trim',f,f.a0,f.a1,y+.84,y+.96,0,.12,stone)}
    else if(st==='mission'){if(fl.length)fbox('d_trim',f,f.a0,f.a1,fl[0]+3.4,fl[0]+3.6,0,.2,terracotta)}
    // cornice under the parapet (classic styles)
    if(st==='brick'||st==='stone'||st==='mission'||st==='apt'){const cc=st==='mission'?terracotta:trim;fbox('d_trim',f,f.a0-.05,f.a1+.05,t.y1-.55,t.y1-.25,0,.3,cc);fbox('d_trim',f,f.a0-.15,f.a1+.15,t.y1-.25,t.y1,0,.5,cc)}
    // plinth at the foot of tiers that touch the ground without a storefront
    if(t.y0<.1&&!t.store)fbox('d_dark',f,f.a0-.05,f.a1+.05,0,.9,0,.14,stone.map(v=>v*.7));
    // storefront: piers between the 3 m shop windows (store texture: 4 windows per 12 m tile)
    if(t.store){for(const a of marks(f,3,.6))fbox('d_dark',f,a-.24,a+.24,0,4.45,0,.22,[.36,.37,.39]);fbox('d_dark',f,f.a0,f.a1,0,.35,0,.18,[.3,.3,.32])}
    // warehouse loading canopy on the street face
    if(st==='ware'&&f.n==='s'&&len>14&&R(3)<.8){const m=(f.a0+f.a1)/2,hw=Math.min(len*.3,9);fbox('d_metal',f,m-hw,m+hw,4.6,4.8,0,2.6,metal);
     for(const a of[m-hw+.2,m+hw-.2])fbox('d_metal',f,a-.08,a+.08,0,4.6,2.35,2.5,metalD)}
   }
   // deco centre fin on the street face, rising past the roof
   if(st==='deco'&&top&&H>16&&W>10&&R(1)<.75){const f=F[0],m=(f.a0+f.a1)/2;fbox('d_trim',f,m-.35,m+.35,ys,pz+3.2,0,1.0,trim)}
   // ---- roof equipment (top tier only) ----
   if(top){const y=pz>t.y1?t.y1:t.y1,area=W*D;
    const at=(u,v)=>[t.x0+1.5+(W-3)*u,t.z0+1.5+(D-3)*v];
    if(area>80){// stair / lift bulkhead with a door
     const[bx,bz]=at(.2+.6*R(4),.2+.6*R(5)),bw=2.6+R(6)*1.6,bd=3+R(7)*1.4,bh=2.7;
     box('d_trim',bx-bw/2,y,bz-bd/2,bx+bw/2,y+bh,bz+bd/2,trim);box('d_trim',bx-bw/2-.15,y+bh,bz-bd/2-.15,bx+bw/2+.15,y+bh+.2,bz+bd/2+.15,trim);
     box('d_dark',bx-.5,y,bz+bd/2,bx+.5,y+2.1,bz+bd/2+.06,[.25,.26,.28])}
    const nAC=area<60?1:area<300?2+(R(8)*2|0):3+(R(8)*4|0);
    for(let i=0;i<nAC;i++){const[ax,az]=at(R(10+i),R(20+i)),aw=1.2+R(30+i)*.8,ad=1+R(40+i)*.5;
     box('d_metal',ax-aw/2,y,az-ad/2,ax+aw/2,y+.95,az+ad/2,[.78,.79,.78]);box('d_dark',ax-aw*.32,y+.95,az-ad*.32,ax+aw*.32,y+1.0,az+ad*.32,[.15,.16,.17])}
    if(area>500){const[hx,hz]=at(.3+.4*R(50),.3+.4*R(51));box('d_metal',hx-2.2,y,hz-1.1,hx+2.2,y+1.9,hz+1.1,[.72,.74,.74]);for(let i=0;i<3;i++)box('d_dark',hx-1.8+i*1.3,y+1.9,hz-.6,hx-.8+i*1.3,y+2.05,hz+.6,[.16,.17,.18])}
    const nV=1+(R(60)*3|0);for(let i=0;i<nV;i++){const[vx,vz]=at(R(61+i),R(71+i));box('d_metal',vx-.12,y,vz-.12,vx+.12,y+1.1+R(81+i)*.8,vz+.12,metal)}
    // towers: a metal crown screen around the roof
    if(H>60){const c=st==='glass'?metalD:metal,i0=1.2;const tt={x0:t.x0+i0,z0:t.z0+i0,x1:t.x1-i0,z1:t.z1-i0};
     for(const f of faces(tt))fbox('d_metal',f,f.a0,f.a1,y+.4,y+4.2,0,.15,c);
     for(const f of faces(tt))for(const a of marks(f,2.4,.2))fbox('d_metal',f,a-.08,a+.08,y,y+4.4,.15,.4,c)}
   }
  });
 }

 function build(ctx){
  T=ctx.T;bakeG=ctx.bakeG;GEO=ctx.GEO;hash2=ctx.hash2;
  if(window.__bdetRecord)rec=[];
  const t0=performance.now();
  for(const p of ctx.BLD){try{detailBuilding(p)}catch(e){console.warn('BDET building',e)}}
  stats.ms=Math.round(performance.now()-t0);
  window.__bdetStats=stats;if(rec)window.__bdetList=rec;
 }

 // distance culling: detail chunks beyond the range for the current quality are hidden (Low hides them all)
 const RANGE=[0,480,700,950];
 function attach(ctx){
  const set=new Set(MATS.map(k=>ctx.MATS[k]&&ctx.MATS[k].mat).filter(Boolean)),list=[];
  ctx.world.traverse(o=>{if(o.isMesh&&set.has(o.material)){o.geometry.computeBoundingSphere();list.push({o,c:o.geometry.boundingSphere.center.clone(),r:o.geometry.boundingSphere.radius})}});
  stats.meshes=list.length;
  const prev=ctx.scene.onBeforeRender;let last=-1,lx=1e9,lz=1e9;
  ctx.scene.onBeforeRender=function(renderer,scene,camera){
   if(prev)prev.apply(this,arguments);
   const q=ctx.G.quality|0,p=camera.position;
   if(q===last&&Math.abs(p.x-lx)<8&&Math.abs(p.z-lz)<8)return;
   last=q;lx=p.x;lz=p.z;const R0=RANGE[q]||0;
   for(const d of list){const dx=d.c.x-p.x,dz=d.c.z-p.z,R=R0+d.r;d.o.visible=R0>0&&dx*dx+dz*dz<R*R}
  };
 }

 window.VCBuildingDetail={upgradeFacade,defineMats,build,attach,stats,MATS};
})();
