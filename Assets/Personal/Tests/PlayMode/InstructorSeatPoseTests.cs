using System.Collections;
using System.Collections.Generic;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

namespace SkiSafe.Tests
{
    /// <summary>
    /// The instructor (skier_2 × 1.45) seated on a dummy chair with the real <see cref="LiftChairGeo"/> numbers: lesson 3's
    /// root (on the snow at the load line) and lesson 4's riding root (<see cref="LiftChairGeo.InstructorRootLocal"/>),
    /// then standing up onto a root pitched 20° nose-down (lesson 4's unload ramp). Measures bones after the rig solved
    /// (late LateUpdate probe) and checks: knees in front of the hips and bent forward (not back or inward), ankles
    /// under the knees, skis not below the root plane and level, left/right mirrored, hips over the ankles when standing.
    /// </summary>
    public class InstructorSeatPoseTests
    {
        const float Scale = Instructor.AdultScale;
        readonly List<Object> trash = new List<Object>();

        [TearDown]
        public void TearDown()
        {
            foreach (var o in trash) if (o != null) Object.Destroy(o);
            trash.Clear();
        }

        [DefaultExecutionOrder(10000)]
        class Probe : MonoBehaviour
        {
            public System.Action Sample;
            void LateUpdate() => Sample?.Invoke();
        }

        class Snap
        {
            public Vector3 hips, legL, legR, kneeL, kneeR, ankleL, ankleR, footL, footR, handL, handR, shL, shR;
            public float skiMinY, pitchL, pitchR;
            public Bounds bounds;
        }

        Instructor Spawn(out Transform chair)
        {
// editor only (play-mode tests run in the editor): AssetDatabase by reflection, so the assembly needs no UnityEditor reference
            var adb = System.Type.GetType("UnityEditor.AssetDatabase, UnityEditor.CoreModule") ?? System.Type.GetType("UnityEditor.AssetDatabase, UnityEditor");
            var load = adb?.GetMethod("LoadAssetAtPath", new[] { typeof(string), typeof(System.Type) });
            var prefab = load?.Invoke(null, new object[] { "Assets/Imported/Ski - Props for Winter Runner/models/prefab/skier_2.prefab", typeof(GameObject) }) as GameObject;
            Assert.IsNotNull(prefab, "skier_2 prefab");
            chair = new GameObject("Dummy Chair").transform;
            chair.position = new Vector3(0, 3.2f, 0);   // grip 3.2 m above the snow: root −3.2 chair-local = on the snow
            trash.Add(chair.gameObject);
            var spot = new GameObject("Spot").transform;
            spot.position = new Vector3(-1.01f, 0, 0.37f);
            trash.Add(spot.gameObject);
            var c = Instructor.Spawn(prefab, spot, 1f);
            trash.Add(c.gameObject);
            return c;
        }

        static Transform Find(Transform r, string n) => InstructorArmIK.FindDeep(r, n);

        Snap Take(Transform root)
        {
            var s = new Snap
            {
                hips = Find(root, "Bone.002").position,
                legL = Find(root, "leg.L").position, legR = Find(root, "leg.R").position,
                kneeL = Find(root, "shin.L").position, kneeR = Find(root, "shin.R").position,
                ankleL = Find(root, "shin.L_end").position, ankleR = Find(root, "shin.R_end").position,
                footL = Find(root, "foot.L").position, footR = Find(root, "foot.R").position,
                handL = Find(root, "fingers.L").position, handR = Find(root, "fingers.R").position,
                shL = Find(root, "hand.L").position, shR = Find(root, "hand.R").position,
            };
            Skis(root, s);
            return s;
        }

