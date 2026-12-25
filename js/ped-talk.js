/*
 * Character dialogue (browser game and the Unity page share this file).
 * Pedestrians, drivers, gang members and the player's own character talk out loud: reactions when they are hit,
 * run over or shot at, road rage, turf taunts, witnesses, idle chatter and the player's own muttering. Every line is
 * original and written for an adult-rated crime game, so the characters swear. Each line is shown as a subtitle and
 * spoken with a recorded clip (assets/voices/NN.mp3, numbered in the order the lines appear in L; keep them in step).
 * Clean lines, or a clip that fails to load, use the browser's speech synthesis instead.
 *
 *   VCTalk.say(kind, { who: 'speaker id (stable per person)', name: 'label', mood: 'ped'|'gang'|'driver'|'player' })
 *   VCTalk.swearing = false   -> the clean versions of every line (also: ?clean in the URL, or localStorage vcSwear = '0')
 *   VCTalk.voice = false      -> subtitles only
 */
(function () {
  'use strict';
  if (window.VCTalk) return;
  const synth = window.speechSynthesis;
  let swearing = !/[?&]clean\b/.test(location.search), voice = true;
  try { if (localStorage.getItem('vcSwear') === '0') swearing = false; if (localStorage.getItem('vcTalkVoice') === '0') voice = false; } catch (e) {}

  // each line: [explicit version, clean version]. Clean falls back to the explicit one when the line has no swearing.
  const L = {
    // a pedestrian was punched / shot at / hurt by the player
    hit: [
      ['What the fuck is your problem?!', 'What is your problem?!'], ['Are you out of your goddamn mind?!', 'Are you out of your mind?!'],
      ['Hey! Back off, asshole!', 'Hey! Back off, jerk!'], ['You son of a bitch!', 'You jerk!'], ['I will fucking end you!', 'I will end you!'],
      ['Ow! Shit! Why?!', 'Ow! Why?!'], ['Get the hell away from me!', 'Get away from me!'], ['Somebody call the damn cops!', 'Somebody call the cops!']],
    // run over / clipped by a car
    carhit: [
      ['Watch where the hell you are going!', 'Watch where you are going!'], ['Jesus Christ! Are you blind?!', 'Wow! Are you blind?!'],
      ['You almost killed me, you dumbass!', 'You almost killed me!'], ['Learn to fucking drive!', 'Learn to drive!'],
      ['Ah! My leg! Motherfucker!', 'Ah! My leg!'], ['Hey! I was using that crosswalk, prick!', 'Hey! I was using that crosswalk!']],
    // gunfire or violence nearby
    scared: [
      ['Shit! He has a gun! Run!', 'He has a gun! Run!'], ['Oh fuck, oh fuck, oh fuck!', 'Oh no, oh no, oh no!'], ['Everybody get down!', 'Everybody get down!'],
      ['Holy shit, shots fired!', 'Shots fired!'], ['I do not get paid enough for this crap!', 'I do not get paid enough for this!'], ['Jesus, not again!', 'Not again!']],
    // somebody saw a person get killed
    witness: [
      ['Holy shit, he killed him!', 'He killed him!'], ['Oh my God, oh my fucking God!', 'Oh my God!'], ['You psycho! You absolute psycho!', 'You psycho!'],
      ['Somebody help him! Fuck!', 'Somebody help him!'], ['I am calling the cops, you bastard!', 'I am calling the cops!']],
    // gang members protecting their turf
    gang: [
      ['You are on our turf, motherfucker.', 'You are on our turf.'], ['Wrong damn neighborhood, pal.', 'Wrong neighborhood, pal.'], ['Get the fuck out of here, or get buried.', 'Leave now, or else.'],
      ['Look at this idiot. Walking in here like he owns the place.', 'Look at this fool. Walking in like he owns the place.'], ['Do not say we did not warn you, asshole.', 'Do not say we did not warn you.'],
      ['Eat shit, pretty boy!', 'Get lost, pretty boy!'], ['Oh, you are dead, you son of a bitch!', 'Oh, you are dead!']],
    // driver road rage (somebody bumps or cuts them off)
    rage: [
      ['Move your ass, grandma!', 'Move it, grandma!'], ['Learn how to drive, you moron!', 'Learn how to drive!'], ['Are you shitting me right now?!', 'Are you kidding me right now?!'],
      ['Jesus Christ, get out of the road, asshole!', 'Get out of the road, jerk!'], ['You hit my car, you son of a bitch!', 'You hit my car!'], ['Nice goddamn driving, dickhead!', 'Nice driving, genius!'],
      ['Green means go, you idiot!', 'Green means go, you idiot!'], ['I just washed this car, you bastard!', 'I just washed this car!']],
    // car jacked from its driver
    jacked: [
      ['Hey! That is my fucking car!', 'Hey! That is my car!'], ['Get out of my car, you thief!', 'Get out of my car, you thief!'], ['Shit! Not the car! Please!', 'No! Not the car! Please!'],
      ['You piece of shit, I just paid that off!', 'I just paid that off!']],
    // idle sidewalk chatter, mostly complaining
    idle: [
      ['This heat is fucking unbearable.', 'This heat is unbearable.'], ['I swear the traffic in this city is complete bullshit.', 'The traffic in this city is awful.'],
      ['My boss is a total prick, I am telling you.', 'My boss is a real pain, I am telling you.'], ['I paid twelve bucks for a sandwich. Twelve! Fuck this place.', 'I paid twelve bucks for a sandwich. Twelve!'],
      ['Damn seagulls stole my fries again.', 'Those seagulls stole my fries again.'], ['Man, I need a goddamn drink.', 'Man, I need a drink.'],
      ['Did you see that car? Crazy bastards.', 'Did you see that car? Crazy drivers.'], ['The bay looks nice tonight, at least.', 'The bay looks nice tonight, at least.'],
      ['Rent is going up again. Again! Shit.', 'Rent is going up again. Again!'], ['I love this city. I also hate this city. Mostly the second one.', 'I love this city. I also hate this city. Mostly the second one.'],
      ['Who the hell parks like that?', 'Who parks like that?'], ['Another day in paradise. Fuck me.', 'Another day in paradise.']],
    // the player's own character muttering
    me_wanted: [['Aw, shit. Here we go.', 'Aw, man. Here we go.'], ['Goddammit, not the cops again.', 'Not the cops again.'], ['Fuck. Okay. Think.', 'Okay. Think.'], ['Of course. Of course they showed up.', 'Of course they showed up.']],
    me_crash: [['Ah, shit!', 'Ah, man!'], ['Son of a bitch, my back!', 'My back!'], ['Damn it, that hurt.', 'That hurt.']],
    me_escape: [['Ha! Eat my dust, you bastards.', 'Ha! Eat my dust.'], ['Shook them. Fucking finally.', 'Shook them. Finally.'], ['Okay. Okay. Breathe.', 'Okay. Okay. Breathe.']],
    me_kill: [['That is what you get, asshole.', 'That is what you get.'], ['Should have stayed home, motherfucker.', 'Should have stayed home.'], ['Damn. Did not want it to go that way.', 'Did not want it to go that way.']],
    me_hurt: [['Argh! Fuck!', 'Argh!'], ['Shit, I am hit!', 'I am hit!'], ['Goddammit, that hurt!', 'That hurt!']]
  };
  const COLORS = { ped: '#9fd6ff', gang: '#ff7b7b', driver: '#ffd23f', player: '#7dffc8' };

  const hash = s => { let h = 2166136261; s = String(s); for (let i = 0; i < s.length; i++) { h ^= s.charCodeAt(i); h = Math.imul(h, 16777619); } return h >>> 0; };
  const cd = {}; let globalT = 0, sub = null, subT = 0, voices = [];
  const loadVoices = () => { try { voices = synth ? synth.getVoices().filter(v => /^en/i.test(v.lang)) : []; } catch (e) { voices = []; } };
  if (synth) { loadVoices(); try { synth.addEventListener('voiceschanged', loadVoices); } catch (e) {} }

  function box() {
    if (sub) return sub;
    sub = document.createElement('div'); sub.id = 'vcTalkSub';
    sub.style.cssText = 'position:fixed;left:50%;bottom:calc(env(safe-area-inset-bottom,0px) + 70px);transform:translateX(-50%);max-width:min(720px,86vw);padding:7px 16px;border-radius:10px;background:#071426d9;' +
      'color:#fff;font:600 15px/1.35 Outfit,Arial,sans-serif;text-align:center;pointer-events:none;z-index:8998;display:none;border:1px solid #ffffff22';
    document.body.appendChild(sub); return sub;
  }
  const clean = t => t.replace(/[<&]/g, '');
  function show(name, text, color) {
    const b = box(); b.innerHTML = '<span style="color:' + color + '">' + clean(name) + ':</span> ' + clean(text); b.style.display = 'block';
    clearTimeout(subT); subT = setTimeout(() => { b.style.display = 'none'; }, Math.max(2600, text.length * 75));
  }
  // PED_VOICE_CLIPS_V1: WebAudio, so clips still play on iOS after the first tap
  const CLIPS = new URL('../assets/voices/', (document.currentScript && document.currentScript.src) || location.href + 'js/').href;
  const LINES = [].concat.apply([], Object.keys(L).map(k => L[k])).map(p => p[0]);
  const AC = window.AudioContext || window.webkitAudioContext, buffers = {}; let actx = null, playing = null, talkId = 0;
  const context = () => { if (!actx && AC) actx = new AC(); if (actx && actx.state !== 'running') actx.resume().catch(() => {}); return actx; };
  const stop = () => { talkId++; if (playing) { try { playing.stop(); } catch (e) {} playing = null; } if (synth) try { synth.cancel(); } catch (e) {} };
  function load(n) {
    if (!buffers[n]) buffers[n] = fetch(CLIPS + String(n).padStart(2, '0') + '.mp3').then(r => { if (!r.ok) throw new Error(r.status); return r.arrayBuffer(); })
      .then(b => new Promise((ok, no) => actx.decodeAudioData(b, ok, no))).catch(e => { delete buffers[n]; throw e; });
    return buffers[n];
  }
  function speak(who, text) {
    if (!voice) return;
    stop();
    const n = LINES.indexOf(text) + 1;
    if (!n || !context()) return synthSpeak(who, text);
    const id = talkId, asked = performance.now();
    load(n).then(buf => {
      if (id !== talkId || performance.now() - asked > 2000) return; // a newer line, or too late to match the subtitle
      const src = actx.createBufferSource(), gain = actx.createGain(); src.buffer = buf; gain.gain.value = .85;
      src.connect(gain); gain.connect(actx.destination); src.start(); playing = src;
    }).catch(() => { if (id === talkId) synthSpeak(who, text); });
  }
  function synthSpeak(who, text) {
    if (!synth) return;
    try {
      const h = hash(who), u = new SpeechSynthesisUtterance(text);
      if (voices.length) u.voice = voices[h % voices.length];
      u.pitch = .7 + (h % 70) / 100; u.rate = .95 + ((h >> 5) % 25) / 100; u.volume = .85;
      synth.speak(u);
    } catch (e) {}
  }
  const unlock = () => { try { context(); if (synth && !unlock.d) { unlock.d = 1; const u = new SpeechSynthesisUtterance(' '); u.volume = 0; synth.speak(u); } } catch (e) {} };
  window.addEventListener('pointerdown', unlock, { passive: true }); window.addEventListener('keydown', unlock);

  window.VCTalk = {
    get swearing() { return swearing; }, set swearing(v) { swearing = !!v; try { localStorage.setItem('vcSwear', swearing ? '1' : '0'); } catch (e) {} },
    get voice() { return voice; }, set voice(v) { voice = !!v; try { localStorage.setItem('vcTalkVoice', voice ? '1' : '0'); } catch (e) {} if (!voice) stop(); },
    // returns true when a line was spoken (rate limited: per kind and overall)
    say(kind, o) {
      o = o || {}; const arr = L[kind]; if (!arr) return false;
      const now = performance.now() / 1000, per = o.cd != null ? o.cd : 6;
      if (!o.force && (now < globalT || now < (cd[kind] || 0))) return false;
      const pair = arr[Math.floor(Math.random() * arr.length)], text = swearing ? pair[0] : pair[1];
      cd[kind] = now + per; globalT = now + 2.2;
      const mood = o.mood || (kind.startsWith('me_') ? 'player' : kind === 'gang' ? 'gang' : kind === 'rage' || kind === 'jacked' ? 'driver' : 'ped');
      show(o.name || (mood === 'player' ? 'You' : mood === 'gang' ? 'Gang member' : mood === 'driver' ? 'Driver' : 'Pedestrian'), text, COLORS[mood] || '#fff');
      speak(o.who != null ? o.who : kind, text); return true;
    },
    kinds: Object.keys(L)
  };
})();
