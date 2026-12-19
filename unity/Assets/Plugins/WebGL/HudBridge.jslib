// Hands HUD state from the game (HudBridge.cs) to the HTML HUD in WebGLTemplates/ViceCity/index.html.
mergeInto(LibraryManager.library, {
  VC_HasHud: function () { return typeof window.vcHud === 'function' ? 1 : 0; },
  VC_Hud: function (p) { if (window.vcHud) window.vcHud(UTF8ToString(p)); },
  VC_Car: function (p) { if (window.vcCar) window.vcCar(UTF8ToString(p)); },
  VC_Toast: function (p, ms) { if (window.vcToast) window.vcToast(UTF8ToString(p), ms); },
  // the canvas's real pixels per CSS pixel (lite mode renders at 1x even on a 3x phone screen)
  VC_Dpr: function () { var c = document.getElementById('unity-canvas'); if (c && c.clientWidth > 0) return c.width / c.clientWidth; return window.devicePixelRatio || 1; }
});
