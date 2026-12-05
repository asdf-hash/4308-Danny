using SkiSafe;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

/// <summary>
/// Builds "Assets/Personal/Scenes/Falling.unity" for lesson 2: a gentle practice slope (SlopeGeo: 10°, trail
/// x = ±5 m) in the parked Slope Smart look (snow.mat, the Winter Runner trees, sky colour and fog, distant peaks),
/// orange trail markers along the edges, sun, camera and the FallingLesson wired to named spots and its sounds
/// (FallSounds paths).
/// Runs once per Version; rebuild: Ski Safe > Rebuild Falling Scene.
/// </summary>
[InitializeOnLoad]
public static class FallingSceneBuilder
{
    const string Tag = "FALLING_BUILDER ";
    const string Version = "2-2";
    const string VersionKey = "SkiSafe.FallingScene.Version";
    const string Ski = "Assets/Imported/Ski - Props for Winter Runner/models/";
    const string MatDir = "Assets/Personal/Materials";

    static readonly Color Sky = new Color(0.62f, 0.8f, 0.96f);

    static FallingSceneBuilder() => BuildScenes.AutoBuild(SceneFlow.Falling, VersionKey, Version, () => Build());

    [MenuItem("Ski Safe/Rebuild Falling Scene")]
    static void RebuildMenu()
    {
        if (EditorUtility.DisplayDialog("Rebuild Falling scene?", "This overwrites " + BuildScenes.PathOf(SceneFlow.Falling) + ".", "Rebuild", "Cancel"))
            Build();
    }

    public static bool Build() => BuildScenes.Run(SceneFlow.Falling, Tag, VersionKey, Version, root =>
    {
        var snow = AssetDatabase.LoadAssetAtPath<Material>(Ski + "Materials/snow.mat");
        var tree = AssetDatabase.LoadAssetAtPath<GameObject>(Ski + "prefab/tree.prefab");
        if (snow == null) throw new System.Exception("snow.mat not found");

        BuildSlope(root, snow);
        BuildTrees(root, tree);
        BuildMarkers(root, MakeMat("Falling Marker", new Color(1f, 0.5f, 0.12f)));
        BuildPeaks(root, MakeMat("Falling Peak", new Color(0.72f, 0.8f, 0.9f)), MakeMat("Falling Peak Cap", new Color(0.97f, 0.98f, 1f)));
        BuildLight(root);

        // camera downhill and a little right of the trail centre, looking up at the fall spot
        Vector3 camPos = SlopeGeo.On(0.6f, -5.2f) + Vector3.up * 2.5f;
        Vector3 look = SlopeGeo.On(0.2f, 2.6f) + Vector3.up * 0.55f;
        var camRot = Quaternion.LookRotation(look - camPos);
        BuildCamera(root, camPos, camRot);

        var spots = new GameObject("Spots").transform;
        spots.SetParent(root, false);
        Transform Spot(string name, Vector3 p, Quaternion r)
        {
            var t = new GameObject(name).transform;
            t.SetParent(spots, false);
            t.SetPositionAndRotation(p, r);
            return t;
        }
        Quaternion Facing(Vector3 from) { Vector3 d = camPos - from; d.y = 0; return Quaternion.LookRotation(d); }
        var kidStart = Spot("Kid Start Spot", SlopeGeo.On(-1f, 9f), SlopeGeo.Stand(SlopeGeo.DownhillYaw));
        var kidStop = Spot("Kid Stop Spot", SlopeGeo.On(-1f, 3.5f), SlopeGeo.Stand(SlopeGeo.DownhillYaw));
        var side = Spot("Trail Side Spot", SlopeGeo.On(SlopeGeo.TrailHalfWidth - 0.9f, 3.5f), Quaternion.identity);
        // instructor: left of the kid, a step downhill, facing the camera (on the slope like a ski stance)
        Vector3 instr = SlopeGeo.On(-3.1f, 2.6f);
        var instructor = Spot("Instructor Spot", instr, SlopeGeo.Stand(Facing(instr).eulerAngles.y));
        Vector3 pip = SlopeGeo.On(0.4f, -1.6f);
        var pipSpot = Spot("Pip Spot", pip, Facing(pip));
        var camSpot = Spot("Camera Spot", camPos, camRot);

        var go = new GameObject("Falling Lesson");
        go.transform.SetParent(root, false);
        var g = go.AddComponent<FallingLesson>();
        g.skierPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(Ski + "prefab/skier_1.prefab");
        g.instructorPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(Ski + "prefab/skier_2.prefab");
        if (g.skierPrefab == null || g.instructorPrefab == null) throw new System.Exception("skier_1/skier_2 prefab not found");
        g.baseMaterial = snow;
        g.kidStartSpot = kidStart; g.kidStopSpot = kidStop; g.trailSideSpot = side;
        g.instructorSpot = instructor; g.pipSpot = pipSpot; g.cameraSpot = camSpot;
        g.pipScale = 0.55f; g.skierScale = 1f; g.lessonHFov = 75f;
        AudioClip C(string path)
        {
            var c = AssetDatabase.LoadAssetAtPath<AudioClip>(path);
            if (c == null) Debug.LogWarning(Tag + "sound not found: " + path);
            return c;
        }
        g.glideSwooshClip = C(FallSounds.GlideSwoosh); g.glideLoopClip = C(FallSounds.GlideLoop);
        g.snowThumpClip = C(FallSounds.SnowThump); g.skisClickClip = C(FallSounds.SkisClick);
        g.snowCrunchClip = C(FallSounds.SnowCrunch); g.snowStepClip = C(FallSounds.SnowStep);
        g.windLoopClip = C(FallSounds.WindLoop); g.popClip = C(FallSounds.Pop); g.wrongClip = C(FallSounds.Wrong);
        EditorUtility.SetDirty(g);
    });

