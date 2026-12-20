/*
 * Vice City 3D: "Tidewater", the story mode (STORY_V1).
 *
 * An original seven-mission story with its own cast, shared with the Unity port (unity/Assets/Scripts/StoryMissions.cs):
 *   Marisol Vega  runs a small, careful crew out of the Blue Pelican Lounge. Used to keep the books for the Syndicate.
 *   Deke Albright drives for her and fixes cars at Wrench Works. Big, calm, hates scratches.
 *   Pim           the crew's hacker. Lives on energy drinks, guards one laptop with their life.
 *   Silas Crane   runs the Coral Syndicate, which owns half the waterfront. Always in white. Never raises his voice.
 *
 * This file holds the cast (character designs for js/characters.js), the script of every scene, the mission list and
 * the in-engine cutscene player (letterbox, camera shots, subtitles and voices). index.html (the STORY_V1 block) turns
 * the missions into normal missions and hands this file what it needs through VCStory.attach(api).
 *
 * Each line is "explicit|clean": VCTalk.swearing (or ?clean) picks the clean version. Lines without a "|" are clean.
 * Controls while a scene plays: Space / Enter / click = next line, Esc = skip the scene.
 */
(function () {
  'use strict';
  if (window.VCStory) return;

  // ------------------------------------------------------------------ the cast
  const CAST = {
    marisol: { name: 'Marisol', color: '#ff74b8', voice: { pitch: 1.12, rate: .98, pick: 3 },
      design: { name: 'Marisol Vega', role: 'Story', build: 'slim', female: true, realistic: true,
        skin: 0xa8704a, hair: 0x1a0f0a, hairStyle: 'longdown',
        top: { kind: 'tank', color: 0x15151a },
        jacket: { kind: 'blazer', color: 0xff5fa2, trim: 0xc23d7c },
        legs: { kind: 'trousers', color: 0xf1ece4 },
        shoes: { color: 0xf6f6f6, sole: 0xe0e0e0 },
        extras: ['hoops', 'necklace', 'bracelets', 'shades'] } },
    deke: { name: 'Deke', color: '#59e4ff', voice: { pitch: .62, rate: .92, pick: 1 },
      design: { name: 'Deke Albright', role: 'Story', build: 'stocky', realistic: true,
        skin: 0x6b4226, hair: 0x120c08, hairStyle: 'bald', beard: true, beardColor: 0x16100c,
        top: { kind: 'tank', color: 0xebe6da },
        jacket: { kind: 'vest', color: 0x34506e, trim: 0x23384f },
        legs: { kind: 'cargo', color: 0x4a4a3c },
        shoes: { kind: 'boots', color: 0x4b3a2a, sole: 0x2a2018 },
        extras: ['chain', 'watch'] } },
    pim: { name: 'Pim', color: '#b8ff6e', voice: { pitch: 1.3, rate: 1.14, pick: 5 },
      design: { name: 'Pim', role: 'Story', build: 'slim', realistic: true,
        skin: 0xf0c8a0, hair: 0x8a3b22, hairStyle: 'curly',
        top: { kind: 'hoodie', color: 0x2f4a28, trim: 0x9be35a },
        legs: { kind: 'jeans', color: 0x2b2f3a },
        shoes: { kind: 'hightops', color: 0x9be35a, sole: 0xffffff },
        extras: ['earbuds', 'watch'] } },
    crane: { name: 'Silas Crane', color: '#f4e6c8', voice: { pitch: .8, rate: .86, pick: 2 },
      design: { name: 'Silas Crane', role: 'Story', realistic: true,
        skin: 0xe6c2a0, hair: 0xd8d8d8, hairStyle: 'short',
        top: { kind: 'shirt', color: 0x1b1c22 },
        jacket: { kind: 'blazer', color: 0xf4f1ea, trim: 0xd9d3c6 },
        legs: { kind: 'trousers', color: 0xf4f1ea },
        shoes: { color: 0xd9c6a0, sole: 0x6b5a40 },
        extras: ['watch', 'ring', 'shades'] } },
    you: { name: 'You', color: '#ffd76a', voice: { pitch: 1, rate: 1.02, pick: 0 } },
  };
  // register the designs with the character builder so makeHuman({design:'story_marisol'}) works
  try { const D = window.VCCharacters && window.VCCharacters.DESIGNS; if (D) for (const k in CAST) if (CAST[k].design) D['story_' + k] = CAST[k].design; } catch (e) {}

  // ------------------------------------------------------------------ the script
  // scene: { cast: [who standing in front of you], call: 'who' for a phone call, lines: [[who, 'explicit|clean'], ...] }
  const M = 'marisol', D = 'deke', P = 'pim', C = 'crane', Y = 'you';
  const SCENES = {
    s1a: { cast: [M], lines: [
      [M, "So you're the one who lost three goddamn cruisers on the causeway last night.|So you're the one who lost three cruisers on the causeway last night."],
      [Y, "Depends who the hell's asking.|Depends who's asking."],
      [M, "Marisol Vega. I run a crew out of this lounge. Small, careful, and short one fucking driver.|Marisol Vega. I run a crew out of this lounge. Small, careful, and short one driver."],
      [M, "There's a pink coupe parked up the block. Bring it to Wrench Works without a scratch, or don't bother coming back.|There's a pink coupe parked up the block. Bring it to Wrench Works without a scratch and we'll talk."]] },
    s1b: { cast: [D], lines: [
      [D, "Huh. Not a scratch. Damn. Marisol said you were good.|Huh. Not a scratch. Marisol said you were good."],
      [Y, "And you are?"],
      [D, "Deke. I drive when you can't, and I fix what you break. Which is why you don't break things."],
      [D, "Come back when you want real work, hotshot."]] },
    s2a: { cast: [P, D], lines: [
      [P, "Hi. Pim. I do the computer stuff. Touch my laptop and I will end you.|Hi. Pim. I do the computer stuff. Please don't touch my laptop."],
      [D, "They mean that. Last guy who touched it still can't use his bank card."],
      [P, "A Coral Syndicate courier carries their ledger every Friday. Tonight he's drinking at The Afterglow."],
      [P, "Take the prick down, grab the ledger, bring it to the safehouse. He will run.|Take him down, grab the ledger, bring it to the safehouse. He will run."]] },
    s2b: { call: C, lines: [
      [C, "You don't know me yet. That's fine. I know you."],
      [C, "Silas Crane. That ledger you took belongs to the Coral Syndicate. Which means it belongs to me."],
      [Y, "Finders keepers."],
      [C, "Ha. Tell Marisol I said hello. She'll know what it means."]] },
    s3a: { cast: [M], lines: [
      [Y, "Crane called me. He said to say hello."],
      [M, "...Of course he did. I kept his books for six years. I know exactly where his money sleeps."],
      [M, "Pim needs twenty quiet minutes inside the Syndicate's cameras. So we make some noise somewhere else."],
      [M, "Get the police on you, then lose them. Get chased and come back. That's the important part, so don't fuck it up.|Get the police on you, then lose them. Get chased and come back. That's the important part."]] },
    s4a: { cast: [D], lines: [
      [D, "The ledger says the Syndicate moves product through the old docks by the bay."],
      [D, "Crane keeps muscle down there. Marisol wants them gone before we go anywhere near his vault."],
      [D, "Clear those assholes out, then meet me back at the shop.|Clear them out, then meet me back at the shop."]] },
    s5a: { cast: [P], lines: [
      [P, "The vault's keypad runs on a cheap processor. I need cash for a better one. Today."],
      [P, "Any register in town will do. Grab the cash and shake the damn cops off.|Any register in town will do. Grab what's in it and shake the cops off."]] },
    s5b: { cast: [C], lines: [
      [C, "Nice place. Thin walls. You can hear everything from the hallway."],
      [Y, "You've got some nerve showing up here alone."],
      [C, "Alone? Look outside. No, don't. It's rude."],
      [C, "Marisol walked out on me with half my accounts in her head. Now she's sending you to finish the job."],
      [C, "Here's an offer. Bring me what she's planning, and you walk away rich. Keep going, and you sink with her."],
      [Y, "I'll think about it."],
      [C, "No, you won't. That's what worries me. Goodnight."]] },
    s6a: { cast: [M, P], lines: [
      [Y, "Crane was at the safehouse. In person. He made me an offer."],
      [M, "And you're telling me. Good. That's the right answer."],
      [M, "Golden Hour Jewelers is his front. The real vault is in the back room. Tonight we empty it."],
      [P, "I'm already in their alarm system. You get ninety seconds before it notices it's been lied to."],
      [M, "Take the van out front, deal with the guards, grab the cases, and drive it to the marina. Don't stop for anything."]] },
    s6b: { cast: [D], lines: [
      [D, "Syndicate boats just left the harbour. Shit. Crane knows it was us.|Syndicate boats just left the harbour. Crane knows it was us."],
      [D, "There's a speedboat at the end of the dock. Marisol's waiting out by the keys. Go."]] },
    s7a: { cast: [P], lines: [
      [P, "I wiped their cameras, their phones and, accidentally, their fucking coffee machine.|I wiped their cameras, their phones and, accidentally, their coffee machine."],
      [P, "Crane's boats are blind out there. Take the speedboat past the point. Marisol has the cases on the other side."]] },
    s7b: { call: M, lines: [
      [M, "I can see you from the deck. Every case. You actually did it."],
      [Y, "You sound surprised."],
      [M, "I'm never surprised. I'm impressed. There's a difference."],
      [C, "(cutting in) Marisol. Enjoy it. The sea is very big, and I am very patient."],
      [M, "Goodbye, Silas. The coast is ours now."],
      [M, "Welcome to Tidewater."]] },
  };

  // ------------------------------------------------------------------ missions
  // Browser coordinates. `prev` chains them: each mission's marker shows once the one before is passed.
  // Steps use the game's own step types, plus {type:'cutscene', scene}.
  const cut = scene => ({ type: 'cutscene', scene, text: '…' });
  const LOUNGE = [621, 56], WRENCH = [330, 294], SAFE = [150, 56], DOCK = [600, -378];
  function missions(ctx) {
    const water = (x, z) => (ctx.findWater && ctx.findWater(x, z)) || [x, z];
    return [
      { id: 's1', title: 'Tidewater', story: true, giver: LOUNGE, host: M, reward: 1500, rep: 10, steps: () => [
        cut('s1a'),
        { text: 'Steal the pink coupe parked up the block.', type: 'getcar', tk: 'sports', color: 0xff3d7f, pos: [606, 86], h: Math.PI / 2 },
        { text: 'Deliver the coupe to Wrench Works without wrecking it.', pos: WRENCH, r: 7, car: true, needCar: true },
        cut('s1b')], done: "Deke's in. Marisol will have more work." },
      { id: 's2', title: 'Paper Trail', story: true, prev: 's1', giver: WRENCH, host: P, reward: 1800, rep: 10, steps: () => [
        cut('s2a'),
        { text: 'Drive to The Afterglow.', pos: [201, -297], r: 10, car: true },
        { text: 'Take down the Syndicate courier before he gets away.', type: 'kill', pos: [206, -303], weapon: true },
        { text: 'Bring the ledger to the safehouse.', pos: SAFE, r: 6 },
        cut('s2b')], done: 'The ledger is full of Syndicate secrets. And Silas Crane knows your name.' },
      { id: 's3', title: 'Heat Wave', story: true, prev: 's2', giver: SAFE, host: M, reward: 2000, rep: 12, steps: () => [
        cut('s3a'),
        { text: 'Get a two-star wanted level, then lose the police.', type: 'heatrun' },
        { text: 'Head back to the Blue Pelican Lounge.', pos: LOUNGE, r: 6 }], done: 'Pim got everything they needed.' },
      { id: 's4', title: 'Dock Rats', story: true, prev: 's3', giver: LOUNGE, host: D, reward: 2400, rep: 15, steps: () => [
        cut('s4a'),
        { text: 'Drive to the old docks by the bay.', pos: DOCK, r: 12, car: true },
        { text: "Clear out Crane's muscle", type: 'gangclear', n: 6 },
        { text: 'Meet Deke at Wrench Works.', pos: WRENCH, r: 7 }], done: 'The docks are quiet. For now.' },
      { id: 's5', title: 'Night Shift', story: true, prev: 's4', giver: WRENCH, host: P, reward: 2600, rep: 12, steps: () => [
        cut('s5a'),
        { text: 'Get a gun, then rob any store register.', type: 'rob' },
        { text: 'Lose the police.', type: 'heatrun' },
        { text: 'Bring the cash to the safehouse.', pos: SAFE, r: 6 },
        cut('s5b')], done: 'Pim has the new chip. Crane has made his offer.' },
      { id: 's6', title: 'The Coral Vault', story: true, prev: 's5', giver: SAFE, host: M, reward: 3500, rep: 18, steps: () => [
        cut('s6a'),
        { text: 'Take the crew van.', type: 'getcar', tk: 'van', color: 0x2b3a55, pos: [162, 70], h: Math.PI / 2 },
        { text: 'Drive to Golden Hour Jewelers.', pos: [279, -237], r: 9, car: true, needCar: true },
        { text: 'Deal with the vault guards', type: 'gangclear', n: 5 },
        { text: 'Get back in the van and drive to the marina.', pos: DOCK, r: 10, car: true, needCar: true },
        cut('s6b')], done: 'The cases are on the dock.' },
      { id: 's7', title: 'Low Tide', story: true, prev: 's6', giver: [588, -376], host: P, reward: 6000, rep: 25, steps: () => [
        cut('s7a'),
        { text: 'Get in the speedboat at the end of the dock.', type: 'inboat', tk: 'speedboat', near: [600, -430] },
        { text: 'Take the boat out past the point.', pos: water(1100, -620), r: 18, boat: true },
        { text: 'Meet Marisol by the keys.', pos: water(1300, -700), r: 16, boat: true },
        cut('s7b')], done: 'TIDEWATER COMPLETE. The coast is yours.' },
    ];
  }
  // a text from the crew about the next story mission, for the phone
  const NEXT_TEXT = {
    s1: [M, "Heard about you. Blue Pelican Lounge, when you're ready to make real money."],
    s2: [P, 'Deke says you can drive. Come by Wrench Works, I have a job with your name on it.'],
    s3: [M, "Pim's in. Come to the safehouse. And bring your fast car."],
    s4: [D, "Blue Pelican. Got a problem down at the docks that needs your kind of conversation."],
    s5: [P, 'Wrench Works, today. I need money and I need it to not be mine.'],
    s6: [M, "Safehouse. Tonight's the night. Don't be late."],
    s7: [P, 'The marina. Bring sunscreen. Okay, bring a gun.'],
  };

  // ------------------------------------------------------------------ text + voice
  const swearing = () => !(window.VCTalk && window.VCTalk.swearing === false) && !/[?&]clean\b/.test(location.search);
  const textOf = s => { const i = s.indexOf('|'); return i < 0 ? s : swearing() ? s.slice(0, i) : s.slice(i + 1); };
  const synth = window.speechSynthesis;
  let voices = [];
  const loadVoices = () => { try { voices = synth ? synth.getVoices().filter(v => /^en/i.test(v.lang)) : []; } catch (e) { voices = []; } };
  if (synth) { loadVoices(); try { synth.addEventListener('voiceschanged', loadVoices); } catch (e) {} }
  function speak(who, text) {
    if (!synth || (window.VCTalk && window.VCTalk.voice === false)) return;
    try {
      const v = CAST[who].voice, u = new SpeechSynthesisUtterance(text.replace(/^\([^)]*\)\s*/, ''));
      if (voices.length) u.voice = voices[v.pick % voices.length];
      u.pitch = v.pitch; u.rate = v.rate; u.volume = .9; synth.cancel(); synth.speak(u);
    } catch (e) {}
  }

  // ------------------------------------------------------------------ cutscene UI
  let ui = null;
  function makeUI() {
    if (ui) return ui;
    const css = document.createElement('style');
    css.textContent = `
#vcStory{position:fixed;inset:0;z-index:9500;pointer-events:none;font-family:Outfit,'Trebuchet MS',Arial,sans-serif;color:#fff;opacity:0;transition:opacity .35s}
#vcStory.on{opacity:1}
#vcStory .bar{position:absolute;left:0;right:0;height:0;background:#000;transition:height .6s cubic-bezier(.2,.8,.2,1)}
#vcStory .bar.t{top:0}#vcStory .bar.b{bottom:0}#vcStory.on .bar{height:12vh}
#vcStory .head{position:absolute;left:5vw;top:calc(12vh + 18px);font-size:12px;letter-spacing:.42em;color:#ffb3d6;text-shadow:0 0 8px #ff4fa3;opacity:.9}
#vcStory .head b{display:block;font-size:min(5vw,34px);letter-spacing:.06em;font-style:italic;color:#fff;margin-top:4px}
#vcStory .line{position:absolute;left:50%;bottom:calc(12vh + 22px);transform:translateX(-50%);width:min(820px,88vw);text-align:center;font:600 19px/1.4 Outfit,Arial,sans-serif;text-shadow:0 2px 6px #000,0 0 2px #000}
#vcStory .line .who{display:block;font-size:12px;letter-spacing:.32em;margin-bottom:4px;text-transform:uppercase}
#vcStory .call{position:absolute;right:5vw;top:calc(12vh + 18px);padding:8px 14px;border-radius:12px;background:#071426d9;border:1px solid #ffffff2a;font-size:13px;letter-spacing:.12em;display:none}
#vcStory .skip{position:absolute;right:3vw;bottom:calc(6vh - 8px);transform:translateY(50%);font-size:11px;letter-spacing:.28em;color:#ffffffaa}
body.vc-story-cine #hud,body.vc-story-cine #mini,body.vc-story-cine #minimap,body.vc-story-cine #goal,body.vc-story-cine #prompt,body.vc-story-cine #vcTalkSub,body.vc-story-cine #speedo,body.vc-story-cine #controlsDock,body.vc-story-cine #help,body.vc-story-cine #weather,body.vc-story-cine #radioName,body.vc-story-cine #cross,body.vc-story-cine #toast,body.vc-story-cine #actionPanel{visibility:hidden!important}`;
    document.head.appendChild(css);
    const d = document.createElement('div'); d.id = 'vcStory';
    d.innerHTML = '<div class="bar t"></div><div class="bar b"></div><div class="head"></div><div class="call"></div><div class="line"></div><div class="skip">SPACE NEXT · ESC SKIP</div>';
    document.body.appendChild(d);
    ui = { root: d, head: d.querySelector('.head'), call: d.querySelector('.call'), line: d.querySelector('.line') };
    return ui;
  }
  const esc = t => String(t).replace(/[<&>]/g, c => ({ '<': '&lt;', '&': '&amp;', '>': '&gt;' }[c]));

  // ------------------------------------------------------------------ the player
  let api = null;           // set by attach(): scene, camera, T, makeActor, anim, ground, player(), free(), freeze(on), alive()
  const S = { active: null, i: 0, t: 0, dur: 0, actors: [], onEnd: null, P: null, axis: null, side: 1, title: '' };

  function nameOf(who) { return who === Y ? (api && api.youName ? api.youName() : 'You') : CAST[who].name; }

  // pick the open direction around the player so the crew member doesn't stand inside a wall
  function openDir(p) {
    let best = p.h, bd = -1;
    for (let k = 0; k < 16; k++) {
      const a = p.h + k * Math.PI / 8, f = api.free(p.x, p.z, Math.sin(a), Math.cos(a), 7) - (k ? .15 : 0);
      if (f > bd + .01) { bd = f; best = a; }
    }
    return { a: best, d: bd };
  }

  function play(key, title, onEnd) {
    const sc = SCENES[key];
    if (!sc || !api) { if (onEnd) onEnd(); return; }
    stop(true);
    const p = api.player();
    S.active = sc; S.i = 0; S.t = 0; S.onEnd = onEnd || null; S.title = title || ''; S.actors = [];
    // stage the cast in front of the player, in the most open direction
    const od = openDir(p), ax = Math.sin(od.a), az = Math.cos(od.a);
    const dist = Math.max(1.6, Math.min(p.car ? 4.4 : 2.4, od.d - .6));
    S.P = { x: p.x, y: p.y, z: p.z }; S.axis = [ax, az];
    const sx = az, sz = -ax; // side vector
    S.side = api.free(p.x, p.z, sx, sz, 9) >= api.free(p.x, p.z, -sx, -sz, 9) ? 1 : -1;
    (sc.cast || []).forEach((who, n) => {
      const off = (sc.cast.length > 1 ? (n ? 1 : -1) * .75 : 0);
      const x = p.x + ax * dist + sx * off, z = p.z + az * dist + sz * off;
      const h = api.makeActor('story_' + who);
      h.position.set(x, api.ground(x, z, p.y), z);
      h.rotation.y = Math.atan2(p.x - x, p.z - z);
      api.scene.add(h); S.actors.push({ who, h });
    });
    if (!p.car) api.face(Math.atan2(ax, az));
    api.freeze(true);
    const u = makeUI();
    document.body.classList.add('vc-story-cine');
    u.root.classList.add('on');
    u.head.innerHTML = S.title ? 'TIDEWATER<b>' + esc(S.title) + '</b>' : '';
    u.call.style.display = sc.call ? 'block' : 'none';
    if (sc.call) u.call.innerHTML = '📱 ' + esc(CAST[sc.call].name.toUpperCase());
    showLine();
  }

  function showLine() {
    const l = S.active.lines[S.i], text = textOf(l[1]), c = CAST[l[0]];
    S.t = 0; S.dur = 1.8 + text.length * .058;
    ui.line.innerHTML = '<span class="who" style="color:' + c.color + '">' + esc(nameOf(l[0])) + '</span>' + esc(text);
    speak(l[0], text);
  }

  function next() { if (!S.active || S.t < .25) return; S.i++; if (S.i >= S.active.lines.length) stop(); else showLine(); }

  function stop(silent) {
    if (!S.active) return;
    const cb = S.onEnd; S.active = null; S.onEnd = null;
    for (const a of S.actors) if (a.h.parent) a.h.parent.remove(a.h);
    S.actors = [];
    if (ui) { ui.root.classList.remove('on'); ui.line.innerHTML = ''; }
    document.body.classList.remove('vc-story-cine');
    try { if (synth) synth.cancel(); } catch (e) {}
    if (api) api.freeze(false);
    if (!silent && cb) cb();
  }
  // abort without running the "scene finished" callback (death, mission failed, game loaded)
  function abort() { stop(true); }

  const V = (x, y, z) => new api.T.Vector3(x, y, z);
  function update(dt) {
    if (!S.active) return false;
    if (!api.alive()) { abort(); return false; }
    S.t += dt;
    if (S.t > S.dur) next();
    if (!S.active) return false;
    for (const a of S.actors) { api.anim(a.h, dt); }
    // speaking crew member gestures a little
    const l = S.active.lines[S.i], speaker = S.actors.find(a => a.who === l[0]);
    for (const a of S.actors) { const sp = a.h.userData.spine; if (sp) sp.rotation.y = a === speaker ? Math.sin(S.t * 5) * .06 : 0; }
    // camera: wide establishing shot first, then over-the-shoulder on whoever is talking, then a side two-shot
    const cam = api.camera, P = S.P, ax = S.axis[0], az = S.axis[1], sx = az * S.side, sz = -ax * S.side;
    const drift = S.t * .22, head = 1.55;
    const you = V(P.x, P.y + (api.player().car ? 1.2 : head), P.z);
    let actor = S.actors.length ? S.actors[0].h.position.clone() : V(P.x + ax * 2.4, P.y, P.z + az * 2.4);
    if (speaker) actor = speaker.h.position.clone();
    actor.y += head;
    const mid = you.clone().add(actor).multiplyScalar(.5);
    let pos, look;
    const shot = S.active.call ? 4 : S.i === 0 ? 0 : l[0] === Y ? 2 : (S.i % 3 === 0 ? 3 : 1);
    if (shot === 0) { pos = V(mid.x + sx * (5.5 + drift) - ax * 2.5, mid.y + 1.8 - drift * .15, mid.z + sz * (5.5 + drift) - az * 2.5); look = mid; }
    else if (shot === 1) { pos = V(you.x - ax * 1.9 + sx * (.75 + drift * .1), you.y + .15, you.z - az * 1.9 + sz * (.75 + drift * .1)); look = actor; }
    else if (shot === 2) { const A = S.actors.length ? actor : V(P.x + ax * 2.4, you.y, P.z + az * 2.4); pos = V(A.x + ax * 1.7 - sx * (.75 + drift * .1), A.y + .12, A.z + az * 1.7 - sz * (.75 + drift * .1)); if (!S.actors.length) pos = V(you.x + ax * 2.2 - sx * .6, you.y + .1, you.z + az * 2.2 - sz * .6); look = you; }
    else if (shot === 3) { pos = V(mid.x + sx * (4.2 + drift * .4), mid.y + .9, mid.z + sz * (4.2 + drift * .4)); look = mid; }
    else { const a = Math.atan2(ax, az) + .9 + S.t * .05 * (S.i % 2 ? 1 : -1), r = api.player().car ? 6 : 3.2; pos = V(you.x + Math.sin(a) * r, you.y + .6, you.z + Math.cos(a) * r); look = you; }
    // keep the camera out of walls, trees and the ground: walk from what it looks at towards it and stop short of anything solid
    if (api.solid) {
      const d = pos.clone().sub(look), L = d.length(); d.normalize();
      for (let s = .6; s <= L; s += .25) { const q = look.clone().addScaledVector(d, s); if (api.solid(q.x, q.y, q.z)) { pos = look.clone().addScaledVector(d, Math.max(.6, s - .45)); break; } }
    }
    cam.position.copy(pos); cam.lookAt(look);
    return true;
  }

  // keys: Space / Enter / click = next line, Esc = skip; swallowed so the game doesn't pause or jump
  addEventListener('keydown', e => {
    if (!S.active) return;
    const k = (e.key || '').toLowerCase();
    e.stopImmediatePropagation(); e.preventDefault();
    if (e.repeat) return;
    if (k === 'escape') stop(); else if (k === ' ' || k === 'enter') next();
  }, true);
  addEventListener('keyup', e => { if (S.active) { e.stopImmediatePropagation(); } }, true);
  addEventListener('pointerdown', e => { if (S.active) { e.stopImmediatePropagation(); next(); } }, true);

  window.VCStory = {
    CAST, SCENES, NEXT_TEXT, missions, textOf,
    attach(a) { api = a; },
    play, update, abort, skip: () => stop(),
    get active() { return !!S.active; },
    get line() { return S.active ? S.i : -1; },
  };
})();
