using System.IO;
using SkiSafe.EditorTools;
using UnityEditor;
using UnityEngine;

/// <summary>
/// The game's pines, modelled after the trees in the main menu picture: five prefabs (Generated/Trees, 3 LODs each,
/// one shared toon material "tree_pine") made from Models/Trees/Pine_*.fbx, which Tools/trees/make_trees.py writes.
/// The scene builders plant them with <see cref="Plant"/>.
/// </summary>
public static class PineTrees
{
    /// <summary>Bump after changing the prefabs' setup or adding a model.</summary>
    const string Version = "pine-1";
    const string VersionKey = "SkiSafe.PineTrees.Version";
    public const string ModelDir = "Assets/Personal/Models/Trees";
    public const string OutDir = "Assets/Personal/Generated/Trees";
    const string MatPath = "Assets/Personal/Materials/tree_pine.mat";

    /// <summary>Model names, and how often each is planted (out of the sum).</summary>
    public static readonly string[] Names = { "Classic", "Tall", "Sapling", "Snowy", "Green" };
    static readonly int[] Weights = { 3, 3, 2, 2, 3 };
    /// <summary>Smallest share of the screen height for LOD 0, 1, 2 (the last is never culled).</summary>
    static readonly float[] LodHeights = { 0.35f, 0.12f, 0f };

    public static string PrefabPath(string name) => OutDir + "/Pine " + name + ".prefab";

    [MenuItem("Ski Safe/Rebuild Pine Trees")]
    public static void Rebuild()
    {
        var mat = Material();
        Directory.CreateDirectory(OutDir);
        foreach (var n in Names) BuildPrefab(n, mat);
        EditorPrefs.SetString(VersionKey, Version);
        Debug.Log("[SkiSafe] trees: " + Names.Length + " pine prefabs built");
    }

    /// <summary>The five prefabs, built first if missing or out of date.</summary>
    public static GameObject[] Load()
    {
        if (EditorPrefs.GetString(VersionKey, "") != Version || !System.Array.TrueForAll(Names, n => File.Exists(PrefabPath(n)))) Rebuild();
        return System.Array.ConvertAll(Names, n => AssetDatabase.LoadAssetAtPath<GameObject>(PrefabPath(n)));
    }

    /// <summary>
    /// Plants a pine picked by <paramref name="pick"/> (its own random stream, so positions don't depend on the models).
    /// Its branches stay at |x| ≥ <paramref name="clearX"/>: a wide tree is moved outward.
    /// </summary>
    public static GameObject Plant(GameObject[] pines, System.Random pick, Transform parent, float x, float z,
                                   System.Func<float, float, Vector3> ground, float yaw, float scale, float clearX)
    {
        int sum = 0;
        foreach (int w in Weights) sum += w;
        int roll = pick.Next(sum), i = 0;
        while (roll >= Weights[i]) roll -= Weights[i++];
        var size = pines[i].GetComponentInChildren<MeshFilter>().sharedMesh.bounds.extents;
        float reach = Mathf.Max(size.x, size.z) * scale;
        x = Mathf.Sign(x) * Mathf.Max(Mathf.Abs(x), clearX + reach);
        var t = (GameObject)PrefabUtility.InstantiatePrefab(pines[i], parent);
        t.transform.SetPositionAndRotation(ground(x, z) + Vector3.down * 0.05f, Quaternion.Euler(0, yaw, 0));
        t.transform.localScale = Vector3.one * scale;
        return t;
    }

    static Material Material()
    {
        var shader = AssetDatabase.LoadAssetAtPath<Shader>(ToonLookAssets.WorldShader);
        var tex = AssetDatabase.LoadAssetAtPath<Texture2D>(ModelDir + "/tree_pine.png");
        if (shader == null || tex == null) throw new System.Exception("pine trees: toon shader or tree_pine.png not found");
        var m = AssetDatabase.LoadAssetAtPath<Material>(MatPath);
        if (m == null) { m = new Material(shader); AssetDatabase.CreateAsset(m, MatPath); }
        m.shader = shader;
        m.enableInstancing = true;
        m.SetTexture("_BaseMap", tex);
        m.SetColor("_BaseColor", Color.white);
        m.SetFloat("_MapMode", (float)WorldTextures.Map.MeshUv);
        EditorUtility.SetDirty(m);
        return m;   // gradient etc.: ToonConvert (role Tree, by name)
    }

    static void BuildPrefab(string name, Material mat)
    {
        string fbx = ModelDir + "/Pine_" + name + ".fbx";
        var root = new GameObject("Pine " + name);
        try
        {
            var lods = new LOD[LodHeights.Length];
            for (int i = 0; i < lods.Length; i++)
            {
                string meshName = name + "_LOD" + i;
                Mesh mesh = null;
                foreach (var a in AssetDatabase.LoadAllAssetsAtPath(fbx)) if (a is Mesh m && m.name == meshName) mesh = m;
                if (mesh == null) throw new System.Exception("pine trees: mesh " + meshName + " not found in " + fbx);
                var go = new GameObject("LOD" + i, typeof(MeshFilter), typeof(MeshRenderer));
                go.transform.SetParent(root.transform, false);
                go.GetComponent<MeshFilter>().sharedMesh = mesh;
                var r = go.GetComponent<MeshRenderer>();
                r.sharedMaterial = mat;
                lods[i] = new LOD(LodHeights[i], new Renderer[] { r });
            }
            var group = root.AddComponent<LODGroup>();
            group.SetLODs(lods);
            group.RecalculateBounds();
            PrefabUtility.SaveAsPrefabAsset(root, PrefabPath(name));
        }
        finally { Object.DestroyImmediate(root); }
    }
}

/// <summary>Import settings of the pine models (plain static meshes, normals from the file) and their gradient strip.</summary>
public class PineTreeImporter : AssetPostprocessor
{
    void OnPreprocessModel()
    {
        if (!assetPath.StartsWith(PineTrees.ModelDir + "/")) return;
        var m = (ModelImporter)assetImporter;
        m.materialImportMode = ModelImporterMaterialImportMode.None;
        m.animationType = ModelImporterAnimationType.None;
        m.importAnimation = m.importCameras = m.importLights = m.importBlendShapes = false;
        m.importNormals = ModelImporterNormals.Import;
        m.importTangents = ModelImporterTangents.None;
        m.isReadable = false;
    }

    void OnPreprocessTexture()
    {
        if (!assetPath.StartsWith(PineTrees.ModelDir + "/")) return;
        var t = (TextureImporter)assetImporter;
        t.sRGBTexture = true;
        t.mipmapEnabled = false;   // 32 x 128 gradient strip: mips would mix the columns
        t.wrapMode = TextureWrapMode.Clamp;
        t.filterMode = FilterMode.Bilinear;
        t.textureCompression = TextureImporterCompression.Uncompressed;
    }
}
