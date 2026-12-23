using System.Collections.Generic;
using System.IO;
using System.Linq;
using SkiSafe;
using SkiSafe.EditorTools;
using SlopeSmart;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;

/// <summary>
/// Bakes lightmaps and light probes for the lesson scenes (Boot and Map hold no scenery). The sun and the lodge lamps stay
/// Mixed (Shadowmask): their light is live, so the cel steps look the same, but the shadows of still scenery are baked
/// (shadow mask on lightmapped scenery, probe occlusion on everything else) and only moving things draw into the live
/// shadow map. Bounce light and the darkening in corners and under trees come from the bake too.
/// Lightmapped = still scenery on the plain toon shader; pines, wheel support = block light but are lit by probes;
/// chairs, bars, wheel and cable are left out. Only ContributeGI is set: static batching would break the shader's box mapping.
/// Runs after every scene build (a rebuilt scene loses its bake). Needs a GPU: skipped with -nographics.
/// Menu: Ski Safe > Bake Lightmaps. Batch: -executeMethod LightBaker.Batch (env SKISAFE_BAKE="Lift,Lift Off" = only these).
/// </summary>
[InitializeOnLoad]
public static class LightBaker
{
    const string Tag = "LIGHT_BAKER ";
    const string SettingsDir = "Assets/Personal/Settings";
    const string ProbesName = "Light Probes";

    public static readonly string[] Scenes = { SceneFlow.GearUp, SceneFlow.Falling, SceneFlow.Lift, SceneFlow.LiftOff };

    /// <summary>Lodge: share of the flat ambient added on top of the bake (none of it gets through the walls).</summary>
    const float IndoorFill = 0.72f;
    /// <summary>Outdoors: share of the lightmap replaced by the flat ambient, so the snow under pines stays blue, not black.</summary>
    const float OutdoorFill = 0.55f;
    /// <summary>Lightmap pixels across a snow plane; <see cref="SnowMesh"/> gives most of them to <see cref="Play"/>.</summary>
    const float SnowPixels = 1000f;
    const float SnowFocus = 8f;         // play area : far snow, pixels per metre
    const string SnowDir = "Assets/Personal/Generated/Snow";
    /// <summary>Where the camera gets close to the snow (x, z).</summary>
    static readonly Rect Play = Rect.MinMaxRect(-14f, -18f, 14f, 30f);
    const float FurnitureScale = 0.5f;

    static LightBaker()
    {
        // the bake's shader globals live on the scene's ToonLook: push them when a scene opens in the editor
        EditorSceneManager.sceneOpened += (s, m) => PushGlobals();
        EditorApplication.delayCall += PushGlobals;
    }

    static void PushGlobals()
    {
        if (!EditorApplication.isPlayingOrWillChangePlaymode) ToonLook.ApplyBake(Object.FindAnyObjectByType<ToonLook>());
    }

    [MenuItem("Ski Safe/Bake Lightmaps")]
    public static void BakeAll()
    {
        bool ok = true;
        foreach (var s in Scenes) ok &= Bake(s);
        Debug.Log(Tag + (ok ? "ok" : "error") + ": all lesson scenes");
    }

    public static void Batch()
    {
        bool ok = true;
        foreach (var s in (System.Environment.GetEnvironmentVariable("SKISAFE_BAKE")?.Split(',') ?? Scenes)) ok &= Bake(s);
        if (Application.isBatchMode) EditorApplication.Exit(ok ? 0 : 1);
    }