        /// <summary>Ski plank vertices (baked, world): lowest point and each ski's tip-to-tail pitch along the body's forward.</summary>
        static void Skis(Transform root, Snap s)
        {
            SkinnedMeshRenderer smr = null;
            foreach (var r in root.GetComponentsInChildren<SkinnedMeshRenderer>(true))
                if (r.name.StartsWith("skis")) smr = r;
            if (smr == null) return;
            smr.updateWhenOffscreen = true;
            s.bounds = smr.bounds;
            var baked = new Mesh();
            smr.BakeMesh(baked, true);
            var v = baked.vertices;
            var w = smr.sharedMesh.boneWeights;
            var bones = smr.bones;
            var feet = new[] { Find(root, "foot.L"), Find(root, "foot.R") };
            var used = new HashSet<int>(smr.sharedMesh.GetTriangles(0));
            s.skiMinY = float.MaxValue;
            var pts = new[] { new List<Vector3>(), new List<Vector3>() };
            for (int i = 0; i < v.Length && i < w.Length; i++)
            {
                if (!used.Contains(i)) continue;
                int k = bones[w[i].boneIndex0] == feet[0] ? 0 : bones[w[i].boneIndex0] == feet[1] ? 1 : -1;
                if (k < 0) continue;
                Vector3 world = smr.transform.position + smr.transform.rotation * v[i];   // baked with scale
                Vector3 c = root.InverseTransformPoint(world);
                Vector3 footC = root.InverseTransformPoint(feet[k].position);
                if (c.y > footC.y - 0.08f) continue;   // plank only (below the ankle), not the boot
                pts[k].Add(world);
                s.skiMinY = Mathf.Min(s.skiMinY, world.y);
            }
            Object.Destroy(baked);
            s.pitchL = Pitch(root, pts[0]);
            s.pitchR = Pitch(root, pts[1]);
        }

        /// <summary>Degrees the ski's long axis rises toward the tip (body forward), least squares in the root's frame.</summary>
        static float Pitch(Transform root, List<Vector3> p)
        {
            if (p.Count < 10) return float.NaN;
            float mz = 0, my = 0;
            var c = new List<Vector3>();
            foreach (var q in p) { var l = root.InverseTransformPoint(q); c.Add(l); mz += l.z; my += l.y; }
            mz /= c.Count; my /= c.Count;
            float num = 0, den = 0;
            foreach (var l in c) { num += (l.z - mz) * (l.y - my); den += (l.z - mz) * (l.z - mz); }
            return den < 1e-6f ? float.NaN : Mathf.Atan(num / den) * Mathf.Rad2Deg;
        }

        static string F(Vector3 v) => v.ToString("F3");

        static void LogSnap(string label, Transform root, Transform space, Snap s)
        {
            string P(Vector3 w) => F(space.InverseTransformPoint(w));
            Debug.Log("[SkiSafe] seatpose." + label + ": root " + P(root.position) + " hips " + P(s.hips) +
                      " | L hip " + P(s.legL) + " knee " + P(s.kneeL) + " ankle " + P(s.ankleL) + " foot " + P(s.footL) +
                      " | R hip " + P(s.legR) + " knee " + P(s.kneeR) + " ankle " + P(s.ankleR) + " foot " + P(s.footR) +
                      " | hands " + P(s.handL) + " " + P(s.handR) +
                      " | skis minY(world) " + s.skiMinY.ToString("F3") + " rootY " + root.position.y.ToString("F3") +
                      " pitch " + s.pitchL.ToString("F1") + "/" + s.pitchR.ToString("F1") + " bounds " + F(s.bounds.min) + ".." + F(s.bounds.max));
        }

        /// <summary>Knee offset from the hip→ankle line in the root's frame (z = forward, x = outward for that side).</summary>
        static Vector3 KneeOff(Transform root, Vector3 hip, Vector3 knee, Vector3 ankle, float side)
        {
            Vector3 h = root.InverseTransformPoint(hip), k = root.InverseTransformPoint(knee), a = root.InverseTransformPoint(ankle);
            Vector3 line = (a - h).normalized;
            Vector3 perp = Vector3.ProjectOnPlane(k - h, line);
            return new Vector3(perp.x * side, perp.y, perp.z);
        }

