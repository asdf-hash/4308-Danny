using System.Collections.Generic;
using UnityEngine;

namespace SkiSafe.Tests
{
    /// <summary>
    /// A character (Kid Boy / Kid Girl / Instructor) as the polish checks see it: the tracked bones, "core" capsules for
    /// the torso, limbs, head with helmet, mitts and boots (measured once from its own meshes; see <see cref="Measure"/>) and points on the ski
    /// bottoms (tip / middle / tail per ski, fixed in their foot bone's frame).
    /// </summary>
    public class BodyModel
    {
        public readonly string who;
        public readonly Transform root;
        public readonly List<(string name, Transform t)> bones = new List<(string, Transform)>();
        public readonly List<Capsule> capsules = new List<Capsule>();
        public readonly List<SkiPoint> skiPoints = new List<SkiPoint>();
        public Capsule torso;
        public readonly Transform[] forearmL = new Transform[2], forearmR = new Transform[2];

        /// <summary>Ends = points fixed in a bone's frame (limbs: the two joints themselves).</summary>
        public class Capsule
        {
            public string name; public Transform a, b; public Vector3 la, lb; public float r;
            public Vector3 A => a.TransformPoint(la);
            public Vector3 B => b.TransformPoint(lb);
        }
        /// <summary>Bones that move skin but belong to no capsule, with their vertex count (hair aside: must stay empty, see BodyModelTests).</summary>
        public readonly Dictionary<string, int> uncovered = new Dictionary<string, int>();
        readonly Dictionary<string, Capsule> owner = new Dictionary<string, Capsule>();
        /// <summary>A vertex of the skis mesh, re-baked every frame (the skis are skinned to more than one bone).</summary>
        public class SkiPoint { public string name; public SkinnedMeshRenderer smr; public int index; public Vector3 World; }
        Mesh bake;

        /// <summary>Bakes the skis and updates every ski point's world position (call once per frame before reading them).</summary>
        public void UpdateSkis()
        {
            if (skiPoints.Count == 0) return;
            if (bake == null) bake = new Mesh();
            SkinnedMeshRenderer last = null; Vector3[] v = null; Matrix4x4 m = default;
            foreach (var s in skiPoints)
            {
                if (s.smr != last) { last = s.smr; s.smr.BakeMesh(bake, true); v = bake.vertices; m = s.smr.transform.localToWorldMatrix; }
                if (s.index < v.Length) s.World = m.MultiplyPoint3x4(v[s.index]);
            }
        }

        public bool SkisVisible => skiPoints.Count > 0 && skiPoints[0].smr.enabled && skiPoints[0].smr.gameObject.activeInHierarchy;

        Mesh usedFor;
        readonly HashSet<int> used = new HashSet<int>();

        /// <summary>
        /// Whether a ski point's vertex is still drawn: a ski that came off (SkiSet) keeps its vertices on the foot
        /// but loses its triangles, so its points mustn't count as a ski floating or sinking.
        /// </summary>
        public bool Shown(SkiPoint s)
        {
            var mesh = s.smr.sharedMesh;
            if (mesh == null) return false;
            if (mesh != usedFor)
            {
                usedFor = mesh;
                used.Clear();
                foreach (var i in mesh.triangles) used.Add(i);
            }
            return used.Contains(s.index);
        }

        public static readonly string[] Tracked =
        {
            "Bone.002", "Body", "head", "hand_2.L", "hand_2.R", "fingers.L", "fingers.R", "shin.L", "shin.R", "foot.L", "foot.R",
        };

        public BodyModel(string who, Transform root)
        {
            this.who = who;
            this.root = root;
            foreach (var n in Tracked) { var t = InstructorArmIK.FindDeep(root, n); if (t != null) bones.Add((n, t)); }
            Transform F(string n) => InstructorArmIK.FindDeep(root, n);
            void Cap(string n, string a, string b, params string[] also)
            {
                var ta = F(a); var tb = F(b);
                if (ta == null || tb == null) return;
                var c = new Capsule { name = n, a = ta, b = tb };
                capsules.Add(c);
                owner[a] = c;
                foreach (var o in also) owner[o] = c;
            }
            Cap("torso", "Bone.002", "head", "Body", "Body_2", "H.L", "H.R");
            Cap("thigh.L", "leg.L", "shin.L"); Cap("thigh.R", "leg.R", "shin.R");
            Cap("shin.L", "shin.L", "shin.L_end"); Cap("shin.R", "shin.R", "shin.R_end");
            Cap("upperarm.L", "hand.L", "hand_2.L"); Cap("upperarm.R", "hand.R", "hand_2.R");
            Cap("forearm.L", "hand_2.L", "fingers.L"); Cap("forearm.R", "hand_2.R", "fingers.R");
            torso = capsules.Find(c => c.name == "torso");
            forearmL[0] = F("hand_2.L"); forearmL[1] = F("fingers.L");
            forearmR[0] = F("hand_2.R"); forearmR[1] = F("fingers.R");
            Measure();
        }

