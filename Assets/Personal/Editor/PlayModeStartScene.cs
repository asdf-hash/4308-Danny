using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

/// <summary>
/// Play always starts from the first enabled scene in Build Settings (Boot), whatever scene is open
/// in the editor; after Play stops, the editor returns to the scene that was open. Toggle in the Slope Smart menu (off = play the open scene, e.g. Gear Up directly).
/// </summary>
[InitializeOnLoad]
public static class PlayModeStartScene
{
    const string Key = "SkiSafe.PlayFromFirstScene";
    const string MenuPath = "Slope Smart/Play From First Build Scene";

    static PlayModeStartScene()
    {
        EditorApplication.delayCall += Apply;
        EditorBuildSettings.sceneListChanged += Apply;   // scene builders reorder the list
    }

    static void Apply()
    {
        SceneAsset start = null;
        // batchmode (test runner): never redirect play mode, or the play-mode tests start in Boot and hang
        if (EditorPrefs.GetBool(Key, true) && !Application.isBatchMode)
            foreach (var s in EditorBuildSettings.scenes)
                if (s.enabled && (start = AssetDatabase.LoadAssetAtPath<SceneAsset>(s.path)) != null) break;
        EditorSceneManager.playModeStartScene = start;
        Menu_Validate();
    }

    [MenuItem(MenuPath)]
    static void Toggle()
    {
        EditorPrefs.SetBool(Key, !EditorPrefs.GetBool(Key, true));
        Apply();
    }

    [MenuItem(MenuPath, true)]
    static bool Menu_Validate()
    {
        Menu.SetChecked(MenuPath, EditorPrefs.GetBool(Key, true));
        return true;
    }
}
