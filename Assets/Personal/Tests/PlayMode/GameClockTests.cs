using System.Collections;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

namespace SkiSafe.Tests
{
    /// <summary>The clock the fast test runs rely on: one fixed step per frame, whatever the machine or timeScale does.</summary>
    public class GameClockTests
    {
        [TearDown] public void TearDown() => Time.timeScale = 1f;

        [UnityTest]
        public IEnumerator EveryFrame_IsOneStep_AlsoWhileFrozen()
        {
            Assert.IsTrue(GameClock.IsFixed, "FastClock fixes the clock before every test");
            Time.timeScale = 0f;
            float t0 = GameClock.Time;
            int f0 = Time.frameCount;
            yield return GameClock.Wait(1f);
            Assert.AreEqual(60, Time.frameCount - f0, 1, "a 1 s wait = 60 frames");
            Assert.AreEqual(1f, GameClock.Time - t0, 0.02f);
            Assert.AreEqual(PolishTolerances.Dt, GameClock.DeltaTime, 1e-6f);
        }

        [UnityTest]
        public IEnumerator ScaledTime_KeepsStep()
        {
            Time.timeScale = 0.5f;
            yield return null;
            yield return null;
            Assert.AreEqual(PolishTolerances.Dt * 0.5f, Time.deltaTime, 1e-4f, "animators and Time.time follow the same frames");
        }

        [UnityTest]
        public IEnumerator Release_GoesBackToRealTime_WithoutJumpingBack()
        {
            yield return GameClock.Wait(2f);
            float before = GameClock.Time;
            GameClock.Release();
            Assert.IsFalse(GameClock.IsFixed);
            Assert.GreaterOrEqual(GameClock.Time, before - 0.001f);
            Assert.AreEqual(0f, Time.captureDeltaTime);
        }
    }
}
