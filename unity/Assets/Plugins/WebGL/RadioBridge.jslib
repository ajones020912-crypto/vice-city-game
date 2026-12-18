// Live internet radio for Radio.cs through the browser's own <audio> elements (Unity's WebGL audio can't play an
// endless stream). Every live station keeps streaming, muted, from the start (VC_RadioPreload), the way stations
// keep playing in the background: tuning in just unmutes one, so you join mid-song and the pre-roll ads that
// stations play on connect have already gone by. Errors go back to the Radio object, which skips that station.
mergeInto(LibraryManager.library, {
  $vcRadioPool: function () {
    if (window.__vcRadioPool) return window.__vcRadioPool;
    var P = window.__vcRadioPool = { els: {}, cur: '', vol: .55 };
    P.get = function (url) {
      var a = P.els[url]; if (a) return a;
      a = P.els[url] = new Audio(); a.preload = 'auto'; a.muted = true; a.volume = 0; a.dataset.url = url;
      a.addEventListener('error', function () { if (window.unityInstance) window.unityInstance.SendMessage('Radio', 'OnStreamError', url); });
      a.addEventListener('playing', function () { if (window.unityInstance && P.cur === url) window.unityInstance.SendMessage('Radio', 'OnStreamPlaying', url); });
      // a stream that stalls (network hiccup) is restarted after a few seconds
      a.addEventListener('ended', function () { a.src = url; a.play().catch(function () {}); });
      a.addEventListener('stalled', function () { setTimeout(function () { if (a.paused || a.readyState < 3) { a.src = url; a.play().catch(function () {}); } }, 4000); });
      a.src = url; a.play().catch(function () {});
      return a;
    };
    // browsers may refuse to start audio before the first click / key press: retry the silent streams then
    var kick = function () { for (var k in P.els) { var e = P.els[k]; if (e.paused) e.play().catch(function () {}); } };
    window.addEventListener('pointerdown', kick); window.addEventListener('keydown', kick);
    return P;
  },
  VC_RadioPreload__deps: ['$vcRadioPool'],
  VC_RadioPreload: function (u) {
    var P = vcRadioPool(); UTF8ToString(u).split('\n').forEach(function (url) { if (url) P.get(url); });
  },
  VC_RadioPlay__deps: ['$vcRadioPool'],
  VC_RadioPlay: function (u, vol) {
    var P = vcRadioPool(), url = UTF8ToString(u); P.cur = url; P.vol = vol;
    for (var k in P.els) if (k !== url) { P.els[k].muted = true; P.els[k].volume = 0; }
    var a = P.get(url); a.muted = false; a.volume = vol;
    // a background stream can drop (server limits, network): reconnect it when it is tuned in
    if (a.ended || a.error || a.networkState === 3 || a.readyState < 2) { a.src = url; a.load(); }
    if (a.paused || a.readyState < 2) { var p = a.play(); if (p && p.catch) p.catch(function () { if (window.unityInstance) window.unityInstance.SendMessage('Radio', 'OnStreamError', url); }); }
  },
  VC_RadioStop__deps: ['$vcRadioPool'],
  VC_RadioStop: function () { var P = vcRadioPool(); P.cur = ''; for (var k in P.els) { P.els[k].muted = true; P.els[k].volume = 0; } },
  VC_RadioWheel: function (j) { if (window.vcRadioWheel) window.vcRadioWheel(UTF8ToString(j)); },
  VC_RadioNow: function (j) { if (window.vcRadioNow) window.vcRadioNow(UTF8ToString(j)); },
  VC_RadioVolume__deps: ['$vcRadioPool'],
  VC_RadioVolume: function (v) { var P = vcRadioPool(); if (P.cur && P.els[P.cur]) P.els[P.cur].volume = Math.max(0, Math.min(1, v)); }
});
