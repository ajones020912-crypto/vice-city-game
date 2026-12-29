# Builds unity/Assets/WebGLTemplates/ViceCity/index.html: the full-window Unity page with the "Neon Deco" HUD
# (glowing pink / teal outlines, Righteous + Outfit type). The game pushes its state through
# Plugins/WebGL/HudBridge.jslib -> window.vcHud / vcCar / vcToast; the map itself is drawn by Unity inside #vcMap.
import os
root = os.path.dirname(os.path.dirname(os.path.dirname(os.path.abspath(__file__))))

CSS = r'''
html,body{margin:0;width:100%;height:100%;overflow:hidden;background:#000;color:#fff;font-family:Outfit,system-ui,sans-serif;user-select:none}
#unity-canvas{position:fixed;inset:0;width:100vw;height:100vh;height:100dvh;display:block;outline:none}
.hud{position:fixed;z-index:20;pointer-events:none}
.neon-pink{border:1.5px solid #ff5fb8;box-shadow:0 0 14px #ff3fa477,inset 0 0 14px #ff3fa433}
.neon-teal{border:1.5px solid #5ff2ff;box-shadow:0 0 10px #22e4ff99,inset 0 0 10px #22e4ff44}
.rf{font-family:Righteous,Outfit,sans-serif;font-weight:400}

/* status: top right */
#vcStatus{top:18px;right:20px;text-align:right;padding:14px 16px 14px 26px;border-radius:18px;background:radial-gradient(120% 120% at 100% 0,#0b0820ee,#0b082099 70%,#0b082000)}
#vcCash{font-size:40px;color:#7dffc8;text-shadow:0 0 6px #3dffb0,0 0 22px #00ff9d88,0 2px 0 #0007;letter-spacing:1px;line-height:1}
#vcCash small{font-size:22px;vertical-align:8px;margin-right:2px}
#vcClock{font-size:18px;color:#ffd6ec;text-shadow:0 0 8px #ff4fa8,0 1px 0 #0008;margin-top:6px}
#vcRep{font-size:13px;color:#e9dcff;opacity:.8;margin-top:2px}
#vcStars{margin-top:8px;display:flex;gap:5px;justify-content:flex-end}
#vcStars i{width:20px;height:20px;clip-path:polygon(50% 0,61% 35%,98% 35%,68% 57%,79% 91%,50% 70%,21% 91%,32% 57%,2% 35%,39% 35%);background:#ffffff30}
#vcStars i.on{background:#ffd84a;filter:drop-shadow(0 0 6px #ffb800)}
#vcStars.flash i.on{animation:vcBlink .5s steps(2) infinite}
@keyframes vcBlink{50%{background:#ff4d6d}}
#vcWpn{margin-top:12px;display:inline-flex;align-items:center;gap:12px;padding:8px 14px;border-radius:14px;background:#08142acc}
#vcWpn b{font-size:17px;color:#bff8ff}
#vcWpn span{font-size:22px}#vcWpn em{font-style:normal;font-size:14px;opacity:.6}

/* objective + notices: top left */
#vcLeft{top:22px;left:26px;width:300px;display:flex;flex-direction:column;gap:10px}
#vcGoal{padding:14px 18px 15px;border-radius:16px;background:#120a24d9;display:none}
#vcGoal.on{display:block}
#vcGoal h3{margin:0 0 4px;font-size:19px;color:#ff9ad4;text-shadow:0 0 8px #ff3fa4}
#vcGoal p{margin:0;font-size:15px;line-height:1.4;color:#f3e8ff}
.vcToast{padding:10px 16px;border-radius:12px;font-size:15px;line-height:1.35;background:#0b1428e0;border:1.5px solid var(--c);box-shadow:0 0 14px var(--g);transition:opacity .18s,transform .18s}
.vcToast b{display:block;font-family:Righteous,Outfit,sans-serif;font-weight:400;color:var(--c);font-size:14px}
.vcToast.out{opacity:0;transform:translateX(-8px)}
.vcToast[data-tone=error]{--c:#ff6d86;--g:#ff2d55aa;background:#2a0712e0}
.vcToast[data-tone=warning]{--c:#ffc861;--g:#ffa82b88;background:#2a1a07e0}
.vcToast[data-tone=success]{--c:#7dffc8;--g:#00ff9d77;background:#06201ae0}
.vcToast[data-tone=info]{--c:#7fe9ff;--g:#22e4ff77}

/* map + vitals: bottom left */
#vcMapWrap{left:26px;bottom:26px;width:262px}
body.vc-touch #vcMapWrap{left:12px;top:12px;bottom:auto;width:172px}body.vc-touch #vcMap{height:108px}body.vc-touch #vcLeft{top:150px;left:12px}body.vc-touch #vcZone{font-size:12px}
#vcMap{height:162px;border-radius:10px;box-shadow:0 0 16px #22e4ffaa,0 0 0 5px #06102099;border:2px solid #5ff2ff}
#vcTubes{display:flex;gap:8px;margin-top:10px}
.tube{height:9px;border-radius:9px;background:#ffffff18;position:relative;overflow:hidden}
.tube i{position:absolute;inset:0 auto 0 0;border-radius:9px;transition:width .25s}
#vcHp{flex:3}#vcAr{flex:1.3}
#vcHpTrail{background:#ffffff55}
#vcHpFill{background:#3dff9e;box-shadow:0 0 10px #3dff9e}
#vcHp.low #vcHpFill{background:#ff4d6d;box-shadow:0 0 12px #ff4d6d;animation:vcPulse 1s ease-in-out infinite}
@keyframes vcPulse{50%{opacity:.55}}
#vcArFill{background:#4fb4ff;box-shadow:0 0 10px #4fb4ff}
#vcZone{margin-top:8px;display:inline-block;padding:2px 10px;border-radius:10px;background:#0b0820cc;font-size:15px;color:#e8f9ff;text-shadow:0 0 8px #22e4ff,0 1px 0 #000a}
#vcRegen{display:inline-block;margin-left:8px;font-size:12px;color:#c9ffe6;padding:2px 8px;border-radius:9px;background:#0b0820b3}#vcRegen:empty{display:none}

/* buttons + panels */
#vcDock{left:300px;bottom:26px;display:flex;flex-direction:column;align-items:flex-start;gap:8px;pointer-events:auto}
#vcDock .row{display:flex;gap:8px}
#vcDock button{font:600 13px Outfit,sans-serif;color:#dff9ff;background:#08142acc;border:1.5px solid #5ff2ff88;border-radius:20px;padding:7px 14px;cursor:pointer}
#vcDock button:hover,#vcDock button[aria-expanded=true]{border-color:#5ff2ff;box-shadow:0 0 10px #22e4ff88}
#vcDock button:focus-visible{outline:2px solid #ff5fb8;outline-offset:2px}
.vcPanel{border-radius:14px;background:#08142ae6;padding:12px 16px;font-size:13px;line-height:1.7;color:#e6f7ff;max-width:320px}
.vcPanel[hidden]{display:none}
.vcPanel h4{margin:0 0 4px;font-size:15px;color:#bff8ff}
.vcPanel kbd{font:inherit;color:#ff9ad4}

/* prompt */
#vcPrompt{bottom:120px;left:50%;transform:translateX(-50%);display:none;gap:12px;align-items:center;padding:9px 18px 9px 9px;border-radius:30px;background:#0b0f22e6;font-size:17px;white-space:nowrap}
#vcPrompt.on{display:flex}
#vcPrompt .key{width:32px;height:32px;border-radius:50%;display:grid;place-items:center;background:#ff5fb8;color:#1a0717;box-shadow:0 0 12px #ff5fb8}

/* speedometer: bottom right */
#vcSpeedo{right:30px;bottom:26px;width:230px;height:230px;border-radius:50%;background:radial-gradient(circle,#0b0820f0 0 58%,#0b082000 72%);display:none}
#vcSpeedo.on{display:block}
#vcSpeedo svg{position:absolute;inset:0}
#vcSpeedo .num{position:absolute;inset:0;display:grid;place-items:center;text-align:center}
#vcSpd{display:block;font-size:64px;line-height:.9;color:#fff;text-shadow:0 0 14px #ff5fb8}
#vcSpd.hot{color:#ffd0dc;text-shadow:0 0 16px #ff3d6e}
#vcSpeedo small{display:block;font-size:15px;color:#ffb3dc;letter-spacing:3px;margin-top:4px}
#vcGear{position:absolute;left:50%;bottom:28px;transform:translateX(-50%);font-size:22px;color:#7dffc8;text-shadow:0 0 8px #3dffb0}
#vcCarHp{position:absolute;left:50%;top:44px;transform:translateX(-50%);font-size:12px;color:#d8f6ff;opacity:.8;white-space:nowrap}

/* loading */
#vcLoad{position:fixed;inset:0;display:flex;flex-direction:column;align-items:center;justify-content:center;gap:18px;background:radial-gradient(circle at 50% 40%,#2a1046,#0b0820 70%);z-index:100}
#vcLoad b{font-family:Righteous,Outfit,sans-serif;font-weight:400;font-size:44px;color:#ffd6ec;text-shadow:0 0 10px #ff4fa8,0 0 30px #ff3fa4aa}
#vcLoadBar{width:min(360px,70vw);height:8px;border-radius:6px;border:1.5px solid #5ff2ff;box-shadow:0 0 10px #22e4ff88;overflow:hidden}
#vcLoadBar i{display:block;height:100%;width:0;background:#5ff2ff;box-shadow:0 0 10px #5ff2ff}
body.vc-loading .hud,body.vc-map .hud,body.vc-cine .hud{display:none!important}

@media (max-width:800px),(max-height:560px){
 #vcStatus{transform:scale(.82);transform-origin:top right}#vcLeft{transform:scale(.85);transform-origin:top left}
 #vcSpeedo{transform:scale(.75);transform-origin:bottom right}#vcDock{left:26px;bottom:auto;top:auto;transform:translateY(-250px)}}
#vcMp label{display:block;font-size:12px;color:#9fd8e6;margin:6px 0 3px}
#vcMp input,#vcMp select{font:600 14px Outfit,sans-serif;color:#eafcff;background:#04101fcc;border:1.5px solid #5ff2ff66;border-radius:8px;padding:6px 9px;width:200px;box-sizing:border-box}
#vcMp .go{margin-top:10px;width:200px;border-color:#ff5fb8;color:#ffd6ec}
#vcMpStatus{font-size:12px;color:#bfe9f3;margin-top:8px;max-width:220px}
#vcMpBtn.on{border-color:#7dffc8;color:#c9ffe9;box-shadow:0 0 10px #00ff9d66}
#vcChat{position:fixed;right:26px;bottom:270px;width:330px;display:flex;flex-direction:column;gap:4px;pointer-events:none;font:15px Outfit,sans-serif}
#vcChat .m{background:#0b1428cc;border-left:3px solid var(--c,#5ff2ff);border-radius:6px;padding:5px 9px;color:#eafcff;transition:opacity .4s}
#vcChat .m b{color:var(--c,#5ff2ff);margin-right:6px}
#vcChat .m.old{opacity:0}
#vcChatIn{pointer-events:auto;font:15px Outfit,sans-serif;color:#fff;background:#04101fee;border:1.5px solid #ff5fb8;border-radius:8px;padding:7px 10px}
#vcRadio{position:fixed;inset:0;z-index:30;pointer-events:none;display:none;align-items:center;justify-content:center;background:radial-gradient(circle at 50% 50%,#05081488 0,#050814cc 60%)}
#vcRadio.on{display:flex}
#vcRadio .ring{position:relative;width:min(560px,86vmin);height:min(560px,86vmin)}
#vcRadio .st{position:absolute;width:74px;height:74px;margin:-37px 0 0 -37px;border-radius:50%;display:flex;align-items:center;justify-content:center;
 font:400 22px Righteous,Outfit,sans-serif;color:#fff;background:radial-gradient(circle at 35% 30%,var(--c),#0b1020 78%);border:2.5px solid var(--c);
 box-shadow:0 0 12px var(--c);transition:transform .12s,box-shadow .12s;text-shadow:0 0 8px #000}
#vcRadio .st.sel{transform:scale(1.32);box-shadow:0 0 26px var(--c),0 0 6px #fff;z-index:2}
#vcRadio .st.cur::after{content:'';position:absolute;bottom:-10px;width:8px;height:8px;border-radius:50%;background:#7dffc8;box-shadow:0 0 8px #7dffc8}
#vcRadio .st.x{opacity:.35}
#vcRadio .mid{position:absolute;left:50%;top:50%;transform:translate(-50%,-50%);text-align:center;width:250px}
#vcRadio .mid b{display:block;font:400 26px Righteous,Outfit,sans-serif;color:var(--c,#fff);text-shadow:0 0 14px var(--c,#fff);line-height:1.15}
#vcRadio .mid span{display:block;margin-top:6px;font:600 14px Outfit,sans-serif;color:#cfe8f2;letter-spacing:.04em}
#vcRadio .mid small{display:block;margin-top:10px;font:12px Outfit,sans-serif;color:#9fb8c8}
#vcNow{position:fixed;left:50%;top:22px;transform:translate(-50%,-8px);z-index:25;pointer-events:none;text-align:center;opacity:0;transition:opacity .4s,transform .4s}
#vcNow.on{opacity:1;transform:translate(-50%,0)}
#vcNow b{display:block;font:400 30px Righteous,Outfit,sans-serif;color:var(--c,#fff);text-shadow:0 0 16px var(--c,#fff),0 2px 4px #000}
#vcNow span{display:block;font:600 14px Outfit,sans-serif;color:#e6f3f8;text-shadow:0 1px 3px #000;letter-spacing:.06em;text-transform:uppercase}
@media (prefers-reduced-motion:reduce){#vcStars.flash i.on,#vcHp.low #vcHpFill{animation:none}.vcToast{transition:none}}
'''

