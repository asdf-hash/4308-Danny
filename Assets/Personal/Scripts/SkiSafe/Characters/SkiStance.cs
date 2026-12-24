using System.Collections.Generic;
using UnityEngine;

namespace SkiSafe
{
    /// <summary>
    /// Parallel skis for the Winter Runner skiers (skier_1 / skier_2). In their meshes each ski is splayed about
    /// 5.8° tips-out from its foot bone (measured from skis_*: centre x 0.234 at the boot, width 0.13, length 2.13,
    /// scale 1), so standing they make a V. <see cref="Straighten"/> yaws each foot's ik.X bone (the foot.X parent,
    /// directly under the root; no pose code writes it) by the measured splay so both skis point along the
    /// character's forward, then measures the outer edge of the skis. The splay is measured from the skinned mesh
    /// (vertices mainly weighted to foot.X, in the bind pose); <see cref="DefaultSplayDeg"/> when it can't be.
    /// </summary>
    public static class SkiStance
    {
        const string Area = "skistance";
        public const float DefaultSplayDeg = 5.8f;
        /// <summary>Character-space (scale 1) distance from the centre line to a ski's outer edge, skis parallel.</summary>
        public const float DefaultHalfSpan = 0.299f;

        /// <summary>Straightens both skis; returns the outer half span (world metres, centre line to outer ski edge).</summary>
        public static float Straighten(Transform character)
        {
            float scale = character.lossyScale.x;
            float halfSpan = DefaultHalfSpan;
            var feet = new[] { InstructorArmIK.FindDeep(character, "foot.L"), InstructorArmIK.FindDeep(character, "foot.R") };
            var smr = FindSkis(character);
            var pts = new List<Vector3>[2] { new List<Vector3>(), new List<Vector3>() };
            if (smr != null) Collect(character, smr, feet, pts);
            float span = 0;
            for (int i = 0; i < 2; i++)
            {
                var foot = feet[i];
                if (foot == null || foot.parent == null) continue;
                float side = Mathf.Sign(character.InverseTransformPoint(foot.position).x);
                float splay = Splay(pts[i], out bool measured);
                if (!measured) splay = side * DefaultSplayDeg;   // tips out
                // rotate the ik bone about world up through the ankle, so the ski turns in place
                var ik = foot.parent;
                Quaternion turn = Quaternion.AngleAxis(-splay, character.up);
                Vector3 ankle = foot.position;
                ik.rotation = turn * ik.rotation;
                ik.position += ankle - foot.position;
                // outer edge after the turn
                foreach (var p in pts[i])
                {
                    Vector3 q = Quaternion.AngleAxis(-splay, Vector3.up) * (p - character.InverseTransformPoint(ankle)) + character.InverseTransformPoint(ankle);
                    span = Mathf.Max(span, Mathf.Abs(q.x));
                }
                Log.Info(Area, character.name + " " + foot.name + ": splay " + splay.ToString("F1") + "° " + (measured ? "(measured)" : "(default)") + " straightened");
            }
            if (span > 0.05f) halfSpan = span;
            return halfSpan * scale;
        }

        static SkinnedMeshRenderer FindSkis(Transform character)
        {
            foreach (var r in character.GetComponentsInChildren<SkinnedMeshRenderer>(true))
                if (r.name.StartsWith("skis") && r.sharedMesh != null && r.sharedMesh.isReadable) return r;
            return null;
        }

        /// <summary>Ski vertices (character space, scale 1) mainly driven by each foot bone, low ones only (no boots).</summary>
        static void Collect(Transform character, SkinnedMeshRenderer smr, Transform[] feet, List<Vector3>[] pts)
        {
            var mesh = smr.sharedMesh;
            var w = mesh.boneWeights;
            var v = mesh.vertices;
            var bones = smr.bones;
            if (w.Length != v.Length) return;
            // bind pose: world = bone.localToWorld * bindpose * v; at build time the bones are still at bind
            var bp = mesh.bindposes;
            var used = new HashSet<int>();
            foreach (var t in mesh.GetTriangles(0)) used.Add(t);   // only kept triangles (poles may be removed)
            for (int s = 1; s < mesh.subMeshCount; s++) foreach (var t in mesh.GetTriangles(s)) used.Add(t);
            Matrix4x4 toChar = character.worldToLocalMatrix;
            for (int i = 0; i < v.Length; i++)
            {
                if (!used.Contains(i)) continue;
                int b = w[i].boneIndex0;
                if (b < 0 || b >= bones.Length || b >= bp.Length) continue;
                // the ski hangs on the foot or on its parent ik bone
                int k = feet[0] != null && (bones[b] == feet[0] || bones[b] == feet[0].parent) ? 0 :
                        feet[1] != null && (bones[b] == feet[1] || bones[b] == feet[1].parent) ? 1 : -1;
                if (k < 0) continue;
                Vector3 world = bones[b].localToWorldMatrix.MultiplyPoint3x4(bp[b].MultiplyPoint3x4(v[i]));
                Vector3 c = toChar.MultiplyPoint3x4(world);   // already divided by the character's scale
                if (c.y > 0.14f) continue;                    // ski plank only, not the boot
                pts[k].Add(c);
            }
        }

        /// <summary>Yaw (degrees, + = tip toward +X) of a ski's long axis from forward, by least squares x = a + b·z.</summary>
        static float Splay(List<Vector3> p, out bool ok)
        {
            ok = false;
            if (p.Count < 10) return 0;
            float mz = 0, mx = 0;
            foreach (var q in p) { mz += q.z; mx += q.x; }
            mz /= p.Count; mx /= p.Count;
            float num = 0, den = 0;
            foreach (var q in p) { num += (q.z - mz) * (q.x - mx); den += (q.z - mz) * (q.z - mz); }
            if (den < 1e-4f) return 0;
            float deg = Mathf.Atan(num / den) * Mathf.Rad2Deg;
            if (Mathf.Abs(deg) > 15f) return 0;   // not a ski plank: trust the default
            ok = true;
            return deg;
        }
    }
}
