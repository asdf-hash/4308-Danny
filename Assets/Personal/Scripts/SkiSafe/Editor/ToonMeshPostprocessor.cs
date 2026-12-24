using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEngine;

namespace SkiSafe.EditorTools
{
    /// <summary>
    /// The skier and ski models have hard-edged (split) normals, so a normal-extruded outline tears at every edge. On
    /// import, the average ("smooth") normal of each welded position is written into the mesh's tangent channel (which
    /// skins with the mesh); outlined toon materials use it (<c>_SmoothTangent</c> = 1). Shading keeps the model's own normals.
    /// </summary>
    public class ToonMeshPostprocessor : AssetPostprocessor
    {
        public static bool Wants(string path)
        {
            string p = path.Replace('\\', '/');
            if (p.StartsWith(KidModelImport.Folder) && !p.Contains("@")) return true;
            return p.Contains("Ski - Props for Winter Runner/models/") && (p.EndsWith("/skier_1.fbx") || p.EndsWith("/skier_2.fbx") || p.EndsWith("/ski.fbx"));
        }

        public override uint GetVersion() => 2;

        const string StampPath = "Library/SkiSafeToonImport.txt";
        const string Stamp = "import-4";
        /// <summary>Re-imports the models this postprocessor handles once per <see cref="Stamp"/> (a postprocessor change alone may not).</summary>
        public static void ReimportOnce()
        {
            if (System.IO.File.Exists(StampPath) && System.IO.File.ReadAllText(StampPath) == Stamp) return;
            var paths = AssetDatabase.GetAllAssetPaths().Where(p => p.EndsWith(".fbx", System.StringComparison.OrdinalIgnoreCase) && Wants(p)).ToArray();
            try
            {
                AssetDatabase.StartAssetEditing();
                foreach (var p in paths) AssetDatabase.ImportAsset(p, ImportAssetOptions.ForceUpdate);
            }
            finally { AssetDatabase.StopAssetEditing(); }
            System.IO.File.WriteAllText(StampPath, Stamp);
            Debug.Log("[SkiSafe] toon: re-imported " + paths.Length + " models");
        }

        void OnPostprocessModel(GameObject g)
        {
            if (!Wants(assetPath)) return;
            int n = 0;
            foreach (var smr in g.GetComponentsInChildren<SkinnedMeshRenderer>(true)) if (smr.sharedMesh != null) { SmoothTangents(smr.sharedMesh); n++; }
            foreach (var mf in g.GetComponentsInChildren<MeshFilter>(true)) if (mf.sharedMesh != null) { SmoothTangents(mf.sharedMesh); n++; }
            Debug.Log("[SkiSafe] toon: smooth outline normals baked into " + n + " meshes of " + assetPath);
        }

        /// <summary>Writes the position-welded average normal of every vertex into <c>mesh.tangents</c> (xyz; w = 1).</summary>
        public static void SmoothTangents(Mesh mesh)
        {
            var v = mesh.vertices;
            var nrm = mesh.normals;
            if (nrm == null || nrm.Length != v.Length) return;
            var sum = new Dictionary<Vector3Int, Vector3>();
            Vector3Int Key(Vector3 p) => new Vector3Int(Mathf.RoundToInt(p.x * 2000f), Mathf.RoundToInt(p.y * 2000f), Mathf.RoundToInt(p.z * 2000f));
            for (int i = 0; i < v.Length; i++)
            {
                var k = Key(v[i]);
                sum[k] = sum.TryGetValue(k, out var s) ? s + nrm[i] : nrm[i];
            }
            var t = new Vector4[v.Length];
            for (int i = 0; i < v.Length; i++)
            {
                var s = sum[Key(v[i])].normalized;
                t[i] = new Vector4(s.x, s.y, s.z, 1f);
            }
            mesh.tangents = t;
        }
    }
}
