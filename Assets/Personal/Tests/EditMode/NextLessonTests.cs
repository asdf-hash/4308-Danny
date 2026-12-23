using NUnit.Framework;

namespace SkiSafe.Tests
{
    public class NextLessonTests
    {
        [Test]
        public void NextScene_FollowsTheMap_AndEndsAtTheLastBuiltLesson()
        {
            Assert.AreEqual(SceneFlow.Falling, LessonCatalog.NextScene(GearUpRules.Lesson));
            Assert.AreEqual(SceneFlow.Lift, LessonCatalog.NextScene(FallRules.Lesson));
            Assert.AreEqual(SceneFlow.LiftOff, LessonCatalog.NextScene(LiftRules.Lesson));
            Assert.IsNull(LessonCatalog.NextScene(LiftOffRules.Lesson), "the slope lesson is not built yet");
            Assert.IsNull(LessonCatalog.NextScene("nope"));
        }
    }
}
