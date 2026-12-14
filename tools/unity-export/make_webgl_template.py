# Builds unity/Assets/WebGLTemplates/ViceCity/index.html: a full-window Unity page that carries the browser game's
# own HUD (the CSS from index.html and the same HUD markup), driven from C# through Plugins/WebGL/HudBridge.jslib.
import re, os
root = os.path.dirname(os.path.dirname(os.path.dirname(os.path.abspath(__file__))))
src = open(os.path.join(root, 'index.html'), encoding='utf-8').read()
head = src[:src.index('</head>')]
css = '\n'.join(re.findall(r'<style[^>]*>(.*?)</style>', head, re.S))
help_lines = ['WASD · Move / drive', 'Mouse · Look around · LMB shoot', '1–5 / Mouse wheel · Weapons', 'E · Enter/use · doors · shops',
              'R · Rob the register (inside, armed)', 'Shift · Run · Space · Jump/handbrake']
markup = '''
<div id="hud" class="panel"><b style="color:#ff83bd;letter-spacing:2px">VICE CITY</b> · <span id="char">JASON</span><br>Cash: $<span id="cash">500</span>　Time: <span id="time">08:00</span><br>Vehicle: <span id="vehicle">On foot</span><br>Rep: <span id="rep">0</span> · Profile: <span id="profile">Pro</span>
<div class="vital-head"><span>HEALTH</span><span id="hpValue">100 / 100</span></div><div id="healthTrack" class="vital-track"><i id="hpTrail"></i><i id="hpb"></i></div><div id="regenStatus">Healthy</div><div class="vital-head armor-head"><span>ARMOR</span><span id="armorValue">0 / 100</span></div><div class="vital-track armor-track" id="armorTrack"><i id="arb" style="width:0"></i></div>
<div id="stars">★★★★★★</div><div id="heat"></div><div id="wpn">Fists</div><small id="zone"></small>
<div id="vcAlcoholHUD" style="margin-top:7px;padding-top:4px"><button id="vcAlcoholBag" style="padding:4px 8px;font-size:10px;margin:0">Drinks inventory [I]</button></div></div>
<div id="goal" class="panel"><b style="color:#ffe17a" id="mtitle">OBJECTIVE</b><br><span id="objective"></span></div>
<div id="controlsDock"><div id="speedo"><svg class="sp-svg" viewBox="0 0 200 178" aria-hidden="true"><defs><linearGradient id="spGrad" x1="0" y1="0" x2="1" y2="0"><stop offset="0" stop-color="#3fd1c4"/><stop offset=".55" stop-color="#ff9e4f"/><stop offset="1" stop-color="#ff3d6e"/></linearGradient><filter id="spGlow" x="-30%" y="-30%" width="160%" height="160%"><feGaussianBlur stdDeviation="2" result="b"/><feMerge><feMergeNode in="b"/><feMergeNode in="SourceGraphic"/></feMerge></filter></defs><path id="spTrack" class="sp-track"/><path id="spFill" class="sp-fill"/><g id="spTicks"></g><g id="spNeedle"><polygon class="sp-needle" points="100,92.5 166,96 100,99.5 92,96"/></g><circle class="sp-hub" cx="100" cy="96" r="13"/><text id="spdGear" x="100" y="96.5">N</text><text id="spd" x="100" y="160">0</text><text id="spdMph" class="sp-unit" x="100" y="174">MPH</text></svg><div class="sp-bars"><div class="sp-bar">FUEL<b><span id="spFuel"></span></b></div><div class="sp-bar">CAR<b><span id="spHp"></span></b></div></div></div><div id="vehiclePanel"><div class="vehicle-panel-head"><b>MY VEHICLES</b><button id="vehicleClose" class="alt">×</button></div><div id="vehicleList"></div></div><div class="controls-actions"><button id="controlsToggle" type="button">CONTROLS ▾</button><button id="vehicleToggle" class="vehicle-toggle">🚘 VEHICLES</button></div><div id="help" class="panel" hidden>''' + '<br>'.join(help_lines) + '''</div></div>
<div id="toast"></div><div id="prompt"></div>
'''
page = '''<!DOCTYPE html>
<html lang="en-us">
<head>
<meta charset="utf-8">
<meta name="viewport" content="width=device-width, height=device-height, initial-scale=1.0, user-scalable=no, shrink-to-fit=yes">
<title>{{{ PRODUCT_NAME }}}</title>
<style>
''' + css + '''
/* Unity page: the game fills the window, the HUD sits on top */
html,body{background:#000;width:100%;height:100%}
#unity-canvas{position:fixed;inset:0;width:100vw;height:100vh;display:block;outline:none}
#vcLoad{position:fixed;inset:0;display:flex;flex-direction:column;align-items:center;justify-content:center;gap:18px;background:linear-gradient(160deg,#2a1748,#b4447c 55%,#f6a25e);z-index:100;font-family:system-ui,Arial,sans-serif}
#vcLoad b{font-size:34px;letter-spacing:6px;color:#fff;text-shadow:0 4px 18px #0008}
#vcLoadBar{width:min(360px,70vw);height:8px;border-radius:6px;background:#ffffff33;overflow:hidden}#vcLoadBar i{display:block;height:100%;width:0;background:#fff;border-radius:6px}
body.vc-loading #hud,body.vc-loading #controlsDock,body.vc-loading #goal{display:none}
#hud,#goal,#controlsDock,#toast,#prompt{z-index:20}
</style>
</head>
<body class="vc-loading">
<canvas id="unity-canvas" tabindex="-1"></canvas>
''' + markup + '''
<div id="vcLoad"><b>VICE CITY</b><div id="vcLoadBar"><i></i></div></div>
<script>
const $=s=>document.querySelector(s);
// ---- the browser game's notices (toast) and speedometer, unchanged
function notificationPresentation(text){
 if(/wanted level:|speeding reported|manhunt/i.test(text))return ['error','POLICE ALERT'];
 if(/failed|busted|wasted|out of ammo/i.test(text))return ['error','ALERT'];
 if(/slow down|not enough|cannot|can't|please wait|costs|blocked|locked/i.test(text))return ['warning','WARNING'];
 if(/saved|purchased|bought|completed|you lost the cops|wanted level dropped|heat cleared|repaired|resprayed|received/i.test(text))return ['success','SUCCESS'];
 return ['info','UPDATE'];
}
function toast(msg,ms=3200){
 const container=$('#toast');if(!container)return;const text=String(msg==null?'':msg);if(!text)return;const number=Number(ms),duration=Number.isFinite(number)?Math.max(0,number):3200,[tone,label]=notificationPresentation(text),card=document.createElement('div'),heading=document.createElement('strong'),copy=document.createElement('span');
 card.className='vc-notice';card.dataset.tone=tone;card.style.setProperty('--notice-duration',duration+'ms');heading.className='vc-notice-label';heading.textContent=label;copy.className='vc-notice-copy';copy.textContent=text;card.append(heading,copy);
 const queue=toast._q||(toast._q=[]),record={card,timer:null};const remove=()=>{clearTimeout(record.timer);card.remove();const i=queue.indexOf(record);if(i>=0)queue.splice(i,1);};record.remove=remove;queue.push(record);container.prepend(card);while(queue.length>4)queue[0].remove();
 record.timer=setTimeout(()=>{card.classList.add('vc-notice-out');record.timer=setTimeout(remove,180);},duration);
}
const SPD={cx:100,cy:96,r:80,a0:150,sweep:240,max:0,len:80*240*Math.PI/180,last:{}};
const spPt=(ang,r)=>{const a=ang*Math.PI/180;return[(SPD.cx+r*Math.cos(a)).toFixed(1),(SPD.cy+r*Math.sin(a)).toFixed(1)]};
(function(){const [x0,y0]=spPt(SPD.a0,SPD.r),[x1,y1]=spPt(SPD.a0+SPD.sweep,SPD.r),d=`M${x0} ${y0}A${SPD.r} ${SPD.r} 0 1 1 ${x1} ${y1}`;
 const tr=$('#spTrack'),fi=$('#spFill');tr.setAttribute('d',d);fi.setAttribute('d',d);fi.style.strokeDasharray=SPD.len;fi.style.strokeDashoffset=SPD.len})();
function speedoScale(max,step,maj){if(SPD.max===max)return;SPD.max=max;let h='';
 for(let v=0;v<=max+.1;v+=step){const f=v/max,ang=SPD.a0+SPD.sweep*f,isM=v%maj===0,red=f>.84?' red':'';const [ax,ay]=spPt(ang,SPD.r-9),[bx,by]=spPt(ang,SPD.r-(isM?18:14));
  h+=`<line class="sp-tick${isM?' maj':''}${red}" x1="${ax}" y1="${ay}" x2="${bx}" y2="${by}"/>`;if(isM){const [lx,ly]=spPt(ang,SPD.r-29);h+=`<text class="sp-lab${red}" x="${lx}" y="${ly}">${v}</text>`}}
 $('#spTicks').innerHTML=h}
function updateSpeedo(c){const km=Math.max(0,Math.round(c.speed*3.6)),mph=Math.max(0,Math.round(c.speed*2.23694));
 const max=Math.max(80,Math.ceil(c.top*2.23694*1.05/20)*20);speedoScale(max,max>160?20:10,max>160?40:20);
 const f=Math.min(1,mph/SPD.max),L=SPD.last;
 if(L.km!==mph){L.km=mph;$('#spd').textContent=mph;$('#spd').classList.toggle('hot',f>.84);
  $('#spFill').style.strokeDashoffset=(SPD.len*(1-f)).toFixed(1);$('#spNeedle').style.transform=`rotate(${(SPD.a0+SPD.sweep*f).toFixed(1)}deg)`}
 const gear=c.rev?'R':km<1?'N':km<25?'1':km<50?'2':km<85?'3':km<125?'4':'5';if(L.gear!==gear){L.gear=gear;$('#spdGear').textContent=gear}
 const fuel=Math.round(Math.max(0,Math.min(100,c.fuel))),hp=Math.round(Math.max(0,Math.min(100,c.hp)));
 if(L.fuel!==fuel){L.fuel=fuel;const e=$('#spFuel');e.style.width=fuel+'%';e.classList.toggle('low',fuel<20)}
 if(L.hp!==hp){L.hp=hp;const e=$('#spHp');e.style.width=hp+'%';e.classList.toggle('low',hp<30)}}
// ---- state pushed from the game (HudBridge.cs): same fields updateHUD() writes in the browser game
let vcLast='';
window.vcHud=function(json){if(json===vcLast)return;vcLast=json;const s=JSON.parse(json);
 $('#char').textContent=s.char;$('#cash').textContent=s.cash;$('#time').textContent=s.time;$('#vehicle').textContent=s.vehicle;$('#rep').textContent=s.rep;$('#profile').textContent=s.profile;
 $('#hpValue').textContent=Math.ceil(s.hp)+' / 100';$('#hpb').style.width=Math.max(0,s.hp)+'%';$('#hpTrail').style.width=Math.max(0,s.trail)+'%';
 $('#healthTrack').classList.toggle('low-health',s.hp<=25);$('#hpb').style.background=s.hp<=25?'linear-gradient(90deg,#e34b58,#ff9a75)':'linear-gradient(90deg,#25ba86,#8df3ba)';$('#regenStatus').textContent=s.regen;
 $('#armorValue').textContent=Math.ceil(s.armor)+' / 100';$('#arb').style.width=s.armor+'%';
 let st='';for(let i=0;i<6;i++)st+=i<s.wanted?'<b>★</b>':'★';$('#stars').innerHTML=st;$('#stars').className=s.flash?'flash':'';
 $('#wpn').textContent=s.wpn;$('#zone').textContent=s.zone;
 const g=$('#goal');if(s.objText){$('#mtitle').textContent=s.objTitle||'OBJECTIVE';$('#objective').textContent=s.objText;g.classList.add('on')}else g.classList.remove('on');
 const p=$('#prompt');if(s.prompt){p.textContent=s.prompt;p.style.display='block'}else p.style.display='none';
 const sp=$('#speedo');sp.style.display=s.car?'block':'none';
 vcVehicles=s.owned||'';};
window.vcCar=function(json){const c=JSON.parse(json);if(c)updateSpeedo(c)};
window.vcToast=toast;
let vcVehicles='';
$('#controlsToggle').onclick=e=>{const panel=$('#help'),open=panel.hidden;panel.hidden=!open;e.target.textContent=open?'CONTROLS ▴':'CONTROLS ▾';$('#unity-canvas').focus()};
$('#vehicleToggle').onclick=()=>{const panel=$('#vehiclePanel'),on=panel.style.display!=='block';panel.style.display=on?'block':'none';
 $('#vehicleList').innerHTML=vcVehicles?'<div class="vehicle-entry"><b>'+vcVehicles.replace(/[<&]/g,'')+'</b><br><small>Parked where you left it</small></div>':'<div class="vehicle-empty">No saved vehicles yet. Drive a car and it stays parked for you.</div>';$('#unity-canvas').focus()};
$('#vehicleClose').onclick=()=>{$('#vehiclePanel').style.display='none';$('#unity-canvas').focus()};
$('#vcAlcoholBag').onclick=()=>{toast('Your drinks inventory is empty',2200);$('#unity-canvas').focus()};
// ---- Unity loader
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
script.onload=()=>{createUnityInstance(canvas,config,p=>{$('#vcLoadBar i').style.width=100*p+'%'}).then(u=>{window.unityInstance=u;$('#vcLoad').remove();document.body.classList.remove('vc-loading');canvas.focus()}).catch(m=>alert(m))};
document.body.appendChild(script);
</script>
</body>
</html>
'''
out = os.path.join(root, 'unity/Assets/WebGLTemplates/ViceCity/index.html')
os.makedirs(os.path.dirname(out), exist_ok=True)
open(out, 'w', encoding='utf-8').write(page)
print('wrote', out, len(page))