HTML = r'''
<div class="hud rf" id="vcStatus"><div id="vcCash"><small>$</small><span>0</span></div><div id="vcClock">08:00 · Jason</div><div id="vcRep" class="hud-sub"></div>
 <div id="vcStars"></div><div id="vcWpn" class="neon-teal"><b>Fists</b><span></span></div></div>
<div class="hud" id="vcLeft"><div id="vcGoal" class="neon-pink"><h3 class="rf" id="vcGoalT">Objective</h3><p id="vcGoalP"></p></div><div id="vcToasts" style="display:flex;flex-direction:column;gap:8px"></div></div>
<div class="hud" id="vcMapWrap"><div id="vcMap"></div><div id="vcTubes"><div class="tube" id="vcHp"><i id="vcHpTrail"></i><i id="vcHpFill"></i></div><div class="tube" id="vcAr"><i id="vcArFill"></i></div></div><div><span id="vcZone" class="rf"></span><span id="vcRegen"></span></div></div>
<div class="hud" id="vcDock">
 <div id="vcHelp" class="vcPanel neon-teal" hidden><h4 class="rf">Controls</h4><kbd>WASD</kbd> move / drive · <kbd>Mouse</kbd> look<br><kbd>Left click</kbd> shoot / punch · <kbd>Right click</kbd> aim<br><kbd>1–5</kbd> / wheel weapons · <kbd>E</kbd> enter, doors, shops<br><kbd>R</kbd> rob the register (inside, armed)<br><kbd>Shift</kbd> run · <kbd>Space</kbd> jump / handbrake · <kbd>M</kbd> map<br><kbd>Q</kbd> next station · hold <kbd>Q</kbd> radio wheel · <kbd>J</kbd> side jobs<br><kbd>P</kbd> phone · <kbd>Shift</kbd> on a bike: wheelie<br><kbd>T</kbd> chat · hold <kbd>V</kbd> voice chat (online)</div>
 <div id="vcVeh" class="vcPanel neon-teal" hidden><h4 class="rf">My vehicles</h4><div id="vcVehList"></div></div>
 <div id="vcMp" class="vcPanel neon-teal" hidden><h4 class="rf">Online</h4>
  <label for="vcMpName">Your name</label><input id="vcMpName" maxlength="16" autocomplete="off" placeholder="Player">
  <label for="vcMpChar">Play as</label><select id="vcMpChar"><option value="jason">Jason</option><option value="lucia">Lucia</option></select>
  <button id="vcMpGo" class="go">Join the shared city</button><div id="vcMpStatus">Everyone on the browser and Unity versions shares one city. <kbd>T</kbd> to chat once you're in.</div></div>
 <div class="row"><button id="vcHelpBtn" aria-expanded="false">Controls</button><button id="vcVehBtn" aria-expanded="false">Vehicles</button><button id="vcMpBtn" aria-expanded="false">Online</button><button id="vcFsBtn" title="Fullscreen">⛶ Fullscreen</button></div></div>
<div class="hud" id="vcChat"></div>
<div id="vcRadio"><div class="ring"></div></div>
<div id="vcNow"><b></b><span></span></div>
<div class="hud neon-pink" id="vcPrompt"><span class="key rf" id="vcKey">E</span><span id="vcPromptT"></span></div>
<div class="hud" id="vcSpeedo"><svg viewBox="0 0 230 230" width="230" height="230"><defs><filter id="vcGlow"><feGaussianBlur stdDeviation="3"/></filter></defs>
 <path d="M40 180 A95 95 0 1 1 190 180" fill="none" stroke="#ffffff1c" stroke-width="10" stroke-linecap="round"/>
 <path id="vcArcG" d="M40 180 A95 95 0 1 1 190 180" fill="none" stroke="#ff5fb8" stroke-width="10" stroke-linecap="round" stroke-dasharray="424" stroke-dashoffset="424" filter="url(#vcGlow)"/>
 <path id="vcArc" d="M40 180 A95 95 0 1 1 190 180" fill="none" stroke="#ffd0ea" stroke-width="4" stroke-linecap="round" stroke-dasharray="424" stroke-dashoffset="424"/></svg>
 <div id="vcCarHp"></div><div class="num"><div><b id="vcSpd" class="rf">0</b><small class="rf">MPH</small></div></div><div id="vcGear" class="rf">N</div></div>
'''

