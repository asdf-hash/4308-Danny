using System.Collections.Generic;
using UnityEngine;

namespace SkiSafe.Tests
{
    /// <summary>
    /// Clipping measurements for one frame (all in metres, positive = how far into something). The scene is indexed
    /// once: ground meshes (snow, ramp, load/unload lines) get test-only MeshColliders on <see cref="GroundLayer"/> for
    /// the ski rays; every other visible static or moving mesh (chairs, bars, signs, towers, terminal…) keeps a vertex
    /// sample that is tested against the characters' core capsules.
    /// </summary>
    public class ClipChecks
    {
        public const int GroundLayer = 31;

        public class Prop { public Renderer r; public Vector3[] local; public int[] tris; public Vector3[] allLocal; public string name; public bool pole, held; }

        public readonly List<Prop> props = new List<Prop>();
        public readonly List<Collider> added = new List<Collider>();
        public readonly List<string> groundNames = new List<string>();

        static bool IsGround(string n) => n.StartsWith("Snow") || (n.StartsWith("Ramp") && !n.Contains("Marker") && !n.Contains("Edge")) || n.EndsWith(" Line") || n == "Deck";
        static bool Skip(string n) => n == "Peak" || n == "Cap" || n.StartsWith("Cable") || n.StartsWith("Sky");

        public ClipChecks(IList<Transform> characters)
        {
            foreach (var r in Object.FindObjectsByType<MeshRenderer>())
            {
                if (!r.enabled || !r.gameObject.activeInHierarchy || r.gameObject.layer == 5) continue;
                var t = r.transform; string n = r.name;
                if (Skip(n) || Under(t, characters) || t.GetComponentInParent<FallTarget>() != null
                    || t.GetComponentInParent<PipMascot>() != null || HasText(r)) continue;
                var mf = r.GetComponent<MeshFilter>();
                if (mf == null || mf.sharedMesh == null || !mf.sharedMesh.isReadable) continue;
                if (IsGround(n))
                {
                    var mc = r.gameObject.AddComponent<MeshCollider>();
                    mc.sharedMesh = mf.sharedMesh;
                    // the collider follows the object's layer; keep the object's layer, filter the ray hits by this set instead
                    added.Add(mc);
                    groundNames.Add(n);
                    continue;
                }
                var v = mf.sharedMesh.vertices;
                int step = Mathf.Max(1, v.Length / 800);
                var s = new List<Vector3>(); for (int i = 0; i < v.Length; i += step) s.Add(v[i]);
                // held poles: the grip is in the hand, so only legs and torso count (not the arms)
                bool pole = t.GetComponentInParent<LiftPoles>() != null;
                bool held = pole || n.StartsWith("Safety Bar");   // mitts close round these
                props.Add(new Prop { r = r, local = s.ToArray(), name = n + " (" + (pole ? t.parent.name : Top(t).name) + ")", allLocal = v, tris = mf.sharedMesh.triangles, pole = pole, held = held });
            }
            Physics.SyncTransforms();
        }

        static bool HasText(Component c) { foreach (var m in c.GetComponents<MonoBehaviour>()) if (m != null && m.GetType().Name.StartsWith("TextMeshPro")) return true; return false; }
        static Transform Top(Transform t) { while (t.parent != null && t.parent.parent != null) t = t.parent; return t; }
        static bool Under(Transform t, IList<Transform> roots) { foreach (var r in roots) if (r != null && t.IsChildOf(r)) return true; return false; }

        public void Dispose() { foreach (var c in added) if (c != null) Object.Destroy(c); }

        /// <summary>Ground under a ski point: + = sunk into it, − = above it. NaN when no ground mesh is under it.</summary>
        public float GroundGap(Vector3 p, out string what)
        {
            what = null;
            float best = float.NaN;
            foreach (var h in Physics.RaycastAll(p + Vector3.up * 0.6f, Vector3.down, 2.6f, ~0, QueryTriggerInteraction.Collide))
            {
                if (!added.Contains(h.collider)) continue;
                float d = h.point.y - p.y;
                if (float.IsNaN(best) || d > best) { best = d; what = h.collider.name; }   // highest ground surface below the ray start
            }
            return best;
        }

        /// <summary>
        /// A broken leg: the leg chain's end (shin.X_end) is far from the planted foot (foot.X, which hangs off the root,
        /// not the leg). The leg IK reaches the foot when it can; when the hips are too far from the feet (seat / hips
        /// placed wrong) the chain runs out straight, stretched toward a foot it never meets. Worst leg, metres.
        /// </summary>
        public static float LegGap(BodyModel b, out string what)
        {
            float worst = 0; what = null;
            foreach (var side in new[] { "L", "R" })
            {
                var end = InstructorArmIK.FindDeep(b.root, "shin." + side + "_end");
                var foot = InstructorArmIK.FindDeep(b.root, "foot." + side);
                if (end == null || foot == null) continue;
                float g = Vector3.Distance(end.position, foot.position);
                if (g > worst) { worst = g; what = "leg." + side + " ends " + g.ToString("F2") + " m from its foot"; }
            }
            return worst;
        }

