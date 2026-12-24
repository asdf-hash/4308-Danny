using UnityEditor;

namespace SkiSafe.EditorTools
{
    /// <summary>Import settings for the main menu art in Resources/SkiSafe/Menu: full-size sprite, no mipmaps, clamp, compressed.</summary>
    public class MenuImageImporter : AssetPostprocessor
    {
        public const string Folder = "Assets/Personal/Resources/SkiSafe/Menu/";

        public override uint GetVersion() => 1;

        void OnPreprocessTexture()
        {
            if (!assetPath.StartsWith(Folder)) return;
            var ti = (TextureImporter)assetImporter;
            ti.textureType = TextureImporterType.Sprite;
            ti.spriteImportMode = SpriteImportMode.Single;
            ti.mipmapEnabled = false;
            ti.alphaIsTransparency = true;
            ti.npotScale = TextureImporterNPOTScale.None;
            ti.wrapMode = UnityEngine.TextureWrapMode.Clamp;
            ti.filterMode = UnityEngine.FilterMode.Bilinear;
            // the map picture is 1672 × 941, not a multiple of 4, so it stayed uncompressed; 1536 × 864 compresses
            ti.maxTextureSize = assetPath.EndsWith("map_bg.png") ? 1536 : 2048;
            ti.textureCompression = TextureImporterCompression.CompressedHQ;
        }
    }
}
