using UnityEditor;
using UnityEngine;

/// <summary>Import settings of the own-work gear models (Tools/gear/make_gear.py).</summary>
public class GearModelImporter : AssetPostprocessor
{
    public const string Dir = "Assets/Personal/Models/Gear";

    void OnPreprocessModel()
    {
        if (!assetPath.StartsWith(Dir + "/")) return;
        var m = (ModelImporter)assetImporter;
        m.materialImportMode = ModelImporterMaterialImportMode.None;
        m.animationType = ModelImporterAnimationType.None;
        m.importAnimation = m.importCameras = m.importLights = m.importBlendShapes = false;
        m.importNormals = ModelImporterNormals.Import;
        m.importTangents = ModelImporterTangents.None;
        m.isReadable = assetPath.EndsWith("worn_ski.fbx");   // baked into each character's ski mesh
    }

    void OnPreprocessTexture()
    {
        if (!assetPath.StartsWith(Dir + "/")) return;
        var t = (TextureImporter)assetImporter;
        t.sRGBTexture = false;     // a map of numbers, read by GearPaint
        t.isReadable = true;
        t.mipmapEnabled = false;
        t.npotScale = TextureImporterNPOTScale.None;
        t.wrapMode = TextureWrapMode.Clamp;
        t.textureCompression = TextureImporterCompression.Uncompressed;
    }
}
