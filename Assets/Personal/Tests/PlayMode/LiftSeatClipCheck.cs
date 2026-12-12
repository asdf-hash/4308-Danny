using System.Collections;
using System.Text;
using NUnit.Framework;
using UnityEngine;

namespace SkiSafe.Tests
{
    /// <summary>
    /// Seated riders vs the chair, measured on the skinned meshes after the rigs have solved (end of frame), in chair
    /// space: each rider's hips and thighs inside its own seat between the armrests, hips on top of the cushion, knees
    /// past the front edge (not inside the seat), nothing sunk into the cushion, and the two riders apart.
    /// </summary>
    public static class LiftSeatClipCheck
    {
        const float Tol = 0.03f, CushionDepth = 0.12f;

        struct Rider { public float xMin, xMax, bodyXMin, bodyXMax, sunk, hipsY, kneeZ; public Vector3 sunkAt; public string sunkIn, xMinBone, xMaxBone; }

        static Rider Measure(Transform chair, Transform rider, Vector2 span)
        {
            var r = new Rider { xMin = 9, xMax = -9, bodyXMin = 9, bodyXMax = -9, sunk = 0, kneeZ = 9 };
            float top = LiftChairGeo.SeatTopY, front = LiftChairGeo.SeatFrontZ, back = LiftChairGeo.BackZ;
            var mesh = new Mesh();
            SkinnedMeshRenderer minSmr = null, maxSmr = null; int minI = 0, maxI = 0;
            foreach (var smr in rider.GetComponentsInChildren<SkinnedMeshRenderer>())
            {
                if (!smr.enabled || !smr.gameObject.activeInHierarchy) continue;
                smr.BakeMesh(mesh, true);
                var m = smr.transform.localToWorldMatrix;
                var verts = mesh.vertices;
                var used = Used(smr.sharedMesh);
                for (int i = 0; i < verts.Length; i++)
                {
                    if (used != null && (i >= used.Length || !used[i])) continue;   // e.g. the pole vertices SkiPoles.Remove left without triangles
                    var c = chair.InverseTransformPoint(m.MultiplyPoint3x4(verts[i]));
                    if (c.z < front - 0.02f && c.z > back && c.y > top - 0.05f && c.y < top + 0.15f)
                    {
                        if (c.x < r.xMin) { r.xMin = c.x; minSmr = smr; minI = i; }
                        if (c.x > r.xMax) { r.xMax = c.x; maxSmr = smr; maxI = i; }
                    }
                    if (c.y > top - 0.05f && c.y < top + 1.3f && c.z < front + 0.3f) { r.bodyXMin = Mathf.Min(r.bodyXMin, c.x); r.bodyXMax = Mathf.Max(r.bodyXMax, c.x); }
                    // into the cushion / seat pan (the model's seat is ~0.12 m thick; legs hanging below it are fine)
                    if (c.z < front - 0.05f && c.z > back + 0.05f && c.x > span.x && c.x < span.y && c.y > top - CushionDepth && top - c.y > r.sunk) { r.sunk = top - c.y; r.sunkAt = c; r.sunkIn = smr.name; }
                }
            }
            Object.Destroy(mesh);
            if (minSmr != null) r.xMinBone = BoneOf(minSmr, minI);
            if (maxSmr != null) r.xMaxBone = BoneOf(maxSmr, maxI);
            var hips = Find(rider, "Bone.002");
            r.hipsY = hips != null ? chair.InverseTransformPoint(hips.position).y : float.NaN;
            foreach (var n in new[] { "shin.L", "shin.R" })
            {
                var k = Find(rider, n);
                if (k != null) r.kneeZ = Mathf.Min(r.kneeZ, chair.InverseTransformPoint(k.position).z);
            }
            return r;
        }

        static readonly System.Collections.Generic.Dictionary<Mesh, bool[]> usedCache = new System.Collections.Generic.Dictionary<Mesh, bool[]>();

        /// <summary>Vertices some triangle still uses (null = all, or mesh not readable).</summary>
        static bool[] Used(Mesh m)
        {
            if (m == null || !m.isReadable) return null;
            if (usedCache.TryGetValue(m, out var u)) return u;
            u = new bool[m.vertexCount];
            foreach (int i in m.triangles) u[i] = true;
            usedCache[m] = u;
            return u;
        }

        /// <summary>Name of the bone that moves vertex <paramref name="i"/> most (or the mesh name), for reports.</summary>
        static string BoneOf(SkinnedMeshRenderer smr, int i)
        {
            var bw = smr.sharedMesh != null && smr.sharedMesh.boneWeights.Length > i ? smr.sharedMesh.boneWeights[i] : default;
            var bones = smr.bones;
            return bones != null && bw.boneIndex0 < bones.Length && bones[bw.boneIndex0] != null ? smr.name + "/" + bones[bw.boneIndex0].name : smr.name;
        }

