/*
 * PHONE_HANDSET_V1: the phone, held in your hands in first person.
 * Shared by the browser game (index.html) and the Unity page (WebGLTemplates/ViceCity, copied by make_webgl_template.py).
 * Both pages build their own #phone (status bar, .ph-home app grid, .ph-panel, .ph-homebtn); this file:
 *   - restyles it as a modern handset (wallpaper, Dynamic-Island style notch, app icons, glass panels)
 *   - puts it in the character's hand at the bottom of the screen, raised and lowered with a short animation,
 *     with a drawn right hand (thumb over the screen, fingertips round the left edge) in the character's skin tone
 *   - adds the Camera, Gallery and Settings apps (VCPhoneCam.camera / gallery / settings), which each page wires
 *     into its own app switcher; photos are kept in localStorage ('vc_phone_photos', newest first)
 * The game moves its camera into the character's eyes while the phone is up (PHONE_FP_V1 in index.html,
 * FollowCamera.cs in Unity) unless Settings turns that off (VCPhoneHands.fpEnabled()).
 */
(function () {
  'use strict';
  const LS = { photos: 'vc_phone_photos', wall: 'vc_phone_wall', fp: 'vc_phone_fp' };
  const store = {
    get(k, d) { try { const v = localStorage.getItem(k); return v == null ? d : JSON.parse(v); } catch (e) { return d; } },
    set(k, v) { try { localStorage.setItem(k, JSON.stringify(v)); return true; } catch (e) { return false; } },
  };

  // ---------- wallpapers ----------
  const PALM = 'data:image/svg+xml,' + encodeURIComponent(
    '<svg xmlns="http://www.w3.org/2000/svg" viewBox="0 0 200 300" preserveAspectRatio="xMidYMax slice"><g fill="#120818">' +
    '<path d="M150 300 C147 240 140 190 128 150 L133 149 C146 190 154 240 158 300Z"/>' +
    '<path d="M129 150 C110 132 84 128 62 140 C86 128 110 134 128 147Z"/><path d="M129 150 C118 124 98 110 74 112 C98 114 116 128 127 148Z"/>' +
    '<path d="M130 150 C138 124 158 112 184 116 C160 118 142 130 132 149Z"/><path d="M130 150 C150 136 176 138 196 154 C174 144 152 144 132 152Z"/>' +
    '<path d="M129 149 C126 126 130 104 142 88 C134 106 132 126 132 148Z"/><path d="M128 151 C108 150 92 160 82 178 C96 162 110 156 128 154Z"/>' +
    '<path d="M38 300 C40 262 46 230 56 206 L60 208 C51 232 46 264 46 300Z"/>' +
    '<path d="M57 207 C44 194 26 192 10 200 C26 192 42 196 56 205Z"/><path d="M57 207 C52 190 38 180 22 180 C38 184 50 194 56 205Z"/>' +
    '<path d="M58 207 C66 192 82 186 98 190 C82 190 68 198 60 208Z"/><path d="M58 207 C72 202 88 206 100 216 C86 208 72 208 60 210Z"/>' +
    '<rect x="0" y="282" width="200" height="18"/></g></svg>');
  const WALLS = [
    { n: 'Sunset Strip', css: `url("${PALM}") center bottom/100% auto no-repeat, radial-gradient(circle at 50% 62%, #ffe28a 0 9%, #ff9e5e 9.5% 10.5%, transparent 11%), linear-gradient(180deg,#1b0b33 0%,#4c1a66 30%,#c7337a 58%,#ff7a59 76%,#ffc070 88%,#3a1840 100%)` },
    { n: 'Neon Night', css: `url("${PALM}") center bottom/100% auto no-repeat, repeating-linear-gradient(180deg, transparent 0 14px, #ff4fd822 14px 16px), linear-gradient(180deg,#050816 0%,#141a4a 45%,#3d1d73 72%,#ff3fa4 100%)` },
    { n: 'Ocean Drive', css: `url("${PALM}") center bottom/100% auto no-repeat, linear-gradient(180deg,#59c8ff 0%,#9be3ff 45%,#ffe0b0 62%,#26b5c9 63%,#0d6d8a 100%)` },
    { n: 'Midnight', css: 'radial-gradient(circle at 30% 20%, #2b3c7a 0, transparent 45%), radial-gradient(circle at 80% 70%, #6b2a7a 0, transparent 40%), #0a0d1c' },
  ];

  // ---------- look ----------
  const ICONS = {
    map: '#38d27a,#109b8f', radio: '#ffb347,#ff6a3d', vicefeed: '#ff4fa3,#8b3dff', scooter: '#ffd84a,#ff9a1f', waink: '#3fe0d0,#1678c9',
    texts: '#5ff07a,#16b04a', profile: '#9fb3c8,#4a5f7a', weather: '#6fd0ff,#2f7cf0', jobs: '#e0a25a,#9a5a22', save: '#8f8bff,#4b3fd6',
    close: '#ff6b6b,#c9213a', gps: '#ff6f61,#d62d6b', taxi: '#ffe14a,#e0a800', property: '#5fd3b0,#227a77', camera: '#5a6274,#20242e',
    gallery: '#ffcf5a,#ff5e8a', settings: '#b9c2cf,#5d6675',
  };
  const CSS = `
#phRig{position:fixed;left:57%;bottom:0;z-index:40;pointer-events:none;display:none;--pw:clamp(240px,33vh,340px);width:var(--pw);height:calc(var(--pw)*2.04);transform:translate(-50%,112%) rotate(-3deg);transition:transform .34s cubic-bezier(.2,.9,.25,1.08)}
#phRig.up{display:block}#phRig.raised{transform:translate(-50%,calc(var(--pw)*.06)) rotate(-3deg)}
#phRig.lowering{display:block;transform:translate(-50%,112%) rotate(-4deg);transition:transform .26s cubic-bezier(.5,0,.8,.3)}
#phRig .ph-sway{position:absolute;inset:0;animation:phSway 4.2s ease-in-out infinite}
@keyframes phSway{0%,100%{transform:translate(0,0) rotate(0)}50%{transform:translate(2px,-4px) rotate(.4deg)}}
#phRig svg.ph-hand{position:absolute;left:-70%;top:46.5%;width:240%;height:auto;overflow:visible;pointer-events:none}
#phRig svg.ph-hand.back{z-index:0}#phRig svg.ph-hand.front{z-index:3}
#phRig.lowering #phone,#phRig.up #phone{display:block!important}
#phRig #phone{position:absolute;inset:0;right:auto;top:auto;left:0;transform:none!important;width:var(--pw);height:100%;box-sizing:border-box;z-index:2;pointer-events:auto;
 background:#0b0b10;border:0;border-radius:calc(var(--pw)*.15);padding:calc(var(--pw)*.035);overflow:visible;
 box-shadow:0 0 0 2px #3a3f4c,0 0 0 4px #15171d,0 30px 60px #000c,inset 0 0 0 1px #ffffff14;font-family:-apple-system,"SF Pro Display",system-ui,Arial,sans-serif}
#phRig #phone::before{content:"";position:absolute;right:-6px;top:24%;width:4px;height:13%;border-radius:0 3px 3px 0;background:linear-gradient(90deg,#2a2e38,#4a505e)}
#phRig #phone::after{content:"";position:absolute;left:-6px;top:20%;width:4px;height:8%;border-radius:3px 0 0 3px;background:linear-gradient(270deg,#2a2e38,#4a505e);box-shadow:0 calc(var(--pw)*.2) 0 #343a46}
#phRig #phone .ph-bezel{position:relative;height:100%;box-sizing:border-box;border-radius:calc(var(--pw)*.12);overflow:hidden;padding:calc(var(--pw)*.13) 12px 18px;background:var(--ph-wall);background-color:#140a24;display:flex;flex-direction:column}
#phRig #phone .ph-bezel::before{content:"";position:absolute;left:50%;top:9px;transform:translateX(-50%);width:32%;height:calc(var(--pw)*.08);border-radius:99px;background:#000;z-index:5;box-shadow:inset -10px 0 0 -6px #1a2340}
#phRig #phone .ph-bezel::after{content:"";position:absolute;inset:0;border-radius:inherit;pointer-events:none;background:linear-gradient(125deg,#ffffff16 0%,transparent 30%,transparent 70%,#ffffff08 100%);z-index:6}
#phRig #phone .ph-status{position:absolute;left:0;right:0;top:12px;padding:0 calc(var(--pw)*.09);margin:0;font-size:12px;font-weight:700;color:#fff;text-shadow:0 1px 3px #0008;z-index:4}
#phRig #phone .ph-status b{visibility:hidden}
#phRig #phone .ph-home{grid-template-columns:repeat(4,1fr);gap:12px 4px;padding:4px 0 8px;align-content:start;flex:1;overflow:auto;scrollbar-width:none}
#phRig #phone .ph-home::-webkit-scrollbar{display:none}
#phRig #phone .ph-widget{grid-column:1/-1;margin:2px 4px 8px;padding:12px 14px;border-radius:20px;background:#0a0a1a55;backdrop-filter:blur(10px);-webkit-backdrop-filter:blur(10px);border:1px solid #ffffff22;color:#fff;text-shadow:0 1px 4px #0006}
#phRig #phone .ph-widget .t{font-size:calc(var(--pw)*.17);font-weight:300;letter-spacing:-1px;line-height:1}
#phRig #phone .ph-widget .s{font-size:11px;opacity:.85;margin-top:4px;letter-spacing:.5px}
#phRig #phone .ph-app{background:none;border:0;padding:0;color:#fff;font-size:10px;font-weight:600;text-shadow:0 1px 3px #000a;border-radius:0;white-space:nowrap;overflow:visible;text-overflow:ellipsis;min-width:0}
#phRig #phone .ph-app:hover{background:none;transform:none}
#phRig #phone .ph-app .ico{width:calc(var(--pw)*.17);height:calc(var(--pw)*.17);margin:0 auto 4px;border-radius:calc(var(--pw)*.045);display:grid;place-items:center;font-size:calc(var(--pw)*.088);
 background:linear-gradient(160deg,var(--a),var(--b));box-shadow:0 4px 10px #0007,inset 0 1px 0 #ffffff55;transition:transform .12s}
#phRig #phone .ph-app:hover .ico{transform:scale(1.08)}#phRig #phone .ph-app:active .ico{transform:scale(.94);filter:brightness(.85)}
#phRig #phone .ph-app .badge{position:absolute;margin:-6px 0 0 calc(var(--pw)*.12);min-width:16px;height:16px;padding:0 4px;border-radius:9px;background:#ff3b30;color:#fff;font-size:10px;line-height:16px;font-weight:800;box-sizing:border-box}
#phRig #phone .ph-panel{flex:1;max-height:none;margin:0 -4px;padding:12px 10px;border-radius:20px;background:#0b1020d9;backdrop-filter:blur(14px);-webkit-backdrop-filter:blur(14px);border:1px solid #ffffff1c;scrollbar-width:thin}
#phRig #phone .ph-panel h4{font-size:15px;color:#fff;letter-spacing:.3px}
#phRig #phone .ph-panel button{border-radius:12px}
#phRig #phone .ph-dock{padding-top:10px}#phRig #phone .ph-homebtn{width:38%;height:5px;background:#ffffffcc;box-shadow:0 1px 3px #0008}
/* camera app: the screen shows the view straight through, with a viewfinder on top */
#phRig #phone.ph-cam{background:transparent;box-shadow:0 0 0 2px #3a3f4c,0 0 0 4px #15171d,0 30px 60px #0008,inset 0 0 0 calc(var(--pw)*.037) #0b0b10}
#phRig #phone.ph-cam .ph-bezel{background:transparent;padding-bottom:calc(var(--pw)*.36)}
#phRig #phone.ph-cam .ph-panel{background:transparent;backdrop-filter:none;-webkit-backdrop-filter:none;border:0;padding:0;margin:0;display:flex;flex-direction:column;overflow:hidden}
#phRig .ph-vf{position:relative;flex:1;border-radius:14px;background-image:linear-gradient(#ffffff40,#ffffff40),linear-gradient(#ffffff40,#ffffff40),linear-gradient(#ffffff40,#ffffff40),linear-gradient(#ffffff40,#ffffff40);
 background-size:1px 100%,1px 100%,100% 1px,100% 1px;background-position:33.3% 0,66.6% 0,0 33.3%,0 66.6%;background-repeat:no-repeat}
#phRig .ph-vf .mode{position:absolute;left:0;right:0;top:6px;text-align:center;font-size:11px;font-weight:800;letter-spacing:2px;color:#ffd84a;text-shadow:0 1px 3px #000}
#phRig .ph-vf .focus{position:absolute;left:50%;top:50%;width:54px;height:54px;margin:-27px 0 0 -27px;border:1.5px solid #ffd84a;border-radius:6px;opacity:.8}
#phRig .ph-cambar{display:flex;align-items:center;justify-content:space-between;padding:10px 6px 2px;background:#000a;border-radius:16px;margin-top:8px}
#phRig .ph-cambar .thumb{width:40px;height:40px;border-radius:10px;background:#222 center/cover;border:2px solid #fff;cursor:pointer}
#phRig .ph-cambar .shutter{width:58px;height:58px;border-radius:50%;background:#fff;border:4px solid #000;box-shadow:0 0 0 3px #fff;cursor:pointer;padding:0;margin:0}
#phRig .ph-cambar .shutter:active{transform:scale(.92)}
#phRig .ph-cambar .done{width:40px;height:40px;border-radius:50%;background:#ffffff26;color:#fff;font-size:18px;border:0;cursor:pointer;padding:0;margin:0}
#phRig .ph-grid{display:grid;grid-template-columns:repeat(3,1fr);gap:4px;margin:6px 0}
#phRig .ph-grid div{aspect-ratio:1;background:#222 center/cover;border-radius:6px;cursor:pointer}
#phRig .ph-photo{width:100%;border-radius:10px;display:block;margin:4px 0 8px}
#phRig .ph-walls{display:grid;grid-template-columns:repeat(4,1fr);gap:6px;margin:6px 0}
#phRig .ph-walls div{aspect-ratio:.5;border-radius:8px;cursor:pointer;border:2px solid transparent}
#phRig .ph-walls div.on{border-color:#ff4f9a}
#phRig .ph-toggle{display:flex;justify-content:space-between;align-items:center;gap:8px;background:#0c1a2e;border-radius:12px;padding:10px;margin:6px 0;font-size:12px;color:#dceaff;cursor:pointer}
#phRig .ph-toggle i{flex:none;width:40px;height:24px;border-radius:12px;background:#3a4558;position:relative;transition:background .15s}
#phRig .ph-toggle i::after{content:"";position:absolute;left:3px;top:3px;width:18px;height:18px;border-radius:50%;background:#fff;transition:left .15s}
#phRig .ph-toggle.on i{background:#34c759}#phRig .ph-toggle.on i::after{left:19px}
#phFlash{position:fixed;inset:0;background:#fff;opacity:0;pointer-events:none;z-index:60;transition:opacity .35s}
/* first person: the minimap and crosshair step aside while the phone is up */
body.ph-up #mini,body.ph-up #cross,body.ph-up #prompt{opacity:0!important;transition:opacity .2s}
@media (max-height:560px){#phRig{--pw:clamp(190px,40vh,260px)}}`;

  // ---------- the hand ----------
  function shade(hex, f) {
    const n = parseInt(hex.replace('#', ''), 16), r = n >> 16 & 255, g = n >> 8 & 255, b = n & 255;
    const m = c => Math.max(0, Math.min(255, Math.round(f >= 0 ? c + (255 - c) * f : c * (1 + f))));
    return '#' + [m(r), m(g), m(b)].map(c => c.toString(16).padStart(2, '0')).join('');
  }
  // The phone occupies x 0..100, y 0..204 in hand coordinates; the SVGs cover x -70..170 (240 wide) from y 57 down,
  // placed 38 units lower (top 46.5%) so the thumb rests near the bottom of the screen.
  function handSVG(front, skin, sleeve) {
    const hi = shade(skin, .18), lo = shade(skin, -.28), nail = shade(skin, .45), sl = sleeve || '#3a3f48', slLo = shade(sl, -.35);
    const defs = `<defs><linearGradient id="phSk${front ? 'F' : 'B'}" x1="0" y1="0" x2="1" y2="1"><stop offset="0" stop-color="${hi}"/><stop offset=".55" stop-color="${skin}"/><stop offset="1" stop-color="${lo}"/></linearGradient>
      <linearGradient id="phSl${front ? 'F' : 'B'}" x1="0" y1="0" x2="1" y2="0"><stop offset="0" stop-color="${sl}"/><stop offset="1" stop-color="${slLo}"/></linearGradient></defs>`;
    const g = `url(#phSk${front ? 'F' : 'B'})`;
    let body;
    if (!front) {
      body = // forearm, sleeve cuff and the palm behind the phone's lower right
        `<path d="M96 150 C112 156 130 176 142 206 L168 300 L96 300 C92 262 84 226 74 196 Z" fill="${g}"/>` +
        `<path d="M110 262 L170 250 L184 330 L104 330 Z" fill="url(#phSl${front ? 'F' : 'B'})"/><path d="M108 262 L171 249" stroke="${shade(sl, .25)}" stroke-width="3"/>` +
        `<path d="M40 150 C60 136 92 134 108 150 C120 162 118 196 104 214 C86 232 56 230 40 214 C28 200 28 166 40 150 Z" fill="${g}"/>` +
        // fingers behind the phone, reaching for the left edge
        `<path d="M10 112 C30 106 50 108 60 118 L58 132 C44 126 26 124 8 128 Z" fill="${lo}"/><path d="M8 132 C28 126 50 128 62 138 L60 152 C44 146 26 144 6 148 Z" fill="${lo}"/><path d="M6 152 C26 148 48 150 58 160 L56 174 C42 168 24 166 6 168 Z" fill="${lo}"/>`;
    } else {
      body = // fingertips curling round the left edge
        [118, 138, 158].map((y, i) => `<path d="M-9 ${y} C-12 ${y + 4} -12 ${y + 12} -8 ${y + 16} L1 ${y + 17} C6 ${y + 17} 8 ${y + 13} 8 ${y + 8.5} C8 ${y + 3} 5 ${y - .5} 0 ${y - .5} Z" fill="${g}" stroke="${lo}" stroke-width=".7"/>` +
          `<path d="M2.5 ${y + 3} C5.5 ${y + 3.5} 6 ${y + 12} 3 ${y + 13}" stroke="${nail}" stroke-width="2.2" fill="none" stroke-linecap="round" opacity=".8"/>`).join('') +
        `<path d="M-12 178 C-14 184 -12 192 -6 196 L4 196 C8 194 8 188 5 184 Z" fill="${g}"/>` +
        // thenar (thumb base) round the right edge, then the thumb over the screen
        `<path d="M92 210 C98 190 104 172 112 160 C124 152 132 168 128 186 C122 208 108 222 96 226 Z" fill="${g}"/>` +
        `<path d="M100 178 C92 168 80 156 66 144 C60 139 58 132 62 127 C66 122 74 122 79 127 C92 138 104 150 114 162 Z" fill="${g}" stroke="${lo}" stroke-width=".8"/>` +
        `<path d="M64 131 C67 126 73 126 76 130 C74 134 70 136 66 136 Z" fill="${nail}" opacity=".85"/>` +
        `<path d="M82 150 C86 152 90 156 92 160" stroke="${lo}" stroke-width="1" fill="none" opacity=".6"/>`;
    }
    // the back of the hand is cut where the phone is, so it never shows through the Camera app's see-through screen
    if (!front) body = `<mask id="phCut"><rect x="-80" y="0" width="270" height="360" fill="#fff"/><rect x="0" y="-38" width="100" height="204" rx="15" fill="#000"/></mask><g mask="url(#phCut)">${body}</g>`;
    return `<svg class="ph-hand ${front ? 'front' : 'back'}" viewBox="-70 57 240 290" xmlns="http://www.w3.org/2000/svg">${defs}${body}</svg>`;
  }

  // ---------- rig ----------
  let rig, sway, phone, flash, widget, skin = '#c98e68', sleeve = '#3a3f48', wasOpen = false, lowerT = 0, timer;
  const isOpen = () => !!phone && (phone.classList.contains('on') || phone.style.display === 'block');
  function wallCss() {
    const w = store.get(LS.wall, 0);
    if (typeof w === 'string' && w.startsWith('data:')) return `center/cover no-repeat url("${w}")`;
    return (WALLS[w] || WALLS[0]).css;
  }
  function applyWall() { if (phone) phone.style.setProperty('--ph-wall', wallCss()); }
  function drawHands() {
    if (!sway) return;
    sway.querySelectorAll('svg.ph-hand').forEach(s => s.remove());
    sway.insertAdjacentHTML('afterbegin', handSVG(false, skin, sleeve));
    sway.insertAdjacentHTML('beforeend', handSVG(true, skin, sleeve));
  }
  function decorate() {
    // app icons: emoji inside a coloured tile
    phone.querySelectorAll('.ph-app:not([data-ph])').forEach(a => {
      const c = (ICONS[a.dataset.app] || '#5d6b84,#2b3448').split(',');
      a.style.setProperty('--a', c[0]); a.style.setProperty('--b', c[1]); a.dataset.ph = 1;
    });
    const home = phone.querySelector('.ph-home');
    if (home && !home.querySelector('.ph-widget')) {
      widget = document.createElement('div'); widget.className = 'ph-widget';
      widget.innerHTML = '<div class="t">12:00</div><div class="s">VICE CITY · LEONIDA</div>';
      home.prepend(widget);
    }
  }
  function syncClock() {
    if (!widget || !phone) return;
    const c = phone.querySelector('#phClock'), t = widget.querySelector('.t');
    if (c && t.textContent !== c.textContent) t.textContent = c.textContent;   // only on change: the observer below sees this write
  }
  function build() {
    phone = document.getElementById('phone');
    if (!phone) return false;
    if (rig) return true;
    const st = document.createElement('style'); st.id = 'phHandsetCss'; st.textContent = CSS; document.head.appendChild(st);
    rig = document.createElement('div'); rig.id = 'phRig';
    sway = document.createElement('div'); sway.className = 'ph-sway'; rig.appendChild(sway);
    phone.parentNode.insertBefore(rig, phone); sway.appendChild(phone);
    flash = document.createElement('div'); flash.id = 'phFlash'; document.body.appendChild(flash);
    drawHands(); applyWall(); decorate();
    // the Unity page adds the home screen's apps after the phone exists, the browser page sets display inline
    new MutationObserver(sync).observe(phone, { attributes: true, attributeFilter: ['style', 'class'] });
    new MutationObserver(() => { decorate(); syncClock(); }).observe(phone, { childList: true, subtree: true, characterData: true });
    phone.addEventListener('click', e => { if (e.target.closest('.ph-homebtn')) phone.classList.remove('ph-cam'); });
    sync();
    return true;
  }
  function sync() {
    const open = isOpen();
    if (open === wasOpen) return;
    wasOpen = open; clearTimeout(timer);
    if (open) {
      rig.classList.remove('lowering'); rig.classList.add('up'); decorate(); syncClock();
      requestAnimationFrame(() => requestAnimationFrame(() => rig.classList.add('raised')));
      document.body.classList.add('ph-up');
    } else {
      phone.classList.remove('ph-cam');
      rig.classList.remove('raised', 'up'); rig.classList.add('lowering');
      document.body.classList.remove('ph-up');
      timer = setTimeout(() => rig.classList.remove('lowering'), 280);
    }
  }
  function boot() { if (!build()) setTimeout(boot, 400); }
  if (document.readyState === 'loading') document.addEventListener('DOMContentLoaded', boot); else boot();

  // ---------- shutter sound ----------
  let ac;
  function click() {
    try {
      ac = ac || new (window.AudioContext || window.webkitAudioContext)();
      const n = ac.sampleRate * .09, b = ac.createBuffer(1, n, ac.sampleRate), d = b.getChannelData(0);
      for (let i = 0; i < n; i++) { const t = i / n; d[i] = (Math.random() * 2 - 1) * (t < .35 ? 1 - t / .35 : (t > .5 && t < .7 ? .6 : 0)) * .5; }
      const s = ac.createBufferSource(); s.buffer = b; const g = ac.createGain(); g.gain.value = .35; s.connect(g); g.connect(ac.destination); s.start();
    } catch (e) {}
  }

  // ---------- photos ----------
  const photos = () => store.get(LS.photos, []);
  function savePhoto(url) {
    let list = photos(); list.unshift({ u: url, t: Date.now() }); list = list.slice(0, 18);
    while (list.length && !store.set(LS.photos, list)) list.pop();   // full storage: drop the oldest
  }
  function shrink(src, w, cb) {
    const img = new Image();
    img.onload = () => {
      const h = Math.round(img.height * w / img.width), c = document.createElement('canvas'); c.width = w; c.height = h;
      c.getContext('2d').drawImage(img, 0, 0, w, h); cb(c.toDataURL('image/jpeg', .82));
    };
    img.onerror = () => cb(null); img.src = src;
  }
  const say = (o, t) => { if (o.toast) o.toast(t, 1800); else if (window.toast) window.toast(t, 1800); };

  const VCPhoneCam = {
    // opts: { capture(cb) -> cb(dataURL|null), back(), toast(text) }
    camera(panel, o) {
      phone.classList.add('ph-cam');
      const last = photos()[0];
      panel.innerHTML = `<div class="ph-vf"><div class="mode">PHOTO</div><div class="focus"></div></div>
        <div class="ph-cambar"><div class="thumb" data-g style="${last ? `background-image:url('${last.u}')` : ''}"></div><button class="shutter" data-snap title="Take a photo"></button><button class="done" data-x title="Back">✕</button></div>`;
      const leave = () => { phone.classList.remove('ph-cam'); o.back(); };
      panel.querySelector('[data-x]').onclick = leave;
      panel.querySelector('[data-g]').onclick = () => { phone.classList.remove('ph-cam'); VCPhoneCam.gallery(panel, o); };
      panel.querySelector('[data-snap]').onclick = () => {
        click(); flash.style.transition = 'none'; flash.style.opacity = '.85';
        requestAnimationFrame(() => { flash.style.transition = 'opacity .35s'; flash.style.opacity = '0'; });
        o.capture(url => {
          if (!url) { say(o, 'The camera could not take that photo'); return; }
          shrink(url, 540, small => {
            if (!small) return; savePhoto(small);
            const t = panel.querySelector('[data-g]'); if (t) t.style.backgroundImage = `url('${small}')`;
            say(o, '📸 Saved to Gallery');
          });
        });
      };
    },
    gallery(panel, o) {
      phone.classList.remove('ph-cam');
      const list = photos();
      panel.innerHTML = `<h4>🖼️ GALLERY</h4>` + (list.length ? `<div class="ph-grid">${list.map((p, i) => `<div data-i="${i}" style="background-image:url('${p.u}')"></div>`).join('')}</div>`
        : `<div class="ph-msg">No photos yet. Open Camera and press the shutter: the photo is whatever you're looking at.</div>`) +
        `<button data-cam>📷 Camera</button><button class="alt" data-x>Back</button>`;
      panel.querySelectorAll('[data-i]').forEach(d => d.onclick = () => VCPhoneCam.photo(panel, o, +d.dataset.i));
      panel.querySelector('[data-cam]').onclick = () => VCPhoneCam.camera(panel, o);
      panel.querySelector('[data-x]').onclick = o.back;
    },
    photo(panel, o, i) {
      const list = photos(), p = list[i]; if (!p) { VCPhoneCam.gallery(panel, o); return; }
      const d = new Date(p.t);
      panel.innerHTML = `<h4>🖼️ PHOTO</h4><img class="ph-photo" src="${p.u}" alt="Photo"><div class="ph-msg">Taken ${d.toLocaleDateString()} ${d.toLocaleTimeString([], { hour: '2-digit', minute: '2-digit' })}</div>
        <button data-wall>Set as wallpaper</button><button class="alt" data-del>Delete</button><button class="alt" data-x>Back to Gallery</button>`;
      panel.querySelector('[data-wall]').onclick = () => { if (store.set(LS.wall, p.u)) { applyWall(); say(o, 'Wallpaper set'); } else say(o, 'Not enough storage for that wallpaper'); };
      panel.querySelector('[data-del]').onclick = () => { list.splice(i, 1); store.set(LS.photos, list); VCPhoneCam.gallery(panel, o); };
      panel.querySelector('[data-x]').onclick = () => VCPhoneCam.gallery(panel, o);
    },
    settings(panel, o) {
      phone.classList.remove('ph-cam');
      const w = store.get(LS.wall, 0), fp = VCPhoneHands.fpEnabled();
      panel.innerHTML = `<h4>⚙️ SETTINGS</h4><div class="ph-msg"><b>Wallpaper</b></div>
        <div class="ph-walls">${WALLS.map((x, i) => `<div data-w="${i}" class="${w === i ? 'on' : ''}" title="${x.n}" style='background:${x.css}'></div>`).join('')}</div>
        <div class="ph-msg" style="font-size:11px">Or open a photo in the Gallery and set it as your wallpaper.</div>
        <div class="ph-toggle ${fp ? 'on' : ''}" data-fp><span>First-person view while the phone is out</span><i></i></div>
        <button class="alt" data-x>Back</button>`;
      panel.querySelectorAll('[data-w]').forEach(d => d.onclick = () => { store.set(LS.wall, +d.dataset.w); applyWall(); VCPhoneCam.settings(panel, o); });
      panel.querySelector('[data-fp]').onclick = () => { store.set(LS.fp, !VCPhoneHands.fpEnabled()); VCPhoneCam.settings(panel, o); };
      panel.querySelector('[data-x]').onclick = o.back;
    },
    count: () => photos().length,
  };
  const VCPhoneHands = {
    // skin and sleeve colours as numbers (0xc98e68) or '#rrggbb'
    setLook(sk, sl) {
      const hx = v => typeof v === 'number' ? '#' + v.toString(16).padStart(6, '0') : v;
      const ns = hx(sk) || skin, nl = hx(sl) || sleeve;
      if (ns === skin && nl === sleeve) return; skin = ns; sleeve = nl; drawHands();
    },
    fpEnabled: () => store.get(LS.fp, true) !== false,
    badge(app, n) {
      if (!phone) return; const a = phone.querySelector(`.ph-app[data-app="${app}"] .ico`); if (!a) return;
      let b = a.querySelector('.badge'); if (!n) { if (b) b.remove(); return; }
      if (!b) { b = document.createElement('span'); b.className = 'badge'; a.appendChild(b); } b.textContent = n;
    },
  };
  window.VCPhoneCam = VCPhoneCam; window.VCPhoneHands = VCPhoneHands;
})();