JS = r'''
const $=s=>document.querySelector(s);
$('#vcStars').innerHTML='<i></i>'.repeat(6);
function tone(t){
 if(/wanted level:|speeding reported|manhunt/i.test(t))return['error','Police alert'];
 if(/failed|busted|wasted|out of ammo/i.test(t))return['error','Alert'];
 if(/slow down|not enough|cannot|can't|please wait|costs|blocked|locked/i.test(t))return['warning','Heads up'];
 if(/saved|purchased|bought|completed|you lost the cops|wanted level dropped|heat cleared|repaired|resprayed|received/i.test(t))return['success','Done'];
 return['info','Update'];}
function toast(msg,ms){const text=String(msg||'');if(!text)return;const [tn,label]=tone(text),c=document.createElement('div');c.className='vcToast';c.dataset.tone=tn;
 const b=document.createElement('b');b.textContent=label;c.append(b,document.createTextNode(text));const box=$('#vcToasts');box.prepend(c);while(box.children.length>3)box.lastChild.remove();
 setTimeout(()=>{c.classList.add('out');setTimeout(()=>c.remove(),200)},Math.max(1200,ms||3200));}
const ARC=424;let carTop=0,last='';
// touch screens: move the minimap to the top left (Hud.cs draws the map there too, via TouchControls.Active)
if(matchMedia('(pointer:coarse)').matches||/Android|iPhone|iPad|iPod|Mobile/i.test(navigator.userAgent))document.body.classList.add('vc-touch');addEventListener('touchstart',()=>document.body.classList.add('vc-touch'),{once:true,passive:true});
// FULLSCREEN: a button everywhere, and on touch devices the first tap goes fullscreen. iPhones have no fullscreen
// for web pages: there the game installs to the Home Screen (manifest + apple meta tags) and opens with no browser bars.
(function(){const de=document.documentElement,can=!!(de.requestFullscreen||de.webkitRequestFullscreen),
 isFs=()=>!!(document.fullscreenElement||document.webkitFullscreenElement),
 standalone=matchMedia('(display-mode: fullscreen)').matches||matchMedia('(display-mode: standalone)').matches||navigator.standalone,
 go=()=>{try{const r=(de.requestFullscreen||de.webkitRequestFullscreen).call(de,{navigationUI:'hide'});if(r&&r.catch)r.catch(()=>{})}catch(e){}},
 leave=()=>{try{(document.exitFullscreen||document.webkitExitFullscreen).call(document)}catch(e){}};
 const btn=document.getElementById('vcFsBtn'),label=()=>{if(btn)btn.textContent=isFs()?'⛶ Exit fullscreen':'⛶ Fullscreen'};
 if(btn){if(!can||standalone)btn.style.display='none';btn.onclick=e=>{e.stopPropagation();isFs()?leave():go()}}
 document.addEventListener('fullscreenchange',label);document.addEventListener('webkitfullscreenchange',label);
 const touch=matchMedia('(pointer:coarse)').matches||/Android|iPhone|iPad|iPod|Mobile/i.test(navigator.userAgent);
 if(touch&&can&&!standalone)addEventListener('pointerdown',()=>{if(!isFs())go()},{once:true});
 if(!can&&!standalone&&/iPhone|iPod/i.test(navigator.userAgent)){let seen=false;try{seen=localStorage.getItem('vcFsTip')==='1';localStorage.setItem('vcFsTip','1')}catch(e){}
  if(!seen)setTimeout(()=>{try{toast('For fullscreen: tap Share, then “Add to Home Screen”, and play from the new icon',7000)}catch(e){}},9000)}
})();
window.vcHud=function(json){if(json===last)return;last=json;const s=JSON.parse(json);document.body.classList.toggle('vc-map',!!s.map);document.body.classList.toggle('vc-cine',!!s.cine);
 $('#vcCash span').textContent=Number(s.cash).toLocaleString('en-US');
 $('#vcClock').textContent=s.time+' · '+s.char.charAt(0)+s.char.slice(1).toLowerCase();
 $('#vcRep').textContent='Rep '+s.rep;
 [...$('#vcStars').children].forEach((e,i)=>e.classList.toggle('on',i<s.wanted));$('#vcStars').classList.toggle('flash',!!s.flash);
 const w=s.wpn.split(' · ');$('#vcWpn b').textContent=w[0];$('#vcWpn span').innerHTML=w[1]?w[1].replace(/[<&]/g,''):'';
 $('#vcHpFill').style.width=Math.max(0,s.hp)+'%';$('#vcHpTrail').style.width=Math.max(0,s.trail)+'%';$('#vcHp').classList.toggle('low',s.hp<=25);
 $('#vcArFill').style.width=s.armor+'%';$('#vcAr').style.opacity=s.armor>0?1:.55;
 $('#vcZone').textContent=s.zone.split(' · ')[0].toLowerCase().replace(/\b\w/g,m=>m.toUpperCase());
 $('#vcRegen').textContent=s.hp<100?s.regen:'';
 const g=$('#vcGoal');if(s.objText){$('#vcGoalT').textContent=s.objTitle?s.objTitle.charAt(0)+s.objTitle.slice(1).toLowerCase():'Objective';$('#vcGoalP').textContent=s.objText;g.classList.add('on')}else g.classList.remove('on');
 const p=$('#vcPrompt');if(s.prompt){const m=/^\[(\w)\]\s*(.*)$/.exec(s.prompt);$('#vcKey').textContent=m?m[1]:'E';$('#vcPromptT').textContent=m?m[2]:s.prompt;p.classList.add('on')}else p.classList.remove('on');
 $('#vcSpeedo').classList.toggle('on',!!s.car);
 $('#vcVehList').textContent=s.owned?s.owned+' · parked where you left it':'No saved vehicles yet. Drive a car and it stays parked for you.';};
window.vcCar=function(json){const c=JSON.parse(json);if(!c)return;const mph=Math.max(0,Math.round(c.speed*2.23694)),km=c.speed*3.6;
 if(c.top!==carTop)carTop=c.top;const max=Math.max(80,Math.ceil(c.top*2.23694*1.05/20)*20),f=Math.min(1,mph/max);
 $('#vcSpd').textContent=mph;$('#vcSpd').classList.toggle('hot',f>.84);
 const off=(ARC*(1-f)).toFixed(1);$('#vcArc').setAttribute('stroke-dashoffset',off);$('#vcArcG').setAttribute('stroke-dashoffset',off);
 $('#vcGear').textContent=c.rev?'R':km<1?'N':km<25?'1':km<50?'2':km<85?'3':km<125?'4':'5';
 $('#vcCarHp').textContent='Car '+Math.round(c.hp)+'%';};
window.vcToast=toast;
// ---- radio wheel (Radio.cs): hold Q (on foot or in a vehicle), point at a station, let go
const initials=n=>{const w=String(n).replace(/[^A-Za-z0-9 ]/g,' ').split(/\s+/).filter(x=>x&&!/^\d/.test(x));return(w.length>1?w[0][0]+w[1][0]:(w[0]||'—').slice(0,2)).toUpperCase()};
let rwLast='';window.vcRadioWheel=json=>{if(json===rwLast)return;rwLast=json;const d=JSON.parse(json),box=$('#vcRadio'),ring=box.querySelector('.ring');
 box.classList.toggle('on',!!d.open);if(!d.open)return;{const car=document.getElementById('vcRadioCar');if(car)car.classList.remove('on')}const N=d.items.length;
 if(ring.children.length!==N+1){ring.innerHTML='';const two=N>16,sz=Math.round(Math.min(74,(two?1900:1000)/N));d.items.forEach((it,i)=>{const e=document.createElement('div');e.className='st';const a=i/N*Math.PI*2,rad=two&&i%2?31:43;
  e.style.left=(50+Math.sin(a)*rad)+'%';e.style.top=(50-Math.cos(a)*rad)+'%';e.style.width=e.style.height=sz+'px';e.style.margin=(-sz/2)+'px 0 0 '+(-sz/2)+'px';e.style.fontSize=Math.round(sz*.3)+'px';ring.append(e)});const m=document.createElement('div');m.className='mid';m.innerHTML='<b></b><span></span><small>Release Q to tune in · mouse or A / D to choose</small>';ring.append(m)}
 d.items.forEach((it,i)=>{const e=ring.children[i];e.style.setProperty('--c',it.c);if(window.VCRadioCovers&&it.n!=='Radio off'){e.textContent='';e.style.backgroundImage='url('+VCRadioCovers.cover(it.n,it.g,it.c)+')';e.style.backgroundSize='cover'}else e.textContent=it.n==='Radio off'?'⏻':initials(it.n);e.classList.toggle('sel',i===d.sel);e.classList.toggle('cur',i===d.cur);e.classList.toggle('x',!!it.x)});
 const s2=d.items[d.sel]||{},m=ring.querySelector('.mid');m.style.setProperty('--c',s2.c);m.querySelector('b').textContent=s2.n||'';m.querySelector('span').textContent=s2.x?'Station unreachable':(s2.g||'')};
let nowT=0;window.vcRadioNow=json=>{const d=JSON.parse(json);
 if(d.cur&&window.VCRadioCovers){VCRadioCovers.show(d.prev,d.cur,d.next,d.dir);if(window.VCRadioDJ)VCRadioDJ.tuned(d.cur.n,d.cur.g||'');return}   // album-cover carousel (js/radio-covers.js)
 const it=d.cur||d,e=$('#vcNow');e.style.setProperty('--c',it.c);e.querySelector('b').textContent=it.n;e.querySelector('span').textContent=it.g||'';
 e.classList.add('on');clearTimeout(nowT);nowT=setTimeout(()=>e.classList.remove('on'),3200)};
function panel(btn,id){const p=$(id),open=p.hidden;['#vcHelp','#vcVeh','#vcMp'].forEach(x=>$(x).hidden=true);['#vcHelpBtn','#vcVehBtn','#vcMpBtn'].forEach(x=>$(x).setAttribute('aria-expanded','false'));
 p.hidden=!open;$(btn).setAttribute('aria-expanded',String(open));if(id!=='#vcMp')$('#unity-canvas').focus();}
$('#vcHelpBtn').onclick=()=>panel('#vcHelpBtn','#vcHelp');$('#vcVehBtn').onclick=()=>panel('#vcVehBtn','#vcVeh');$('#vcMpBtn').onclick=()=>panel('#vcMpBtn','#vcMp');
// ---- multiplayer: the browser game's shared-world server (server.js, Socket.IO). Multiplayer.cs draws the other
// players; this page owns the connection, the lobby panel and chat.
const MP_URL='https://vice-city-multiplayer-lux2.onrender.com';
let mpSock=null,mpIn=false;
const U=(m,a)=>{if(window.unityInstance)window.unityInstance.SendMessage('Multiplayer',m,a===undefined?'':a)};
const capture=on=>U('SetCapture',on?'on':'off');      // let the page's text boxes receive keys
try{$('#vcMpName').value=localStorage.getItem('vcMpName')||''}catch(e){}
['#vcMpName','#vcMpChar'].forEach(q=>{$(q).addEventListener('focus',()=>capture(false));$(q).addEventListener('blur',()=>capture(true))});
const mpStatus=t=>$('#vcMpStatus').textContent=t;
function chatLine(m){const d=document.createElement('div');d.className='m';const c=Number(m.color||0x5ff2ff);d.style.setProperty('--c','#'+c.toString(16).padStart(6,'0'));
 const b=document.createElement('b');b.textContent=m.from||m.name||'Player';d.append(b,document.createTextNode(String(m.text||'')));const box=$('#vcChat');box.append(d);
 while(box.children.length>6)box.firstChild.remove();setTimeout(()=>d.classList.add('old'),14000);setTimeout(()=>d.remove(),14500)}
function mpConnect(){
 const name=($('#vcMpName').value||'Player').trim().slice(0,16)||'Player',ch=$('#vcMpChar').value;try{localStorage.setItem('vcMpName',name)}catch(e){}
 if(mpSock){if(window.VCVoice)VCVoice.detach();if(window.VCBoard)VCBoard.detach();mpSock.disconnect();mpSock=null;mpIn=false;U('OnLeftWorld');$('#vcMpGo').textContent='Join the shared city';$('#vcMpBtn').classList.remove('on');mpStatus('You left the shared city.');return}
 mpStatus('Connecting… the server sleeps when nobody plays, so the first join can take up to a minute.');
 const start=()=>{const s=window.io(MP_URL,{transports:['websocket','polling'],reconnection:true,reconnectionDelay:1000,reconnectionDelayMax:8000});mpSock=s;
  if(window.VCVoice)VCVoice.attach(s,{self:()=>mpSelf,toast:m=>toast(m,3000)});
  if(window.VCBoard)VCBoard.attach(s,{selfId:()=>s.id,toast:m=>toast(m,3000),pay:a=>{try{window.unityInstance.SendMessage('Vehicles','DevCash',a)}catch(e){}}});
  $('#vcMpGo').textContent='Leave the shared city';
  s.on('connect',()=>{mpStatus('Connected. Joining…');s.emit('join-world',{name,char:ch})});
  s.on('connect_error',()=>mpStatus('Still waking the server up… retrying.'));
  s.on('disconnect',r=>{if(mpIn)toast('Connection lost — reconnecting…',3000)});
  s.on('room-full',()=>mpStatus('The city is full right now. Try again in a moment.'));
  s.on('room-error',d=>mpStatus((d&&d.message)||'Could not join.'));
  s.on('online-count',d=>{if(mpIn)mpStatus((d&&d.count)+' player(s) online. T to chat.')});
  s.on('world-joined',d=>{const first=!mpIn;mpIn=true;$('#vcMpBtn').classList.add('on');U('OnJoined',JSON.stringify({players:d.players||[],count:d.count||1,name,ch}));
   mpStatus((d.count||1)+' player(s) online. T to chat.');if(first)toast('Online · '+(d.count||1)+' player(s) in the city · T to chat',4500);$('#unity-canvas').focus()});
  s.on('player-joined',d=>{if(d&&d.player){U('OnUpsert',JSON.stringify(d.player));toast((d.player.name||'A player')+' joined the city',2500)}});
  s.on('state-update',d=>{if(d&&d.player)U('OnUpsert',JSON.stringify(d.player))});
  s.on('player-left',d=>{if(d){U('OnLeft',d.id);if(d.name)toast(d.name+' left the city',2500)}});
  s.on('chat',chatLine);
  s.on('pvp-hit',d=>{if(d)U('OnPvpHit',JSON.stringify(d))});
  s.on('chat-reject',()=>chatLine({from:'System',text:'Slow down — one message every second or so.',color:0xff6b6b}));
  s.on('server-shutdown',d=>toast((d&&d.message)||'Server restarting — you will reconnect automatically',5000));};
 if(window.io)return start();
 const sc=document.createElement('script');sc.src=MP_URL+'/socket.io/socket.io.js';sc.onload=start;
 sc.onerror=()=>{mpStatus('Could not reach the multiplayer server. It may still be waking up — try again in a minute.');sc.remove()};document.head.appendChild(sc);}
$('#vcMpGo').onclick=mpConnect;
setInterval(()=>{if(mpSock&&mpSock.connected)mpSock.emit('ping-alive')},5000);
let mpSelf=null;window.vcMpSend=json=>{const st=JSON.parse(json);if(st&&st.x!=null)mpSelf={x:+st.x,z:+st.z};if(mpIn&&mpSock&&mpSock.connected)mpSock.emit('player-state',st)};
window.vcMpOnline=()=>mpIn?1:0;
window.vcMpHit=(t,dmg,k)=>{if(mpIn&&mpSock&&mpSock.connected)mpSock.emit('pvp-hit',{target:t,dmg,kind:k})};
window.vcMpDown=by=>{if(mpIn&&mpSock&&mpSock.connected)mpSock.emit('pvp-down',{by})};
window.vcMpChat=()=>{if(!mpIn||$('#vcChatIn'))return;const i=document.createElement('input');i.id='vcChatIn';i.maxLength=140;i.placeholder='Say something… (Enter to send, Esc to cancel)';
 $('#vcChat').append(i);capture(false);setTimeout(()=>i.focus(),0);
 const close=()=>{i.remove();capture(true);$('#unity-canvas').focus()};
 i.addEventListener('keydown',e=>{e.stopPropagation();if(e.key==='Enter'){const t=i.value.trim();if(t&&mpSock&&mpSock.connected)mpSock.emit('chat',{text:t});close()}else if(e.key==='Escape')close()});
 i.addEventListener('blur',()=>{if(document.body.contains(i))close()});};
'''

