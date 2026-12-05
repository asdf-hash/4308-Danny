using System.Collections.Generic;
using UnityEngine;

namespace SkiSafe
{
    /// <summary>
    /// Removes the poles from a skier model while keeping the skis. In the Winter Runner models skis and poles are
    /// one skinned mesh ("skis_*"); the poles are skinned to the arm bones (H.X / hand.X / hand_2.X / fingers.X)
    /// and the skis to the feet, so triangles whose vertices are mainly driven by an arm bone are dropped from a
    /// copy of the mesh (the FBX is Read/Write enabled).
    /// </summary>
    public static class SkiPoles
    {
        const string Area = "skipoles";

        static bool ArmBone(string n) => n.StartsWith("hand") || n.StartsWith("fingers") || n.StartsWith("H.");

        /// <summary>Returns the number of triangles removed (0 = nothing found, logged).</summary>
        public static int Remove(Transform character)
        {
            int removed = 0;
            foreach (var smr in character.GetComponentsInChildren<SkinnedMeshRenderer>(true))
            {
                if (!smr.name.StartsWith("skis") || smr.sharedMesh == null) continue;
                var src = smr.sharedMesh;
                if (!src.isReadable) { Log.Warn(Area, src.name + " is not readable: poles stay"); continue; }
                var bones = smr.bones;
                var weights = src.boneWeights;
                if (weights.Length != src.vertexCount) continue;
                var arm = new bool[weights.Length];
                for (int v = 0; v < weights.Length; v++)
                {
                    int b = weights[v].boneIndex0;   // highest weight first
                    arm[v] = b >= 0 && b < bones.Length && bones[b] != null && ArmBone(bones[b].name);
                }
                var mesh = Object.Instantiate(src);
                mesh.name = src.name + " (no poles)";
                int total = 0, cut = 0;
                for (int s = 0; s < src.subMeshCount; s++)
                {
                    var tris = src.GetTriangles(s);
                    var keep = new List<int>(tris.Length);
                    for (int i = 0; i < tris.Length; i += 3)
                    {
                        total++;
                        if (arm[tris[i]] || arm[tris[i + 1]] || arm[tris[i + 2]]) { cut++; continue; }
                        keep.Add(tris[i]); keep.Add(tris[i + 1]); keep.Add(tris[i + 2]);
                    }
                    mesh.SetTriangles(keep, s);
                }
                smr.sharedMesh = mesh;
                removed += cut;
                Log.Info(Area, smr.name + ": removed " + cut + " of " + total + " triangles (arm-driven = poles)");
            }
            if (removed == 0) Log.Warn(Area, "no pole triangles found under " + character.name);
            return removed;
        }
    }
}
