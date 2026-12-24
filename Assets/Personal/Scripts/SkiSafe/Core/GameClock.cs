using UnityEngine;

namespace SkiSafe
{
    /// <summary>
    /// The clock every lesson, character and screen runs on: real time that ignores <see cref="UnityEngine.Time.timeScale"/>
    /// (the freeze moments slow that down). In the game it is exactly Unity's unscaled time. The play-mode tests call
    /// <see cref="Fix"/>: every frame then counts as one fixed step, however long it really took, so a run can go faster than
    /// real time and a slow frame is never a jump. Always use this instead of Time.unscaledTime / WaitForSecondsRealtime.
    /// </summary>
    public static class GameClock
    {
        static float step;          // 0 = real time
        static double startTime;    // clock and frame when the step was fixed
        static int startFrame;
        static double offset;       // keeps the clock from jumping back when a fixed run ends (0 in the game)

        public static bool IsFixed => step > 0f;
        public static float DeltaTime => IsFixed ? step : UnityEngine.Time.unscaledDeltaTime;
        public static float Time => (float)Now;
        static double Now => IsFixed
            ? startTime + (UnityEngine.Time.frameCount - startFrame) * (double)step
            : UnityEngine.Time.unscaledTimeAsDouble + offset;

        /// <summary>Tests only: each frame lasts <paramref name="seconds"/>; <paramref name="maxFps"/> -1 = as fast as the machine can.</summary>
        public static void Fix(float seconds, int maxFps = -1)
        {
            startTime = Now;
            startFrame = UnityEngine.Time.frameCount;
            step = seconds;
            UnityEngine.Time.captureDeltaTime = seconds;   // scaled time and animators follow
            QualitySettings.vSyncCount = 0;
            Application.targetFrameRate = maxFps;
        }

        /// <summary>Back to real time.</summary>
        public static void Release()
        {
            if (!IsFixed) return;
            double now = Now;
            step = 0f;
            offset = now - UnityEngine.Time.unscaledTimeAsDouble;
            UnityEngine.Time.captureDeltaTime = 0f;
        }

        /// <summary>The game's frame cap; ignored while a test run sets its own.</summary>
        public static void CapFrameRate(int fps) { if (!IsFixed) Application.targetFrameRate = fps; }

        /// <summary>WaitForSecondsRealtime on this clock.</summary>
        public static CustomYieldInstruction Wait(float seconds) => new WaitOnClock(seconds);

        class WaitOnClock : CustomYieldInstruction
        {
            readonly double until;
            public WaitOnClock(float seconds) { until = Now + seconds; }
            public override bool keepWaiting => Now < until;
        }
    }
}
