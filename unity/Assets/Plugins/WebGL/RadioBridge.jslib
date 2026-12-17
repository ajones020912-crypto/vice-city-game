// Live internet radio for Radio.cs: the browser's own <audio> element plays the stream (Unity's WebGL audio can't
// play an endless stream). Errors and "now playing" go back to the Radio object.
mergeInto(LibraryManager.library, {
  VC_RadioPlay: function (u, vol) {
    var url = UTF8ToString(u);
    var a = window.__vcRadio;
    if (!a) {
      a = window.__vcRadio = new Audio(); a.preload = 'none';
      a.addEventListener('error', function () { if (window.unityInstance && a.dataset.url) window.unityInstance.SendMessage('Radio', 'OnStreamError', a.dataset.url); });
      a.addEventListener('playing', function () { if (window.unityInstance) window.unityInstance.SendMessage('Radio', 'OnStreamPlaying', a.dataset.url || ''); });
    }
    a.dataset.url = url; a.src = url; a.volume = vol;
    var p = a.play(); if (p && p.catch) p.catch(function () { if (window.unityInstance) window.unityInstance.SendMessage('Radio', 'OnStreamError', url); });
  },
  VC_RadioStop: function () { var a = window.__vcRadio; if (a) { a.pause(); a.dataset.url = ''; a.removeAttribute('src'); a.load(); } },
  VC_RadioWheel: function (j) { if (window.vcRadioWheel) window.vcRadioWheel(UTF8ToString(j)); },
  VC_RadioNow: function (j) { if (window.vcRadioNow) window.vcRadioNow(UTF8ToString(j)); },
  VC_RadioVolume: function (v) { var a = window.__vcRadio; if (a) a.volume = Math.max(0, Math.min(1, v)); }
});
