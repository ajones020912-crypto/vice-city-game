// STOREFRONT_V1: a proper shop front at every store entrance: glass double doors, lit display windows with goods
// for that kind of shop, striped awnings in the shop's colour, wall lanterns and planters. Everything is axis-aligned
// boxes baked into the world batches, so it costs no extra draw calls beyond one lit material, and no rnd() calls.
// tools/unity-export/run-bdetail.js records the same boxes for the Unity port (World/real/storefronts.bin).
(function(){'use strict';
// garages, homes and civic buildings keep their own look; liquor stores already have one (js/liquor-stores.js)
const SKIP=new Set(['hospital','police','spray','repair','safe','mansion','liquor']);
const FOOD=new Set(['burger','palmgrill','oceandiner','havana','bigwave','sunsetsteak','flamingo','ricos','goldenfry','baysidebbq']);
const DARK=[.13,.14,.16],METAL=[.62,.64,.66],STONE=[.36,.35,.37],CREAM=[.95,.91,.82],WOOD=[.45,.3,.19],LEAF=[.2,.45,.22];
function build({T,bakeG,GEO,doors,MATS,defMat,heightAt,queryCols}){
 if(!MATS.sf_lit)defMat('sf_lit',new T.MeshBasicMaterial({vertexColors:true,toneMapped:false}),false,false);
 const rec=window.__sfRecord?[]:null,stats={shops:0,boxes:0};
 const solid=(x,z)=>queryCols(x,z,.05).some(c=>c.tag!=='int'&&c.h>3.4&&c.x1-c.x0>4&&c.z1-c.z0>4&&x>=c.x0&&x<=c.x1&&z>=c.z0&&z<=c.z1);
 for(const d of doors){
  if(SKIP.has(d.kind)||!d.ret)continue;
  let nx=d.ret.x-d.x,nz=d.ret.z-d.z;
  if(Math.abs(nx)>Math.abs(nz)){nx=Math.sign(nx);nz=0}else{nz=Math.sign(nz);nx=0}
  if(!nx&&!nz)continue;
  // walk back from the door marker to the wall behind it
  let back=-1;for(let t=.3;t<=2.4;t+=.05)if(solid(d.x-nx*t,d.z-nz*t)){back=t;break}
  if(back<0)continue;
  const fx=d.x-nx*back,fz=d.z-nz*back,tx=nz,tz=-nx;
  const reach=s=>{let a=0;while(a<4&&solid(fx-nx*.25+tx*s*(a+.1),fz-nz*.25+tz*s*(a+.1)))a+=.1;return a};
  const left=Math.min(3.9,reach(-1)),right=Math.min(3.9,reach(1));
  if(left<1.5||right<1.5)continue;
  const y=heightAt(fx+nx*.2,fz+nz*.2);
  // a = along the wall, v = height above the pavement, o = distance out from the wall
  const box=(a0,a1,v0,v1,o0,o1,col,m)=>{
   const xa=fx+tx*a0+nx*o0,xb=fx+tx*a1+nx*o1,za=fz+tz*a0+nz*o0,zb=fz+tz*a1+nz*o1;
   const x0=Math.min(xa,xb),x1=Math.max(xa,xb),z0=Math.min(za,zb),z1=Math.max(za,zb);
   bakeG(m===4?'sf_lit':'plain',GEO.box,(x0+x1)/2,y+v0,(z0+z1)/2,0,x1-x0,v1-v0,z1-z0,col);
   if(rec)rec.push(x0,y+v0,z0,x1,y+v1,z1,col[0],col[1],col[2],m);stats.boxes++};
  const c=new T.Color(d.col),shop=[c.r,c.g,c.b],deep=shop.map(v=>v*.45);
  // entrance: step, double glass doors, transom in the shop colour
  box(-1.35,1.35,0,.07,0,.6,STONE,0);
  box(-1.28,1.28,.07,2.62,0,.24,[.5,.42,.3],4);
  for(const a of[-1.32,-.05,1.22])box(a,a+.1,.07,2.7,0,.31,DARK,2);
  box(-1.32,1.32,2.62,2.74,0,.31,DARK,2);box(-1.32,1.32,.07,.42,0,.29,DARK,2);
  for(const a of[-.22,.14])box(a,a+.08,.95,1.55,.28,.37,METAL,2);
  box(-1.32,1.32,2.74,3.3,0,.27,deep,0);box(-1,1,2.94,3.1,.27,.3,shop,4);
  // display windows and awnings on whichever side has room
  for(const [s,len] of[[-1,left],[1,right]]){
   const a0=1.65,a1=len-.12,w=a1-a0;if(w<.8)continue;
   const q=(p,r,v0,v1,o0,o1,col,m)=>box(s<0?-r:p,s<0?-p:r,v0,v1,o0,o1,col,m); // mirrored per side
   q(a0,a1,0,.62,0,.34,deep,0);q(a0-.04,a1+.04,.62,.7,0,.4,CREAM,0);
   q(a0,a1,.7,2.62,0,.25,[.62,.52,.36],4);
   q(a0,a1,2.62,2.76,0,.36,DARK,2);q(a0,a0+.08,.7,2.62,0,.36,DARK,2);q(a1-.08,a1,.7,2.62,0,.36,DARK,2);
   if(w>1.6)q((a0+a1)/2-.03,(a0+a1)/2+.03,.7,2.62,.31,.36,DARK,2);
   const n=Math.max(1,Math.floor(w/.7)),gap=(w-.16)/n;
   for(let i=0;i<n;i++){const m=a0+.08+gap*(i+.5),g=(u,v0,v1,col,o0=.25,o1=.32)=>q(m-u,m+u,v0,v1,o0,o1,col,0);
    if(FOOD.has(d.kind)){g(.24,1.18,1.24,CREAM);g(.04,.7,1.18,WOOD);g(.13,1.24,1.36,i%2?shop:[.85,.55,.2]);g(.15,2.05,2.5,DARK);g(.11,2.14,2.41,shop,.32,.33)}
    else if(d.kind==='clothes'){const col=i%2?shop:CREAM;g(.03,.7,1.1,METAL);g(.17,1.1,1.75,col);g(.24,1.55,1.75,col);g(.09,1.82,2.04,[.72,.56,.45])}
    else if(d.kind==='ammu'){g(.26,.7,1.08,[.28,.32,.2]);g(.19,1.08,1.38,[.33,.36,.24]);g(.27,1.85,1.93,DARK);g(.06,1.72,1.87,DARK)}
    else if(d.kind==='jewelry'){g(.2,.7,1.2,DARK);g(.22,1.2,1.25,CREAM);g(.08,1.25,1.42,[1,.82,.3]);g(.05,1.9,2.02,[.75,.95,1])}
    else{for(const v of[1.15,1.65,2.15]){g(.3,v,v+.04,WOOD);g(.07,v+.04,v+.3,i%2?shop:CREAM)}}}
   // awning: stripes stepping down and outwards
   const k=Math.max(2,Math.round((w+.3)/.45)),sw=(w+.3)/k;
   for(let i=0;i<k;i++){const p=a0-.15+i*sw,col=i%2?CREAM:shop;
    q(p,p+sw,3.16,3.28,0,.45,col,0);q(p,p+sw,3.06,3.18,.45,.8,col,0);q(p,p+sw,2.96,3.08,.8,1.08,col,0);q(p,p+sw,2.8,2.98,1.02,1.08,col,0)}
   // lantern beside the door, planter at the outer corner
   q(1.37,1.55,2.12,2.18,.2,.46,DARK,2);q(1.39,1.53,2.18,2.46,.28,.44,[1,.82,.5],4);q(1.36,1.56,2.46,2.53,.24,.48,DARK,2);
   if(w>1.2){q(a1-.6,a1,0,.42,.42,.86,WOOD,0);q(a1-.54,a1-.06,.42,.7,.47,.81,LEAF,0);q(a1-.42,a1-.18,.7,.92,.53,.75,LEAF,0)}}
  stats.shops++}
 if(rec)window.__sfList=rec;
 window.__sfStats=stats;return stats}
window.VCStorefronts={build};
})();