LOADER = r'''
var canvas=$('#unity-canvas');
var config={dataUrl:"Build/{{{ DATA_FILENAME }}}",frameworkUrl:"Build/{{{ FRAMEWORK_FILENAME }}}",
#if USE_THREADS
 workerUrl:"Build/{{{ WORKER_FILENAME }}}",
#endif
#if USE_WASM
 codeUrl:"Build/{{{ CODE_FILENAME }}}",
#endif
#if MEMORY_FILENAME
 memoryUrl:"Build/{{{ MEMORY_FILENAME }}}",
#endif
#if SYMBOLS_FILENAME
 symbolsUrl:"Build/{{{ SYMBOLS_FILENAME }}}",
#endif
 streamingAssetsUrl:"StreamingAssets",companyName:{{{ JSON.stringify(COMPANY_NAME) }}},productName:{{{ JSON.stringify(PRODUCT_NAME) }}},productVersion:{{{ JSON.stringify(PRODUCT_VERSION) }}},
 showBanner:(m,t)=>{if(t==='error')console.error(m);else console.warn(m)}};
var script=document.createElement("script");script.src="Build/{{{ LOADER_FILENAME }}}";
if(window.VC_LITE){config.devicePixelRatio=1;document.title+=' (mobile)'}   // phones: render at 1x, far less GPU memory
script.onload=()=>{createUnityInstance(canvas,config,p=>{$('#vcLoadBar i').style.width=100*p+'%'}).then(u=>{window.unityInstance=u;$('#vcLoad').remove();document.body.classList.remove('vc-loading');canvas.focus()}).catch(m=>alert(m))};
document.body.appendChild(script);
'''

