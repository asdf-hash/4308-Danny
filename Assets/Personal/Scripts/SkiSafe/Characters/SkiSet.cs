using System.Collections.Generic;
using UnityEngine;

namespace SkiSafe
{
    /// <summary>
    /// Shows or hides each of a Winter Runner skier's skis on its own (a ski coming off in a fall). Both skis are one
    /// skinned mesh ("skis_*"), each ski skinned mainly to its foot bone (foot.X / ik.X), so the left / right ski
    /// triangles are told apart by the dominant bone of their vertices and copies of the mesh are made without
    /// them (the FBX is Read/Write). Attach after <see cref="SkiPoles.Remove"/> (it starts from the current mesh).
    /// Hidden triangles are gone, their vertices still deform with the foot (checks skip triangle-less vertices).
    /// </summary>
    public class SkiSet : MonoBehaviour
    {
        const string Area = "skiset";

        SkinnedMeshRenderer smr;
        Mesh both;
        readonly Mesh[] variants = new Mesh[4];   // index = (left on ? 1 : 0) | (right on ? 2 : 0)
        int[] side;                               // per vertex: -1 left ski, +1 right ski, 0 neither
        public bool LeftOn { get; private set; } = true;
        public bool RightOn { get; private set; } = true;

        public static SkiSet Attach(Transform character)
        {
            var s = character.GetComponent<SkiSet>() ?? character.gameObject.AddComponent<SkiSet>();
            foreach (var r in character.GetComponentsInChildren<SkinnedMeshRenderer>(true))
                if (r.name.StartsWith("skis") && r.sharedMesh != null) { s.smr = r; break; }
            if (s.smr == null || !s.smr.sharedMesh.isReadable) { Log.Warn(Area, "no readable skis mesh under " + character.name); s.smr = null; return s; }
            s.both = s.smr.sharedMesh;
            s.variants[3] = s.both;
            var bones = s.smr.bones;
            var w = s.both.boneWeights;
            s.side = new int[w.Length];
            int l = 0, rr = 0;
            for (int v = 0; v < w.Length; v++)
            {
                int b = w[v].boneIndex0;
                string n = b >= 0 && b < bones.Length && bones[b] != null ? bones[b].name : "";
                bool foot = n.StartsWith("foot") || n.StartsWith("ik");
                s.side[v] = !foot ? 0 : n.EndsWith(".L") ? -1 : n.EndsWith(".R") ? 1 : 0;
                if (s.side[v] < 0) l++; else if (s.side[v] > 0) rr++;
            }
            Log.Info(Area, character.name + ": ski vertices left " + l + ", right " + rr);
            return s;
        }

        /// <summary>
        /// One ski on its own, as worn (mesh and materials), for a loose ski lying in the world: its origin is where the
        /// worn ski's binding point is (±<see cref="FallSkiPlace.OnFoot"/>), in the character's units. Null if unreadable.
        /// </summary>
        public Mesh Loose(bool right, out Material[] materials)
        {
            materials = null;
            if (smr == null) return null;
            materials = smr.sharedMaterials;
            var m = Make(!right, right);
            var at = FallSkiPlace.OnFoot(right).offset;
            var v = m.vertices;
            for (int i = 0; i < v.Length; i++) v[i] -= at;
            var keep = new List<int>[m.subMeshCount];
            // drop the other foot's (now unused) vertices so the bounds are this ski's alone
            var map = new int[v.Length];
            var pos = new List<Vector3>(); var nrm = new List<Vector3>(); var tan = new List<Vector4>();
            var n = m.normals; var t = m.tangents;
            for (int i = 0; i < v.Length; i++)
            {
                if (side[i] == (right ? -1 : 1)) continue;
                map[i] = pos.Count;
                pos.Add(v[i]); nrm.Add(n[i]); if (t.Length == v.Length) tan.Add(t[i]);
            }
            for (int s = 0; s < keep.Length; s++)
            {
                keep[s] = new List<int>();
                foreach (int i in m.GetTriangles(s)) keep[s].Add(map[i]);
            }
            var loose = new Mesh { name = both.name + (right ? " loose R" : " loose L") };
            loose.SetVertices(pos); loose.SetNormals(nrm); if (tan.Count == pos.Count) loose.SetTangents(tan);
            loose.subMeshCount = keep.Length;
            for (int s = 0; s < keep.Length; s++) loose.SetTriangles(keep[s], s);
            Destroy(m);
            return loose;
        }

        /// <summary>Which skis are on the feet.</summary>
        public void Show(bool left, bool right)
        {
            LeftOn = left; RightOn = right;
            if (smr == null) return;
            int k = (left ? 1 : 0) | (right ? 2 : 0);
            if (variants[k] == null) variants[k] = Make(left, right);
            smr.sharedMesh = variants[k];
            smr.enabled = left || right;
        }

        public bool IsOn(bool rightFoot) => rightFoot ? RightOn : LeftOn;

        Mesh Make(bool left, bool right)
        {
            var m = Instantiate(both);
            m.name = both.name + (left ? "" : " -L") + (right ? "" : " -R");
            for (int s = 0; s < both.subMeshCount; s++)
            {
                var tris = both.GetTriangles(s);
                var keep = new List<int>(tris.Length);
                for (int i = 0; i < tris.Length; i += 3)
                {
                    int sd = side[tris[i]] != 0 ? side[tris[i]] : side[tris[i + 1]] != 0 ? side[tris[i + 1]] : side[tris[i + 2]];
                    if ((sd < 0 && !left) || (sd > 0 && !right)) continue;
                    keep.Add(tris[i]); keep.Add(tris[i + 1]); keep.Add(tris[i + 2]);
                }
                m.SetTriangles(keep, s);
            }
            return m;
        }

        void OnDestroy()
        {
            for (int i = 0; i < 3; i++) if (variants[i] != null) Destroy(variants[i]);
        }
    }
}
