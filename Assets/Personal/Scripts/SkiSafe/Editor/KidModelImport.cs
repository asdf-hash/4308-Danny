using System.Linq;
using UnityEditor;

namespace SkiSafe.EditorTools
{
    /// <summary>Import settings of the own character models (Tools/kid): Generic rig, readable meshes; the @Idle style clips loop.</summary>
    public class KidModelImport : AssetPostprocessor
    {
        public const string Folder = "Assets/Personal/Models/Kid/";

        public override uint GetVersion() => 1;

        void OnPreprocessModel()
        {
            if (!assetPath.StartsWith(Folder)) return;
            var m = (ModelImporter)assetImporter;
            m.animationType = ModelImporterAnimationType.Generic;
            m.isReadable = true;
            m.importBlendShapes = false;
            m.importAnimation = assetPath.Contains("@");
        }

        /// <summary>The talking mouth's skin must match the head's exactly: no compression, and no bleeding round the sheet.</summary>
        void OnPreprocessTexture()
        {
            if (assetPath != Folder + "instructor_mouth.png") return;
            var ti = (TextureImporter)assetImporter;
            ti.textureCompression = TextureImporterCompression.Uncompressed;
            ti.alphaSource = TextureImporterAlphaSource.None;
            ti.wrapMode = UnityEngine.TextureWrapMode.Clamp;
        }

        void OnPreprocessAnimation()
        {
            if (!assetPath.StartsWith(Folder) || !assetPath.Contains("@")) return;
            var m = (ModelImporter)assetImporter;
            var clips = m.defaultClipAnimations;
            foreach (var c in clips)
            {
                c.name = assetPath.Substring(assetPath.IndexOf('@') + 1).Replace(".fbx", "");
                c.loopTime = c.name == "Idle";
            }
            m.clipAnimations = clips;
        }
    }
}
