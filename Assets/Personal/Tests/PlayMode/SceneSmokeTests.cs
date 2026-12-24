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
    /// Smoke tests in play mode: Boot, Map, Gear Up and Falling load without errors; Gear Up and Falling run Title → Play → Finale →
    /// Results in both tiers (drops driven by reflection: GearUpLesson lives in Assembly-CSharp). Uses a temporary
    /// profile store, so the real profiles on this machine are never touched. Any logged error fails the test.
    /// </summary>
    public class SceneSmokeTests
    {
        string folder;
        static readonly FieldInfo StoreField = typeof(ProfileStore).GetField("defaultStore", BindingFlags.NonPublic | BindingFlags.Static);

        [SetUp]
        public void SetUp()
        {
            folder = Path.Combine(Path.GetTempPath(), "skisafe-smoke-" + System.Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(folder);
            var store = new ProfileStore(folder);
            store.Load();
            StoreField.SetValue(null, store);
            QuickSpeech.Use();
        }

        [TearDown]
        public void TearDown()
        {
            StoreField.SetValue(null, null);
            QuickSpeech.Reset();
            Time.timeScale = 1f;
            PolishWatch.Cleanup();
            try { Directory.Delete(folder, true); } catch { }
        }

        static IEnumerator Load(string scene, int frames = 10)
        {
            SceneManager.LoadScene(scene);
            for (int i = 0; i < frames; i++) yield return null;
            Assert.AreEqual(scene, SceneManager.GetActiveScene().name);
        }

        [UnityTest]
        public IEnumerator Boot_And_Map_Load()
        {
            yield return Load(SceneFlow.Boot);
            Assert.IsNotNull(Object.FindAnyObjectByType<BootScreen>());
            ProfileStore.Default.Create(new ProfileAvatar(AvatarAnimal.Owl, 2), AgeTier.Little);
            yield return Load(SceneFlow.Map);
            Assert.IsNotNull(Object.FindAnyObjectByType<MapHub>());
        }

        [UnityTest]
        public IEnumerator GearUp_Big_FullRun_Awards()
        {
            var p = ProfileStore.Default.Create(new ProfileAvatar(AvatarAnimal.Fox, 0), AgeTier.Big);
            yield return Load(SceneFlow.GearUp);
            var lesson = Lesson();
            Assert.AreEqual(LessonPhase.Title, Flow(lesson).Phase);
            Assert.IsNotNull(Instructor.Current, "instructor spawned");
            var watch = PolishWatch.Begin("gear_up", "big");
            Flow(lesson).Go(LessonPhase.Play);
            yield return null;
            Assert.IsFalse((bool)Field(lesson, "gearReady"), "no cards while the instructor is still talking");
            yield return WaitGear(lesson);
            var items = GearItems();
            for (int i = 0; i < items.Length; i++)
                if (Good(items[i]) || i == FirstBad(items))
                {
                    Call(lesson, "HandleGearDrop", i);
                    for (float t = 0; t < 0.8f; t += GameClock.DeltaTime) yield return null;   // let each dressing animation play
                }
            Call(lesson, "HandleGearDone");
            yield return WaitFor(lesson, LessonPhase.Results, 15f);
            yield return AssertKidInResults(lesson, "dressSkier");
            yield return PolishEnd(watch);
            Assert.AreEqual(3, p.GetStars(GearUpRules.Lesson), "all good + 1 wrong = 3 stars");
        }

        /// <summary>Collision check: whichever way the instructor turns on the slope, its skis stay on the snow.</summary>
        [UnityTest]
        public IEnumerator Falling_InstructorTurns_SkisStayOnSnow()
        {
            ProfileStore.Default.Create(new ProfileAvatar(AvatarAnimal.Fox, 3), AgeTier.Little);
            yield return Load(SceneFlow.Falling);
            var coach = Instructor.Current;
            Assert.IsNotNull(coach);
            var t = coach.transform;
            var target = new GameObject("Turn Target").transform;
            float worst = 0f; string where = "";
            for (int angle = 0; angle < 360; angle += 45)
            {
                target.position = SlopeGeo.On(t.position + Quaternion.Euler(0, angle, 0) * Vector3.forward * 3f);
                coach.Cue(target);
                for (int f = 0; f < 90; f++)
                {
                    yield return null;
                    // the ski's ends (1.438 ahead of the boot, 0.679 behind, ×scale) against the slope
                    foreach (float z in new[] { 1.438f, -0.679f })
                    {
                        Vector3 end = t.position + t.forward * (z * t.lossyScale.z);
                        float sunk = SlopeGeo.On(end).y - end.y;
                        if (sunk > worst) { worst = sunk; where = "facing " + angle + "°, " + (z > 0 ? "tip" : "tail"); }
                    }
                }
            }
            coach.ClearCue();
            Object.Destroy(target.gameObject);
            Assert.Less(worst, 0.05f, "ski " + worst.ToString("F2") + " m into the snow (" + where + ")");
        }

        [UnityTest]
        public IEnumerator GearUp_Little_Pairs_Run()
        {
            var p = ProfileStore.Default.Create(new ProfileAvatar(AvatarAnimal.Bear, 1), AgeTier.Little);
            yield return Load(SceneFlow.GearUp);
            var lesson = Lesson();
            var watch = PolishWatch.Begin("gear_up", "little");
            Flow(lesson).Go(LessonPhase.Play);
            yield return null;
            Assert.IsFalse((bool)Field(lesson, "gearReady"), "no cards while the instructor is still talking");
            yield return WaitGear(lesson);
            var items = GearItems();
            for (int k = 0; k < GearUpRules.Pairs.Length; k++)
            {
                var pair = GearUpRules.Pairs[k];
                yield return WaitGear(lesson);
                if (k == 0) Call(lesson, "HandleGearDrop", Index(items, pair.bad));   // one wrong pick
                Call(lesson, "HandleGearDrop", Index(items, pair.good));
                float t = 0;
                while (t < 40f && (int)Field(lesson, "pairIndex") == k && Flow(lesson).Is(LessonPhase.Play)) { t += GameClock.DeltaTime; yield return null; }
            }
            yield return WaitFor(lesson, LessonPhase.Results, 15f);
            yield return AssertKidInResults(lesson, "dressSkier");
            yield return PolishEnd(watch);
            Assert.AreEqual(GearUpRules.LittleStars(GearUpRules.Pairs.Length - 1), p.GetStars(GearUpRules.Lesson));
        }

        [UnityTest, Timeout(180000)]
        public IEnumerator Falling_Big_FullRun_Awards()
        {
            var p = ProfileStore.Default.Create(new ProfileAvatar(AvatarAnimal.Fox, 3), AgeTier.Big);
            yield return Load(SceneFlow.Falling);
            var lesson = Lesson();
            Assert.AreEqual(LessonPhase.Title, Flow(lesson).Phase);
            Assert.IsNotNull(Instructor.Current, "instructor spawned");
            Assert.IsNotNull(Object.FindAnyObjectByType<SkierPoseRig>(), "kid pose rig built");
            foreach (var f in typeof(FallingLesson).GetFields(BindingFlags.Public | BindingFlags.Instance))
                if (f.FieldType == typeof(AudioClip) && !DroppedFoley.Contains(f.Name)) Assert.IsNotNull(f.GetValue(lesson), "sound not assigned: " + f.Name);
            var watch = PolishWatch.Begin("falling", "big");
            Flow(lesson).Go(LessonPhase.Play);
            yield return Answer(lesson, FallStep.Sit, FallRules.Forward);        // Big sit = tiles; one wrong pick: fall forward
            Assert.AreEqual(4, FreezeAndChoose.Active.Round.Options.Count, "Big: 4 picture tiles");
            yield return Answer(lesson, FallStep.Sit, FallRules.Side);
            // Big: both skis came off, no skis step (the feet swing across automatically)
            yield return Answer(lesson, FallStep.PushUp, FallRules.Hands);       // world target
            Assert.IsFalse(SkisOn(lesson, false) || SkisOn(lesson, true), "Big: both skis off after the fall");
            // tiles: two wrong picks -> the strong hint (shared rule), then first ski across, under the downhill foot
            string hinted = null;
            System.Action<string> onHint = id => hinted = id;
            StrongHint.Given += onHint;
            yield return Answer(lesson, FallStep.SkiOne, FallRules.FirstDownhill);
            yield return Answer(lesson, FallStep.SkiOne, FallRules.FirstUphill);
            float wait = 0;
            while (hinted == null && wait < 20f) { wait += GameClock.DeltaTime; yield return null; }
            StrongHint.Given -= onHint;
            Assert.AreEqual(FallRules.FirstAcross, hinted, "after 2 wrong picks the right tile gets the strong hint");
            yield return Answer(lesson, FallStep.SkiOne, FallRules.FirstAcross);
            yield return Answer(lesson, FallStep.ClearBootOne, FallRules.ClearFirst);
            yield return Answer(lesson, FallStep.StepInOne, FallRules.StepInFirst, () =>
                Assert.IsNotNull(Instructor.Current.CueTarget, "step in: the loose ski glows, the instructor points at it"));
            yield return Answer(lesson, FallStep.SkiTwo, FallRules.LooseAbove);   // tiles: the second one above
            yield return Answer(lesson, FallStep.ClearBootTwo, FallRules.ClearSecond);
            yield return Answer(lesson, FallStep.StepInTwo, FallRules.StepInSecond);
            yield return Answer(lesson, FallStep.MoveAside, FallRules.TrailSide);
            yield return WaitFor(lesson, LessonPhase.Results, 30f);
            yield return AssertKidInResults(lesson, "kid");
            yield return PolishEnd(watch);
            Assert.IsTrue(SkisOn(lesson, false) && SkisOn(lesson, true), "both skis back on");
            Assert.AreEqual(FallRules.Stars(7, AgeTier.Big), p.GetStars(FallRules.Lesson), "7 of 9 steps first try");
        }

        [UnityTest, Timeout(180000)]
        public IEnumerator Falling_Little_GuidedRun_Awards()
        {
            var p = ProfileStore.Default.Create(new ProfileAvatar(AvatarAnimal.Bear, 4), AgeTier.Little);
            yield return Load(SceneFlow.Falling);
            var lesson = Lesson();
            var watch = PolishWatch.Begin("falling", "little");
            Flow(lesson).Go(LessonPhase.Play);
            yield return Answer(lesson, FallStep.Sit, FallRules.Side, () =>
                Assert.IsNotNull(Instructor.Current.CueTarget, "Little sit: one world target, the instructor points at it"));
            yield return Answer(lesson, FallStep.Skis, FallRules.Downhill);      // tiles; one wrong pick: skis pointing downhill
            Assert.AreEqual(2, FreezeAndChoose.Active.Round.Options.Count, "Little: 2 picture tiles");
            Assert.IsNotNull(typeof(FreezeAndChoose).GetField("cued", BindingFlags.NonPublic | BindingFlags.Instance).GetValue(FreezeAndChoose.Active),
                "Little: the right tile glows after a wrong pick");
            yield return Answer(lesson, FallStep.Skis, FallRules.AcrossBelow);
            Assert.IsFalse(SkisOn(lesson, false), "Little: the uphill (left) ski came off");
            Assert.IsTrue(SkisOn(lesson, true), "…the downhill one is still on");
            yield return Answer(lesson, FallStep.PushUp, FallRules.Hands);
            yield return Answer(lesson, FallStep.SkiTwo, FallRules.LooseAbove);   // tiles: loose ski above you
            yield return Answer(lesson, FallStep.ClearBootTwo, FallRules.ClearSecond);
            yield return Answer(lesson, FallStep.StepInTwo, FallRules.StepInSecond);
            yield return Answer(lesson, FallStep.MoveAside, FallRules.TrailSide);
            yield return WaitFor(lesson, LessonPhase.Results, 30f);
            yield return AssertKidInResults(lesson, "kid");
            yield return PolishEnd(watch);
            Assert.IsTrue(SkisOn(lesson, false), "ski back on");
            Assert.AreEqual(FallRules.Stars(6, AgeTier.Little), p.GetStars(FallRules.Lesson), "6 of 7 steps first try");
        }

        /// <summary>Lets the results shot settle for a second, then judges the run.</summary>
        /// <summary>At the results the kid (private Transform field <paramref name="kidField"/>) is in the upper part of the screen, above the card.</summary>
        internal static IEnumerator AssertKidInResults(MonoBehaviour lesson, string kidField)
        {
            // the results camera eases in: until it has stood still for half a second (4 s at most)
            var cam = Camera.main.transform;
            Vector3 at = cam.position; Quaternion turn = cam.rotation;
            for (int i = 0, still = 0; i < 240 && still < 30; i++)
            {
                yield return null;
                still = i > 30 && Vector3.Distance(at, cam.position) < 0.0005f && Quaternion.Angle(turn, cam.rotation) < 0.02f ? still + 1 : 0;
                at = cam.position; turn = cam.rotation;
            }
            var kid = (Transform)lesson.GetType().GetField(kidField, BindingFlags.NonPublic | BindingFlags.Instance).GetValue(lesson);
            if (!kid.gameObject.activeInHierarchy) yield break;   // Gear Up hides the dressed skier at the results (Pip alone stands on the card): nothing to frame
            Assert.IsTrue(LessonFraming.KidInFrame(Camera.main, kid, LessonFraming.LooseRect),
                "Results: the kid is in view, viewport " + Camera.main.WorldToViewportPoint(kid.position + Vector3.up * 0.7f) +
                " feet " + Camera.main.WorldToViewportPoint(kid.position) + " top " + Camera.main.WorldToViewportPoint(kid.position + Vector3.up * LessonFraming.HeightPerScale * kid.lossyScale.y) +
                " cam " + Camera.main.name + " fov " + Camera.main.fieldOfView + " aspect " + Camera.main.aspect + " scale " + kid.lossyScale.y + " kid " + kid.position + " campos " + Camera.main.transform.position);
        }

        internal static IEnumerator PolishEnd(PolishWatch w)
        {
            for (float t = 0; t < 1f; t += GameClock.DeltaTime) yield return null;
            w.Finish();
        }

        /// <summary>Until the gear cards are out (after the instructor's line).</summary>
        static IEnumerator WaitGear(MonoBehaviour l)
        {
            for (float t = 0; t < 40f && !(bool)Field(l, "gearReady"); t += GameClock.DeltaTime) yield return null;
            Assert.IsTrue((bool)Field(l, "gearReady"), "the gear cards never came out");
            Assert.IsFalse(Instructor.Current.IsTalking, "cards only after the instructor's last line");
        }

        static bool SkisOn(MonoBehaviour l, bool right)
        {
            var set = (SkiSet)Field(l, "skiSet");
            Assert.IsNotNull(set, "kid has a SkiSet");
            return set.IsOn(right);
        }

        /// <summary>
        /// Waits for the step, then answers through the lesson's HandleTap: a tile step waits for its picture panel
        /// (retrying while it's busy explaining), a world step waits until the lesson takes taps.
        /// </summary>
        static IEnumerator Answer(MonoBehaviour l, FallStep step, string id, System.Action beforeTap = null, float seconds = 40f)
        {
            float t = 0;
            string right = FallRules.Right(step);
            var tier = ActiveProfile.Tier;
            while (t < seconds)
            {
                if (FallRules.UsesTiles(step, tier))
                {
                    var f = FreezeAndChoose.Active;
                    if (f != null && f.Round.Right.id == right && !f.Round.Done && !f.Round.WasPicked(id))
                    {
                        int before = f.Round.WrongPicks;
                        Call(l, "HandleTap", id);
                        if (f.Round.Done || f.Round.WrongPicks > before) yield break;   // judged
                    }
                }
                else if ((bool)Field(l, "awaitingTap") && FreezeAndChoose.Active == null)
                {
                    beforeTap?.Invoke();
                    Call(l, "HandleTap", id);
                    yield break;
                }
                t += GameClock.DeltaTime;
                yield return null;
            }
            Assert.Fail("no " + FallRules.Id(step) + " step to answer " + id + " in");
        }

        // ───────────── reflection helpers ─────────────

        static MonoBehaviour Lesson()
        {
            var l = Object.FindObjectsByType<LessonBase>(FindObjectsInactive.Exclude).FirstOrDefault();
            Assert.IsNotNull(l, "no lesson in scene");
            return l;
        }

        static LessonFlow Flow(MonoBehaviour l) =>
            (LessonFlow)typeof(LessonBase).GetProperty("Flow", BindingFlags.NonPublic | BindingFlags.Instance).GetValue(l);

        static void Call(MonoBehaviour l, string method, params object[] args) =>
            l.GetType().GetMethod(method, BindingFlags.NonPublic | BindingFlags.Instance).Invoke(l, args);

        static object Field(MonoBehaviour l, string name) =>
            l.GetType().GetField(name, BindingFlags.NonPublic | BindingFlags.Instance).GetValue(l);

        static object[] GearItems()
        {
            var t = System.AppDomain.CurrentDomain.GetAssemblies().Select(a => a.GetType("SlopeSmart.GearItems")).First(x => x != null);
            return ((System.Array)t.GetField("All").GetValue(null)).Cast<object>().ToArray();
        }

        static string Id(object item) => (string)item.GetType().GetField("id").GetValue(item);
        static bool Good(object item) => (bool)item.GetType().GetField("good").GetValue(item);
        static int Index(object[] items, string id) => System.Array.FindIndex(items, i => Id(i) == id);
        static int FirstBad(object[] items) => System.Array.FindIndex(items, i => !Good(i));

        static IEnumerator WaitFor(MonoBehaviour l, LessonPhase phase, float seconds)
        {
            float t = 0;
            while (t < seconds && !Flow(l).Is(phase)) { t += GameClock.DeltaTime; yield return null; }
            Assert.AreEqual(phase, Flow(l).Phase);
        }
    }
}