page = ('<!DOCTYPE html>\n<html lang="en-us">\n<head>\n<meta charset="utf-8">\n'
        '<meta name="viewport" content="width=device-width, height=device-height, initial-scale=1.0, user-scalable=no, shrink-to-fit=yes, viewport-fit=cover"><link rel="manifest" href="manifest.webmanifest"><meta name="mobile-web-app-capable" content="yes"><meta name="apple-mobile-web-app-capable" content="yes"><meta name="apple-mobile-web-app-status-bar-style" content="black-translucent"><meta name="apple-mobile-web-app-title" content="Vice City 3D"><meta name="theme-color" content="#050814"><link rel="apple-touch-icon" href="apple-touch-icon.png"><link rel="icon" type="image/png" href="icon-192.png">\n'
        '<title>{{{ PRODUCT_NAME }}}</title>\n'
        '<link rel="preconnect" href="https://fonts.googleapis.com"><link rel="preconnect" href="https://fonts.gstatic.com" crossorigin>\n'
        '<link href="https://fonts.googleapis.com/css2?family=Righteous&family=Outfit:wght@400;600&display=swap" rel="stylesheet">\n'
        '<script>/* lite mode for phones (GameState.Lite): ?lite forces it, ?full turns it off */(function(){var q=location.search;window.VC_LITE=/[?&]lite\\b/.test(q)||(!/[?&]full\\b/.test(q)&&(/Android|iPhone|iPad|iPod|Mobile/i.test(navigator.userAgent)||(navigator.maxTouchPoints>1&&/Macintosh/.test(navigator.userAgent))))})();</script>\n' + '<style>' + CSS + '</style>\n<script src="voice-chat.js"></script><script src="phone-handset.js"></script><script src="phone.js"></script><script src="radio-covers.js"></script><script src="radio-dj.js"></script><script src="soundtrack.js"></script><script src="radio-songs.js"></script><script src="mp-board.js"></script><script src="ped-talk.js"></script><script src="grunts.js"></script>\n</head>\n<body class="vc-loading">\n<canvas id="unity-canvas" tabindex="-1"></canvas>\n'
        + HTML + '<div id="vcLoad"><b>Vice City</b><div id="vcLoadBar"><i></i></div></div>\n<script>' + JS + LOADER + '</script>\n</body>\n</html>\n')