    /// <summary>Bakes one saved scene on its own, saves it and puts the open scenes back. False = nothing baked (logged).</summary>
    public static bool Bake(string sceneName)
    {
        if (!Scenes.Contains(sceneName)) return true;
        if (SystemInfo.graphicsDeviceType == GraphicsDeviceType.Null)
        {
            Debug.LogWarning(Tag + "skipped " + sceneName + ": no GPU (-nographics); run Ski Safe > Bake Lightmaps in the editor");
            return false;
        }
        for (int i = 0; i < SceneManager.sceneCount; i++)
            if (SceneManager.GetSceneAt(i).isDirty && !string.IsNullOrEmpty(SceneManager.GetSceneAt(i).path))
            {
                Debug.LogWarning(Tag + "skipped " + sceneName + ": " + SceneManager.GetSceneAt(i).name + " has unsaved changes; save, then Ski Safe > Bake Lightmaps");
                return false;
            }
        var setup = EditorSceneManager.GetSceneManagerSetup();
        try
        {
            var t0 = EditorApplication.timeSinceStartup;
            var scene = EditorSceneManager.OpenScene(BuildScenes.PathOf(sceneName), OpenSceneMode.Single);
            bool indoor = sceneName == SceneFlow.GearUp;
            Prepare(scene, indoor);
            Lightmapping.lightingSettings = Settings(indoor);
            EditorSceneManager.SaveScene(scene);
            if (!Lightmapping.Bake()) throw new System.Exception("Lightmapping.Bake failed");
            if (indoor) AddFillToProbes();
            EditorSceneManager.SaveScene(scene);
            AssetDatabase.SaveAssets();
            Debug.Log(Tag + "ok: " + sceneName + ", " + LightmapSettings.lightmaps.Length + " lightmaps (" +
                      string.Join(", ", LightmapSettings.lightmaps.Select(l => l.lightmapColor.width + "x" + l.lightmapColor.height)) + "), " +
                      (LightmapSettings.lightProbes != null ? LightmapSettings.lightProbes.count : 0) + " probes, shadow masks " + LightmapSettings.lightmaps.Count(l => l.shadowMask != null) + ", sun channel " +
                      string.Join("/", scene.GetRootGameObjects().SelectMany(r => r.GetComponentsInChildren<Light>()).Select(l => l.name + ":" + l.bakingOutput.occlusionMaskChannel).Distinct()) + ", " +
                      (EditorApplication.timeSinceStartup - t0).ToString("0") + " s");
            return true;
        }
        catch (System.Exception e)
        {
            Debug.LogError(Tag + "error: " + sceneName + ": " + e);
            return false;
        }
        finally
        {
            if (setup.Any(s => s.isLoaded && !string.IsNullOrEmpty(s.path))) EditorSceneManager.RestoreSceneManagerSetup(setup);
        }
    }

    static void Prepare(Scene scene, bool indoor)
    {
        var roots = scene.GetRootGameObjects();
        var look = roots.Select(r => r.GetComponentInChildren<ToonLook>(true)).First(l => l != null);
        foreach (var l in roots.SelectMany(r => r.GetComponentsInChildren<Light>(true)))
            l.lightmapBakeType = l.GetComponentInParent<Fireplace>(true) != null ? LightmapBakeType.Realtime : LightmapBakeType.Mixed;   // the fire flickers

        var solid = new List<Bounds>();
        foreach (var r in roots.SelectMany(x => x.GetComponentsInChildren<MeshRenderer>(true)))
        {
            var role = RoleOf(r);
            GameObjectUtility.SetStaticEditorFlags(r.gameObject, role == Role.None ? 0 : StaticEditorFlags.ContributeGI);
            if (role == Role.None) continue;
            r.receiveGI = role == Role.Lightmap ? ReceiveGI.Lightmaps : ReceiveGI.LightProbes;
            bool snow = r.name.StartsWith("Snow");
            if (snow && IsPlane(r)) SnowMesh(scene.name, r);
            var size = r.transform.lossyScale;
            r.scaleInLightmap = snow && IsPlane(r) ? SnowPixels / (Mathf.Sqrt(size.x * size.y) * Resolution(indoor)) : r.name.StartsWith("Gear Rack") ? 1.5f : PrefabUtility.IsPartOfPrefabInstance(r) ? FurnitureScale : 1f;
            if (!snow) solid.Add(r.bounds);
            EditorUtility.SetDirty(r);
        }
        PlaceProbes(look.transform.parent, roots, indoor, solid);

        look.baked = true;
        look.bakedAmbient = ToonLook.AmbientAverage();
        look.ambientFill = indoor ? IndoorFill : OutdoorFill;
        EditorUtility.SetDirty(look);
        ToonLook.ApplyBake(look);
    }

    static float Resolution(bool indoor) => indoor ? 32f : 16f;

    static bool IsPlane(MeshRenderer r) { var m = r.GetComponent<MeshFilter>().sharedMesh; return m.name == "Quad" || m.name.StartsWith("Snow Plane"); }

