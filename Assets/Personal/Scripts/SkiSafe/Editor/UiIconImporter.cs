using UnityEditor;

namespace SkiSafe.EditorTools
{
    /// <summary>Import settings for the UI icons in Resources/SkiSafe/Icons: sprite, no mipmaps, clamp, uncompressed (small, crisp edges).</summary>
    public class UiIconImporter : AssetPostprocessor
    {
        public const string Folder = "Assets/Personal/Resources/SkiSafe/Icons/";

        void OnPreprocessTexture()
        {
            if (!assetPath.StartsWith(Folder)) return;
            var ti = (TextureImporter)assetImporter;
            ti.textureType = TextureImporterType.Sprite;
            ti.spriteImportMode = SpriteImportMode.Single;
            ti.mipmapEnabled = false;
            ti.alphaIsTransparency = true;
            ti.wrapMode = UnityEngine.TextureWrapMode.Clamp;
            ti.filterMode = UnityEngine.FilterMode.Bilinear;
            ti.maxTextureSize = 128;
            ti.textureCompression = TextureImporterCompression.Uncompressed;
        }
    }
}
