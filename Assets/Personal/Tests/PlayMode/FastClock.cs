using System;
using System.Globalization;
using NUnit.Framework.Interfaces;
using SkiSafe.Tests;
using UnityEngine;
using UnityEngine.TestRunner;

[assembly: TestRunCallback(typeof(FastClock))]

namespace SkiSafe.Tests
{
    /// <summary>
    /// Runs every play-mode test on a fixed 1/60 s <see cref="GameClock"/> with no frame cap: the game sees the same frames as
    /// at 60 fps, only sooner. Env SKISAFE_TEST_SPEED = 1, 2, 4... caps it at that multiple of real time (unset / 0 = flat out).
    /// Logs the multiple each test reached.
    /// </summary>
    public class FastClock : ITestRunCallback
    {
        float clock0;
        double real0;

        public void RunStarted(ITest testsToRun) { }
        public void RunFinished(ITestResult testResults) => GameClock.Release();

        public void TestStarted(ITest test)
        {
            if (test.IsSuite || !Application.isPlaying) return;
            float.TryParse(Environment.GetEnvironmentVariable("SKISAFE_TEST_SPEED"), NumberStyles.Float, CultureInfo.InvariantCulture, out float speed);
            GameClock.Fix(PolishTolerances.Dt, speed > 0f ? Mathf.RoundToInt(speed / PolishTolerances.Dt) : -1);
            clock0 = GameClock.Time;
            real0 = Time.realtimeSinceStartupAsDouble;
        }

        public void TestFinished(ITestResult result)
        {
            if (result.Test.IsSuite || !Application.isPlaying) return;
            float game = GameClock.Time - clock0;
            double real = Time.realtimeSinceStartupAsDouble - real0;
            if (game > 1f) Log.Info("speed", $"{result.Test.Name}: {game:F1} s of game in {real:F1} s = {game / Math.Max(real, 1e-3):F1}x");
        }
    }
}