    /// <summary>
    /// The same unit plane as Unity's Quad, cut along the edges of the play area, with lightmap UVs that give that part
    /// <see cref="SnowFocus"/> times the pixels per metre: sharp baked shadows where the camera is, few pixels far away.
    /// </summary>
    static void SnowMesh(string scene, MeshRenderer r)
    {
        var t = r.transform;
        (float[] cuts, float[] share) Axis(int axis)
        {
            float lo = float.MaxValue, hi = float.MinValue;
            var n = t.forward; var c = t.position;
            foreach (float x in new[] { Play.xMin, Play.xMax })
                foreach (float z in new[] { Play.yMin, Play.yMax })
                {
                    float y = c.y - (n.x * (x - c.x) + n.z * (z - c.z)) / n.y;      // on the plane
                    float v = Mathf.Clamp(t.InverseTransformPoint(new Vector3(x, y, z))[axis], -0.5f, 0.5f);
                    lo = Mathf.Min(lo, v); hi = Mathf.Max(hi, v);
                }
            var cuts = new[] { -0.5f, lo, hi, 0.5f }.Distinct().ToArray();
            var share = new float[cuts.Length];     // running share of the lightmap at each cut
            for (int i = 1; i < cuts.Length; i++)
                share[i] = share[i - 1] + (cuts[i] - cuts[i - 1]) * (cuts[i] <= lo || cuts[i - 1] >= hi ? 1f : SnowFocus);
            return (cuts, share.Select(v => v / share[share.Length - 1]).ToArray());
        }
        var (xs, us) = Axis(0);
        var (ys, vs) = Axis(1);
        var pos = new List<Vector3>(); var uv = new List<Vector2>(); var uv2 = new List<Vector2>(); var tri = new List<int>();
        for (int j = 0; j < ys.Length; j++)
            for (int i = 0; i < xs.Length; i++)
            {
                pos.Add(new Vector3(xs[i], ys[j], 0)); uv.Add(new Vector2(xs[i] + 0.5f, ys[j] + 0.5f)); uv2.Add(new Vector2(us[i], vs[j]));
                if (i == 0 || j == 0) continue;
                int d = j * xs.Length + i, c = d - 1, b = d - xs.Length, a = b - 1;
                tri.AddRange(new[] { a, c, b, b, c, d });      // faces -Z, like Quad
            }
        if (!AssetDatabase.IsValidFolder(SnowDir)) AssetDatabase.CreateFolder("Assets/Personal/Generated", "Snow");
        string path = SnowDir + "/" + scene + " " + r.name + ".asset";
        var m = AssetDatabase.LoadAssetAtPath<Mesh>(path);
        bool isNew = m == null;
        if (isNew) m = new Mesh();
        m.Clear();
        m.name = "Snow Plane " + scene + " " + r.name;
        m.SetVertices(pos); m.SetUVs(0, uv); m.SetUVs(1, uv2); m.SetTriangles(tri, 0);
        m.SetNormals(Enumerable.Repeat(Vector3.back, pos.Count).ToList());
        m.SetTangents(Enumerable.Repeat(new Vector4(1, 0, 0, -1), pos.Count).ToList());
        m.RecalculateBounds();
        if (isNew) AssetDatabase.CreateAsset(m, path); else EditorUtility.SetDirty(m);
        AssetDatabase.SaveAssets();
        r.GetComponent<MeshFilter>().sharedMesh = AssetDatabase.LoadAssetAtPath<Mesh>(path);
    }

    enum Role { None, Blocker, Lightmap }

    static Role RoleOf(MeshRenderer r)
    {
        var mesh = r.TryGetComponent(out MeshFilter f) ? f.sharedMesh : null;
        if (mesh == null || r.sharedMaterial == null || !ToonMaterials.IsToon(r.sharedMaterial)) return Role.None;   // signs' text
        for (var t = r.transform; t != null; t = t.parent)
            if (t.name == "Chairs" || t.name == "Bull Wheel" || t.name == "Cable") return Role.None;                 // moves, or a thin line
        var lod = r.GetComponentInParent<LODGroup>(true);
        if (lod != null) return lod.GetLODs()[0].renderers.Contains(r) ? Role.Blocker : Role.None;
        bool hasUv = mesh.HasVertexAttribute(VertexAttribute.TexCoord1) || mesh.name == "Quad";                      // Quad: its plain UVs do
        return hasUv && r.sharedMaterial.shader.name == ToonMaterials.ShaderName ? Role.Lightmap : Role.Blocker;
    }

