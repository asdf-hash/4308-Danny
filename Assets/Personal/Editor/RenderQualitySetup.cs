using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering.Universal;

/// <summary>
/// Render quality for every target, applied to the URP assets by code (no hand-edited .asset YAML):
/// 4× MSAA (smooth edges; cheap on phone/tablet tile GPUs and WebGL 2) and full render scale on the Mobile
/// asset, which WebGL and Android use (it was MSAA off at 0.8 scale: jagged and soft).
/// Runs once per <see cref="Version"/> on editor load; batchmode: -executeMethod RenderQualitySetup.Apply.
/// </summary>
[InitializeOnLoad]
public static class RenderQualitySetup
{
    const string Log = "RENDER_QUALITY ";
    const string Version = "msaa4-1";
    const string VersionKey = "SkiSafe.RenderQuality.Version";
    const int Msaa = 4;

    static readonly (string path, float renderScale)[] Assets =
    {
        ("Assets/Personal/Settings/Mobile_RPAsset.asset", 1f),   // WebGL + Android
        ("Assets/Personal/Settings/PC_RPAsset.asset", 1f),       // editor / desktop
    };

    static RenderQualitySetup()
    {
        EditorApplication.delayCall += () =>
        {
            if (Application.isBatchMode || EditorPrefs.GetString(VersionKey, "") == Version) return;
            if (Apply()) EditorPrefs.SetString(VersionKey, Version);
        };
    }

    [MenuItem("Ski Safe/Apply Render Quality (4x MSAA)")]
    public static void ApplyMenu() => Apply();

    public static bool Apply()
    {
        bool ok = true;
        foreach (var (path, scale) in Assets)
        {
            var a = AssetDatabase.LoadAssetAtPath<UniversalRenderPipelineAsset>(path);
            if (a == null) { Debug.LogWarning(Log + "not found: " + path); ok = false; continue; }
            a.msaaSampleCount = Msaa;
            a.renderScale = scale;
            EditorUtility.SetDirty(a);
            Debug.Log(Log + "ok: " + path + " msaa=" + a.msaaSampleCount + " renderScale=" + a.renderScale);
        }
        AssetDatabase.SaveAssets();
        return ok;
    }
}
