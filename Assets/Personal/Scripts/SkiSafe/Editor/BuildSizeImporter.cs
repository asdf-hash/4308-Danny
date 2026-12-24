using UnityEditor;
using UnityEngine;

namespace SkiSafe.EditorTools
{
    /// <summary>
    /// Keeps the download small (WebGL on phones): size and compression limits for the art and voice clips that filled
    /// the build. The source files are untouched; lightmaps (the baked shadows) are left alone. Bump
    /// <see cref="GetVersion"/> after changing a number, so Unity imports again. Menu art: <see cref="MenuImageImporter"/>.
    /// </summary>
    public class BuildSizeImporter : AssetPostprocessor
    {
        const string Icons = "Assets/Imported/Icons/";
        const string Palettes = "Assets/Imported/LowPolyInteriorsFree/Textures/";
        const string Props = "Assets/Imported/Models/";
        const string Sky = "Assets/Personal/Textures/Sky/";
        const string Voice = "Assets/Personal/Resources/SkiSafe/Voice/";
        /// <summary>Speech is 24 kHz mono already; this is how hard the web build re-encodes it.</summary>
        const float VoiceQuality = 0.45f;

        public override uint GetVersion() => 3;

        void OnPreprocessTexture()
        {
            var ti = (TextureImporter)assetImporter;
            if (assetPath.StartsWith(Icons))
            {
                // gear cards are a few hundred pixels wide; at 1254² (not a multiple of 4) each stayed uncompressed, 6 MB
                ti.maxTextureSize = 512;
                ti.textureCompression = TextureImporterCompression.Compressed;
                ti.crunchedCompression = false;   // GearItems.TintOf reads the pixels, which crunched ones don't allow
            }
            else if (assetPath.StartsWith(Palettes))
            {
                // blocks of flat colour: small and uncompressed keeps the colours exact
                ti.maxTextureSize = 256;
                ti.textureCompression = TextureImporterCompression.Uncompressed;
            }
            else if (assetPath.StartsWith(Props))
            {
                // not crunched: GearPaint reads some of these pixel by pixel, which crunched textures don't allow
                ti.maxTextureSize = 1024;
                ti.crunchedCompression = false;
            }
            else if (assetPath.StartsWith(Sky))
            {
                // full size (it is seen large): only packed tighter for the download
                ti.crunchedCompression = true;
                ti.compressionQuality = 90;
            }
        }

        void OnPreprocessAudio()
        {
            if (!assetPath.StartsWith(Voice)) return;
            var ai = (AudioImporter)assetImporter;
            ai.forceToMono = true;
            var s = ai.defaultSampleSettings;
            s.compressionFormat = AudioCompressionFormat.Vorbis;
            s.quality = VoiceQuality;
            ai.defaultSampleSettings = s;
        }
    }
}
