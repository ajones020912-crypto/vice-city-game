/*
 * Vice City 3D: the original radio stations (browser game and the Unity page share this file).
 *
 * Six stations, each with its own rotation of songs. Every song is composed here (chords, bass line, drums, a verse
 * melody and a chorus hook) and played live with the Web Audio voices from js/soundtrack.js, so there are no audio
 * files and nothing copyrighted. Song and artist names are made up.
 *
 * The stations keep playing while you are away, like real radio: tune back in and the song has moved on.
 * Between songs the DJ (js/radio-dj.js) sometimes back-announces what just played, and a small card shows what's on.
 *
 *   VCRadioSongs.STATIONS                    [{name, genre, color, songs: [{title, artist, seconds}]}]
 *   new VCRadioSongs.Player(ctx, destNode)   .tune(i) .stop() .now() -> {station, title, artist}
 *   VCRadioSongs.unityPlay(i, vol) / unityStop() / unityVolume(v)   used by the Unity page (RadioBridge.jslib)
 *   VCRadioSongs.render(station, song, seconds) -> Promise<AudioBuffer>   offline render, for testing / listening
 */
(function () {
  'use strict';
  if (window.VCRadioSongs) return;

  // ---------------------------------------------------------------- music helpers
  const PC = { C: 0, 'C#': 1, Db: 1, D: 2, 'D#': 3, Eb: 3, E: 4, F: 5, 'F#': 6, Gb: 6, G: 7, 'G#': 8, Ab: 8, A: 9, 'A#': 10, Bb: 10, B: 11 };
  const MAJ = [0, 2, 4, 5, 7, 9, 11], MIN = [0, 2, 3, 5, 7, 8, 10], DOR = [0, 2, 3, 5, 7, 9, 10];
  const hash = (s) => { let h = 2166136261; for (let i = 0; i < s.length; i++) { h ^= s.charCodeAt(i); h = Math.imul(h, 16777619); } return h >>> 0; };
  const rng = (seed) => () => { seed = (Math.imul(seed, 1664525) + 1013904223) >>> 0; return seed / 4294967296; };

  // a chord on scale degree d (0-based, may be >6), voiced around MIDI 60..72, with its bass note two octaves down
  function chordOn(root, scale, d, seventh) {
    const deg = (k) => { const o = Math.floor(k / 7); return root + scale[((k % 7) + 7) % 7] + 12 * o; };
    const notes = [deg(d), deg(d + 2), deg(d + 4)]; if (seventh) notes.push(deg(d + 6));
    while (notes[0] < 57) for (let i = 0; i < notes.length; i++) notes[i] += 12;
    while (notes[0] > 66) for (let i = 0; i < notes.length; i++) notes[i] -= 12;
    let bass = deg(d); while (bass > 45) bass -= 12; while (bass < 33) bass += 12;
    return { notes, bass, pcs: notes.map((n) => n % 12) };
  }

  // song forms: [section, bars]
  const FORMS = {
    std: [['intro', 4], ['verse', 8], ['chorus', 8], ['verse', 8], ['chorus', 8], ['bridge', 4], ['chorus', 8], ['outro', 4]],
    long: [['intro', 8], ['verse', 8], ['pre', 4], ['chorus', 8], ['verse', 8], ['pre', 4], ['chorus', 8], ['bridge', 8], ['chorus', 8], ['outro', 4]],
    short: [['intro', 4], ['verse', 8], ['chorus', 8], ['bridge', 4], ['verse', 8], ['chorus', 8], ['outro', 4]]
  };
  const LEVEL = { intro: 0.35, verse: 0.65, pre: 0.8, chorus: 1, bridge: 0.45, outro: 0.3 };

  // A melody: a 4-bar phrase built from the song's seed (chord tones on the strong steps, scale steps between),
  // played twice; the first ending leans away (3rd or 5th), the second comes home to the root.
  const RHYTHMS = [
    [[0, 3], [3, 3], [6, 2], [8, 4], [12, 4]],
    [[0, 2], [2, 2], [4, 4], [8, 2], [10, 2], [12, 4]],
    [[0, 6], [6, 2], [8, 8]],
    [[2, 2], [4, 2], [6, 4], [10, 2], [12, 4]],
    [[0, 4], [4, 4], [8, 4], [12, 2], [14, 2]],
    [[0, 3], [3, 5], [10, 2], [12, 4]],
    [[0, 2], [3, 3], [6, 2], [8, 2], [11, 5]],
    [[4, 2], [6, 2], [8, 3], [11, 3], [14, 2]]
  ];
  function melody(song, prog, seed, center, sparse) {
    const r = rng(seed), sc = song.scale, root = song.root;
    const inScale = (n) => sc.includes((((n - root) % 12) + 12) % 12);
    const near = (target, pcs) => { for (let k = 0; k < 12; k++) for (const n of [target + k, target - k]) if (pcs.includes(((n % 12) + 12) % 12)) return n; return target; };
    const stepBy = (n, dir) => { let m = n + dir; while (!inScale(m)) m += dir; return m; };
    const pick = sparse ? [2, 5, 3, 7] : [0, 1, 4, 6, 3, 5];
    const rA = RHYTHMS[pick[Math.floor(r() * pick.length)]], rB = RHYTHMS[pick[Math.floor(r() * pick.length)]];
    const bars = [];
    let cur = near(center, prog[0].pcs), dir = r() < 0.5 ? 1 : -1;
    for (let b = 0; b < 4; b++) {
      const ch = prog[b % prog.length], rh = b === 3 ? [[0, 4], [4, 4], [8, 8]] : (b % 2 ? rB : rA), out = [];
      rh.forEach(([s, d], k) => {
        if (s % 4 === 0) { cur = near(cur + dir * (1 + Math.floor(r() * 3)), ch.pcs); }
        else cur = stepBy(cur, dir);
        if (cur > center + 9) { dir = -1; cur = near(center + 5, ch.pcs); } else if (cur < center - 7) { dir = 1; cur = near(center - 3, ch.pcs); }
        if (r() < 0.3) dir = -dir;
        let n = cur;
        if (b === 3 && k === rh.length - 1) n = near(cur, [ch.pcs[1], ch.pcs[2]]);
        out.push({ s, n, d, from: r() < 0.18 ? n - (r() < 0.5 ? 2 : 1) : null });
      });
      bars.push(out);
    }
    const second = bars.map((bar, b) => bar.map((x, k) => {
      if (b === 3 && k === bar.length - 1) { const home = prog[3 % prog.length].pcs.includes(root % 12) ? root % 12 : prog[3 % prog.length].pcs[0]; return { s: x.s, n: near(x.n, [home]), d: x.d, from: null }; }
      return x;
    }));
    return bars.concat(second);   // 8 bars
  }

  // ---------------------------------------------------------------- station styles
  // each style gets the Engine E, the step info s, the song, and lv (0..1 how full this section is)
  const lastBar = (s) => s.sec.bar === s.sec.len - 1;
  const nextSec = (song, s) => { const f = song.form; let b = 0; for (let i = 0; i < f.length; i++) { b += f[i][1]; if (s.bar < b) return f[i + 1] ? f[i + 1][0] : ''; } return ''; };
  function playLine(E, s, mel, beat, fn) { if (!mel) return; const bar = mel[s.sec.bar % 8]; for (const x of bar) if (x.s === s.st) fn(x, x.d * beat / 4); }

  const STYLES = {
    synthwave(E, s, song, lv) {
      const { t, st, sec, ch, beat } = s, n = sec.name, full = n === 'verse' || n === 'chorus' || n === 'pre';
      if (st === 0) E.pad(t, ch.notes, beat * 4, n === 'chorus' ? 0.07 : 0.06, { cut: 700 + lv * 1100, att: n === 'intro' ? 0.8 : 0.3, verb: 0.6 });
      if (n !== 'outro' && n !== 'intro') {
        const arp = [ch.notes[0] + 12, ch.notes[1] + 12, ch.notes[2] + 12, ch.notes[0] + 24];
        E.pluck(t, arp[[0, 1, 2, 3, 2, 1, 2, 3][st % 8]], 0.03 + lv * 0.03, { bright: 1500 + lv * 2000 });
      } else if (st % 4 === 0) E.bell(t, ch.notes[(st / 4) % 3] + 12, 0.035);
      if (full || n === 'bridge') {
        if (n !== 'bridge' && st % 2 === 0) E.bass(t, ch.bass + (st % 8 === 6 ? 12 : 0), beat / 2 * 0.85, 0.5, { cut: 450 + lv * 250 });
        if (n === 'bridge' && st === 0) E.bass(t, ch.bass, beat * 3.5, 0.55, { type: 'sub' });
      }
      if (full) {
        if (st === 0 || st === 8 || (n === 'chorus' && st === 10)) E.kick(t, 0.9);
        if (st === 4 || st === 12) E.snare(t, 0.8, 0.5);
        if (st % 2 === 0) E.hat(t, st % 4 === 2 ? 0.2 : 0.11);
        if (n === 'chorus' && st === 14) E.hat(t, 0.16, true);
      }
      if (n === 'chorus') playLine(E, s, song.hook, beat, (x, d) => E.lead(t, x.n, d, 0.08, { from: x.from, wave: song.alt ? 'sawtooth' : 'square', cut: 2800 }));
      if (n === 'verse') playLine(E, s, song.verseMel, beat, (x, d) => E.lead(t, x.n, d, 0.05, { from: x.from, wave: 'triangle', cut: 2000, dly: 0.35 }));
      if (sec.bar === 0 && st === 0 && (n === 'chorus' || n === 'verse')) E.crash(t, n === 'chorus' ? 0.5 : 0.3);
      if (lastBar(s) && nextSec(song, s) === 'chorus' && st === 0) E.riser(t, beat * 4, 0.35);
      if (lastBar(s) && full && st >= 12) E.tom(t, ch.bass + 24 - (st - 12) * 3, 0.5);
    },

    reggaeton(E, s, song, lv) {
      const { t, st, sec, ch, beat } = s, n = sec.name, beatOn = n !== 'intro' && n !== 'bridge' && n !== 'outro';
      if (beatOn || (n === 'outro' && sec.bar < 2)) {
        if (st % 4 === 0) E.kick(t, 0.85);
        if (st === 3 || st === 6 || st === 11 || st === 14) E.snare(t, 0.5, 0.12);
        if (st % 2 === 0) E.hat(t, 0.09); if (n === 'chorus' && st % 4 === 2) E.shaker(t, 0.12);
        if (st === 0 || st === 7 || st === 8 || st === 12) E.bass(t, ch.bass + (st === 7 ? 7 : 0), beat * (st === 0 ? 1.4 : 0.7), 0.6, { type: 'sub' });
      }
      if (n === 'bridge' && st === 0) E.pad(t, ch.notes, beat * 4, 0.05, { cut: 900, att: 0.5 });
      // marimba-ish offbeat chords
      if ((st === 2 || st === 6 || st === 10 || st === 13) && n !== 'outro') for (const x of ch.notes) E.pluck(t, x + 12, 0.025 + lv * 0.012, { type: 'triangle', bright: 2600, decay: 0.16, dly: 0.12 });
      if (n === 'intro' && st % 4 === 0) E.pluck(t, ch.notes[(st / 4) % 3] + 24, 0.04, { type: 'triangle', bright: 3000, decay: 0.3, dly: 0.4 });
      if (n === 'chorus') playLine(E, s, song.hook, beat, (x, d) => E.lead(t, x.n, d, 0.075, { from: x.from, wave: 'triangle', cut: 3600, glide: 0.06 }));
      if (n === 'verse' || n === 'pre') playLine(E, s, song.verseMel, beat, (x, d) => E.pluck(t, x.n, 0.07, { type: 'square', bright: 2400, decay: Math.min(0.5, d), dly: 0.25 }));
      if (lastBar(s) && nextSec(song, s) === 'chorus' && st === 8) E.riser(t, beat * 2, 0.3);
      if (sec.bar === 0 && st === 0 && n === 'chorus') E.crash(t, 0.35);
    },

    miamibass(E, s, song, lv) {
      const { t, st, sec, ch, beat } = s, n = sec.name, on = n === 'verse' || n === 'chorus' || n === 'pre';
      const kicks = n === 'chorus' ? [0, 3, 6, 10] : [0, 6, 10];
      if (on || n === 'bridge') {
        if (kicks.includes(st) && !(n === 'bridge' && st !== 0)) { E.kick(t, 1); E.bass(t, ch.bass, beat * (st === 0 ? 1.5 : 0.9), 0.7, { type: 'sub' }); }
      }
      if (on) {
        if (st === 4 || st === 12) E.clap(t, 0.8);
        E.hat(t, st % 4 === 2 ? 0.17 : 0.08);
        if (st === 2 || st === 9) E.pluck(t, 80, 0.04, { type: 'square', bright: 6000, decay: 0.07, dly: 0, pan: 0.4 });   // cowbell
        if (n === 'chorus' && (st === 0 || st === 3 || st === 6) && sec.bar % 2 === 0) E.stab(t, ch.notes.map((x) => x + 12), 0.07, { bright: 4200 });
      }
      if (n === 'intro' || n === 'bridge') { if (st % 2 === 0) E.pluck(t, ch.notes[[0, 2, 1, 2][(st / 2) % 4]] + 12, 0.04, { type: 'square', bright: 1800, dly: 0.45 }); if (st === 0) E.pad(t, ch.notes, beat * 4, 0.04, { cut: 1100 }); }
      if (n === 'chorus') playLine(E, s, song.hook, beat, (x, d) => E.lead(t, x.n, d, 0.075, { from: x.from, wave: 'square', cut: 3200, dly: 0.2 }));
      if (n === 'verse') playLine(E, s, song.verseMel, beat, (x, d) => E.pluck(t, x.n - 12, 0.08, { type: 'sawtooth', bright: 2600, decay: 0.2, dly: 0.3 }));
      if (n === 'outro' && st % 4 === 0 && sec.bar < 3) E.stab(t, ch.notes, 0.04, { decay: 0.4 });
      if (lastBar(s) && on && st >= 12) E.tom(t, 50 - (st - 12) * 4, 0.6);
      if (sec.bar === 0 && st === 0 && n === 'chorus') E.crash(t, 0.45);
    },

    lofi(E, s, song, lv) {
      const { t, st, sec, ch, beat } = s, n = sec.name, drums = n !== 'intro' && n !== 'outro';
      if (st === 0) E.pad(t, ch.notes, beat * 4, 0.045, { cut: 650 + lv * 300, att: 0.25, rel: 1.2, verb: 0.5 });
      if (st === 0 || (st === 7 && sec.bar % 2)) for (const x of ch.notes) E.pluck(t + Math.random() * 0.02, x, 0.035, { type: 'triangle', bright: 1600, decay: 0.9, verb: 0.35, dly: 0.1 });
      if (drums) {
        if (st === 0 || st === 7 || st === 10) E.kick(t, st === 0 ? 0.7 : 0.5);
        if (st === 4 || st === 12) { E.snare(t, 0.4, 0.3); E.brush(t, 0.35); }
        if (st % 2 === 0) E.hat(t, st % 4 === 2 ? 0.1 : 0.06);
        if (st === 0) E.bass(t, ch.bass, beat * 2.5, 0.55, { type: 'tri', cut: 500, env: 1.4 });
        if (st === 11) E.bass(t, ch.bass + 7, beat * 1.2, 0.45, { type: 'tri', cut: 500, env: 1.4 });
      }
      if (Math.random() < 0.12) E.hat(t + Math.random() * 0.1, 0.03);   // vinyl crackle
      if (n === 'chorus') playLine(E, s, song.hook, beat, (x, d) => E.bell(t, x.n, 0.06, { decay: Math.max(0.6, d * 1.5), dly: 0.3 }));
      if (n === 'verse' || n === 'bridge') playLine(E, s, song.verseMel, beat, (x, d) => E.lead(t, x.n - 12, d, 0.04, { from: x.from, wave: 'triangle', cut: 1300, dly: 0.3, verb: 0.4 }));
    },

    salsa(E, s, song, lv) {
      // one bar here = two bars of salsa in eighth notes, so the 16 steps hold one full clave cycle
      const { t, st, sec, ch, beat } = s, n = sec.name, band = n !== 'intro' || sec.bar >= 2;
      const clave = song.alt ? [2, 4, 8, 11, 14] : [0, 3, 6, 10, 12];
      if (clave.includes(st)) E.pluck(t, 96, 0.05, { type: 'sine', bright: 6000, decay: 0.05, dly: 0, pan: -0.3 });   // claves
      if (band && n !== 'outro') {
        if (st % 2 === 0) E.pluck(t, st % 4 === 0 ? 79 : 84, 0.035, { type: 'square', bright: 5000, decay: 0.06, dly: 0, pan: 0.45 });   // campana
        E.shaker(t, st % 2 ? 0.06 : 0.1);   // guiro
        if (st === 6 || st === 7 || st === 14 || st === 15) E.tom(t, 64, 0.45); else if (st % 4 === 2) E.tom(t, 57, 0.3);   // congas
        if (st === 3 || st === 6 || st === 11 || st === 14) E.bass(t, ch.bass + (st === 6 || st === 14 ? 7 : 12), beat * 0.9, 0.55, { type: 'tri', cut: 900, env: 1.5 });   // tumbao
        const mont = [0, 2, 3, 5, 7, 8, 10, 11, 13, 15];
        if (mont.includes(st)) { const k = mont.indexOf(st), x = ch.notes[k % ch.notes.length] + 12; E.pluck(t, x, 0.04, { type: 'triangle', bright: 3200, decay: 0.12, dly: 0.05 }); E.pluck(t, x + 12, 0.025, { type: 'triangle', bright: 3200, decay: 0.12, dly: 0 }); }
      }
      if (n === 'intro' && st % 4 === 0 && sec.bar < 2) E.pluck(t, ch.notes[(st / 4) % 3] + 12, 0.05, { type: 'triangle', bright: 2800, decay: 0.4 });
      if (n === 'chorus') playLine(E, s, song.hook, beat, (x, d) => { E.lead(t, x.n, d, 0.065, { wave: 'sawtooth', cut: 3000, dly: 0.05, verb: 0.25 }); E.lead(t, x.n - (ch.pcs.includes((x.n - 4) % 12) ? 4 : 3), d, 0.045, { wave: 'sawtooth', cut: 2600, dly: 0, verb: 0.25 }); });   // horn section in thirds
      if (n === 'verse' || n === 'bridge') playLine(E, s, song.verseMel, beat, (x, d) => E.lead(t, x.n, d, 0.055, { from: x.from, wave: 'triangle', cut: 2400, dly: 0.15 }));
      if (lastBar(s) && st >= 10 && n !== 'outro') E.tom(t, 66 - (st - 10) * 2, 0.5);   // timbale fill
      if (sec.bar === 0 && st === 0 && n === 'chorus') E.crash(t, 0.35);
      if (n === 'outro' && st === 0 && sec.bar === sec.len - 1) { E.stab(t, ch.notes.map((x) => x + 12), 0.08, { decay: 0.6 }); E.crash(t, 0.4); }
    },

    disco(E, s, song, lv) {
      const { t, st, sec, ch, beat } = s, n = sec.name, floor = n !== 'intro' && n !== 'bridge';
      if (floor || sec.bar >= 2) {
        if (st % 4 === 0) E.kick(t, 0.9);
        if (st % 4 === 2) E.hat(t, 0.2, true); else if (st % 2) E.hat(t, 0.07);
        if (st === 4 || st === 12) { E.clap(t, 0.6); E.snare(t, 0.4, 0.2); }
        if (st % 2 === 0) E.bass(t, ch.bass + (st % 4 === 2 ? 12 : 0), beat / 2 * 0.7, 0.5, { cut: 800, type: 'square', q: 5 });
      }
      if (floor && n !== 'outro' && st % 2 === 1 && (st * 7 + sec.bar) % 3) E.pluck(t, ch.notes[1] + 12, 0.025, { type: 'square', bright: 1500, decay: 0.05, dly: 0, pan: -0.4 });   // muted guitar
      if (st === 0) E.pad(t, ch.notes.map((x) => x + 12), beat * 4, n === 'chorus' ? 0.06 : 0.045, { cut: 2400, att: 0.15, verb: 0.45 });   // strings
      if (n === 'chorus' && (st === 14) && sec.bar % 2 === 1) E.stab(t, ch.notes.map((x) => x + 12), 0.07);
      if (n === 'chorus') playLine(E, s, song.hook, beat, (x, d) => E.lead(t, x.n, d, 0.075, { from: x.from, wave: 'sawtooth', cut: 3400, verb: 0.45 }));
      if (n === 'verse' || n === 'pre') playLine(E, s, song.verseMel, beat, (x, d) => E.pluck(t, x.n, 0.06, { type: 'triangle', bright: 3000, decay: Math.min(0.6, d), dly: 0.25 }));
      if (lastBar(s) && nextSec(song, s) === 'chorus' && st === 0) E.riser(t, beat * 4, 0.3);
      if (sec.bar === 0 && st === 0 && (n === 'chorus' || n === 'verse')) E.crash(t, 0.4);
    }
  };

  // ---------------------------------------------------------------- the stations and their songs
  // song: title, artist, bpm, key, mode, verse / chorus as scale degrees (one chord per bar), form, swing, sevenths
  const RAW = [
    { name: 'NEON FM 89.7', genre: 'Synthwave', color: '#ff4fa3', style: 'synthwave', songs: [
      { title: 'Chrome Horizon', artist: 'Lazer Palms', bpm: 104, key: 'A', mode: 'min', verse: [0, 5, 2, 6], chorus: [5, 2, 6, 4] },
      { title: 'Afterglow Avenue', artist: 'Velvet Static', bpm: 96, key: 'F#', mode: 'min', verse: [0, 3, 5, 4], chorus: [5, 6, 0, 4], alt: true },
      { title: 'Tidal Lights', artist: 'Neon Cassette', bpm: 110, key: 'C', mode: 'maj', verse: [0, 4, 5, 3], chorus: [3, 4, 0, 5], form: 'long' }] },
    { name: 'PALM BEAT 98', genre: 'Reggaeton', color: '#ffd23f', style: 'reggaeton', songs: [
      { title: 'Calor de Noche', artist: 'DJ Mango Verde', bpm: 94, key: 'A', mode: 'min', verse: [0, 5, 2, 6], chorus: [0, 5, 2, 6] },
      { title: 'Bailando en la Bahía', artist: 'La Brisa', bpm: 90, key: 'D', mode: 'min', verse: [0, 6, 5, 6], chorus: [3, 0, 6, 4] },
      { title: 'Fuego Lento', artist: 'Rico Marea', bpm: 96, key: 'G', mode: 'min', verse: [0, 3, 6, 5], chorus: [5, 6, 0, 0], form: 'long' }] },
    { name: 'BASS COAST 105', genre: 'Miami Bass', color: '#3fe0ff', style: 'miamibass', songs: [
      { title: '808 Causeway', artist: 'MC Low Tide', bpm: 128, key: 'E', mode: 'min', verse: [0, 0, 5, 6], chorus: [0, 3, 5, 6], form: 'long' },
      { title: 'Bass in the Bay', artist: 'Subwoofer Kings', bpm: 126, key: 'G', mode: 'min', verse: [0, 0, 3, 4], chorus: [5, 3, 0, 6], form: 'long' },
      { title: 'Drop Top Boom', artist: 'The Gulfstream Crew', bpm: 131, key: 'C', mode: 'min', verse: [0, 6, 5, 6], chorus: [0, 3, 0, 4], form: 'long' }] },
    { name: 'GULF LO-FI 92', genre: 'Chillhop', color: '#7dffc8', style: 'lofi', sev: true, swing: 0.16, songs: [
      { title: 'Rainy Marina', artist: 'sleepy pelican', bpm: 82, key: 'D', mode: 'maj', verse: [1, 4, 0, 5], chorus: [3, 2, 1, 4], form: 'short' },
      { title: 'Porch Light', artist: 'kiwi tape', bpm: 78, key: 'F', mode: 'maj', verse: [0, 5, 1, 4], chorus: [3, 4, 2, 5], form: 'short' },
      { title: 'Salt & Static', artist: 'Low Sun', bpm: 86, key: 'A', mode: 'dor', verse: [0, 3, 0, 3], chorus: [5, 3, 0, 4], form: 'short' }] },
    { name: 'CALLE SOL 101', genre: 'Salsa', color: '#ff7849', style: 'salsa', songs: [
      { title: 'La Luna del Malecón', artist: 'Orquesta Sol Caliente', bpm: 96, key: 'A', mode: 'min', verse: [0, 3, 4, 0], chorus: [0, 3, 4, 4], sev: true },
      { title: 'Café con Clave', artist: 'Los Hermanos Brisa', bpm: 100, key: 'C', mode: 'maj', verse: [0, 4, 4, 0], chorus: [3, 4, 0, 0], alt: true },
      { title: 'Mango y Mar', artist: 'Conjunto Palmera', bpm: 92, key: 'D', mode: 'min', verse: [0, 6, 5, 4], chorus: [3, 4, 0, 0], sev: true }] },
    { name: 'MIRRORBALL 106', genre: 'Disco & Funk', color: '#c77dff', style: 'disco', sev: true, songs: [
      { title: 'Saturday Satellite', artist: 'The Velvet Spins', bpm: 120, key: 'E', mode: 'dor', verse: [0, 3, 0, 3], chorus: [5, 4, 0, 3], form: 'long' },
      { title: 'Roller Rink Romance', artist: 'Silk Avenue', bpm: 116, key: 'Bb', mode: 'maj', verse: [0, 5, 1, 4], chorus: [3, 4, 2, 5], form: 'long' },
      { title: 'Glitter Groove', artist: 'Dynamo Deluxe', bpm: 122, key: 'G', mode: 'min', verse: [0, 6, 5, 6], chorus: [3, 4, 0, 0], form: 'long' }] }
  ];

  const GAP = 2.2;   // seconds of air between songs
  const STATIONS = RAW.map((st) => {
    const songs = st.songs.map((x) => {
      const scale = x.mode === 'maj' ? MAJ : x.mode === 'dor' ? DOR : MIN, root = 48 + PC[x.key], sev = x.sev ?? st.sev ?? false;
      const song = { title: x.title, artist: x.artist, bpm: x.bpm, swing: x.swing ?? st.swing ?? 0, alt: !!x.alt, scale, root, form: FORMS[x.form || 'std'] };
      song.verse = x.verse.map((d) => chordOn(root, scale, d, sev));
      song.chorus = x.chorus.map((d) => chordOn(root, scale, d, sev));
      song.bridge = [x.verse[2], x.chorus[0], x.verse[1], x.chorus[3]].map((d) => chordOn(root, scale, d, sev));
      const seed = hash(x.title + x.artist);
      song.hook = melody(song, song.chorus, seed, 76, false);
      song.verseMel = melody(song, song.verse, seed ^ 0x9e3779b9, 72, true);
      song.bars = song.form.reduce((a, f) => a + f[1], 0);
      song.seconds = song.bars * 4 * 60 / song.bpm;
      song.play = STYLES[st.style];
      return song;
    });
    const cycle = songs.reduce((a, x) => a + x.seconds + GAP, 0);
    return { name: st.name, genre: st.genre, color: st.color, songs, cycle, offset: hash(st.name) % Math.floor(cycle) };
  });
  const EPOCH = Date.now() / 1000;

  // ---------------------------------------------------------------- the player
  function section(song, bar) {
    let b = bar; for (const [name, n] of song.form) { if (b < n) return { name, bar: b, len: n }; b -= n; }
    return { name: 'outro', bar: 0, len: 1 };
  }
  // where a station is right now: which song, and how many seconds into it (negative = in the gap before it)
  function position(k, at) {
    const S = STATIONS[k]; let p = ((at - EPOCH + S.offset) % S.cycle + S.cycle) % S.cycle;
    for (let i = 0; i < S.songs.length; i++) { const L = S.songs[i].seconds + GAP; if (p < L) return { song: i, into: p - GAP }; p -= L; }
    return { song: 0, into: 0 };
  }

  class Player {
    constructor(ctx, dest) {
      this.ctx = ctx; this.dest = dest || ctx.destination;
      this.E = null; this.k = -1; this.timer = null; this.bus = null; this.onNow = null;
    }
    engine() {
      if (this.E) return this.E;
      const SE = window.VCSoundtrack && window.VCSoundtrack.Engine; if (!SE) return null;
      const E = this.E = new SE(this.ctx);
      E.out.disconnect(); E.out.connect(this.dest);
      return E;
    }
    tune(k, at) {
      this.stop(0.25);
      const E = this.engine(); if (!E || !STATIONS[k]) return;
      const ctx = this.ctx, now = ctx.currentTime, pos = position(k, at != null ? at : Date.now() / 1000);
      this.k = k; this.songI = pos.song;
      this.bus = ctx.createGain(); this.bus.connect(E.master);
      this.bus.gain.setValueAtTime(0.0001, now); this.bus.gain.exponentialRampToValueAtTime(1, now + 0.6);
      this.begin(now + 0.05, pos.into);
      if (!this.offline) this.timer = setInterval(() => this.pump(ctx.currentTime + 0.2), 25);
      this.pump(now + 0.2);
      this.announce(true);
    }
    begin(t, into) {
      const song = STATIONS[this.k].songs[this.songI], sl = 60 / song.bpm / 4;
      this.song = song; this.total = song.bars * 16;
      this.E.dly.delayTime.setValueAtTime(Math.min(1.5, (60 / song.bpm) * 0.75), Math.max(0, t));
      if (into <= 0) { this.step = 0; this.next = t - into; }
      else { this.step = Math.min(this.total, Math.ceil(into / sl / 4) * 4); this.next = t + (this.step * sl - into); }
    }
    pump(until) {
      const E = this.E; if (!E || this.k < 0) return;
      while (this.next < until) {
        if (this.step >= this.total) {   // song over: a short gap, then the next one in the rotation
          const S = STATIONS[this.k], prev = this.song;
          this.songI = (this.songI + 1) % S.songs.length;
          const at = this.next; this.begin(at, -GAP);
          if (!this.offline) setTimeout(() => this.announce(false, prev), Math.max(0, (at - this.ctx.currentTime) * 1000));
          continue;
        }
        const song = this.song, i = this.step, bar = Math.floor(i / 16), st = i % 16, sec = section(song, bar);
        const prog = sec.name === 'chorus' || sec.name === 'outro' ? song.chorus : sec.name === 'bridge' ? song.bridge : song.verse;
        const s = { t: this.next, st, bar, i, sec, ch: prog[sec.bar % prog.length], beat: 60 / song.bpm };
        const keep = E.bus; E.bus = this.bus;
        try { song.play(E, s, song, LEVEL[sec.name] || 0.6); } catch (e) { /* one bad note never stops the station */ }
        E.bus = keep;
        const sl = 60 / song.bpm / 4, sw = song.swing;
        this.next += i % 2 === 0 ? sl * (1 + sw) : sl * (1 - sw);
        this.step++;
      }
    }
    stop(fade = 0.4) {
      if (this.timer) { clearInterval(this.timer); this.timer = null; }
      if (this.bus) { const b = this.bus, now = this.ctx.currentTime; b.gain.cancelScheduledValues(now); b.gain.setValueAtTime(Math.max(0.0001, b.gain.value), now); b.gain.exponentialRampToValueAtTime(0.0001, now + fade); setTimeout(() => { try { b.disconnect(); } catch (e) {} }, fade * 1000 + 200); }
      this.bus = null; this.k = -1;
    }
    now() { if (this.k < 0) return null; return { station: STATIONS[this.k].name, title: this.song.title, artist: this.song.artist }; }
    announce(tuned, prev) {
      if (this.k < 0 || this.offline) return;
      const S = STATIONS[this.k], cur = this.song;
      showCard(S, cur, tuned);
      if (this.onNow) try { this.onNow(this.now()); } catch (e) {}
      // now and then the DJ back-announces the last song and introduces the next
      if (!tuned && prev && window.VCRadioDJ && VCRadioDJ.enabled && Math.random() < 0.55) {
        const lines = [
          'That was ' + prev.title + ' by ' + prev.artist + '. Here is ' + cur.artist + ' with ' + cur.title + '.',
          prev.artist + ', ' + prev.title + '. Coming up, ' + cur.title + '. Stay with us.',
          'You are listening to ' + S.name.replace(/\s[\d.]+$/, '') + '. Next up, ' + cur.artist + '.',
          'Love that one. ' + prev.title + ', ' + prev.artist + '. Now, ' + cur.title + '.'
        ];
        try { VCRadioDJ.say(lines[Math.floor(Math.random() * lines.length)]); } catch (e) {}
      }
    }
  }

  // ---------------------------------------------------------------- now playing card
  let card = null, cardT = 0;
  function showCard(S, song, tuned) {
    if (typeof document === 'undefined' || !document.body) return;
    if (!card) {
      const css = document.createElement('style');
      css.textContent = '#vcNowPlaying{position:fixed;right:18px;top:38%;z-index:8998;min-width:210px;max-width:300px;padding:10px 14px 11px 16px;border-radius:12px;background:#050814d9;border-left:4px solid var(--c,#ff4fa3);box-shadow:0 8px 26px #000a,0 0 18px color-mix(in srgb,var(--c,#ff4fa3) 30%,transparent);color:#fff;font:600 13px/1.3 Outfit,system-ui,sans-serif;pointer-events:none;opacity:0;transform:translateX(24px);transition:opacity .4s,transform .4s}' +
        '#vcNowPlaying.on{opacity:1;transform:none}#vcNowPlaying small{display:block;color:var(--c,#ff4fa3);font-size:10px;letter-spacing:.16em;margin-bottom:3px}' +
        '#vcNowPlaying b{display:block;font:400 19px Righteous,Outfit,sans-serif;text-shadow:0 0 10px var(--c,#ff4fa3)}#vcNowPlaying span{display:block;color:#cfe8f2;margin-top:1px}';
      document.head.appendChild(css);
      card = document.createElement('div'); card.id = 'vcNowPlaying'; card.innerHTML = '<small></small><b></b><span></span>';
      document.body.appendChild(card);
    }
    card.style.setProperty('--c', S.color);
    card.querySelector('small').textContent = '♪ NOW PLAYING · ' + S.name;
    card.querySelector('b').textContent = song.title;
    card.querySelector('span').textContent = song.artist;
    clearTimeout(cardT);
    // when you tune in, wait for the station carousel to go first
    const show = () => { card.classList.add('on'); cardT = setTimeout(() => card.classList.remove('on'), 6000); };
    if (tuned) { card.classList.remove('on'); cardT = setTimeout(show, 2600); } else show();
  }
  function hideCard() { clearTimeout(cardT); if (card) card.classList.remove('on'); }

  // ---------------------------------------------------------------- Unity page (RadioBridge.jslib)
  // Unity's WebGL audio can't run Web Audio voices, so the page plays the station itself on its own AudioContext.
  let U = null;
  function unity() {
    if (U) return U;
    const ctx = new (window.AudioContext || window.webkitAudioContext)(), vol = ctx.createGain(), duck = ctx.createGain();
    vol.gain.value = 0.55; vol.connect(duck); duck.connect(ctx.destination);
    U = { ctx, vol, duck, player: new Player(ctx, vol), on: -1 };
    const kick = () => { if (ctx.state === 'suspended') ctx.resume(); };
    addEventListener('pointerdown', kick, { passive: true }); addEventListener('keydown', kick);
    // let the DJ know the station is playing, and duck it under his voice (chained with the live streams' hooks)
    const prevAud = window.VC_DJ_AUDIBLE, prevDuck = window.VC_DJ_DUCK;
    window.VC_DJ_AUDIBLE = () => {
      if (U.on >= 0) return true;
      if (prevAud) try { return !!prevAud(); } catch (e) { return false; }
      const P = window.__vcRadioPool, a = P && P.cur && P.els[P.cur]; return !!(a && !a.paused && !a.muted);
    };
    window.VC_DJ_DUCK = (f) => { duck.gain.setTargetAtTime(f, ctx.currentTime, 0.12); if (prevDuck) try { prevDuck(f); } catch (e) {} };
    return U;
  }

  // ---------------------------------------------------------------- offline render (testing / listening)
  function render(k, songI, seconds, opts = {}) {
    const sr = opts.sampleRate || 32000, OAC = window.OfflineAudioContext || window.webkitOfflineAudioContext;
    const ctx = new OAC(2, Math.ceil(sr * seconds), sr), p = new Player(ctx, ctx.destination);
    p.offline = true; const S = STATIONS[k];
    let at = EPOCH - S.offset; for (let i = 0; i < songI; i++) at += S.songs[i].seconds + GAP;
    p.tune(k, at + GAP + (opts.from || 0));
    for (let t = 0.5; t < seconds - 0.1; t += 0.5) { const x = t; ctx.suspend(x).then(() => { p.pump(x + 0.7); ctx.resume(); }); }
    return ctx.startRendering();
  }

  window.VCRadioSongs = {
    STATIONS: STATIONS.map((S) => ({ name: S.name, genre: S.genre, color: S.color, songs: S.songs.map((x) => ({ title: x.title, artist: x.artist, seconds: Math.round(x.seconds) })) })),
    Player, render, hideCard,
    unityPlay(k, v) { const u = unity(); if (u.ctx.state === 'suspended') u.ctx.resume(); u.vol.gain.setTargetAtTime(v, u.ctx.currentTime, 0.1); if (u.on !== k) { u.on = k; u.player.tune(k); } },
    unityStop() { if (!U) return; U.on = -1; U.player.stop(0.3); hideCard(); },
    unityVolume(v) { if (U) U.vol.gain.setTargetAtTime(v, U.ctx.currentTime, 0.15); }
  };
})();