        static bool ArmBone(string n) => n.StartsWith("hand") || n.StartsWith("fingers") || n.StartsWith("H.");

        /// <summary>
        /// Limb and torso radii from the skin (median vertex distance of each capsule's own vertices ×
        /// <see cref="PolishTolerances.CoreShare"/>), whole capsules for the parts past the last joint (head, mitts,
        /// boots: <see cref="Fit"/>) and the ski bottom points.
        /// </summary>
        void Measure()
        {
            var dists = new Dictionary<Capsule, List<float>>();
            foreach (var c in capsules) dists[c] = new List<float>();
            var parts = new Dictionary<string, List<Vector3>>();
            foreach (var n in new[] { "head", "fingers.L", "fingers.R", "foot.L", "foot.R" }) parts[n] = new List<Vector3>();
            var mesh = new Mesh();
            foreach (var smr in root.GetComponentsInChildren<SkinnedMeshRenderer>())
            {
                if (!smr.enabled || smr.sharedMesh == null || !smr.sharedMesh.isReadable) continue;
                var w = smr.sharedMesh.boneWeights; var bs = smr.bones;
                smr.BakeMesh(mesh, true);
                var v = mesh.vertices;
                if (w.Length != v.Length) continue;
                var m = smr.transform.localToWorldMatrix;
                bool skis = smr.name.StartsWith("skis");
                var skiVerts = new Dictionary<Transform, List<(Vector3 p, int i)>>();
                for (int i = 0; i < v.Length; i++)
                {
                    int bi = w[i].boneIndex0;
                    if (bi < 0 || bi >= bs.Length || bs[bi] == null) continue;
                    var bone = bs[bi];
                    Vector3 p = m.MultiplyPoint3x4(v[i]);
                    if (skis)
                    {
                        if (ArmBone(bone.name)) continue;   // poles
                        if (!skiVerts.TryGetValue(bone, out var list)) skiVerts[bone] = list = new List<(Vector3, int)>();
                        list.Add((p, i));
                        continue;
                    }
                    if (owner.TryGetValue(bone.name, out var own)) dists[own].Add(Seg(p, own.A, own.B));
                    else if (parts.TryGetValue(bone.name, out var part)) part.Add(p);
                    else uncovered[bone.name] = uncovered.TryGetValue(bone.name, out int had) ? had + 1 : 1;
                }
                foreach (var kv in skiVerts) AddSki(smr, kv.Key, kv.Value);
            }
            Object.Destroy(mesh);
            var head = InstructorArmIK.FindDeep(root, "head");
            // the kids' helmet and goggles are plain meshes hung on the head bone
            if (head != null)
                foreach (var mf in head.GetComponentsInChildren<MeshFilter>())
                    if (mf.sharedMesh != null && mf.sharedMesh.isReadable && mf.TryGetComponent(out MeshRenderer mr) && mr.enabled)
                        foreach (var v in mf.sharedMesh.vertices) parts["head"].Add(mf.transform.TransformPoint(v));
            float scale = root.lossyScale.y;
            foreach (var c in capsules)
                c.r = (dists[c].Count > 8 ? JitterDetector.Median(dists[c]) : 0.04f * scale) * PolishTolerances.CoreShare;
            if (head != null) Fit("head", head, parts["head"], head.position - InstructorArmIK.FindDeep(root, "Bone.002").position, 0.8f, PolishTolerances.HeadShare);
            foreach (var s in new[] { "L", "R" })
            {
                var wrist = InstructorArmIK.FindDeep(root, "fingers." + s);
                var elbow = InstructorArmIK.FindDeep(root, "hand_2." + s);
                var foot = InstructorArmIK.FindDeep(root, "foot." + s);
                if (wrist != null && elbow != null) Fit("mitt." + s, wrist, parts["fingers." + s], Centre(parts["fingers." + s], wrist.position) - wrist.position, 0.5f, PolishTolerances.CoreShare);
                if (foot != null) Fit("boot." + s, foot, parts["foot." + s], root.forward, 0.5f, PolishTolerances.CoreShare);
            }
        }

        static Vector3 Centre(List<Vector3> pts, Vector3 none)
        {
            if (pts.Count == 0) return none;
            Vector3 sum = Vector3.zero;
            foreach (var p in pts) sum += p;
            return sum / pts.Count;
        }