    static void BuildSlope(Transform root, Material snow)
    {
        var g = GameObject.CreatePrimitive(PrimitiveType.Quad);
        g.name = "Snow Slope";
        Object.DestroyImmediate(g.GetComponent<Collider>());
        g.transform.SetParent(root, false);
        g.transform.SetPositionAndRotation(SlopeGeo.On(0, 20f), SlopeGeo.SurfaceRotation);
        g.transform.localScale = new Vector3(90f, 140f, 1f);
        var r = g.GetComponent<Renderer>();
        r.sharedMaterial = snow;
        r.shadowCastingMode = ShadowCastingMode.Off;
        r.receiveShadows = true;
    }

    static void BuildTrees(Transform root, GameObject tree)
    {
        if (tree == null) { Debug.LogWarning(Tag + "tree.prefab not found: no trees"); return; }
        var parent = new GameObject("Trees").transform;
        parent.SetParent(root, false);
        var rng = new System.Random(2);
        float R(float a, float b) => a + (float)rng.NextDouble() * (b - a);
        for (float z = -10f; z < 45f; z += R(1.8f, 3.2f))
            foreach (float sideSign in new[] { -1f, 1f })
            {
                int rows = 3;
                for (int k = 0; k < rows; k++)
                {
                    float x = sideSign * (SlopeGeo.TrailHalfWidth + 2f + k * 3.2f + R(0, 1.8f));
                    float zz = z + R(-1f, 1f);
                    var t = (GameObject)PrefabUtility.InstantiatePrefab(tree, parent);
                    t.transform.SetPositionAndRotation(SlopeGeo.On(x, zz) + Vector3.down * 0.05f, Quaternion.Euler(0, R(0, 360), 0));
                    t.transform.localScale = Vector3.one * R(1.5f, 2.7f) * (1 + k * 0.2f);
                    foreach (var c in t.GetComponentsInChildren<Collider>()) Object.DestroyImmediate(c);
                }
            }
    }

    /// <summary>Orange poles along both trail edges: "the side of the trail" is easy to see.</summary>
    static void BuildMarkers(Transform root, Material orange)
    {
        var parent = new GameObject("Trail Markers").transform;
        parent.SetParent(root, false);
        for (float z = -6f; z < 30f; z += 4f)
            foreach (float s in new[] { -1f, 1f })
            {
                var p = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
                p.name = "Marker";
                Object.DestroyImmediate(p.GetComponent<Collider>());
                p.transform.SetParent(parent, false);
                p.transform.position = SlopeGeo.On(s * (SlopeGeo.TrailHalfWidth + 0.5f), z) + Vector3.up * 0.6f;
                p.transform.localScale = new Vector3(0.07f, 0.6f, 0.07f);
                p.GetComponent<Renderer>().sharedMaterial = orange;
            }
    }

