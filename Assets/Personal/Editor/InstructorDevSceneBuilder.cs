using System.IO;
using SkiSafe;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>
/// Builds "Assets/Personal/Scenes/Dev Instructor.unity" (milestone 1b check scene, NOT in Build Settings):
/// snow floor, light, camera, "Instructor Spot", "Pip Spot", "Target 1..4" around the instructor, and a
/// DevInstructorDemo wired to skier_2 and gear icons. To play it, untick Slope Smart > Play From First Build Scene.
/// Runs once per builder version; rebuild any time: Ski Safe > Rebuild Dev Instructor Scene.
/// </summary>
[InitializeOnLoad]
public static class InstructorDevSceneBuilder
{
    const string ScenePath = "Assets/Personal/Scenes/Dev Instructor.unity";
    const string Ski = "Assets/Imported/Ski - Props for Winter Runner/models/";
    const string LogTag = "DEVINSTRUCTOR_BUILDER ";
    const string Version = "1b-1";
    const string VersionKey = "SkiSafe.DevInstructorScene.Version";

    static InstructorDevSceneBuilder()
    {
        EditorApplication.delayCall += () =>
        {
            if (Application.isBatchMode || EditorApplication.isPlayingOrWillChangePlaymode) return;
            if (!File.Exists(ScenePath) || EditorPrefs.GetString(VersionKey, "") != Version) Build();
        };
    }

    [MenuItem("Ski Safe/Rebuild Dev Instructor Scene")]
    static void RebuildMenu()
    {
        if (File.Exists(ScenePath) && !EditorUtility.DisplayDialog("Rebuild Dev Instructor scene?",
                "This overwrites " + ScenePath + " (manual edits in it are lost).", "Rebuild", "Cancel"))
            return;
        Build();
    }

    public static void Build()
    {
        var prevActive = SceneManager.GetActiveScene();
        Scene scene = default;
        bool ok = false, reopen = false;
        try
        {
            var open = SceneManager.GetSceneByPath(ScenePath);
            if (open.isLoaded)
            {
                if (open.isDirty) throw new System.Exception("Dev Instructor scene has unsaved changes: save or discard them, then use Ski Safe > Rebuild Dev Instructor Scene");
                reopen = true;
                EditorSceneManager.OpenScene("Assets/Personal/Scenes/Main Scene.unity", OpenSceneMode.Single);
                prevActive = SceneManager.GetActiveScene();
            }
            if (File.Exists(ScenePath)) AssetDatabase.DeleteAsset(ScenePath);

            scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Additive);
            SceneManager.SetActiveScene(scene);
            var root = new GameObject("Dev Instructor").transform;

            var floor = GameObject.CreatePrimitive(PrimitiveType.Plane);
            floor.name = "Snow Floor";
            floor.transform.SetParent(root, false);
            floor.transform.localScale = new Vector3(3, 1, 3);
            var snow = AssetDatabase.LoadAssetAtPath<Material>(Ski + "Materials/snow.mat");
            if (snow != null) floor.GetComponent<Renderer>().sharedMaterial = snow;

            var light = new GameObject("Sun", typeof(Light)).GetComponent<Light>();
            light.transform.SetParent(root, false);
            light.type = LightType.Directional;
            light.intensity = 1.2f;
            light.shadows = LightShadows.Soft;
            light.transform.rotation = Quaternion.Euler(45, -30, 0);
            RenderSettings.ambientMode = UnityEngine.Rendering.AmbientMode.Flat;
            RenderSettings.ambientLight = new Color(0.62f, 0.68f, 0.78f);

            var cam = new GameObject("Main Camera", typeof(Camera), typeof(AudioListener)).GetComponent<Camera>();
            cam.tag = "MainCamera";
            cam.transform.SetParent(root, false);
            cam.transform.SetPositionAndRotation(new Vector3(0, 1.9f, -6.2f), Quaternion.Euler(8, 0, 0));
            cam.fieldOfView = 55;
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = new Color(0.62f, 0.8f, 0.95f);

            var spots = new GameObject("Spots").transform;
            spots.SetParent(root, false);
            Spot(spots, "Instructor Spot", new Vector3(0, 0, 0), 180);
            Spot(spots, "Pip Spot", new Vector3(-1.7f, 0, -0.8f), 160);
            // around the instructor: left low, right high, right low, left high (tests both arms and heights)
            Spot(spots, "Target 1", new Vector3(-2.4f, 0.4f, -0.6f), 0);
            Spot(spots, "Target 2", new Vector3(2.3f, 2.6f, 0.4f), 0);
            Spot(spots, "Target 3", new Vector3(2.6f, 0.5f, -1.0f), 0);
            Spot(spots, "Target 4", new Vector3(-2.0f, 2.4f, 0.8f), 0);

            var demo = new GameObject("Dev Instructor Demo").AddComponent<DevInstructorDemo>();
            demo.transform.SetParent(root, false);
            demo.instructorPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(Ski + "prefab/skier_2.prefab");
            Sprite S(string f) => AssetDatabase.LoadAssetAtPath<Sprite>("Assets/Imported/Icons/" + f + ".png");
            demo.iconHelmet = S("helmet");
            demo.iconWoolHat = S("toque");
            demo.iconSunglasses = S("sunglasses");
            demo.iconScarf = S("scarf");
            if (demo.instructorPrefab == null) throw new System.Exception("skier_2.prefab not found");
            EditorUtility.SetDirty(demo);

            EditorSceneManager.SaveScene(scene, ScenePath);
            ok = true;
            Debug.Log(LogTag + "ok: built " + ScenePath + " (not in Build Settings)");
        }
        catch (System.Exception e)
        {
            Debug.LogError(LogTag + "error: " + e);
        }
        finally
        {
            if (prevActive.IsValid() && prevActive.isLoaded) SceneManager.SetActiveScene(prevActive);
            if (scene.IsValid() && scene.isLoaded && SceneManager.sceneCount > 1) EditorSceneManager.CloseScene(scene, true);
            if (ok) EditorPrefs.SetString(VersionKey, Version);
            if (ok && reopen) EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
        }
    }

    static void Spot(Transform parent, string name, Vector3 pos, float yaw)
    {
        var t = new GameObject(name).transform;
        t.SetParent(parent, false);
        t.SetPositionAndRotation(pos, Quaternion.Euler(0, yaw, 0));
    }
}
