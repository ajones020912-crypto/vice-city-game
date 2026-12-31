// WEATHER_V2: rain storms and sunsets that change over time.
//
// Weather moves through clear -> cloudy -> rain -> thunderstorm -> clearing (and morning fog) like a real front:
// clouds build first, the rain only starts once the sky is mostly covered, storms bring gusty wind and visible
// lightning bolts with thunder that arrives later the farther away they strike, and streets keep raining splashes
// while it pours. Each evening (and each morning) gets its own sunset: a palette and strength picked per day, which
// moves through golden hour, the sunset itself and a pink/purple afterglow as the sun goes down. Sunsets right after
// rain are the most vivid, and the game clock slows down a little while the sun is near the horizon.
//
// index.html keeps the old names other code reads: WX.mode ('clear' | 'cloudy' | 'rain' | 'storm' | 'fog'),
// WX.rain (0-1, falling rain), WX.next (seconds to the next change). New: WX.cloud, WX.fog, WX.storm (0-1).
// Hooks: init() once the scene exists, update(dt) every simulated frame, sky() at the end of skyUpdate().
(function(){
'use strict';
const KINDS={
 clear:{cloud:.08,rain:0,fog:0,storm:0,label:'',msg:'The skies are clearing up'},
 cloudy:{cloud:.62,rain:0,fog:0,storm:0,label:'☁ Cloudy',msg:'Clouds rolling in'},
 rain:{cloud:.9,rain:.6,fog:.22,storm:0,label:'🌧 Rain',msg:'Rain is moving in'},
 storm:{cloud:1,rain:1,fog:.35,storm:1,label:'⛈ Tropical Storm',msg:'Tropical storm warning'},
 fog:{cloud:.45,rain:0,fog:1,storm:0,label:'🌫 Fog',msg:'Fog is rolling in off the water'}};
// what tends to follow what (a front builds and clears gradually)
const NEXT={
 clear:[['clear',.38],['cloudy',.47],['rain',.07],['fog',.08]],
 cloudy:[['clear',.3],['cloudy',.15],['rain',.4],['storm',.15]],
 rain:[['cloudy',.35],['rain',.2],['storm',.3],['clear',.15]],
 storm:[['rain',.55],['cloudy',.35],['storm',.1]],
 fog:[['clear',.6],['cloudy',.4]]};
// sunset palettes: A = the hot band at the horizon by the sun, B = the colour higher up / afterglow, L = lit cloud undersides
const PALETTES=[
 {name:'golden',A:[1,.6,.22],B:[.95,.55,.42],L:[1,.7,.42]},
 {name:'fiery',A:[1,.34,.1],B:[.9,.3,.38],L:[1,.45,.25]},
 {name:'pink',A:[1,.48,.3],B:[.92,.42,.68],L:[1,.55,.6]},
 {name:'violet',A:[1,.42,.26],B:[.6,.36,.9],L:[.95,.5,.62]},
 {name:'peach',A:[1,.66,.42],B:[.85,.62,.62],L:[1,.75,.6]},
 {name:'blood orange',A:[.95,.25,.08],B:[.7,.22,.34],L:[.95,.38,.22]}];
const GOLD=[1,.78,.5];
const hash=n=>{n=Math.imul(n^0x9e3779b9,0x85ebca6b);n^=n>>>13;n=Math.imul(n,0xc2b2ae35);return((n^(n>>>16))>>>0)/4294967296};
const sst=(a,b,x)=>{const t=Math.min(1,Math.max(0,(x-a)/(b-a)));return t*t*(3-2*t)};
const mix3=(o,a,b,t)=>{o[0]=a[0]+(b[0]-a[0])*t;o[1]=a[1]+(b[1]-a[1])*t;o[2]=a[2]+(b[2]-a[2])*t;return o};

let C=null,T=null,rain=null,splash=null,bolt=null,time=0,boltT=8,boltLife=0,gustT=0,lastClock=null;
const W={cloud:.08,rain:0,fog:0,storm:0,wind:{x:2,z:1,speed:2},sinceRain:1e9,day:0,sunsetName:'golden',glow:0,elev:1};
const tmp=[0,0,0],tA=[0,0,0],tB=[0,0,0],tL=[0,0,0];

function rainCount(){const q=C.G.quality|0;return[2600,5200,9000,11000][q]||5200}
function splashCount(){const q=C.G.quality|0;return[0,120,240,320][q]||120}

// ---------- rain streaks: thin camera-facing quads; the vertex shader drops and wraps them in a box around the
// camera (wrapped in world space, so the rain stays put while you move through it) ----------
function makeRain(N){
 const corner=new Float32Array(N*8),seed=new Float32Array(N*16),pos=new Float32Array(N*12),idx=new Uint32Array(N*6);
 let s=12345;const R=()=>(s=(Math.imul(s,1664525)+1013904223)>>>0)/4294967296;
 for(let i=0;i<N;i++){const a=R(),b=R(),c=R(),d=R();
  for(let k=0;k<4;k++){corner[(i*4+k)*2]=k===1||k===2?1:0;corner[(i*4+k)*2+1]=k>=2?1:0;seed.set([a,b,c,d],(i*4+k)*4)}
  const o=i*4;idx.set([o,o+1,o+2,o,o+2,o+3],i*6)}
 const g=new T.BufferGeometry();g.setAttribute('position',new T.BufferAttribute(pos,3));g.setAttribute('corner',new T.BufferAttribute(corner,2));g.setAttribute('seed',new T.BufferAttribute(seed,4));g.setIndex(new T.BufferAttribute(idx,1));
 const u={time:{value:0},rain:{value:0},box:{value:new T.Vector3(46,26,46)},wind:{value:new T.Vector3(2,0,1)},drift:{value:new T.Vector3()},night:{value:0},flash:{value:0},tint:{value:new T.Color(.72,.78,.86)}};
 const m=new T.ShaderMaterial({uniforms:u,transparent:true,depthWrite:false,fog:false,side:T.DoubleSide,
  vertexShader:`uniform float time,rain;uniform vec3 box,wind,drift;attribute vec2 corner;attribute vec4 seed;varying vec2 vUv;varying float vA;
void main(){float speed=16.+seed.w*8.;vec3 c=seed.xyz*box;
 c.xz=mod(c.xz+drift.xz-cameraPosition.xz,box.xz)-box.xz*.5;
 c.y=mod(c.y-time*speed-cameraPosition.y,box.y)-box.y*.35;
 vec3 fall=normalize(vec3(wind.x,-speed,wind.z));
 vec3 wp=cameraPosition+c;
 vec3 toCam=normalize(cameraPosition-wp);vec3 side=normalize(cross(fall,toCam));
 float len=(.55+seed.w*.45)*(.8+rain*.55),wid=.013+.01*seed.z*seed.z;
 wp+=fall*(corner.y-.5)*len+side*(corner.x-.5)*wid*2.;
 float d=length(c);
 vA=step(seed.w,rain)*clamp(1.-d/(box.x*.55),0.,1.)*clamp(d*.6,0.,1.);
 vUv=corner;gl_Position=projectionMatrix*viewMatrix*vec4(wp,1.);}`,
  fragmentShader:`uniform float night,flash;uniform vec3 tint;varying vec2 vUv;varying float vA;
void main(){float edge=1.-abs(vUv.x-.5)*2.;float tail=smoothstep(0.,.45,vUv.y)*smoothstep(1.,.7,vUv.y);
 vec3 col=tint*mix(1.,.38,night)+vec3(.8,.85,1.)*flash+vec3(.12)*edge*edge*(1.-night*.7);gl_FragColor=vec4(col,(.42+.3*flash)*edge*tail*vA);
 #include <tonemapping_fragment>
 #include <encodings_fragment>
}`});
 const mesh=new T.Mesh(g,m);mesh.frustumCulled=false;mesh.renderOrder=20;mesh.visible=false;return{mesh,u,N};
}

// ---------- splashes: little rings that open on the ground around you ----------
function makeSplash(N){
 const corner=new Float32Array(N*16),crown=new Float32Array(N*8),center=new Float32Array(N*24),born=new Float32Array(N*8).fill(-99),pos=new Float32Array(N*24),idx=new Uint32Array(N*12);
 for(let i=0;i<N;i++){for(let k=0;k<8;k++){const q=k&3;corner[(i*8+k)*2]=q===1||q===2?1:0;corner[(i*8+k)*2+1]=q>=2?1:0;crown[i*8+k]=k>>2}for(let h=0;h<2;h++){const o=i*8+h*4;idx.set([o,o+1,o+2,o,o+2,o+3],i*12+h*6)}}
 const g=new T.BufferGeometry();g.setAttribute('position',new T.BufferAttribute(pos,3));g.setAttribute('corner',new T.BufferAttribute(corner,2));g.setAttribute('crown',new T.BufferAttribute(crown,1));
 const cA=new T.BufferAttribute(center,3),bA=new T.BufferAttribute(born,1);cA.setUsage(T.DynamicDrawUsage);bA.setUsage(T.DynamicDrawUsage);g.setAttribute('center',cA);g.setAttribute('born',bA);g.setIndex(new T.BufferAttribute(idx,1));
 const u={time:{value:0},night:{value:0},life:{value:.42}};
 const m=new T.ShaderMaterial({uniforms:u,transparent:true,depthWrite:false,fog:false,side:T.DoubleSide,polygonOffset:true,polygonOffsetFactor:-2,polygonOffsetUnits:-2,
  vertexShader:`uniform float time,life;attribute vec2 corner;attribute float crown;attribute vec3 center;attribute float born;varying vec2 vUv;varying float vAge,vCrown;
void main(){float age=(time-born)/life;vAge=age;vCrown=crown;float t=clamp(age,0.,1.),r=.06+.22*t;vec3 wp=center+vec3((corner.x-.5)*2.*r,0.,(corner.y-.5)*2.*r);
 if(crown>.5){vec3 side=normalize(vec3(viewMatrix[0][0],0.,viewMatrix[2][0]));wp=center+side*(corner.x-.5)*(.08+.2*t)+vec3(0.,corner.y*.2*(1.-.5*t),0.);}
 vUv=corner*2.-1.;gl_Position=projectionMatrix*viewMatrix*vec4(wp,1.);if(age<0.||age>1.)gl_Position=vec4(2.,2.,2.,1.);}`,
  fragmentShader:`uniform float night;varying vec2 vUv;varying float vAge,vCrown;
void main(){float a;
 if(vCrown>.5){float h=vUv.y*.5+.5,t=clamp(vAge,0.,1.);a=0.;
  for(int i=0;i<3;i++){float f=float(i)-1.,up=sin(t*3.14159)*(.85-.25*abs(f));a+=smoothstep(.2,.02,length(vec2(vUv.x-f*(.2+.65*t),(h-up)*1.6)));}
  a*=(1.-t)*.75;}
 else{float d=length(vUv);a=(smoothstep(.2,0.,abs(d-.78))+smoothstep(.35,0.,d)*(1.-vAge)*.6)*(1.-vAge)*.5;}
 gl_FragColor=vec4(vec3(.8,.85,.92)*mix(1.,.38,night),a);
 #include <tonemapping_fragment>
 #include <encodings_fragment>
}`});
 const mesh=new T.Mesh(g,m);mesh.frustumCulled=false;mesh.renderOrder=19;mesh.visible=false;
 return{mesh,u,N,center,born,cA,bA,next:0};
}

// ---------- lightning: a jagged, branching ribbon facing the camera, far out over the city ----------
function makeBolt(){
 const g=new T.BufferGeometry();const MAXV=600;g.setAttribute('position',new T.BufferAttribute(new Float32Array(MAXV*3),3));g.setIndex(new T.BufferAttribute(new Uint16Array(MAXV*2),1));
 const m=new T.MeshBasicMaterial({color:new T.Color(3,3.1,3.6),transparent:true,opacity:0,blending:T.AdditiveBlending,depthWrite:false,fog:false,side:T.DoubleSide,toneMapped:false});
 const mesh=new T.Mesh(g,m);mesh.frustumCulled=false;mesh.visible=false;mesh.renderOrder=-5;return{mesh,g,m};
}
function buildBolt(cam,dist){
 const ang=Math.random()*Math.PI*2,bx=cam.x+Math.sin(ang)*dist,bz=cam.z+Math.cos(ang)*dist,top=Math.min(420,180+dist*.35);
 const view=new T.Vector3(bx-cam.x,0,bz-cam.z).normalize(),right=new T.Vector3(view.z,0,-view.x);
 const pos=bolt.g.attributes.position.array,idx=bolt.g.index.array;let v=0,ix=0;
 const strand=(x,y,z,len,w,depth)=>{let px=x,py=y,pz=z;const steps=depth?7:16,dy=len/steps;
  for(let i=0;i<steps&&v<590;i++){const nx=px+(Math.random()-.5)*dy*.9,ny=py-dy*(.7+Math.random()*.6),nz=pz+(Math.random()-.5)*dy*.4;
   const ww=w*(1-i/steps*.6);
   const a=v;for(const [qx,qy,qz,s] of [[px,py,pz,-1],[px,py,pz,1],[nx,ny,nz,1],[nx,ny,nz,-1]]){pos[v*3]=qx+right.x*ww*s;pos[v*3+1]=qy;pos[v*3+2]=qz+right.z*ww*s;v++}
   idx.set([a,a+1,a+2,a,a+2,a+3],ix);ix+=6;
   if(!depth&&i>2&&i<12&&Math.random()<.28)strand(nx,ny,nz,len*(.25+Math.random()*.2),w*.5,1);
   px=nx;py=ny;pz=nz;if(py<cam.y-30)break}};
 strand(bx,cam.y+top,bz,top+20,1.1+dist*.0022,0);
 bolt.g.setDrawRange(0,ix);bolt.g.attributes.position.needsUpdate=true;bolt.g.index.needsUpdate=true;
}

function setLabel(){const el=C.$&&C.$('#weather');if(!el)return;const k=KINDS[C.WX.mode];if(!k||!k.label){el.style.display='none'}else{el.style.display='block';el.textContent=k.label}}
function pick(){
 const WX=C.WX,from=NEXT[WX.mode]||NEXT.clear,h=C.G.clock,morning=h>4.5&&h<9.5;let r=Math.random(),to='clear';
 for(const [k,p] of from){if((r-=p)<=0){to=k;break}}
 if(to==='fog'&&!morning)to='cloudy';
 WX.next=70+Math.random()*110;
 if(to===WX.mode)return;
 WX.mode=to;setLabel();if(C.toast&&C.G.state==='play'&&KINDS[to].msg)C.toast(KINDS[to].msg,2200);
}

const API={
 kinds:Object.keys(KINDS),
 init(ctx){
  C=ctx;T=ctx.T;const WX=C.WX;
  if(!KINDS[WX.mode])WX.mode='clear';
  const k=KINDS[WX.mode];W.cloud=WX.cloud??k.cloud;W.fog=k.fog;W.storm=k.storm;W.rain=WX.rain||0;W.day=WX.day|0;
  rain=makeRain(rainCount());C.scene.add(rain.mesh);
  const sn=splashCount();if(sn){splash=makeSplash(sn);C.scene.add(splash.mesh)}
  bolt=makeBolt();C.scene.add(bolt.mesh);
  API.publish();setLabel();
 },
 // dev / phone: force a weather type and hold it
 set(mode){if(!KINDS[mode])return false;C.WX.mode=mode;C.WX.next=1e9;setLabel();return true},
 publish(){const WX=C.WX;WX.cloud=W.cloud;WX.fog=W.fog;WX.storm=W.storm;WX.rain=W.rain;WX.day=W.day;WX.wind=W.wind;WX.sunset=W.sunsetName},
 update(dt){
  if(!C)return;const WX=C.WX,G=C.G;time+=dt;WX.t=(WX.t||0)+dt;WX.next-=dt;
  if(WX.next<=0)pick();
  const k=KINDS[WX.mode]||KINDS.clear;
  // clouds lead, rain follows once the sky is mostly covered; things clear a bit faster than they build
  const bc=1-Math.exp(-dt/(k.cloud>W.cloud?16:22));W.cloud+=(k.cloud-W.cloud)*bc;
  const rainT=k.rain*sst(.55,.85,W.cloud);W.rain+=(rainT-W.rain)*(1-Math.exp(-dt/(rainT>W.rain?9:6)));
  W.fog+=(k.fog-W.fog)*(1-Math.exp(-dt/14));W.storm+=(k.storm*sst(.8,.95,W.cloud)-W.storm)*(1-Math.exp(-dt/10));
  if(W.rain>.08)W.sinceRain=0;else W.sinceRain+=dt;
  // a new day (for the sunset palette)
  if(lastClock!=null&&G.clock<lastClock-12)W.day++;lastClock=G.clock;
  // gusty wind: slowly turning, stronger and gustier in storms
  gustT+=dt;const base=1.5+W.cloud*1.5+W.storm*6,gust=.65+.35*Math.sin(gustT*.7)*Math.sin(gustT*1.9+1.3)+.25*W.storm*Math.max(0,Math.sin(gustT*.43));
  const wa=.6+Math.sin(time*.013)*.8;W.wind.speed=base*gust;W.wind.x=Math.cos(wa)*W.wind.speed;W.wind.z=Math.sin(wa)*W.wind.speed;
  API.publish();
  const inside=!!(C.pl&&C.pl.inside),shown=inside?0:W.rain,night=C.SK.night||0;
  if(rain){rain.mesh.visible=shown>.02;rain.u.time.value=time;rain.u.rain.value=Math.min(1,shown*1.08);rain.u.wind.value.set(W.wind.x,0,W.wind.z);const dr=rain.u.drift.value;dr.x=(dr.x+W.wind.x*dt)%4600;dr.z=(dr.z+W.wind.z*dt)%4600;rain.u.night.value=night;rain.u.flash.value=G.lightning||0}
  if(splash){splash.mesh.visible=shown>.05;splash.u.time.value=time;splash.u.night.value=night;
   if(shown>.05){const cam=C.camera.position,n=Math.ceil(splash.N*shown*dt/.42*1.2);let changed=false;
    for(let j=0;j<n;j++){const i=splash.next;splash.next=(splash.next+1)%splash.N;if(time-splash.born[i*8]<.42)continue;
     const a=Math.random()*Math.PI*2,r=2+Math.sqrt(Math.random())*20,x=cam.x+Math.sin(a)*r,z=cam.z+Math.cos(a)*r,y=C.heightAt(x,z);
     if(y<C.WL+.05)continue;const b=time+Math.random()*.1;for(let q=0;q<8;q++){splash.center.set([x,y+.05,z],(i*8+q)*3);splash.born[i*8+q]=b}changed=true}
    if(changed){splash.cA.needsUpdate=true;splash.bA.needsUpdate=true}}}
  // lightning: storms strike every few seconds; thunder comes later (and quieter) the farther away it hits
  boltT-=dt;
  if(W.storm>.55&&!inside&&boltT<=0){boltT=3.5+Math.random()*9*(1.3-W.storm);const dist=220+Math.random()*900;buildBolt(C.camera.position,dist);
   boltLife=.32;G.lightning=Math.max(G.lightning||0,1-dist/1600);bolt.m.opacity=1;bolt.mesh.visible=true;
   const delay=dist/343*1000,vol=Math.max(.25,1-dist/1300);setTimeout(()=>{try{C.audio.thunder(vol)}catch(e){}},delay)}
  else if(W.storm>.55&&inside&&boltT<=0){boltT=6+Math.random()*10;setTimeout(()=>{try{C.audio.thunder(.3)}catch(e){}},800+Math.random()*2000)}
  if(boltLife>0){boltLife-=dt;bolt.m.opacity=boltLife>0?(Math.random()<.25?.25:1)*Math.min(1,boltLife/.12):0;if(boltLife<=0)bolt.mesh.visible=false}
  try{C.audio.rain&&C.audio.rain(inside?shown*.2:W.rain*(C.pl&&C.pl.car?.55:1))}catch(e){}
 },
 // sunset phase helpers (shared by sky() and clockRate())
 _phases(el){return{golden:sst(.34,.08,el)*sst(-.04,.06,el),sunset:Math.exp(-(((el-.005)/.075)**2)),after:sst(.02,-.03,el)*sst(-.2,-.08,el)}},
 // slow the clock while the sun is near the horizon so sunrises and sunsets last longer
 clockRate(){const e=W.elev||0;return W.evening?1-.7*Math.exp(-((e/.22)**2)):1-.45*Math.exp(-((e/.13)**2))}, // GOLDEN_HOUR_V1: a longer evening
 // called at the end of skyUpdate(): tint sky/sun/fog for clouds, rain, fog and the day's sunset
 sky(o){
  if(!C)return;const{SK,skyU,sun,hemi,fog,renderer}=o,el=SK.sunDir.y;W.elev=el;W.evening=SK.clock>=12;
  const evening=SK.clock>=12,key=W.day*2+(evening?1:0),P=PALETTES[Math.floor(hash(key*7+3)*PALETTES.length)];
  let k=.65+.7*hash(key*13+5);const fresh=W.sinceRain<160&&W.cloud<.7;if(fresh)k*=1.4;
  W.sunsetName=P.name;
  const ph=API._phases(el),cover=W.cloud,day=SK.day;
  const glow=k*(ph.golden*.32+ph.sunset*1.05+ph.after*.75)*(1-cover*.72);W.glow=glow;
  if(skyU.golden)skyU.golden.value*=1-sst(.3,.9,cover)*.9; // GOLDEN_HOUR_V1: overcast hides the sun
  mix3(tA,P.A,P.B,ph.after*.55);mix3(tB,P.B,P.B,0);mix3(tL,GOLD,P.L,Math.min(1,ph.sunset+ph.after));
  if(skyU.duskA){skyU.duskA.value.setRGB(tA[0],tA[1],tA[2]);skyU.duskB.value.setRGB(tB[0],tB[1],tB[2]);skyU.cloudLit.value.setRGB(tL[0],tL[1],tL[2]);
   skyU.glow.value=glow;skyU.cover.value=cover;skyU.storm.value=W.storm}
  // horizon / zenith: the day's sunset colour, then grey under cloud (warm city glow under clouds at night)
  const tw=Math.min(1,ph.sunset+ph.after*.6)*Math.min(1.4,k),clear=1-cover*.7;
  SK.hor.lerp(new T.Color(tA[0],tA[1],tA[2]),Math.min(.9,tw*.8*clear));
  // deeper zenith so the glow stands out: blue at sunset, the day's second colour in the afterglow
  const zen=new T.Color(.1,.15,.38).lerp(new T.Color(tB[0]*.42,tB[1]*.3,tB[2]*.55),.25+ph.after*.5);
  SK.top.lerp(zen,Math.min(.8,(ph.sunset*.55+ph.after*.75)*Math.min(1.2,k)*clear));
  if(skyU.cirrus)skyU.cirrus.value=.08+.42*hash(key*29+11); // each sunset gets its own spread of high cloud
  const greyD=new T.Color(.5,.53,.57).multiplyScalar(.35+.65*day),greyN=new T.Color(.075,.065,.06);
  const grey=greyN.lerp(greyD,day);
  SK.hor.lerp(grey,cover*.78);SK.top.lerp(grey.clone().multiplyScalar(.82),cover*.86);
  if(W.storm>0){SK.hor.multiplyScalar(1-.3*W.storm);SK.top.multiplyScalar(1-.4*W.storm)}
  // fog and rain pull the fog in
  const fogC=new T.Color(.62,.66,.7).multiplyScalar(.2+.8*day);
  fog.color.copy(SK.hor).lerp(fogC,W.fog*.7);
  fog.near*=1-.85*W.fog-.3*W.rain;fog.far*=Math.max(.14,(1-.82*W.fog)*(1-.5*W.rain));
  // light: golden in golden hour, dim and flat under clouds
  const gt=ph.golden*.55*k;sun.color.lerp(new T.Color(tL[0],tL[1],tL[2]),Math.min(.6,gt+ph.sunset*.35*k));
  sun.intensity*=1-.82*cover-.1*W.storm;
  hemi.intensity*=1-.22*cover;hemi.color.lerp(new T.Color(.78,.82,.88),cover*.6);
  renderer.toneMappingExposure*=1+.2*cover*day;
 },
 state:W};
window.VCWeather=API;
})();
