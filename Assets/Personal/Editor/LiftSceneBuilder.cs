using SkiSafe;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

/// <summary>
/// Builds "Assets/Personal/Scenes/Lift.unity" for lesson 3 (getting on the lift): a flat snowy loading area with a
/// hill rising behind it, a placeholder chairlift (LiftPropsBuilder: terminal + bull wheel, cable, towers, 30 chairs
/// with safety bars, load / wait lines and signs, operator hut), the Winter Runner trees, distant peaks, sun, camera
/// and the LiftOnLesson wired to named spots and its sounds (LiftSounds paths). Kid and instructor start side by side
/// behind the blue wait line beside the lane (Kid Start Spot / Instructor Spot, facing the lane, ski tips at the line,
/// out of the chairs' path) and slide onto the red load line (kid at the right seat, LiftChairGeo.KidSeatX), framed
/// by the Wait Camera Spot until then. Runs once per Version; rebuild: Ski Safe > Rebuild Lift Scene.
/// </summary>
[InitializeOnLoad]
public static class LiftSceneBuilder
{
    const string Tag = "LIFT_BUILDER ";
    const string Version = "3-15";
    const string VersionKey = "SkiSafe.LiftScene.Version";
    const string Ski = "Assets/Imported/Ski - Props for Winter Runner/models/";

    const float HillStartZ = 6f, HillDeg = 12f;
    // waiting behind the blue wait line (LiftPropsBuilder.WaitLineX, right of the lane), facing the lane (yaw −90):
    // ski tips stop just outside the line (skis reach SkiTip × scale ahead of the boots, skier_1 mesh), the kid nearer
    // the red line, the instructor on the kid's left (−Z) with LiftChairGeo.StandGap between the facing ski edges
    const float SkiTip = 1.44f, TipGap = 0.11f;
    const float KidWaitZ = -0.9f;
    static readonly Color Sky = new Color(0.62f, 0.8f, 0.96f);

    static LiftSceneBuilder() => BuildScenes.AutoBuild(SceneFlow.Lift, VersionKey, Version, () => Build());

    [MenuItem("Ski Safe/Rebuild Lift Scene")]
    static void RebuildMenu()
    {
        if (EditorUtility.DisplayDialog("Rebuild Lift scene?", "This overwrites " + BuildScenes.PathOf(SceneFlow.Lift) + ".", "Rebuild", "Cancel"))
            Build();
    }

    static float Ground(float z) => z <= HillStartZ ? 0f : (z - HillStartZ) * Mathf.Tan(HillDeg * Mathf.Deg2Rad);

