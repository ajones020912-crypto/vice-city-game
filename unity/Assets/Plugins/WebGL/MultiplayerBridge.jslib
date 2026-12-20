// Multiplayer.cs <-> the page's Socket.IO client (WebGLTemplates/ViceCity/index.html: window.vcMpSend / vcMpChat).
mergeInto(LibraryManager.library, {
  VC_MpSend: function (p) { if (window.vcMpSend) window.vcMpSend(UTF8ToString(p)); },
  VC_MpChat: function () { if (window.vcMpChat) window.vcMpChat(); },
  VC_MpHit: function (t, d, k) { if (window.vcMpHit) window.vcMpHit(UTF8ToString(t), d, UTF8ToString(k)); },
  VC_MpDown: function (b) { if (window.vcMpDown) window.vcMpDown(UTF8ToString(b)); },
  VC_MpOnline: function () { return window.vcMpOnline ? window.vcMpOnline() : 0; }
});
