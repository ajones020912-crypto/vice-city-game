(function(root){
 'use strict';
 const clamp=(v,a,b)=>Math.min(b,Math.max(a,v));
 const smooth=t=>{t=clamp(t,0,1);return t*t*(3-2*t);};
 const mix=(a,b,t)=>a+(b-a)*t;
 const CELL=36;
 const key=(x,z)=>`${Math.floor(x/CELL)},${Math.floor(z/CELL)}`;

 function ribbon(id,name,controls,width,grade,ramp=false){
  const points=[];let length=0;
  for(let i=0;i<controls.length-1;i++){
   const a=controls[Math.max(i-1,0)],b=controls[i],c=controls[i+1],d=controls[Math.min(i+2,controls.length-1)];
   const n=Math.ceil(Math.hypot(c[0]-b[0],c[1]-b[1])/3.5);
   for(let j=0;j<=n;j++){
    if(i&&j===0)continue;
    const t=j/n,curve=k=>.5*((2*b[k])+(-a[k]+c[k])*t+(2*a[k]-5*b[k]+4*c[k]-d[k])*t*t+(-a[k]+3*b[k]-3*c[k]+d[k])*t*t*t);
    const x=curve(0),z=curve(1),last=points[points.length-1];if(last)length+=Math.hypot(x-last.x,z-last.z);points.push({x,z,s:length});
   }
  }
  for(let i=0;i<points.length;i++){
   const p=points[i],a=points[Math.max(0,i-1)],b=points[Math.min(points.length-1,i+1)],d=Math.hypot(b.x-a.x,b.z-a.z);
   p.nx=-((b.z-a.z)/d);p.nz=(b.x-a.x)/d;p.y=grade(p.s,length);
  }
  return {id,name,points,width,length,ramp};
 }
 function layout(roads=[]){
  const main=(y,approach)=> (s,len)=>.066+y*smooth(Math.min(s,len-s)/approach);
  const cityGrade=main(13,148),gulfGrade=main(24,310);
  const north=ribbon('i1','Vice City Expressway',[[-220,-420],[20,-420],[245,-420],[410,-420],[660,-420],[890,-420],[1170,-420],[1500,-420]],22,cityGrade);
  const cross=ribbon('gulf','Gulf Expressway',[[380,-955],[380,-745],[380,-550],[380,-420],[380,-220],[380,25],[380,160],[380,282]],27,gulfGrade);
  const link=(a,b)=>(s,len)=>mix(a+.066,b+.066,smooth((s-38)/(len-76)));
  function offRamp(number,name,parent,start,end,side,wide,final,target,lap){
   const horizontal=parent.id==='i1',base=horizontal?-420:380,lo=horizontal?parent.points[0].x:parent.points[0].z;
   const dir=Math.sign(end-start),lead=horizontal?7.5:10.5,length=Math.abs(end-start);
   // NO_OVERLAP_V1: land beside the street as a slip lane, edge to edge, never on top of it
   const [to,tc]=target,street=roads.find(r=>r.o===to&&Math.abs(r.c-tc)<.8&&r.a<end-6&&r.b>end+6);
   if(street){final-=street.w/2+8.2/2-lap;wide=Math.min(wide,final);}
   const main=p=>(horizontal?cityGrade:gulfGrade)(p-lo,parent.length);
   const points=[];let routeLength=0;
   for(let i=0,n=Math.ceil(length/3);i<=n;i++){
    const t=i/n,p=mix(start,end,t),offset=lead+(wide-lead)*smooth(t/.27)+(final-wide)*smooth((t-.30)/.70);
    const x=horizontal?p:base+side*offset,z=horizontal?base+side*offset:p;
    if(i)routeLength+=Math.hypot(x-points[i-1].x,z-points[i-1].z);
    const y=t<.22?main(p):mix(main(mix(start,end,.22)),.066,smooth((t-.22)/.70));
    points.push({x,y,z,s:routeLength});
   }
   for(let i=0;i<points.length;i++){
    const a=points[Math.max(0,i-1)],b=points[Math.min(points.length-1,i+1)],d=Math.hypot(b.x-a.x,b.z-a.z);
    Object.assign(points[i],{nx:(a.z-b.z)/d,nz:(b.x-a.x)/d});
   }
   return {id:`exit-${number}`,name,width:8.2,length:routeLength,points,ramp:true,exit:{number,parent:parent.id,dir,before:Math.abs(start-lo)-dir*52,target}};
  }
  // edge to edge with the street first; if that landing has no solid ground, lap the street's edge (4.1 m) instead
  const ramps=lap=>[
   offRamp('1A','Bay Causeway',north,20,275,-1,22,80,['h',-500,275],lap),
   offRamp('1A','Bay Causeway',north,100,430,-1,25,80,['h',-500,430],lap),
   offRamp('1A','Bay Causeway',north,40,220,-1,16,80,['h',-500,220],lap),
   offRamp('1B','Downtown',north,1150,895,1,22,60,['h',-360,895],lap),
   offRamp('1B','Downtown',north,830,575,1,19,60,['h',-360,575],lap),
   offRamp('1B','Downtown',north,1100,890,1,22,60,['h',-360,890],lap),
   offRamp('2A','Southside',cross,-165,165,1,34,40,['v',420,165],lap),
   offRamp('2A','Southside',cross,-95,235,1,34,40,['v',420,235],lap),
   offRamp('2A','Southside',cross,-105,120,1,25,40,['v',420,120],lap)
  ];
  return [
   north,cross,
   ribbon('nw','North connector',[[170,-413],[235,-412],[333,-376],[368,-312],[372,-260],[373,-235]],8,link(13,24),true),
   ribbon('se','South connector',[[388,-640],[390,-600],[397,-559],[425,-500],[484,-454],[564,-434],[670,-427],[710,-427]],8,link(24,13),true),
   ...ramps(0),...ramps(4.1)
  ];
 }
 function build(api){
  const {T,world,heightAt,queryCols,footprintHitsRoad,addCol,roads=[]}=api,hash=new Map();
  const planned=layout(roads),routes=[];
  const sample=(a,b,t,k)=>mix(a[k],b[k],t);
  const offset=(p,d)=>[p.x+p.nx*d,p.y,p.z+p.nz*d];
  const blocker=(x,z,y,low)=>queryCols(x,z,1).find(c=>x+.65>c.x0&&x-.65<c.x1&&z+.65>c.z0&&z-.65<c.z1&&heightAt(x,z)+c.h>y-(low?.15:1.8));
  for(const spec of planned){
   if(routes.some(r=>r.id===spec.id))continue;
   const conflicts=[];
   if((spec.id==='nw'||spec.id==='se')&&routes.length<2){spec.conflicts=[{tag:'missing expressway connection'}];continue;}
   if(spec.exit){
    const [o,c,at]=spec.exit.target;
    if(!routes.some(r=>r.id===spec.exit.parent)||!roads.some(r=>r.o===o&&Math.abs(r.c-c)<.8&&r.a<at-6&&r.b>at+6)){
     spec.conflicts=[{tag:'missing parent or surface connection'}];continue;
    }
   }
   checks: for(const p of spec.points)for(const d of [-.5,-.25,0,.25,.5].map(f=>f*spec.width)){
    const [x,y,z]=offset(p,d),base=heightAt(x,z),hit=blocker(x,z,y,y<3);
    if(base>y+1||hit||(spec.exit&&p.s>spec.length-18&&base<-.35)){conflicts.push({x,z,y,base,tag:hit?.tag,height:hit?.h});if(conflicts.length===8)break checks;}
   }
   if(!conflicts.length)routes.push(spec);
   else spec.conflicts=conflicts.slice(0,8);
  }
  for(const route of routes)for(let i=1;i<route.points.length;i++){
   const a=route.points[i-1],b=route.points[i],dx=b.x-a.x,dz=b.z-a.z,span=Math.hypot(dx,dz),hw=route.width/2;
   const seg={a,b,dx,dz,span,hw,route,first:i===1,last:i===route.points.length-1};
   for(let x=Math.floor((Math.min(a.x,b.x)-hw-2)/CELL);x<=Math.floor((Math.max(a.x,b.x)+hw+2)/CELL);x++)
    for(let z=Math.floor((Math.min(a.z,b.z)-hw-2)/CELL);z<=Math.floor((Math.max(a.z,b.z)+hw+2)/CELL);z++){
     const k=`${x},${z}`;if(!hash.has(k))hash.set(k,[]);hash.get(k).push(seg);
    }
  }
  const none=[];
  function find(x,z,ceiling,margin=0,exclude){
   let best=null;
   for(const seg of hash.get(key(x,z))||none){
    const {a,b,dx,dz,span,hw,route,first,last}=seg;if(route===exclude)continue;
    const t=((x-a.x)*dx+(z-a.z)*dz)/(span*span);
    if(t<-.18||t>1.18||(first&&t<0)||(last&&t>1))continue;
    const side=((z-a.z)*dx-(x-a.x)*dz)/span,y=sample(a,b,clamp(t,0,1),'y');
    if(Math.abs(side)>hw+margin||y>ceiling+.0001)continue;
    if(!best||y>best.y+.012||Math.abs(y-best.y)<.012&&Math.abs(side)<Math.abs(best.side))best={y,side,seg,t};
   }
   return best;
  }
  function ground(x,z,y,tolerance=.65){
   const base=heightAt(x,z);
   if(!Number.isFinite(y))return base;
   const deck=find(x,z,y+tolerance);
   return deck?Math.max(base,deck.y):base;
  }
  // where a deck side gets its barrier (and the rail collision): the main roads clear their 21 m end runs; the
  // ramps keep it right from the diverge until the deck is down near the ground, like the main overpass
  const railed=(road,s,clear)=>road.ramp?clear>1.1||s>21&&s<road.length-21:s>21&&s<road.length-21;
  function edge(o,oldX,oldZ,radius){
   const old=find(oldX,oldZ,o.y+.7);if(!old||Math.abs(old.y-o.y)>1.8)return false;
   const hit=find(o.x,o.z,o.y+.85,radius+.7);
   if(!hit||Math.abs(hit.y-old.y)>1.8)return false;
   const {seg,side,t}=hit,{span,dx,dz,hw,route}=seg;
   const over=Math.abs(side)-hw+radius+.25;if(over<=0)return false;
   const s=seg.a.s+t*span;if(!railed(route,s,hit.y-heightAt(o.x,o.z))||find(o.x,o.z,hit.y+.75,0,route)?.y>=hit.y-.8)return false;
   const nx=-dz/span*Math.sign(side),nz=dx/span*Math.sign(side);
   o.x-=nx*over;o.z-=nz*over;
   const v=o.vx*nx+o.vz*nz;if(v>0){o.vx-=nx*v*1.12;o.vz-=nz*v*1.12;}
   return true;
  }
  // OVERPASS_LOOK_V2: concrete box-girder decks after Andrew's reference: a deep deck edge, an overhang over
  // longitudinal girders, a low concrete parapet carrying a metal railing, and T-shaped hammerhead piers on
  // chamfered columns. Everything except the rail posts goes into one merged mesh per material.
  const lists=new Map(),group=new T.Group();group.name='vice-city-expressways';
  const tri=(style,...pts)=>{if(!lists.has(style))lists.set(style,[]);const L=lists.get(style);for(const p of pts)L.push(p[0],p[1],p[2]);};
  const quad=(style,a,b,c,d)=>tri(style,a,b,c,a,c,d);
  const at=(p,d,h=0)=>{const q=offset(p,d);q[1]+=h;return q;};
  const wall=(style,a,b,d0,h0,d1,h1)=>quad(style,at(a,d0,h0),at(b,d0,h0),at(b,d1,h1),at(a,d1,h1));
  const strip=(style,a,b,lo,hi,raise=0)=>wall(style,a,b,lo,raise,hi,raise);
  const sweep=(style,a,b,prof)=>{for(let i=1;i<prof.length;i++)wall(style,a,b,...prof[i-1],...prof[i]);};
  const tube=(style,a,b,d,h,r)=>sweep(style,a,b,[[d-r,h-r],[d+r,h-r],[d+r,h+r],[d-r,h+r],[d-r,h-r]]);
  // a convex cross-section [[u across, y]] extruded half each way along the road at p
  function prism(style,p,poly,half){
   const tx=p.nz,tz=-p.nx,P=([u,y],w)=>[p.x+p.nx*u+tx*w,y,p.z+p.nz*u+tz*w];
   for(let i=0;i<poly.length;i++){const A=poly[i],B=poly[(i+1)%poly.length];quad(style,P(A,-half),P(B,-half),P(B,half),P(A,half));}
   for(const w of [-half,half])for(let i=1;i<poly.length-1;i++)tri(style,P(poly[0],w),P(poly[i],w),P(poly[i+1],w));
  }
  // chamfered square column (an octagon with wide faces along and across the road)
  function column(style,x,z,y0,y1,p,r){
   const ang=Math.atan2(p.nz,p.nx),c=r*.72,ring=[[r,-c],[r,c],[c,r],[-c,r],[-r,c],[-r,-c],[-c,-r],[c,-r]].map(([u,w])=>[x+Math.cos(ang)*u-Math.sin(ang)*w,z+Math.sin(ang)*u+Math.cos(ang)*w]);
   for(let i=0;i<8;i++){const [ax,az]=ring[i],[bx,bz]=ring[(i+1)%8];quad(style,[ax,y0,az],[bx,y0,bz],[bx,y1,bz],[ax,y1,az]);}
  }
  const girderDepth=road=>road.ramp?2.0:2.3;
  const posts=[];
  for(const road of routes){
   const hw=road.width/2,ps=road.points,gd=girderDepth(road);
   const n=Math.max(2,Math.round((road.width-4)/5)+1),span=hw-2.2,girders=[...Array(n)].map((_,i)=>-span+2*span*i/(n-1));
   for(let i=1;i<ps.length;i++){
    const a=ps[i-1],b=ps[i];
    strip('asphalt',a,b,-hw,hw);
    // underside: slab soffit between the overhangs, and the girders
    strip('concrete',a,b,-(hw-1.6),hw-1.6,-1.2);
    for(const g of girders){sweep('concrete',a,b,[[g-.55,-1.2],[g-.55,-gd],[g+.55,-gd],[g+.55,-1.2]]);}
    for(const side of [-1,1]){
     const S=v=>side*v;
     const s=(a.s+b.s)/2,x=(a.x+b.x)/2+a.nx*side*hw,z=(a.z+b.z)/2+a.nz*side*hw,y=(a.y+b.y)/2;
     const join=find(x,z,y+.75,.4,road);
     const rail=railed(road,s,y-heightAt(x,z))&&(!join||join.y<y-.8);
     const top=rail?.66:0;
     // deck edge: overhang soffit, drip lip and the tall smooth fascia
     sweep('concrete',a,b,[[S(hw-1.6),-1.2],[S(hw-.05),-.98],[S(hw+.08),-.98],[S(hw+.08),top]]);
     strip('white',a,b,Math.min(S(hw-.62),S(hw-.46)),Math.max(S(hw-.62),S(hw-.46)),.017);
     if(rail){
      // safety-shape parapet, then a two-rail metal railing on top
      sweep('parapet',a,b,[[S(hw+.08),.66],[S(hw-.12),.66],[S(hw-.17),.34],[S(hw-.30),.12],[S(hw-.36),0]]);
      tube('metal',a,b,S(hw-.03),1.06,.045);tube('metal',a,b,S(hw-.03),1.40,.055);
      if(Math.floor(a.s/2.4)!==Math.floor(b.s/2.4)){const t=(Math.ceil(a.s/2.4)*2.4-a.s)/(b.s-a.s||1),q={x:mix(a.x,b.x,t),y:mix(a.y,b.y,t),z:mix(a.z,b.z,t),nx:a.nx,nz:a.nz};posts.push([...at(q,S(hw-.03),.66),Math.atan2(-a.nz,a.nx)]);}
     }
    }
    if(!road.ramp){
     strip('median',a,b,-.38,.38,.022);
     const avail=hw-1.05,lanes=Math.max(1,Math.round(avail/3.6));
     for(const side of [-1,1]){
      const l=side*.73;strip('yellow',a,b,l-.075,l+.075,.025);
      if(Math.floor((a.s+b.s)*.5/4)%3===0)for(let k=1;k<lanes;k++){const d=side*(1.05+avail*k/lanes);strip('white',a,b,d-.08,d+.08,.022);}
     }
    }
   }
  }
  let supports=0;const pierGeo=new T.BoxGeometry(1,1,1);
  for(const road of routes){let next=35;const hw=road.width/2,gd=girderDepth(road),half=road.ramp?1.1:1.35;for(const p of road.points){
   if(p.s<next||p.s>road.length-30)continue;next=p.s+49;
   for(const d of [0,road.width*.40,-road.width*.40,road.width*.69,-road.width*.69,road.width*.78,-road.width*.78]){
    const [x,y,z]=offset(p,d),base=heightAt(x,z),capTop=p.y-gd,avail=capTop-base;
    if(avail<2.6||footprintHitsRoad(x-1,z-1,x+1,z+1,1)||blocker(x,z,base+.5,true)||find(x,z,y-2,1,road))continue;
    // hammerhead cap under the girders, tapering into the column (reaching out to it when the column is off to one side)
    const x0=Math.min(-hw+.9,d-1.3),x1=Math.max(hw-.9,d+1.3),taper=clamp(avail-.9-1.7,0,1.3),colTop=capTop-.9-taper;
    prism('concrete',p,[[x0,capTop],[x1,capTop],[x1,capTop-.9],[d+1.15,colTop],[d-1.15,colTop],[x0,capTop-.9]],half);
    column('concrete',x,z,base-.5,colTop+.02,p,1.0);
    addCol(x-.95,z-.95,x+.95,z+.95,colTop-base,'expressway-pier');supports++;break;
   }
  }}
  // concrete and asphalt get a faint procedural grain so the big flat faces don't read as plastic
  const grain=(seed,base,spread,blot)=>{
   if(typeof document==='undefined')return null;
   const c=document.createElement('canvas');c.width=c.height=256;const ctx=c.getContext('2d'),img=ctx.createImageData(256,256);
   let r=seed;const rnd=()=>(r=(r*16807)%2147483647)/2147483647;
   const low=[...Array(64)].map(rnd),L=(i,j)=>low[(i&7)+(j&7)*8],sm=t=>t*t*(3-2*t);
   for(let i=0;i<256*256;i++){const x=(i&255)/32,y=(i>>8)/32,X=Math.floor(x),Y=Math.floor(y),fx=sm(x-X),fy=sm(y-Y),l=mix(mix(L(X,Y),L(X+1,Y),fx),mix(L(X,Y+1),L(X+1,Y+1),fx),fy),v=base+(rnd()-.5)*spread+(l-.5)*blot;img.data.set([v,v,v,255],i*4);}
   ctx.putImageData(img,0,0);const t=new T.CanvasTexture(c);t.wrapS=t.wrapT=T.RepeatWrapping;t.encoding=T.sRGBEncoding;t.anisotropy=4;return t;
  };
  const maps={asphalt:[grain(7,200,46,14),1/5],concrete:[grain(11,215,24,30),1/9],parapet:[grain(13,222,22,18),1/6]};
  const looks={asphalt:[0x2f3438,.9,0],concrete:[0x8f9495,.92,0],parapet:[0x9ea2a1,.9,0],metal:[0x9aa2a6,.45,.5],
   white:[0xe9ece4,.7,0],yellow:[0xf0c864,.7,0],median:[0x6d7271,.9,0]};
  const mat=(style)=>{const [color,roughness,metalness]=looks[style]||[0x8d9896,.88,0],map=maps[style]?.[0]||null;return new T.MeshStandardMaterial({color,roughness,metalness,map,side:T.DoubleSide});};
  for(const [style,vertices] of lists){
   const g=new T.BufferGeometry();g.setAttribute('position',new T.Float32BufferAttribute(vertices,3));g.computeVertexNormals();
   if(maps[style]){
    // box-projected UVs, picked per triangle from its normal
    const nr=g.attributes.normal.array,uv=new Float32Array(vertices.length/3*2),k=maps[style][1];
    for(let i=0;i<vertices.length;i+=9){const ax=Math.abs(nr[i]),ay=Math.abs(nr[i+1]),az=Math.abs(nr[i+2]);
     for(let j=0;j<3;j++){const o=i+j*3,u=(i+j*3)/3*2,[X,Y,Z]=[vertices[o],vertices[o+1],vertices[o+2]];
      if(ay>=ax&&ay>=az){uv[u]=X*k;uv[u+1]=Z*k;}else if(ax>=az){uv[u]=Z*k;uv[u+1]=Y*k;}else{uv[u]=X*k;uv[u+1]=Y*k;}}}
    g.setAttribute('uv',new T.BufferAttribute(uv,2));
   }
   g.computeBoundingSphere();
   const m=new T.Mesh(g,mat(style));m.receiveShadow=true;m.castShadow=style==='concrete'||style==='parapet'||style==='metal';m.name=`expressway-${style}`;group.add(m);
  }
  if(posts.length){
   const im=new T.InstancedMesh(new T.BoxGeometry(.09,.8,.13),mat('metal'),posts.length),mx=new T.Matrix4(),qy=new T.Quaternion(),up=new T.Vector3(0,1,0),one=new T.Vector3(1,1,1);
   posts.forEach(([x,y,z,r],i)=>{mx.compose(new T.Vector3(x,y+.4,z),qy.setFromAxisAngle(up,r),one);im.setMatrixAt(i,mx);});
   im.instanceMatrix.needsUpdate=true;im.name='expressway-rail-posts';group.add(im);
  }
  const pierMat=mat('concrete');   // sign gantry footings
  const exitSigns=routes.filter(r=>r.exit).map(r=>[r.exit.parent,r.exit.before,`EXIT ${r.exit.number}  ${r.name.toUpperCase()}`,'KEEP RIGHT',r.exit.dir]);
  if(typeof document!=='undefined')for(const [id,near,label,sub,dir=1] of [['i1',350,'VICE CITY EXPRESSWAY','GULF JUNCTION  •  KEEP RIGHT'],['gulf',260,'GULF EXPRESSWAY','VICE CITY  •  THROUGH TRAFFIC'],...exitSigns]){
   const road=routes.find(r=>r.id===id);if(!road)continue;const p=road.points.find(p=>p.s>=near);if(!p)continue;
   // SIGNS_V2: a green sign box with a reflective white border and condensed lettering, a yellow EXIT tab for
   // exits and lane arrows on the through signs, hung from a galvanised two-post gantry
   const W=1024,H=300,canvas=document.createElement('canvas');canvas.width=W;canvas.height=H;const ctx=canvas.getContext('2d');
   const rr=(x,y,w,h,r)=>{ctx.beginPath();ctx.moveTo(x+r,y);ctx.arcTo(x+w,y,x+w,y+h,r);ctx.arcTo(x+w,y+h,x,y+h,r);ctx.arcTo(x,y+h,x,y,r);ctx.arcTo(x,y,x+w,y,r);ctx.closePath()};
   ctx.fillStyle='#0d6b3e';ctx.fillRect(0,0,W,H);
   ctx.strokeStyle='#f4f7f2';ctx.lineWidth=7;rr(14,14,W-28,H-28,22);ctx.stroke();
   const isExit=/^EXIT /.test(label),title=isExit?label.replace(/^EXIT \S+\s+/,''):label,num=isExit?label.split(/\s+/)[1]:'';
   ctx.fillStyle='#f4f7f2';ctx.textAlign='center';ctx.textBaseline='middle';
   const font=(px)=>`700 ${px}px "Roboto Condensed","Arial Narrow","Helvetica Neue",Arial,sans-serif`;
   let fs=92;ctx.font=font(fs);while(ctx.measureText(title).width>W-(isExit?120:250)&&fs>48){fs-=4;ctx.font=font(fs)}
   ctx.fillText(title,W/2,H*.4);
   ctx.font=font(44);ctx.fillStyle='#dfeee3';ctx.fillText(sub.replace(/\s*•\s*/g,'   ·   '),W/2,H*.74,W-(isExit?120:250));
   if(!isExit){// down arrows over the lanes
    ctx.fillStyle='#f4f7f2';for(const ax of[W*.07,W*.93]){ctx.beginPath();ctx.moveTo(ax,H*.86);ctx.lineTo(ax-24,H*.62);ctx.lineTo(ax-9,H*.62);ctx.lineTo(ax-9,H*.42);ctx.lineTo(ax+9,H*.42);ctx.lineTo(ax+9,H*.62);ctx.lineTo(ax+24,H*.62);ctx.closePath();ctx.fill()}}
   const texture=new T.CanvasTexture(canvas);texture.encoding=T.sRGBEncoding;texture.anisotropy=4;
   const face=new T.MeshStandardMaterial({map:texture,roughness:.55,metalness:0,emissive:0xffffff,emissiveMap:texture,emissiveIntensity:.18});
   const green=new T.MeshStandardMaterial({color:0x0d6b3e,roughness:.6}),back=new T.MeshStandardMaterial({color:0x7d8689,roughness:.5,metalness:.4});
   const metal=new T.MeshStandardMaterial({color:0x9aa3a6,roughness:.45,metalness:.6});
   const ang=Math.atan2(-p.nz,p.nx)+(dir<0?Math.PI:0),sw=Math.min(12.5,road.width*.62),sh=3.4,top=p.y+7.2;
   const panel=new T.Mesh(new T.BoxGeometry(sw,sh,.22),[green,green,green,green,face,back]);
   panel.position.set(p.x,top-sh/2,p.z);panel.rotation.y=ang;panel.castShadow=true;group.add(panel);
   if(isExit){// yellow EXIT tab on the top right corner
    const tc=document.createElement('canvas');tc.width=320;tc.height=96;const t2=tc.getContext('2d');t2.fillStyle='#f2c230';t2.fillRect(0,0,320,96);
    t2.strokeStyle='#111';t2.lineWidth=5;t2.strokeRect(6,6,308,84);t2.fillStyle='#111';t2.font=font(58);t2.textAlign='center';t2.textBaseline='middle';t2.fillText('EXIT '+num,160,50);
    const tt=new T.CanvasTexture(tc);tt.encoding=T.sRGBEncoding;
    const tm=new T.MeshStandardMaterial({map:tt,roughness:.55,emissive:0xffffff,emissiveMap:tt,emissiveIntensity:.15}),tab=new T.Mesh(new T.BoxGeometry(3.4,1,.18),[back,back,back,back,tm,back]);
    const cx=Math.cos(ang),cz=-Math.sin(ang),off=sw/2-1.9;tab.position.set(p.x+cx*off,top+.45,p.z+cz*off);tab.rotation.y=ang;group.add(tab)}
   // gantry: two posts at the road edges and a box-truss across
   const span=road.width+1.2;
   for(const side of [-1,1]){
    const [x,y,z]=offset(p,side*(span/2)),post=new T.Mesh(pierGeo,metal);
    post.position.set(x,(y+top+.6)/2,z);post.scale.set(.45,top+.6-y,.45);post.castShadow=true;group.add(post);
    const base=new T.Mesh(pierGeo,pierMat);base.position.set(x,y+.35,z);base.scale.set(1.1,.7,1.1);group.add(base);
   }
   for(const dy of[.35,-.05-sh*.15]){const beam=new T.Mesh(pierGeo,metal);beam.position.set(p.x-Math.sin(ang)*.35*0,top+dy,p.z);beam.rotation.y=Math.atan2(-p.nz,p.nx);beam.scale.set(span,.22,.22);
    const bx=-Math.sin(ang)*.3,bz=-Math.cos(ang)*.3;beam.position.x+=bx;beam.position.z+=bz;group.add(beam)}
  }
  world.add(group);
  function paint(ctx,project,scale,radar,[x0,z0,x1,z1]){
   const visible=(p,b)=>{const m=18;return Math.max(p.x,b.x)+m>=x0&&Math.min(p.x,b.x)-m<=x1&&Math.max(p.z,b.z)+m>=z0&&Math.min(p.z,b.z)-m<=z1;};
   const line=(route,d,color,w,min)=>{
    ctx.strokeStyle=color;ctx.lineWidth=Math.max(min,w*scale);ctx.beginPath();
    let pen=false,drew=false;
    for(let i=1;i<route.points.length;i++){
     const a=route.points[i-1],b=route.points[i];if(!visible(a,b)){pen=false;continue;}
     if(!pen){ctx.moveTo(...project(a.x+a.nx*d,a.z+a.nz*d));pen=true;}
     ctx.lineTo(...project(b.x+b.nx*d,b.z+b.nz*d));drew=true;
    }
    if(drew)ctx.stroke();
   };
   ctx.save();ctx.lineJoin='round';ctx.lineCap='round';
   const gold=radar?'#e2c380':'#f5df9a',border=radar?'#253441':'#6a6250';
   for(const road of routes){
    line(road,0,border,road.width+4,road.ramp?1.5:3);
    if(road.ramp)line(road,0,gold,road.width,1);
    else{
     const d=Math.max(road.width*.25,.80/scale);
     line(road,-d,gold,road.width*.44,1.15);line(road,d,gold,road.width*.44,1.15);
    }
   }
   if(scale>=(radar?.55:.28))for(const {exit,points} of routes){
    if(!exit)continue;const p=points[Math.floor(points.length*.63)];
    if(!visible(p,p))continue;
    const [x,y]=project(p.x,p.z),w=radar?19:25,h=radar?11:15;
    ctx.fillStyle='#22493c';ctx.strokeStyle='#e0ce91';ctx.lineWidth=1;
    ctx.fillRect(x-w/2,y-h/2,w,h);ctx.strokeRect(x-w/2,y-h/2,w,h);
    ctx.textAlign='center';ctx.textBaseline='middle';ctx.fillStyle='#fff1c7';ctx.font=`bold ${radar?8:10}px Arial`;ctx.fillText(exit.number,x,y+.5);
   }
   ctx.restore();
  }
  return {routes,rejected:planned.filter(r=>r.conflicts&&!routes.some(b=>b.id===r.id)).map(({id,conflicts})=>({id,conflicts})),supports,group,ground,edge,find,paint};
 }
 root.VCCityExpressways={layout,build};
})(typeof window!=='undefined'?window:globalThis);
