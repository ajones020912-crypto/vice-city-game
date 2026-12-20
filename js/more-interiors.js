// MORE_INTERIORS_V1: five more buildings you can walk into, plus the police station rooms (js/police-interiors.js).
//  bank     Leonida Federal Bank: marble hall, teller line behind glass, round vault door. Keep money in an account
//           (it stays with you when you are wasted or busted) or hold up the tellers for a big take and 4 stars.
//  hotel    Ocean Breeze Hotel: lobby with front desk, elevators and a lounge. Book a room to sleep, heal and save.
//  mansion  Coral Gables Estate: two-storey foyer with twin staircases, a balcony, fountain and chandelier.
//           Buy it ($30,000) and it becomes your best safehouse. One in the whole city; story scenes can use it too.
//  studio   Neon Wave Studios: control room, mixing desk and a vocal booth behind glass. Book sessions, cut singles.
//  arcade   Pixel Palace Arcade: rows of glowing cabinets, pinball, air hockey, a claw machine and a prize counter.
// Every room is built by index.html buildInterior() (20 x 14 m, door on the south wall) and furnished here.
// Doors only go on existing buildings (never new ones) and the seeded rnd() state is restored afterwards,
// so the rest of the world, and the Unity export of it, stays exactly the same.
(function(root){'use strict';
let api=null;
const KINDS=['bank','hotel','mansion','studio','arcade'];
const NAMES={bank:'Leonida Federal Bank',hotel:'Ocean Breeze Hotel',mansion:'Coral Gables Estate',studio:'Neon Wave Studios',arcade:'Pixel Palace Arcade'};
const COLS={bank:'#7fd6b0',hotel:'#5fd0e6',mansion:'#f2c46d',studio:'#ff5fa2',arcade:'#9b7bff'};
const ICONS={bank:'shop',hotel:'home',mansion:'home',studio:'nightclub',arcade:'nightclub'};
// where each one goes: the nearest suitable existing building to each spot (mansion wants a big footprint)
const SPOTS=[
 {k:'bank',x:40,z:-180},{k:'bank',x:-560,z:300},{k:'bank',x:640,z:420},
 {k:'hotel',x:-40,z:-330},{k:'hotel',x:720,z:-140},{k:'hotel',x:-860,z:-40},
 {k:'mansion',x:1000,z:-640,big:true},
 {k:'studio',x:260,z:120},{k:'studio',x:-380,z:470},
 {k:'arcade',x:-200,z:-40},{k:'arcade',x:480,z:520},{k:'arcade',x:-700,z:-300},
];
const POLICE_SPOTS=[[200,180],[-650,750],[1300,-650]];
const state={placed:[],skipped:[],heist:null,heistCooldowns:{},sessionAt:-1e9,scoreAt:-1e9,partyAt:-1e9};

// ---------- door placement (existing facades only) ----------
function placeOn(spot,name,col){
 const a=api,big=!!spot.big;
 if(a.doors.some(d=>d.kind===spot.k&&Math.hypot(d.x-spot.x,d.z-spot.z)<40))return true;
 const minW=big?14:10,R=big?260:140;
 const c=a.BLD.filter(p=>p.style!=='house'&&!p.shop&&!p.extraShop&&!p.hospital&&p.H>=7&&p.x1-p.x0>=minW&&p.z1-p.z0>=minW&&!a.footprintHitsRoad(p.x0,p.z0,p.x1,p.z1,1.1)
  &&Math.hypot((p.x0+p.x1)/2-spot.x,(p.z0+p.z1)/2-spot.z)<R
  &&!a.doors.some(d=>d.x>p.x0-6&&d.x<p.x1+6&&d.z>p.z0-6&&d.z<p.z1+6))
  .sort((u,v)=>Math.hypot((u.x0+u.x1)/2-spot.x,(u.z0+u.z1)/2-spot.z)-Math.hypot((v.x0+v.x1)/2-spot.x,(v.z0+v.z1)/2-spot.z));
 for(const p of c){const f=a.shopFaceFor(p);if(f&&a.attachSafeShopEntrance(p,{k:spot.k,name,col},f)){p.extraShop=true;return true}}
 return false;
}
function placeAll(){
 const s0=api.rndState;
 for(const s of SPOTS){const ok=placeOn(s,NAMES[s.k].toUpperCase(),COLS[s.k]);(ok?state.placed:state.skipped).push(s.k+'@'+s.x+','+s.z)}
 api.rndState=s0;
}

// ---------- textures ----------
function canvas(S){const c=document.createElement('canvas');c.width=c.height=S;return [c,c.getContext('2d')]}
function tex(c,rx,ry){const t=new api.T.CanvasTexture(c);t.wrapS=t.wrapT=api.T.RepeatWrapping;t.repeat.set(rx,ry);t.anisotropy=8;return t}
function marbleTex(a,b,n){
 const S=512,[c,x]=canvas(S),h=S/2;
 for(let ty=0;ty<2;ty++)for(let tx=0;tx<2;tx++){x.fillStyle=(tx+ty)%2?a:b;x.fillRect(tx*h,ty*h,h,h)}
 x.globalAlpha=.18;x.lineWidth=1.2;
 for(let i=0;i<60;i++){x.strokeStyle=i%3?'#8c8c8c':'#ffffff';x.beginPath();let px=Math.random()*S,py=Math.random()*S;x.moveTo(px,py);for(let k=0;k<8;k++){px+=(Math.random()-.3)*60;py+=(Math.random()-.5)*40;x.lineTo(px,py)}x.stroke()}
 x.globalAlpha=1;x.fillStyle='rgba(30,30,30,.35)';x.fillRect(0,h-1,S,2);x.fillRect(h-1,0,2,S);x.fillRect(0,0,S,1);x.fillRect(0,0,1,S);
 return tex(c,n,n*.7);
}
function confettiTex(n){
 const S=256,[c,x]=canvas(S);x.fillStyle='#17122a';x.fillRect(0,0,S,S);
 const cols=['#ff5fa2','#42dfc0','#ffd23a','#7f8cff','#ff8a3d'];
 for(let i=0;i<140;i++){x.fillStyle=cols[i%5];x.save();x.translate(Math.random()*S,Math.random()*S);x.rotate(Math.random()*6.3);
  if(i%3===0){x.fillRect(-5,-1.2,10,2.4)}else if(i%3===1){x.beginPath();x.arc(0,0,2.6,0,6.3);x.fill()}else{x.beginPath();x.moveTo(0,-4);x.lineTo(4,3);x.lineTo(-4,3);x.fill()}x.restore()}
 return tex(c,n,n*.7);
}
function foamTex(){
 const S=128,[c,x]=canvas(S);for(let j=0;j<4;j++)for(let i=0;i<4;i++){const v=(i+j)%2;const g=v?x.createLinearGradient(i*32,0,i*32+32,0):x.createLinearGradient(0,j*32,0,j*32+32);g.addColorStop(0,'#1b1d24');g.addColorStop(.5,'#3a3e4a');g.addColorStop(1,'#1b1d24');x.fillStyle=g;x.fillRect(i*32,j*32,32,32)}
 return tex(c,3,1.2);
}
function screenTex(seed){
 const S=128,[c,x]=canvas(S),hue=(seed*67)%360;x.fillStyle=`hsl(${hue},70%,12%)`;x.fillRect(0,0,S,S);
 for(let i=0;i<18;i++){x.fillStyle=`hsl(${(hue+i*40)%360},90%,${55+(i%3)*10}%)`;const s=6+((seed*7+i*13)%10);x.fillRect((seed*31+i*29)%(S-s),(seed*17+i*41)%(S-s),s,s)}
 x.fillStyle='rgba(255,255,255,.9)';x.font='bold 16px monospace';x.fillText(['HI 99950','PLAYER 1','INSERT','LEVEL 7','1UP'][seed%5],8,S-10);
 for(let y=0;y<S;y+=3){x.fillStyle='rgba(0,0,0,.25)';x.fillRect(0,y,S,1)}
 const t=new api.T.CanvasTexture(c);return t;
}

// ---------- furnishing ----------
// raise the room's ceiling (plane, light panels) by dh and close the walls up to it
function raise(p,dh,wallMat){
 const {g,bx}=p;for(const ch of g.children)if(ch.position.y>3.8)ch.position.y+=dh;
 bx(20,dh,.28,0,3.9,-6.98,wallMat,false);bx(20,dh,.28,0,3.9,6.98,wallMat,false);
 bx(.28,dh,13.44,-9.98,3.9,0,wallMat,false);bx(.28,dh,13.44,9.98,3.9,0,wallMat,false);
}
function wallMatOf(g){for(const ch of g.children){const pa=ch.geometry&&ch.geometry.parameters;if(pa&&pa.width===20&&pa.height===3.9)return ch.material}return null}
function cylX(p,r,len,x,y,z,mat,seg=24){const m=new api.T.Mesh(new api.T.CylinderGeometry(r,r,len,seg),mat);m.rotation.x=Math.PI/2;m.position.set(x,y,z);p.g.add(m);return m}
function sphere(p,r,x,y,z,mat){const m=new api.T.Mesh(new api.T.SphereGeometry(r,12,8),mat);m.position.set(x,y,z);p.g.add(m);return m}
function person(p,o,x,z,ry,look){const h=p.makeHuman(Object.assign({design:'clerk',skin:0xc68642,shirt:0x2a3440,pants:0x222222,hair:0x2b1b10,cap:0,glasses:false,shoe:0x111111},look||{}));h.position.set(x,0,z);h.rotation.y=ry||0;p.g.add(h);return h}
function plant(p,x,z,s=1){const {bx,cyl,M}=p;cyl(.32*s,.55*s,x,0,z,M(0xb9774a,{roughness:.8}));const leaf=M(0x2f7a45,{roughness:.7});
 for(let i=0;i<6;i++){const a=i/6*Math.PI*2,m=bx(.18*s,.05,1.1*s,x+Math.cos(a)*.35*s,.55*s+.5*s,z+Math.sin(a)*.35*s,leaf,false);m.rotation.y=-a+Math.PI/2;m.rotation.x=.5}
 cyl(.06*s,.9*s,x,.5*s,z,M(0x6b4a2c))}
function sofa(p,x,z,ry,w,mat){const {M}=p,grp=new api.T.Group();grp.position.set(x,0,z);grp.rotation.y=ry;p.g.add(grp);
 const b=(bw,bh,bd,bxx,by,bz,m)=>{const me=new api.T.Mesh(new api.T.BoxGeometry(bw,bh,bd),m);me.position.set(bxx,by+bh/2,bz);me.castShadow=true;grp.add(me)};
 b(w,.42,.9,0,0,0,mat);b(w,.5,.22,0,.42,-.34,mat);b(.2,.3,.9,-w/2+.1,.42,0,mat);b(.2,.3,.9,w/2-.1,.42,0,mat);
 for(let i=0;i<Math.round(w/0.8);i++)b(.7,.12,.6,-w/2+.5+i*.8,.42,.08,M(0xf3efe6))}

function furnish(kind,p){
 const {g,bx,col,sign,M,cyl,o,clerk}=p,wall=wallMatOf(g)||M(0xe6dfd0);
 o.more={kind};
 // darker rooms: the studio and the arcade get dark walls and ceilings
 if(kind==='studio'||kind==='arcade'){wall.color.setHex(kind==='arcade'?0x2a2140:0x2c2832);for(const ch of g.children)if(ch.position.y>3.9&&ch.geometry&&ch.geometry.type==='PlaneGeometry')ch.material=M(kind==='arcade'?0x141020:0x1c1a20,{roughness:.9})}
 if(kind==='bank'){
  raise(p,2.1,wall);
  const marble=M(0xffffff,{map:marbleTex('#efe9df','#c9c1b4',6),roughness:.25,envMapIntensity:.6}),wood=M(0x5b3a24,{roughness:.5}),brass=M(0xd2a64a,{metalness:.8,roughness:.3}),
   glass=M(0xcfe8f0,{transparent:true,opacity:.28,roughness:.05,metalness:.2,depthWrite:false}),steel=M(0x6f7881,{metalness:.7,roughness:.45}),green=M(0x1d5b46,{roughness:.6});
  p.plane(19.4,13.4,0,.02,0,marble);
  // teller line
  bx(15,1.1,1,0,0,-2.7,wood);bx(15.3,.08,1.2,0,1.1,-2.7,marble);col(15.3,1.2,0,-2.7,2.4);
  bx(15,1.05,.04,0,1.18,-2.65,glass,false);
  for(let i=0;i<=5;i++)bx(.08,1.1,.08,-7.5+i*3,1.15,-2.65,brass,false);
  for(let i=0;i<4;i++){const x=-4.5+i*3;sign('TELLER '+(i+1),'#e9d9a6',x,2.6,-2.6,1.6);bx(.6,.4,.06,x,1.18,-2.95,M(0x1a2a33,{emissive:0x2c6c80,emissiveIntensity:.5}),false)}
  [-4.5,-1.5,4.5].forEach((x,i)=>person(p,o,x,-3.7,0,{shirt:[0xf2f2f2,0x2b4a6e,0xe8e2d4][i],hair:[0x2b1b10,0x7a5a3a,0x111111][i]}));
  clerk.position.set(1.5,0,-3.7);
  // vault
  cylX(p,2.0,.3,0,2.3,-6.8,steel,32);cylX(p,1.7,.5,0,2.3,-6.55,M(0x3c4349,{metalness:.35,roughness:.55}),32);
  cylX(p,.32,.3,0,2.3,-6.2,brass,16);
  for(let i=0;i<4;i++){const m=bx(1.5,.1,.1,0,2.25,-6.18,brass,false);m.position.y=2.3;m.rotation.z=i*Math.PI/4}
  for(let i=0;i<10;i++){const a=i/10*Math.PI*2;cylX(p,.09,.2,Math.cos(a)*1.45,2.3+Math.sin(a)*1.45,-6.3,brass,8)}
  sign('VAULT','#d2d9de',0,4.75,-6.8,2.4);sign('LEONIDA FEDERAL BANK','#7fd6b0',0,5.35,-6.82,9);
  // back office desks behind the line
  for(const x of[-7.5,7.5]){bx(2.2,.08,1,x,.78,-5.2,wood);bx(.1,.78,.9,x-1,0,-5.2,wood);bx(.1,.78,.9,x+1,0,-5.2,wood);bx(.6,.4,.06,x,.86,-5.5,M(0x222a30,{emissive:0x305a6a,emissiveIntensity:.5}),false);col(2.3,1.1,x,-5.2,1)}
  // columns and lamps
  for(const x of[-7,7])for(const z of[.8,4.2]){cyl(.38,6,x,0,z,marble);bx(1,.3,1,x,0,z,marble);bx(1,.3,1,x,5.7,z,marble);col(.8,.8,x,z,6)}
  for(const x of[-4,0,4]){cyl(.03,1.2,x,4.8,1.5,brass);sphere(p,.32,x,4.7,1.5,M(0xfff2cc,{emissive:0xffe2a0,emissiveIntensity:1.6}))}
  // queue line
  const rope=M(0x9b1b2a,{roughness:.6});for(let i=0;i<4;i++){const x=-3+i*2;cyl(.05,1,x,0,.4,brass);cyl(.16,.06,x,0,.4,brass);sphere(p,.07,x,1.02,.4,brass);if(i<3)bx(2,.06,.06,x+1,.85,.4,rope,false)}
  for(const z of[2.2,4.4]){bx(2.6,.45,.7,-8.6,0,z,green);bx(2.6,.5,.15,-8.6,.45,z+.3,green);col(2.6,.8,-8.6,z,1)}
  plant(p,8.6,5.6);plant(p,-8.6,5.6);plant(p,8.6,-.6,.8);
  sign('WITHDRAWALS · DEPOSITS · ACCOUNTS','#cfe8dc',0,4.2,-6.82,8);
  o.counter={x:o.cx,z:o.cz-1.7};
 }else if(kind==='hotel'){
  raise(p,1.6,wall);
  const marble=M(0xffffff,{map:marbleTex('#f4efe6','#e0d2bb',6),roughness:.3}),teak=M(0x7a4b2a,{roughness:.45}),brass=M(0xd8ad55,{metalness:.8,roughness:.3}),
   aqua=M(0x2a9fb0,{roughness:.6}),cream=M(0xf3ead8,{roughness:.7}),steel=M(0xb8c0c6,{metalness:.85,roughness:.25});
  p.plane(19.4,13.4,0,.02,0,marble);
  // front desk
  bx(7,1.1,1,0,0,-3.8,teak);bx(7.3,.08,1.2,0,1.1,-3.8,marble);bx(1,1.1,2.2,-3.9,0,-3.2,teak);bx(1,1.1,2.2,3.9,0,-3.2,teak);col(8.8,1.3,0,-3.8,1.2);col(1,2.4,-3.9,-3.2,1.2);col(1,2.4,3.9,-3.2,1.2);
  bx(6.9,.1,.1,0,.2,-3.28,M(0x5fd0e6,{emissive:0x5fd0e6,emissiveIntensity:1.2}),false);
  bx(.45,.06,.35,1.5,1.18,-3.9,M(0xd9d4c8));sphere(p,.08,-1.8,1.2,-3.7,brass);
  // key wall
  bx(5,2,.12,0,.9,-6.78,teak,false);for(let r=0;r<4;r++)for(let c=0;c<8;c++)bx(.42,.34,.06,-2.1+c*.6,1.05+r*.46,-6.7,M(0x3b2414),false);
  sign('OCEAN BREEZE HOTEL','#5fd0e6',0,3.6,-6.82,8);sign('RECEPTION','#f3ead8',0,3.05,-6.82,3);
  clerk.position.set(0,0,-4.6);person(p,o,2.2,-4.6,0,{shirt:0xf3ead8,hair:0x6b4a2c});
  // elevators (east wall)
  for(const z of[-3,1]){bx(.1,2.7,1.9,9.82,0,z,steel,false);bx(.06,2.6,.04,9.78,0,z,M(0x5a6168,{metalness:.7}),false);bx(.12,.12,2.2,9.8,2.7,z,brass,false);
   bx(.04,.18,.5,9.78,3.0,z,M(0x111111,{emissive:0xff8a3d,emissiveIntensity:1.4}),false);sphere(p,.06,9.78,1.2,z+1.2,M(0xffffff,{emissive:0x9fe8ff,emissiveIntensity:1.2}))}
  sign('ELEVATORS','#e8eef2',9.8,3.4,-1,3,-Math.PI/2);
  // lounge (west)
  bx(6,.02,4.4,-6.5,.02,2.4,M(0x1f6f7a,{roughness:.9}),false);
  sofa(p,-6.5,.8,0,3.2,aqua);sofa(p,-6.5,4.2,Math.PI,3.2,aqua);sofa(p,-9,2.5,Math.PI/2,2.2,cream);
  bx(1.8,.4,.9,-6.5,0,2.5,M(0xffffff,{map:marbleTex('#2b2b2b','#3a3a3a',1),roughness:.2}));col(4,4,-6.6,2.5,1);col(1,2.4,-9,2.5,1);
  plant(p,-9.1,-1.2);plant(p,-3.4,5.8);plant(p,8.8,5.8);
  // luggage cart
  for(const x of[-.5,.5])cyl(.03,1.6,5.5+x,0,4,brass);bx(1.3,.06,.7,5.5,.25,4,M(0x9b1b2a));bx(1.2,.05,.05,5.5,1.6,4,brass,false);
  bx(.6,.45,.3,5.3,.31,4,M(0x2b4a6e));bx(.5,.35,.3,5.75,.31,4.05,M(0xc49a68));col(1.4,.9,5.5,4,1.6);
  // chandelier
  const glow=M(0xfff3d6,{emissive:0xffe2a0,emissiveIntensity:1.8});cyl(.04,1.1,0,4.4,.5,brass);
  for(let i=0;i<10;i++){const a=i/10*Math.PI*2;sphere(p,.12,Math.cos(a)*1.1,4.35,.5+Math.sin(a)*1.1,glow)}
  const ring=new api.T.Mesh(new api.T.TorusGeometry(1.1,.04,6,32),brass);ring.rotation.x=Math.PI/2;ring.position.set(0,4.35,.5);g.add(ring);
  o.counter={x:o.cx,z:o.cz-2.7};
 }else if(kind==='mansion'){
  raise(p,3.8,wall);
  const marble=M(0xffffff,{map:marbleTex('#f5f1ea','#1e1e22',7),roughness:.18,envMapIntensity:.7}),gold=M(0xd8ae4f,{metalness:.85,roughness:.25}),white=M(0xf6f2ea,{roughness:.5}),
   red=M(0x8e1a24,{roughness:.8}),wood=M(0x4a2a18,{roughness:.45}),water=M(0x3fb7d6,{emissive:0x1b6f88,emissiveIntensity:.6,roughness:.05,metalness:.3});
  p.plane(19.4,13.4,0,.02,0,marble);
  // red runner from the door to the fountain
  bx(2.2,.02,4.6,0,.03,4.2,red,false);
  // balcony across the back at first-floor height
  bx(20,.35,2.6,0,3.6,-5.7,white,false);for(let i=0;i<=24;i++){cyl(.06,.9,-9.6+i*.8,3.95,-4.45,white)}bx(19.4,.1,.16,0,4.85,-4.45,gold,false);
  col(20,2.6,0,-5.7,3);
  // twin staircases up the side walls to the balcony
  for(const s of[-1,1]){const x=s*8.6;for(let i=0;i<12;i++){const h=.3*(i+1);bx(2.2,h,.48,x,0,1.2-i*.48,i%2?white:M(0xece6dc))}
   bx(.1,.1,6,x-s*1.1,1.9,-1.4,gold,false).rotation.x=-.55;for(let i=0;i<6;i++)cyl(.04,.9,x-s*1.1,.3+i*.6,1-i*.9,gold);
   col(2.4,6.2,x,-1.6,3.6);bx(2.2,.02,5.8,x,.02,-1.6,red,false)}
  // fountain
  cyl(1.7,.55,0,0,0,white);cyl(1.45,.06,0,.5,0,water);cyl(.3,1.3,0,.5,0,white);cyl(.75,.12,0,1.75,0,white);cyl(.6,.04,0,1.85,0,water);sphere(p,.22,0,2.05,0,gold);col(3.4,3.4,0,0,1);
  // chandelier
  const glow=M(0xfff3d6,{emissive:0xffe2a0,emissiveIntensity:2});cyl(.04,1.4,0,6.3,0,gold);
  for(const [r,y,n] of[[1.6,6.2,14],[1.0,5.8,10],[.5,5.45,6]]){const ring=new api.T.Mesh(new api.T.TorusGeometry(r,.05,6,36),gold);ring.rotation.x=Math.PI/2;ring.position.set(0,y,0);g.add(ring);for(let i=0;i<n;i++){const a=i/n*Math.PI*2;sphere(p,.11,Math.cos(a)*r,y-.08,Math.sin(a)*r,glow)}}
  // tall windows, portrait, doors under the balcony
  const win=M(0xb8e0ff,{emissive:0x88c8ff,emissiveIntensity:.8,roughness:.1});
  for(const z of[-2,2.5]){bx(.04,2.6,1.4,9.84,4.2,z,win,false);bx(.04,2.6,1.4,-9.84,4.2,z,win,false)}
  bx(3.2,2.2,.1,0,4.6,-6.8,gold,false);bx(2.9,1.9,.06,0,4.75,-6.74,M(0x274a5a,{emissive:0x10222a,emissiveIntensity:.4}),false);
  for(const x of[-2.2,2.2]){bx(1.4,2.8,.1,x,0,-6.78,wood,false);sphere(p,.07,x+(x<0?.5:-.5),1.2,-6.7,gold)}
  sign('CORAL GABLES ESTATE','#f2c46d',0,3.1,-4.32,6);
  // side table with the ledger (the counter) and the butler
  bx(2.4,.85,.9,0,0,-3.5,wood);bx(2.5,.06,1,0,.85,-3.5,M(0xffffff,{map:marbleTex('#2b2b2b','#3a3a3a',1),roughness:.2}));col(2.5,1,0,-3.5,1);bx(.5,.06,.36,.4,.92,-3.5,M(0x5a1a1a));
  clerk.position.set(-1.4,0,-4);
  for(const x of[-4.8,4.8])plant(p,x,-3.8,1.2);plant(p,-6,5.8,1.1);plant(p,6,5.8,1.1);
  for(const x of[-5.2,5.2]){sofa(p,x,2.8,x<0?Math.PI/2:-Math.PI/2,2.4,M(0xe9dfc9));col(1,2.6,x,2.8,1)}
  o.counter={x:o.cx,z:o.cz-2.4};
 }else if(kind==='studio'){
  const foam=M(0xffffff,{map:foamTex(),roughness:1}),dark=M(0x1c1e25,{roughness:.6}),steel=M(0x8a939b,{metalness:.7,roughness:.35}),
   glass=M(0x9fd8ff,{transparent:true,opacity:.22,roughness:.05,depthWrite:false}),wood=M(0x6e4a30,{roughness:.5}),pink=M(0xff5fa2,{emissive:0xff5fa2,emissiveIntensity:1.4});
  p.plane(19.4,13.4,0,.02,0,M(0x3a2c24,{roughness:.7}));
  // vocal booth behind glass
  bx(19.4,3.6,.08,0,0,-6.8,foam,false);bx(.08,3.6,4.6,-9.8,0,-4.6,foam,false);bx(.08,3.6,4.6,9.8,0,-4.6,foam,false);
  bx(5.6,3.9,.2,-7.1,0,-2.3,dark,false);bx(5.6,3.9,.2,7.1,0,-2.3,dark,false);bx(8.6,.9,.2,0,0,-2.3,dark,false);bx(8.6,.7,.2,0,3.2,-2.3,dark,false);
  bx(8.6,2.3,.04,0,.9,-2.3,glass,false);col(20,.3,0,-2.3,3.9);
  cyl(.25,.04,0,0,-4.8,steel);cyl(.025,1.5,0,0,-4.8,steel);bx(.12,.22,.12,0,1.5,-4.8,M(0x2a2a2a));cyl(.18,.02,0,1.62,-4.6,M(0x222222));
  bx(1.4,.06,.8,2.2,.9,-5.4,steel);cyl(.03,.9,2.2,0,-5.4,steel);
  sofa(p,-5.5,-6,0,2.6,M(0x5a2a6a));
  sign('ON AIR','#ff4d4d',0,3.35,-2.18,1.8);bx(1.9,.5,.04,0,3.1,-2.16,M(0x2a0a0a,{emissive:0xff2020,emissiveIntensity:.8}),false);
  // mixing console
  bx(6,.85,1.3,0,0,.2,dark);col(6.2,1.4,0,.2,1);const top=bx(6,.08,1.4,0,.85,.2,M(0x2a2d36));top.rotation.x=-.12;
  for(let i=0;i<28;i++){const c=i%7;bx(.06,.04,.3,-2.6+i*.19,.95,.2+(c%2)*.1,M(0xdddddd),false);sphere(p,.035,-2.6+i*.19,.97,-.2,M(0xffffff,{emissive:[0xff5fa2,0x42dfc0,0xffd23a][i%3],emissiveIntensity:1.4}))}
  for(const x of[-3.4,3.4]){bx(.55,.8,.5,x,.93,-.1,dark);cyl(.18,.04,x,1.1,.16,M(0x444444)).rotation.x=Math.PI/2;cyl(.1,.04,x,1.5,.16,M(0x444444)).rotation.x=Math.PI/2}
  for(const x of[-1,1]){bx(1.1,.62,.06,x,1.05,-.25,M(0x111111,{emissive:0x2a5a8a,emissiveIntensity:.7}),false)}
  bx(.6,.1,.6,0,.45,1.6,M(0x222222));cyl(.05,.45,0,0,1.6,steel);bx(.6,.6,.1,0,.55,1.9,M(0x222222));
  // gold records, amps, guitar, keyboard, couch
  for(let i=0;i<5;i++){const x=-8+i*1.6;bx(1.2,1.2,.05,-9.82,1.6,-1+i*1.4,wood,false).rotation.y=Math.PI/2;cylX(p,.45,.03,-9.78,2.2,-1+i*1.4,M(i%2?0xd8ae4f:0xd8dde2,{metalness:.9,roughness:.2}),24).rotation.z=Math.PI/2;void x}
  sign('GOLD RECORDS','#f2c46d',-9.78,3.2,1.8,3,Math.PI/2);
  for(const x of[-8.6,8.6]){bx(1,1.8,.8,x,0,5.6,dark);cylX(p,.3,.05,x,1.2,5.18,M(0x333333),16);cylX(p,.18,.05,x,.5,5.18,M(0x333333),16);col(1,.8,x,5.6,1.8)}
  sofa(p,8.6,1.8,-Math.PI/2,3,M(0xff5fa2,{roughness:.7}));col(1,3,8.6,1.8,1);
  bx(2,.12,.6,-6,.85,2.6,M(0x111111));for(let i=0;i<14;i++)bx(.11,.03,.4,-6.9+i*.14,.97,2.68,M(0xf6f6f6),false);for(const x of[-6.8,-5.2])cyl(.04,.85,x,0,2.6,steel);col(2,.8,-6,2.6,1);
  bx(.36,.9,.08,-3.6,.4,5.8,M(0xc0392b)).rotation.z=.15;bx(.08,.8,.06,-3.6,1.3,5.8,wood).rotation.z=.15;
  bx(17,.06,.06,0,3.85,-2.1,pink,false);bx(.06,.06,9,-9.75,3.85,2.3,pink,false);bx(.06,.06,9,9.75,3.85,2.3,pink,false);
  sign('NEON WAVE STUDIOS','#ff5fa2',0,3.15,6.82,6,Math.PI);
  clerk.position.set(-2.4,0,1.5);clerk.rotation.y=Math.PI*.8;
  person(p,o,-.6,-4.3,Math.PI,{shirt:0xff5fa2,hair:0x111111});
  o.counter={x:o.cx+.8,z:o.cz+1.9};
 }else if(kind==='arcade'){
  const dark=M(0x14111f,{roughness:.6});
  p.plane(19.4,13.4,0,.02,0,M(0xffffff,{map:confettiTex(6),roughness:.95}));
  const neon=[0xff5fa2,0x42dfc0,0xffd23a,0x7f8cff,0xff8a3d];
  const cab=(x,z,ry,i)=>{const grp=new api.T.Group();grp.position.set(x,0,z);grp.rotation.y=ry;g.add(grp);const c=neon[i%5];
   const b=(w,h,d,bx_,by,bz,m,rx=0)=>{const me=new api.T.Mesh(new api.T.BoxGeometry(w,h,d),m);me.position.set(bx_,by+h/2,bz);me.rotation.x=rx;grp.add(me);return me};
   b(.9,1.9,.85,0,0,0,M(i%2?0x1d1a33:0x2a1630,{roughness:.5}));b(.92,.06,.87,0,1.9,0,M(c,{emissive:c,emissiveIntensity:.8}));
   b(.86,.32,.12,0,1.62,.4,M(0xffffff,{emissive:c,emissiveIntensity:1.6}));
   const sc=b(.7,.55,.04,0,1.02,.36,new api.T.MeshBasicMaterial({map:screenTex(i),toneMapped:false}),-.25);
   b(.88,.12,.34,0,.92,.52,M(0x111111));const st=b(.04,.12,.04,-.18,1.02,.55,M(0x222222));sphere({g:grp},.04,-.18,1.16,.55,M(0xff2020,{emissive:0xff2020,emissiveIntensity:.8}));
   for(let k=0;k<3;k++)sphere({g:grp},.035,.05+k*.1,1.05,.55,M(neon[(i+k+1)%5],{emissive:neon[(i+k+1)%5],emissiveIntensity:1.2}));void sc;void st};
  // two back-to-back rows, plus a row on the north wall
  let n=0;for(let i=0;i<7;i++){const x=-6+i*1.15;cab(x,-1.25,0,n++);cab(x,-2.35,Math.PI,n++)}col(8.4,2.2,-2.55,-1.8,2);
  for(let i=0;i<9;i++)cab(-8.6+i*1.15,-6.3,0,n++);col(10.6,1,-4,-6.3,2);
  // pinball on the east side
  for(let i=0;i<3;i++){const z=-4+i*1.4,grp=new api.T.Group();grp.position.set(8.2,0,z);grp.rotation.y=-Math.PI/2;g.add(grp);
   const t=new api.T.Mesh(new api.T.BoxGeometry(.75,.25,1.4),M(0x1d1a33));t.position.set(0,.95,0);t.rotation.x=-.1;grp.add(t);
   const pf=new api.T.Mesh(new api.T.PlaneGeometry(.66,1.3),new api.T.MeshBasicMaterial({map:screenTex(20+i),toneMapped:false}));pf.rotation.x=-Math.PI/2-.1;pf.position.set(0,1.085,0);grp.add(pf);
   const bb=new api.T.Mesh(new api.T.BoxGeometry(.75,.7,.12),M(0xffffff,{emissive:neon[i],emissiveIntensity:1.3}));bb.position.set(0,1.55,-.68);grp.add(bb);
   for(const lx of[-.3,.3])for(const lz of[-.6,.6]){const l=new api.T.Mesh(new api.T.BoxGeometry(.06,.85,.06),M(0x333333));l.position.set(lx,.42,lz);grp.add(l)}}
  col(1.6,4.4,8.2,-2.6,1.6);
  // air hockey + claw machine
  bx(2.4,.85,1.3,4.6,0,2.4,M(0x1b3d6e));bx(2.3,.04,1.2,4.6,.85,2.4,M(0xeaf6ff,{emissive:0x6fb8ff,emissiveIntensity:.35}),false);for(const x of[3.6,5.6])cyl(.07,.05,x,.89,2.4,M(0xff2020));cyl(.04,.02,4.6,.89,2.6,M(0x111111));col(2.4,1.3,4.6,2.4,1);
  bx(1.3,1.0,1.3,8.4,0,4.6,M(0xff5fa2));bx(1.2,1.1,1.2,8.4,1.0,4.6,M(0xcfe8f0,{transparent:true,opacity:.25,depthWrite:false}),false);bx(1.3,.3,1.3,8.4,2.1,4.6,M(0xffffff,{emissive:0xffd23a,emissiveIntensity:1.2}));
  for(let i=0;i<9;i++)sphere(p,.13,8.0+(i%3)*.38,1.12,4.2+Math.floor(i/3)*.38,M(neon[i%5]));cyl(.02,.5,8.4,1.6,4.6,M(0xaaaaaa));col(1.3,1.3,8.4,4.6,2.4);
  // prize counter by the door
  bx(4.2,1.05,.9,-6.6,0,2.4,M(0x2a1630));bx(4.3,.06,1,-6.6,1.05,2.4,M(0xcfe8f0,{transparent:true,opacity:.35,depthWrite:false}),false);
  for(let i=0;i<10;i++)sphere(p,.12,-8.2+i*.36,.72,2.4,M(neon[i%5]));col(4.3,1,-6.6,2.4,1.3);
  bx(4.2,2.2,.3,-6.6,.4,.9,M(0x1d1a33),false);for(let r=0;r<3;r++)for(let c=0;c<8;c++)sphere(p,.13,-8.2+c*.46,1+r*.55,1.1,M(neon[(r+c)%5]));
  sign('PRIZES','#ffd23a',-6.6,2.9,1.08,2.4);sign('PIXEL PALACE ARCADE','#9b7bff',0,3.15,6.82,6,Math.PI);
  clerk.position.set(-6.6,0,1.6);
  for(const [x,c] of[[-9.75,0xff5fa2],[9.75,0x42dfc0]])bx(.06,.08,13,x,3.8,0,M(c,{emissive:c,emissiveIntensity:2}),false);
  bx(19,.08,.06,0,3.8,-6.75,M(0x7f8cff,{emissive:0x7f8cff,emissiveIntensity:2}),false);
  person(p,o,-2,-.4,Math.PI,{shirt:0x42dfc0,hair:0x111111});person(p,o,1.6,-3.2,0,{shirt:0xff8a3d,hair:0x6b4a2c});
  o.counter={x:o.cx-6.6,z:o.cz+3.4};
 }
 return o;
}

// ---------- menus ----------
function bal(){const pr=api.pl.props||(api.pl.props={});return Math.max(0,Math.round(pr.bank||0))}
function setBal(v){api.pl.props.bank=Math.max(0,Math.round(v))}
function heistKey(){const d=api.pl.inside&&api.pl.inside.door;return d?'bank:'+Math.round(d.x)+':'+Math.round(d.z):''}
function heistLeft(){return Math.max(0,(state.heistCooldowns[heistKey()]||0)-api.G.time)}
function canHeist(){const a=api,pl=a.pl;if(!pl.alive||!pl.inside||a.G.busy)return 'Go inside a bank first.';if(pl.inside.door.kind!=='bank')return 'Only banks have a vault.';
 const o=pl.inside.o;if(Math.hypot(pl.x-o.counter.x,pl.z-o.counter.z)>3.8)return 'Move up to the teller line.';if(!a.loadedFirearm())return 'Equip a loaded firearm first (2–5).';
 const left=heistLeft();return left>0?'The tellers have nothing left. Try again in '+Math.ceil(left/60)+' min.':''}
function startHeist(){const r=canHeist();if(r){api.toast(r,2400);return}if(api.G.state==='shop')api.closeShop();state.heist={t:0,door:api.pl.inside.door};api.addCrime(6);api.actionProgress('BANK HOLD-UP','Keep the tellers covered. Stay by the line.',0)}
function updateHeist(dt){const h=state.heist;if(!h)return;const a=api,pl=a.pl;const calm=()=>{if(a.interiorLight)a.interiorLight.color.setHex(0xfff0d8)};
 if(!pl.alive||!pl.inside||pl.inside.door!==h.door){state.heist=null;calm();a.hideActionProgress();a.toast('Hold-up abandoned.');return}
 const r=canHeist();if(r){state.heist=null;calm();a.hideActionProgress();a.toast(r);return}
 h.t+=dt;a.actionProgress('BAGGING THE CASH','Stay by the teller line. The alarm is ringing.',h.t/8);
 if(a.interiorLight){a.interiorLight.color.setHex(Math.floor(h.t*3)%2?0xff3030:0xfff0d8)}
 if(h.t<8)return;
 state.heist=null;a.hideActionProgress();if(a.interiorLight)a.interiorLight.color.setHex(0xfff0d8);
 const amount=Math.round(2500+Math.random()*2500+Math.min(200,Math.max(0,pl.rep))*5);
 state.heistCooldowns['bank:'+Math.round(h.door.x)+':'+Math.round(h.door.z)]=a.G.time+600;
 pl.cash+=amount;pl.stats&&(pl.stats.robberies=(pl.stats.robberies||0)+1);a.addCrime(Math.max(16,14-(pl.crime||0)));a.addRep(6);a.audio&&a.audio.cash&&a.audio.cash();
 a.showBanner('BANK ROBBED','+$'+amount.toLocaleString()+' · get out and lose the police','#ff8f82',3800);a.G.hudDirty=true}
function menus(){
 const a=api,pl=a.pl,G=a.G,heal=n=>{pl.hp=Math.min(100,pl.hp+n)};
 a.SHOP_ITEMS.bank=()=>{const b=bal(),r=canHeist();return[
  {n:'Account balance',p:0,btn:'$'+b.toLocaleString(),stay:true,d:'Hospital and bail fees come out of your pocket, never your account',f:()=>a.toast('Balance: $'+b.toLocaleString())},
  {n:'Deposit all cash',p:0,btn:'Deposit',locked:pl.cash<1,d:'Put $'+pl.cash.toLocaleString()+' into your account',f:()=>{setBal(b+pl.cash);a.toast('Deposited $'+pl.cash.toLocaleString());pl.cash=0;a.saveGame()}},
  {n:'Withdraw $500',p:0,btn:'Withdraw',locked:b<500,d:'Take $500 out',f:()=>{setBal(b-500);pl.cash+=500;a.saveGame()}},
  {n:'Withdraw everything',p:0,btn:'Withdraw',locked:b<1,d:'Take all $'+b.toLocaleString()+' out',f:()=>{pl.cash+=b;setBal(0);a.saveGame()}},
  {n:'Rob the bank',p:0,btn:r?'Unavailable':'Start hold-up',locked:!!r,d:r||'Hold the line for 8 seconds · $2,500+ · at least 4 wanted stars',f:startHeist}]};
 a.SHOP_ITEMS.hotel=()=>[
  {n:'Book a room for the night',p:80,d:'Sleep until 07:00 · full health · wanted cleared · game saved',f:()=>{pl.hp=100;G.clock=7;a.clearWanted();G.batt=100;a.saveGame(true);a.toast('Good morning from the Ocean Breeze. Game saved.')}},
  {n:'Room service',p:20,d:'Club sandwich and fresh juice · +40 health',f:()=>{heal(40);a.toast('Room service delivered')}},
  {n:'Spa and massage',p:45,d:'Armor +30 and +1 reputation',f:()=>{pl.armor=Math.min(100,(pl.armor||0)+30);a.addRep(1);a.toast('You feel brand new')}},
  {n:'Ask the concierge',p:0,btn:'Ask',stay:true,d:'Local tips',f:()=>a.toast(['Banks keep the vault open till late, if you are asking.','The arcade by the bay has a new high score to beat.','Neon Wave Studios is looking for new voices.','The estate in Coral Gables is for sale, they say.'][Math.floor(Math.random()*4)],3400)}];
 a.SHOP_ITEMS.mansion=()=>{if(!pl.props.mansion)return[
  {n:'Buy Coral Gables Estate',p:30000,locked:pl.rep<25,d:pl.rep<25?'🔒 The owner only sells to someone with 25 reputation':'Your own mansion: save, sleep, armor and parties',f:()=>{pl.props.mansion=1;a.showBanner('ESTATE ACQUIRED','Coral Gables Estate is yours','#f2c46d');a.addRep(10);a.saveGame()}},
  {n:'Look around',p:0,btn:'Look',stay:true,d:'Two storeys, a fountain and a balcony over the hall',f:()=>a.toast('Butler: Take your time. The estate is $30,000.')}];
  return[{n:'Save game',p:0,d:'Write progress to this browser',stay:true,f:()=>a.saveGame(true)},
  {n:'Sleep until morning',p:0,d:'Full health · wanted cleared · phone charged',f:()=>{pl.hp=100;G.clock=7;a.clearWanted();G.batt=100;a.toast('You slept like a king. Wanted level cleared.')}},
  {n:'Gear up from the armory',p:0,d:'Armor to 100',stay:true,f:()=>{pl.armor=100;a.toast('Armor topped up')}},
  {n:'Throw a pool party',p:500,d:'+10 reputation · once every 5 minutes',locked:G.time-state.partyAt<300,f:()=>{state.partyAt=G.time;a.addRep(10);a.toast('The whole city came. +10 reputation',2600)}}]};
 a.SHOP_ITEMS.studio=()=>{const s=G.time-state.sessionAt;return[
  {n:'Book a session',p:50,d:'Lay down some vocals · +3 reputation · once every 2 minutes',locked:s<120,f:()=>{state.sessionAt=G.time;a.addRep(3);a.toast('Session in the can · +3 reputation')}},
  {n:'Cut a single',p:400,d:'Press it and send it to the radio. It might be a hit (up to $1,500)',locked:s<120,f:()=>{state.sessionAt=G.time;const r=Math.random(),pay=r<.25?1500:r<.6?600:r<.85?250:0;pl.cash+=pay;a.addRep(pay?4:1);a.toast(pay>=1500?'Number one! +$1,500':pay?'It charted · +$'+pay:'Nobody played it. Next time.',2800)}},
  {n:'Listen to the playback',p:0,btn:'Listen',stay:true,d:'Hear the latest mix in the control room',f:()=>a.toast('The engineer turns it up. Sounds like a hit.')}]};
 a.SHOP_ITEMS.arcade=()=>{const s=G.time-state.scoreAt;return[
  {n:'Play a round',p:2,d:'Win prize tickets worth up to $10',f:()=>{const w=Math.floor(Math.random()*11);pl.cash+=w;a.toast(w?'You won '+w*10+' tickets · +$'+w:'Game over. Insert coin.')}},
  {n:'Beat the high score',p:5,d:'+2 reputation if you top the board · once every 90 seconds',locked:s<90,f:()=>{state.scoreAt=G.time;if(Math.random()<.6){a.addRep(2);a.toast('NEW HIGH SCORE · +2 reputation')}else a.toast('So close. 2nd place.')}},
  {n:'Claw machine',p:3,d:'Grab a prize: maybe a first-aid kit or armor',f:()=>{const r=Math.random();if(r<.2){pl.medkits=(pl.medkits||0)+1;a.toast('You grabbed a first-aid kit!')}else if(r<.35){pl.armor=Math.min(100,(pl.armor||0)+15);a.toast('You grabbed a vest patch · armor +15')}else a.toast('The claw dropped it.')}},
  {n:'Snack bar',p:4,d:'Nachos and a slushie · +8 health',f:()=>heal(8)}]};
 for(const k of KINDS){a.SHOP_NAMES[k]=NAMES[k];if(a.STORE_MAP_ICONS)a.STORE_MAP_ICONS[k]=ICONS[k]}
}

function install(a){if(api)return;api=a;
 for(const k of KINDS)if(!a.INTKINDS.includes(k))a.INTKINDS.push(k);
 menus();
 a.G.moreInteriors={version:1,kinds:KINDS.slice(),state};
 const prev=a.hooks.forceShopDoors;
 a.hooks.forceShopDoors=function(){const r=prev.apply(this,arguments);placeAll();return r};
 const oldSim=a.hooks.simulate;
 a.hooks.simulate=function(dt){const r=oldSim.apply(this,arguments);try{updateHeist(Number.isFinite(dt)?dt:0);
  const pl=a.pl,o=pl.inside&&pl.inside.o;if(o&&o.more&&a.G.state==='play'&&!a.G.busy&&!state.heist&&Math.hypot(pl.x-o.counter.x,pl.z-o.counter.z)<3.2){
   const k=o.more.kind;a.showPrompt({bank:'[E] Teller: accounts · [R] Rob the bank',hotel:'[E] Front desk',mansion:pl.props.mansion?'[E] Your estate: save · sleep · armory':'[E] Talk to the butler',studio:'[E] Mixing desk',arcade:'[E] Prize counter'}[k])}}catch(e){console.error('more-interiors',e)}return r};
 root.addEventListener('keydown',e=>{const pl=a.pl;if(String(e.key||'').toLowerCase()!=='r'||e.repeat||a.G.state!=='play'||!pl.inside||pl.inside.door.kind!=='bank')return;
  e.preventDefault();e.stopImmediatePropagation();startHeist()},true);
 // the police station rooms (js/police-interiors.js) use the same door placer, so they never add buildings either
 if(root.VCPolice)root.VCPolice.install(Object.assign({},a,{ensureSafeForcedShop:s=>{const s0=a.rndState;if(!placeOn({k:s.k,x:s.x,z:s.z},s.name,s.col))state.skipped.push(s.k+'@'+s.x+','+s.z);a.rndState=s0}}));
}
function has(kind){return KINDS.includes(kind)}
root.VCMoreInt={install,furnish,has,KINDS,NAMES,state};
})(typeof window==='object'?window:globalThis);
