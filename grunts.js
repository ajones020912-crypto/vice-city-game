/*
 * Grunts, groans and pain sounds (browser game and the Unity page share this file).
 * Synthesised, no sample files: a voice-like buzz (sawtooth + a little noise) through two vowel filters, with a pitch
 * glide and a short envelope. Every speaker id gets its own pitch / vowel, so different people sound different.
 *
 *   VCGrunt.play(kind, who, vol)   kind: 'effort' (swinging a punch / pulling a trigger)
 *                                        'hit'    (taking a light hit: "oof", "ugh")
 *                                        'hurt'   (a heavy hit: a loud pained "aargh")
 *                                        'die'    (a last gurgling groan)
 *   VCGrunt.enabled = false        mute them (also localStorage vcGrunt = '0')
 */
(function () {
  'use strict';
  if (window.VCGrunt) return;
  let ctx = null, enabled = true;
  try { enabled = localStorage.getItem('vcGrunt') !== '0'; } catch (e) {}
  const hash = s => { let h = 2166136261; s = String(s); for (let i = 0; i < s.length; i++) { h ^= s.charCodeAt(i); h = Math.imul(h, 16777619); } return h >>> 0; };
  const last = {};
  let noise = null;

  function ac() {
    if (!ctx) { try { ctx = new (window.AudioContext || window.webkitAudioContext)(); } catch (e) { return null; } }
    if (ctx.state === 'suspended') ctx.resume().catch(() => {});
    return ctx;
  }
  function noiseBuf(c) {
    if (noise) return noise;
    noise = c.createBuffer(1, c.sampleRate * 0.5, c.sampleRate); const d = noise.getChannelData(0);
    for (let i = 0; i < d.length; i++) d[i] = Math.random() * 2 - 1;
    return noise;
  }
  // vowel formants (Hz): "uh", "oh", "ah", "eh"
  const V = [[520, 1190], [450, 880], [730, 1090], [530, 1840]];

  // kind -> { dur, pitchStart/End multipliers, loudness, noise mix, breathy }
  const K = {
    effort: { dur: .16, p0: 1.1, p1: .85, vol: .5, nz: .25 },
    hit:    { dur: .26, p0: 1.25, p1: .8, vol: .75, nz: .2 },
    hurt:   { dur: .55, p0: 1.6, p1: .7, vol: 1, nz: .12 },
    die:    { dur: 1.0, p0: 1.0, p1: .45, vol: .9, nz: .35 }
  };

  function play(kind, who, vol) {
    if (!enabled) return;
    const k = K[kind]; if (!k) return;
    const c = ac(); if (!c) return;
    const now = c.currentTime, key = (who || '') + kind;
    if (last[key] && now - last[key] < .22) return;     // no machine-gun grunts from one person
    last[key] = now;
    const h = hash(who || 'anon'), female = (h & 3) === 0;
    const base = (female ? 190 : 100) + (h % 40) + ((h >> 8) % 30), vowel = V[(h >> 4) % 2 === 0 ? (kind === 'hurt' ? 2 : 0) : (kind === 'hurt' ? 3 : 1)];
    const t0 = now + .005, t1 = t0 + k.dur;
    const out = c.createGain(); out.gain.value = 0; out.connect(c.destination);
    const peak = (vol == null ? 1 : vol) * k.vol * .32;
    out.gain.setValueAtTime(0.0001, t0); out.gain.exponentialRampToValueAtTime(peak, t0 + Math.min(.03, k.dur * .2)); out.gain.exponentialRampToValueAtTime(.0001, t1);
    const f1 = c.createBiquadFilter(), f2 = c.createBiquadFilter(), g1 = c.createGain(), g2 = c.createGain();
    f1.type = f2.type = 'bandpass'; f1.Q.value = 6; f2.Q.value = 8; f1.frequency.value = vowel[0]; f2.frequency.value = vowel[1]; g1.gain.value = 1; g2.gain.value = .6;
    f1.connect(g1); f2.connect(g2); g1.connect(out); g2.connect(out);
    const o = c.createOscillator(); o.type = 'sawtooth';
    o.frequency.setValueAtTime(base * k.p0, t0); o.frequency.exponentialRampToValueAtTime(Math.max(40, base * k.p1), t1);
    if (kind === 'die' || kind === 'hurt') {     // a wobble in the voice
      const lfo = c.createOscillator(), lg = c.createGain(); lfo.frequency.value = 7 + (h % 5); lg.gain.value = base * .05; lfo.connect(lg); lg.connect(o.frequency); lfo.start(t0); lfo.stop(t1 + .05);
    }
    const vg = c.createGain(); vg.gain.value = 1 - k.nz * .5; o.connect(vg); vg.connect(f1); vg.connect(f2);
    // breath / gurgle
    const n = c.createBufferSource(); n.buffer = noiseBuf(c); n.loop = true;
    const nf = c.createBiquadFilter(); nf.type = 'bandpass'; nf.frequency.value = kind === 'die' ? 500 : 1400; nf.Q.value = .8;
    const ng = c.createGain(); ng.gain.value = k.nz; n.connect(nf); nf.connect(ng); ng.connect(f1); ng.connect(f2);
    o.start(t0); o.stop(t1 + .05); n.start(t0); n.stop(t1 + .05);
  }

  const unlock = () => { ac(); };
  window.addEventListener('pointerdown', unlock, { passive: true }); window.addEventListener('keydown', unlock);

  window.VCGrunt = {
    get enabled() { return enabled; },
    set enabled(v) { enabled = !!v; try { localStorage.setItem('vcGrunt', enabled ? '1' : '0'); } catch (e) {} },
    play
  };
})();