    static void BuildPeaks(Transform root, Material rock, Material cap)
    {
        var parent = new GameObject("Mountains").transform;
        parent.SetParent(root, false);
        var rng = new System.Random(7);
        for (int i = 0; i < 9; i++)
        {
            float x = -260 + i * 65 + (float)rng.NextDouble() * 30f;
            float h = 70f + (float)rng.NextDouble() * 70f;
            float w = 110f + (float)rng.NextDouble() * 60f;
            var p = Prim(PrimitiveType.Sphere, "Peak", parent, new Vector3(x, SlopeGeo.Height(160f) + h * 0.1f, 160f + (float)rng.NextDouble() * 40f), new Vector3(w, h, w * 0.7f), rock);
            Prim(PrimitiveType.Sphere, "Cap", p.transform, new Vector3(0, 0.36f, 0), new Vector3(0.62f, 0.4f, 0.62f), cap);
        }
    }

    static GameObject Prim(PrimitiveType t, string name, Transform parent, Vector3 pos, Vector3 scale, Material m)
    {
        var go = GameObject.CreatePrimitive(t);
        go.name = name;
        Object.DestroyImmediate(go.GetComponent<Collider>());
        go.transform.SetParent(parent, false);
        go.transform.localPosition = pos;
        go.transform.localScale = scale;
        var r = go.GetComponent<Renderer>();
        r.sharedMaterial = m;
        r.shadowCastingMode = ShadowCastingMode.Off;
        return go;
    }

    static Material MakeMat(string name, Color c)
    {
        if (!AssetDatabase.IsValidFolder(MatDir)) AssetDatabase.CreateFolder("Assets/Personal", "Materials");
        string path = MatDir + "/" + name + ".mat";
        var m = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (m == null) { m = new Material(Shader.Find("Universal Render Pipeline/Lit")); AssetDatabase.CreateAsset(m, path); }
        m.SetColor("_BaseColor", c);
        m.SetFloat("_Smoothness", 0.1f);
        m.SetFloat("_Metallic", 0f);
        EditorUtility.SetDirty(m);
        return m;
    }

    static void BuildLight(Transform root)
    {
        var light = new GameObject("Sun", typeof(Light)).GetComponent<Light>();
        light.transform.SetParent(root, false);
        light.type = LightType.Directional;
        light.intensity = 1.15f;
        light.shadows = LightShadows.Soft;
        light.transform.rotation = Quaternion.Euler(42, -30, 0);
        RenderSettings.ambientMode = AmbientMode.Flat;
        RenderSettings.ambientLight = new Color(0.62f, 0.68f, 0.78f);
        RenderSettings.fog = true;
        RenderSettings.fogMode = FogMode.Linear;
        RenderSettings.fogColor = new Color(0.78f, 0.88f, 0.98f);
        RenderSettings.fogStartDistance = 60f;
        RenderSettings.fogEndDistance = 260f;
    }

    static void BuildCamera(Transform root, Vector3 pos, Quaternion rot)
    {
        var cam = new GameObject("Main Camera", typeof(Camera), typeof(AudioListener)).GetComponent<Camera>();
        cam.tag = "MainCamera";
        cam.transform.SetParent(root, false);
        cam.transform.SetPositionAndRotation(pos, rot);
        cam.clearFlags = CameraClearFlags.SolidColor;
        cam.backgroundColor = Sky;
        cam.nearClipPlane = 0.1f;
        cam.farClipPlane = 300f;
        cam.fieldOfView = 55f;
        cam.GetUniversalAdditionalCameraData().renderPostProcessing = true;
        var profile = AssetDatabase.LoadAssetAtPath<VolumeProfile>("Assets/Personal/Settings/SampleSceneProfile.asset");
        if (profile != null)
        {
            var vol = new GameObject("Global Volume", typeof(Volume)).GetComponent<Volume>();
            vol.transform.SetParent(root, false);
            vol.isGlobal = true;
            vol.sharedProfile = profile;
        }
    }
}
