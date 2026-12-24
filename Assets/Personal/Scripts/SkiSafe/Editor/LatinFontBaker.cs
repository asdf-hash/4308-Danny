using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using TMPro;
using UnityEditor;
using UnityEngine;
using UnityEngine.TextCore.LowLevel;

namespace SkiSafe.EditorTools
{
    /// <summary>
    /// Bakes the game's rounded UI font: a static TMP SDF asset from Fredoka SemiBold (SIL OFL, static instance of
    /// google/fonts ofl/fredoka) holding ASCII plus every non-CJK character of the string table, at
    /// <see cref="UiTheme.FontResource"/> under Resources. Also writes the three text material presets
    /// (<see cref="UiTextStyle"/>). Chinese still comes from the Noto Sans SC subset in TMP's global fallback list.
    /// Runs after every CSV change (only bakes when the charset changed or the asset is missing);
    /// menu: Ski Safe > Rebuild Latin Font. Rebuilt in place, so GUIDs survive.
    /// </summary>
    public static class LatinFontBaker
    {
        public const string SourcePath = "Assets/Personal/Fonts/Fredoka-SemiBold.ttf";
        public const string Folder = "Assets/Personal/Resources/" + UiTheme.ResourceFolder;
        public const string OutPath = Folder + "/" + UiTheme.FontName + ".asset";
        const string Area = "font";
        const int SamplingSize = 72, Padding = 9, AtlasW = 1024, AtlasH = 1024;
        /// <summary>Latin text shown outside the table (glyph buttons, save-code alphabet) plus French typography.</summary>
        public const string Extra = "•×…’‘“”«»–—€°·"
            // accented letters a typed player name may use (ProfileName)
            + "ÀÁÂÃÄÅÆÇÈÉÊËÌÍÎÏÐÑÒÓÔÕÖØÙÚÛÜÝÞßàáâãäåæçèéêëìíîïðñòóôõöøùúûüýþÿŒœŸ";

        static LatinFontBaker()
        {
            EditorApplication.delayCall += () =>
            {
                if (Application.isBatchMode || EditorApplication.isPlayingOrWillChangePlaymode) return;
                if (!File.Exists(OutPath) && File.Exists(SourcePath) && File.Exists(LocTableBuilder.CsvPath)) Run(LocTableBuilder.ReadCsv().entries, true);
            };
        }

        [MenuItem("Ski Safe/Rebuild Latin Font")]
        static void Menu() => Run(LocTableBuilder.ReadCsv().entries, true);

        /// <summary>Batchmode: <c>-executeMethod SkiSafe.EditorTools.LatinFontBaker.BatchBake</c>.</summary>
        public static void BatchBake() => Run(LocTableBuilder.ReadCsv().entries, true);

        /// <summary>Every non-CJK, printable character the game shows (all columns, ASCII, <see cref="Extra"/>).</summary>
        public static string Charset(IEnumerable<LocEntry> entries)
        {
            var set = new SortedSet<int>();
            for (int c = 0x20; c < 0x7F; c++) set.Add(c);
            foreach (var cp in LocCharset.CodePoints(Extra)) set.Add(cp);
            if (entries != null)
                foreach (var e in entries)
                {
                    if (e == null) continue;
                    foreach (var s in new[] { e.en, e.fr, e.zh })
                        foreach (var cp in LocCharset.CodePoints(s)) if (!LocCharset.IsCjk(cp)) set.Add(cp);
                }
            var sb = new StringBuilder();
            foreach (var cp in set) sb.Append(char.ConvertFromUtf32(cp));
            return sb.ToString();
        }

        public static void Run(IReadOnlyList<LocEntry> entries, bool force)
        {
            if (!File.Exists(SourcePath)) { Log.Warn(Area, "missing " + SourcePath + " (Fredoka, OFL): UI falls back to TMP's default font"); return; }
            string chars = Charset(entries);
            var fa = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(OutPath);
            if (!force && fa != null && Missing(fa, chars).Length == 0) { EnsurePresets(fa); return; }
            fa = Bake(chars);
            if (fa != null) EnsurePresets(fa);
        }

