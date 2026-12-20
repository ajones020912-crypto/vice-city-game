/*
 * Radio DJ (browser game and the Unity page share this file).
 * While a station is playing in a vehicle, an original DJ now and then talks over it: a short jingle, then a station
 * ID, a bit of chatter or a fake ad (all made-up brands). The station music ducks under the voice. Voices come from
 * the browser's built-in speech synthesis, with a pitch / speed per station so each one sounds like its own DJ.
 *
 *   VCRadioDJ.tuned(name, genre)   call when the station changes ('Radio off' stops it)
 *   VCRadioDJ.enabled = false      turn it off (also saved: localStorage vcDJ = '0')
 * Optional page hooks: window.VC_DJ_AUDIBLE() -> bool   (is the radio really playing right now?)
 *                      window.VC_DJ_DUCK(f)            (0..1 gain for stations that don't use <audio> streams)
 */
(function () {
  'use strict';
  if (window.VCRadioDJ) return;
  const synth = window.speechSynthesis;
  let enabled = true; try { enabled = localStorage.getItem('vcDJ') !== '0'; } catch (e) {}

  // ---- duck every <audio> stream: wrap HTMLMediaElement.volume so the station's own volume keeps working ----
  let duck = 1; const els = new Set();
  try {
    const d = Object.getOwnPropertyDescriptor(HTMLMediaElement.prototype, 'volume');
    Object.defineProperty(HTMLMediaElement.prototype, 'volume', {
      configurable: true,
      get() { return this.__vcWant != null ? this.__vcWant : d.get.call(this); },
      set(v) { this.__vcWant = v; els.add(this); d.set.call(this, Math.max(0, Math.min(1, v * duck))); }
    });
  } catch (e) {}
  function setDuck(f) {
    duck = f;
    els.forEach(a => { if (a.__vcWant != null) { try { Object.getOwnPropertyDescriptor(HTMLMediaElement.prototype, 'volume').set.call(a, Math.max(0, Math.min(1, a.__vcWant * duck))); } catch (e) {} } });
    if (window.VC_DJ_DUCK) try { window.VC_DJ_DUCK(f); } catch (e) {}
  }
  function audible() {
    if (window.VC_DJ_AUDIBLE) { try { return !!window.VC_DJ_AUDIBLE(); } catch (e) { return false; } }
    let any = false; els.forEach(a => { if (!a.paused && !a.muted && (a.__vcWant || 0) > 0.01 && a.getAttribute('src')) any = true; });
    return any;
  }

  // ---- content (all invented: no real stations, brands or people) ----
  const ADS = [
    'Hungry? Neon Pelican Burgers. Two patties, one napkin, zero regrets. Open until the sun gets embarrassed.',
    'Coral Reef Motors. Zero down, zero questions, and the airbags are mostly original. Test drive today.',
    'Bayline Insurance. If it floats, flies or flips, we have a form for it. Bayline: we read the fine print so you do not have to.',
    'Palmetto Pool Service. Is your pool green? That is a hobby, not a pool. Call Palmetto.',
    'Tidewater Tacos. Fish tacos so fresh they are still arguing with the ocean.',
    'Sunset Sunscreen, factor fifty, now in shimmer. Because a tan is just a sunburn with a plan.',
    'Flamingo Lanes bowling. Thursday is dollar shoes night. Yes, we wash them. Mostly.',
    'Gator Gap Wrestling, this Saturday. Man versus reptile. The reptile has a lawyer.',
    'Marina Mike\'s Used Boats. Some of them even float. Ask about our no-refund policy.',
    'Lighthouse Law Group. Had an accident? Had two? Call the number that sounds like a sneeze.'
  ];
  const NEWS = [
    'Traffic on the causeway is backed up again. Locals say it is a parking lot with ambition.',
    'City hall announces a new fountain downtown. Officials expect it to be wet.',
    'A seagull was seen driving a delivery scooter on Ocean Strip. Police are not looking for it.',
    'Weather: warm, humid, and a seventy percent chance of the same as yesterday.',
    'The harbour master reminds everyone that jet skis are not a personality.',
    'Tonight\'s tide is high at nine and dramatic at ten.'
  ];
  const CHAT = [
    'It is a great night to roll the windows down and ignore your responsibilities.',
    'If you can hear this, you are either driving fast or parked very, very well.',
    'Shout out to everyone stuck at the red light on Palm Avenue. You are not alone, you are just early.',
    'Remember, the speed limit is a suggestion, but the sunset is a commitment.',
    'Keep it between the lines, keep it between the palms, and keep it right here.',
    'That one goes out to the person who just parallel parked on the first try. We saw that. Respect.',
    'Drink some water, put some sunscreen on, and turn it up.'
  ];
  const BY_GENRE = [
    [/country|americana|boot/i, ['Saddle up, partners. Dust on the dashboard, dirt on the boots, and a long road home.', 'This one is for the late shift and the long drive. Boots up, volume up.']],
    [/hip ?hop|rap|trap|urban/i, ['Bass first, questions later. Stay on the beat.', 'Pull up, turn up, and do not skip the next one.']],
    [/jazz|lounge|chill|ambient|lo-?fi/i, ['Easy now. Let the city breathe a little and let the horns do the talking.', 'Smooth as the bay at midnight. Stay a while.']],
    [/rock|metal|alt/i, ['Amps to eleven. If your neighbours cannot hear you, we are doing something wrong.', 'Loud, fast and slightly out of tune, just how we like it.']],
    [/dance|house|edm|electro|beat/i, ['Four on the floor and nowhere to be. Lights low, tempo high.', 'The whole city is one big dance floor tonight. Mind the traffic cones.']],
    [/latin|reggae|tropical|reggaeton/i, ['Calor, calor. The tropics are in the speakers tonight.', 'Sunshine in your ears. Say hello to your next favourite song.']],
    [/80s|synth|new wave|in-game|vapor/i, ['Neon on, headlights on, nostalgia on. This is the sound of the coast after dark.', 'Chrome, sunsets and synthesisers. Welcome back.']]
  ];
  const pick = (a, r) => a[Math.floor(r() * a.length)];
  const hash = s => { let h = 2166136261; for (let i = 0; i < s.length; i++) { h ^= s.charCodeAt(i); h = Math.imul(h, 16777619); } return h >>> 0; };

  // ---- jingle: a short original arpeggio from the station name ----
  let actx = null;
  function jingle(name) {
    try {
      actx = actx || new (window.AudioContext || window.webkitAudioContext)(); if (actx.state === 'suspended') actx.resume();
      const h = hash(name), root = 196 * Math.pow(2, (h % 7) / 12), scale = [0, 4, 7, 11, 12, 7], t0 = actx.currentTime + .02;
      scale.forEach((s, i) => {
        const o = actx.createOscillator(), g = actx.createGain(), f = root * Math.pow(2, s / 12) * 2;
        o.type = h & 1 ? 'triangle' : 'square'; o.frequency.value = f;
        g.gain.setValueAtTime(0.0001, t0 + i * .09); g.gain.exponentialRampToValueAtTime(.12, t0 + i * .09 + .01); g.gain.exponentialRampToValueAtTime(.0001, t0 + i * .09 + .28);
        o.connect(g); g.connect(actx.destination); o.start(t0 + i * .09); o.stop(t0 + i * .09 + .3);
      });
      return 700;
    } catch (e) { return 0; }
  }

  // ---- speech ----
  let voices = [];
  const loadVoices = () => { try { voices = synth ? synth.getVoices() : []; } catch (e) { voices = []; } };
  if (synth) { loadVoices(); try { synth.addEventListener('voiceschanged', loadVoices); } catch (e) {} }
  function voiceFor(name) {
    const en = voices.filter(v => /^en/i.test(v.lang)); const pool = en.length ? en : voices; if (!pool.length) return null;
    return pool[hash(name) % pool.length];
  }
  let cap = null, capT = 0;
  function caption(name, text, on) {
    if (!cap) {
      cap = document.createElement('div'); cap.id = 'vcDJcap';
      cap.style.cssText = 'position:fixed;left:50%;bottom:calc(env(safe-area-inset-bottom,0px) + 22%);transform:translateX(-50%);max-width:min(640px,86vw);z-index:8999;padding:9px 16px;border-radius:12px;background:#050814cc;border:1px solid #ff83bd88;color:#fff;font:600 15px/1.35 Outfit,system-ui,sans-serif;text-align:center;pointer-events:none;opacity:0;transition:opacity .35s;box-shadow:0 0 18px #ff83bd44';
      document.body.appendChild(cap);
    }
    clearTimeout(capT);
    if (on) { cap.innerHTML = '<small style="display:block;color:#ff83bd;letter-spacing:.12em;font-size:11px;margin-bottom:2px">' + name.replace(/[<&]/g, '') + ' · DJ</small>' + text.replace(/[<&]/g, ''); cap.style.opacity = 1; }
    else cap.style.opacity = 0;
  }

  let timer = 0, cur = null, speaking = false, tuneAt = 0, spokeId = false;
  function say(name, text) {
    if (!synth || speaking) return;
    speaking = true; const wait = jingle(name);
    setTimeout(() => {
      if (!audible() || !enabled) { speaking = false; return; }
      const u = new SpeechSynthesisUtterance(text), h = hash(name), v = voiceFor(name);
      if (v) u.voice = v; u.lang = (v && v.lang) || 'en-US';
      u.pitch = .75 + (h % 60) / 100; u.rate = .92 + ((h >> 6) % 20) / 100; u.volume = 1;
      const done = () => { speaking = false; setDuck(1); caption(name, '', false); };
      u.onend = done; u.onerror = done;
      setDuck(.22); caption(name, text, true);
      try { synth.cancel(); synth.speak(u); } catch (e) { done(); }
      setTimeout(() => { if (speaking) done(); }, 25000);   // never leave the music ducked
    }, wait);
  }

  function line(name, genre, first) {
    const r = Math.random; const shortName = name.replace(/\s*\(.*\)\s*$/, '');
    if (first) return 'You are tuned to ' + shortName + '. Keep it right here.';
    const k = r();
    if (k < .28) return pick(ADS, r);
    if (k < .43) return pick(NEWS, r);
    if (k < .62) return 'This is ' + shortName + '. ' + pick(CHAT, r);
    for (const [re, arr] of BY_GENRE) if (re.test(genre + ' ' + name)) return pick(arr, r);
    return pick(CHAT, r);
  }
  function schedule(delay) {
    clearTimeout(timer);
    timer = setTimeout(() => {
      if (!cur) return;
      if (!enabled || !audible() || speaking) return schedule(15000);
      const first = !spokeId; spokeId = true; say(cur.n, line(cur.n, cur.g || '', first));
      schedule(150000 + Math.random() * 120000);
    }, delay);
  }

  // browsers only allow speech after a user gesture
  const unlock = () => { try { if (synth && !unlock.d) { unlock.d = 1; const u = new SpeechSynthesisUtterance(' '); u.volume = 0; synth.speak(u); } if (actx && actx.state === 'suspended') actx.resume(); } catch (e) {} };
  window.addEventListener('pointerdown', unlock, { passive: true }); window.addEventListener('keydown', unlock);

  window.VCRadioDJ = {
    get enabled() { return enabled; },
    set enabled(v) { enabled = !!v; try { localStorage.setItem('vcDJ', enabled ? '1' : '0'); } catch (e) {} if (!enabled) { try { synth.cancel(); } catch (e) {} setDuck(1); caption('', '', false); } },
    tuned(name, genre) {
      if (!name || /^radio off$/i.test(name)) { cur = null; clearTimeout(timer); try { synth && synth.cancel(); } catch (e) {} speaking = false; setDuck(1); caption('', '', false); return; }
      if (cur && cur.n === name) return;
      try { synth && synth.cancel(); } catch (e) {} speaking = false; setDuck(1);
      cur = { n: name, g: genre || '' }; spokeId = false; tuneAt = Date.now();
      schedule(5000 + Math.random() * 3000);
    },
    say(text) { if (cur) say(cur.n, text); },
    _audible: audible
  };
})();
