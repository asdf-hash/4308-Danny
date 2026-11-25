using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

/// <summary>
/// Play always starts from the first enabled scene in Build Settings (Gear Up for now), whatever scene is open
/// in the editor; after Play stops, the editor returns to the scene that was open. Toggle in the Slope Smart menu.
/// </summary>
[InitializeOnLoad]
public static class PlayModeStartScene
{
    const string Key = "SkiSafe.PlayFromFirstScene";
    const string MenuPath = "Slope Smart/Play From First Build Scene";

    static PlayModeStartScene() => EditorApplication.delayCall += Apply;

    static void Apply()
    {
        SceneAsset start = null;
        if (EditorPrefs.GetBool(Key, true))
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
