/*
 * Proximity voice chat for online play (browser game and the Unity page share this file).
 * Hold V to talk. The first press asks for the microphone. Voices are peer-to-peer (WebRTC) with the
 * multiplayer server only relaying the connection set-up ("voice-ready", "voice-signal"). Other players get
 * louder as you get closer and fade out past ~120 m. A small panel shows who is talking.
 *
 *   VCVoice.attach(socket, { self: () => ({x, z}) | null, toast: (msg) => {} })
 *   VCVoice.detach()
 */
(function () {
  'use strict';
  const ICE = [{ urls: 'stun:stun.l.google.com:19302' }, { urls: 'stun:stun1.l.google.com:19302' }];
  const RANGE = 120;
  let sock = null, opts = null, stream = null, ctx = null, enabled = false, talking = false, asking = false;
  const peers = new Map();      // id -> {pc, gain, analyser, audio, name, speaking}
  const pos = new Map();        // id -> {x, z, name}
  let ui = null, meter = null, tick = 0;

  function el() {
    if (ui) return ui;
    ui = document.createElement('div');
    ui.id = 'vcVoice';
    ui.style.cssText = 'position:fixed;left:16px;top:50%;transform:translateY(-50%);z-index:60;display:flex;flex-direction:column;gap:6px;pointer-events:none;font:600 13px Outfit,system-ui,sans-serif';
    document.body.appendChild(ui);
    return ui;
  }
  function render() {
    const box = el(); const rows = [];
    if (talking) rows.push(['You', '#7dffc8']);
    for (const [id, p] of peers) if (p.speaking) rows.push([p.name || 'Player', '#ff83bd']);
    box.innerHTML = rows.map(([n, c]) => `<div style="background:#071426dd;border:1.5px solid ${c};border-radius:999px;padding:5px 12px;color:#fff;box-shadow:0 0 10px ${c}66">🎙 ${n.replace(/[<>&]/g, '')}</div>`).join('');
  }
  const say = m => { try { opts && opts.toast && opts.toast(m); } catch (e) {} };

  async function enable() {
    if (enabled || asking) return enabled;
    asking = true;
    try {
      stream = await navigator.mediaDevices.getUserMedia({ audio: { echoCancellation: true, noiseSuppression: true, autoGainControl: true } });
      stream.getAudioTracks().forEach(t => t.enabled = false);
      ctx = ctx || new (window.AudioContext || window.webkitAudioContext)();
      if (ctx.state === 'suspended') await ctx.resume();
      // our own level, for the "You" badge
      const src = ctx.createMediaStreamSource(stream); meter = ctx.createAnalyser(); meter.fftSize = 256; src.connect(meter);
      enabled = true;
      if (sock) sock.emit('voice-ready');
      say('Voice chat on — hold V to talk');
    } catch (e) {
      say('Microphone blocked — allow it in the browser to use voice chat');
    }
    asking = false;
    return enabled;
  }

  function peer(id, initiator) {
    let p = peers.get(id);
    if (p) return p;
    const pc = new RTCPeerConnection({ iceServers: ICE });
    p = { pc, gain: null, analyser: null, audio: null, name: (pos.get(id) || {}).name, speaking: false };
    peers.set(id, p);
    if (stream) stream.getAudioTracks().forEach(t => pc.addTrack(t, stream));
    pc.onicecandidate = e => { if (e.candidate && sock) sock.emit('voice-signal', { to: id, data: { ice: e.candidate } }); };
    pc.ontrack = e => {
      const rs = e.streams[0]; if (!rs || p.gain) return;
      // Chrome only feeds remote WebRTC audio into Web Audio while an element is playing it (muted here)
      p.audio = new Audio(); p.audio.srcObject = rs; p.audio.muted = true; p.audio.play().catch(() => {});
      const s = ctx.createMediaStreamSource(rs); p.gain = ctx.createGain(); p.gain.gain.value = 0;
      p.analyser = ctx.createAnalyser(); p.analyser.fftSize = 256;
      s.connect(p.analyser); s.connect(p.gain); p.gain.connect(ctx.destination);
    };
    pc.onconnectionstatechange = () => { if (['failed', 'closed'].includes(pc.connectionState)) drop(id); };
    if (initiator) {
      pc.createOffer().then(o => pc.setLocalDescription(o)).then(() => sock && sock.emit('voice-signal', { to: id, data: { sdp: pc.localDescription } })).catch(() => drop(id));
    }
    return p;
  }
  function drop(id) {
    const p = peers.get(id); if (!p) return;
    try { p.pc.close(); } catch (e) {}
    try { p.gain && p.gain.disconnect(); } catch (e) {}
    if (p.audio) { p.audio.srcObject = null; }
    peers.delete(id); render();
  }

  async function onSignal(m) {
    if (!enabled || !m || !m.from) return;
    const p = peer(m.from, false), d = m.data || {};
    try {
      if (d.sdp) {
        await p.pc.setRemoteDescription(d.sdp);
        if (d.sdp.type === 'offer') { const a = await p.pc.createAnswer(); await p.pc.setLocalDescription(a); sock.emit('voice-signal', { to: m.from, data: { sdp: p.pc.localDescription } }); }
      } else if (d.ice) await p.pc.addIceCandidate(d.ice);
    } catch (e) { /* a late candidate after a restart: ignore */ }
  }

  function level(an) {
    if (!an) return 0; const a = new Uint8Array(an.fftSize); an.getByteTimeDomainData(a);
    let s = 0; for (let i = 0; i < a.length; i++) { const v = (a[i] - 128) / 128; s += v * v; } return Math.sqrt(s / a.length);
  }
  function loop() {
    if (!sock) return;
    requestAnimationFrame(loop);
    if (!enabled || ++tick % 6) return;
    const me = opts.self && opts.self();
    let changed = false;
    for (const [id, p] of peers) {
      const q = pos.get(id);
      let v = 0;
      if (me && q) { const d = Math.hypot(q.x - me.x, q.z - me.z); v = Math.pow(Math.max(0, 1 - d / RANGE), 1.4); }
      if (p.gain) p.gain.gain.setTargetAtTime(v, ctx.currentTime, .15);
      if (!p.name && q) p.name = q.name;
      const sp = v > .02 && level(p.analyser) > .02;
      if (sp !== p.speaking) { p.speaking = sp; changed = true; }
    }
    if (changed) render();
  }

  function key(down) {
    return async e => {
      if (e.code !== 'KeyV' || e.repeat) return;
      const t = e.target; if (t && (t.tagName === 'INPUT' || t.tagName === 'TEXTAREA')) return;
      if (down && !enabled && !(await enable())) return;
      if (!stream) return;
      talking = down; stream.getAudioTracks().forEach(tr => tr.enabled = down); render();
    };
  }
  const kd = key(true), ku = key(false);

  function trackPlayer(pl) { if (pl && pl.id != null) pos.set(pl.id, { x: +pl.x || 0, z: +pl.z || 0, name: pl.name }); }

  window.VCVoice = {
    attach(socket, o) {
      if (sock === socket) return; this.detach();
      sock = socket; opts = o || {};
      socket.on('world-joined', d => { (d && d.players || []).forEach(trackPlayer); if (enabled) socket.emit('voice-ready'); });
      socket.on('player-joined', d => d && trackPlayer(d.player));
      socket.on('state-update', d => d && trackPlayer(d.player));
      socket.on('player-left', d => { if (d) { pos.delete(d.id); drop(d.id); } });
      socket.on('voice-peers', list => { if (enabled) (list || []).forEach(id => peer(id, true)); });
      socket.on('voice-signal', onSignal);
      socket.on('voice-left', d => d && drop(d.id));
      window.addEventListener('keydown', kd); window.addEventListener('keyup', ku);
      requestAnimationFrame(loop);
    },
    detach() {
      if (!sock) return;
      ['voice-peers', 'voice-signal', 'voice-left'].forEach(ev => sock.off(ev));
      for (const id of [...peers.keys()]) drop(id);
      window.removeEventListener('keydown', kd); window.removeEventListener('keyup', ku);
      sock = null; talking = false; render();
    },
    get enabled() { return enabled; },
    _ctx() { return { ctx: ctx && ctx.state, mine: +level(meter).toFixed(3) }; },
    _debug() { return [...peers].map(([id, p]) => ({ id, state: p.pc.connectionState, ice: p.pc.iceConnectionState, track: !!p.gain, gain: p.gain ? +p.gain.gain.value.toFixed(2) : null, lvl: +level(p.analyser).toFixed(3), pos: pos.get(id) || null })); },
  };
})();