        static void CheckLegs(string label, Transform root, Snap s, bool seated)
        {
            foreach (int side in new[] { -1, 1 })
            {
                Vector3 hip = side < 0 ? s.legL : s.legR, knee = side < 0 ? s.kneeL : s.kneeR, ankle = side < 0 ? s.ankleL : s.ankleR;
                Vector3 off = KneeOff(root, hip, knee, ankle, side);
                string n = label + (side < 0 ? " L" : " R");
                Debug.Log("[SkiSafe] seatpose." + n + " knee off line (out, up, fwd) " + F(off));
                Assert.Greater(off.z, 0.01f, n + ": knee bends forward");
                Assert.Greater(off.x, -0.03f, n + ": knee not collapsed inward");
                Vector3 h = root.InverseTransformPoint(hip), k = root.InverseTransformPoint(knee), a = root.InverseTransformPoint(ankle);
                Assert.Less(a.y, k.y, n + ": ankle below knee");
                if (seated) Assert.Greater(k.z, h.z + 0.15f, n + ": knee in front of the hip");
            }
            Vector3 kl = root.InverseTransformPoint(s.kneeL), kr = root.InverseTransformPoint(s.kneeR);
            Vector3 al = root.InverseTransformPoint(s.ankleL), ar = root.InverseTransformPoint(s.ankleR);
            Assert.Less(Mathf.Abs(kl.x + kr.x), 0.03f, label + ": knees mirrored (x)");
            Assert.Less(Mathf.Abs(kl.y - kr.y) + Mathf.Abs(kl.z - kr.z), 0.03f, label + ": knees level");
            Assert.Less(Mathf.Abs(al.x + ar.x), 0.03f, label + ": ankles mirrored (x)");
            Assert.Less(Mathf.Abs(al.y - ar.y) + Mathf.Abs(al.z - ar.z), 0.03f, label + ": ankles level");
            Assert.Less(kl.x, kr.x, label + ": knees not crossed");
        }

        static void CheckSkis(string label, Transform root, Snap s)
        {
            Assert.GreaterOrEqual(s.skiMinY, root.position.y - 0.03f, label + ": skis not below the root plane");
            Assert.Less(Mathf.Abs(s.pitchL), 8f, label + ": left ski level");
            Assert.Less(Mathf.Abs(s.pitchR), 8f, label + ": right ski level");
        }

        IEnumerator Settle(Probe probe, System.Action<Snap> got, Transform root, int frames = 8)
        {
            Snap last = null;
            probe.Sample = () => last = Take(root);
            for (int i = 0; i < frames; i++) yield return null;
            probe.Sample = null;
            got(last);
        }

        IEnumerator Seat(Instructor c, Transform chair, Vector3 rootLocal)
        {
            var t = c.transform;
            t.SetParent(chair, true);
            t.localPosition = rootLocal;
            t.localRotation = Quaternion.identity;
            c.SetHome();
            c.Posture.Sit(chair.TransformPoint(LiftChairGeo.InstructorSeatLocal(Scale)), 0f);
            yield return null;
        }

