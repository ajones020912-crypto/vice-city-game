/*
 * The browser game's phone, for the Unity page (copied to WebGLTemplates/ViceCity/phone.js by make_webgl_template.py).
 * Same handset, home screen and apps as index.html: Map, Radio, ViceFeed, Scooter Bros, WAINK, Texts, Profile,
 * Weather, Jobs, Save and Lock, plus GPS, Taxi and Property for the Unity version's extras.
 * Phone.cs sends the game state (window.vcPhone) while the phone is open; apps answer with
 * unityInstance.SendMessage('Phone', 'Cmd', 'name[:arg]').
 * phone-handset.js (the browser game's js/phone-handset.js) draws it held in the character's hand in first person and
 * provides Camera, Gallery and Settings; a photo is taken by Phone.cs ('photo'), which answers with window.vcPhonePhoto.
 */
(function () {
  'use strict';
  const CSS = `
#phone{position:fixed;right:18px;top:50%;transform:translateY(-50%);width:268px;background:linear-gradient(165deg,#0b1220 0%,#121c30 55%,#0a1422 100%);border:3px solid #2a3a55;border-radius:28px;padding:0;display:none;pointer-events:auto;z-index:40;box-shadow:0 12px 40px #000c,inset 0 0 0 2px #ff4f9a55;overflow:hidden;font-family:system-ui,Arial,sans-serif;user-select:none}
#phone.on{display:block}
#phone .ph-bezel{padding:14px 12px 16px}
#phone .ph-status{display:flex;justify-content:space-between;align-items:center;font-size:11px;color:#9fc0e0;margin-bottom:8px;padding:0 4px}
#phone .ph-status b{color:#fff}
#phone .ph-home{display:grid;grid-template-columns:1fr 1fr 1fr;gap:10px;padding:4px 2px 8px}
#phone .ph-app{background:#162338;border:1px solid #ffffff18;border-radius:16px;padding:12px 6px 10px;text-align:center;cursor:pointer;transition:background .15s,transform .1s;color:#e8f0ff;font-size:11px;line-height:1.25}
#phone .ph-app:hover{background:#1e3050;transform:scale(1.04)}
#phone .ph-app .ico{font-size:22px;display:block;margin-bottom:4px}
#phone .ph-panel{display:none;padding:4px 2px 8px;max-height:340px;overflow:auto}
#phone .ph-panel.on{display:block}
#phone .ph-panel h4{margin:0 0 8px;color:#ff83bd;font-size:13px;letter-spacing:1px}
#phone .ph-panel .row{display:flex;justify-content:space-between;align-items:center;background:#0c1a2e;border-radius:10px;padding:8px 10px;margin:5px 0;gap:8px;text-align:left;color:#dceaff;font-size:12px}
#phone .ph-panel button{background:#ff4f9a;color:#fff;border:0;border-radius:9px;padding:8px 12px;font-weight:bold;font-size:12px;cursor:pointer;margin:3px 0;width:100%}
#phone .ph-panel button.alt{background:#2c4a73}
#phone .ph-panel button:hover{background:#ff6aae}
#phone .ph-panel button.alt:hover{background:#3a5f94}
#phone .ph-msg{background:#0c1a2e;border-radius:10px;padding:8px 10px;margin:6px 0;font-size:12px;line-height:1.4;color:#cfe0f5}
#phone .ph-msg .from{color:#ff83bd;font-weight:bold;font-size:11px;margin-bottom:2px}
#phone .social-post{background:linear-gradient(145deg,#10233a,#0b192b);border:1px solid #ffffff18;border-radius:12px;padding:9px;margin:7px 0;color:#dceaff}
#phone .social-top{display:flex;align-items:center;gap:7px;margin-bottom:6px}
#phone .social-avatar{width:29px;height:29px;border-radius:50%;display:grid;place-items:center;background:linear-gradient(135deg,#ff4f9a,#4b8dce);font-size:16px;flex:none}
#phone .social-name{font-size:11px;font-weight:800;color:#fff}
#phone .social-handle{font-size:9px;color:#8fa9c7}
#phone .social-copy{font-size:11px;line-height:1.4;color:#d7e4f5}
#phone .social-photo{height:65px;border-radius:8px;margin:7px 0;display:grid;place-items:center;font-size:30px;background:linear-gradient(135deg,#234b68,#17263b);border:1px solid #ffffff16}
#phone .social-meta{font-size:9px;color:#819ab8;margin:5px 0}
#phone .social-actions{display:flex;align-items:center;gap:6px}
#phone .social-actions button{width:auto;flex:1;margin:0;padding:6px 4px;font-size:10px}
#phone .social-actions button.liked{background:#b83270}
#phone .social-refresh{background:#2c4a73!important}
#phone .ph-dock{display:flex;justify-content:center;padding-top:6px}
#phone .ph-homebtn{width:36px;height:5px;background:#ffffff44;border-radius:4px;cursor:pointer}
@media (max-height:620px){#phone{transform:translateY(-50%) scale(.85);transform-origin:right center}}`;
  const APPS = [['map', '🗺️', 'Map'], ['radio', '📻', 'Radio'], ['vicefeed', '📱', 'ViceFeed'], ['scooter', '🛵', 'Scooter Bros'], ['waink', '🔍', 'WAINK'],
    ['texts', '💬', 'Texts'], ['profile', '👤', 'Profile'], ['weather', '🌤', 'Weather'], ['jobs', '💼', 'Jobs'], ['gps', '📍', 'GPS'], ['taxi', '🚕', 'Taxi'],
    ['property', '🏢', 'Property'], ['camera', '📷', 'Camera'], ['gallery', '🖼️', 'Gallery'], ['settings', '⚙️', 'Settings'], ['save', '💾', 'Save'], ['close', '✖️', 'Lock']];
  let S = null, root, home, panel, app = null, feed = null, shot = null, fpSent = null;
  const CAM = ['camera', 'gallery', 'settings'];   // drawn by phone-handset.js, not by render()
  const SKIN = { jason: [0xc98e68, 0x626a68], lucia: [0x845135, 0x151619] };
  const esc = t => String(t == null ? '' : t).replace(/[&<>"]/g, c => ({ '&': '&amp;', '<': '&lt;', '>': '&gt;', '"': '&quot;' }[c]));
  const cmd = c => { try { window.unityInstance && window.unityInstance.SendMessage('Phone', 'Cmd', c); } catch (e) {} };
  const title = s => String(s || '').toLowerCase().replace(/\b\w/g, c => c.toUpperCase());

  function build() {
    if (root) return;
    const st = document.createElement('style'); st.textContent = CSS; document.head.appendChild(st);
    root = document.createElement('div'); root.id = 'phone';
    root.innerHTML = `<div class="ph-bezel"><div class="ph-status"><span id="phClock">12:00</span><b>VICE CITY</b><span id="phBatt">🔋 100%</span></div>
      <div class="ph-home">${APPS.map(([k, i, n]) => `<div class="ph-app" data-app="${k}"><span class="ico">${i}</span>${n}</div>`).join('')}</div>
      <div class="ph-panel"></div><div class="ph-dock"><div class="ph-homebtn" title="Home"></div></div></div>`;
    document.body.appendChild(root);
    home = root.querySelector('.ph-home'); panel = root.querySelector('.ph-panel');
    root.querySelectorAll('.ph-app').forEach(el => el.onclick = () => open(el.dataset.app));
    root.querySelector('.ph-homebtn').onclick = goHome;
    // keep the game from reacting to clicks and keys aimed at the phone
    ['pointerdown', 'mousedown', 'wheel'].forEach(ev => root.addEventListener(ev, e => e.stopPropagation()));
  }
  function goHome() { app = null; feed = null; home.style.display = 'grid'; panel.classList.remove('on'); panel.innerHTML = ''; }
  const back = () => `<button class="alt" data-back>Back</button>`;
  function wire() {
    panel.querySelectorAll('[data-back]').forEach(b => b.onclick = goHome);
    panel.querySelectorAll('[data-cmd]').forEach(b => b.onclick = () => cmd(b.dataset.cmd));
  }

  function open(a) {
    if (a === 'close') { cmd('close'); return; }
    if (a === 'map') { cmd('map'); return; }
    app = a; home.style.display = 'none'; panel.classList.add('on');
    if (CAM.includes(a)) {
      if (!window.VCPhoneCam) { goHome(); return; }
      window.VCPhoneCam[a](panel, { back: goHome, toast: t => cmd('toast:' + t),
        capture: cb => { shot = cb; cmd('photo'); setTimeout(() => { if (shot === cb) { shot = null; cb(null); } }, 4000); } });
      return;
    }
    render();
  }
  // Phone.cs answers 'photo' with the frame as a JPEG data URL (or '' when it could not read the screen)
  window.vcPhonePhoto = url => { const f = shot; shot = null; if (f) f(url || null); };

  function render() {
    if (!app || !S || CAM.includes(app)) return;
    const scroll = panel.scrollTop; let h = '';
    switch (app) {
      case 'radio':
        h = `<h4>📻 RADIO</h4><div class="ph-msg">Stations play while you're in a vehicle. Q cycles them, hold Q for the wheel.</div>` +
          S.radio.map((s, i) => `<button class="${S.station === i ? '' : 'alt'}" data-cmd="radio:${i}" ${s.x ? 'style="opacity:.45"' : ''}>${esc(s.n)}${s.g ? ' · ' + esc(s.g) : ''}</button>`).join('') + back();
        break;
      case 'vicefeed': h = viceFeed(); break;
      case 'scooter':
        h = `<h4>🛵 SCOOTER BROS</h4><div class="ph-msg">Call your personal vehicle. $40 delivery fee. Repaired on delivery.</div>` +
          (S.owned ? `<div class="row"><span>On file</span><b>${esc(S.owned)}</b></div>` : `<div class="ph-msg">No personal vehicle registered yet. Drive something and it's yours.</div>`) +
          `<button data-cmd="scooter">Request delivery — $40</button>` + back();
        break;
      case 'waink':
        h = S.scan ? `<h4>🔍 WAINK SCAN</h4><div class="row"><span>${esc(S.scan.n)}</span><b>$${S.scan.value}</b></div><div class="ph-msg">Accessible vehicle<br>No active tracker<br>Condition ${S.scan.hp}%</div>` + back()
          : `<h4>🔍 WAINK</h4><div class="ph-msg">No vehicle in scan range. Walk up to a parked car.</div>` + back();
        break;
      case 'texts': {
        const me = title(S.char), partner = me === 'Lucia' ? 'Jason' : 'Lucia';
        const msgs = [
          { from: partner, t: "You still out there? Don't do anything stupid." },
          { from: partner, t: S.wanted > 0 ? 'Cops are looking for us. Change clothes or get a respray.' : 'Quiet night. Maybe grab a meal at the Burger Shack.' },
          { from: 'Marisol', t: S.story ? `"${esc(S.story)}" is ready when you are. Come find me.` : 'Take some time off. You earned it.', btn: S.story ? 'story' : null },
          { from: 'Pim', t: S.wanted > 0 ? (S.pim ? 'I can wipe a star off your record. $400.' : 'The police radio needs a few minutes. Call back later.') : "You're clean. Keep it that way.", btn: S.wanted > 0 && S.pim ? 'pim' : null },
          { from: 'Scooter Bros', t: 'Your ride is registered. Tap Scooter Bros anytime for delivery.' },
          { from: 'Leonida PD', t: S.wanted > 1 ? 'Several units are searching your last known area.' : 'No active warrants on file. Stay clean.' },
        ];
        h = `<h4>💬 TEXTS</h4>` + msgs.map(m => `<div class="ph-msg"><div class="from">${m.from}</div>${m.t}${m.btn === 'story' ? '<button data-cmd="story">Mark it on GPS</button>' : m.btn === 'pim' ? '<button data-cmd="pim">Pay Pim $400</button>' : ''}</div>`).join('') + back();
        break;
      }
      case 'profile':
        h = `<h4>👤 CRIMINAL PROFILE</h4>
          <div class="row"><span>Character</span><b>${esc(title(S.char))}</b></div>
          <div class="row"><span>Profile</span><b>${esc(S.profile || 'Professional')}</b></div>
          <div class="row"><span>Wanted</span><b>${'★'.repeat(S.wanted) || 'None'}</b></div>
          <div class="row"><span>Rep</span><b>${S.rep} · ${esc(S.tier)}</b></div>
          <div class="row"><span>Missions done</span><b>${S.missions}</b></div>
          <div class="row"><span>Cash</span><b>$${Number(S.cash).toLocaleString()}</b></div>` + back();
        break;
      case 'weather': {
        const label = { clear: 'Clear skies', cloudy: 'Cloudy', rain: 'Rain', storm: 'Tropical storm', fog: 'Coastal fog' }[S.weather] || S.weather;
        h = `<h4>🌤 WEATHER</h4><div class="ph-msg"><b>${esc(label)}</b><br>Rain intensity: ${S.rain}%<br>Next change in ~${S.next}s</div>` + back();
        break;
      }
      case 'jobs':
        h = `<h4>💼 JOBS</h4>
          <div class="ph-msg"><div class="from">🚕 Taxi</div>Get in a taxi and press J. Pick up fares and beat the meter; streaks pay a bonus.</div>
          <div class="ph-msg"><div class="from">🚑 Paramedic</div>Get in a van and press J. Rush patients to the hospital.</div>
          <div class="ph-msg"><div class="from">📦 Courier</div>Any other vehicle, press J: three deliveries against the clock.</div>
          <div class="ph-msg"><div class="from">🏁 Street races</div>Drive into a cyan ring to race three drivers through the checkpoints.<button data-cmd="race">Mark the nearest race</button></div>` + back();
        break;
      case 'gps':
        h = `<h4>📍 GPS</h4>` + (S.waypoint ? `<div class="row"><span>Heading to</span><b>${esc(S.waypoint)}</b></div><button class="alt" data-cmd="clearwp">Clear waypoint</button>` : '') +
          (S.story ? `<button data-cmd="story">Next job: ${esc(S.story)}</button>` : '') +
          S.places.map((p, i) => `<button class="alt" data-cmd="gps:${i}">${esc(p.n)} · ${p.km} km</button>`).join('') + back();
        break;
      case 'taxi':
        h = `<h4>🚕 TAXI</h4><div class="ph-msg">A cab takes you there. Get out of your vehicle first; no cab stops while the police are after you.</div>` +
          S.places.map((p, i) => `<button class="alt" data-cmd="taxi:${i}">${esc(p.n)} · $${p.fare}</button>`).join('') + back();
        break;
      case 'property': {
        const income = S.props.filter(p => p.own && !p.garage).reduce((a, p) => a + p.income, 0);
        h = `<h4>🏢 PROPERTY</h4><div class="row"><span>Daily income</span><b>$${income.toLocaleString()}</b></div><div class="ph-msg">Paid every morning at 6:00. Walk up to a green marker to buy.</div>` +
          S.props.map((p, i) => `<button class="${p.own ? '' : 'alt'}" data-cmd="prop:${i}">${esc(p.n)} · ${p.own ? (p.garage ? 'yours · keeps a car' : 'yours · $' + p.income + '/day') : 'for sale $' + p.price.toLocaleString()}</button>`).join('') + back();
        break;
      }
      case 'save':
        h = `<h4>💾 SAVE</h4><div class="ph-msg">Writes progress to this browser. Story missions restart from the beginning.</div><button data-cmd="save">Quick Save</button>` + back();
        break;
      default: goHome(); return;
    }
    panel.innerHTML = h; panel.scrollTop = scroll; wire();
    if (app === 'vicefeed') wireFeed();
  }

  // ---- ViceFeed: the browser game's local social feed, with the same people and posts
  function viceFeed() {
    if (!feed) {
      const names = ['Mia Solis', 'Dre Williams', 'Tony Rivas', 'Kayla Brooks', 'Rico Vega', 'Jasmine Cole', 'Marco Diaz', 'Tasha Reed', 'Eddie Cruz', 'Nina Flores', 'Big Al', 'Skye Morgan', 'Luis Torres', 'Bree Carter'];
      const handles = ['@miamood', '@dreonthego', '@tonyrides', '@kaylac', '@ricov', '@jazzlife', '@marco305', '@tashatalks', '@eddiecruz', '@ninaf', '@bigal305', '@skyem', '@luist', '@breeb'];
      const avatars = ['🌴', '🛹', '🚗', '🌺', '🕶️', '🎧', '🏖️', '📸', '🌆', '🧢', '🍔', '🛥️', '🎤', '✨'];
      const ideas = [
        ['🌴', "Beach check: the water is looking unreal today. Who's heading down to the shore?"], ['🚗', 'Ocean Drive is packed again. Took me forever to get across town.'],
        ['🍔', 'Late-night burger run. This place never disappoints.'], ['🌆', 'Sunset over the skyline is something else. Vice City, you are ridiculous.'],
        ['🎶', 'Heard a new track on the radio and now it is stuck in my head.'], ['🛥️', 'Boats everywhere by the marina today. Living the good life.'],
        ['🌧️', 'Weather switched up fast. Should have brought a jacket.'], ['🛍️', 'Found a little shop downtown with some seriously good stuff.'],
        ['🏀', 'Pickup game at the park. We need a rematch tomorrow.'], ['☕', 'Coffee first, questions later. Good morning, VC.'],
        ['📸', 'Found the perfect spot for a photo. Keeping this one for the memories.'], ['🚦', 'Why does every light turn red when I am in a hurry?'],
        ['🎣', 'Quiet afternoon by the water. Exactly what I needed.'], ['🎉', 'Everybody is out tonight. The whole city has a different energy.'],
        ['🐊', 'Pretty sure I just saw a gator near the canal. Florida is Florida.'], ['📰', 'Local chatter is wild today. Everybody has a story.'],
        ['🌀', 'That new roundabout downtown with the sail sculpture? Obsessed.'], ['🏍️', 'Someone just pulled a wheelie down the whole bayfront drive. Legend.'],
      ];
      const ctx = [];
      if (S.wanted > 0) ctx.push(['🚓', 'Police activity has everyone talking. Maybe avoid the busy streets for a bit.']);
      if (S.weather === 'rain' || S.weather === 'storm') ctx.push(['🌧️', 'Rain is coming down hard. Roads are getting slick out there.']);
      if (S.weather === 'fog') ctx.push(['🌫️', 'Coastal fog rolled in. Can barely see the skyline.']);
      if (S.inCar) ctx.push(['🚘', 'Just saw a sweet ride cruising around town. Vice City has taste.']);
      if (S.hour >= 18 || S.hour < 5) ctx.push(['🌃', 'Vice City after dark hits different. Where is everybody going tonight?']);
      if (S.wanted >= 3) ctx.push(['🚨', 'Helicopters overhead and sirens all over. Something big must be happening.']);
      const pool = ideas.concat(ctx), picked = [];
      while (pool.length && picked.length < 8) picked.push(pool.splice(Math.floor(Math.random() * pool.length), 1)[0]);
      const order = names.map((_, i) => i).sort(() => Math.random() - .5);
      feed = picked.map((p, i) => ({ emoji: p[0], copy: p[1], name: names[order[i]], handle: handles[order[i]], avatar: avatars[order[i]], mins: 1 + Math.floor(Math.random() * 58), likes: 12 + Math.floor(Math.random() * 480), liked: false }));
    }
    return `<h4>📱 VICEFEED <span style="float:right;color:#8fa9c7;font-size:9px">LIVE IN VC</span></h4><div class="ph-msg">What's happening around Vice City? New local posts each time you open this feed.</div>` +
      feed.map((p, i) => `<article class="social-post"><div class="social-top"><div class="social-avatar">${p.avatar}</div><div><div class="social-name">${p.name}</div><div class="social-handle">${p.handle} · ${p.mins}m ago</div></div></div><div class="social-copy">${p.copy}</div><div class="social-photo">${p.emoji}</div><div class="social-meta">${p.likes} likes · ${2 + Math.floor(p.likes / 19)} comments</div><div class="social-actions"><button class="${p.liked ? 'liked' : 'alt'}" data-like="${i}">${p.liked ? '♥ Liked' : '♡ Like'}</button><button class="alt" data-comment="${i}">💬 Comment</button></div></article>`).join('') +
      `<button class="social-refresh" id="vfRefresh">↻ New posts</button>` + back();
  }
  function wireFeed() {
    panel.querySelectorAll('[data-like]').forEach(b => b.onclick = () => { const p = feed[+b.dataset.like]; p.liked = !p.liked; p.likes += p.liked ? 1 : -1; render(); });
    panel.querySelectorAll('[data-comment]').forEach(b => b.onclick = () => window.toast && window.toast('Comments are coming soon', 1600));
    const r = panel.querySelector('#vfRefresh'); if (r) r.onclick = () => { feed = null; render(); };
  }

  window.vcPhone = json => {
    build();
    let s; try { s = JSON.parse(json); } catch (e) { return; }
    if (!s.open) { root.classList.remove('on'); goHome(); S = null; return; }
    const wasOpen = !!S; S = s;
    root.classList.add('on');
    root.querySelector('#phClock').textContent = s.clock;
    // battery drains slowly with play time, like the browser game's phone
    const batt = Math.max(5, 100 - Math.floor((performance.now() / 60000) % 95));
    root.querySelector('#phBatt').textContent = '🔋 ' + batt + '%';
    if (!wasOpen) goHome();
    if (window.VCPhoneHands) {
      const look = SKIN[/lucia/i.test(s.char) ? 'lucia' : 'jason']; window.VCPhoneHands.setLook(look[0], look[1]);
      const fp = window.VCPhoneHands.fpEnabled(); if (fp !== fpSent) { fpSent = fp; cmd('fp:' + (fp ? 1 : 0)); }
    }
    else if (app && app !== 'vicefeed' && !panel.matches(':hover')) render();   // live data (not under the pointer, so clicks land); the feed keeps its posts
  };
})();
