using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

namespace SkiSafe.Tests
{
    /// <summary>Lesson state flow: Title → Play → Finale → Results → (Play again | Exit), and refused jumps.</summary>
    public class LessonFlowTests
    {
        [Test]
        public void HappyPath_TitlePlayFinaleResultsExit()
        {
            var f = new LessonFlow("test");
            Assert.AreEqual(LessonPhase.None, f.Phase);
            Assert.IsTrue(f.Go(LessonPhase.Title));
            Assert.IsTrue(f.Go(LessonPhase.Play));
            Assert.IsTrue(f.Go(LessonPhase.Finale));
            Assert.IsTrue(f.Go(LessonPhase.Results));
            Assert.IsTrue(f.Go(LessonPhase.Exit));
            Assert.AreEqual(1, f.Attempts);
        }

        [Test]
        public void TryAgain_CountsAttempts()
        {
            var f = new LessonFlow("test");
            f.Go(LessonPhase.Title); f.Go(LessonPhase.Play); f.Go(LessonPhase.Results);
            Assert.IsTrue(f.Go(LessonPhase.Play));
            Assert.AreEqual(2, f.Attempts);
        }

        [Test]
        public void IllegalJumps_AreRefused_AndPhaseKept()
        {
            var f = new LessonFlow("test");
            LogAssert.Expect(LogType.Warning, new System.Text.RegularExpressions.Regex("refused None -> Results"));
            Assert.IsFalse(f.Go(LessonPhase.Results));
            Assert.AreEqual(LessonPhase.None, f.Phase);
            f.Go(LessonPhase.Title);
            LogAssert.Expect(LogType.Warning, new System.Text.RegularExpressions.Regex("refused Title -> Finale"));
            Assert.IsFalse(f.Go(LessonPhase.Finale));
            Assert.AreEqual(LessonPhase.Title, f.Phase);
            f.Go(LessonPhase.Exit);
            LogAssert.Expect(LogType.Warning, new System.Text.RegularExpressions.Regex("refused Exit -> Play"));
            Assert.IsFalse(f.Go(LessonPhase.Play));
        }

        [Test]
        public void MapButton_CanLeaveMidLesson()
        {
            var f = new LessonFlow("test");
            f.Go(LessonPhase.Title); f.Go(LessonPhase.Play);
            Assert.IsTrue(f.Go(LessonPhase.Exit));
            Assert.IsFalse(LessonFlow.Allowed(LessonPhase.None, LessonPhase.Exit));
        }

        [Test]
        public void ChangedEvent_ReportsFromAndTo()
        {
            var f = new LessonFlow("test");
            LessonPhase from = LessonPhase.Exit, to = LessonPhase.Exit;
            f.Changed += (a, b) => { from = a; to = b; };
            f.Go(LessonPhase.Title);
            Assert.AreEqual(LessonPhase.None, from);
            Assert.AreEqual(LessonPhase.Title, to);
        }

        [Test]
        public void MapCatalog_GearUpFallingLiftOnOffArePlayable()
        {
            int playable = 0;
            foreach (var s in LessonCatalog.Spots) if (s.Playable) playable++;
            Assert.AreEqual(4, playable);
            Assert.AreEqual(LiftOffRules.Lesson, LessonCatalog.Spots[3].id);
            Assert.AreEqual(SceneFlow.LiftOff, LessonCatalog.Spots[3].scene);
            Assert.AreEqual(LiftRules.Lesson, LessonCatalog.Spots[2].id);
            Assert.AreEqual(SceneFlow.Lift, LessonCatalog.Spots[2].scene);
            Assert.AreEqual(FallRules.Lesson, LessonCatalog.Spots[1].id);
            Assert.AreEqual(SceneFlow.Falling, LessonCatalog.Spots[1].scene);
            Assert.AreEqual(GearUpRules.Lesson, LessonCatalog.Spots[0].id);
            Assert.AreEqual(SceneFlow.GearUp, LessonCatalog.Spots[0].scene);
            Assert.AreEqual(SceneFlow.Boot, SceneFlow.BuildOrder[0]);
        }
    }
}