    /// <summary>A grid of probes where the characters, chairs and nearest pines are, three heights above the snow or floor.</summary>
    static void PlaceProbes(Transform parent, GameObject[] roots, bool indoor, List<Bounds> solid)
    {
        var old = parent.Find(ProbesName);
        if (old != null) Object.DestroyImmediate(old.gameObject);
        var snow = roots.SelectMany(r => r.GetComponentsInChildren<MeshRenderer>(true)).Where(r => r.name.StartsWith("Snow")).ToArray();
        var area = indoor ? new Rect(-6.4f, -6.4f, 12.8f, 12.8f) : new Rect(-14f, -24f, 28f, 84f);
        float step = indoor ? 1.6f : 4f;
        var heights = indoor ? new[] { 0.25f, 1.2f, 2.6f } : new[] { 0.4f, 2f, 6f };
        if (indoor)
        {
            var floor = roots.SelectMany(r => r.GetComponentsInChildren<MeshRenderer>(true)).First(r => r.name == "Tile Floor").bounds;
            area = Rect.MinMaxRect(floor.min.x + 0.5f, floor.min.z + 0.5f, floor.max.x - 0.5f, floor.max.z - 0.5f);
        }
        var at = new List<Vector3>();
        for (float x = area.xMin; x <= area.xMax + 0.01f; x += step)
            for (float z = area.yMin; z <= area.yMax + 0.01f; z += step)
                foreach (float h in heights)
                {
                    var p = new Vector3(x, (indoor ? 0f : GroundY(snow, x, z)) + h, z);
                    if (!solid.Any(b => b.Contains(p))) at.Add(p);   // a probe inside a tree or the ramp would be black
                }
        var group = new GameObject(ProbesName, typeof(LightProbeGroup)).GetComponent<LightProbeGroup>();
        group.transform.SetParent(parent, false);
        group.probePositions = at.Select(p => group.transform.InverseTransformPoint(p)).ToArray();
    }

    /// <summary>Height of the highest snow plane (a rotated Quad) at x, z.</summary>
    static float GroundY(MeshRenderer[] snow, float x, float z)
    {
        float y = float.NegativeInfinity;
        foreach (var s in snow)
        {
            var n = s.transform.forward;
            if (Mathf.Abs(n.y) < 0.1f) continue;
            var c = s.transform.position;
            float h = c.y - (n.x * (x - c.x) + n.z * (z - c.z)) / n.y;
            var q = s.transform.InverseTransformPoint(new Vector3(x, h, z));
            if (Mathf.Abs(q.x) <= 0.5f && Mathf.Abs(q.y) <= 0.5f) y = Mathf.Max(y, h);
        }
        return float.IsNegativeInfinity(y) ? 0f : y;
    }

    /// <summary>The same fill for everything lit by probes (characters, Pip): added into the baked probes.</summary>
    static void AddFillToProbes()
    {
        var lp = LightmapSettings.lightProbes;
        if (lp == null) return;
        var probes = lp.bakedProbes;
        var fill = new SphericalHarmonicsL2();
        float third = IndoorFill / 3f;
        // trilight as SH: equal parts of the average, and the up/down difference as a directional term
        Color sky = RenderSettings.ambientSkyColor.linear, mid = RenderSettings.ambientEquatorColor.linear, low = RenderSettings.ambientGroundColor.linear;
        fill.AddAmbientLight((sky + mid + low) * third);
        for (int c = 0; c < 3; c++) fill[c, 1] += (sky[c] - low[c]) * 0.5f * IndoorFill;
        for (int i = 0; i < probes.Length; i++) probes[i] += fill;
        lp.bakedProbes = probes;
        EditorUtility.SetDirty(lp);
    }

    static LightingSettings Settings(bool indoor)
    {
        string path = SettingsDir + "/Bake " + (indoor ? "Indoor" : "Outdoor") + ".lighting";
        var s = AssetDatabase.LoadAssetAtPath<LightingSettings>(path);
        if (s == null) { s = new LightingSettings(); AssetDatabase.CreateAsset(s, path); }
        s.bakedGI = true;
        s.realtimeGI = false;
        s.mixedBakeMode = MixedLightingMode.Shadowmask;
        s.directionalityMode = LightmapsMode.NonDirectional;
        s.lightmapper = LightingSettings.Lightmapper.ProgressiveGPU;
        s.lightmapResolution = Resolution(indoor);
        s.lightmapPadding = 2;
        s.lightmapMaxSize = 2048;
        s.lightmapCompression = LightmapCompression.NormalQuality;
        s.directSampleCount = 64;
        s.indirectSampleCount = 256;
        s.environmentSampleCount = 128;
        s.maxBounces = 3;
        s.ao = false;   // ambient light is already blocked by the scenery
        EditorUtility.SetDirty(s);
        return s;
    }
}
