using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering.Universal;

namespace SkiSafe.EditorTools
{
/// <summary>
/// Installs the "Toon Outline" Render Objects feature in both URP renderers (Mobile = WebGL / Android, PC): it draws the
/// "ToonOutline" pass of SkiSafe/World Toon Outlined after all opaque objects, so every part of a character has already
/// written the stencil mark and the inverted hull shows only outside the silhouette. Menu: Ski Safe > Toon > Install Outline Feature.
/// </summary>
[InitializeOnLoad]
public static class ToonOutlineFeature
{
    public const string FeatureName = "Toon Outline";
    public const string PassName = "ToonOutline";
    public static readonly string[] Renderers = { "Assets/Personal/Settings/Mobile_Renderer.asset", "Assets/Personal/Settings/PC_Renderer.asset" };

    static ToonOutlineFeature()
    {
        EditorApplication.delayCall += () => { if (!Application.isBatchMode && !EditorApplication.isPlayingOrWillChangePlaymode) Ensure(); };
    }

    [MenuItem("Ski Safe/Toon/Install Outline Feature")]
    public static void Menu() => Ensure();

    /// <summary>Adds the feature to each renderer that lacks it; returns how many were changed.</summary>
    public static int Ensure()
    {
        int changed = 0;
        foreach (var path in Renderers)
        {
            var data = AssetDatabase.LoadAssetAtPath<ScriptableRendererData>(path);
            if (data == null) { Debug.LogWarning("[SkiSafe] toon: renderer not found: " + path); continue; }
            if (Has(data)) continue;

            var f = ScriptableObject.CreateInstance<RenderObjects>();
            f.name = FeatureName;
            f.settings.passTag = FeatureName;
            f.settings.Event = UnityEngine.Rendering.Universal.RenderPassEvent.AfterRenderingOpaques;
            f.settings.filterSettings.RenderQueueType = RenderQueueType.Opaque;
            f.settings.filterSettings.LayerMask = ~0;
            f.settings.filterSettings.PassNames = new[] { PassName };
            AssetDatabase.AddObjectToAsset(f, data);

            var so = new SerializedObject(data);
            var features = so.FindProperty("m_RendererFeatures");
            var map = so.FindProperty("m_RendererFeatureMap");
            AssetDatabase.TryGetGUIDAndLocalFileIdentifier(f, out _, out long local);
            features.arraySize++;
            features.GetArrayElementAtIndex(features.arraySize - 1).objectReferenceValue = f;
            map.arraySize++;
            map.GetArrayElementAtIndex(map.arraySize - 1).longValue = local;
            so.ApplyModifiedPropertiesWithoutUndo();
            EditorUtility.SetDirty(data);
            changed++;
        }
        if (changed > 0) { AssetDatabase.SaveAssets(); Debug.Log("[SkiSafe] toon: outline feature installed in " + changed + " renderer(s)"); }
        return changed;
    }

    /// <summary>True when the renderer asset at <paramref name="path"/> has the outline feature.</summary>
    public static bool Installed(string path)
    {
        var data = AssetDatabase.LoadAssetAtPath<ScriptableRendererData>(path);
        return data != null && Has(data);
    }

    public static bool Has(ScriptableRendererData data)
    {
        foreach (var f in data.rendererFeatures)
            if (f is RenderObjects ro && ro.settings.filterSettings.PassNames != null && System.Array.IndexOf(ro.settings.filterSettings.PassNames, PassName) >= 0) return true;
        return false;
    }
}
}
