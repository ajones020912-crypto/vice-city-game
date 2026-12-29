// NIGHT_LIGHTS_V1: the city lights up at night.
//
// 1. Windows: lit office and apartment windows glow brightly at night (strong enough for the bloom on High/Ultra),
//    every window gets its own brightness from its position in the world so repeated facade tiles don't look the
//    same, and a share of them switch off in the small hours and come back on before dawn.
// 2. Streetlights: a soft glow halo around every streetlight head, and the lamp heads themselves burn brighter.
// 3. Neon: every neon tube in the city (shop signs, building strips, plaza sculptures) glows in HDR at night with a
//    coloured halo around it, and art deco and hotel buildings get neon outlines along their rooflines and up their
//    corners, Ocean Drive style. The new neon is deterministic from each building's position (hash2, no rnd()
//    calls, so the seeded world is unchanged).
// Everything is driven from the game's own night amount (SK.night) through tick(), called with the other night
// updates. The same streetlights, neon outlines and halos are exported for the Unity port
// (tools/unity-export/run-nightlights.js -> unity/Assets/Scripts/NightLights.cs).
(function(){
 'use strict';
 const NEON_COLS=[[1,.22,.66],[.12,.92,1],[.66,.32,1],[1,.55,.18],[.3,1,.55]];
 const S={lamps:[],halos:[],roof:[],stats:{halos:0,roof:0,lamps:0}};
 let T=null,haloLamp=null,haloNeon=null,winU={off:{value:0}},neonMats=[],lampMat=null,facadeMats=[];

 // ---- recording: index.html's bakeG() reports every neon box here, before the world is batched ----
 function neon(x,y,z,ry,sx,sy,sz,col){
  if(!col)return;
  // boxes are bottom-anchored; spread halos along the longest axis, about one every 3.6 m
  const c=Math.cos(ry||0),s=Math.sin(ry||0),L=Math.max(sx,sy,sz),n=Math.max(1,Math.min(8,Math.round(L/3.6)));
  const size=Math.min(4.2,1.6+Math.max(Math.min(sx,sz),.3)*1.4+(L>6?.8:0));
  for(let k=0;k<n;k++){const t=(k+.5)/n-.5;let ox=0,oy=sy/2,oz=0;
   if(L===sy)oy=sy*(t+.5);else if(L===sx){ox=t*sx*c;oz=-t*sx*s}else{ox=t*sz*s;oz=t*sz*c}
   S.halos.push(+(x+ox).toFixed(2),+(y+oy).toFixed(2),+(z+oz).toFixed(2),+size.toFixed(2),col[0],col[1],col[2])}
 }

 // ---- materials (called from initMats, after the facade materials exist) ----
 function defineMats(THREE,defMat,MATS,emis){
  T=THREE;
  defMat('nl_neon',new T.MeshBasicMaterial({vertexColors:true,toneMapped:false}),false,false);
  neonMats=[MATS.neon&&MATS.neon.mat,MATS.nl_neon.mat].filter(Boolean);
  lampMat=emis.lamp||null;
  facadeMats=emis.filter(m=>m!==lampMat&&m.emissiveMap);
  for(const m of facadeMats)windowShader(m);
 }

 // per-window brightness and lights-out, from the world position of each 3.6 m facade cell (one window bay x one floor)
 function windowShader(m){
  const prev=m.onBeforeCompile;
  m.onBeforeCompile=function(sh,r){if(prev)prev.call(this,sh,r);
   sh.uniforms.nlOff=winU.off;
   sh.vertexShader=sh.vertexShader.replace('#include <common>','#include <common>\nvarying vec3 vNLw;')
    .replace('#include <project_vertex>','#include <project_vertex>\nvNLw=(modelMatrix*vec4(transformed,1.)).xyz;');
   sh.fragmentShader=sh.fragmentShader.replace('#include <common>','#include <common>\nvarying vec3 vNLw;uniform float nlOff;')
    .replace('#include <emissivemap_fragment>',`#include <emissivemap_fragment>
 {vec3 nlc=floor(vNLw/3.6+.37);float nlh=fract(sin(dot(nlc,vec3(12.9898,78.233,37.719)))*43758.5453);
  totalEmissiveRadiance*=mix(.55,1.45,fract(nlh*7.31))*step(nlOff,nlh);}`);
  };
  m.customProgramCacheKey=()=>'nl_win';m.needsUpdate=true;
 }

 // ---- neon outlines on deco / hotel / mission rooflines ----
 function build(ctx){
  const {bakeG,GEO,BLD,hash2}=ctx;
  const box=(x0,y0,z0,x1,y1,z1,col)=>{
   if(x1<x0)[x0,x1]=[x1,x0];if(z1<z0)[z0,z1]=[z1,z0];
   bakeG('nl_neon',GEO.box,(x0+x1)/2,y0,(z0+z1)/2,0,x1-x0,y1-y0,z1-z0,col);
   S.roof.push(+x0.toFixed(2),+y0.toFixed(2),+z0.toFixed(2),+x1.toFixed(2),+y1.toFixed(2),+z1.toFixed(2),col[0],col[1],col[2]);S.stats.roof++;
  };
  for(const p of BLD){
   const st=p.style,tiers=p.tiers;if(!tiers||!tiers.length)continue;
   if(st!=='deco'&&st!=='hotel'&&st!=='mission')continue;
   const H=p.H||10;if(H>48)continue;
   const R=k=>hash2(p.cx*.913+k*5.71+31.7,p.cz*1.127-k*3.33-17.9);
   if(R(0)>(st==='deco'?.7:.42))continue;
   const t=tiers[tiers.length-1];if(t.x1-t.x0<6||t.z1-t.z0<6)continue;
   const col=NEON_COLS[Math.floor(R(1)*NEON_COLS.length)%NEON_COLS.length];
   const pz=t.coping?t.y1+.4:t.y1,ph=st==='deco'?1.25:1.0,y=pz+ph-.42,o=.3,th=.14;
   // the four roofline tubes, just in front of the parapet
   box(t.x0-o-th,y,t.z0-o-th,t.x1+o+th,y+th,t.z0-o,col);
   box(t.x0-o-th,y,t.z1+o,t.x1+o+th,y+th,t.z1+o+th,col);
   box(t.x0-o-th,y,t.z0-o,t.x0-o,y+th,t.z1+o,col);
   box(t.x1+o,y,t.z0-o,t.x1+o+th,y+th,t.z1+o,col);
   // corner tubes down to the storefronts on taller deco buildings, in a second colour
   if(st==='deco'&&H>12&&R(2)<.65){const c2=NEON_COLS[(NEON_COLS.indexOf(col)+1+Math.floor(R(3)*3))%NEON_COLS.length],yb=4.6;
    const corners=R(4)<.5?[[t.x0,t.z0,-1,-1],[t.x1,t.z0,1,-1]]:[[t.x0,t.z1,-1,1],[t.x1,t.z1,1,1]];
    for(const[x,z,sx,sz]of corners){const cx=x+sx*(o+th/2),cz=z+sz*(o+th/2);box(cx-th/2,yb,cz-th/2,cx+th/2,y,cz+th/2,c2)}}
  }
 }

 // ---- halos: one point sprite per streetlight head and per stretch of neon ----
 function haloMaterial(){
  return new T.ShaderMaterial({
   uniforms:{night:{value:0},scale:{value:400},gain:{value:1}},
   vertexShader:`attribute float size;attribute vec3 tint;varying vec3 vC;varying float vF;uniform float scale;
    void main(){vec4 mv=modelViewMatrix*vec4(position,1.);gl_Position=projectionMatrix*mv;float d=-mv.z;
     float px=size*scale/max(d,1.);gl_PointSize=clamp(px,1.5,256.);
     vF=smoothstep(900.,500.,d)*min(1.,px/3.);vC=tint;}`,
   fragmentShader:`uniform float night,gain;varying vec3 vC;varying float vF;
    void main(){vec2 q=gl_PointCoord*2.-1.;float r2=dot(q,q);if(r2>1.)discard;
     float a=(exp(-r2*5.)*.85+exp(-r2*22.)*.9)*(1.-r2);gl_FragColor=vec4(vC*a*night*gain*vF,1.);}`,
   transparent:true,depthWrite:false,blending:T.AdditiveBlending,toneMapped:false,fog:false
  });
 }
 function points(list,stride,map){
  const n=list.length/stride,pos=new Float32Array(n*3),size=new Float32Array(n),tint=new Float32Array(n*3);
  for(let i=0;i<n;i++)map(list,i*stride,pos,size,tint,i);
  const g=new T.BufferGeometry();g.setAttribute('position',new T.BufferAttribute(pos,3));g.setAttribute('size',new T.BufferAttribute(size,1));g.setAttribute('tint',new T.BufferAttribute(tint,3));
  g.computeBoundingSphere();const pts=new T.Points(g,haloMaterial());pts.frustumCulled=false;pts.renderOrder=5;return pts;
 }
 function attach(ctx){
  const {world,streetLampSites}=ctx;
  S.lamps=[];for(const s of streetLampSites||[])S.lamps.push(+s.x.toFixed(2),+(s.y+.52).toFixed(2),+s.z.toFixed(2));
  S.stats.lamps=S.lamps.length/3;S.stats.halos=S.halos.length/7;
  if(S.lamps.length){haloLamp=points(S.lamps,3,(L,o,pos,size,tint,i)=>{pos[i*3]=L[o];pos[i*3+1]=L[o+1];pos[i*3+2]=L[o+2];size[i]=3.4;tint[i*3]=1;tint[i*3+1]=.78;tint[i*3+2]=.5});world.add(haloLamp)}
  if(S.halos.length){haloNeon=points(S.halos,7,(L,o,pos,size,tint,i)=>{pos[i*3]=L[o];pos[i*3+1]=L[o+1];pos[i*3+2]=L[o+2];size[i]=L[o+3];tint[i*3]=L[o+4];tint[i*3+1]=L[o+5];tint[i*3+2]=L[o+6]});world.add(haloNeon)}
  window.__nlExport={lamps:S.lamps,halos:S.halos,roof:S.roof,stats:S.stats};
 }

 // ---- every 0.2 s from the game loop: n = night amount 0..1, hdr = High/Ultra HDR pipeline, clock in hours ----
 function tick(n,hdr,clock,viewH,fov){
  const k=Math.max(0,Math.min(1,(n-.08)/.6)),s=k*k*(3-2*k);
  for(const m of facadeMats)m.emissiveIntensity=.04+n*(hdr?3.1:2.1);
  if(lampMat)lampMat.emissiveIntensity=.1+n*(hdr?2.4:1.4);
  for(const m of neonMats)m.color.setScalar(1+s*(hdr?2.4:0));
  // lights out: none before 23:00, up to 35% of windows dark around 03:00, all back on by 06:00
  const h=clock==null?22:clock,late=h>=23?(h-23)/4:h<3?(h+1)/4:h<6?(6-h)/3:0;winU.off.value=Math.max(0,Math.min(1,late))*.35;
  const scale=(viewH||720)/2/Math.tan((fov||60)*Math.PI/360);
  for(const p of[haloLamp,haloNeon])if(p){p.visible=s>.01;p.material.uniforms.night.value=s;p.material.uniforms.scale.value=scale;p.material.uniforms.gain.value=(hdr?1:.7)*(p===haloLamp?.45:1)}
 }

 window.VCNightLights={neon,defineMats,build,attach,tick,stats:S.stats,data:S};
})();
