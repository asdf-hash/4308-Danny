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
    /// Bakes a static TMP font asset holding only the Chinese characters the game uses (zh-Hans column of the
    /// string table + <see cref="LocCharset.FixedChinese"/> + digits/punctuation), so the WebGL download stays small.
    /// Source font: Noto Sans SC (SIL OFL) at <see cref="FontFolder"/>/NotoSansSC-Regular.ttf (or .otf). The static
    /// asset drops its reference to the source font, so the full font never ships.
    /// Also writes <see cref="CharsetPath"/> (checked by the edit-mode tests). Runs after every CSV change;
    /// menu: Ski Safe > Rebuild CJK Font Subset. The asset is rebuilt in place, so its GUID (and any fallback
    /// reference to it) survives.
    /// </summary>
    public static class CjkFontSubsetter
    {
        public const string FontFolder = "Assets/Personal/Fonts";
        public const string CharsetPath = "Assets/Personal/Localization/cjk_charset.txt";
        public const string OutPath = FontFolder + "/NotoSansSC-Subset SDF.asset";
        const string Area = "font";
        const int SamplingSize = 64, Padding = 6, AtlasSize = 1024;

        [MenuItem("Ski Safe/Rebuild CJK Font Subset")]
        static void Menu() => Run(LocTableBuilder.ReadCsv().entries, true);

        public static void Run(IReadOnlyList<LocEntry> entries, bool forceBake)
        {
            string chars = LocCharset.Build(entries);
            bool changed = !File.Exists(CharsetPath) || File.ReadAllText(CharsetPath, Encoding.UTF8) != chars;
            if (changed)
            {
                File.WriteAllText(CharsetPath, chars, new UTF8Encoding(false));
                AssetDatabase.ImportAsset(CharsetPath);
                Log.Info(Area, "charset updated: " + chars.Length + " chars -> " + CharsetPath);
            }

            string src = FindSourceFont();
            if (src == null)
            {
                Log.Warn(Area, "no Noto Sans SC in " + FontFolder + ": download it from https://fonts.google.com/noto/specimen/Noto+Sans+SC "
                    + "(OFL), put NotoSansSC-Regular.ttf in " + FontFolder + ", then use Ski Safe > Rebuild CJK Font Subset");
                return;
            }
            if (changed || forceBake || !File.Exists(OutPath)) Bake(src, chars);
            RegisterFallback();
        }

        /// <summary>
        /// Puts the subset in TMP Settings' global fallback list, so every TMP text (UI and 3D) shows Chinese
        /// with the default Latin font. Safe to call repeatedly.
        /// </summary>
        public static void RegisterFallback()
        {
            var fa = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(OutPath);
            if (fa == null) return;
            var settings = TMP_Settings.instance;
            if (settings == null) { Log.Warn(Area, "no TMP Settings asset: import TMP Essential Resources"); return; }
            var list = TMP_Settings.fallbackFontAssets;
            if (list == null) { list = new List<TMP_FontAsset>(); TMP_Settings.fallbackFontAssets = list; }
            if (list.Contains(fa)) return;
            list.Add(fa);
            EditorUtility.SetDirty(settings);
            AssetDatabase.SaveAssets();
            Log.Info(Area, "registered " + fa.name + " as TMP global fallback");
        }

        public static string FindSourceFont()
        {
            if (!Directory.Exists(FontFolder)) return null;
            var all = Directory.GetFiles(FontFolder)
                .Where(f => (f.EndsWith(".ttf") || f.EndsWith(".otf")) && Path.GetFileName(f).StartsWith("NotoSansSC"))
                .Select(f => f.Replace('\\', '/'))
                .OrderBy(f => f.Contains("Regular") ? 0 : f.Contains("Variable") ? 1 : 2)
                .ToList();
            return all.Count > 0 ? all[0] : null;
        }

        static void Bake(string srcPath, string chars)
        {
            var font = AssetDatabase.LoadAssetAtPath<Font>(srcPath);
            if (font == null) { Log.Error(Area, "can't load font " + srcPath); return; }

            var fa = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(OutPath);
            if (fa == null)
            {
                fa = TMP_FontAsset.CreateFontAsset(font, SamplingSize, Padding, GlyphRenderMode.SDFAA, AtlasSize, AtlasSize,
                    AtlasPopulationMode.Dynamic, true);
                if (fa == null) { Log.Error(Area, "TMP could not create a font asset from " + srcPath); return; }
                fa.name = Path.GetFileNameWithoutExtension(OutPath);
                AssetDatabase.CreateAsset(fa, OutPath);
            }

            fa.atlasPopulationMode = AtlasPopulationMode.Dynamic;   // editor: restores the source font reference
            fa.ClearFontAssetData(false);
            fa.TryAddCharacters(chars, out string missing);
            SyncSubAssets(fa);
            fa.atlasPopulationMode = AtlasPopulationMode.Static;    // drops the source font from builds
            EditorUtility.SetDirty(fa);
            AssetDatabase.SaveAssets();
            AssetDatabase.ImportAsset(OutPath);

            if (!string.IsNullOrEmpty(missing)) Log.Warn(Area, "source font lacks: " + missing);
            Log.Info(Area, "baked " + (chars.Length - (missing?.Length ?? 0)) + " chars, " + fa.atlasTextures.Length
                + " atlas(es) from " + Path.GetFileName(srcPath) + " -> " + OutPath);
        }

        /// <summary>Atlas textures and the material must be sub-assets of the font asset; drop stale atlases.</summary>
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
    }
}
