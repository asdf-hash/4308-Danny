using System.Collections;
using System.IO;
using System.Reflection;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace SkiSafe.Tests
{
    /// <summary>
    /// Lesson 4 smoke runs in play mode, Big and Little, Title → Play → Finale → Results, driven through the lesson's
    /// own input methods by reflection (HandleTap / HandleStand / the freeze panel). Temporary profile store; any
    /// logged error fails the test.
    /// </summary>
    public class LiftOffSmokeTests
    {
        string folder;
        static readonly FieldInfo StoreField = typeof(ProfileStore).GetField("defaultStore", BindingFlags.NonPublic | BindingFlags.Static);

        [SetUp]
        public void SetUp()
        {
            folder = Path.Combine(Path.GetTempPath(), "skisafe-liftoff-" + System.Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(folder);
            var store = new ProfileStore(folder);
            store.Load();
            StoreField.SetValue(null, store);
        }

        [TearDown]
        public void TearDown()
        {
            StoreField.SetValue(null, null);
            Time.timeScale = 1f;
            try { Directory.Delete(folder, true); } catch { }
        }

        [UnityTest, Timeout(180000)]
        public IEnumerator LiftOff_Big_FullRun_Awards()
        {
            var p = ProfileStore.Default.Create(new ProfileAvatar(AvatarAnimal.Fox, 4), AgeTier.Big);
            var lesson = (LiftOffLesson)null;
            yield return Load(l => lesson = l);
            Assert.IsNotNull(Instructor.Current, "instructor spawned");
            Assert.IsNotNull(Object.FindAnyObjectByType<SkierPoseRig>(), "kid pose rig built");
            Assert.Greater(Object.FindAnyObjectByType<LiftChairs>().chairs.Length, 10, "lift built");
            Assert.IsNotNull(lesson.raiseBarSign, "raise-the-bar sign");
            Assert.IsNotNull(lesson.unloadSign, "unload sign");
            foreach (var f in typeof(LiftOffLesson).GetFields(BindingFlags.Public | BindingFlags.Instance))
                if (f.FieldType == typeof(AudioClip)) Assert.IsNotNull(f.GetValue(lesson), "sound not assigned: " + f.Name);
            Flow(lesson).Go(LessonPhase.Play);
            var chair0 = Object.FindAnyObjectByType<LiftChairs>().chairs[0];
            Assert.AreEqual(chair0, Instructor.Current.transform.parent, "the instructor rides the kid's chair");
            Assert.IsTrue(Instructor.Current.Posture == null || Instructor.Current.Posture.IsSeated, "the instructor sits");

            int wrongs = 0;
            yield return WaitAwait(lesson);
            Assert.AreEqual(LiftOffStep.Bar, Run(lesson).Step);
            if (!(bool)Field(lesson, "pastSign")) { Tap(lesson, LiftOffLesson.TapBar); wrongs++; }   // too early
            yield return WaitFlag(lesson, "pastSign");
            yield return WaitAwait(lesson);
            Tap(lesson, LiftOffLesson.TapBar);
            yield return WaitAwait(lesson);
            Assert.AreEqual(LiftOffStep.Stand, Run(lesson).Step);
            if (!(bool)Field(lesson, "skisTouched")) { Stand(lesson); wrongs++; }                    // skis still in the air
            yield return WaitFlag(lesson, "skisTouched");
            yield return WaitAwait(lesson);
            Stand(lesson);

            float t = 0;
            while (t < 40f && FreezeAndChoose.Active == null) { t += Time.unscaledDeltaTime; yield return null; }
            Assert.IsNotNull(FreezeAndChoose.Active, "Big 'where now?' is a freeze-and-choose");
            Assert.AreEqual(4, FreezeAndChoose.Active.Round.Options.Count);
            Assert.AreEqual(LiftOffRules.MoveClear, FreezeAndChoose.Active.Round.Right.id);
            var kid = (Transform)Field(lesson, "kid");
            Assert.AreEqual(LiftTopGeo.YardY, kid.position.y, 0.05f, "glided down to the yard");
            Assert.Less(kid.position.z, LiftTopGeo.RampBottomZ, "stopped past the ramp bottom");
            Pick(FreezeAndChoose.Active.Round.Right);

            yield return WaitFor(lesson, LessonPhase.Results, 60f);
            Assert.AreEqual(wrongs, Run(lesson).WrongIds.Count);
            Assert.AreEqual(LiftOffRules.Stars(3 - wrongs, AgeTier.Big), p.GetStars(LiftOffRules.Lesson));
            Assert.Less(Vector3.Distance(kid.position, LiftTopGeo.ClearSpot), 0.2f, "moved clear to the side");
            Assert.IsNull(kid.parent, "off the chair");
            Assert.IsNull(Instructor.Current.transform.parent, "the instructor got off too");
            Assert.Less(Vector3.Distance(Instructor.Current.transform.position, lesson.instructorSpot.position), 0.2f, "the instructor moved to his own side");
            Assert.Greater(Vector3.Distance(Instructor.Current.transform.position, kid.position), 2f, "apart from the kid");
        }

        [UnityTest, Timeout(180000)]
        public IEnumerator LiftOff_Little_GuidedRun_Awards()
        {
            var p = ProfileStore.Default.Create(new ProfileAvatar(AvatarAnimal.Bear, 4), AgeTier.Little);
            var lesson = (LiftOffLesson)null;
            yield return Load(l => lesson = l);
            Flow(lesson).Go(LessonPhase.Play);
            yield return WaitAwait(lesson);
            Assert.AreEqual(LiftOffStep.Bar, Run(lesson).Step);
            yield return WaitFlag(lesson, "pastSign");
            yield return null;
            Assert.IsNotNull(Instructor.Current.CueTarget, "Little: 'bar up now' with the bar pointed out");
            Tap(lesson, LiftOffLesson.TapBar);
            yield return WaitAwait(lesson);
            Assert.AreEqual(LiftOffStep.Stand, Run(lesson).Step);
            yield return WaitFlag(lesson, "skisTouched");
            yield return null;
            Assert.IsNotNull(Instructor.Current.CueTarget, "Little: 'stand now' when the skis touch");
            Stand(lesson);
            yield return WaitAwait(lesson, 40f);
            Assert.AreEqual(LiftOffStep.Clear, Run(lesson).Step);
            Assert.IsNull(FreezeAndChoose.Active, "Little taps a spot, no freeze panel");
            Assert.IsNotNull(Instructor.Current.CueTarget, "Little: the instructor points at the clear spot");
            Tap(lesson, LiftOffLesson.TapBottom);   // one wrong pick: stays in the chairs' way
            yield return WaitAwait(lesson);
            Tap(lesson, LiftOffLesson.TapClear);
            yield return WaitFor(lesson, LessonPhase.Results, 60f);
            Assert.AreEqual(LiftOffRules.Stars(2, AgeTier.Little), p.GetStars(LiftOffRules.Lesson));
            CollectionAssert.AreEqual(new[] { LiftOffRules.StopBottom }, Run(lesson).WrongIds);
        }

        // ───────────── helpers ─────────────

        static IEnumerator Load(System.Action<LiftOffLesson> got)
        {
            SceneManager.LoadScene(SceneFlow.LiftOff);
            for (int i = 0; i < 10; i++) yield return null;
            Assert.AreEqual(SceneFlow.LiftOff, SceneManager.GetActiveScene().name);
            var l = Object.FindAnyObjectByType<LiftOffLesson>();
            Assert.IsNotNull(l, "no lift-off lesson in scene");
            Assert.AreEqual(LessonPhase.Title, Flow(l).Phase);
            got(l);
        }

        static void Pick(ChoiceOption id) =>
            typeof(FreezeAndChoose).GetMethod("OnPick", BindingFlags.NonPublic | BindingFlags.Instance).Invoke(FreezeAndChoose.Active, new object[] { id });

        static LessonFlow Flow(MonoBehaviour l) =>
            (LessonFlow)typeof(LessonBase).GetProperty("Flow", BindingFlags.NonPublic | BindingFlags.Instance).GetValue(l);

        static object Field(MonoBehaviour l, string name) =>
            l.GetType().GetField(name, BindingFlags.NonPublic | BindingFlags.Instance).GetValue(l);

        static LiftOffRun Run(MonoBehaviour l) => (LiftOffRun)Field(l, "run");

        static void Tap(MonoBehaviour l, string target) =>
            l.GetType().GetMethod("HandleTap", BindingFlags.NonPublic | BindingFlags.Instance).Invoke(l, new object[] { target });

        static void Stand(MonoBehaviour l) =>
            l.GetType().GetMethod("HandleStand", BindingFlags.NonPublic | BindingFlags.Instance).Invoke(l, null);

        static IEnumerator WaitAwait(MonoBehaviour l, float seconds = 30f) => WaitFlag(l, "awaitingTap", seconds);

        static IEnumerator WaitFlag(MonoBehaviour l, string field, float seconds = 30f)
        {
            float t = 0;
            while (t < seconds && !(bool)Field(l, field)) { t += Time.unscaledDeltaTime; yield return null; }
            Assert.IsTrue((bool)Field(l, field), "never became true: " + field);
        }

        static IEnumerator WaitFor(MonoBehaviour l, LessonPhase phase, float seconds)
        {
            float t = 0;
            while (t < seconds && !Flow(l).Is(phase)) { t += Time.unscaledDeltaTime; yield return null; }
            Assert.AreEqual(phase, Flow(l).Phase);
        }
    }
}
