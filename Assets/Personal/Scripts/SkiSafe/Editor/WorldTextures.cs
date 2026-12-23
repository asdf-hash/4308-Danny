using System.Collections.Generic;
using UnityEditor;
using UnityEngine;

namespace SkiSafe.EditorTools
{
    /// <summary>
    /// Which hand-made cartoon texture (<c>Assets/Personal/Textures/World</c>, painted by
    /// <c>Tools/textures/make_world_textures.py</c>) each world material wears, and how it is mapped. Applied by
    /// <see cref="ToonConvert.All"/> on every run, so the builders only set colours. A tint here replaces the builder's colour.
    /// </summary>
    public static class WorldTextures
    {
        public const string Dir = "Assets/Personal/Textures/World";

        /// <summary>Values of the shader's _MapMode.</summary>
        public enum Map { MeshUv = 0, Box = 1, AlongLongest = 2, Turned = 3, PerFace = 4 }

        public readonly struct Skin
        {
            public readonly string texture;
            public readonly Map map;
            public readonly float tilesPerMetre;
            public readonly Color? tint;
            public Skin(string texture, Map map, float metresPerTile = 1f, Color? tint = null)
            { this.texture = texture; this.map = map; tilesPerMetre = 1f / metresPerTile; this.tint = tint; }
        }

        static Color C(float r, float g, float b) => new Color(r, g, b);

        /// <summary>By material name.</summary>
        public static readonly Dictionary<string, Skin> Table = new Dictionary<string, Skin>
        {
            // lift stations
            { "Lift Hut", new Skin("planks", Map.Box, 1.1f, C(0.86f, 0.44f, 0.28f)) },
            { "Lift Hut Roof", new Skin("shingles", Map.Box, 1.2f, C(0.42f, 0.47f, 0.6f)) },
            { "Lift Hut Window", new Skin("hut_window", Map.PerFace, 1f, Color.white) },
            { "Lift Hut Door", new Skin("hut_door", Map.PerFace, 1f, Color.white) },
            { "Lift Housing", new Skin("panel", Map.Box, 2f) },
            { "Lift Metal", new Skin("steel", Map.Box, 1.6f, C(0.62f, 0.66f, 0.72f)) },
            { "Lift Wheel Pedestal", new Skin("panel", Map.Box, 1.4f, C(0.34f, 0.37f, 0.44f)) },
            { "Lift Wood", new Skin("wood", Map.AlongLongest, 0.5f, C(0.72f, 0.5f, 0.3f)) },
            { "Lift Sign Board", new Skin("sign", Map.PerFace, 1f, Color.white) },
            { "Lift Rope", new Skin("stripes", Map.AlongLongest, 0.4f, Color.white) },
            { "Falling Marker", new Skin("stripes", Map.AlongLongest, 0.4f, Color.white) },
            // snow, trees, mountains
            { "Toon Snow", new Skin("snow", Map.Box, 9f) },
            { "Lift Ramp Snow", new Skin("snow", Map.Box, 5f) },
            { "tree_green", new Skin("needles", Map.Box, 2.2f) },
            { "tree_gray", new Skin("bark", Map.Turned, 1.2f, C(0.4f, 0.29f, 0.22f)) },
            { "Falling Peak", new Skin("rock", Map.Box, 60f, Color.white) },
            // ski lodge
            { "Lodge Timber", new Skin("wood", Map.AlongLongest, 1.1f) },
            { "Lodge Ceiling", new Skin("planks", Map.AlongLongest, 1.6f) },
            { "Lodge Dado", new Skin("planks", Map.Turned, 1.2f, C(0.72f, 0.47f, 0.27f)) },
            { "Lodge Plaster", new Skin("plaster", Map.Box, 3f) },
            { "Lodge Stone", new Skin("stone", Map.Box, 1.5f, C(0.92f, 0.88f, 0.84f)) },
            { "Lodge Tile", new Skin("tiles", Map.Box, 2f, Color.white) },
            { "Trail Map Frame", new Skin("wood", Map.AlongLongest, 0.6f, C(0.5f, 0.33f, 0.2f)) },
            { "Window View", new Skin("view", Map.PerFace, 1f, Color.white) },
        };

        /// <summary>Dresses the material if the table knows it. Materials not in the table are left alone.</summary>
        public static bool Apply(Material m)
        {
            if (!ToonMaterials.IsToon(m) || !Table.TryGetValue(m.name, out var s)) return false;
            var tex = AssetDatabase.LoadAssetAtPath<Texture2D>(PathOf(s.texture));
            if (tex == null) { Debug.LogError("[SkiSafe] toon: texture missing: " + PathOf(s.texture)); return false; }
            m.SetTexture("_BaseMap", tex);
            m.SetTextureScale("_BaseMap", Vector2.one);
            m.SetFloat("_MapMode", (float)s.map);
            m.SetFloat("_MapScale", s.tilesPerMetre);
            m.SetFloat("_EmitMap", s.texture == "view" ? 1f : 0f);   // the window view shines in its own colours
            if (s.tint.HasValue) m.SetColor("_BaseColor", s.tint.Value);
            EditorUtility.SetDirty(m);
            return true;
        }

        public static string PathOf(string texture) => Dir + "/" + texture + ".png";
    }

    /// <summary>Import settings of the world textures: mipmaps, trilinear + anisotropic (floors and slopes are seen flat-on), 512.</summary>
    public class WorldTextureImporter : AssetPostprocessor
    {
        void OnPreprocessTexture()
        {
            if (!assetPath.StartsWith(WorldTextures.Dir + "/")) return;
            var t = (TextureImporter)assetImporter;
            t.textureType = TextureImporterType.Default;
            t.sRGBTexture = true;
            t.alphaSource = TextureImporterAlphaSource.None;
            t.mipmapEnabled = true;
            t.wrapMode = TextureWrapMode.Repeat;
            t.filterMode = FilterMode.Trilinear;
            t.anisoLevel = 4;
            t.maxTextureSize = 512;
            t.textureCompression = TextureImporterCompression.CompressedHQ;
        }
    }
}