out = os.path.join(root, 'unity/Assets/WebGLTemplates/ViceCity/index.html')
os.makedirs(os.path.dirname(out), exist_ok=True)
open(out, 'w', encoding='utf-8').write(page)
import shutil; shutil.copy(os.path.join(root, 'js/voice-chat.js'), os.path.join(os.path.dirname(out), 'voice-chat.js'))   # proximity voice chat
shutil.copy(os.path.join(root, 'tools/unity-export/phone.js'), os.path.join(os.path.dirname(out), 'phone.js'))   # the browser game's phone
shutil.copy(os.path.join(root, 'js/phone-handset.js'), os.path.join(os.path.dirname(out), 'phone-handset.js'))   # held in first person, Camera/Gallery/Settings
shutil.copy(os.path.join(root, 'js/radio-covers.js'), os.path.join(os.path.dirname(out), 'radio-covers.js'))   # radio cover art
shutil.copy(os.path.join(root, 'js/radio-dj.js'), os.path.join(os.path.dirname(out), 'radio-dj.js'))   # radio DJ
shutil.copy(os.path.join(root, 'js/soundtrack.js'), os.path.join(os.path.dirname(out), 'soundtrack.js'))   # music voices for the radio songs
shutil.copy(os.path.join(root, 'js/radio-songs.js'), os.path.join(os.path.dirname(out), 'radio-songs.js'))   # original radio stations
shutil.copy(os.path.join(root, 'js/mp-board.js'), os.path.join(os.path.dirname(out), 'mp-board.js'))   # online scoreboard
shutil.copy(os.path.join(root, 'js/ped-talk.js'), os.path.join(os.path.dirname(out), 'ped-talk.js'))   # character dialogue
shutil.copy(os.path.join(root, 'js/grunts.js'), os.path.join(os.path.dirname(out), 'grunts.js'))   # grunts and pain sounds
# installable web app (fullscreen from the Home Screen, the only fullscreen iPhones allow)
import json as _json
open(os.path.join(os.path.dirname(out), 'manifest.webmanifest'), 'w').write(_json.dumps({'name': 'Vice City 3D', 'short_name': 'Vice City', 'start_url': 'index.html', 'scope': './',
    'display': 'fullscreen', 'display_override': ['fullscreen', 'standalone'], 'orientation': 'any', 'background_color': '#050814', 'theme_color': '#050814',
    'icons': [{'src': 'icon-192.png', 'sizes': '192x192', 'type': 'image/png'}, {'src': 'icon-512.png', 'sizes': '512x512', 'type': 'image/png'}, {'src': 'icon-maskable-512.png', 'sizes': '512x512', 'type': 'image/png', 'purpose': 'maskable'}]}, indent=1))
