// Multiplayer.cs <-> the page's Socket.IO client (WebGLTemplates/ViceCity/index.html: window.vcMpSend / vcMpChat).
mergeInto(LibraryManager.library, {
  VC_MpSend: function (p) { if (window.vcMpSend) window.vcMpSend(UTF8ToString(p)); },
  VC_MpChat: function () { if (window.vcMpChat) window.vcMpChat(); },
  VC_MpOnline: function () { return window.vcMpOnline ? window.vcMpOnline() : 0; }
});
