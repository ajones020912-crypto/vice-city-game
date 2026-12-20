// GRASS_V1: real 3D grass blades around the camera.
// The world is cut into 16 m cells. Each cell near the camera gets one instanced mesh of grass blades that is planted
// only where the ground is green (the same colours the terrain uses), and never on roads, pavements, plazas, water,
// runways, decks or inside buildings. City lawns and the downtown park get short mown grass on top of their lawn slabs.
// Blades sway in the wind on the GPU, shrink smoothly into the ground towards the edge of the grass radius, and how far
// and how thick the grass reaches depends on the Quality setting (Low has no blades, as before).
(function(root){
 'use strict';
 const CELL=16,MASK=16,STEP=CELL/MASK;            // 1 m placement mask per cell
 const MAX_DENSITY=20;                              // tufts (7 blades each) per m² built into each cell (Ultra draws all of them)
 const QUALITY=[null,{far:36,frac:.45},{far:58,frac:.75},{far:80,frac:1}];
 const clamp=(v,a,b)=>Math.min(b,Math.max(a,v));
 const smooth=(a,b,v)=>{const t=clamp((v-a)/(b-a),0,1);return t*t*(3-2*t)};
 function rng(seed){let s=seed>>>0;return()=>{s=(s+0x6D2B79F5)>>>0;let t=s;t=Math.imul(t^t>>>15,t|1);t^=t+Math.imul(t^t>>>7,t|61);return((t^t>>>14)>>>0)/4294967296}}
 function hash(x,z){let h=Math.imul(x|0,73856093)^Math.imul(z|0,19349663);h=Math.imul(h^(h>>>13),1274126177);return(h^(h>>>16))>>>0}
 function vnoise(x,z){const ix=Math.floor(x),iz=Math.floor(z),fx=x-ix,fz=z-iz,sx=fx*fx*(3-2*fx),sz=fz*fz*(3-2*fz),h=(a,b)=>hash(a,b)/4294967296;
  return(h(ix,iz)*(1-sx)+h(ix+1,iz)*sx)*(1-sz)+(h(ix,iz+1)*(1-sx)+h(ix+1,iz+1)*sx)*sz}

 // ---------- what has been built on the ground (recorded while the world is baked) ----------
 const RECT=32,rects=new Map(),waters=[];
 function addRect(r){for(let gx=Math.floor(r.x0/RECT);gx<=Math.floor(r.x1/RECT);gx++)for(let gz=Math.floor(r.z0/RECT);gz<=Math.floor(r.z1/RECT);gz++){const k=gx*65536+gz;let a=rects.get(k);if(!a)rects.set(k,a=[]);a.push(r)}}
 // A flat, green slab is a lawn (grass grows on top of it); anything else that reaches the ground clears the grass.
 function recordBake(kind,x,z,ry,hx,hz,bottom,top,col){
  if(hx*hz*4<.6)return;
  const c=Math.abs(Math.cos(ry)),s=Math.abs(Math.sin(ry)),ex=c*hx+s*hz,ez=s*hx+c*hz;
  const lawn=kind==='box'&&top-bottom<=.22&&hx*hz*4>12&&col&&col[1]>col[0]*1.25&&col[1]>col[2]*1.3;
  addRect({x0:x-ex,z0:z-ez,x1:x+ex,z1:z+ez,cx:x,cz:z,c:Math.cos(ry),s:Math.sin(ry),hx,hz,top,lawn,col:lawn?col.slice(0,3):null});
 }
 function surfaceAt(x,z){
  // highest lawn and highest other ground-level object covering this point
  const a=rects.get(Math.floor(x/RECT)*65536+Math.floor(z/RECT));if(!a)return null;let lawn=null,block=-1e9;
  for(const r of a){if(x<r.x0||x>r.x1||z<r.z0||z>r.z1)continue;const dx=x-r.cx,dz=z-r.cz,u=dx*r.c-dz*r.s,v=dx*r.s+dz*r.c;
   if(Math.abs(u)>r.hx+.15||Math.abs(v)>r.hz+.15)continue;
   if(r.lawn){if(Math.abs(u)<r.hx-.25&&Math.abs(v)<r.hz-.25&&(!lawn||r.top>lawn.top))lawn=r}else block=Math.max(block,r.top)}
  if(lawn&&lawn.top>block+.005)return{lawn};
  return block>-1e9?{block:true}:null;
 }
 function addWater(poly){let x0=1e9,z0=1e9,x1=-1e9,z1=-1e9;for(const [x,z] of poly){x0=Math.min(x0,x);x1=Math.max(x1,x);z0=Math.min(z0,z);z1=Math.max(z1,z)}waters.push({poly,x0:x0-1,z0:z0-1,x1:x1+1,z1:z1+1})}
 function inPoly(p,x,z){let inside=false;for(let i=0,j=p.length-1;i<p.length;j=i++){const a=p[i],b=p[j];if((a[1]>z)!==(b[1]>z)&&x<(b[0]-a[0])*(z-a[1])/(b[1]-a[1])+a[0])inside=!inside}return inside}

 // ---------- the blade ----------
 // GRASS_V2: tufts of 7 curved blades (9 vertices, 4 segments each), rounded shading across each blade, per-blade
 // colour, and blades that bend away from the player and the player's vehicle (uPush0 / uPush1: xyz, radius).
 const VS_HEAD=`
attribute vec3 aRoot;attribute vec4 aShape;attribute vec3 aCol;attribute vec4 aTuft;
uniform float uTime,uFar,uWind;uniform vec3 uCam;uniform vec4 uPush0,uPush1;
varying float vGrassT,vAcross;
vec3 grassPush(vec3 base,vec4 p,float bend,float h,inout float drop){
 vec2 d=base.xz-p.xz;float dist=length(d);
 float k=(1.-smoothstep(p.w*.35,p.w,dist))*(1.-step(2.5,abs(base.y-p.y)))*step(.01,p.w);
 drop+=k;return vec3(d/max(dist,.001),0.).xzy*k*bend*h*1.15;
}
`;
 const VS_SHAPE=`
float gT=position.y;vGrassT=gT;vAcross=position.x;
float gFade=1.-smoothstep(uFar*.55,uFar,distance(aRoot.xz,uCam.xz));
float gH=aShape.y*gFade*aTuft.w;
float gA=aShape.x+aTuft.z,gc=cos(gA),gs=sin(gA);
float gRc=cos(aShape.x),gRs=sin(aShape.x);
vec3 gBase=aRoot+vec3(aTuft.x*gRc-aTuft.y*gRs,0.,aTuft.x*gRs+aTuft.y*gRc)*aShape.z*11.*gFade;
vec3 gSide=vec3(gc,0.,gs),gFwd=vec3(-gs,0.,gc);
float gGust=sin(uTime*.55+aRoot.x*.045+aRoot.z*.03)*.5+.5;
float gWave=sin(uTime*1.7+aRoot.x*.23+aRoot.z*.17)*.6+sin(uTime*3.1+aRoot.x*.61-aRoot.z*.43+aShape.w*6.283+aTuft.z)*.4;
float gBend=gT*gT;
vec3 gWindDir=normalize(vec3(.82,0.,.57));
float gDrop=0.;
vec3 gPush=grassPush(gBase,uPush0,gBend,gH,gDrop)+grassPush(gBase,uPush1,gBend,gH,gDrop);
gDrop=min(gDrop,1.);
float gFarW=1.+1.6*smoothstep(uFar*.25,uFar*.85,distance(aRoot.xz,uCam.xz));
vec3 gPos=gBase+gSide*position.x*aShape.z*gFarW+vec3(0.,gT*gH,0.)
 +gFwd*gBend*gH*(.18+fract(aShape.w+aTuft.z*.37)*.45)
 +gWindDir*gBend*gH*uWind*(.08+gGust*.22+gWave*.12)*(1.-gDrop)
 +gPush;
gPos.y-=gBend*gH*(.12*(aShape.w+gGust*uWind)+.5*gDrop);
vec3 objectNormal=normalize(vec3(0.,1.,0.)+gFwd*(.2+gT*.25)+gSide*position.x*1.1);
`;
 function makeMaterial(T){
  const m=new T.MeshStandardMaterial({vertexColors:true,side:T.DoubleSide,roughness:.62,metalness:0,envMapIntensity:.3});
  const u={uTime:{value:0},uFar:{value:46},uWind:{value:1},uCam:{value:new T.Vector3()},uPush0:{value:new T.Vector4()},uPush1:{value:new T.Vector4()}};
  m.userData.grassUniforms=u;
  m.onBeforeCompile=sh=>{Object.assign(sh.uniforms,u);
   sh.vertexShader=VS_HEAD+sh.vertexShader
    .replace('#include <color_vertex>','')
    .replace('#include <beginnormal_vertex>',VS_SHAPE+'\nvColor=mix(aCol*.34,aCol,smoothstep(0.,.8,gT))*(.9+.2*fract(aTuft.z*1.7+aShape.w));')
    .replace('#include <begin_vertex>','vec3 transformed=gPos;');
   sh.fragmentShader='varying float vGrassT,vAcross;\n'+sh.fragmentShader
    // rounded blade: edges a little darker, a faint lighter midrib
    .replace('#include <color_fragment>','#include <color_fragment>\nfloat gEdge=abs(vAcross)*2.;diffuseColor.rgb*=.8+.2*(1.-gEdge*gEdge)+.06*(1.-smoothstep(0.,.18,gEdge));')
    // both faces are lit like the top of the blade (no black back faces)
    .replace('#include <normal_fragment_begin>','float faceDirection=1.;vec3 normal=normalize(vNormal);vec3 geometryNormal=normal;')
    // light coming through the blades near the tips
    .replace('#include <emissivemap_fragment>','#include <emissivemap_fragment>\ntotalEmissiveRadiance+=diffuseColor.rgb*smoothstep(.4,1.,vGrassT)*.09;');
  };
  m.customProgramCacheKey=()=>'vice-city-grass-v4';
  return m;
 }
 function bladeGeometry(T){
  // A tuft of 7 blades. Each blade: 9 vertices, 7 triangles; x across the blade, y = height fraction 0..1.
  // aTuft per vertex: the blade's offset inside the tuft (in blade widths x 11), its turn and its height scale.
  const W=[.5,.48,.42,.3],B=[];for(let k=0;k<4;k++)B.push(-W[k],k/4,W[k],k/4);B.push(0,1);
  const BI=[];for(let k=0;k<3;k++){const a=k*2;BI.push(a,a+1,a+2,a+2,a+1,a+3)}BI.push(6,7,8);
  const tuft=[[0,0,0,1],[.55,.2,1.9,.82],[-.45,.4,3.6,.9],[.15,-.55,4.9,.7],[-.35,-.3,1.1,.62],[.4,-.35,2.7,.76],[-.1,.6,5.6,.86]];
  return tuftGeometry(T,B,BI,9,tuft);
 }
 // GRASS_V4: the far tuft, used beyond 30% of the grass radius: 4 blades of 5 vertices (a quarter of the vertices).
 function farBladeGeometry(T){
  const B=[-.5,0,.5,0,-.38,.5,.38,.5,0,1],BI=[0,1,2,2,1,3,2,3,4];
  return tuftGeometry(T,B,BI,5,[[0,0,0,1],[.55,.2,1.9,.85],[-.45,.4,3.6,.9],[.15,-.55,4.9,.75]]);
 }
 function tuftGeometry(T,B,BI,NV,tuft){
  const P=[],A=[],I=[];
  tuft.forEach((t,k)=>{for(let v=0;v<NV;v++){P.push(B[v*2],B[v*2+1],0);A.push(...t)}for(const i of BI)I.push(k*NV+i)});
  const g=new T.BufferGeometry();g.setAttribute('position',new T.Float32BufferAttribute(P,3));g.setAttribute('aTuft',new T.Float32BufferAttribute(A,4));g.setIndex(I);return g;
 }

 function build(o){
  const {T,world,heightAt,queryCols,roads,groundCol,WL}=o;
  const mat=makeMaterial(T),blade=bladeGeometry(T),farBlade=farBladeGeometry(T),u=mat.userData.grassUniforms;
  const group=new T.Group();group.name='grass';world.add(group);
  const cells=new Map(),queue=[];let frame=0;
  const tmp=[0,0,0];
  const stats={cells:0,blades:0,drawn:0};

  let why='';
  function sample(x,z,cellRoads,cellWater){
   // returns null where no grass may grow, else {y,r,g,b,kind}; `why` says what stopped it (for testing)
   const s=surfaceAt(x,z);
   if(s&&s.block){why='object';return null}
   for(const r of cellRoads){const m=.35;if(r.o==='h'){if(x>r.a-m&&x<r.b+m&&Math.abs(z-r.c)<r.hw+m){why='road';return null}}else if(z>r.a-m&&z<r.b+m&&Math.abs(x-r.c)<r.hw+m){why='road';return null}}
   for(const w of cellWater)if(x>w.x0&&x<w.x1&&z>w.z0&&z<w.z1&&inPoly(w.poly,x,z)){why='river';return null}
   for(const c of queryCols(x,z,.5))if(x>c.x0-.35&&x<c.x1+.35&&z>c.z0-.35&&z<c.z1+.35){why='building '+(c.tag||'');return null}
   if(o.deckNear&&o.deckNear(x,z)){why='expressway';return null}
   if(s&&s.lawn){const c=s.lawn.col;return{y:s.lawn.top,r:c[0],g:c[1],b:c[2],kind:1}}
   if(o.paved&&o.paved(x,z)){why='paved';return null}
   const y=heightAt(x,z);if(y<WL+.18||y>24){why='water or peak';return null}
   groundCol(x,z,y,tmp);const r=tmp[0],g=tmp[1],b=tmp[2];
   if(!(g>r*1.12&&g>b*1.35&&g>.28)){why='not green';return null}               // sand, bare rock and sea stay bare
   const sw=o.swamp?o.swamp(x,z):0;
   return{y,r,g,b,kind:sw>.35?2:0};
  }

  function buildCell(cx,cz){
   const x0=cx*CELL,z0=cz*CELL,x1=x0+CELL,z1=z0+CELL,pad=2;
   const cellRoads=roads.filter(r=>r.o==='h'?(r.c+r.hw+pad>z0&&r.c-r.hw-pad<z1&&r.b+pad>x0&&r.a-pad<x1):(r.c+r.hw+pad>x0&&r.c-r.hw-pad<x1&&r.b+pad>z0&&r.a-pad<z1));
   const cellWater=waters.filter(w=>w.x1>x0&&w.x0<x1&&w.z1>z0&&w.z0<z1);
   const mask=new Array(MASK*MASK);let any=0;
   for(let j=0;j<MASK;j++)for(let i=0;i<MASK;i++){const v=sample(x0+(i+.5)*STEP,z0+(j+.5)*STEP,cellRoads,cellWater);mask[j*MASK+i]=v;if(v)any++}
   const cell={cx,cz,mesh:null,n:0,lastUsed:frame};
   if(!any)return cell;
   const rand=rng(hash(cx*7+13,cz*11+5)),N=Math.round(CELL*CELL*MAX_DENSITY);
   const R=new Float32Array(N*3),S=new Float32Array(N*4),C=new Float32Array(N*3);let n=0,ymin=1e9,ymax=-1e9;
   for(let k=0;k<N;k++){
    const lx=rand()*CELL,lz=rand()*CELL,m=mask[Math.min(MASK-1,(lz/STEP)|0)*MASK+Math.min(MASK-1,(lx/STEP)|0)];
    const r1=rand(),r2=rand(),r3=rand(),r4=rand(),r5=rand();
    if(!m)continue;
    const x=x0+lx,z=z0+lz;
    // natural patchiness: thick clumps and thinner bits
    const patch=vnoise(x*.09,z*.09),clump=vnoise(x*.55+31,z*.55+17);
    const keep=m.kind===1?.99:clamp(.96+patch*.03+clump*.02,0,1);   // GRASS_V3: an unbroken carpet, only slightly patchy
    if(r1>keep)continue;
    const y=m.kind===1?m.y:heightAt(x,z);
    let h,w;
    if(m.kind===1){h=.12+r2*.12;w=.03+r3*.015}                              // mown lawn
    else if(m.kind===2){h=.45+r2*.65+patch*.3;w=.03+r3*.025}                 // tall sawgrass in the swamps
    else{h=(.2+r2*.3)*(.75+patch*.4+clump*.15);w=.045+r3*.035}               // wild grass
    // colour: the ground's own green, varied per blade, with some sun-dried tips
    const lift=m.kind===1?.98+r4*.32:.68+r4*.3,dry=m.kind===1?r5*.12:Math.max(0,r5-.55)*.9*(1-patch*.5);
    const cr=m.r*lift,cg=m.g*lift,cb=m.b*lift;
    R[n*3]=x;R[n*3+1]=y-.02;R[n*3+2]=z;
    S[n*4]=r3*6.2832;S[n*4+1]=h;S[n*4+2]=w;S[n*4+3]=r4;
    C[n*3]=cr+(cr*1.5+.08-cr)*dry;C[n*3+1]=cg+(cg*1.08-cg)*dry;C[n*3+2]=cb+(cb*.75-cb)*dry;
    ymin=Math.min(ymin,y);ymax=Math.max(ymax,y+h);n++;
   }
   if(!n)return cell;
   const aR=new T.InstancedBufferAttribute(R.subarray(0,n*3),3),aS=new T.InstancedBufferAttribute(S.subarray(0,n*4),4),aC=new T.InstancedBufferAttribute(C.subarray(0,n*3),3);
   const cy=(ymin+ymax)/2,sphere=new T.Sphere(new T.Vector3(x0+CELL/2,cy,z0+CELL/2),Math.hypot(CELL/2,CELL/2,(ymax-ymin)/2+1.2));
   const make=b=>{const g=new T.InstancedBufferGeometry();g.index=b.index;g.setAttribute('position',b.attributes.position);g.setAttribute('aTuft',b.attributes.aTuft);
    g.setAttribute('aRoot',aR);g.setAttribute('aShape',aS);g.setAttribute('aCol',aC);g.instanceCount=n;g.boundingSphere=sphere;return g};
   const g=make(blade);cell.gNear=g;cell.gFar=make(farBlade);
   const mesh=new T.Mesh(g,mat);mesh.receiveShadow=true;mesh.castShadow=false;mesh.matrixAutoUpdate=false;mesh.frustumCulled=true;
   group.add(mesh);cell.mesh=mesh;cell.n=n;stats.cells++;stats.blades+=n;
   return cell;
  }
  function dropCell(k,c){if(c.mesh){group.remove(c.mesh);c.gNear.dispose();c.gFar.dispose();stats.cells--;stats.blades-=c.n}cells.delete(k)}

  let lastQ=-1;
  function update(camera,time,quality,hidden,wind=1,push0=null,push1=null){
   frame++;const q=QUALITY[quality]||null;
   group.visible=!!q&&!hidden;
   if(!q){if(lastQ!==quality){for(const [k,c] of cells)dropCell(k,c)}lastQ=quality;return}
   lastQ=quality;
   const p=camera.position;u.uTime.value=time;u.uFar.value=q.far;u.uWind.value=wind;u.uCam.value.copy(p);
   if(push0)u.uPush0.value.set(push0[0],push0[1],push0[2],push0[3]);else u.uPush0.value.set(0,0,0,0);
   if(push1)u.uPush1.value.set(push1[0],push1[1],push1[2],push1[3]);else u.uPush1.value.set(0,0,0,0);
   if(hidden)return;
   // fly-overs: no grass when the camera is far above the ground
   const above=p.y-heightAt(p.x,p.z);if(above>q.far*.9){group.visible=false;return}
   const ccx=Math.floor(p.x/CELL),ccz=Math.floor(p.z/CELL),rc=Math.ceil(q.far/CELL);
   queue.length=0;let drawn=0;
   for(let dz=-rc;dz<=rc;dz++)for(let dx=-rc;dx<=rc;dx++){const cx=ccx+dx,cz=ccz+dz;
    const ex=Math.max(0,Math.abs(p.x-(cx+.5)*CELL)-CELL/2),ez=Math.max(0,Math.abs(p.z-(cz+.5)*CELL)-CELL/2),d=Math.hypot(ex,ez);
    if(d>q.far)continue;
    const k=cx*65536+cz,c=cells.get(k);
    if(!c){queue.push([d,cx,cz]);continue}
    c.lastUsed=frame;
    if(c.mesh){// thinner further out, where blades are shrinking into the ground anyway
     const lod=q.frac*(1-.72*smooth(q.far*.2,q.far,d)),g=d<q.far*.3?c.gNear:c.gFar;
     if(c.mesh.geometry!==g)c.mesh.geometry=g;g.instanceCount=Math.max(1,Math.round(c.n*lod));c.mesh.visible=true;drawn+=g.instanceCount}}
   stats.drawn=drawn;
   // build the nearest missing cells, a couple per frame so there is no hitch
   queue.sort((a,b)=>a[0]-b[0]);
   const t0=performance.now();
   for(let i=0;i<queue.length&&(i<1||performance.now()-t0<3.5);i++){const [,cx,cz]=queue[i];const c=buildCell(cx,cz);c.lastUsed=frame;cells.set(cx*65536+cz,c)}
   // forget cells that have been out of range for a while
   if(frame%60===0)for(const [k,c] of cells){if(frame-c.lastUsed>240)dropCell(k,c);else if(c.mesh&&c.lastUsed!==frame)c.mesh.visible=false}
   else for(const c of cells.values())if(c.mesh&&c.lastUsed!==frame)c.mesh.visible=false;
  }
  // Unity export (tools/unity-export/run-grass.js): for each 16 m cell, a 4 x 4 grid of 4 m texels saying what grows there.
  // A texel only counts as grass when its centre and two opposite corners all are (so it never spills onto a kerb).
  // code: 0 none, 1 wild grass, 2 swamp sawgrass, 3+k lawn whose top is k cm above heightAt; tint: palette index.
  const PAL={r:[.15,.55],g:[.3,.75],b:[.1,.4]};
  function palIndex(r,g,b){const q=(v,[a,c],n)=>clamp(Math.round((v-a)/(c-a)*(n-1)),0,n-1);return q(r,PAL.r,8)*32+q(g,PAL.g,8)*4+q(b,PAL.b,4)}
  function palette(){const out=[];for(let i=0;i<256;i++){const ri=i>>5,gi=(i>>2)&7,bi=i&3;out.push(PAL.r[0]+(PAL.r[1]-PAL.r[0])*ri/7,PAL.g[0]+(PAL.g[1]-PAL.g[0])*gi/7,PAL.b[0]+(PAL.b[1]-PAL.b[0])*bi/3)}return out}
  function bakeCells(cx0,cz0,cx1,cz1){
   const out=[];
   for(let cz=cz0;cz<cz1;cz++)for(let cx=cx0;cx<cx1;cx++){
    const x0=cx*CELL,z0=cz*CELL,x1=x0+CELL,z1=z0+CELL,pad=3;
    let land=false;for(const [u,v] of[[.5,.5],[0,0],[1,0],[0,1],[1,1],[.5,0],[0,.5],[1,.5],[.5,1]])if(heightAt(x0+u*CELL,z0+v*CELL)>WL+.1){land=true;break}
    if(!land&&!surfaceAt(x0+8,z0+8))continue;
    const cellRoads=roads.filter(r=>r.o==='h'?(r.c+r.hw+pad>z0&&r.c-r.hw-pad<z1&&r.b+pad>x0&&r.a-pad<x1):(r.c+r.hw+pad>x0&&r.c-r.hw-pad<x1&&r.b+pad>z0&&r.a-pad<z1));
    const cellWater=waters.filter(w=>w.x1>x0&&w.x0<x1&&w.z1>z0&&w.z0<z1);
    const code=new Array(16).fill(0),tint=new Array(16).fill(0);let any=false;
    for(let j=0;j<4;j++)for(let i=0;i<4;i++){const x=x0+i*4+2,z=z0+j*4+2;
     const c=sample(x,z,cellRoads,cellWater);if(!c)continue;
     if(!sample(x-1.5,z-1.5,cellRoads,cellWater)||!sample(x+1.5,z+1.5,cellRoads,cellWater))continue;
     code[j*4+i]=c.kind===1?3+clamp(Math.round((c.y-heightAt(x,z))*100),0,250):c.kind===2?2:1;
     tint[j*4+i]=palIndex(c.r,c.g,c.b);any=true}
    if(any)out.push([cx,cz,code,tint]);
   }
   return out;
  }
  function probe(x,z){const cr=roads.filter(r=>r.o==='h'?(Math.abs(r.c-z)<r.hw+3&&x>r.a-3&&x<r.b+3):(Math.abs(r.c-x)<r.hw+3&&z>r.a-3&&z<r.b+3));why='';const v=sample(x,z,cr,waters);return v||why}
  return{update,stats,group,probe,bakeCells,palette,clear(){for(const [k,c] of cells)dropCell(k,c)}};
 }
 root.VCGrass={build,recordBake,addWater,surfaceAt};
})(window);
