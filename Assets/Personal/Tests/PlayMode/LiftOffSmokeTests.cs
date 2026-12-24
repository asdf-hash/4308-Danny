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
                if (f.FieldType == typeof(AudioClip) && !DroppedFoley.Contains(f.Name)) Assert.IsNotNull(f.GetValue(lesson), "sound not assigned: " + f.Name);
            var watch = PolishWatch.Begin("lift_off", "big");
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
            Assert.IsNotNull(lesson.lift.bars[0].GetComponent<Glow>(), "Big: the bar glows once past the sign too");
            Tap(lesson, LiftOffLesson.TapBar);
            yield return WaitAwait(lesson);
            Assert.AreEqual(LiftOffStep.Stand, Run(lesson).Step);
            if (!(bool)Field(lesson, "skisTouched")) { Stand(lesson); wrongs++; }                    // skis still in the air
            yield return WaitFlag(lesson, "skisTouched");
            yield return WaitAwait(lesson);
            Assert.IsTrue(StandTargetShown(lesson), "Big: the kid glows with a ring under the skis when they touch");
            Stand(lesson);   // HandleStand directly (the kid tap is covered in the Little run)

            yield return WaitClear(lesson);
            Assert.IsNull(FreezeAndChoose.Active, "'where now?' is in the world, no picture tiles");
            Assert.AreEqual(4, Object.FindObjectsByType<FallTarget>().Length, "Big: 4 places to tap");
            var kid = (Transform)Field(lesson, "kid");
            Assert.AreEqual(LiftTopGeo.YardY, kid.position.y, 0.05f, "glided down to the yard");
            Assert.Less(kid.position.z, LiftTopGeo.RampBottomZ, "stopped past the ramp bottom");
            Tap(lesson, LiftOffRules.MoveClear);

            // Finale: the instructor is never between the camera and the kid, and never close to the camera
            var coachT = Instructor.Current.transform; Vector3 coachFrom = coachT.position;
            var trees = Trees(); int inTrees = 0, camInTrees = 0;
            float camToKid = float.MaxValue, finaleTime = 0f; Vector3 camFrom = default; bool together = false;
            int cutBefore = LessonBase.CameraCutFrame;
            int blockedFrames = 0; float nearest = float.MaxValue; float tf = 0; bool sawFinale = false;
            while (tf < 60f && !Flow(lesson).Is(LessonPhase.Results))
            {
                if (Flow(lesson).Is(LessonPhase.Finale))
                {
                    if (!sawFinale) camFrom = Camera.main.transform.position;
                    sawFinale = true;
                    finaleTime += GameClock.DeltaTime;
                    // the camera swings round while he walks: nobody waits for the other
                    if (finaleTime < 2.5f && Vector3.Distance(Camera.main.transform.position, camFrom) > 1f && Vector3.Distance(coachT.position, coachFrom) > 0.5f) together = true;
                    camToKid = Mathf.Min(camToKid, Vector3.Distance(Camera.main.transform.position, kid.position + Vector3.up * 0.8f));
                    if (InTree(trees, Camera.main.transform.position, 0.1f)) camInTrees++;
                    if (BlocksView(Camera.main, kid, Instructor.Current.transform, out float cd)) blockedFrames++;
                    nearest = Mathf.Min(nearest, cd);
                    if (Vector3.Distance(coachT.position, coachFrom) > 0.3f && InTree(trees, coachT.position, 0.5f, 2.2f)) inTrees++;
                }
                tf += GameClock.DeltaTime;
                yield return null;
            }
            Assert.IsTrue(sawFinale, "went through the Finale");
            Assert.AreEqual(0, blockedFrames, "Finale: the instructor stood between the camera and the kid");
            Assert.Greater(nearest, 3f, "Finale: the instructor came within 3 m of the camera");
            yield return WaitFor(lesson, LessonPhase.Results, 5f);
            Assert.IsTrue(together, "Finale: the camera and the instructor move at the same time");
            for (int i = 0; i < 300; i++)   // the camera glides round to the end shot
            {
                camToKid = Mathf.Min(camToKid, Vector3.Distance(Camera.main.transform.position, kid.position + Vector3.up * 0.8f));
                if (InTree(trees, Camera.main.transform.position, 0.1f)) camInTrees++;
                if (InTree(trees, coachT.position, 0.5f, 2.2f)) inTrees++;
                yield return null;
            }
            Assert.AreEqual(0, inTrees, "the instructor walked through a pine on his way out");
            Assert.AreEqual(0, camInTrees, "the end camera swung through a pine");
            Assert.Greater(camToKid, 1.2f, "the end camera swung too close to the kid");
            Assert.AreEqual(cutBefore, LessonBase.CameraCutFrame, "the end camera glides, no cut");
            int chairsSeen = 0;
            foreach (var c in lesson.lift.chairs)
            {
                Vector3 cv = Camera.main.WorldToViewportPoint(c.position + Vector3.up * LiftChairGeo.SeatTopY);
                if (cv.z > 0 && cv.z < 30f && cv.x > 0f && cv.x < 1f && cv.y > 0.4f && cv.y < 1f) chairsSeen++;
            }
            Assert.Greater(chairsSeen, 0, "Results: lift chairs are in the picture");
            Assert.IsFalse(BlocksView(Camera.main, kid, Instructor.Current.transform, out float rd), "Results: the instructor is between the camera and the kid");
            Assert.Greater(rd, 3f, "Results: the instructor is close to the camera");
            Vector3 iv = Camera.main.WorldToViewportPoint(Instructor.Current.transform.position + Vector3.up * 1.5f);
            Assert.IsTrue(iv.z <= 0 || iv.x < 0f || iv.x > 1f || iv.y < 0f || iv.y > 1f, "Results: the instructor is out of the shot, viewport " + iv);
            yield return SceneSmokeTests.PolishEnd(watch);
            Assert.AreEqual(wrongs, Run(lesson).WrongIds.Count);
            Assert.AreEqual(LiftOffRules.Stars(3 - wrongs, AgeTier.Big), p.GetStars(LiftOffRules.Lesson));
            Assert.Less(Vector3.Distance(kid.position, LiftTopGeo.ClearSpot), 0.2f, "moved clear to the side");
            Assert.IsNull(kid.parent, "off the chair");
            Assert.IsNull(Instructor.Current.transform.parent, "the instructor got off too");
            Assert.Less(Vector3.Distance(Instructor.Current.transform.position, LiftTopGeo.CoachOutSpot), 0.2f, "the instructor stepped out of the end shots");
        }

        /// <summary>A pine as measured from its mesh: trunk position and how far the branches reach per 0.25 m of height.</summary>
        class Pine { public Vector3 at; public float[] reach = new float[60]; }
        const float Slab = 0.25f;

        static System.Collections.Generic.List<Pine> Trees()
        {
            var list = new System.Collections.Generic.List<Pine>();
            var root = GameObject.Find("Trees");
            Assert.IsNotNull(root, "Trees group");
            foreach (Transform t in root.transform)
            {
                if (t.position.z > 10f || t.position.z < -25f || t.position.x > 0) continue;   // only those near his way and the end camera
                var mf = t.GetComponentInChildren<MeshFilter>();
                var pine = new Pine { at = t.position };
                foreach (var v in Vertices(mf.sharedMesh))
                {
                    Vector3 d = mf.transform.TransformPoint(v) - pine.at;
                    int i = Mathf.Clamp(Mathf.FloorToInt(d.y / Slab), 0, pine.reach.Length - 1);
                    pine.reach[i] = Mathf.Max(pine.reach[i], new Vector2(d.x, d.z).magnitude);
                }
                list.Add(pine);
            }
            Assert.Greater(list.Count, 4, "pines found");
            return list;
        }

        /// <summary>The pines are not Read/Write, so their vertices come through the editor's mesh access (by reflection: the assembly needs no UnityEditor reference).</summary>
        static Vector3[] Vertices(Mesh m)
        {
            var util = System.Type.GetType("UnityEditor.MeshUtility, UnityEditor.CoreModule") ?? System.Type.GetType("UnityEditor.MeshUtility, UnityEditor");
            using (var data = (Mesh.MeshDataArray)util.GetMethod("AcquireReadOnlyMeshData", new[] { typeof(Mesh) }).Invoke(null, new object[] { m }))
            using (var v = new Unity.Collections.NativeArray<Vector3>(data[0].vertexCount, Unity.Collections.Allocator.Temp))
            {
                data[0].GetVertices(v);
                return v.ToArray();
            }
        }

        /// <summary>Does an upright body (feet at <paramref name="p"/>, <paramref name="height"/> tall, this wide) touch a pine's branches?</summary>
        static bool InTree(System.Collections.Generic.List<Pine> trees, Vector3 p, float radius, float height = 0f)
        {
            foreach (var t in trees)
            {
                float d = new Vector2(p.x - t.at.x, p.z - t.at.z).magnitude;
                int lo = Mathf.Max(0, Mathf.FloorToInt((p.y - t.at.y) / Slab) - 1), hi = Mathf.Min(t.reach.Length - 1, Mathf.FloorToInt((p.y + height - t.at.y) / Slab) + 1);
                for (int i = lo; i <= hi; i++) if (t.reach[i] > 0f && d < t.reach[i] + radius) return true;
            }
            return false;
        }

        [UnityTest, Timeout(180000)]
        public IEnumerator LiftOff_Little_GuidedRun_Awards()
        {
            var p = ProfileStore.Default.Create(new ProfileAvatar(AvatarAnimal.Bear, 4), AgeTier.Little);
            var lesson = (LiftOffLesson)null;
            yield return Load(l => lesson = l);
            var watch = PolishWatch.Begin("lift_off", "little");
            Flow(lesson).Go(LessonPhase.Play);
            yield return WaitAwait(lesson);
            Assert.AreEqual(LiftOffStep.Bar, Run(lesson).Step);
            yield return WaitFlag(lesson, "pastSign");
            yield return null;
            yield return WaitAwait(lesson);   // "bar up now" is said first, then the bar is offered
            Assert.IsFalse(Instructor.Current.IsTalking, "the bar is offered only after the line");
            Assert.IsNotNull(Instructor.Current.CueTarget, "Little: 'bar up now' with the bar cued");
            Assert.IsNotNull(lesson.lift.bars[0].GetComponent<Glow>(), "the bar glows once past the sign");
            Tap(lesson, LiftOffLesson.TapBar);
            yield return WaitAwait(lesson);
            Assert.IsNull(lesson.lift.bars[0].GetComponent<Glow>(), "the bar stops glowing once it is up");
            Assert.AreEqual(LiftOffStep.Stand, Run(lesson).Step);
            yield return WaitFlag(lesson, "skisTouched");
            yield return null;
            yield return WaitAwait(lesson);
            Assert.IsTrue(StandTargetShown(lesson), "Little: the kid glows with a ring under the skis when they touch");
            Assert.AreEqual((Transform)Field(lesson, "kid"), Instructor.Current.CueTarget, "Little: the instructor points at the kid");
            Assert.IsNull(GameObject.Find("Stand Button"), "no action button over the picture");
            Vector3 kv = Camera.main.WorldToViewportPoint(((Transform)Field(lesson, "kid")).position + Vector3.up);
            Assert.IsTrue(kv.z > 0 && kv.x > 0.05f && kv.x < 0.95f && kv.y > 0.05f && kv.y < 0.95f, "the kid (the tap target) is on screen, viewport " + kv);
            Tap(lesson, LiftOffLesson.TapKid);   // standing up = a tap on the kid
            yield return WaitClear(lesson);
            Assert.IsNull(FreezeAndChoose.Active, "'where now?' is in the world, no picture tiles");
            Assert.AreEqual(2, Object.FindObjectsByType<FallTarget>().Length, "Little: 2 places to tap");
            Tap(lesson, LiftOffRules.StopBottom);   // one wrong pick: stays in the chairs' way
            yield return WaitAwait(lesson);         // explained, then the clear spot is pointed out
            Assert.IsNotNull(Instructor.Current.CueTarget, "Little: the clear spot is pointed out after a wrong pick");
            Assert.AreEqual(1, Object.FindObjectsByType<FallTarget>().Length, "the wrong place is removed");
            Tap(lesson, LiftOffRules.MoveClear);
            yield return WaitFor(lesson, LessonPhase.Results, 60f);
            yield return SceneSmokeTests.AssertKidInResults(lesson, "kid");
            yield return SceneSmokeTests.PolishEnd(watch);
            Assert.AreEqual(LiftOffRules.Stars(2, AgeTier.Little), p.GetStars(LiftOffRules.Lesson));
            CollectionAssert.AreEqual(new[] { LiftOffRules.StopBottom }, Run(lesson).WrongIds);
        }

        /// <summary>
        /// The shared "hint really hard after 2 wrong" rule, Big: two early bar presses → once past the sign the bar
        /// glows and the instructor points at it with the hint line; two early stands → the kid glows and the instructor points at her with the hint line
        /// once the skis touch (never before: early is still wrong); two wrong places → the instructor points at the
        /// clear spot, which glows.
        /// </summary>
        [UnityTest, Timeout(180000)]
        public IEnumerator LiftOff_Big_StrongHint_AfterTwoWrong()
        {
            ProfileStore.Default.Create(new ProfileAvatar(AvatarAnimal.Fox, 4), AgeTier.Big);
            var lesson = (LiftOffLesson)null;
            yield return Load(l => lesson = l);
            var given = new System.Collections.Generic.List<string>();
            System.Action<string> onHint = what => given.Add(what);
            StrongHint.Given += onHint;
            try
            {
                Flow(lesson).Go(LessonPhase.Play);
                var bar = lesson.lift.bars[0];

                yield return WaitAwait(lesson);
                Assert.AreEqual(LiftOffStep.Bar, Run(lesson).Step);
                Assert.IsFalse((bool)Field(lesson, "pastSign"), "test needs the chair before the sign");
                Judge(lesson, LiftOffRules.BarEarly);
                Judge(lesson, LiftOffRules.BarEarly);
                Assert.IsEmpty(given, "no strong hint before the bar's moment (an early press is still wrong)");
                yield return WaitFlag(lesson, "pastSign", 40f);
                yield return WaitAwait(lesson);
                for (int i = 0; i < 5; i++) yield return null;
                CollectionAssert.Contains(given, bar.name, "2 wrong: strong hint on the bar");
                Assert.IsNotNull(bar.GetComponent<Glow>(), "the bar glows");
                Assert.AreEqual(bar, Instructor.Current.CueTarget, "the instructor points at the bar");
                Tap(lesson, LiftOffLesson.TapBar);
                yield return null;
                Instructor.Current.StopTalking();   // skip the queued lines so the chair is still short of the deck

                yield return WaitAwait(lesson);
                Assert.AreEqual(LiftOffStep.Stand, Run(lesson).Step);
                Assert.IsFalse((bool)Field(lesson, "skisTouched"), "test needs the skis in the air");
                int before = given.Count;
                Judge(lesson, LiftOffRules.StandEarly);
                Judge(lesson, LiftOffRules.StandEarly);
                Assert.AreEqual(before, given.Count, "no strong hint while the skis are in the air");
                yield return WaitFlag(lesson, "skisTouched", 40f);
                yield return WaitAwait(lesson);
                for (int i = 0; i < 5; i++) yield return null;
                var kidT = (Transform)Field(lesson, "kid");
                CollectionAssert.Contains(given, kidT.name, "2 wrong: strong hint on the kid");
                Assert.IsTrue(StandTargetShown(lesson), "the kid glows");
                Assert.AreEqual(kidT, Instructor.Current.CueTarget, "the instructor points at the kid");
                Tap(lesson, LiftOffLesson.TapKid);

                yield return WaitClear(lesson);
                before = given.Count;
                Tap(lesson, LiftOffRules.StopBottom);
                yield return WaitAwait(lesson);
                Assert.AreEqual(before, given.Count, "1 wrong: no strong hint yet");
                Tap(lesson, LiftOffRules.FollowChair);
                yield return WaitAwait(lesson);
                for (int i = 0; i < 5; i++) yield return null;
                var clear = System.Array.Find(Object.FindObjectsByType<FallTarget>(), t => t.Id == LiftOffRules.MoveClear);
                Assert.IsNotNull(clear);
                CollectionAssert.Contains(given, clear.name, "2 wrong: strong hint on the clear spot");
                Assert.AreEqual(clear.transform, Instructor.Current.CueTarget, "the instructor points at the clear spot");
                Assert.IsTrue((bool)Field(lesson, "hinted"), "replaces Big's timed hint");
                Assert.AreEqual(3, given.Count, "one strong hint per step");   // the ending is covered by the full runs
            }
            finally { StrongHint.Given -= onHint; }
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
            yield return GameClock.Wait(0.5f);   // a player is on the title card at least this long: the seated instructor's hands settle onto his thighs
        }

        static LessonFlow Flow(MonoBehaviour l) =>
            (LessonFlow)typeof(LessonBase).GetProperty("Flow", BindingFlags.NonPublic | BindingFlags.Instance).GetValue(l);

        static object Field(MonoBehaviour l, string name) =>
            l.GetType().GetField(name, BindingFlags.NonPublic | BindingFlags.Instance).GetValue(l);

        static LiftOffRun Run(MonoBehaviour l) => (LiftOffRun)Field(l, "run");

        static void Tap(MonoBehaviour l, string target) =>
            l.GetType().GetMethod("HandleTap", BindingFlags.NonPublic | BindingFlags.Instance).Invoke(l, new object[] { target });

        /// <summary>True when the coach stands between the camera and the kid (ground plane, within 0.9 m of the line); also gives his distance to the camera.</summary>
        static bool BlocksView(Camera cam, Transform kid, Transform coach, out float camDistance)
        {
            Vector2 c = new Vector2(cam.transform.position.x, cam.transform.position.z);
            Vector2 k = new Vector2(kid.position.x, kid.position.z), p = new Vector2(coach.position.x, coach.position.z);
            camDistance = Vector3.Distance(cam.transform.position, coach.position);
            Vector2 seg = k - c; float u = Vector2.Dot(p - c, seg) / Mathf.Max(1e-4f, seg.sqrMagnitude);
            return u > 0.02f && u < 0.98f && Vector2.Distance(p, c + seg * Mathf.Clamp01(u)) < 0.9f;
        }

        static void Judge(MonoBehaviour l, string id) =>
            l.GetType().GetMethod("Judge", BindingFlags.NonPublic | BindingFlags.Instance).Invoke(l, new object[] { id });

        /// <summary>The kid glows and the ring marks her skis (the one thing to tap to stand up).</summary>
        static bool StandTargetShown(MonoBehaviour l) =>
            ((Transform)Field(l, "kid")).GetComponent<Glow>() != null && Field(l, "standRing") != null;

        static IEnumerator WaitClear(MonoBehaviour l)
        {
            float t = 0;
            while (t < 40f && !(Run(l).Step == LiftOffStep.Clear && (bool)Field(l, "awaitingTap"))) { t += GameClock.DeltaTime; yield return null; }
            Assert.AreEqual(LiftOffStep.Clear, Run(l).Step, "reached 'where now?'");
            Assert.IsTrue((bool)Field(l, "awaitingTap"));
        }

        static void Stand(MonoBehaviour l) =>
            l.GetType().GetMethod("HandleStand", BindingFlags.NonPublic | BindingFlags.Instance).Invoke(l, null);

        static IEnumerator WaitAwait(MonoBehaviour l, float seconds = 30f) => WaitFlag(l, "awaitingTap", seconds);

        static IEnumerator WaitFlag(MonoBehaviour l, string field, float seconds = 30f)
        {
            float t = 0;
            while (t < seconds && !(bool)Field(l, field)) { t += GameClock.DeltaTime; yield return null; }
            Assert.IsTrue((bool)Field(l, field), "never became true: " + field);
        }

        static IEnumerator WaitFor(MonoBehaviour l, LessonPhase phase, float seconds)
        {
            float t = 0;
            while (t < seconds && !Flow(l).Is(phase)) { t += GameClock.DeltaTime; yield return null; }
            Assert.AreEqual(phase, Flow(l).Phase);
        }
    }
}
