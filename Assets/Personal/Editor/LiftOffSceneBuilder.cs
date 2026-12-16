using SkiSafe;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

/// <summary>
/// Builds "Assets/Personal/Scenes/Lift Off.unity" for lesson 4 (getting off the lift): the top station of the same
/// placeholder chairlift (LiftTopPropsBuilder: top terminal + bull wheel, cable, towers down the hill, 30 chairs with
/// safety bars, unload ramp, "raise the bar" and "unload here" signs, operator hut) on a snowy yard with the hill
/// dropping away, the Winter Runner trees, distant peaks, sun, camera and the LiftOffLesson wired to named spots and
/// its sounds (LiftOffSounds paths). Layout: LiftTopGeo. Runs once per Version; rebuild: Ski Safe > Rebuild Lift Off Scene.
/// </summary>
[InitializeOnLoad]
public static class LiftOffSceneBuilder
{
    const string Tag = "LIFT_OFF_BUILDER ";
    const string Version = "4-23";
    const string VersionKey = "SkiSafe.LiftOffScene.Version";
    const string Ski = "Assets/Imported/Ski - Props for Winter Runner/models/";
    static readonly Color Sky = new Color(0.62f, 0.8f, 0.96f);

    static LiftOffSceneBuilder() => BuildScenes.AutoBuild(SceneFlow.LiftOff, VersionKey, Version, () => Build());

    [MenuItem("Ski Safe/Rebuild Lift Off Scene")]
    static void RebuildMenu()
    {
        if (EditorUtility.DisplayDialog("Rebuild Lift Off scene?", "This overwrites " + BuildScenes.PathOf(SceneFlow.LiftOff) + ".", "Rebuild", "Cancel"))
            Build();
    }

    /// <summary>Batchmode: -executeMethod LiftOffSceneBuilder.BatchBuild (rebuilds the string table first, then the scene).</summary>
    public static void BatchBuild()
    {
        SkiSafe.EditorTools.LocTableBuilder.Rebuild();
        if (!Build()) EditorApplication.Exit(1);
    }

    static float Ground(float z) => LiftTopGeo.HillY(z);

    public static bool Build() => BuildScenes.Run(SceneFlow.LiftOff, Tag, VersionKey, Version, root =>
    {
        var snow = AssetDatabase.LoadAssetAtPath<Material>(Ski + "Materials/snow.mat");
        var tree = AssetDatabase.LoadAssetAtPath<GameObject>(Ski + "prefab/tree.prefab");
        if (snow == null) throw new System.Exception("snow.mat not found");

        var path = LiftTopGeo.Path();
        BuildGround(root, snow);
        BuildTrees(root, tree);
        BuildPeaks(root);
        BuildLight(root);

        // front-left of the ramp on the kid's side, looking back up the ramp at the arriving chairs
        Vector3 camPos = new Vector3(-9.5f, 1.3f, -9.5f);
        var camRot = Quaternion.LookRotation(new Vector3(-3.0f, -0.3f, 1.5f) - camPos);
        BuildCamera(root, camPos, camRot);

        var lift = LiftTopPropsBuilder.BuildLift(root, path, 30);
        var signs = LiftTopPropsBuilder.BuildStation(root, path, camPos);

        var spots = LiftPropsBuilder.Group("Spots", root);
        Transform Spot(string name, Vector3 p, Quaternion r)
        {
            var t = new GameObject(name).transform;
            t.SetParent(spots, false);
            t.SetPositionAndRotation(p, r);
            return t;
        }
        // the instructor rides with the kid (spawned here, then seated on the chair); after unloading he moves to this
        // spot: the clear side (the kid's right), out past the kid's clear spot and further on, a good example
        // (LiftTopGeo.CoachSpot); he faces the follow camera of the Clear step with a slight turn to the kid
        Vector3 instr = LiftTopGeo.CoachSpot;
        Vector3 toCam = LiftTopGeo.ClearCamXZ - instr, toKid = LiftTopGeo.ClearSpot - instr; toCam.y = 0; toKid.y = 0;
        Vector3 face = toCam.normalized * 0.75f + toKid.normalized * 0.25f;
        var instructor = Spot("Instructor Spot", instr, Quaternion.LookRotation(face));
        var pip = Spot("Pip Spot", new Vector3(-6.2f, LiftTopGeo.YardY, -7.2f), Quaternion.Euler(0, 205f, 0));
        var cam = Spot("Camera Spot", camPos, camRot);
        Spot("Clear Spot", LiftTopGeo.ClearSpot, Quaternion.identity);       // markers only (the lesson uses LiftTopGeo)
        Spot("Ramp Bottom Spot", LiftTopGeo.BottomSpot, Quaternion.identity);

        var go = new GameObject("Lift Off Lesson");
        go.transform.SetParent(root, false);
        var g = go.AddComponent<LiftOffLesson>();
        g.skierPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(Ski + "prefab/skier_1.prefab");
        g.instructorPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(Ski + "prefab/skier_2.prefab");
        if (g.skierPrefab == null || g.instructorPrefab == null) throw new System.Exception("skier_1/skier_2 prefab not found");
        g.baseMaterial = snow;
        g.lift = lift;
        g.instructorSpot = instructor; g.pipSpot = pip; g.cameraSpot = cam;
        g.raiseBarSign = signs.raiseBar; g.unloadSign = signs.unload;
        g.pipScale = 0.55f; g.skierScale = 1f; g.lessonHFov = 70f;
        AudioClip C(string p)
        {
            var c = AssetDatabase.LoadAssetAtPath<AudioClip>(p);
            if (c == null) Debug.LogWarning(Tag + "sound not found: " + p);
            return c;
        }
        g.windLoopClip = C(LiftOffSounds.Wind); g.popClip = C(LiftOffSounds.Pop); g.wrongClip = C(LiftOffSounds.Wrong);
        g.barClunkClip = C(LiftOffSounds.BarClunk); g.skisTouchClip = C(LiftOffSounds.SkisTouch);
        g.liftLoopClip = C(LiftOffSounds.LiftLoop); g.towerClatterClip = C(LiftOffSounds.TowerClatter); g.swooshClip = C(LiftOffSounds.Swoosh);
        g.glideLoopClip = C(LiftOffSounds.GlideLoop); g.stepClip = C(LiftOffSounds.Step);
        EditorUtility.SetDirty(g);
    });

