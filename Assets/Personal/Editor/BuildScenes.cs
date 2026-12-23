using System;
using System.IO;
using System.Linq;
using SkiSafe;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>
/// Build Settings order (SceneFlow.BuildOrder: Boot, Map, Gear Up, Falling, Lift, Lift Off, enabled, first) and a shared run helper for the
/// small scene builders (Boot, Map): steps out of the scene if it is open (refuses with unsaved edits), builds it in a
/// new additive scene, saves, fixes the build order, logs "ok:"/"error:" with the builder's tag.
/// </summary>
public static class BuildScenes
{
    public const string Dir = "Assets/Personal/Scenes/";
    public static string PathOf(string scene) => Dir + scene + ".unity";

    /// <summary>Puts the game's scenes first, in flow order and enabled; other scenes (Main Scene) stay listed but off.</summary>
    public static void Ensure()
    {
        var list = EditorBuildSettings.scenes.ToList();
        var ordered = SceneFlow.BuildOrder.Select(PathOf).Where(File.Exists).ToList();
        list.RemoveAll(s => ordered.Contains(s.path));
        foreach (var s in list) s.enabled = false;
        var result = ordered.Select(p => new EditorBuildSettingsScene(p, true)).Concat(list).ToArray();
        if (!result.Select(s => s.path + s.enabled).SequenceEqual(EditorBuildSettings.scenes.Select(s => s.path + s.enabled)))
        {
            EditorBuildSettings.scenes = result;
            Debug.Log("BUILD_SCENES ok: " + string.Join(", ", result.Select(s => Path.GetFileNameWithoutExtension(s.path) + (s.enabled ? "" : " (off)"))));
        }
    }

    /// <summary>Runs a scene build with the shared safety steps. Returns true on success.</summary>
    public static bool Run(string sceneName, string tag, string versionKey, string version, Action<Transform> build)
    {
        string path = PathOf(sceneName);
        var prevActive = SceneManager.GetActiveScene();
        Scene scene = default;
        bool ok = false, reopen = false;
        try
        {
            var open = SceneManager.GetSceneByPath(path);
            if (open.isLoaded)
            {
                if (open.isDirty) throw new Exception(sceneName + " scene has unsaved changes: save or discard them, then rebuild from the Ski Safe menu");
                reopen = true;
                var other = SceneFlow.BuildOrder.Select(PathOf).FirstOrDefault(p => p != path && File.Exists(p));
                if (other == null) throw new Exception("no other scene to step out to");
                EditorSceneManager.OpenScene(other, OpenSceneMode.Single);
                prevActive = SceneManager.GetActiveScene();
            }
            scene = NewBuildScene();
            if (File.Exists(path)) AssetDatabase.DeleteAsset(path);   // only once the new scene exists
            var sceneRoot = new GameObject(sceneName).transform;
            build(sceneRoot);
            WorldLook.Restyle(sceneName, sceneRoot);
            EditorSceneManager.SaveScene(scene, path);
            ok = true;
            Debug.Log(tag + "ok: built " + path);
        }
        catch (Exception e)
        {
            Debug.LogError(tag + "error: " + e);
        }
        finally
        {
            if (prevActive.IsValid() && prevActive.isLoaded) SceneManager.SetActiveScene(prevActive);
            if (scene.IsValid() && scene.isLoaded && SceneManager.sceneCount > 1) EditorSceneManager.CloseScene(scene, true);
            if (ok) { EditorPrefs.SetString(versionKey, WorldLook.Stamp(version)); Ensure(); LightBaker.Bake(sceneName); }
            if (ok && reopen) EditorSceneManager.OpenScene(path, OpenSceneMode.Single);
        }
        return ok;
    }

    /// <summary>Rebuilds Boot, Map, Gear Up, Falling, Lift and Lift Off (also for batchmode: -executeMethod BuildScenes.RebuildAll).</summary>
    [MenuItem("Ski Safe/Rebuild All Game Scenes")]
    public static void RebuildAll()
    {
        bool ok = BootSceneBuilder.Build() & MapSceneBuilder.Build();
        GearUpSceneBuilder.Build();
        ok &= FallingSceneBuilder.Build();
        ok &= LiftSceneBuilder.Build();
        ok &= LiftOffSceneBuilder.Build();
        Ensure();
        Debug.Log("BUILD_SCENES " + (ok ? "ok" : "error") + ": rebuilt all game scenes");
    }

    /// <summary>
    /// New empty scene to build into: additive next to the open one, or single when the open scene is untitled
    /// (batchmode starts in an unsaved untitled scene, which blocks additive scenes).
    /// </summary>
    public static Scene NewBuildScene()
    {
        bool untitled = string.IsNullOrEmpty(SceneManager.GetActiveScene().path);
        var s = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, untitled ? NewSceneMode.Single : NewSceneMode.Additive);
        SceneManager.SetActiveScene(s);
        return s;
    }

    /// <summary>Plain sky camera with a soft light (Boot and Map are UI scenes with a 3D Pip).</summary>
    public static Camera SkyCamera(Transform root, Color sky)
    {
        var cam = new GameObject("Main Camera", typeof(Camera), typeof(AudioListener)).GetComponent<Camera>();
        cam.tag = "MainCamera";
        cam.transform.SetParent(root, false);
        cam.transform.SetPositionAndRotation(new Vector3(0, 1.2f, -7f), Quaternion.identity);
        cam.fieldOfView = 60;
        cam.clearFlags = CameraClearFlags.SolidColor;
        cam.backgroundColor = sky;
        var light = new GameObject("Sun", typeof(Light)).GetComponent<Light>();
        light.transform.SetParent(root, false);
        light.type = LightType.Directional;
        light.intensity = 1.1f;
        light.transform.rotation = Quaternion.Euler(40, -25, 0);
        RenderSettings.ambientMode = UnityEngine.Rendering.AmbientMode.Flat;
        RenderSettings.ambientLight = new Color(0.65f, 0.7f, 0.8f);
        return cam;
    }

    /// <summary>[InitializeOnLoad] helper: rebuild when the scene file is missing or the version changed.</summary>
    public static void AutoBuild(string sceneName, string versionKey, string version, Action build)
    {
        void TryBuild()
        {
            if (Application.isBatchMode) return;
            if (EditorApplication.isPlayingOrWillChangePlaymode)
            {
                // a recompile on entering Play lands here: rebuild once Play stops instead of skipping it
                void OnPlayMode(PlayModeStateChange s)
                {
                    if (s != PlayModeStateChange.EnteredEditMode) return;
                    EditorApplication.playModeStateChanged -= OnPlayMode;
                    EditorApplication.delayCall += TryBuild;
                }
                EditorApplication.playModeStateChanged += OnPlayMode;
                return;
            }
            if (!File.Exists(PathOf(sceneName)) || EditorPrefs.GetString(versionKey, "") != WorldLook.Stamp(version)) build();
        }
        EditorApplication.delayCall += TryBuild;
    }
}
