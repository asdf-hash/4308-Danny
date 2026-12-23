// Runs before the Unity framework. Unity decodes each sound with decodeAudioData(data, ok, failed) and handles "failed"
// (that sound stays silent), but ignores the promise the same call returns: its rejection reaches the page as an unhandled
// error and Unity's loader shows it as a popup over the game. Seen on Firefox for Android with a 0.09 s clip.
(function () {
  var C = typeof BaseAudioContext !== "undefined" ? BaseAudioContext : typeof AudioContext !== "undefined" ? AudioContext : null;
  if (!C || !C.prototype.decodeAudioData || C.prototype.decodeAudioData.skiSafe) return;
  var decode = C.prototype.decodeAudioData;
  C.prototype.decodeAudioData = function (data, ok, failed) {
    var bytes = data ? data.byteLength : 0;   // the buffer is emptied by the call
    var p = decode.apply(this, arguments);
    if (failed && p && p.catch) p.catch(function (e) { console.warn("[SkiSafe] audio: could not decode a sound of " + bytes + " bytes, it stays silent (" + e + ")"); });
    return p;
  };
  C.prototype.decodeAudioData.skiSafe = true;
})();
