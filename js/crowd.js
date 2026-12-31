/* CROWD_V1: pedestrians behave like a crowd. They keep to the sidewalks, wait for the light at crosswalks, walk in
 * small groups, stop to chat, keep a little space between each other and thin out late at night and in the rain.
 * Gang members, police and mission characters keep their own behaviour. Unity: unity/Assets/Scripts/PedCrowd.cs. */
(()=>{
'use strict';
// called from index.html just before boot(), with the game's own objects
function install({Ped,activatePed,sigState,roads,peds,cars,pl,G,WX}){
const OFF=1.4;                       // sidewalk centre, metres outside the kerb
const civ=p=>!p.cop&&!p.gang&&!p.mission;
const along=(r,p)=>r.o==='h'?p.x:p.z, latOf=(r,p)=>r.o==='h'?p.z:p.x;
const point=(r,s,lat)=>r.o==='h'?[s,lat]:[lat,s];
const line=(r,side,lane)=>r.c+side*(r.hw+OFF+lane);

// nearest city sidewalk within maxD metres
function attach(p,maxD){
 let best=null,bd=maxD;
 for(const r of roads){if(r.type!=='city')continue;const s=along(r,p);if(s<r.a||s>r.b)continue;
  const side=latOf(r,p)>=r.c?1:-1,d=Math.abs(latOf(r,p)-line(r,side,p.lane));if(d<bd){bd=d;best={r,side}}}
 if(!best)return null;
 const h=best.r.o==='h'?Math.sin(p.dir):Math.cos(p.dir);best.dir=h>=0?1:-1;return best;
}
function walkTo(p,x,z){p.tx=x;p.tz=z;p.t=Math.hypot(x-p.x,z-p.z)/p.speed+4}
function waitAt(p,x,z,node,axis){p.cross={x,z,node,axis,waited:0,go:false};p.state='wait';p.vx=p.vz=0;p.dir=Math.atan2(x-p.x,z-p.z)}
function hang(p,t){p.state='hang';p.hangT=t;p.vx=p.vz=0}

// next leg along the sidewalk; false = not on a street, use the old wander
function route(p){
 let n=p.nav;
 if(n&&Math.abs(latOf(n.r,p)-line(n.r,n.side,p.lane))>3)n=null; // pushed or scared off the sidewalk
 if(!n){n=p.nav=attach(p,20);if(!n)return false;
  if(Math.abs(latOf(n.r,p)-line(n.r,n.side,p.lane))>1.5){walkTo(p,...point(n.r,along(n.r,p),line(n.r,n.side,p.lane)));return true}}
 const r=n.r,s=along(r,p),lat=line(r,n.side,p.lane);
 let c=null,best=1e9; // the next side street whose far kerb is still ahead
 for(const q of r.cross){const d=(q.p-s)*n.dir;if(d>-(q.other.hw+.3)&&d<best){best=d;c=q}}
 if(!c){const end=n.dir>0?r.b:r.a;if((end-s)*n.dir<3){n.dir=-n.dir;walkTo(p,...point(r,s+n.dir*8,lat))}
  else walkTo(p,...point(r,s+n.dir*Math.min((end-s)*n.dir,12+Math.random()*20),lat));return true}
 const o=c.other,corner=c.p-n.dir*(o.hw+OFF+p.lane),toCorner=(corner-s)*n.dir;
 if(toCorner>1.8){walkTo(p,...point(r,s+n.dir*Math.min(toCorner,12+Math.random()*20),lat));return true}
 // at the corner: carry on across the side street, turn the corner, or cross over
 const opts=[],far=c.p+n.dir*(o.hw+OFF+p.lane);
 if(o.type!=='hwy'&&far>=r.a&&far<=r.b)opts.push({k:'on',w:5});
 if(o.type==='city'){const ahead=r.c+n.side*(r.hw+12);if(ahead>=o.a&&ahead<=o.b)opts.push({k:'turn',w:3})}
 opts.push({k:'over',w:opts.length?1.4:1});
 let tot=0;for(const q of opts)tot+=q.w;let k=Math.random()*tot,pick=opts[0];for(const q of opts){k-=q.w;if(k<=0){pick=q;break}}
 if(pick.k==='on')waitAt(p,...point(r,far,lat),c.node,o.o);
 else if(pick.k==='turn'){const side=-n.dir,dir=n.side;p.nav={r:o,side,dir};
  walkTo(p,...point(o,latOf(r,p)+dir*(8+Math.random()*14),line(o,side,p.lane)))}
 else{n.side=-n.side;waitAt(p,...point(r,s,line(r,n.side,p.lane)),c.node,r.o)}
 return true;
}
function clearToCross(p){
 const c=p.cross;
 if(c.node.sig&&c.waited<45){const need=Math.min(13,Math.hypot(c.x-p.x,c.z-p.z)/(p.pace*1.3));
  return sigState(c.node,G.time,c.axis)===0&&sigState(c.node,G.time+need,c.axis)===0}
 for(const k of cars){if(k.speed<2)continue;if((k.x-c.node.x)**2+(k.z-c.node.z)**2<22*22)return false}
 return true;
}

const proto=Ped.prototype,init0=proto.init,pick0=proto.pick,update0=proto.update;
proto.init=function(x,z){this.nav=null;this.cross=null;this.lead=null;this.hangT=0;this.stuckT=0;this.lx=x;this.lz=z;
 this.lane=(Math.random()-.5)*1.1;this.gid=(this.gid||0)+1;this.pace=1.4;init0.call(this,x,z);this.pace=this.speed};
proto.pick=function(){
 if(!civ(this)||this.state!=='walk')return pick0.call(this);
 if(this.cross&&this.cross.go){const c=this.cross;
  if(Math.hypot(c.x-this.x,c.z-this.z)>1.6&&c.waited<80){this.tx=c.x;this.tz=c.z;this.t=3;c.waited+=3;return} // finish the crossing
  this.cross=null;this.speed=this.pace}
 if(this.lane===undefined||!roads.length)return pick0.call(this);
 if(this.nav&&Math.random()<.05){hang(this,4+Math.random()*9);return}
 if(!route(this))pick0.call(this);
};

// keep a little room between walkers, and step around the player
function space(p){
 let px=0,pz=0;
 for(const o of peds){if(o===p||!o.active||o.dead)continue;const dx=p.x-o.x,dz=p.z-o.z,d2=dx*dx+dz*dz;
  if(d2<.49&&d2>1e-4){const d=Math.sqrt(d2),k=(.7-d)*.5/d;px+=dx*k;pz+=dz*k}}
 if(!pl.car&&!pl.inside){const dx=p.x-pl.x,dz=p.z-pl.z,d2=dx*dx+dz*dz;
  if(d2<.64&&d2>1e-4){const d=Math.sqrt(d2),k=(.8-d)/d;px+=dx*k;pz+=dz*k}}
 if(!px&&!pz)return;
 p.x+=px;p.z+=pz;p.h.position.x=p.x;p.h.position.z=p.z;
}

proto.update=function(dt){
 if(!civ(this)||this.dead||this.beingRobbed||!this.active)return update0.call(this,dt);
 let L=this.lead;
 if(L&&(!L.active||L.dead||L.gid!==this.leadGid)){L=this.lead=null;if(this.state==='follow'){this.state='walk';this.speed=this.pace;this.pick()}}
 if(L){
  if(L.state==='flee'&&(this.state==='follow'||this.state==='walk'))this.flee(L.fx,L.fz,L.t);
  else if(this.state==='walk'&&L.state!=='fight'&&Math.hypot(L.x-this.x,L.z-this.z)<12)this.state='follow';
  else if(this.state==='follow'&&(L.state==='fight'||L.state==='down')){this.state='walk';this.pick()}}
 if(this.state==='flee'||this.state==='down'||this.state==='fight'){this.cross=null;this.nav=null}
 else if(this.state==='follow'){
  const cs=Math.cos(L.dir),sn=Math.sin(L.dir),sx=L.x+cs*this.side-sn*this.back,sz=L.z-sn*this.side-cs*this.back,dx=sx-this.x,dz=sz-this.z,d=Math.hypot(dx,dz);
  if(d>14){this.lead=null;this.state='walk';this.pick()}
  else if(d<.3){this.vx=this.vz=0;this.dir=Math.hypot(L.vx,L.vz)>.2?L.dir:Math.atan2(L.x-this.x,L.z-this.z)}
  else{const sp=Math.min(this.pace*1.7,d*2+.2);this.vx=dx/d*sp;this.vz=dz/d*sp;this.dir=Math.atan2(this.vx,this.vz)}}
 else if(this.state==='wait'){const c=this.cross;c.waited+=dt;this.vx=this.vz=0;
  if(clearToCross(this)){this.state='walk';c.go=true;c.waited=0;this.speed=this.pace*1.3;walkTo(this,c.x,c.z)}}
 else if(this.state==='hang'){this.hangT-=dt;this.vx=this.vz=0;
  const f=this.friend;if(f&&f.lead===this&&f.active&&!f.dead)this.dir=Math.atan2(f.x-this.x,f.z-this.z);
  else if(Math.random()<dt*.35)this.dir+=(Math.random()-.5)*2;
  if(this.hangT<0){this.state='walk';this.pick()}}
 const r=update0.call(this,dt);
 if(!this.active||this.dead)return r;
 if(this.state==='walk'){this.stuckT+=dt;if(this.stuckT>2.5){ // wedged against something: turn back
   if(Math.hypot(this.x-this.lx,this.z-this.lz)<.6){this.cross=null;this.speed=this.pace;if(this.nav){this.nav.dir=-this.nav.dir;this.pick()}else{this.dir+=Math.PI;pick0.call(this)}}
   this.stuckT=0;this.lx=this.x;this.lz=this.z}}
 else{this.stuckT=0;this.lx=this.x;this.lz=this.z}
 if(this.state==='walk'||this.state==='follow'||this.state==='wait'||this.state==='hang')space(this);
 return r;
};

// fewer people out late at night and in the rain
function density(){
 const h=G.clock,t=h>=23||h<5?.45:h<7||h>=22?.7:1;
 return t*(1-.4*Math.min(1,WX.rain||0));
}
// sometimes a new walker brings one or two friends; room = how many more people the street may hold
function group(leader,room){
 if(room<1||Math.random()>.25)return 0;
 const n=Math.min(room,Math.random()<.25?2:1);let made=0;
 for(let i=0;i<n;i++){
  const side=(i?-1:1)*.85,back=.15+i*.35,cs=Math.cos(leader.dir),sn=Math.sin(leader.dir);
  const q=activatePed(leader.x+cs*side-sn*back,leader.z-sn*side-cs*back,false);if(!q)break;
  q.hothead=false;q.cross=null;q.state='follow';q.lead=leader;q.leadGid=leader.gid;q.side=side;q.back=back;q.pace=q.speed=leader.pace;q.dir=leader.dir;leader.friend=q;made++}
 if(made&&leader.state==='walk'&&Math.random()<.2)hang(leader,8+Math.random()*14);
 return made;
}
Object.assign(window.VCCrowd,{density,group});
}
window.VCCrowd={install,density:()=>1,group:()=>0};
})();