    public static bool Build() => BuildScenes.Run(SceneFlow.Lift, Tag, VersionKey, Version, root =>
    {
        var snow = AssetDatabase.LoadAssetAtPath<Material>(Ski + "Materials/snow.mat");
        var tree = AssetDatabase.LoadAssetAtPath<GameObject>(Ski + "prefab/tree.prefab");
        if (snow == null) throw new System.Exception("snow.mat not found");

        var path = new LiftPath();   // defaults: up line x 0, down line x −3.2, wheel z −9, cable 3.2 m, climbs 18° from z 4
        BuildGround(root, snow);
        BuildTrees(root, tree);
        BuildPeaks(root);
        BuildLight(root);

        Vector3 kid = new Vector3(path.upX + LiftChairGeo.KidSeatX, 0, 0);
        // front-right of the kid, looking back past them down the line (the chair comes from behind)
        Vector3 camPos = new Vector3(3.4f, 1.55f, 3.4f);
        var camRot = Quaternion.LookRotation(new Vector3(-0.3f, 0.8f, -0.8f) - camPos);
        Vector3 lookPos = new Vector3(1.7f, 1.4f, 2.6f);
        var lookRot = Quaternion.LookRotation(new Vector3(-0.4f, 1.3f, -7f) - lookPos);
        BuildCamera(root, camPos, camRot);

        var lift = LiftPropsBuilder.BuildLift(root, path, Ground, 30);
        LiftPropsBuilder.BuildLoadingArea(root, path, camPos);

        var spots = LiftPropsBuilder.Group("Spots", root);
        Transform Spot(string name, Vector3 p, Quaternion r)
        {
            var t = new GameObject(name).transform;
            t.SetParent(spots, false);
            t.SetPositionAndRotation(p, r);
            return t;
        }
        var kidSpot = Spot("Kid Spot", kid, Quaternion.identity);   // on the load line, facing up the lift
        var faceLane = Quaternion.Euler(0, -90f, 0);
        float tipX = path.upX + LiftPropsBuilder.WaitLineX + TipGap;
        var kidStart = Spot("Kid Start Spot", new Vector3(tipX + SkiTip, 0, KidWaitZ), faceLane);
        // instructor: on the kid's left (−Z while facing the lane) with a StandGap between the facing ski edges; on the
        // red line it stands at LiftChairGeo.InstructorStandX (the lesson re-measures the skis), then slides onto the
        // left seat (x = −KidSeatX) when they sit
        float half = SkiStance.DefaultHalfSpan, coachHalf = SkiStance.DefaultHalfSpan * Instructor.AdultScale;
        Vector3 instr = new Vector3(tipX + SkiTip * Instructor.AdultScale, 0, KidWaitZ - half - LiftChairGeo.StandGap - coachHalf);
        var instructor = Spot("Instructor Spot", instr, faceLane);
        // Pip in front of the loading area, facing away from the lift so the title / results shot shows it behind
        var pip = Spot("Pip Spot", new Vector3(2.2f, 0, 2.2f), Quaternion.Euler(0, 20f, 0));
        var cam = Spot("Camera Spot", camPos, camRot);
        var look = Spot("Look Back Camera Spot", lookPos, lookRot);
        // while waiting beside the lane: a little back, up and turned right of the main shot, framing the waiting pair,
        // the red line and the chair passing (checked by pinhole projection: 16:9 … 9:19.5 portrait)
        Vector3 waitPos = new Vector3(3.2f, 2.2f, 4.5f);
        var wait = Spot("Wait Camera Spot", waitPos, Quaternion.LookRotation(new Vector3(1.6f, 0.7f, -1.25f) - waitPos));

        var go = new GameObject("Lift On Lesson");
        go.transform.SetParent(root, false);
        var g = go.AddComponent<LiftOnLesson>();
        g.skierPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(Ski + "prefab/skier_1.prefab");
        g.instructorPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(Ski + "prefab/skier_2.prefab");
        if (g.skierPrefab == null || g.instructorPrefab == null) throw new System.Exception("skier_1/skier_2 prefab not found");
        g.baseMaterial = snow;
        g.lift = lift;
        var loadLine = root.Find("Loading Area/Load Line");
        if (loadLine == null) throw new System.Exception("Load Line not found under Loading Area");
        g.kidSpot = kidSpot; g.kidStartSpot = kidStart; g.loadLine = loadLine; g.instructorSpot = instructor; g.pipSpot = pip; g.cameraSpot = cam; g.waitCameraSpot = wait; g.lookBackCameraSpot = look;
        g.pipScale = 0.55f; g.skierScale = 1f; g.lessonHFov = 70f;
        AudioClip C(string p)
        {
            var c = AssetDatabase.LoadAssetAtPath<AudioClip>(p);
            if (c == null) Debug.LogWarning(Tag + "sound not found: " + p);
            return c;
        }
        g.windLoopClip = C(LiftSounds.Wind); g.popClip = C(LiftSounds.Pop); g.wrongClip = C(LiftSounds.Wrong);
        g.chairBumpClip = C(LiftSounds.ChairBump); g.barClunkClip = C(LiftSounds.BarClunk); g.swooshClip = C(LiftSounds.Swoosh);
        g.motorLoopClip = C(LiftSounds.MotorLoop); g.sheaveClip = C(LiftSounds.Sheave);
        EditorUtility.SetDirty(g);
    });

    static void BuildGround(Transform root, Material snow)
    {
        var flat = LiftPropsBuilder.Prim(PrimitiveType.Quad, "Snow Loading Area", root, new Vector3(0, 0, -12f), new Vector3(120f, 44f, 1f), snow, Quaternion.Euler(90, 0, 0), false);
        flat.GetComponent<Renderer>().receiveShadows = true;
        // hill rising toward +Z from HillStartZ (the quad's normal tilts back toward −Z)
        Vector3 up = new Vector3(0, Mathf.Sin(HillDeg * Mathf.Deg2Rad), Mathf.Cos(HillDeg * Mathf.Deg2Rad));
        LiftPropsBuilder.Prim(PrimitiveType.Quad, "Snow Hill", root, new Vector3(0, 0, HillStartZ) + up * 110f, new Vector3(120f, 220f, 1f), snow,
                              Quaternion.Euler(90f - HillDeg, 0, 0), false);
    }

    static void BuildTrees(Transform root, GameObject tree)
    {
        if (tree == null) { Debug.LogWarning(Tag + "tree.prefab not found: no trees"); return; }
        var parent = LiftPropsBuilder.Group("Trees", root);
        var rng = new System.Random(3);
        float R(float a, float b) => a + (float)rng.NextDouble() * (b - a);
        for (float z = -30f; z < 130f; z += R(2.2f, 3.8f))
            foreach (float side in new[] { -1f, 1f })
                for (int k = 0; k < 3; k++)
                {
                    // keep the lift line (x −4.5 … 1.5) and the hut corner clear
                    float x = side < 0 ? -7f - k * 3.4f - R(0, 2f) : 6.5f + k * 3.4f + R(0, 2f);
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
        var rng = new System.Random(7);
        for (int i = 0; i < 9; i++)
        {
            float x = -260 + i * 65 + (float)rng.NextDouble() * 30f;
            float h = 70f + (float)rng.NextDouble() * 70f;
            float w = 110f + (float)rng.NextDouble() * 60f;
            float z = 170f + (float)rng.NextDouble() * 40f;
            var p = LiftPropsBuilder.Prim(PrimitiveType.Sphere, "Peak", parent, new Vector3(x, Ground(z) * 0.6f + h * 0.1f, z), new Vector3(w, h, w * 0.7f), rock, null, false);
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
