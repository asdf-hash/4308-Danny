using System.IO;
using UnityEditor;
using UnityEngine;

namespace SkiSafe.EditorTools
{
    /// <summary>
    /// Creates (never hand-edited) the assets of the world look: <c>Resources/SkiSafe/ToonLook.asset</c> (looks + shader
    /// references, so builds contain the shaders) and the sky material. Re-seeds the looks when
    /// <see cref="ToonPresets.Version"/> changes. Menu: Ski Safe > Toon > Reset Looks.
    /// </summary>
    [InitializeOnLoad]
    public static class ToonLookAssets
    {
        public const string SettingsPath = "Assets/Personal/Resources/SkiSafe/ToonLook.asset";
        public const string GenDir = "Assets/Personal/Generated/Toon";
        public const string SkyMatPath = GenDir + "/Sky Gradient.mat";
        public const string WorldShader = "Assets/Personal/Shaders/WorldToon.shader";
        public const string OutlinedShader = "Assets/Personal/Shaders/WorldToonOutlined.shader";
        public const string SkyShader = "Assets/Personal/Shaders/SkyGradient.shader";

        static ToonLookAssets()
        {
            EditorApplication.delayCall += () => { if (!Application.isBatchMode && !EditorApplication.isPlayingOrWillChangePlaymode) Ensure(); };
        }

        public static ToonLookSettings Ensure(bool reseed = false)
        {
            Dir(Path.GetDirectoryName(SettingsPath).Replace('\\', '/'));
            Dir(GenDir);
            var s = AssetDatabase.LoadAssetAtPath<ToonLookSettings>(SettingsPath);
            bool dirty = false;
            if (s == null) { s = ScriptableObject.CreateInstance<ToonLookSettings>(); AssetDatabase.CreateAsset(s, SettingsPath); dirty = true; }
            if (reseed || s.presetsVersion != ToonPresets.Version || s.presets == null || s.presets.Length == 0)
            {
                s.presets = ToonPresets.Defaults();
                s.presetsVersion = ToonPresets.Version;
                dirty = true;
            }
            dirty |= Set(ref s.worldToon, AssetDatabase.LoadAssetAtPath<Shader>(WorldShader));
            dirty |= Set(ref s.worldToonOutlined, AssetDatabase.LoadAssetAtPath<Shader>(OutlinedShader));
            dirty |= Set(ref s.skyGradient, AssetDatabase.LoadAssetAtPath<Shader>(SkyShader));
            dirty |= Set(ref s.skyMaterial, SkyMaterial(s.skyGradient));
            if (dirty) { EditorUtility.SetDirty(s); AssetDatabase.SaveAssets(); Debug.Log("[SkiSafe] toon: settings asset ready (" + s.presets.Length + " looks)"); }
            return s;
        }

        static bool Set<T>(ref T field, T value) where T : Object
        {
            if (value == null || field == value) return false;
            field = value;
            return true;
        }

        static Material SkyMaterial(Shader sh)
        {
            if (sh == null) return null;
            var m = AssetDatabase.LoadAssetAtPath<Material>(SkyMatPath);
            if (m == null) { m = new Material(sh); AssetDatabase.CreateAsset(m, SkyMatPath); }
            else if (m.shader != sh) m.shader = sh;
            return m;
        }

        static void Dir(string path)
        {
            if (AssetDatabase.IsValidFolder(path)) return;
            string parent = Path.GetDirectoryName(path).Replace('\\', '/');
            Dir(parent);
            AssetDatabase.CreateFolder(parent, Path.GetFileName(path));
        }

        [MenuItem("Ski Safe/Toon/Reset Looks To Defaults")]
        static void ResetMenu() => Ensure(true);
    }
}
