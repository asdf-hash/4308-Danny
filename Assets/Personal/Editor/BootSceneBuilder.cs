using SkiSafe;
using UnityEditor;
using UnityEngine;

/// <summary>
/// Builds "Assets/Personal/Scenes/Boot.unity" (first build scene): sky camera, light and a BootScreen
/// (profile picker, language switch, start). Runs once per Version; rebuild: Ski Safe > Rebuild Boot Scene.
/// </summary>
[InitializeOnLoad]
public static class BootSceneBuilder
{
    const string Tag = "BOOT_BUILDER ";
    const string Version = "1c-1";
    const string VersionKey = "SkiSafe.BootScene.Version";

    static BootSceneBuilder() => BuildScenes.AutoBuild(SceneFlow.Boot, VersionKey, Version, () => Build());

    [MenuItem("Ski Safe/Rebuild Boot Scene")]
    static void RebuildMenu()
    {
        if (EditorUtility.DisplayDialog("Rebuild Boot scene?", "This overwrites " + BuildScenes.PathOf(SceneFlow.Boot) + ".", "Rebuild", "Cancel"))
            Build();
    }

    public static bool Build() => BuildScenes.Run(SceneFlow.Boot, Tag, VersionKey, Version, root =>
    {
        BuildScenes.SkyCamera(root, new Color(0.62f, 0.8f, 0.96f));
        new GameObject("Boot Screen").AddComponent<BootScreen>().transform.SetParent(root, false);
    });
}