        public static string Missing(TMP_FontAsset fa, string chars)
        {
            var sb = new StringBuilder();
            foreach (var cp in LocCharset.CodePoints(chars))
                if (fa.characterLookupTable == null || !fa.characterLookupTable.ContainsKey((uint)cp)) sb.Append(char.ConvertFromUtf32(cp));
            return sb.ToString();
        }

        static TMP_FontAsset Bake(string chars)
        {
            var font = AssetDatabase.LoadAssetAtPath<Font>(SourcePath);
            if (font == null) { Log.Error(Area, "can't load font " + SourcePath); return null; }
            Directory.CreateDirectory(Folder);
            var fa = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(OutPath);
            if (fa == null)
            {
                fa = TMP_FontAsset.CreateFontAsset(font, SamplingSize, Padding, GlyphRenderMode.SDFAA, AtlasW, AtlasH,
                    AtlasPopulationMode.Dynamic, true);
                if (fa == null) { Log.Error(Area, "TMP could not create a font asset from " + SourcePath); return null; }
                fa.name = UiTheme.FontName;
                AssetDatabase.CreateAsset(fa, OutPath);
            }
            fa.atlasPopulationMode = AtlasPopulationMode.Dynamic;   // restores the source font reference
            fa.ClearFontAssetData(false);
            fa.TryAddCharacters(chars, out string missing);
            SyncSubAssets(fa);
            fa.atlasPopulationMode = AtlasPopulationMode.Static;    // drops the source font from builds
            EditorUtility.SetDirty(fa);
            AssetDatabase.SaveAssets();
            AssetDatabase.ImportAsset(OutPath);
            if (!string.IsNullOrEmpty(missing)) Log.Warn(Area, "Fredoka lacks: " + missing);
            Log.Info(Area, "baked " + (chars.Length - (missing?.Length ?? 0)) + " Latin chars, " + fa.atlasTextures.Length + " atlas(es) -> " + OutPath);
            return fa;
        }

        static void SyncSubAssets(TMP_FontAsset fa)
        {
            var live = new HashSet<Object>();
            for (int i = 0; i < fa.atlasTextures.Length; i++)
            {
                var tex = fa.atlasTextures[i];
                if (tex == null) continue;
                live.Add(tex);
                tex.name = fa.name + " Atlas" + (i > 0 ? " " + i : "");
                if (!AssetDatabase.Contains(tex)) AssetDatabase.AddObjectToAsset(tex, fa);
            }
            if (fa.material != null)
            {
                live.Add(fa.material);
                fa.material.name = fa.name + " Material";
                if (!AssetDatabase.Contains(fa.material)) AssetDatabase.AddObjectToAsset(fa.material, fa);
            }
            foreach (var sub in AssetDatabase.LoadAllAssetsAtPath(OutPath))
            {
                if (sub == null || sub == fa || live.Contains(sub)) continue;
                if (sub is Texture2D || sub is Material)
                {
                    AssetDatabase.RemoveObjectFromAsset(sub);
                    Object.DestroyImmediate(sub, true);
                }
            }
        }

        /// <summary>Material presets next to the font: Body (plain), Button (soft drop shadow), Title (outline + shadow).</summary>
        static void EnsurePresets(TMP_FontAsset fa)
        {
            foreach (UiTextStyle s in System.Enum.GetValues(typeof(UiTextStyle)))
            {
                string path = Folder + "/" + UiTheme.PresetName(s) + ".mat";
                var m = AssetDatabase.LoadAssetAtPath<Material>(path);
                bool create = m == null;
                if (create) m = new Material(fa.material);
                else m.CopyPropertiesFromMaterial(fa.material);
                m.name = UiTheme.PresetName(s);
                UiTheme.ApplyPreset(m, s);
                if (create) AssetDatabase.CreateAsset(m, path);
                else EditorUtility.SetDirty(m);
            }
            AssetDatabase.SaveAssets();
        }
    }
}
