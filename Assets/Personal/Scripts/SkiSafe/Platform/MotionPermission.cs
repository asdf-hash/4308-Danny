#if UNITY_WEBGL && !UNITY_EDITOR
using System.Runtime.InteropServices;
#endif

namespace SkiSafe
{
    /// <summary>
    /// Tilt-sensor permission (WebGL). <see cref="Arm"/> on the boot screen: on iOS the next tap anywhere asks for
    /// motion permission (it must happen inside a real browser tap, see Plugins/WebGL/SkiSafeMotion.jslib).
    /// Elsewhere it just starts listening. <see cref="State"/> feeds the debug overlay so a device test can see
    /// whether tilt events arrive inside the itch.io frame. Editor/Android: always "not needed".
    /// </summary>
    public static class MotionPermission
    {
        public enum Status { Unknown = 0, Granted = 1, Denied = 2, NotNeeded = 3, Unsupported = 4, Arriving = 5 }

#if UNITY_WEBGL && !UNITY_EDITOR
        [DllImport("__Internal")] static extern int SkiSafe_MotionArm();
        [DllImport("__Internal")] static extern int SkiSafe_MotionState();
        [DllImport("__Internal")] static extern int SkiSafe_MotionEvents();
        public static Status State => (Status)SkiSafe_MotionState();
        public static int Events => SkiSafe_MotionEvents();
        static int Native() => SkiSafe_MotionArm();
#else
        public static Status State => Status.NotNeeded;
        public static int Events => 0;
        static int Native() => (int)Status.NotNeeded;
#endif

        static Status last = (Status)(-1);

        public static void Arm()
        {
            var s = (Status)Native();
            Log.Info("motion", "armed: " + s);
            Poll();
        }

        /// <summary>Logs a state change and mirrors it (plus event count) into the debug overlay.</summary>
        public static void Poll()
        {
            var s = State;
            if (s != last) { Log.State("motion", last < 0 ? "-" : last.ToString(), s); last = s; }
            DebugInfo.Set("motion", s + " (" + Events + " events)");
        }
    }
}
