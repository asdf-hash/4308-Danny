using System.Collections;
using System.IO;
using System.Linq;
using System.Reflection;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace SkiSafe.Tests
{
    /// <summary>
    /// Lesson 3 smoke runs in play mode, Big and Little, Title → Play → Finale → Results, driven through the
    /// lesson's own input methods by reflection (HandleTap / HandleAction). Temporary profile store; any logged
    /// error fails the test.
    /// </summary>
    public class LiftSmokeTests
    {
        string folder;
        static readonly FieldInfo StoreField = typeof(ProfileStore).GetField("defaultStore", BindingFlags.NonPublic | BindingFlags.Static);

        [SetUp]
        public void SetUp()
        {
            folder = Path.Combine(Path.GetTempPath(), "skisafe-lift-" + System.Guid.NewGuid().ToString("N"));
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
            PolishWatch.Cleanup();
            try { Directory.Delete(folder, true); } catch { }
        }

        [UnityTest, Timeout(180000)]
        public IEnumerator Lift_Big_FullRun_Awards()
        {
            var p = ProfileStore.Default.Create(new ProfileAvatar(AvatarAnimal.Fox, 5), AgeTier.Big);
            var lesson = (LiftOnLesson)null;
            yield return Load(l => lesson = l);
            Assert.IsNotNull(Instructor.Current, "instructor spawned");
            Assert.IsNotNull(Object.FindAnyObjectByType<SkierPoseRig>(), "kid pose rig built");
            Assert.IsNotNull(Object.FindAnyObjectByType<LiftChairs>(), "lift built");
            Assert.Greater(Object.FindAnyObjectByType<LiftChairs>().chairs.Length, 10);
            foreach (var f in typeof(LiftOnLesson).GetFields(BindingFlags.Public | BindingFlags.Instance))
                if (f.FieldType == typeof(AudioClip)) Assert.IsNotNull(f.GetValue(lesson), "sound not assigned: " + f.Name);
            var watch = PolishWatch.Begin("lift_on", "big");
            Flow(lesson).Go(LessonPhase.Play);

            float t = 0;
            while (t < 25f && FreezeAndChoose.Active == null) { t += Time.unscaledDeltaTime; yield return null; }
            Assert.IsNotNull(FreezeAndChoose.Active, "Big poles step is a freeze-and-choose");
            Assert.AreEqual(LiftStep.Poles, Run(lesson).Step);
            Assert.AreEqual(4, FreezeAndChoose.Active.Round.Options.Count);
            Pick(FreezeAndChoose.Active.Round.Right);

            // line step: the red line is tappable at once; tapping before the chair in front has passed is wrong
            yield return WaitAwait(lesson);
            Assert.AreEqual(LiftStep.Line, Run(lesson).Step);
            Assert.IsFalse((bool)Field(lesson, "prevPassed"), "the chair in front is still coming");
            var hints = new System.Collections.Generic.List<string>();
            System.Action<string> onHint = h => hints.Add(h);
            StrongHint.Given += onHint;
            try
            {
            Tap(lesson, LiftOnLesson.TapLine);
            Assert.AreEqual(LiftStep.Line, Run(lesson).Step, "early tap: stays on the blue line");
            CollectionAssert.Contains(Run(lesson).WrongIds, LiftRules.LineEarly);
            yield return WaitAwait(lesson);
            if (!(bool)Field(lesson, "prevPassed"))
            {
                Tap(lesson, LiftOnLesson.TapLine);   // 2nd wrong: strong hint, given once the chair in front has passed
                yield return WaitAwait(lesson);
            }
            yield return WaitPassed(lesson);
            yield return null;
            Assert.AreEqual(1, hints.Count, "2nd wrong line tap: one strong hint");
            Assert.AreEqual(Object.FindAnyObjectByType<LiftOnLesson>().loadLine.name, hints[0], "the strong hint is on the red line");
            Assert.AreSame(Object.FindAnyObjectByType<LiftOnLesson>().loadLine, Instructor.Current.CueTarget, "the instructor points at the red line");
            yield return WaitAwait(lesson);
            Tap(lesson, LiftOnLesson.TapLine);
            yield return WaitAwait(lesson);
            Assert.AreEqual(LiftStep.LookBack, Run(lesson).Step);
            AssertWaitSpotAndRedLine(lesson);
            Tap(lesson, LiftOnLesson.TapChair);
            yield return WaitAwait(lesson);
            Assert.AreEqual(LiftStep.Sit, Run(lesson).Step);
            Assert.IsFalse((bool)Field(lesson, "sitWindow"), "the chair is still far off");
            Tap(lesson, LiftOnLesson.TapChair);   // one wrong pick: too early
            // the chair keeps coming; tap once it is inside the window: the riders sit on the MOVING chair
            var lift = Object.FindAnyObjectByType<LiftChairs>();
            t = 0;
            while (t < 15f && !((bool)Field(lesson, "sitWindow") && (bool)Field(lesson, "awaitingTap"))) { t += Time.unscaledDeltaTime; yield return null; }
            Assert.IsTrue((bool)Field(lesson, "sitWindow"), "the sit window never opened");
            Tap(lesson, LiftOnLesson.TapChair);
            float minSpeed = float.MaxValue;
            t = 0;
            while (t < 10f && !(bool)Field(lesson, "seated")) { minSpeed = Mathf.Min(minSpeed, lift.Speed); t += Time.unscaledDeltaTime; yield return null; }
            Assert.IsTrue((bool)Field(lesson, "seated"), "kid sat");
            Assert.IsFalse((bool)Field(lesson, "operatorStop"), "tapped in time: no operator stop");
            Assert.Greater(minSpeed, 1f, "the chair kept moving while the riders sat down");
            t = 0;
            while (t < 25f && Run(lesson).Step != LiftStep.Warn) { t += Time.unscaledDeltaTime; yield return null; }
            Assert.AreEqual(LiftStep.Warn, Run(lesson).Step);
            t = 0;
            while (t < 25f && FreezeAndChoose.Active == null) { t += Time.unscaledDeltaTime; yield return null; }
            Assert.IsNotNull(FreezeAndChoose.Active, "Big warn step is a freeze-and-choose");
            if (SystemInfo.graphicsDeviceType != UnityEngine.Rendering.GraphicsDeviceType.Null)   // -nographics: the tiles are text, no bubble is rendered
                Assert.Greater(LiftWarnBubble.LastTailGain, 0.1f, "the speech bubble's tail points at the kid's head in the warn tile");
            yield return new WaitForSecondsRealtime(0.4f);
            Assert.AreEqual(0f, lift.Speed, 1e-4f, "the lift pauses while the choice is up");
            Assert.AreEqual(4, FreezeAndChoose.Active.Round.Options.Count);
            foreach (var o in FreezeAndChoose.Active.Round.Options)
                if (o.id == LiftRules.BarEarly) { Pick(o); break; }                  // wrong pick: bar before the warning
            t = 0;
            yield return WaitPanelFree();
            foreach (var o in FreezeAndChoose.Active.Round.Options)
                if (o.id == LiftRules.LeanReach) { Pick(o); break; }                 // 2nd wrong pick on the tiles: strong hint at the right tile
            t = 0;
            while (t < 20f && Instructor.Current != null && Instructor.Current.IsTalking) { t += Time.unscaledDeltaTime; yield return null; }
            yield return null;
            yield return WaitPanelFree();
            CollectionAssert.Contains(hints, LiftRules.Warn, "2nd wrong tile: the right tile gets the strong hint");
            Pick(FreezeAndChoose.Active.Round.Right);
            yield return new WaitForSecondsRealtime(0.35f);
            Assert.AreEqual(1.1f, lift.Speed, 0.01f, "right pick: the lift carries on at once at its riding speed");
            yield return WaitAwait(lesson);
            Assert.AreEqual(LiftStep.Bar, Run(lesson).Step);
            Assert.Greater(lift.Speed, 1f, "still riding during the bar step");
            yield return AssertBarGlows(lesson);
            {
                var ch = lift.chairs[(int)Field(lesson, "chair")];
                yield return LiftSeatClipCheck.Check(ch, Object.FindAnyObjectByType<SkierPoseRig>().transform, Instructor.Current.transform, "lift_on bar");
            }
            Tap(lesson, LiftOnLesson.TapBar);
            yield return WaitFor(lesson, LessonPhase.Results, 40f);
            yield return SceneSmokeTests.AssertKidInResults(lesson, "kid");
            }
            finally { StrongHint.Given -= onHint; }
            yield return SceneSmokeTests.PolishEnd(watch);
            Assert.AreEqual(LiftRules.Stars(3, AgeTier.Big), p.GetStars(LiftRules.Lesson), "3 of 6 steps first try (poles, look back, bar)");
            Assert.AreEqual(2, hints.Count, "one strong hint per step with 2 wrong answers (line, warning); sit had 1 wrong: none");
            CollectionAssert.AreEquivalent(new[] { LiftRules.LineEarly, LiftRules.LineEarly, LiftRules.SitEarly, LiftRules.BarEarly, LiftRules.LeanReach }, Run(lesson).WrongIds);

            Assert.IsTrue((bool)Field(lesson, "seated"), "kid sat on the chair");
            AssertCoachRidesWithKid(lesson);
        }

        /// <summary>Kid's wait spot: beside the lane facing it; after the line step the kid stands on the red line facing up the lift.</summary>
        static void AssertWaitSpotAndRedLine(LiftOnLesson lesson)
        {
            var kid = GameObject.Find("Kid Skier").transform;
            Assert.Less(Vector3.Distance(kid.position, lesson.kidSpot.position), 0.02f, "slid onto the red line");
            Assert.AreEqual(0f, Mathf.DeltaAngle(0f, kid.eulerAngles.y), 1f, "turned to face up the lift");
            Assert.Greater(lesson.kidStartSpot.position.x, LiftChairGeo.Width * 0.5f + 1f, "the wait spot is beside the lane, out of the chairs' path");
            Assert.AreEqual(-90f, Mathf.DeltaAngle(0f, lesson.kidStartSpot.eulerAngles.y), 1f, "waiting facing the lane");
        }

        /// <summary>The kid's hips are on her seat (not sat in front of the chair with the legs stretched to it).</summary>
        static void AssertKidOnSeat(LiftOnLesson lesson)
        {
            var lift = Object.FindAnyObjectByType<LiftChairs>();
            var chair = lift.chairs[(int)Field(lesson, "chair")];
            var kid = (Transform)Field(lesson, "kid");
            Assert.AreSame(chair, kid.parent, "the kid rides in her chair");
            Transform hips = null;
            foreach (var b in kid.GetComponentsInChildren<Transform>()) if (b.name == "Bone.002") { hips = b; break; }
            Assert.IsNotNull(hips, "kid hips bone");
            Vector3 seat = chair.TransformPoint(LiftChairGeo.KidSeatLocal);
            Vector3 off = hips.position - seat;
            off.y = 0f;
            Assert.Less(off.magnitude, 0.3f, "kid's hips over her seat");
        }

        static void AssertCoachRidesWithKid(LiftOnLesson lesson)
        {
            var coach = Instructor.Current;
            Assert.IsNotNull(coach.Posture, "instructor has a posture");
            Assert.IsTrue(coach.Posture.IsSeated, "instructor sat on the chair");
            var lift = Object.FindAnyObjectByType<LiftChairs>();
            var chair = lift.chairs[(int)Field(lesson, "chair")];
            Assert.AreSame(chair, coach.transform.parent, "instructor rides in the kid's chair");
            Assert.AreEqual(LiftChairGeo.CoachSeatX, coach.transform.localPosition.x, 0.01f, "on his own seat");
        }

        [UnityTest, Timeout(180000)]
        public IEnumerator Lift_Little_GuidedRun_Awards() => LittleRun(false);

        /// <summary>SIT tapped while the operator is braking the chair (close, still moving): the kid waits for it to stop, then sits on the seat (was: sat down in front of it, legs stretched to the seat).</summary>
        [UnityTest, Timeout(180000)]
        public IEnumerator Lift_Little_SitWhileBraking_SitsOnTheSeat() => LittleRun(true);

        static IEnumerator LittleRun(bool tapWhileBraking)
        {
            var p = ProfileStore.Default.Create(new ProfileAvatar(AvatarAnimal.Bear, 5), AgeTier.Little);
            var lesson = (LiftOnLesson)null;
            yield return Load(l => lesson = l);
            var watch = PolishWatch.Begin("lift_on", tapWhileBraking ? "little_sit_braking" : "little");
            Flow(lesson).Go(LessonPhase.Play);
            yield return WaitAwait(lesson);
            Assert.AreEqual(LiftStep.Poles, Run(lesson).Step);
            Assert.IsTrue(FreezeAndChoose.Active == null, "Little taps the poles, no freeze panel");   // (== null: a destroyed panel from an earlier test is Unity's fake null)
            Assert.AreEqual(InstructorGestures.Kind.ReachOut, Instructor.Current.Gestures.Current, "instructor reaches for the poles");
            Tap(lesson, LiftOnLesson.TapPoles);

            // line step: the instructor points at the chair in front going by; red-line taps are ignored until it has passed
            float t = 0;
            while (t < 30f && Run(lesson).Step != LiftStep.Line) { t += Time.unscaledDeltaTime; yield return null; }
            Assert.AreEqual(LiftStep.Line, Run(lesson).Step);
            var lift = Object.FindAnyObjectByType<LiftChairs>();
            int prev = ((int)Field(lesson, "chair") + 1) % lift.Count;
            Assert.AreSame(lift.chairs[prev], Instructor.Current.CueTarget, "Little: the instructor points at the passing chair");
            int ignored = 0;
            for (t = 0; t < 30f && !(bool)Field(lesson, "prevPassed"); t += Time.unscaledDeltaTime)
            {
                Tap(lesson, LiftOnLesson.TapLine);
                Assert.IsFalse(Run(lesson).Solved, "tap before the chair passed must be ignored");
                Assert.AreEqual(0, Run(lesson).WrongThisStep, "ignored, not wrong");
                ignored++;
                yield return null;
            }
            Assert.IsTrue((bool)Field(lesson, "prevPassed"), "the chair in front never passed");
            Assert.Greater(ignored, 10, "taps were tried while the chair was still coming");
            yield return WaitAwait(lesson);
            Assert.AreSame(Object.FindAnyObjectByType<LiftOnLesson>().loadLine, Instructor.Current.CueTarget, "Little: now the red line is cued");
            Tap(lesson, LiftOnLesson.TapLine);
            yield return WaitAwait(lesson);
            Assert.AreEqual(LiftStep.LookBack, Run(lesson).Step);
            Assert.IsNotNull(Instructor.Current.CueTarget, "Little: the instructor points at the chair");
            Tap(lesson, LiftOnLesson.TapChair);
            yield return WaitAwait(lesson);
            Assert.AreEqual(LiftStep.Sit, Run(lesson).Step);
            if (tapWhileBraking)
            {
                for (t = 0; t < 30f && !(bool)Field(lesson, "operatorStop"); t += Time.unscaledDeltaTime) yield return null;
                Assert.IsTrue((bool)Field(lesson, "operatorStop"), "the operator started braking");
                Assert.IsFalse((bool)Field(lesson, "chairAtLegs"), "tapped while the chair is still coming");
                Tap(lesson, LiftOnLesson.TapChair);
            }
            else
            {
                // Little misses the moving chair (no tap): the operator stops it at the legs, no wrong answer, "sit now"
                yield return WaitChair(lesson);
                Assert.IsTrue((bool)Field(lesson, "operatorStop"), "missed: the operator stopped the chair");
                Assert.AreEqual(0f, Object.FindAnyObjectByType<LiftChairs>().Speed, "the chair waits at the legs");
                Assert.AreSame(lift.chairs[(int)Field(lesson, "chair")], Instructor.Current.CueTarget, "Little: 'sit now' at the stopped chair");
                Tap(lesson, LiftOnLesson.TapChair);
            }
            yield return WaitAwait(lesson);
            Assert.AreEqual(LiftStep.Bar, Run(lesson).Step);
            AssertKidOnSeat(lesson);
            yield return AssertBarGlows(lesson);
            Tap(lesson, LiftOnLesson.TapBar);
            yield return WaitFor(lesson, LessonPhase.Results, 40f);
            yield return SceneSmokeTests.AssertKidInResults(lesson, "kid");
            yield return SceneSmokeTests.PolishEnd(watch);
            Assert.AreEqual(3, p.GetStars(LiftRules.Lesson));
            Assert.IsEmpty(Run(lesson).WrongIds);
            AssertCoachRidesWithKid(lesson);
        }

        /// <summary>
        /// The bar is never lowered: the lift slows smoothly and the chair stops exactly at the first tower, the bar
        /// step still waiting (glowing, the coach pointing at it). Lowering it then carries on at cruise speed.
        /// </summary>
        [UnityTest, Timeout(240000)]
        public IEnumerator Lift_Little_BarLate_StopsAtFirstTower()
        {
            var p = ProfileStore.Default.Create(new ProfileAvatar(AvatarAnimal.Bear, 5), AgeTier.Little);
            var lesson = (LiftOnLesson)null;
            yield return Load(l => lesson = l);
            var watch = PolishWatch.Begin("lift_on", "little_bar_late");
            Flow(lesson).Go(LessonPhase.Play);
            yield return WaitAwait(lesson);
            Tap(lesson, LiftOnLesson.TapPoles);
            float t = 0;
            while (t < 30f && Run(lesson).Step != LiftStep.Line) { t += Time.unscaledDeltaTime; yield return null; }
            yield return WaitPassed(lesson);
            yield return WaitAwait(lesson);
            Tap(lesson, LiftOnLesson.TapLine);
            yield return WaitAwait(lesson);
            Tap(lesson, LiftOnLesson.TapChair);                // look back
            yield return WaitAwait(lesson);
            yield return WaitChair(lesson);                    // (missed the sit window: the operator stops it, no penalty)
            yield return WaitAwait(lesson);
            Tap(lesson, LiftOnLesson.TapChair);
            yield return WaitAwait(lesson);
            Assert.AreEqual(LiftStep.Bar, Run(lesson).Step);

            // bar left up: the lift speeds up, then slows toward the first tower and stops there
            var lift = Object.FindAnyObjectByType<LiftChairs>();
            var chair = lift.chairs[(int)Field(lesson, "chair")];
            float peak = 0f, last = lift.Speed, maxDecel = 0f;
            bool told = false;
            for (t = 0; t < 60f; t += Time.unscaledDeltaTime)
            {
                yield return null;
                peak = Mathf.Max(peak, lift.Speed);
                maxDecel = Mathf.Max(maxDecel, (last - lift.Speed) / Mathf.Max(1e-3f, Time.unscaledDeltaTime));
                last = lift.Speed;
                told |= (bool)Field(lesson, "slowTold");
                if (lift.Speed == 0f && peak > 1f) break;
            }
            Assert.Greater(peak, 1f, "the lift rode at cruise first");
            Assert.AreEqual(0f, lift.Speed, "the chair stopped");
            Assert.Less(maxDecel, 0.7f, "a gentle slowdown, no sudden stop (m/s², only the last few mm/s reach 0.6)");
            Assert.IsTrue(told, "the instructor said the lift is slowing");
            float stopZ = LiftChairGeo.FirstTowerZ - LiftChairGeo.TowerStopGap;
            Assert.AreEqual(stopZ, chair.position.z, 0.03f, "stopped at the first tower, not past it");
            Assert.AreEqual(LiftStep.Bar, Run(lesson).Step, "the bar step is still waiting");
            Assert.IsTrue((bool)Field(lesson, "awaitingTap"), "and still takes the answer");
            Assert.IsFalse(Run(lesson).Solved);
            Assert.AreEqual(0, Run(lesson).WrongThisStep, "no penalty for waiting");
            yield return new WaitForSecondsRealtime(1.5f);
            Assert.AreEqual(0f, lift.Speed, "it waits (no timer)");
            Assert.AreEqual(stopZ, chair.position.z, 0.03f);
            Assert.AreSame(Object.FindAnyObjectByType<LiftOnLesson>().GetType().GetProperty("KidBar", BindingFlags.NonPublic | BindingFlags.Instance).GetValue(lesson), Instructor.Current.CueTarget, "Little: the coach points at the bar");

            // the bar goes down: the lift eases back up to cruise
            Tap(lesson, LiftOnLesson.TapBar);
            float after = 0f;
            for (t = 0; t < 8f; t += Time.unscaledDeltaTime) { yield return null; after = Mathf.Max(after, lift.Speed); if (after > 1.05f) break; }
            Assert.Greater(after, 1.05f, "back to cruise speed after the bar went down");
            yield return WaitFor(lesson, LessonPhase.Results, 40f);
            yield return SceneSmokeTests.AssertKidInResults(lesson, "kid");
            yield return SceneSmokeTests.PolishEnd(watch);
            Assert.IsEmpty(Run(lesson).WrongIds);
        }

        // ───────────── helpers ─────────────

        static IEnumerator Load(System.Action<LiftOnLesson> got)
        {
            SceneManager.LoadScene(SceneFlow.Lift);
            for (int i = 0; i < 10; i++) yield return null;
            Assert.AreEqual(SceneFlow.Lift, SceneManager.GetActiveScene().name);
            var l = Object.FindAnyObjectByType<LiftOnLesson>();
            Assert.IsNotNull(l, "no lift lesson in scene");
            Assert.AreEqual(LessonPhase.Title, Flow(l).Phase);
            got(l);
        }

        /// <summary>Until the freeze panel takes picks again (a wrong pick's explanation has finished).</summary>
        static IEnumerator WaitPanelFree(float seconds = 25f)
        {
            var busy = typeof(FreezeAndChoose).GetField("busy", BindingFlags.NonPublic | BindingFlags.Instance);
            for (float t = 0; t < seconds && FreezeAndChoose.Active != null && (bool)busy.GetValue(FreezeAndChoose.Active); t += Time.unscaledDeltaTime) yield return null;
        }

        static void Pick(ChoiceOption id) =>
            typeof(FreezeAndChoose).GetMethod("OnPick", BindingFlags.NonPublic | BindingFlags.Instance).Invoke(FreezeAndChoose.Active, new object[] { id });

        static LessonFlow Flow(MonoBehaviour l) =>
            (LessonFlow)typeof(LessonBase).GetProperty("Flow", BindingFlags.NonPublic | BindingFlags.Instance).GetValue(l);

        static object Field(MonoBehaviour l, string name) =>
            l.GetType().GetField(name, BindingFlags.NonPublic | BindingFlags.Instance).GetValue(l);

        static LiftRun Run(MonoBehaviour l) => (LiftRun)Field(l, "run");

        static void Tap(MonoBehaviour l, string target) =>
            l.GetType().GetMethod("HandleTap", BindingFlags.NonPublic | BindingFlags.Instance).Invoke(l, new object[] { target });

        static void Act(MonoBehaviour l, LiftUi.Action a) =>
            l.GetType().GetMethod("HandleAction", BindingFlags.NonPublic | BindingFlags.Instance).Invoke(l, new object[] { a });

        /// <summary>At the bar step the real safety bar model's materials pulse (emission on, bright enough to see).</summary>
        static IEnumerator AssertBarGlows(MonoBehaviour l)
        {
            var bar = (Transform)l.GetType().GetProperty("KidBar", BindingFlags.NonPublic | BindingFlags.Instance).GetValue(l);
            Assert.IsNotNull(bar, "kid's bar");
            float peak = 0, tint = 0;
            for (float t = 0; t < 1.2f; t += Time.unscaledDeltaTime)
            {
                yield return null;
                foreach (var r in bar.GetComponentsInChildren<Renderer>())
                    foreach (var m in r.sharedMaterials)
                    {
                        Assert.IsTrue(m != null && (ToonMaterials.IsToon(m) || m.IsKeywordEnabled("_EMISSION")), "bar material without emission: " + r.name + " / " + (m != null ? m.name : "null"));
                        peak = Mathf.Max(peak, m.GetColor("_EmissionColor").maxColorComponent);
                        var bc = m.GetColor("_BaseColor");
                        tint = Mathf.Max(tint, bc.r - bc.b);   // the base colour pulses toward yellow (works without emission variants)
                    }
            }
            Assert.Greater(bar.GetComponentsInChildren<Renderer>().Length, 0, "bar has renderers");
            Assert.Greater(peak, 1f, "bar glow too dim");
            Assert.Greater(tint, 0.3f, "bar base colour does not pulse toward the glow colour");
        }

        static IEnumerator WaitAwait(MonoBehaviour l, float seconds = 30f)
        {
            float t = 0;
            while (t < seconds && !(bool)Field(l, "awaitingTap")) { t += Time.unscaledDeltaTime; yield return null; }
            Assert.IsTrue((bool)Field(l, "awaitingTap"), "lesson never waited for an answer");
        }

        static IEnumerator WaitPassed(MonoBehaviour l, float seconds = 30f)
        {
            float t = 0;
            while (t < seconds && !(bool)Field(l, "prevPassed")) { t += Time.unscaledDeltaTime; yield return null; }
            Assert.IsTrue((bool)Field(l, "prevPassed"), "the chair in front never passed the load point");
        }

        static IEnumerator WaitChair(MonoBehaviour l, float seconds = 30f)
        {
            float t = 0;
            while (t < seconds && !(bool)Field(l, "chairAtLegs")) { t += Time.unscaledDeltaTime; yield return null; }
            Assert.IsTrue((bool)Field(l, "chairAtLegs"), "the chair never reached the legs");
        }

        static IEnumerator WaitFor(MonoBehaviour l, LessonPhase phase, float seconds)
        {
            float t = 0;
            while (t < seconds && !Flow(l).Is(phase)) { t += Time.unscaledDeltaTime; yield return null; }
            Assert.AreEqual(phase, Flow(l).Phase);
        }
    }
}
