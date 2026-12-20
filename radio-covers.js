/*
 * Radio cover art and the station carousel (browser game and the Unity page share this file).
 * Every station gets an original square cover drawn from its name and genre: a style per genre (synthwave sun,
 * palms, vinyl, waves, skyline, equaliser...), station colours and the name in bold. When you change station a
 * carousel slides in at the top: the previous station, the one you're on (big, in the middle) and the next.
 *
 *   VCRadioCovers.cover(name, genre, color?) -> data: URL (cached)
 *   VCRadioCovers.show(prev, cur, next, dir)  each {n: name, g: genre, c: colour}; dir +1 next / -1 previous
 */
(function () {
  'use strict';
  const cache = new Map();
  const hash = s => { let h = 2166136261; for (let i = 0; i < s.length; i++) { h ^= s.charCodeAt(i); h = Math.imul(h, 16777619); } return h >>> 0; };
  const rnd = seed => () => { seed = (seed + 0x6D2B79F5) | 0; let t = Math.imul(seed ^ (seed >>> 15), 1 | seed); t = (t + Math.imul(t ^ (t >>> 7), 61 | t)) ^ t; return ((t ^ (t >>> 14)) >>> 0) / 4294967296; };

  // genre -> style and palette
  function styleOf(g) {
    g = (g || '').toLowerCase();
    if (/synth|80s|new wave|vapor|in-game/.test(g) && !/electropop/.test(g)) return { k: 'sun', pal: ['#2b0b3f', '#ff3f8e', '#ffb347', '#3fe0ff'] };
    if (/country|americana|boot/.test(g)) return { k: 'dust', pal: ['#3a2312', '#e8a25a', '#f6d38b', '#7a3d1d'] };
    if (/hip ?hop|urban|trap|rnb|r&b|soul/.test(g)) return { k: 'vinyl', pal: ['#14070c', '#ff5470', '#ffb000', '#f2e6d8'] };
    if (/reggae|ska|dub|reggaeton|latin|bossa|tropical/.test(g)) return { k: 'palms', pal: ['#073b3a', '#ffd23f', '#ff7849', '#2ec4b6'] };
    if (/jazz|lounge|spy|bossa/.test(g)) return { k: 'vinyl', pal: ['#0c1b26', '#4fc3c8', '#c9a66b', '#e8e2d0'] };
    if (/rock|metal|alt/.test(g)) return { k: 'bolt', pal: ['#120c0c', '#e94f37', '#f2f2f2', '#9aa7ff'] };
    if (/house|dance|edm|electro|chill|ambient|groove|lo-?fi|beat/.test(g)) return { k: 'eq', pal: ['#061629', '#3fd0ff', '#a64dff', '#7dffc8'] };
    if (/pop|hits/.test(g)) return { k: 'waves', pal: ['#1a0c2e', '#ff8fc7', '#7fd1ff', '#fff2a8'] };
    return { k: 'skyline', pal: ['#0b1a2e', '#ff83bd', '#3fe0ff', '#ffe17a'] };
  }

  function cover(name, genre, color) {
    const key = name + '|' + genre;
    if (cache.has(key)) return cache.get(key);
    const S = 256, c = document.createElement('canvas'); c.width = c.height = S; const x = c.getContext('2d');
    const r = rnd(hash(key)), st = styleOf(genre), [bg, a0, b, d] = st.pal, a = color && /^#[0-9a-f]{6}$/i.test(color) ? color : a0, accent = a;
    if (/off/i.test(name)) { x.fillStyle = '#10151d'; x.fillRect(0, 0, S, S); x.strokeStyle = '#5c6b7d'; x.lineWidth = 10; x.beginPath(); x.arc(128, 128, 54, -1.1, 4.25); x.stroke(); x.beginPath(); x.moveTo(128, 60); x.lineTo(128, 125); x.stroke(); const u = c.toDataURL(); cache.set(key, u); return u; }
    const grad = x.createLinearGradient(0, 0, 0, S); grad.addColorStop(0, bg); grad.addColorStop(1, shade(bg, -0.4)); x.fillStyle = grad; x.fillRect(0, 0, S, S);
    switch (st.k) {
      case 'sun': { // striped sunset over a neon grid
        const sg = x.createLinearGradient(0, 40, 0, 170); sg.addColorStop(0, b); sg.addColorStop(1, a); x.fillStyle = sg; x.beginPath(); x.arc(128, 135, 70, Math.PI, 0); x.fill();
        x.fillStyle = bg; for (let i = 0; i < 5; i++) x.fillRect(50, 100 + i * 8 + i * i, 160, 2 + i);
        x.strokeStyle = d; x.globalAlpha = .7; x.lineWidth = 1.5; for (let i = 0; i < 7; i++) { const y = 140 + i * i * 3; x.beginPath(); x.moveTo(0, y); x.lineTo(S, y); x.stroke(); }
        for (let i = -6; i <= 6; i++) { x.beginPath(); x.moveTo(128 + i * 8, 140); x.lineTo(128 + i * 45, S); x.stroke(); } x.globalAlpha = 1; break;
      }
      case 'dust': { // desert road at dusk
        const sg = x.createLinearGradient(0, 0, 0, 160); sg.addColorStop(0, shade(a, -.2)); sg.addColorStop(1, b); x.fillStyle = sg; x.fillRect(0, 0, S, 160);
        x.fillStyle = b; x.beginPath(); x.arc(170, 120, 28, 0, Math.PI * 2); x.fill();
        x.fillStyle = d; x.beginPath(); x.moveTo(0, 160); for (let i = 0; i <= 8; i++) x.lineTo(i * 32, 140 + r() * 18); x.lineTo(S, 160); x.fill();
        x.fillStyle = bg; x.fillRect(0, 160, S, 96); x.fillStyle = shade(b, -.1); x.beginPath(); x.moveTo(118, 160); x.lineTo(138, 160); x.lineTo(200, S); x.lineTo(56, S); x.fill();
        x.fillStyle = bg; for (let i = 0; i < 4; i++) x.fillRect(125 - i * 2, 175 + i * 20, 6 + i * 4, 8 + i * 3); break;
      }
      case 'vinyl': { // a record with a coloured label
        x.fillStyle = '#060606'; x.beginPath(); x.arc(128, 118, 84, 0, Math.PI * 2); x.fill();
        x.strokeStyle = '#ffffff14'; x.lineWidth = 1; for (let i = 30; i < 82; i += 4) { x.beginPath(); x.arc(128, 118, i, 0, Math.PI * 2); x.stroke(); }
        x.fillStyle = accent; x.beginPath(); x.arc(128, 118, 30, 0, Math.PI * 2); x.fill(); x.fillStyle = bg; x.beginPath(); x.arc(128, 118, 4, 0, Math.PI * 2); x.fill();
        x.strokeStyle = b; x.lineWidth = 3; x.beginPath(); x.arc(128, 118, 66, -0.6, -0.2); x.stroke(); break;
      }
      case 'palms': { // sunset sea and palms
        const sg = x.createLinearGradient(0, 0, 0, 170); sg.addColorStop(0, b); sg.addColorStop(1, a); x.fillStyle = sg; x.fillRect(0, 0, S, 170);
        x.fillStyle = shade(a, .3); x.beginPath(); x.arc(128, 150, 40, Math.PI, 0); x.fill(); x.fillStyle = d; x.fillRect(0, 150, S, 106);
        x.strokeStyle = '#ffffff55'; for (let i = 0; i < 6; i++) { x.beginPath(); x.moveTo(40 + r() * 60, 165 + i * 12); x.lineTo(150 + r() * 80, 165 + i * 12); x.stroke(); }
        for (const [px, h, lean] of [[40, 150, .3], [215, 130, -.25]]) palm(x, px, 170, h, lean, bg); break;
      }
      case 'bolt': { // lightning slash
        x.fillStyle = shade(bg, .15); for (let i = 0; i < 9; i++) { x.save(); x.translate(128, 120); x.rotate(i / 9 * Math.PI * 2 + r()); x.fillRect(0, -3, 200, 6); x.restore(); }
        x.fillStyle = a; x.beginPath(); x.moveTo(140, 30); x.lineTo(90, 130); x.lineTo(125, 130); x.lineTo(105, 205); x.lineTo(170, 100); x.lineTo(133, 100); x.lineTo(160, 30); x.fill();
        x.strokeStyle = b; x.lineWidth = 3; x.stroke(); break;
      }
      case 'eq': { // equaliser bars
        for (let i = 0; i < 14; i++) { const h = 30 + r() * 120, gx = 18 + i * 16; const gg = x.createLinearGradient(0, 190 - h, 0, 190); gg.addColorStop(0, d); gg.addColorStop(.5, b); gg.addColorStop(1, a); x.fillStyle = gg; x.fillRect(gx, 190 - h, 11, h); }
        x.fillStyle = '#ffffff22'; x.fillRect(0, 192, S, 2); break;
      }
      case 'waves': { // soft waves and a big circle
        x.fillStyle = a; x.globalAlpha = .9; x.beginPath(); x.arc(160, 95, 62, 0, Math.PI * 2); x.fill(); x.globalAlpha = 1;
        for (let k = 0; k < 4; k++) { x.fillStyle = [b, d, a, b][k]; x.globalAlpha = .55 + k * .1; x.beginPath(); x.moveTo(0, 150 + k * 22); for (let i = 0; i <= S; i += 8) x.lineTo(i, 150 + k * 22 + Math.sin(i / 30 + k) * 9); x.lineTo(S, S); x.lineTo(0, S); x.fill(); } x.globalAlpha = 1; break;
      }
      default: { // night skyline
        x.fillStyle = a; x.globalAlpha = .8; x.beginPath(); x.arc(70, 70, 26, 0, Math.PI * 2); x.fill(); x.globalAlpha = 1;
        for (let i = 0; i < 12; i++) { const w = 14 + r() * 18, h = 50 + r() * 110, bx = i * 22 - 6; x.fillStyle = shade(bg, .25); x.fillRect(bx, 200 - h, w, h); x.fillStyle = d; for (let wy = 200 - h + 6; wy < 194; wy += 9) if (r() > .5) x.fillRect(bx + 3, wy, 3, 3); }
        x.fillStyle = b; x.fillRect(0, 200, S, 3);
      }
    }
    // title band
    const band = x.createLinearGradient(0, 196, 0, S); band.addColorStop(0, 'rgba(0,0,0,0)'); band.addColorStop(.4, 'rgba(0,0,0,.6)'); band.addColorStop(1, 'rgba(0,0,0,.85)');
    x.fillStyle = band; x.fillRect(0, 186, S, 70);
    x.fillStyle = '#fff'; x.textAlign = 'left'; x.textBaseline = 'alphabetic';
    let t = String(name).toUpperCase(), fs = 30; x.font = `900 ${fs}px "Righteous","Arial Black",Arial,sans-serif`;
    while (x.measureText(t).width > S - 24 && fs > 15) { fs -= 2; x.font = `900 ${fs}px "Righteous","Arial Black",Arial,sans-serif`; }
    if (x.measureText(t).width > S - 24) t = t.slice(0, 18) + '…';
    x.shadowColor = '#000'; x.shadowBlur = 6; x.fillText(t, 12, 232); x.shadowBlur = 0;
    x.fillStyle = accent; x.font = '700 13px Outfit,Arial,sans-serif'; x.fillText(String(genre || '').toUpperCase().slice(0, 34), 12, 249);
    x.strokeStyle = accent; x.lineWidth = 6; x.strokeRect(3, 3, S - 6, S - 6);
    const u = c.toDataURL('image/png'); cache.set(key, u); return u;
  }
  function palm(x, px, base, h, lean, col) {
    x.strokeStyle = col; x.lineWidth = 7; x.beginPath(); x.moveTo(px, base); x.quadraticCurveTo(px + lean * h * .3, base - h * .6, px + lean * h, base - h); x.stroke();
    x.fillStyle = col; const tx = px + lean * h, ty = base - h;
    for (let i = 0; i < 7; i++) { const a = -Math.PI / 2 + (i - 3) * .55; x.beginPath(); x.ellipse(tx + Math.cos(a) * 26, ty + Math.sin(a) * 14 + 8, 30, 7, a, 0, Math.PI * 2); x.fill(); }
  }
  function shade(hex, k) {
    const n = parseInt(hex.slice(1), 16), f = v => Math.max(0, Math.min(255, Math.round(k < 0 ? v * (1 + k) : v + (255 - v) * k)));
    return '#' + [(n >> 16) & 255, (n >> 8) & 255, n & 255].map(f).map(v => v.toString(16).padStart(2, '0')).join('');
  }

  // ---- the carousel
  let el = null, hideT = 0;
  function ensure() {
    if (el) return el;
    const css = document.createElement('style');
    css.textContent = `#vcRadioCar{position:fixed;left:50%;top:18px;transform:translate(-50%,-12px);display:flex;align-items:center;gap:14px;z-index:9000;pointer-events:none;opacity:0;transition:opacity .35s,transform .35s}
#vcRadioCar.on{opacity:1;transform:translate(-50%,0)}
#vcRadioCar .cv{position:relative;width:96px;height:96px;border-radius:10px;overflow:hidden;box-shadow:0 8px 24px #000a;opacity:.55;filter:saturate(.7);transition:transform .35s,opacity .35s,width .35s,height .35s}
#vcRadioCar .cv.mid{width:156px;height:156px;opacity:1;filter:none;box-shadow:0 10px 34px #000c,0 0 0 3px #fff3,0 0 26px var(--c,#ff4fa3)}
#vcRadioCar .cv img{width:100%;height:100%;display:block}
#vcRadioCar .cap{position:absolute;left:50%;top:100%;transform:translateX(-50%);margin-top:8px;white-space:nowrap;text-align:center;background:#071426cc;border:1px solid #ffffff22;border-radius:12px;padding:5px 14px 6px;font:600 12px Outfit,system-ui,sans-serif;color:#cfe8f2;text-shadow:0 1px 3px #000}
#vcRadioCar .cap b{display:block;font:400 18px Righteous,Outfit,sans-serif;color:#fff;text-shadow:0 0 10px var(--c,#ff4fa3),0 2px 4px #000}
#vcRadioCar .wrap{position:relative;display:flex;align-items:center;gap:14px}
@keyframes vcSlideL{from{transform:translateX(60px)}to{transform:none}}@keyframes vcSlideR{from{transform:translateX(-60px)}to{transform:none}}
#vcRadioCar .wrap.l{animation:vcSlideL .3s ease-out}#vcRadioCar .wrap.r{animation:vcSlideR .3s ease-out}`;
    document.head.appendChild(css);
    el = document.createElement('div'); el.id = 'vcRadioCar'; el.innerHTML = '<div class="wrap"></div><div class="cap"><b></b><span></span></div>';
    document.body.appendChild(el); return el;
  }
  function show(prev, cur, next, dir) {
    const e = ensure(), w = e.querySelector('.wrap');
    const img = (s, cls) => s ? `<div class="cv ${cls}" style="--c:${s.c || '#ff4fa3'}"><img alt="" src="${cover(s.n, s.g, s.c)}"></div>` : `<div class="cv ${cls}" style="visibility:hidden"></div>`;
    w.innerHTML = img(prev, '') + img(cur, 'mid') + img(next, '');
    w.classList.remove('l', 'r'); void w.offsetWidth; if (dir) w.classList.add(dir > 0 ? 'l' : 'r');
    e.style.setProperty('--c', (cur && cur.c) || '#ff4fa3');
    e.querySelector('.cap b').textContent = cur ? cur.n : ''; e.querySelector('.cap span').textContent = cur ? (cur.g || '') : '';
    e.classList.add('on'); clearTimeout(hideT); hideT = setTimeout(() => e.classList.remove('on'), 3600);
  }
  window.VCRadioCovers = { cover, show };
})();
