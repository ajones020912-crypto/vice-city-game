// Hands HUD state from the game (HudBridge.cs) to the HTML HUD in WebGLTemplates/ViceCity/index.html.
mergeInto(LibraryManager.library, {
  VC_HasHud: function () { return typeof window.vcHud === 'function' ? 1 : 0; },
  VC_Hud: function (p) { if (window.vcHud) window.vcHud(UTF8ToString(p)); },
  VC_Car: function (p) { if (window.vcCar) window.vcCar(UTF8ToString(p)); },
  VC_Toast: function (p, ms) { if (window.vcToast) window.vcToast(UTF8ToString(p), ms); },
  VC_Dpr: function () { return window.devicePixelRatio || 1; }
});
