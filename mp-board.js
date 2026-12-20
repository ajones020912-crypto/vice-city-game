/*
 * Online scoreboard and bounties (browser game and the Unity page share this file).
 * The server (server.js) counts kills, deaths and kill streaks and broadcasts the top players as 'board'. A small card
 * in the corner shows the top 3 for a few seconds whenever it changes; hold Tab to see the full table. Three kills in
 * a row puts a bounty on a player, and whoever takes them down is paid ('bounty-paid').
 *
 *   VCBoard.attach(socket, { selfId: () => socket.id, toast: msg => ..., pay: amount => ... })
 *   VCBoard.detach()
 */
(function () {
  'use strict';
  let sock = null, opts = {}, rows = [], total = 0, el = null, hideT = 0, held = false, handlers = [];
  const esc = s => String(s).replace(/[&<>"]/g, c => ({ '&': '&amp;', '<': '&lt;', '>': '&gt;', '"': '&quot;' }[c]));

  function ensure() {
    if (el) return el;
    el = document.createElement('div'); el.id = 'vcBoard';
    el.style.cssText = 'position:fixed;right:max(12px,env(safe-area-inset-right,0px));top:calc(env(safe-area-inset-top,0px) + 150px);z-index:8990;min-width:190px;max-width:260px;padding:8px 12px;border-radius:12px;' +
      'background:#050814d9;border:1px solid #3fe0ff66;box-shadow:0 0 16px #3fe0ff33;color:#fff;font:600 13px/1.5 Outfit,system-ui,sans-serif;pointer-events:none;opacity:0;transition:opacity .3s';
    document.body.appendChild(el); return el;
  }
  function render(full) {
    const e = ensure(), me = opts.selfId ? opts.selfId() : null, list = full ? rows : rows.slice(0, 3);
    if (!list.length) { e.style.opacity = 0; return; }
    e.innerHTML = '<div style="color:#3fe0ff;letter-spacing:.12em;font-size:11px;margin-bottom:3px">ONLINE · ' + total + ' PLAYER' + (total === 1 ? '' : 'S') + (full ? '' : ' · hold TAB') + '</div>' +
      list.map((r, i) => '<div style="display:flex;gap:8px;justify-content:space-between;' + (r.id === me ? 'color:#7dffc8' : '') + '"><span>' + (i + 1) + '. ' + esc(r.name) +
        (r.bounty ? ' <span style="color:#ffd23f">★ $' + r.bounty + '</span>' : '') + '</span><span style="opacity:.85">' + r.kills + (full ? ' / ' + r.deaths : '') + '</span></div>').join('') +
      (full ? '<div style="opacity:.6;font-size:11px;margin-top:3px">kills / deaths</div>' : '');
    e.style.opacity = 1;
  }
  function flash() { if (held) return; render(false); clearTimeout(hideT); hideT = setTimeout(() => { if (!held && el) el.style.opacity = 0; }, 5000); }
  const on = (ev, fn) => { sock.on(ev, fn); handlers.push([ev, fn]); };
  const kd = e => { if (e.key === 'Tab' && sock) { e.preventDefault(); if (!held) { held = true; render(true); } } };
  const ku = e => { if (e.key === 'Tab' && held) { held = false; if (el) el.style.opacity = 0; } };

  window.VCBoard = {
    attach(socket, o) {
      this.detach(); sock = socket; opts = o || {};
      on('board', d => { if (!d) return; const mine = rows.length ? Object.fromEntries(rows.map(r => [r.id, r])) : {}; rows = d.rows || []; total = d.total || rows.length;
        if (held) render(true); else if (rows.some(r => !mine[r.id] || mine[r.id].kills !== r.kills)) flash(); });
      on('bounty-paid', d => { if (!d) return; if (opts.pay) opts.pay(d.amount); if (opts.toast) opts.toast('Bounty collected: $' + d.amount + ' for ' + d.from, 4000); });
      window.addEventListener('keydown', kd); window.addEventListener('keyup', ku);
    },
    detach() {
      if (sock) handlers.forEach(([ev, fn]) => { try { sock.off(ev, fn); } catch (e) {} });
      handlers = []; sock = null; rows = []; held = false;
      window.removeEventListener('keydown', kd); window.removeEventListener('keyup', ku);
      if (el) el.style.opacity = 0;
    }
  };
})();
