// Character dialogue (js/ped-talk.js): Unity asks the page to speak a line; the page draws the subtitle and speaks it.
mergeInto(LibraryManager.library, {
  VC_Bark: function (kind, who, name) {
    if (window.VCTalk) window.VCTalk.say(UTF8ToString(kind), { who: UTF8ToString(who), name: UTF8ToString(name) || undefined });
  },
  VC_Grunt: function (kind, who, vol) { if (window.VCGrunt) window.VCGrunt.play(UTF8ToString(kind), UTF8ToString(who), vol); },
  VC_Swearing: function () { return window.VCTalk && window.VCTalk.swearing ? 1 : 0; }
});
