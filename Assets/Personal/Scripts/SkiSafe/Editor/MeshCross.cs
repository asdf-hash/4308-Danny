using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace SkiSafe.EditorTools
{
    /// <summary>
    /// Counts triangle edges of a character's drawn mesh that pass through something solid: the chair they ride (every
    /// drawn part of it) and, for forearms and hands, the own torso, legs and head. The numbers say where to look and
    /// whether a change helped; contact that belongs there (hips in the cushion, mitts round the bar) counts too.
    /// </summary>
    public class MeshCross
    {
        const int Layer = 31;
        readonly string who;
        readonly Transform root;
        readonly GameObject holder;
        readonly List<Part> parts = new List<Part>();
        readonly Dictionary<string, (MeshCollider col, Mesh mesh)> own = new Dictionary<string, (MeshCollider, Mesh)>();
        /// <summary>Counts parts whose renderer is switched off too (the pose sheet draws baked copies).</summary>
        public bool hiddenToo;
        readonly Dictionary<MeshFilter, MeshCollider> chairParts = new Dictionary<MeshFilter, MeshCollider>();
        Transform chair;

        class Part { public SkinnedMeshRenderer smr; public Mesh baked = new Mesh(); public string[] region; public int[] tris; public Vector3[] world; }

        public MeshCross(string who, Transform root)
        {
            this.who = who; this.root = root;
            holder = new GameObject("Mesh Cross " + who);
            foreach (var smr in root.GetComponentsInChildren<SkinnedMeshRenderer>(true))
            {
                if (smr.sharedMesh == null || smr.name.StartsWith("Face") || smr.name.StartsWith("skis")) continue;
                var w = smr.sharedMesh.boneWeights;
                var names = smr.bones.Select(b => b != null ? Region(b.name) : "").ToArray();
                parts.Add(new Part { smr = smr, tris = smr.sharedMesh.triangles, region = w.Select(x => names[x.boneIndex0]).ToArray() });
            }
        }

        static string Region(string bone)
        {
            if (bone.StartsWith("fingers")) return "hand" + bone[bone.Length - 1];
            string s = bone.EndsWith("L") || bone.Contains(".L") ? "L" : "R";
            if (bone.StartsWith("hand_2")) return "forearm" + s;
            if (bone.StartsWith("hand")) return "upperarm" + s;
            if (bone.StartsWith("leg")) return "thigh" + s;
            if (bone.StartsWith("shin")) return "shin" + s;
            if (bone.StartsWith("foot") || bone.StartsWith("ik")) return "boot" + s;
            if (bone.StartsWith("head") || bone.StartsWith("mouth")) return "head";
            return "torso";
        }

        MeshCollider Collider(string name)
        {
            var go = new GameObject(name) { layer = Layer };
            go.transform.SetParent(holder.transform, false);
            return go.AddComponent<MeshCollider>();
        }

        public string Report()
        {
            foreach (var p in parts)
            {
                p.world = null;
                if (!p.smr.enabled && !hiddenToo || !p.smr.gameObject.activeInHierarchy) continue;
                p.smr.BakeMesh(p.baked, true);
                var m = p.smr.transform.localToWorldMatrix;
                p.world = p.baked.vertices;
                for (int i = 0; i < p.world.Length; i++) p.world[i] = m.MultiplyPoint3x4(p.world[i]);
            }
            foreach (var g in new[] { "torso", "thighL", "thighR", "head" }) Solid(g);
            Chair();
            Physics.SyncTransforms();
            var found = new Dictionary<string, (int n, Vector3 sum)>();
            bool back = Physics.queriesHitBackfaces;
            Physics.queriesHitBackfaces = true;
            var hits = new RaycastHit[16];
            foreach (var p in parts)
            {
                if (p.world == null) continue;
                for (int t = 0; t < p.tris.Length; t += 3)
                    for (int e = 0; e < 3; e++)
                    {
                        int i = p.tris[t + e], j = p.tris[t + (e + 1) % 3];
                        Vector3 a = p.world[i], d = p.world[j] - a;
                        float len = d.magnitude;
                        if (len < 1e-5f) continue;
                        string r = p.region[i];
                        bool limb = (r.StartsWith("hand") || r.StartsWith("forearm")) && p.region[j] == r;
                        int n = Physics.RaycastNonAlloc(a, d / len, hits, len, 1 << Layer);
                        for (int h = 0; h < n; h++)
                        {
                            var c = hits[h].collider;
                            if (!c.transform.IsChildOf(holder.transform)) continue;
                            bool self = c.name.StartsWith("own ");
                            if (self && !limb) continue;
                            string key = r + ">" + c.name;
                            found.TryGetValue(key, out var v);
                            found[key] = (v.n + 1, v.sum + root.InverseTransformPoint(hits[h].point));
                        }
                    }
            }
            Physics.queriesHitBackfaces = back;
            return string.Concat(found.Where(f => f.Value.n > 3).OrderByDescending(f => f.Value.n)
                .Select(f => " " + who + "." + f.Key + "=" + f.Value.n + (f.Value.sum / f.Value.n).ToString("F2")));
        }

        void Solid(string region)
        {
            var v = new List<Vector3>(); var t = new List<int>();
            foreach (var p in parts)
            {
                if (p.world == null) continue;
                int first = v.Count;
                v.AddRange(p.world);
                for (int i = 0; i < p.tris.Length; i += 3)
                    if (p.region[p.tris[i]] == region && p.region[p.tris[i + 1]] == region && p.region[p.tris[i + 2]] == region)
                        for (int k = 0; k < 3; k++) t.Add(first + p.tris[i + k]);
            }
            if (region == "head")   // the helmet and goggles
                foreach (var mf in root.GetComponentsInChildren<MeshFilter>())
                {
                    if (!mf.sharedMesh.isReadable || mf.GetComponentInParent<SkinnedMeshRenderer>() != null || !mf.name.ToLower().Contains("helmet") && !mf.transform.parent.name.ToLower().Contains("helmet")) continue;
                    int first = v.Count;
                    foreach (var q in mf.sharedMesh.vertices) v.Add(mf.transform.TransformPoint(q));
                    foreach (int i in mf.sharedMesh.triangles) t.Add(first + i);
                }
            if (!own.TryGetValue(region, out var solid)) own[region] = solid = (Collider("own " + region), new Mesh { indexFormat = UnityEngine.Rendering.IndexFormat.UInt32 });
            var (col, mesh) = solid;
            col.sharedMesh = null;
            mesh.Clear();
            if (t.Count == 0) return;
            mesh.SetVertices(v); mesh.SetTriangles(t, 0);
            col.sharedMesh = mesh;
        }

        /// <summary>Colliders for the chair being ridden (or the nearest one), moved to where its parts are now.</summary>
        void Chair()
        {
            var lift = Object.FindAnyObjectByType<LiftChairs>();
            if (lift == null) return;
            Transform near = null; float best = 4f;
            foreach (var c in lift.chairs)
            {
                float d = Vector3.Distance(c.position + Vector3.up * LiftChairGeo.SeatTopY, root.position);
                if (d < best) { best = d; near = c; }
            }
            if (near != chair)
            {
                foreach (var c in chairParts.Values) Object.DestroyImmediate(c.gameObject);
                chairParts.Clear();
                chair = near;
                if (chair != null)
                    foreach (var mf in chair.GetComponentsInChildren<MeshFilter>())
                    {
                        if (mf.sharedMesh == null || mf.transform.IsChildOf(root) || mf.GetComponentInParent<Animator>() != null || mf.GetComponentInParent<SkierPoseRig>() != null) continue;
                        var col = Collider("chair " + mf.name);
                        col.sharedMesh = mf.sharedMesh;
                        chairParts[mf] = col;
                    }
            }
            foreach (var kv in chairParts)
            {
                if (kv.Key == null) continue;
                kv.Value.transform.SetPositionAndRotation(kv.Key.transform.position, kv.Key.transform.rotation);
                kv.Value.transform.localScale = kv.Key.transform.lossyScale;
            }
        }

        public void Dispose() { if (holder != null) Object.DestroyImmediate(holder); }
    }
}
