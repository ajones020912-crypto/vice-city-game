// The mobile page (mobile.html) sets window.VC_LITE before the game loads: lite mode for phones (GameState.Lite).
mergeInto(LibraryManager.library, {
  VC_IsLite: function () { return window.VC_LITE ? 1 : 0; }
});