        /// <summary>
        /// A capsule round one rigid part, along <paramref name="axis"/> through its middle: radius = the given
        /// percentile of the vertices' distance from the axis × share, ends the same share of the part's length.
        /// </summary>
        void Fit(string name, Transform bone, List<Vector3> pts, Vector3 axis, float percentile, float share)
        {
            if (pts.Count < 8 || axis.sqrMagnitude < 1e-8f) return;
            axis.Normalize();
            Vector3 mid = Centre(pts, bone.position);
            var d = new List<float>();
            float lo = float.MaxValue, hi = float.MinValue;
            foreach (var p in pts)
            {
                float along = Vector3.Dot(p - mid, axis);
                lo = Mathf.Min(lo, along); hi = Mathf.Max(hi, along);
                d.Add((p - mid - axis * along).magnitude);
            }
            d.Sort();
            float r = d[Mathf.Clamp((int)(d.Count * percentile), 0, d.Count - 1)] * share;
            Vector3 centre = mid + axis * ((lo + hi) * 0.5f);
            float half = Mathf.Max(0f, (hi - lo) * 0.5f * share - r);
            capsules.Add(new Capsule
            {
                name = name, a = bone, b = bone, r = r,
                la = bone.InverseTransformPoint(centre - axis * half), lb = bone.InverseTransformPoint(centre + axis * half),
            });
        }

        /// <summary>Tip, middle and tail of one ski: the lowest vertices at the front, middle and back along the character's forward.</summary>
        void AddSki(SkinnedMeshRenderer smr, Transform bone, List<(Vector3 p, int i)> verts)
        {
            if (verts.Count < 6) return;
            Vector3 fwd = root.forward, up = root.up;
            float lo = float.MaxValue, hi = float.MinValue;
            foreach (var (p, _) in verts) { float f = Vector3.Dot(p - root.position, fwd); lo = Mathf.Min(lo, f); hi = Mathf.Max(hi, f); }
            void Pick(string n, float at)
            {
                Vector3 best = default; int bestI = -1; float bestScore = float.MaxValue;
                foreach (var (p, i) in verts)
                {
                    float f = Vector3.Dot(p - root.position, fwd);
                    float score = Mathf.Abs(f - at) * 4f + Vector3.Dot(p - root.position, up);   // near that spot along the ski, lowest
                    if (score < bestScore) { bestScore = score; best = p; bestI = i; }
                }
                skiPoints.Add(new SkiPoint { name = bone.name + " " + n, smr = smr, index = bestI, World = best });
            }
            float len = hi - lo;
            Pick("tip", hi - 0.04f * len);
            Pick("mid", (lo + hi) * 0.5f);
            Pick("tail", lo + 0.04f * len);
        }

        /// <summary>Distance from p to the segment ab.</summary>
        public static float Seg(Vector3 p, Vector3 a, Vector3 b)
        {
            Vector3 ab = b - a;
            float t = ab.sqrMagnitude > 1e-10f ? Mathf.Clamp01(Vector3.Dot(p - a, ab) / ab.sqrMagnitude) : 0f;
            return Vector3.Distance(p, a + ab * t);
        }

        /// <summary>Closest distance between segments p1q1 and p2q2 (Ericson 5.1.9).</summary>
        public static float SegSeg(Vector3 p1, Vector3 q1, Vector3 p2, Vector3 q2)
        {
            Vector3 d1 = q1 - p1, d2 = q2 - p2, r = p1 - p2;
            float a = Vector3.Dot(d1, d1), e = Vector3.Dot(d2, d2), f = Vector3.Dot(d2, r);
            float s, t;
            if (a <= 1e-9f && e <= 1e-9f) return r.magnitude;
            if (a <= 1e-9f) { s = 0; t = Mathf.Clamp01(f / e); }
            else
            {
                float c = Vector3.Dot(d1, r);
                if (e <= 1e-9f) { t = 0; s = Mathf.Clamp01(-c / a); }
                else
                {
                    float b = Vector3.Dot(d1, d2), den = a * e - b * b;
                    s = den != 0 ? Mathf.Clamp01((b * f - c * e) / den) : 0f;
                    t = (b * s + f) / e;
                    if (t < 0) { t = 0; s = Mathf.Clamp01(-c / a); }
                    else if (t > 1) { t = 1; s = Mathf.Clamp01((b - c) / a); }
                }
            }
            return Vector3.Distance(p1 + d1 * s, p2 + d2 * t);
        }

        public Bounds WorldBounds()
        {
            var b = new Bounds(root.position, Vector3.zero);
            foreach (var c in capsules) { b.Encapsulate(new Bounds(c.A, Vector3.one * (2f * c.r))); b.Encapsulate(new Bounds(c.B, Vector3.one * (2f * c.r))); }
            b.Expand(0.1f * root.lossyScale.y);
            return b;
        }
    }
}