    static void BuildGround(Transform root, Material snow)
    {
        float y = LiftTopGeo.YardY, edge = LiftTopGeo.DeckEndZ;
        var yard = LiftPropsBuilder.Prim(PrimitiveType.Quad, "Snow Yard", root, new Vector3(0, y, edge - 25f), new Vector3(120f, 50f, 1f), snow, Quaternion.Euler(90, 0, 0), false);
        yard.GetComponent<Renderer>().receiveShadows = true;
        // hill dropping away toward +Z from the deck edge (the quad's normal tilts toward +Z)
        float a = LiftTopGeo.HillDeg * Mathf.Deg2Rad;
        Vector3 down = new Vector3(0, -Mathf.Sin(a), Mathf.Cos(a));
        LiftPropsBuilder.Prim(PrimitiveType.Quad, "Snow Hill", root, new Vector3(0, y, edge) + down * 110f, new Vector3(120f, 220f, 1f), snow,
                              Quaternion.Euler(90f + LiftTopGeo.HillDeg, 0, 0), false);
    }

    static void BuildTrees(Transform root, GameObject tree)
    {
        if (tree == null) { Debug.LogWarning(Tag + "tree.prefab not found: no trees"); return; }
        var parent = LiftPropsBuilder.Group("Trees", root);
        var rng = new System.Random(4);
        float R(float a, float b) => a + (float)rng.NextDouble() * (b - a);
        for (float z = -30f; z < 130f; z += R(2.2f, 3.8f))
            foreach (float side in new[] { -1f, 1f })
                for (int k = 0; k < 3; k++)
                {
                    // keep the lift lines, the ramp, the clear area and the hut clear
                    float x = side < 0 ? -11f - k * 3.4f - R(0, 2f) : 6.5f + k * 3.4f + R(0, 2f);
                    float zz = z + R(-1f, 1f);
                    var t = (GameObject)PrefabUtility.InstantiatePrefab(tree, parent);
                    t.transform.SetPositionAndRotation(new Vector3(x, Ground(zz) - 0.05f, zz), Quaternion.Euler(0, R(0, 360), 0));
                    t.transform.localScale = Vector3.one * R(1.5f, 2.7f) * (1 + k * 0.2f);
                    foreach (var c in t.GetComponentsInChildren<Collider>()) Object.DestroyImmediate(c);
                }
    }

    static void BuildPeaks(Transform root)
    {
        var rock = LiftPropsBuilder.Mat("Falling Peak", new Color(0.72f, 0.8f, 0.9f), 0.1f);
        var cap = LiftPropsBuilder.Mat("Falling Peak Cap", new Color(0.97f, 0.98f, 1f), 0.1f);
        var parent = LiftPropsBuilder.Group("Mountains", root);
        var rng = new System.Random(8);
        for (int i = 0; i < 9; i++)
        {
            float x = -260 + i * 65 + (float)rng.NextDouble() * 30f;
            float h = 70f + (float)rng.NextDouble() * 70f;
            float w = 110f + (float)rng.NextDouble() * 60f;
            float z = 170f + (float)rng.NextDouble() * 40f;
            var p = LiftPropsBuilder.Prim(PrimitiveType.Sphere, "Peak", parent, new Vector3(x, -20f + h * 0.1f, z), new Vector3(w, h, w * 0.7f), rock, null, false);
            LiftPropsBuilder.Prim(PrimitiveType.Sphere, "Cap", p.transform, new Vector3(0, 0.36f, 0), new Vector3(0.62f, 0.4f, 0.62f), cap, null, false);
        }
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
