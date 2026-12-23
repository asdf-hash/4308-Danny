using UnityEditor;
using UnityEngine;

namespace SkiSafe.EditorTools
{
    /// <summary>
    /// The mountain skybox material (<c>Generated/Toon/Sky Mountains.mat</c>): shader SkiSafe/Sky Mountains with the
    /// panorama painted by <c>Tools/textures/make_mountain_sky.py</c>. The scene references it, so builds contain the shader.
    /// </summary>
    public static class MountainSky
    {
        public const string MatPath = ToonLookAssets.GenDir + "/Sky Mountains.mat";
        /// <summary>Lift Off's own copy: near the summit the range sits lower on the horizon (snow caps still clear the top station).</summary>
        public const string TopMatPath = ToonLookAssets.GenDir + "/Sky Mountains Top.mat";
        public const float TopLift = -6f;
        public const string ShaderPath = "Assets/Personal/Shaders/SkyMountains.shader";
        public const string TextureDir = "Assets/Personal/Textures/Sky";
        public const string TexturePath = TextureDir + "/mountains.png";

        /// <summary>Loads or creates the material; null (with an error) when the shader or picture is missing. atTop = Lift Off's lower range.</summary>
        public static Material Material(bool atTop = false)
        {
            var sh = AssetDatabase.LoadAssetAtPath<Shader>(ShaderPath);
            var tex = AssetDatabase.LoadAssetAtPath<Texture2D>(TexturePath);
            if (sh == null || tex == null) { Debug.LogError("[SkiSafe] toon: mountain sky missing " + (sh == null ? ShaderPath : TexturePath)); return null; }
            string path = atTop ? TopMatPath : MatPath;
            var m = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (m == null) { m = new Material(sh); AssetDatabase.CreateAsset(m, path); }
            m.shader = sh;
            m.SetTexture("_Mountains", tex);
            if (atTop) m.SetFloat("_Lift", TopLift);
            EditorUtility.SetDirty(m);
            return m;
        }
    }

    /// <summary>Import settings of the sky pictures: full 4096 width, wraps sideways only.</summary>
    public class SkyTextureImporter : AssetPostprocessor
    {
        void OnPreprocessTexture()
        {
            if (!assetPath.StartsWith(MountainSky.TextureDir + "/")) return;
            var t = (TextureImporter)assetImporter;
            t.textureType = TextureImporterType.Default;
            t.sRGBTexture = true;
            t.alphaSource = TextureImporterAlphaSource.FromInput;
            t.alphaIsTransparency = false;   // the script already fills clear texels with a sky colour
            t.mipmapEnabled = true;
            t.wrapModeU = TextureWrapMode.Repeat;
            t.wrapModeV = TextureWrapMode.Clamp;
            t.filterMode = FilterMode.Trilinear;
            t.maxTextureSize = 4096;
            t.textureCompression = TextureImporterCompression.CompressedHQ;
        }
    }
}
