// REFLECTIONS_V1: the city reflected in the sea, the canals and wet streets.
//
// One planar reflection: every second frame (every third on Medium) the scene is drawn again, at reduced
// resolution, from a camera mirrored under the street level (y = 0). Streets sit at y = 0 and the sea a few
// centimetres lower, so the one picture serves both:
//   - water (sea, bay, lakes, canals) shows buildings, palms, cars and the sky instead of only a sky gradient,
//     rippled by the waves;
//   - roads and intersections reflect the city through their normal PBR lighting (the picture replaces the sky
//     probe in the specular term, so Fresnel and roughness still decide how much shows). Dry asphalt barely shows it;
//     at night and when wet it reads as a sheen, and puddles become mirrors.
// Road wetness (WX.wet, 0..1) rises while it rains (WX.rain) and dries over about a minute and a half after.
// Wet roads get darker, glossier and grow puddles. PUDDLE_MASK_V1 decides where: along the gutters and in the wheel
// ruts, hardly at all on the crown of the road, and only here and there on sidewalks.
// Low quality keeps the old look (sky-only water, no extra pass). Surfaces far off the street level, such as the
// elevated expressways, fade back to the sky probe because a mirror at y = 0 would be wrong for them.
(function(){
 'use strict';
 const PLANE_Y=0;                 // mirror height: street level
 const SCALE=[0,.3,.42,.55];      // reflection resolution per quality (Low, Medium, High, Ultra)
 const FAR=[0,600,900,1400];      // reflection draw distance per quality
 const EVERY=[0,3,2,2];           // refresh every Nth frame: the picture is projected with the matrix it was drawn
                                  // with, so a frame-old picture still lines up; only its screen edges lag
 let T,renderer,scene,camera,G,WX,SK,hdrOK,heightAt,WL;
 let rt=null,cam=null,on=false,frame=0,visT=0,visible=true,ready=false;
 const U={reflTex:{value:null},reflMat:{value:null},reflOn:{value:0},reflY:{value:PLANE_Y},wet:{value:0},rTime:{value:0}};
 let o_sky=null;
 const hide=new Set();            // objects never drawn into the reflection (water planes, rain)

 function init(o){
  ({T,renderer,scene,camera,G,WX,SK,hdrOK,heightAt,WL}=o);
  U.reflMat.value=new T.Matrix4();
  _fr=new T.Frustum();canals=o.canals||[];_v=new T.Vector3();_p=new T.Vector3();_t=new T.Vector3();_n=new T.Vector3(0,1,0);_m=new T.Matrix4();_plane=new T.Plane();_clip=new T.Vector4();_q=new T.Vector4();
  BIAS=new T.Matrix4().set(.5,0,0,.5, 0,.5,0,.5, 0,0,.5,.5, 0,0,0,1);
  cam=new T.PerspectiveCamera();cam.matrixAutoUpdate=true;
  for(const m of o.roadMats||[])patchRoad(m);
  for(const h of o.hide||[])if(h)hide.add(h);
  const grass=scene.getObjectByName('grass');if(grass)hide.add(grass);   // blades are too small to read at reflection resolution
  if(WX&&WX.wet==null)WX.wet=0;
  ready=true;
 }
 function ensureRT(){
  const w=Math.max(64,Math.round((renderer.domElement.width||innerWidth)*SCALE[G.quality])),h=Math.max(64,Math.round((renderer.domElement.height||innerHeight)*SCALE[G.quality]));
  if(rt&&rt.width===w&&rt.height===h)return;
  if(rt)rt.dispose();
  rt=new T.WebGLRenderTarget(w,h,{format:T.RGBAFormat,type:hdrOK?T.HalfFloatType:T.UnsignedByteType,minFilter:T.LinearMipmapLinearFilter,magFilter:T.LinearFilter,generateMipmaps:true,depthBuffer:true});
  rt.texture.name='VCReflection';
  U.reflTex.value=rt.texture;
 }

 // Is any water or wet/glossy street worth reflecting? Water: cast a few rays from the camera through the lower
 // part of the screen onto the water level and look for sea under them (checked twice a second).
 let canals=[],_fr,_v,_p,_t,_n,_m,_plane,_clip,_q,BIAS;
 function waterInView(){
  const cp=camera.position;
  for(let i=0;i<7;i++)for(let j=0;j<5;j++){
   _v.set(-1+i/3,-1+j*.3,.5).unproject(camera).sub(cp).normalize();
   if(_v.y>-.002)continue;
   const t=Math.min((cp.y-WL)/-_v.y,1500),x=cp.x+_v.x*t,z=cp.z+_v.z*t;
   if(WL-heightAt(x,z)>.05)return true;
  }
  // canals are meshes laid over land: any of them near and in view
  _fr.setFromProjectionMatrix(_m.multiplyMatrices(camera.projectionMatrix,camera.matrixWorldInverse));
  for(const c of canals){if(!c.geometry.boundingSphere)c.geometry.computeBoundingSphere();const bs=c.geometry.boundingSphere;if(cp.distanceTo(bs.center)-bs.radius<500&&_fr.intersectsObject(c))return true}
  return false;
 }

 // ---- per-frame: wetness + the mirrored render ----
 function update(dt){
  if(!ready)return;
  dt=Math.min(dt||0,.1);
  const rain=WX&&(WX.mode==='rain'||WX.mode==='storm'||WX.rain>.02)?(WX.rain||0):0;
  WX.wet=rain>WX.wet?WX.wet+(rain-WX.wet)*(1-Math.exp(-dt/8)):Math.max(0,WX.wet-dt/90);
  U.wet.value=WX.wet;U.rTime.value=G.time||0;
 }
 function render(){
  if(!ready)return;
  const q=G.quality|0,inside=G.pl&&G.pl.inside;
  if(q<1||inside||camera.position.y<PLANE_Y+.3){U.reflOn.value=0;on=false;return}
  visT-=1;if(visT<=0){visT=20;visible=waterInView()||WX.wet>.03||(SK.night||0)>.25||q>=3}
  if(!visible){U.reflOn.value=0;on=false;return}
  frame++;
  if(on&&frame%EVERY[q])return;
  ensureRT();
  // mirror the camera in the plane y = PLANE_Y (same construction as three.js' Reflector)
  camera.updateMatrixWorld();
  const cp=_p.setFromMatrixPosition(camera.matrixWorld);
  _m.extractRotation(camera.matrixWorld);
  _t.set(0,0,-1).applyMatrix4(_m).add(cp);
  cam.position.set(cp.x,2*PLANE_Y-cp.y,cp.z);
  cam.up.set(0,1,0).applyMatrix4(_m).reflect(_n);
  cam.lookAt(_t.x,2*PLANE_Y-_t.y,_t.z);
  cam.near=camera.near;cam.far=Math.min(camera.far,FAR[q]);
  cam.fov=camera.fov;cam.aspect=camera.aspect;cam.updateProjectionMatrix();cam.updateMatrixWorld();
  // texture matrix: world -> reflection UV (before the oblique clip changes the projection's depth row)
  U.reflMat.value.copy(BIAS).multiply(cam.projectionMatrix).multiply(cam.matrixWorldInverse);
  // oblique near plane: nothing under the street level is drawn into the mirror
  _plane.setFromNormalAndCoplanarPoint(_n,_t.set(cp.x,PLANE_Y+.04,cp.z)).applyMatrix4(cam.matrixWorldInverse);
  _clip.set(_plane.normal.x,_plane.normal.y,_plane.normal.z,_plane.constant);
  const e=cam.projectionMatrix.elements;
  _q.set((Math.sign(_clip.x)+e[8])/e[0],(Math.sign(_clip.y)+e[9])/e[5],-1,(1+e[10])/e[14]);
  _clip.multiplyScalar(2/_clip.dot(_q));
  e[2]=_clip.x;e[6]=_clip.y;e[10]=_clip.z+1;e[14]=_clip.w;
  // draw: no shadow-map refresh, no water, no rain; sky dome follows the mirrored camera; linear HDR output
  const hidden=[];for(const o of hide)if(o.visible){o.visible=false;hidden.push(o)}
  const sky=o_sky,skyPos=sky?sky.position.clone():null;if(sky)sky.position.copy(cam.position);
  const prevRT=renderer.getRenderTarget(),auto=renderer.shadowMap.autoUpdate,exp=renderer.toneMappingExposure,ac=renderer.autoClear;
  const cc=renderer.getClearColor(new T.Color()),ca=renderer.getClearAlpha();
  U.reflOn.value=0;U.reflTex.value=null;   // roads drawn inside the mirror don't sample the mirror (no feedback loop)
  renderer.shadowMap.autoUpdate=false;renderer.toneMappingExposure=-1;renderer.autoClear=true;
  renderer.setClearColor(scene.fog?scene.fog.color:0x88aacc,1);
  renderer.setRenderTarget(rt);renderer.render(scene,cam);
  renderer.setRenderTarget(prevRT);renderer.setClearColor(cc,ca);
  renderer.shadowMap.autoUpdate=auto;renderer.toneMappingExposure=exp;renderer.autoClear=ac;
  if(sky)sky.position.copy(skyPos);
  for(const o of hidden)o.visible=true;
  U.reflTex.value=rt.texture;U.reflOn.value=1;on=true;
 }

 // ---- roads: wetness, puddles and the planar reflection in the specular term ----
 const PUDDLE_GLSL=`
  float vcH(vec2 p){return fract(sin(dot(p,vec2(127.1,311.7)))*43758.5453);}
  float vcN(vec2 p){vec2 i=floor(p),f=fract(p);f=f*f*(3.-2.*f);return mix(mix(vcH(i),vcH(i+vec2(1.,0.)),f.x),mix(vcH(i+vec2(0.,1.)),vcH(i+1.),f.x),f.y);}
  float vcPuddle(vec2 p){return vcN(p*.11)*.6+vcN(p*.37+7.3)*.3+vcN(p*1.3)*.1;}
  // PUDDLE_MASK_V1: how readily water stands here, 0..1 (.5 leaves the noise alone). t runs 0..1 across the road and
  // a is the world coordinate in the same direction, so their screen derivatives give the road's width in metres.
  float vcRoadMask(float t,float a,vec2 p){
   float w=(abs(dFdx(a))+abs(dFdy(a)))/max(abs(dFdx(t))+abs(dFdy(t)),1e-7);
   float c=abs(t-.5)*w,edge=min(t,1.-t)*w;            // metres from the centre line and from the nearer kerb
   float gutter=(1.-smoothstep(.4,1.8,edge))*(.7+.5*vcN(p*.25+3.1));
   float rut=1.-smoothstep(.15,.55,abs(abs(mod(c,3.6)-1.8)-.85));   // two wheel tracks in every 3.6 m lane
   float base=mix(.05,.35,smoothstep(.3,2.5,c));      // the crown sheds water
   return clamp(max(max(base,rut*.75),gutter),0.,1.);
  }`;
 // which mask a surface gets, from userData.vcAcross: 'x' / 'y' is the uv axis running across a road
 const MASK={x:'vcRoadMask(vcUv.x,vcWP.x,vcWP.xz)',y:'vcRoadMask(vcUv.y,vcWP.z,vcWP.xz)',walk:'.2'};
 function patchRoad(m){
  if(!m||m.userData.vcRefl)return;m.userData.vcRefl=true;
  const prev=m.onBeforeCompile,axis=m.userData.vcAcross||'',mask=MASK[axis]||'.4';   // junctions and paint: even, patchy
  m.onBeforeCompile=function(sh,r){
   if(prev)prev.call(this,sh,r);
   Object.assign(sh.uniforms,U);
   sh.vertexShader=sh.vertexShader.replace('#include <common>','#include <common>\nvarying vec3 vcWP;varying vec2 vcUv;')
    .replace('#include <worldpos_vertex>','#include <worldpos_vertex>\nvcWP=(modelMatrix*vec4(transformed,1.)).xyz;vcUv=uv;');
   sh.fragmentShader=sh.fragmentShader.replace('#include <common>','#include <common>\nvarying vec3 vcWP;varying vec2 vcUv;uniform sampler2D reflTex;uniform mat4 reflMat;uniform float reflOn,reflY,wet,rTime;\n'+PUDDLE_GLSL)
    // wet asphalt is darker; puddles darker still
    .replace('#include <map_fragment>','#include <map_fragment>\n#define VC_MASK '+mask+'\nfloat vcPud=smoothstep(.62-.22*wet,.7-.22*wet,vcPuddle(vcWP.xz)+(VC_MASK-.5)*.45)*smoothstep(.15,.6,wet);\nfloat vcWet=clamp(wet*1.4,0.,1.);\ndiffuseColor.rgb*=1.-.38*vcWet-.2*vcPud;')
    .replace('#include <roughnessmap_fragment>','#include <roughnessmap_fragment>\nroughnessFactor=mix(roughnessFactor,mix(.3,.06,vcPud),max(vcWet*.75,vcPud));')
    .replace('#include <normal_fragment_maps>','#include <normal_fragment_maps>\nnormal=normalize(mix(normal,(viewMatrix*vec4(0.,1.,0.,0.)).xyz,max(max(vcPud,vcWet*.75),(1.-roughnessFactor)*.8)));   // a film of water smooths the asphalt grain')
    // the mirror replaces the sky probe in the specular term near street level, blurred by roughness
    .replace('#include <lights_fragment_maps>',`#include <lights_fragment_maps>
     if(reflOn>.5){
      float vcK=1.-smoothstep(.6,1.8,abs(vcWP.y-reflY));
      if(vcK>.001){
       vec3 vcN2=inverseTransformDirection(normal,viewMatrix);
       float vcR=clamp(roughnessFactor,0.,1.);
       vec4 rc=reflMat*vec4(vcWP,1.);vec2 ruv=rc.xy/rc.w+vcN2.xz*vec2(.05,-.05)*(1.-vcR)*(1.-vcR);
       // ripples from rain drops in puddles
       ruv+=vec2(sin(vcWP.x*9.+rTime*7.),cos(vcWP.z*8.-rTime*6.))*.0025*wet*vcPud;
       vec3 rs=texture2D(reflTex,ruv,vcR*7.).rgb;
       float edge=smoothstep(0.,.04,ruv.y)*smoothstep(1.,.96,ruv.y)*smoothstep(0.,.03,ruv.x)*smoothstep(1.,.97,ruv.x);
       float vcEI=1.;
       #ifdef USE_ENVMAP
       vcEI=max(envMapIntensity,.6);
       #endif
       radiance=mix(radiance,rs*vcEI,vcK*edge*smoothstep(.85,.3,vcR));
      }
     }`);
  };
  m.customProgramCacheKey=()=>'vcRefl'+axis;
  m.needsUpdate=true;
 }

 // shared chunk for the water ShaderMaterial in index.html
 const WATER_PARS='uniform sampler2D reflTex;uniform mat4 reflMat;uniform float reflOn,wet;';
 function waterUniforms(u){return Object.assign(u,U)}

 window.VCRefl={init,update,render,patchRoad,waterUniforms,WATER_PARS,U,
  setSky(s){o_sky=s},recheck(){visT=0},hide(o){if(o)hide.add(o)},
  get on(){return on},get rt(){return rt},stats(){return{on,visible,res:rt?[rt.width,rt.height]:null,wet:WX?WX.wet:0}}};
})();