        [UnityTest]
        public IEnumerator Instructor_Seated_And_Standing_Legs()
        {
            var c = Spawn(out var chair);
            Assert.IsNotNull(c.Posture, "posture");
            var root = c.transform;
            var probe = new GameObject("Probe").AddComponent<Probe>();
            trash.Add(probe.gameObject);
            Snap s = null;

            // standing level (reference)
            yield return Settle(probe, x => s = x, root);
            LogSnap("standing", root, root, s);
            CheckLegs("standing", root, s, false);
            CheckSkis("standing", root, s);
            Vector3 standHipsOverAnkles = root.InverseTransformPoint(s.hips) - root.InverseTransformPoint((s.ankleL + s.ankleR) * 0.5f);

            // lesson 3: root on the snow at the load line, slid in to the seat x
            yield return Seat(c, chair, new Vector3(LiftChairGeo.CoachSeatX, -3.2f, LiftChairGeo.InstructorRootLocal(Scale).z));
            yield return Settle(probe, x => s = x, root);
            LogSnap("lesson3", root, chair, s);
            LogFootrest(root, chair, s);
            CheckLegs("lesson3", root, s, true);
            CheckSkis("lesson3", root, s);

            // lesson 4: riding root
            yield return Seat(c, chair, LiftChairGeo.InstructorRootLocal(Scale));
            yield return Settle(probe, x => s = x, root);
            LogSnap("lesson4", root, chair, s);
            LogFootrest(root, chair, s);
            CheckLegs("lesson4", root, s, true);
            CheckSkis("lesson4", root, s);

            // lesson 4 unload: stand up off the chair, the chair moves away, the root pitches 20° nose-down
            root.SetParent(null, true);
            c.Posture.Stand(0.6f);
            Snap worst = null; float worstFwd = float.MaxValue; Quaternion worstRot = root.rotation;
            probe.Sample = () =>
            {
                chair.position += Vector3.forward * 0.03f;     // the chair rides on
                float k = Mathf.Clamp01(c.Posture.SeatedBlend);
                root.rotation = Quaternion.Euler(20f * (1f - k), root.eulerAngles.y, 0);
                var x = Take(root);
                float f = Mathf.Min(KneeOff(root, x.legL, x.kneeL, x.ankleL, -1).z, KneeOff(root, x.legR, x.kneeR, x.ankleR, 1).z);
                if (f < worstFwd) { worstFwd = f; worst = x; worstRot = root.rotation; }
            };
            float t0 = Time.unscaledTime;
            while (Time.unscaledTime - t0 < 1.2f) yield return null;
            probe.Sample = null;
            // measure the worst frame in the root frame it was taken in (the root pitches during the blend)
            Quaternion endRot = root.rotation;
            root.rotation = worstRot;
            LogSnap("standup.worst", root, root, worst);
            CheckLegs("standup.worst", root, worst, false);
            root.rotation = endRot;

            root.rotation = Quaternion.Euler(20f, root.eulerAngles.y, 0);
            yield return Settle(probe, x => s = x, root);
            LogSnap("pitched20", root, root, s);
            CheckLegs("pitched20", root, s, false);
            Vector3 hoa = root.InverseTransformPoint(s.hips) - root.InverseTransformPoint((s.ankleL + s.ankleR) * 0.5f);
            Debug.Log("[SkiSafe] seatpose.pitched20 hips over ankles (root frame) " + F(hoa) + " level " + F(standHipsOverAnkles));
            Assert.Less(Mathf.Abs(hoa.z - standHipsOverAnkles.z), 0.04f, "pitched: hips over the ankles as when level");
            Assert.Less(Mathf.Abs(hoa.y - standHipsOverAnkles.y), 0.04f, "pitched: hip height as when level");
            Assert.IsFalse(c.Posture.IsSeated);
            foreach (int side in new[] { -1, 1 })
            {
                Vector3 hand = root.InverseTransformPoint(side < 0 ? s.handL : s.handR), sh = root.InverseTransformPoint(side < 0 ? s.shL : s.shR);
                Vector3 hips = root.InverseTransformPoint(s.hips);
                Debug.Log("[SkiSafe] seatpose.pitched20 hand " + side + " " + F(hand) + " shoulder " + F(sh));
                Assert.Less(hand.y, sh.y, "pitched: hand below the shoulder");
                Assert.Greater(hand.z, hips.z - 0.06f, "pitched: hand not behind the hips");
                Assert.Greater(hand.x * side, 0f, "pitched: hand on its own side");
            }
        }

        /// <summary>Lower shin vs the lowered bar's footrest (chair y −2.91, z 0.55): shin z at the footrest height.</summary>
        static void LogFootrest(Transform root, Transform chair, Snap s)
        {
            foreach (var (k, a, n) in new[] { (s.kneeL, s.ankleL, "L"), (s.kneeR, s.ankleR, "R") })
            {
                Vector3 kc = chair.InverseTransformPoint(k), ac = chair.InverseTransformPoint(a);
                float y = -2.91f;
                string at = (y < kc.y && y > ac.y) ? (kc.z + (ac.z - kc.z) * (kc.y - y) / (kc.y - ac.y)).ToString("F3") : "n/a (ankle above)";
                Debug.Log("[SkiSafe] seatpose.footrest " + n + ": shin z at y −2.91 = " + at + " (footrest z 0.47..0.63, x ±0.45); ankle " + F(ac));
            }
        }
    }
}