try:   # the icon is the browser site's start screen (tools/unity-export/icons/icon-1024.png, made by make_icon.js)
    from PIL import Image, ImageFilter
    src = Image.open(os.path.join(root, 'tools/unity-export/icons/icon-1024.png')).convert('RGB'); od = os.path.dirname(out)
    for n, name in ((192, 'icon-192.png'), (512, 'icon-512.png'), (180, 'apple-touch-icon.png')):
        src.resize((n, n), Image.LANCZOS).save(os.path.join(od, name), optimize=True)
    m = src.filter(ImageFilter.GaussianBlur(30)); m.paste(src.resize((820, 820), Image.LANCZOS), (102, 102))   # Android safe zone
    m.resize((512, 512), Image.LANCZOS).save(os.path.join(od, 'icon-maskable-512.png'), optimize=True)
except Exception as e:
    print('icons skipped:', e)
# the mobile site: a short page that opens the game in lite mode
open(os.path.join(os.path.dirname(out), 'mobile.html'), 'w', encoding='utf-8').write('<!doctype html><html><head><meta charset="utf-8"><meta name="viewport" content="width=device-width,initial-scale=1"><title>Vice City 3D Mobile</title><meta http-equiv="refresh" content="0;url=index.html?lite"><style>html,body{margin:0;height:100%;background:#050814;color:#fff;font-family:system-ui,sans-serif;display:grid;place-items:center}a{color:#ff83bd}</style></head><body><p>Opening the mobile version… <a href="index.html?lite">tap here</a> if it does not start.</p></body></html>')
print('wrote', out, len(page))
