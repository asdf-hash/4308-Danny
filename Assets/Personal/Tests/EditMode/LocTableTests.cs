using System.Collections.Generic;
using System.IO;
using System.Text.RegularExpressions;
using NUnit.Framework;
using SkiSafe.EditorTools;
using UnityEditor;
using UnityEngine;

namespace SkiSafe.Tests
{
    public class LocTableTests
    {
        static LocCsv.Result Csv() => LocCsv.Parse(File.ReadAllText(LocTableBuilder.CsvPath));

        [Test]
        public void Csv_ParsesWithoutErrors()
        {
            var r = Csv();
            Assert.IsEmpty(r.errors, string.Join("\n", r.errors));
            Assert.Greater(r.entries.Count, 0);
        }

        [Test]
        public void EveryKey_HasEnglish()
        {
            var missing = new List<string>();
            foreach (var e in Csv().entries) if (string.IsNullOrWhiteSpace(e.en)) missing.Add(e.key);
            Assert.IsEmpty(missing, "keys without en: " + string.Join(", ", missing));
        }

        [Test]
        public void MissingTranslations_ReportedAsWarnings()
        {
            var fr = new List<string>();
            var zh = new List<string>();
            foreach (var e in Csv().entries)
            {
                if (string.IsNullOrWhiteSpace(e.fr)) fr.Add(e.key);
                if (string.IsNullOrWhiteSpace(e.zh)) zh.Add(e.key);
            }
            if (fr.Count > 0) Debug.LogWarning(Log.Format("loc", "missing fr (" + fr.Count + "): " + string.Join(", ", fr)));
            if (zh.Count > 0) Debug.LogWarning(Log.Format("loc", "missing zh-Hans (" + zh.Count + "): " + string.Join(", ", zh)));
            Assert.Pass("missing fr=" + fr.Count + " zh-Hans=" + zh.Count + " (warnings only)");
        }

        [Test]
        public void Translations_KeepPlaceholders()
        {
            var bad = new List<string>();
            foreach (var e in Csv().entries)
            {
                var want = Placeholders(e.en);
                if (!string.IsNullOrEmpty(e.fr) && Placeholders(e.fr) != want) bad.Add(e.key + " (fr)");
                if (!string.IsNullOrEmpty(e.zh) && Placeholders(e.zh) != want) bad.Add(e.key + " (zh-Hans)");
            }
            Assert.IsEmpty(bad, "placeholders differ from en: " + string.Join(", ", bad));
        }

        static string Placeholders(string s)
        {
            var set = new SortedSet<string>();
            foreach (Match m in Regex.Matches(s ?? "", @"\{\d+\}")) set.Add(m.Value);
            return string.Join("", set);
        }

        [Test]
        public void GeneratedAsset_MatchesCsv()
        {
            var table = AssetDatabase.LoadAssetAtPath<LocTable>(LocTableBuilder.AssetPath);
            Assert.IsNotNull(table, "missing " + LocTableBuilder.AssetPath + ": run Ski Safe > Rebuild Localization");
            var csv = Csv().entries;
            Assert.AreEqual(csv.Count, table.Entries.Count, "asset is stale: run Ski Safe > Rebuild Localization");
            foreach (var e in csv)
            {
                var t = table.Find(e.key);
                Assert.IsNotNull(t, "asset lacks " + e.key);
                Assert.AreEqual(e.en, t.en, e.key);
                Assert.AreEqual(e.fr, t.fr, e.key);
                Assert.AreEqual(e.zh, t.zh, e.key);
            }
        }

        [Test]
        public void Get_FallsBackToEnglish_AndFormats()
        {
            var t = ScriptableObject.CreateInstance<LocTable>();
            t.SetEntries(new List<LocEntry>
            {
                new LocEntry { key = "a", en = "Hello", fr = "Bonjour", zh = "" },
                new LocEntry { key = "n", en = "Worn: {0}", fr = "", zh = "已穿：{0}" },
            });
            var prev = Loc.Current;
            try
            {
                Loc.UseTable(t);
                Loc.Current = Lang.Fr;
                Assert.AreEqual("Bonjour", Loc.Get("a"));
                Assert.AreEqual("Worn: 3", Loc.Format("n", 3), "blank fr falls back to en");
                Loc.Current = Lang.ZhHans;
                Assert.AreEqual("Hello", Loc.Get("a"));
                Assert.AreEqual("已穿：3", Loc.Format("n", 3));
                UnityEngine.TestTools.LogAssert.Expect(LogType.Warning, new Regex("missing key 'nope'"));
                Assert.AreEqual("nope", Loc.Get("nope"));
            }
            finally
            {
                Loc.Current = prev;
                Loc.UseTable(null);
                Object.DestroyImmediate(t);
            }
        }

        [Test]
        public void CsvParser_HandlesQuotesCommasAndComments()
        {
            var r = LocCsv.Parse("key,en,fr,zh-Hans,notes\n# comment\n\na,\"x, \"\"y\"\"\",,,n\nb,line\\nbreak,,,\na,dup,,,\n");
            Assert.AreEqual(2, r.entries.Count);
            Assert.AreEqual("x, \"y\"", r.entries[0].en);
            Assert.AreEqual("line\nbreak", r.entries[1].en);
            Assert.AreEqual(1, r.errors.Count, "duplicate key reported");
        }
    }
}