        static Transform Find(Transform t, string n)
        {
            if (t.name == n) return t;
            foreach (Transform c in t) { var f = Find(c, n); if (f != null) return f; }
            return null;
        }

        /// <summary>Measures in LateUpdate after the pose rigs (kid: SkierPoseRig; instructor: Animation Rigging) have applied.</summary>
        [DefaultExecutionOrder(10000)]
        class Probe : MonoBehaviour
        {
            public System.Action measure;
            public bool done;
            void LateUpdate() { if (done || measure == null) return; measure(); done = true; }
        }

        /// <summary>Checks the kid (and the instructor if not null) seated in <paramref name="chair"/>, measured after the rigs solve.</summary>
        public static IEnumerator Check(Transform chair, Transform kid, Transform coach, string label)
        {
            Rider k = default; Rider? c = null;
            var probe = new GameObject("Clip Probe").AddComponent<Probe>();
            probe.measure = () =>
            {
                k = Measure(chair, kid, LiftChairGeo.KidSeatSpan);
                if (coach != null) c = Measure(chair, coach, LiftChairGeo.CoachSeatSpan);
            };
            for (int i = 0; i < 30 && !probe.done; i++) yield return null;
            Object.Destroy(probe.gameObject);
            NUnit.Framework.Assert.IsTrue(probe.done, "clip probe never ran");
            var sb = new StringBuilder("[SkiSafe] lift.clip " + label + ":");
            Report(sb, "kid", k, LiftChairGeo.KidSeatSpan);
            if (c != null) Report(sb, "coach", c.Value, LiftChairGeo.CoachSeatSpan);
            Debug.Log(sb.ToString());
            Assert(label + " kid", k, LiftChairGeo.KidSeatSpan);
            if (c != null)
            {
                Assert(label + " coach", c.Value, LiftChairGeo.CoachSeatSpan);
                NUnit.Framework.Assert.Less(c.Value.bodyXMax, k.bodyXMin, label + ": the riders overlap (instructor's right edge past the kid's left edge)");
            }
        }

        /// <summary>
        /// One number for the per-frame polish watch: how far (m) the rider breaks the worst seat rule (armrests,
        /// hips above the cushion, knees past the edge, sunk ≤ 5 cm); 0 = all fine. Call after the rigs solve.
        /// </summary>
        public static float Violation(Transform chair, Transform rider, Vector2 span, out string what)
        {
            var r = Measure(chair, rider, span);
            string w0 = null; float worst = 0;
            void V(float v, string w) { if (v > worst) { worst = v; w0 = w; } }
            V(span.x - Tol - r.xMin, "into the left armrest (" + r.xMinBone + ")");
            V(r.xMax - span.y - Tol, "into the right armrest (" + r.xMaxBone + ")");
            if (!float.IsNaN(r.hipsY)) V(LiftChairGeo.SeatTopY - r.hipsY, "hips below the cushion top");
            V(LiftChairGeo.SeatFrontZ - Tol - r.kneeZ, "knees inside the seat");
            V(r.sunk - 0.05f, "sunk into the cushion (" + r.sunkIn + ")");
            what = w0;
            return worst;
        }

        static void Report(StringBuilder sb, string who, Rider r, Vector2 span) =>
            sb.Append($" {who}: seatX {r.xMin:F3}..{r.xMax:F3} (armrests {span.x:F3}..{span.y:F3}) bodyX {r.bodyXMin:F3}..{r.bodyXMax:F3} hipsY {r.hipsY:F3} (seat {LiftChairGeo.SeatTopY}) kneeZ {r.kneeZ:F3} (edge {LiftChairGeo.SeatFrontZ:F3}) sunk {r.sunk:F3} at {r.sunkAt.ToString("F2")} in {r.sunkIn};");

        static void Assert(string who, Rider r, Vector2 span)
        {
            NUnit.Framework.Assert.GreaterOrEqual(r.xMin, span.x - Tol, who + ": hips/thighs into the left armrest");
            NUnit.Framework.Assert.LessOrEqual(r.xMax, span.y + Tol, who + ": hips/thighs into the right armrest");
            NUnit.Framework.Assert.Greater(r.hipsY, LiftChairGeo.SeatTopY, who + ": hips below the cushion top");
            NUnit.Framework.Assert.GreaterOrEqual(r.kneeZ, LiftChairGeo.SeatFrontZ - Tol, who + ": knees inside the seat");
            NUnit.Framework.Assert.LessOrEqual(r.sunk, 0.05f, who + ": body sunk into the cushion");
        }
    }
}