        /// <summary>
        /// A hand away from its forearm: the angle between the forearm and the mitt's own axis (<see cref="SkierPoseRig.WristBend"/>),
        /// worst of the two hands (degrees). Only meaningful for hands that grip or rest (a bar, a thigh); the kid's rig only.
        /// </summary>
        public static float WristBend(SkierPoseRig rig, out string what)
        {
            what = null;
            if (rig == null) return 0f;
            float l = rig.WristBend(true), r = rig.WristBend(false);
            what = "wrist bend L " + l.ToString("F0") + "° R " + r.ToString("F0") + "°";
            return Mathf.Max(l, r);
        }

        /// <summary>Forearm and hand points into the torso or head core (worst arm).</summary>
        public static float Self(BodyModel b, out string what)
        {
            what = null; float worst = 0;
            if (b.torso == null) return 0;
            Vector3 a = b.torso.A, c = b.torso.B;
            var head = b.capsules.Find(x => x.name == "head");
            foreach (var arm in new[] { b.forearmL, b.forearmR })
            {
                if (arm[0] == null || arm[1] == null) continue;
                for (int k = 0; k <= 2; k++)
                {
                    Vector3 p = Vector3.Lerp(arm[0].position, arm[1].position, k * 0.5f);
                    float pen = b.torso.r - BodyModel.Seg(p, a, c);
                    string at = arm[1].name + (k == 0 ? " elbow" : k == 1 ? " forearm" : " wrist");
                    if (pen > worst) { worst = pen; what = at; }
                    if (head == null) continue;
                    pen = head.r - BodyModel.Seg(p, head.A, head.B);
                    if (pen > worst) { worst = pen; what = at + " in head"; }
                }
            }
            return worst;
        }

        /// <summary>Deepest prop vertex inside any core capsule of the body.</summary>
        public float Props(BodyModel b, out string what)
        {
            what = null; float worst = 0;
            var bounds = b.WorldBounds();
            foreach (var p in props)
            {
                if (p.r == null || !p.r.enabled || !p.r.gameObject.activeInHierarchy || !p.r.bounds.Intersects(bounds)) continue;
                var m = p.r.transform.localToWorldMatrix;
                foreach (var lv in p.local)
                {
                    Vector3 v = m.MultiplyPoint3x4(lv);
                    if (!bounds.Contains(v)) continue;
                    foreach (var c in b.capsules)
                    {
                        if (p.pole && (c.name.StartsWith("upperarm") || c.name.StartsWith("forearm"))) continue;
                        if (p.held && c.name.StartsWith("mitt")) continue;
                        float pen = c.r - BodyModel.Seg(v, c.A, c.B);
                        if (pen > worst) { worst = pen; what = c.name + " in " + p.name; }
                    }
                }
            }
            return worst;
        }

        /// <summary>Overlap of the two characters' core capsules.</summary>
        public static float Riders(BodyModel x, BodyModel y, out string what)
        {
            what = null; float worst = float.NegativeInfinity;
            if (!x.WorldBounds().Intersects(y.WorldBounds())) return 0;
            foreach (var a in x.capsules)
                foreach (var b in y.capsules)
                {
                    float o = a.r + b.r - BodyModel.SegSeg(a.A, a.B, b.A, b.B);
                    if (o > worst) { worst = o; what = x.who + " " + a.name + " / " + y.who + " " + b.name; }
                }
            return Mathf.Max(0, worst);
        }

        /// <summary>How far the camera is inside the near margin of any prop mesh (real triangles) or a character core.</summary>
        public float Camera(Vector3 cam, IList<BodyModel> bodies, out string what)
        {
            what = null; float worst = 0, near = PolishTolerances.CamNear;
            foreach (var p in props)
            {
                if (p.r == null || !p.r.enabled || !p.r.gameObject.activeInHierarchy) continue;
                var bb = p.r.bounds; bb.Expand(2 * near);
                if (!bb.Contains(cam)) continue;
                var t = p.r.transform;
                for (int i = 0; i < p.tris.Length; i += 3)
                {
                    Vector3 a = t.TransformPoint(p.allLocal[p.tris[i]]), b = t.TransformPoint(p.allLocal[p.tris[i + 1]]), c = t.TransformPoint(p.allLocal[p.tris[i + 2]]);
                    float d = Vector3.Distance(ClosestOnTriangle(cam, a, b, c), cam);
                    if (near - d > worst) { worst = near - d; what = p.name; }
                }
            }
            foreach (var body in bodies)
                foreach (var c in body.capsules)
                {
                    float pen = c.r + near - BodyModel.Seg(cam, c.A, c.B);
                    if (pen > worst) { worst = pen; what = body.who + " " + c.name; }
                }
            return worst;
        }

        /// <summary>Closest point on triangle abc to p (Ericson, Real-Time Collision Detection 5.1.5).</summary>
        public static Vector3 ClosestOnTriangle(Vector3 p, Vector3 a, Vector3 b, Vector3 c)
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
    }
}
