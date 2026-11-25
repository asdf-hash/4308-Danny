// Browser text-to-speech bridge for SkiSafe.WebGLSpeech.
// - Voice list loads late (Chrome/Android): we listen for 'voiceschanged' and re-read getVoices().
// - iOS Safari only speaks after a user gesture, and Unity input isn't inside the gesture handler,
//   so the first touch/click/key anywhere speaks a silent utterance to unlock speech.
// - Voice prefs come as "fr-CA,fr": exact tag first, then a bare tag matches any region.
var SkiSafeSpeechLib = {
  $SkiSafeTTS: {
    voices: [],
    ready: false,
    speaking: false,
    load: function () {
      try {
        var v = window.speechSynthesis.getVoices();
        if (v && v.length) { SkiSafeTTS.voices = v; SkiSafeTTS.ready = true; }
      } catch (e) {}
    },
    norm: function (tag) { return String(tag || '').replace(/_/g, '-').toLowerCase(); },
    pick: function (prefsCsv) {
      if (!SkiSafeTTS.voices.length) SkiSafeTTS.load();
      var voices = SkiSafeTTS.voices, prefs = prefsCsv.split(',');
      for (var i = 0; i < prefs.length; i++) {
        var p = SkiSafeTTS.norm(prefs[i]), bare = p.indexOf('-') < 0, best = null;
        for (var j = 0; j < voices.length; j++) {
          var l = SkiSafeTTS.norm(voices[j].lang);
          var hit = bare ? (l === p || l.indexOf(p + '-') === 0) : l === p;
          if (hit && (!best || (voices[j].localService && !best.localService))) best = voices[j];
        }
        if (best) return best;
      }
      return null;
    }
  },

  SkiSafe_SpeechInit__deps: ['$SkiSafeTTS'],
  SkiSafe_SpeechInit: function () {
    if (typeof window === 'undefined' || !window.speechSynthesis || typeof SpeechSynthesisUtterance === 'undefined') return 0;
    var ss = window.speechSynthesis;
    SkiSafeTTS.load();
    var onChange = function () { SkiSafeTTS.load(); };
    if (ss.addEventListener) ss.addEventListener('voiceschanged', onChange);
    else ss.onvoiceschanged = onChange;
    var unlock = function () {
      try { var u = new SpeechSynthesisUtterance(' '); u.volume = 0; ss.speak(u); } catch (e) {}
      SkiSafeTTS.load();
      ['touchend', 'click', 'keydown'].forEach(function (n) { document.removeEventListener(n, unlock, true); });
    };
    ['touchend', 'click', 'keydown'].forEach(function (n) { document.addEventListener(n, unlock, true); });
    return 1;
  },

  SkiSafe_SpeechReady__deps: ['$SkiSafeTTS'],
  SkiSafe_SpeechReady: function () {
    if (!SkiSafeTTS.ready) SkiSafeTTS.load();
    return SkiSafeTTS.ready ? 1 : 0;
  },

  SkiSafe_SpeechHasVoice__deps: ['$SkiSafeTTS'],
  SkiSafe_SpeechHasVoice: function (prefsPtr) {
    return SkiSafeTTS.pick(UTF8ToString(prefsPtr)) ? 1 : 0;
  },

  SkiSafe_SpeechSpeak__deps: ['$SkiSafeTTS'],
  SkiSafe_SpeechSpeak: function (textPtr, prefsPtr, rate) {
    var voice = SkiSafeTTS.pick(UTF8ToString(prefsPtr));
    if (!voice) return 0;
    try {
      var ss = window.speechSynthesis;
      ss.cancel();
      var u = new SpeechSynthesisUtterance(UTF8ToString(textPtr));
      u.voice = voice;
      u.lang = voice.lang;
      u.rate = rate;
      u.onend = u.onerror = function () { SkiSafeTTS.speaking = false; };
      SkiSafeTTS.speaking = true;
      ss.speak(u);
      return 1;
    } catch (e) {
      SkiSafeTTS.speaking = false;
      console.warn('[SkiSafe] speech: speak failed', e);
      return 0;
    }
  },

  SkiSafe_SpeechIsSpeaking__deps: ['$SkiSafeTTS'],
  SkiSafe_SpeechIsSpeaking: function () {
    var ss = window.speechSynthesis;
    return (SkiSafeTTS.speaking || (ss && (ss.speaking || ss.pending))) ? 1 : 0;
  },

  SkiSafe_SpeechStop__deps: ['$SkiSafeTTS'],
  SkiSafe_SpeechStop: function () {
    SkiSafeTTS.speaking = false;
    if (window.speechSynthesis) window.speechSynthesis.cancel();
  }
};

autoAddDeps(SkiSafeSpeechLib, '$SkiSafeTTS');
mergeInto(LibraryManager.library, SkiSafeSpeechLib);
