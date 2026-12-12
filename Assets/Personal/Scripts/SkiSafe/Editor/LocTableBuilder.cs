using System;
using System.IO;
using UnityEditor;
using UnityEngine;

namespace SkiSafe.EditorTools
{
    /// <summary>
    /// Turns <see cref="CsvPath"/> into the <see cref="LocTable"/> asset the game loads, then refreshes the CJK
    /// font subset. Runs whenever the CSV is (re)imported, once on editor load if the asset is missing, and from
    /// the menu: Ski Safe > Rebuild Localization.
    /// </summary>
    [InitializeOnLoad]
    public class LocTableBuilder : AssetPostprocessor
    {
        public const string CsvPath = "Assets/Personal/Localization/strings.csv";
        public const string AssetPath = "Assets/Personal/Resources/SkiSafe/LocTable.asset";
        const string Area = "loc";

        static LocTableBuilder()
        {
            EditorApplication.delayCall += () =>
            {
                if (EditorApplication.isPlayingOrWillChangePlaymode) return;
                if (!File.Exists(AssetPath) && File.Exists(CsvPath)) Rebuild();
            };
        }

        static void OnPostprocessAllAssets(string[] imported, string[] deleted, string[] moved, string[] movedFrom)
        {
            if (Array.IndexOf(imported, CsvPath) >= 0) EditorApplication.delayCall += Rebuild;
        }

        public static LocCsv.Result ReadCsv() => LocCsv.Parse(File.ReadAllText(CsvPath));

        [MenuItem("Ski Safe/Rebuild Localization")]
        public static void Rebuild()
        {
            if (!File.Exists(CsvPath)) { Log.Error(Area, "missing " + CsvPath); return; }
            var res = ReadCsv();
            foreach (var e in res.errors) Log.Error(Area, "strings.csv: " + e);

            Directory.CreateDirectory(Path.GetDirectoryName(AssetPath));
            var table = AssetDatabase.LoadAssetAtPath<LocTable>(AssetPath);
            if (table == null)
            {
                table = ScriptableObject.CreateInstance<LocTable>();
                table.SetEntries(res.entries);
                AssetDatabase.CreateAsset(table, AssetPath);
            }
            else
            {
                table.SetEntries(res.entries);
                EditorUtility.SetDirty(table);
            }
            AssetDatabase.SaveAssets();

            int fr = 0, zh = 0;
            foreach (var e in res.entries)
            {
                if (string.IsNullOrEmpty(e.fr)) fr++;
                if (string.IsNullOrEmpty(e.zh)) zh++;
            }
            Log.Info(Area, "table built: " + res.entries.Count + " keys, missing fr=" + fr + " zh-Hans=" + zh + " -> " + AssetPath);
            CjkFontSubsetter.Run(res.entries, false);
            LatinFontBaker.Run(res.entries, false);
        }
    }
}
