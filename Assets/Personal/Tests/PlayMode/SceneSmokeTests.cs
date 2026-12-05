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
        }

        [TearDown]
        public void TearDown()
        {
            StoreField.SetValue(null, null);
            Time.timeScale = 1f;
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
            Flow(lesson).Go(LessonPhase.Play);
            yield return null;
            var items = GearItems();
            for (int i = 0; i < items.Length; i++)
                if (Good(items[i]) || i == FirstBad(items)) Call(lesson, "HandleGearDrop", i);
            Call(lesson, "HandleGearDone");
            yield return WaitFor(lesson, LessonPhase.Results, 15f);
            Assert.AreEqual(3, p.GetStars(GearUpRules.Lesson), "all good + 1 wrong = 3 stars");
        }

        [UnityTest]
        public IEnumerator GearUp_Little_Pairs_Run()
        {
            var p = ProfileStore.Default.Create(new ProfileAvatar(AvatarAnimal.Bear, 1), AgeTier.Little);
            yield return Load(SceneFlow.GearUp);
            var lesson = Lesson();
            Flow(lesson).Go(LessonPhase.Play);
            yield return null;
            var items = GearItems();
            for (int k = 0; k < GearUpRules.Pairs.Length; k++)
            {
                var pair = GearUpRules.Pairs[k];
                if (k == 0) Call(lesson, "HandleGearDrop", Index(items, pair.bad));   // one wrong pick
                Call(lesson, "HandleGearDrop", Index(items, pair.good));
                float t = 0;
                while (t < 3f && (int)Field(lesson, "pairIndex") == k && Flow(lesson).Is(LessonPhase.Play)) { t += Time.unscaledDeltaTime; yield return null; }
            }
            yield return WaitFor(lesson, LessonPhase.Results, 15f);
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
                if (f.FieldType == typeof(AudioClip)) Assert.IsNotNull(f.GetValue(lesson), "sound not assigned: " + f.Name);
            Flow(lesson).Go(LessonPhase.Play);
            yield return WaitTap(lesson);
            Call(lesson, "HandleTap", FallRules.Forward);          // one wrong pick: fall forward
            yield return WaitTap(lesson);
            Call(lesson, "HandleTap", FallRules.Side);
            float t = 0;
            while (t < 25f && FreezeAndChoose.Active == null) { t += Time.unscaledDeltaTime; yield return null; }
            Assert.IsNotNull(FreezeAndChoose.Active, "Big skis step is a freeze-and-choose");
            Assert.AreEqual(4, FreezeAndChoose.Active.Round.Options.Count);
            var right = FreezeAndChoose.Active.Round.Right;
            typeof(FreezeAndChoose).GetMethod("OnPick", BindingFlags.NonPublic | BindingFlags.Instance).Invoke(FreezeAndChoose.Active, new object[] { right });
            yield return WaitTap(lesson);
            Call(lesson, "HandleTap", FallRules.Hands);
            yield return WaitTap(lesson);
            Call(lesson, "HandleTap", FallRules.TrailSide);
            yield return WaitFor(lesson, LessonPhase.Results, 30f);
            Assert.AreEqual(FallRules.Stars(3), p.GetStars(FallRules.Lesson), "3 of 4 steps first try");
        }

        [UnityTest, Timeout(180000)]
        public IEnumerator Falling_Little_GuidedRun_Awards()
        {
            var p = ProfileStore.Default.Create(new ProfileAvatar(AvatarAnimal.Bear, 4), AgeTier.Little);
            yield return Load(SceneFlow.Falling);
            var lesson = Lesson();
            Flow(lesson).Go(LessonPhase.Play);
            yield return WaitTap(lesson);
            Assert.IsNotNull(Instructor.Current.CueTarget, "Little: the instructor points at the target");
            Call(lesson, "HandleTap", FallRules.Side);
            yield return WaitTap(lesson);
            Assert.IsNull(FreezeAndChoose.Active, "Little taps ghost skis, no freeze panel");
            Call(lesson, "HandleTap", FallRules.AcrossAbove);      // one wrong pick: skis above
            yield return WaitTap(lesson);
            Call(lesson, "HandleTap", FallRules.AcrossBelow);
            yield return WaitTap(lesson);
            Call(lesson, "HandleTap", FallRules.Hands);
            yield return WaitTap(lesson);
            Call(lesson, "HandleTap", FallRules.TrailSide);
            yield return WaitFor(lesson, LessonPhase.Results, 30f);
            Assert.AreEqual(FallRules.Stars(3), p.GetStars(FallRules.Lesson));
        }

        static IEnumerator WaitTap(MonoBehaviour l, float seconds = 30f)
        {
            float t = 0;
            while (t < seconds && !(bool)Field(l, "awaitingTap")) { t += Time.unscaledDeltaTime; yield return null; }
            Assert.IsTrue((bool)Field(l, "awaitingTap"), "lesson never waited for a tap");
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
            while (t < seconds && !Flow(l).Is(phase)) { t += Time.unscaledDeltaTime; yield return null; }
            Assert.AreEqual(phase, Flow(l).Phase);
        }
    }
}
