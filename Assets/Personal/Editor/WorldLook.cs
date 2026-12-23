using System.Linq;
using SkiSafe;
using SkiSafe.EditorTools;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

/// <summary>
/// Gives a freshly built lesson scene the cartoony world look, whatever its builder did: gradient sky, look-driven sun /
/// ambient / fog (a <see cref="ToonLook"/> in the scene), the shared post volume and a patchy toon snow on the slope.
/// Called by <see cref="BuildScenes.Run"/> and the Gear Up builder just before saving. Boot and Map are left alone
/// (UI scenes around Pip). <see cref="Stamp"/> makes builders rebuild when this look changes.
/// </summary>
public static class WorldLook
{
    public const string Version = "look-4";
    const string ProfilePath = "Assets/Personal/Settings/SkiSafe World Profile.asset";
    const string SnowPath = ToonLookAssets.GenDir + "/Toon Snow.mat";

    /// <summary>Builder version plus this look's version: the stored string a builder compares to decide on a rebuild.</summary>
    public static string Stamp(string builderVersion) => builderVersion + "|" + Version;

    public static void Restyle(string sceneName, Transform root)
    {
        if (sceneName == SceneFlow.Boot || sceneName == SceneFlow.Map || root == null) return;
        var settings = ToonLookAssets.Ensure();
        ToonOutlineFeature.Ensure();
        ToonConvert.All();
        int twins = ToonConvert.ConvertSceneRenderers(root.gameObject.scene);
        bool outdoor = sceneName != SceneFlow.GearUp;

        var look = new GameObject("Toon Look", typeof(ToonLook)).GetComponent<ToonLook>();
        look.transform.SetParent(root, false);
        look.kind = outdoor ? ToonScene.Outdoor : ToonScene.Indoor;

        var sun = root.GetComponentsInChildren<Light>(true).FirstOrDefault(l => l.type == LightType.Directional);
        ToonLook.ApplyTo(look.kind, sun);

        var cam = root.GetComponentInChildren<Camera>(true);
        if (outdoor)
        {
            var sky = MountainSky.Material(sceneName == SceneFlow.LiftOff);   // painted mountain range; plain gradient if it is missing
            if (sky == null) sky = settings.skyMaterial;
            if (sky != null) RenderSettings.skybox = sky;
            if (cam != null) cam.clearFlags = CameraClearFlags.Skybox;
            SwapSnow(root);
        }

        var profile = WorldProfile();
        foreach (var v in root.GetComponentsInChildren<Volume>(true)) v.sharedProfile = profile;
        if (cam != null && !root.GetComponentsInChildren<Volume>(true).Any())
        {
            var vol = new GameObject("Global Volume", typeof(Volume)).GetComponent<Volume>();
            vol.transform.SetParent(root, false);
            vol.isGlobal = true;
            vol.sharedProfile = profile;
        }
        Debug.Log("[SkiSafe] toon: " + sceneName + " styled, " + twins + " renderers moved to toon twins (" + look.kind + ", look " + (ToonLook.Index + 1) + " " + ToonLook.Current.name + ")");
    }

    /// <summary>The slope/yard snow gets soft cel patches; the plain snow.mat (also copied for placeholders) stays flat.</summary>
    static void SwapSnow(Transform root)
    {
        var snow = AssetDatabase.LoadAssetAtPath<Material>(SnowPath);
        var plain = AssetDatabase.LoadAssetAtPath<Material>("Assets/Imported/Ski - Props for Winter Runner/models/Materials/snow.mat");
        if (plain == null || !ToonMaterials.IsToon(plain)) return;
        if (snow == null) { snow = new Material(plain); AssetDatabase.CreateAsset(snow, SnowPath); }
        snow.CopyPropertiesFromMaterial(plain);
        snow.SetColor("_BaseColor", new Color(0.98f, 0.99f, 1f));   // the plain snow.mat is 0.8 grey: reads dull once lit
        snow.SetFloat("_Noise", 0.7f);
        snow.SetFloat("_NoiseScale", 0.3f);
        WorldTextures.Apply(snow);
        EditorUtility.SetDirty(snow);
        foreach (var r in root.GetComponentsInChildren<Renderer>(true))
            if (r.sharedMaterial == plain && r.name.StartsWith("Snow")) r.sharedMaterial = snow;
    }

    /// <summary>One shared post stack: Neutral tonemap, a little colour, light bloom, soft vignette; no motion blur.</summary>
    public static VolumeProfile WorldProfile()
    {
        var p = AssetDatabase.LoadAssetAtPath<VolumeProfile>(ProfilePath);
        if (p == null)
        {
            p = ScriptableObject.CreateInstance<VolumeProfile>();
            p.name = "SkiSafe World Profile";
            AssetDatabase.CreateAsset(p, ProfilePath);
            T Add<T>() where T : VolumeComponent
            {
                var c = p.Add<T>(true);
                c.name = typeof(T).Name;
                AssetDatabase.AddObjectToAsset(c, p);
                return c;
            }
            Add<Tonemapping>().mode.Override(TonemappingMode.Neutral);
            var ca = Add<ColorAdjustments>();
            ca.saturation.Override(12f);
            ca.contrast.Override(8f);
            var bloom = Add<Bloom>();
            bloom.threshold.Override(1f);
            bloom.intensity.Override(0.2f);
            bloom.scatter.Override(0.5f);
            bloom.highQualityFiltering.Override(false);
            Add<Vignette>().intensity.Override(0.2f);
            EditorUtility.SetDirty(p);
            AssetDatabase.SaveAssets();
        }
        return p;
    }
}
