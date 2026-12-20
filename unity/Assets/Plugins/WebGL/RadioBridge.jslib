// Live internet radio for Radio.cs through the browser's own <audio> elements (Unity's WebGL audio can't play an
// endless stream). The station you're on and the two either side keep streaming (muted when not tuned), so flipping
// to a neighbour joins it mid-song; stations further along the dial are disconnected to save bandwidth (dozens of
// streams at once starved the last ones on the dial). A station is only reported unreachable after a real network
// or format error has survived one retry; interrupted or blocked play() calls are not failures.
mergeInto(LibraryManager.library, {
  $vcRadioPool: function () {
    if (window.__vcRadioPool) return window.__vcRadioPool;
    var P = window.__vcRadioPool = { els: {}, list: [], cur: '', vol: .55, retried: {} };
    var report = function (url) { if (window.unityInstance) window.unityInstance.SendMessage('Radio', 'OnStreamError', url); };
    P.get = function (url) {
      var a = P.els[url]; if (a) return a;
      a = P.els[url] = new Audio(); a.preload = 'auto'; a.muted = true; a.volume = 0;
      a.addEventListener('error', function () {
        if (!a.getAttribute('src')) return;                       // we disconnected it on purpose
        if (!P.retried[url]) { P.retried[url] = 1; setTimeout(function () { if (P.els[url] === a) { a.src = url; a.play().catch(function () {}); } }, 2500); return; }
        report(url);
      });
      a.addEventListener('playing', function () { P.retried[url] = 0; if (window.unityInstance && P.cur === url) window.unityInstance.SendMessage('Radio', 'OnStreamPlaying', url); });
      a.addEventListener('ended', function () { if (a.getAttribute('src')) { a.src = url; a.play().catch(function () {}); } });
      a.src = url; a.play().catch(function () {});
      return a;
    };
    P.drop = function (url) { var a = P.els[url]; if (!a) return; delete P.els[url]; a.muted = true; a.pause(); a.removeAttribute('src'); a.load(); };
    // keep the tuned station and two either side connected; disconnect the rest
    P.window = function (url) {
      var i = P.list.indexOf(url), keep = {};
      if (url) keep[url] = 1;
      var R = window.VC_LITE ? 0 : 2;   // lite (phones): only the tuned station streams
      if (i >= 0) for (var d = -R; d <= R; d++) { var j = (i + d + P.list.length) % P.list.length; keep[P.list[j]] = 1; }
      else for (var k = 0; k < Math.min(window.VC_LITE ? 1 : 3, P.list.length); k++) keep[P.list[k]] = 1;
      for (var u in P.els) if (!keep[u]) P.drop(u);
      for (var w in keep) P.get(w);
    };
    // browsers may refuse to start audio before the first click / key press: retry the silent streams then
    var kick = function () { for (var k in P.els) { var e = P.els[k]; if (e.paused && e.getAttribute('src')) e.play().catch(function () {}); } };
    window.addEventListener('pointerdown', kick); window.addEventListener('keydown', kick);
    return P;
  },
  VC_RadioPreload__deps: ['$vcRadioPool'],
  VC_RadioPreload: function (u) {
    var P = vcRadioPool(); P.list = UTF8ToString(u).split('\n').filter(function (x) { return !!x; });
    P.window(P.cur);
  },
  VC_RadioPlay__deps: ['$vcRadioPool'],
  VC_RadioPlay: function (u, vol) {
    var P = vcRadioPool(), url = UTF8ToString(u); P.cur = url; P.vol = vol;
    P.window(url);
    for (var k in P.els) if (k !== url) { P.els[k].muted = true; P.els[k].volume = 0; }
    var a = P.get(url); a.muted = false; a.volume = vol;
    if (a.ended || a.error) { a.src = url; }                    // dropped while in the background: reconnect
    if (a.paused) a.play().catch(function () {});              // interrupted / not yet allowed: not a failure
  },
  VC_RadioStop__deps: ['$vcRadioPool'],
  VC_RadioStop: function () { var P = vcRadioPool(); P.cur = ''; for (var k in P.els) { P.els[k].muted = true; P.els[k].volume = 0; } },
  // the original stations: composed and played by the page (radio-songs.js) on its own Web Audio context
  VC_SongPlay: function (k, vol) { if (window.VCRadioSongs) window.VCRadioSongs.unityPlay(k, vol); },
  VC_SongStop: function () { if (window.VCRadioSongs) window.VCRadioSongs.unityStop(); },
  VC_SongVolume: function (v) { if (window.VCRadioSongs) window.VCRadioSongs.unityVolume(v); },
  VC_RadioWheel: function (j) { if (window.vcRadioWheel) window.vcRadioWheel(UTF8ToString(j)); },
  VC_RadioNow: function (j) { if (window.vcRadioNow) window.vcRadioNow(UTF8ToString(j)); },
  VC_RadioVolume__deps: ['$vcRadioPool'],
  VC_RadioVolume: function (v) { var P = vcRadioPool(); if (P.cur && P.els[P.cur]) P.els[P.cur].volume = Math.max(0, Math.min(1, v)); }
});
