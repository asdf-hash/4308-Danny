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
    /// Lesson 4: the instructor's limbs while getting off (stand-up, glide down the ramp, turn to his side) and in every
    /// dev pose. Checks, in the instructor's own frame: knees forward of the hip→ankle line, knees not crossed (left
    /// knee left of the right one, apart at least half the ankle gap), ankles under the hips (standing), hands below
    /// the shoulders on their own side. Logs the worst frame of each check.
    /// </summary>
    public class LiftOffCoachPoseTests
    {
        string folder;
        static readonly FieldInfo StoreField = typeof(ProfileStore).GetField("defaultStore", BindingFlags.NonPublic | BindingFlags.Static);

        [SetUp]
        public void SetUp()
        {
            folder = Path.Combine(Path.GetTempPath(), "skisafe-liftoff-coach-" + System.Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(folder);
            var store = new ProfileStore(folder);
            store.Load();
            StoreField.SetValue(null, store);
            QuickSpeech.Use();
            RigWatchdog.ResetRebuilds();
        }

        [TearDown]
        public void TearDown()
        {
            StoreField.SetValue(null, null);
            QuickSpeech.Reset();
            Time.timeScale = 1f;
            try { Directory.Delete(folder, true); } catch { }
        }

        [UnityTest, Timeout(180000)]
        public IEnumerator LiftOff_Coach_Limbs_GettingOff()
        {
            ProfileStore.Default.Create(new ProfileAvatar(AvatarAnimal.Fox, 4), AgeTier.Big);
            var lesson = (LiftOffLesson)null;
            yield return Load(l => lesson = l);
            var probe = Probe.On(Instructor.Current.transform);
            var cam = Camera.main.gameObject.AddComponent<CamWatch>();
            cam.kid = (Transform)Field(lesson, "kid");
            cam.coachHead = Find(Instructor.Current.transform, "head");
            Flow(lesson).Go(LessonPhase.Play);
            for (int i = 0; i < 90; i++) yield return null;   // the camera eases in from the title shot
            cam.on = true;
            yield return WaitFlag(lesson, "pastSign", 40f);
            yield return WaitFlag(lesson, "awaitingTap");
            probe.Set("seated", true);
            // the instructor rides on the kid's right (the clear side), so he gets off that way
            var coachT = Instructor.Current.transform;
            Assert.Greater(coachT.localPosition.x, LiftTopGeo.KidSeatX + 0.3f, "instructor on the kid's right seat, chair x " + coachT.localPosition.x);
            for (int i = 0; i < 30; i++) yield return null;
            probe.Set(null, false);
            Tap(lesson, LiftOffLesson.TapBar);
            yield return WaitFlag(lesson, "skisTouched", 40f);
            yield return WaitFlag(lesson, "awaitingTap");
            Stand(lesson);
            // stand-up + glide + stop at the bottom ("where now?" starts once the kid stops)
            var run = typeof(LiftOffLesson).GetField("run", BindingFlags.NonPublic | BindingFlags.Instance);
            float t = 0, nearClear = float.MaxValue;
            var kidT = (Transform)Field(lesson, "kid");
            int tooClose = 0, blocking = 0; float closest = float.MaxValue, nearestLine = float.MaxValue;
            void WatchCoach()
            {
                if (run.GetValue(lesson) is LiftOffRun r0 && r0.Step == LiftOffStep.Clear)
                {
                    // Clear step: the kid's and the instructor's skis never overlap or come within a ski width, and he is
                    // never between the camera and the kid
                    float d = SkiGap(kidT, coachT);
                    closest = Mathf.Min(closest, d);
                    if (d < 0.3f) tooClose++;
                    Vector2 cam2 = new Vector2(Camera.main.transform.position.x, Camera.main.transform.position.z);
                    Vector2 k2 = new Vector2(kidT.position.x, kidT.position.z), c2 = new Vector2(coachT.position.x, coachT.position.z);
                    Vector2 seg = k2 - cam2; float u = Mathf.Clamp01(Vector2.Dot(c2 - cam2, seg) / Mathf.Max(1e-4f, seg.sqrMagnitude));
                    float line = Vector2.Distance(c2, cam2 + seg * u);
                    if (u > 0.02f && u < 0.98f) { nearestLine = Mathf.Min(nearestLine, line); if (line < 0.9f) blocking++; }
                }
                // his way to the clear side keeps away from the clear spot's disc
                Vector3 c = coachT.position;
                nearClear = Mathf.Min(nearClear, Vector2.Distance(new Vector2(c.x, c.z), new Vector2(LiftTopGeo.ClearSpot.x, LiftTopGeo.ClearSpot.z)));
            }
            while (t < 40f && !(((LiftOffRun)run.GetValue(lesson)).Step == LiftOffStep.Clear && (bool)Field(lesson, "awaitingTap")))
            {
                probe.Set(t < 0.7f ? "standing up" : "glide", t < 0.7f);
                WatchCoach();
                t += Time.unscaledDeltaTime;
                yield return null;
            }
            Assert.IsTrue((bool)Field(lesson, "awaitingTap"), "'where now?'");
            probe.Set(null, false);
            for (int i = 0; i < 180; i++) { WatchCoach(); yield return null; }   // camera widens over the places
            for (t = 0; t < 8f && Vector3.Distance(coachT.position, LiftTopGeo.CoachSpot) > 0.05f; t += Time.unscaledDeltaTime) { WatchCoach(); yield return null; }   // he reaches his spot
            for (int i = 0; i < 45; i++) yield return null;   // and turns to face the kid
            Debug.Log("[SkiSafe] test.coach: at " + coachT.position.ToString("F2") + ", nearest the clear spot " + nearClear.ToString("F2") + " m, skis closest " + closest.ToString("F2") + " m, nearest the camera line " + nearestLine.ToString("F2") + " m");
            Vector3 toCam = Camera.main.transform.position - coachT.position; toCam.y = 0;
            Assert.Greater(Vector3.Dot(coachT.forward, toCam.normalized), 0.5f, "instructor faces the camera, not his back to it");
            Assert.Less(Vector3.Distance(coachT.position, LiftTopGeo.CoachSpot), 0.3f, "instructor waiting at his spot on the clear side");
            Assert.Greater(nearClear, 0.95f, "instructor's way keeps off the clear spot's disc");
            Vector3 cv = Camera.main.WorldToViewportPoint(coachT.position + Vector3.up * 1f);
            Assert.IsTrue(cv.z > 0 && cv.x > 0.03f && cv.x < 0.97f && cv.y > 0.03f && cv.y < 0.97f, "instructor on screen in the wide view, viewport " + cv);
            foreach (var spot in Object.FindObjectsByType<FallTarget>())
            {
                // the camera widened enough to show every "where now?" place (16:9 and portrait alike use the lesson's horizontal FOV)
                Vector3 v = Camera.main.WorldToViewportPoint(spot.transform.position);
                Debug.Log("[SkiSafe] test.camera: place " + spot.Id + " at viewport " + v.ToString("F2"));
                Assert.IsTrue(v.z > 0 && v.x > 0.03f && v.x < 0.97f && v.y > 0.03f && v.y < 0.97f, "place " + spot.Id + " on screen, viewport " + v);
            }
            Tap(lesson, LiftOffRules.MoveClear);
            probe.Set("turn", false);
            for (t = 0; t < 4f; t += Time.unscaledDeltaTime) { WatchCoach(); yield return null; }
            Assert.AreEqual(0, tooClose, "kid's and instructor's skis within a ski width during the Clear step (closest " + closest.ToString("F2") + " m)");
            Assert.AreEqual(0, blocking, "instructor between the camera and the kid during the Clear step (" + nearestLine.ToString("F2") + " m off the line)");
            probe.Set(null, false);
            cam.on = false;
            cam.Report();
            probe.limbs.Report();
        }

        /// <summary>The follow camera: never inside a prop / chair / character (renderer bounds), no snaps.</summary>
        [DefaultExecutionOrder(1001)]
        class CamWatch : MonoBehaviour
        {
            public bool on;
            public Transform kid, coachHead;
            Vector3 last; Quaternion lastRot; bool has;
            float maxMove, maxTurn; string inside;
            float sight = float.MaxValue;   // closest the instructor's head comes to the line camera → kid's chest
            void LateUpdate()
            {
                if (!on) { has = false; return; }
                Vector3 p = transform.position;
                if (has)
                {
                    maxMove = Mathf.Max(maxMove, Vector3.Distance(p, last) / Mathf.Max(1e-3f, Time.unscaledDeltaTime));
                    maxTurn = Mathf.Max(maxTurn, Quaternion.Angle(transform.rotation, lastRot) / Mathf.Max(1e-3f, Time.unscaledDeltaTime));
                }
                last = p; lastRot = transform.rotation; has = true;
                if (kid != null && coachHead != null)
                {
                    Vector3 chest = kid.position + Vector3.up * 0.95f * kid.lossyScale.y, d = chest - p;
                    float u = Mathf.Clamp(Vector3.Dot(coachHead.position - p, d) / d.sqrMagnitude, 0.05f, 0.95f);
                    sight = Mathf.Min(sight, Vector3.Distance(coachHead.position, p + d * u));
                }
                if (inside != null) return;
                foreach (var r in Object.FindObjectsByType<Renderer>())
                {
                    if (!r.enabled || r is ParticleSystemRenderer || r.gameObject.layer == 5) continue;
                    string n = r.name;
                    if (n.StartsWith("Snow") || n == "Peak" || n == "Cap" || n.StartsWith("Cable")) continue;   // ground, mountains, the thin cable line
                    var b = r.bounds; b.Expand(0.1f);
                    if (!b.Contains(p)) continue;
                    // thin frames in a big box (chair models, the bull wheel, slanted bar rods): check the real triangles
                    var mf = r.GetComponent<MeshFilter>();
                    if (mf != null && mf.sharedMesh != null && mf.sharedMesh.isReadable && !NearMesh(mf, p, 0.1f)) continue;
                    inside = n + " (" + r.transform.root.name + ")"; break;
                }
            }

            static bool NearMesh(MeshFilter mf, Vector3 world, float radius)
            {
                var t = mf.transform;
                var v = mf.sharedMesh.vertices; var tri = mf.sharedMesh.triangles;
                for (int i = 0; i < tri.Length; i += 3)
                {
                    Vector3 a = t.TransformPoint(v[tri[i]]), b = t.TransformPoint(v[tri[i + 1]]), c = t.TransformPoint(v[tri[i + 2]]);
                    if ((ClosestOnTriangle(world, a, b, c) - world).sqrMagnitude < radius * radius) return true;
                }
                return false;
            }

            /// <summary>Closest point on triangle abc to p (Ericson, Real-Time Collision Detection 5.1.5).</summary>
            static Vector3 ClosestOnTriangle(Vector3 p, Vector3 a, Vector3 b, Vector3 c)
            {
                Vector3 ab = b - a, ac = c - a, ap = p - a;
                float d1 = Vector3.Dot(ab, ap), d2 = Vector3.Dot(ac, ap);
                if (d1 <= 0 && d2 <= 0) return a;
                Vector3 bp = p - b; float d3 = Vector3.Dot(ab, bp), d4 = Vector3.Dot(ac, bp);
                if (d3 >= 0 && d4 <= d3) return b;
                float vc = d1 * d4 - d3 * d2;
                if (vc <= 0 && d1 >= 0 && d3 <= 0) return a + ab * (d1 / (d1 - d3));
                Vector3 cp = p - c; float d5 = Vector3.Dot(ab, cp), d6 = Vector3.Dot(ac, cp);
                if (d6 >= 0 && d5 <= d6) return c;
                float vb = d5 * d2 - d1 * d6;
                if (vb <= 0 && d2 >= 0 && d6 <= 0) return a + ac * (d2 / (d2 - d6));
                float va = d3 * d6 - d5 * d4;
                if (va <= 0 && d4 - d3 >= 0 && d5 - d6 >= 0) return b + (c - b) * ((d4 - d3) / ((d4 - d3) + (d5 - d6)));
                float den = 1f / (va + vb + vc);
                return a + ab * (vb * den) + ac * (vc * den);
            }
            public void Report()
            {
                Debug.Log("[SkiSafe] test.camera: max speed " + maxMove.ToString("F2") + " m/s, max turn " + maxTurn.ToString("F0") + "°/s, inside " + (inside ?? "nothing") + ", instructor's head ≥ " + sight.ToString("F2") + " m off the line to the kid");
                Assert.IsNull(inside, "the camera went inside " + inside);
                if (coachHead != null) Assert.Greater(sight, 0.35f, "the instructor's head blocked the camera's view of the kid");
                Assert.Less(maxMove, 8f, "camera snapped (m/s)");
                Assert.Less(maxTurn, 200f, "camera snapped (°/s)");
            }
        }

        [UnityTest, Timeout(120000)]
        public IEnumerator LiftOff_Coach_Limbs_DevPoses()
        {
            ProfileStore.Default.Create(new ProfileAvatar(AvatarAnimal.Bear, 4), AgeTier.Big);
            var lesson = (LiftOffLesson)null;
            yield return Load(l => lesson = l);
            var probe = Probe.On(Instructor.Current.transform);
            var step = typeof(LiftOffLesson).GetMethod("DevStep", BindingFlags.NonPublic | BindingFlags.Instance);
            for (int i = 0; i < 7; i++)
            {
                step.Invoke(lesson, new object[] { 1 });
                for (float t = 0; t < 1.2f; t += Time.unscaledDeltaTime) yield return null;
                probe.Set("dev " + i, i <= 3);
                for (int k = 0; k < 10; k++) yield return null;
                probe.Set(null, false);
            }
            probe.limbs.Report();
        }

        /// <summary>Runs the checks after the rig has solved (LateUpdate, late order); coroutines run before animation.</summary>
        [DefaultExecutionOrder(1000)]
        class Probe : MonoBehaviour
        {
            public Limbs limbs;
            string when;
            bool seated;
            public static Probe On(Transform b) { var p = b.gameObject.AddComponent<Probe>(); p.limbs = new Limbs(b); return p; }
            public void Set(string w, bool s) { when = w; seated = s; }
            void LateUpdate() { if (when != null) limbs.Check(when, seated); }
        }

        /// <summary>Instructor leg/arm bones and the checks.</summary>
        class Limbs
        {
            readonly Transform body, hipL, hipR, kneeL, kneeR, ankleL, ankleR, shL, shR, handL, handR, targetL, targetR;
            float worstMiss;
            string atMiss = "";
            readonly System.Collections.Generic.List<string> fails = new System.Collections.Generic.List<string>();
            float worstKneeBack, worstGap = 9f, worstUnder, worstHand = -9f;
            string atKneeBack = "", atGap = "", atUnder = "", atHand = "", lastWhen = "";

            public Limbs(Transform b)
            {
                body = b;
                Transform F(string n) { var t = InstructorArmIK.FindDeep(b, n); Assert.IsNotNull(t, "bone " + n); return t; }
                hipL = F("leg.L"); hipR = F("leg.R"); kneeL = F("shin.L"); kneeR = F("shin.R");
                ankleL = F("shin.L_end"); ankleR = F("shin.R_end");
                shL = F("hand.L"); shR = F("hand.R"); handL = F("fingers.L"); handR = F("fingers.R");
                targetL = F("Ankle L"); targetR = F("Ankle R");   // the posture's leg IK targets
            }

            public void Check(string when, bool seated)
            {
                float sc = body.lossyScale.y;
                current = when;
                frameCount[when] = (frameCount.TryGetValue(when, out var fc) ? fc : 0) + 1;
                if (when != lastWhen)
                {
                    lastWhen = when;
                    float bend = Vector3.Angle(kneeL.position - hipL.position, ankleL.position - kneeL.position);
                    Debug.Log("[SkiSafe] test.coach_limbs: " + when + " knee bend L " + bend.ToString("F0") + "°, hip y " +
                              body.InverseTransformPoint(hipL.position).y.ToString("F2") + ", knee " + body.InverseTransformPoint(kneeL.position).ToString("F2") +
                              ", ankle " + body.InverseTransformPoint(ankleL.position).ToString("F2") + ", hand " + body.InverseTransformPoint(handL.position).ToString("F2"));
                }
                Vector3 fwd = body.forward, right = body.right, up = body.up;
                // the leg IK actually solved this frame: each ankle on its target (a frozen rig drifts off it)
                float miss = Mathf.Max(Vector3.Distance(ankleL.position, targetL.position), Vector3.Distance(ankleR.position, targetR.position)) / sc;
                if (miss > worstMiss) { worstMiss = miss; atMiss = when; }
                if (miss > 0.03f) Fail(when + ": ankle " + miss.ToString("F2") + " off its IK target (rig not solving)");
                // knee in front of the hip→ankle line (thigh+shin bend forward), in metres at scale 1
                float KneeBack(Transform hip, Transform knee, Transform ankle)
                {
                    Vector3 line = (ankle.position - hip.position).normalized;
                    Vector3 off = Vector3.ProjectOnPlane(knee.position - hip.position, line);
                    return -Vector3.Dot(off, Vector3.ProjectOnPlane(fwd, line).normalized) / sc;
                }
                float kb = Mathf.Max(KneeBack(hipL, kneeL, ankleL), KneeBack(hipR, kneeR, ankleR));
                if (kb > worstKneeBack) { worstKneeBack = kb; atKneeBack = when; }
                if (kb > 0.03f) Fail(when + ": knee behind the leg line by " + kb.ToString("F2"));

                // knees apart (left knee on the left), at least half the ankle gap
                float kneeGap = Vector3.Dot(kneeR.position - kneeL.position, right) / sc;
                float ankleGap = Vector3.Dot(ankleR.position - ankleL.position, right) / sc;
                float gap = kneeGap / Mathf.Max(0.05f, ankleGap);
                if (gap < worstGap) { worstGap = gap; atGap = when + " (knees " + kneeGap.ToString("F2") + ", ankles " + ankleGap.ToString("F2") + ")"; }
                if (gap < 0.5f) Fail(when + ": knees together/crossed, gap " + kneeGap.ToString("F2") + " vs ankles " + ankleGap.ToString("F2"));

                if (!seated)
                {
                    // ankles under the hips: fore/aft offset of the ankle midpoint from the hip midpoint (body frame)
                    Vector3 hm = (hipL.position + hipR.position) * 0.5f, am = (ankleL.position + ankleR.position) * 0.5f;
                    float under = Mathf.Abs(Vector3.Dot(am - hm, fwd)) / sc;
                    if (under > worstUnder) { worstUnder = under; atUnder = when; }
                    if (under > 0.25f) Fail(when + ": feet not under the hips, fore/aft " + under.ToString("F2"));
                }

                // hands below the shoulders and on their own side
                float h = Mathf.Max(Vector3.Dot(handL.position - shL.position, up), Vector3.Dot(handR.position - shR.position, up)) / sc;
                if (h > worstHand) { worstHand = h; atHand = when; }
                bool resting = !Instructor.Current.IsPointing && Instructor.Current.CueTarget == null;
                if (!resting) return;
                if (h > 0.05f) Fail(when + ": a resting hand above its shoulder by " + h.ToString("F2"));
                Vector3 c = (hipL.position + hipR.position) * 0.5f;
                if (Vector3.Dot(handL.position - c, right) > 0.02f * sc || Vector3.Dot(handR.position - c, right) < -0.02f * sc)
                    Fail(when + ": a hand crossed the body");
            }

            readonly System.Collections.Generic.Dictionary<string, int> failCount = new System.Collections.Generic.Dictionary<string, int>(), frameCount = new System.Collections.Generic.Dictionary<string, int>();
            string current = "";

            void Fail(string s)
            {
                failCount[current] = (failCount.TryGetValue(current, out var n) ? n : 0) + 1;
                if (fails.Count < 12) fails.Add(s);
            }

            public void Report()
            {
                Debug.Log("[SkiSafe] test.coach_limbs: worst ankle miss " + worstMiss.ToString("F3") + " @" + atMiss + ", rig rebuilds " + RigWatchdog.Rebuilds);
                Debug.Log("[SkiSafe] test.coach_limbs: worst knee-back " + worstKneeBack.ToString("F2") + " @" + atKneeBack +
                          ", worst knee/ankle gap " + worstGap.ToString("F2") + " @" + atGap +
                          ", worst feet-under " + worstUnder.ToString("F2") + " @" + atUnder +
                          ", highest hand " + worstHand.ToString("F2") + " @" + atHand);
                foreach (var kv in frameCount)
                    Debug.Log("[SkiSafe] test.coach_limbs: " + kv.Key + " failing frames " + (failCount.TryGetValue(kv.Key, out var f) ? f : 0) + "/" + kv.Value);
                Assert.IsEmpty(fails, string.Join("\n", fails));
                Assert.AreEqual(0, RigWatchdog.Rebuilds, "the IK rig had to be rebuilt (each rebuild is a visible pop)");
            }
        }

        // ───────────── helpers ─────────────

        static IEnumerator Load(System.Action<LiftOffLesson> got)
        {
            SceneManager.LoadScene(SceneFlow.LiftOff);
            for (int i = 0; i < 10; i++) yield return null;
            var l = Object.FindAnyObjectByType<LiftOffLesson>();
            Assert.IsNotNull(l, "no lift-off lesson in scene");
            got(l);
        }

        static LessonFlow Flow(MonoBehaviour l) =>
            (LessonFlow)typeof(LessonBase).GetProperty("Flow", BindingFlags.NonPublic | BindingFlags.Instance).GetValue(l);

        /// <summary>Smallest ground-plane gap between two skiers' ski centre lines (boot 0.68 m behind … 1.44 m ahead of the root, scaled), minus a ski width.</summary>
        static float SkiGap(Transform a, Transform b)
        {
            float best = float.MaxValue;
            Vector3 fa = a.forward; fa.y = 0; fa.Normalize(); Vector3 fb = b.forward; fb.y = 0; fb.Normalize();
            float sa = a.lossyScale.y, sb = b.lossyScale.y;
            for (int i = 0; i <= 10; i++)
            {
                Vector3 pa = a.position + fa * Mathf.Lerp(-0.679f, 1.438f, i / 10f) * sa;
                for (int j = 0; j <= 10; j++)
                {
                    Vector3 pb = b.position + fb * Mathf.Lerp(-0.679f, 1.438f, j / 10f) * sb;
                    best = Mathf.Min(best, Mathf.Sqrt((pa.x - pb.x) * (pa.x - pb.x) + (pa.z - pb.z) * (pa.z - pb.z)));
                }
            }
            return best;
        }

        static Transform Find(Transform t, string n)
        {
            if (t.name == n) return t;
            foreach (Transform c in t) { var f = Find(c, n); if (f != null) return f; }
            return null;
        }

        static object Field(MonoBehaviour l, string name) =>
            l.GetType().GetField(name, BindingFlags.NonPublic | BindingFlags.Instance).GetValue(l);

        static void Tap(MonoBehaviour l, string target) =>
            l.GetType().GetMethod("HandleTap", BindingFlags.NonPublic | BindingFlags.Instance).Invoke(l, new object[] { target });

        static void Stand(MonoBehaviour l) =>
            l.GetType().GetMethod("HandleStand", BindingFlags.NonPublic | BindingFlags.Instance).Invoke(l, null);

        static IEnumerator WaitFlag(MonoBehaviour l, string field, float seconds = 30f)
        {
            float t = 0;
            while (t < seconds && !(bool)Field(l, field)) { t += Time.unscaledDeltaTime; yield return null; }
            Assert.IsTrue((bool)Field(l, field), "never became true: " + field);
        }
    }
}
