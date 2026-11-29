// Device motion/orientation permission for SkiSafe.MotionPermission (tilt steering on WebGL).
// - iOS 13+ Safari: DeviceMotionEvent.requestPermission() must run inside a real touch/click handler, and Unity
//   input is not inside that handler. So Arm() adds a one-shot listener: the next tap anywhere (the boot screen's
//   start button) asks for permission.
// - Elsewhere no permission is needed; the state then tracks whether any motion event actually arrives
//   (inside the itch.io iframe the browser may block sensors).
// States: 0 unknown, 1 granted, 2 denied, 3 no permission needed, 4 not supported, 5 events arriving.
var SkiSafeMotionLib = {
  $SkiSafeMotion: { state: 0, armed: false, events: 0, listening: false },

  SkiSafe_MotionArm__deps: ['$SkiSafeMotion'],
  SkiSafe_MotionArm: function () {
    var M = SkiSafeMotion;
    if (typeof window === 'undefined' || (typeof DeviceMotionEvent === 'undefined' && typeof DeviceOrientationEvent === 'undefined')) { M.state = 4; return 4; }
    var listen = function () {
      if (M.listening) return;
      M.listening = true;
      window.addEventListener('devicemotion', function (e) {
        if (e && (e.accelerationIncludingGravity || e.rotationRate)) { M.events++; if (M.state === 1 || M.state === 3) M.state = 5; }
      });
    };
    var needs = typeof DeviceMotionEvent !== 'undefined' && typeof DeviceMotionEvent.requestPermission === 'function';
    if (!needs) { M.state = 3; listen(); return 3; }
    if (M.armed) return M.state;
    M.armed = true;
    var ask = function () {
      ['touchend', 'click'].forEach(function (n) { document.removeEventListener(n, ask, true); });
      try {
        DeviceMotionEvent.requestPermission().then(function (r) {
          M.state = r === 'granted' ? 1 : 2;
          if (r === 'granted') listen();
          if (typeof DeviceOrientationEvent !== 'undefined' && typeof DeviceOrientationEvent.requestPermission === 'function')
            DeviceOrientationEvent.requestPermission().catch(function () {});
        }).catch(function () { M.state = 2; });
      } catch (e) { M.state = 2; }
    };
    ['touchend', 'click'].forEach(function (n) { document.addEventListener(n, ask, true); });
    return 0;
  },

  SkiSafe_MotionState__deps: ['$SkiSafeMotion'],
  SkiSafe_MotionState: function () { return SkiSafeMotion.state; },

  SkiSafe_MotionEvents__deps: ['$SkiSafeMotion'],
  SkiSafe_MotionEvents: function () { return SkiSafeMotion.events; }
};
autoAddDeps(SkiSafeMotionLib, '$SkiSafeMotion');
mergeInto(LibraryManager.library, SkiSafeMotionLib);
