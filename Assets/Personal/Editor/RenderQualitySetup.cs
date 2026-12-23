using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering.Universal;

/// <summary>
/// Render quality for every target, applied to the URP assets by code (no hand-edited .asset YAML):
/// 4× MSAA (smooth edges; cheap on phone/tablet tile GPUs and WebGL 2) and full render scale on the Mobile
/// asset, which WebGL and Android use (it was MSAA off at 0.8 scale: jagged and soft).
/// Live shadows: still scenery's shadows are baked (<see cref="LightBaker"/>, quality level mode Shadowmask), only moving things
/// draw into the live map, so the Mobile asset can afford 2048 with 2 cascades and
/// medium soft shadows (the toon shader sharpens that blur into a clean edge; without it live edges are a zigzag).
/// Runs once per <see cref="Version"/> on editor load; batchmode: -executeMethod RenderQualitySetup.Apply.
/// </summary>
[InitializeOnLoad]
public static class RenderQualitySetup
{
    const string Log = "RENDER_QUALITY ";
    const string Version = "msaa4-3";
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
            a.mainLightShadowmapResolution = 2048;
            a.shadowCascadeCount = Mathf.Max(2, a.shadowCascadeCount);
            var so = new SerializedObject(a);      // no public setters for these two
            so.FindProperty("m_SoftShadowsSupported").boolValue = true;
            var soft = so.FindProperty("m_SoftShadowQuality");
            soft.intValue = Mathf.Max((int)SoftShadowQuality.Medium, soft.intValue);
            so.ApplyModifiedPropertiesWithoutUndo();
            EditorUtility.SetDirty(a);
            Debug.Log(Log + "ok: " + path + " msaa=" + a.msaaSampleCount + " renderScale=" + a.renderScale + " shadows=" + a.mainLightShadowmapResolution + "x" + a.shadowCascadeCount + " soft=" + a.supportsSoftShadows);
        }
        // every quality level: baked shadows for still scenery at any distance (not Distance Shadowmask, which draws them live too)
        var quality = new SerializedObject(AssetDatabase.LoadAllAssetsAtPath("ProjectSettings/QualitySettings.asset")[0]);
        var levels = quality.FindProperty("m_QualitySettings");
        for (int i = 0; i < levels.arraySize; i++)
            levels.GetArrayElementAtIndex(i).FindPropertyRelative("shadowmaskMode").intValue = (int)ShadowmaskMode.Shadowmask;
        quality.ApplyModifiedPropertiesWithoutUndo();
        AssetDatabase.SaveAssets();
        return ok;
    }
}
