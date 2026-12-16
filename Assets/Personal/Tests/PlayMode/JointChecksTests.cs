using System.Collections.Generic;
using NUnit.Framework;
using UnityEngine;

namespace SkiSafe.Tests
{
    /// <summary>
    /// The joint-limit probe on the real rigs at rest: a model in its bind pose reads 0 on every limit (the bind pose from the
    /// mesh agrees with the bones), and a known rotation of one bone reads back as that angle on the right track.
    /// </summary>
    public class JointChecksTests
    {
        const string SkierPrefab = "Assets/Imported/Ski - Props for Winter Runner/models/prefab/skier_{0}.prefab";
        readonly List<GameObject> made = new List<GameObject>();

        [TearDown] public void TearDown() { foreach (var g in made) if (g != null) Object.DestroyImmediate(g); made.Clear(); }

        Transform Skier(int n)
        {
            // editor only (play-mode tests run in the editor): AssetDatabase by reflection, so the assembly needs no UnityEditor reference
            var adb = System.Type.GetType("UnityEditor.AssetDatabase, UnityEditor.CoreModule") ?? System.Type.GetType("UnityEditor.AssetDatabase, UnityEditor");
            var load = adb?.GetMethod("LoadAssetAtPath", new[] { typeof(string), typeof(System.Type) });
            var prefab = load?.Invoke(null, new object[] { string.Format(SkierPrefab, n), typeof(GameObject) }) as GameObject;
            Assert.IsNotNull(prefab, "skier_" + n + ".fbx");
            var go = Object.Instantiate(prefab);
            made.Add(go);
            return go.transform;
        }

        Transform PipModel()
        {
            var prefab = Resources.Load<GameObject>(PipBuilder.PrefabResource);
            Assert.IsNotNull(prefab, "Pip prefab");
            var go = Object.Instantiate(prefab);
            made.Add(go);
            return go.transform;
        }

        static Dictionary<string, float> Read(JointChecks c)
        {
            var d = new Dictionary<string, float>();
            c.Measure((track, limit, v, detail) => d[track] = v);
            return d;
        }

        [TestCase(1)]
        [TestCase(2)]
        public void Skier_BindPose_ReadsZero(int n)
        {
            var root = Skier(n);
            var c = new JointChecks("t", root, BindPose.Skier(), JointLimits.Skier, JointLimits.SkierSides);
            Assert.AreEqual(0, c.Skipped.Count, "skipped: " + string.Join(", ", c.Skipped));
            Assert.AreEqual(14, c.JointCount);
            Assert.Less(c.StartOffset, 0.5f, "mesh bind pose vs the bones' rest pose: " + string.Join(", ", c.Offsets));
            foreach (var kv in Read(c)) if (!kv.Key.EndsWith(" flex") && !kv.Key.Contains("wrist") || kv.Key.Contains("twist")) Assert.Less(kv.Value, 0.5f, kv.Key + " at rest");   // (a hinge reads its bind bend as flexion, the pole-grip wrist its 47° bend)
        }

        [Test]
        public void Pip_BindPose_ReadsZero()
        {
            var root = PipModel();
            var c = new JointChecks("t", root, BindPose.Pip(), JointLimits.Pip, JointLimits.PipSides);
            Assert.AreEqual(0, c.Skipped.Count, "skipped: " + string.Join(", ", c.Skipped));
            Assert.AreEqual(9, c.JointCount);
            Assert.Less(c.StartOffset, 0.5f);
            foreach (var kv in Read(c)) Assert.Less(kv.Value, 0.5f, kv.Key + " at rest");
        }

        [Test]
        public void Skier_KnownRotations_ReadBackAsTheirAngle()
        {
            var root = Skier(2);
            var c = new JointChecks("t", root, BindPose.Skier(), JointLimits.Skier, JointLimits.SkierSides);
            // head turned 30° right about its anatomical up axis
            var head = InstructorArmIK.FindDeep(root, "head");
            var h0 = head.rotation;
            Vector3 neckUp = (head.position - InstructorArmIK.FindDeep(root, "Body").position).normalized;   // the head's anatomical up (leaning with the crouch)
            head.rotation = Quaternion.AngleAxis(30f, neckUp) * h0;
            var r = Read(c);
            Assert.AreEqual(30f, r["t head yaw+"], 1.5f);
            Assert.AreEqual(0f, r["t head yaw-"], 0.01f);
            head.rotation = Quaternion.AngleAxis(-20f, Vector3.right) * h0;   // up tips back: look up = pitch −
            r = Read(c);
            Assert.AreEqual(20f, r["t head pitch-"], 2f);
            head.rotation = h0;
            // left knee: bend the lower leg 40° further the bind-pose way (forward), then 20° the other way past the bind bend
            var shin = InstructorArmIK.FindDeep(root, "shin.L");
            var s0 = shin.localRotation;
            var leg = InstructorArmIK.FindDeep(root, "leg.L");
            Vector3 axis = Vector3.Cross(shin.position - leg.position, InstructorArmIK.FindDeep(root, "shin.L_end").position - shin.position).normalized;
            float bind = Vector3.Angle(shin.position - leg.position, InstructorArmIK.FindDeep(root, "shin.L_end").position - shin.position);
            shin.rotation = Quaternion.AngleAxis(40f, axis) * shin.rotation;
            Assert.AreEqual(bind + 40f, Read(c)["t knee.L flex"], 1.5f);
            shin.rotation = Quaternion.AngleAxis(-(bind + 20f), axis) * (Quaternion.AngleAxis(-40f, axis) * shin.rotation);   // back to bind, then past straight by 20°
            var r2 = Read(c);
            Assert.AreEqual(20f, r2["t knee.L hyper"], 2f);
            Assert.AreEqual(0f, r2["t knee.L flex"], 0.01f);
            shin.localRotation = s0;
            // left thigh swung 50° about the character's right axis
            leg.rotation = Quaternion.AngleAxis(50f, Vector3.right) * leg.rotation;
            Assert.AreEqual(50f, Read(c)["t hip.L swing"], 3f);   // (the thigh is not exactly ⟂ the swing axis)
        }
    }
}
