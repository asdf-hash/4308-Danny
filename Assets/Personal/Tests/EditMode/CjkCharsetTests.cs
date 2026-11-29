using System.Collections.Generic;
using System.IO;
using System.Text;
using NUnit.Framework;
using SkiSafe.EditorTools;
using TMPro;
using UnityEditor;

namespace SkiSafe.Tests
{
    public class CjkCharsetTests
    {
        static HashSet<int> Needed()
        {
            var set = new HashSet<int>();
            foreach (var e in LocCsv.Parse(File.ReadAllText(LocTableBuilder.CsvPath)).entries)
                foreach (var cp in LocCharset.CodePoints(e.zh)) set.Add(cp);
            foreach (var cp in LocCharset.CodePoints(LocCharset.FixedChinese)) set.Add(cp);
            foreach (var l in LangInfo.All)
                foreach (var cp in LocCharset.CodePoints(LangInfo.NativeName(l)))
                    if (LocCharset.IsCjk(cp)) set.Add(cp);
            return set;
        }

        [Test]
        public void EveryChineseChar_InSubsetList()
        {
            Assert.IsTrue(File.Exists(CjkFontSubsetter.CharsetPath), "missing " + CjkFontSubsetter.CharsetPath + ": run Ski Safe > Rebuild Localization");
            var have = new HashSet<int>(LocCharset.CodePoints(File.ReadAllText(CjkFontSubsetter.CharsetPath, Encoding.UTF8)));
            var missing = new StringBuilder();
            foreach (var cp in Needed()) if (!have.Contains(cp)) missing.Append(char.ConvertFromUtf32(cp));
            Assert.AreEqual("", missing.ToString(), "not in cjk_charset.txt (stale: run Ski Safe > Rebuild CJK Font Subset)");
        }

        [Test]
        public void CharsetBuild_IncludesFixedText()
        {
            string s = LocCharset.Build(new[] { new LocEntry { key = "k", en = "x", zh = "穿好 装备" } });
            StringAssert.Contains("中", s);
            StringAssert.Contains("文", s);
            StringAssert.Contains("穿", s);
            StringAssert.DoesNotContain(" ", s);
        }

        [Test]
        public void FontSubset_HasEveryChineseChar()
        {
            var fa = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(CjkFontSubsetter.OutPath);
            if (fa == null)
            {
                Assert.Ignore("no font subset yet: put NotoSansSC-Regular.ttf in " + CjkFontSubsetter.FontFolder);
                return;
            }
            var missing = new StringBuilder();
            foreach (var cp in Needed())
                if (LocCharset.IsCjk(cp) && !fa.characterLookupTable.ContainsKey((uint)cp)) missing.Append(char.ConvertFromUtf32(cp));
            Assert.AreEqual("", missing.ToString(), "font subset lacks these (run Ski Safe > Rebuild CJK Font Subset)");
        }

        [Test]
        public void FontSubset_IsTmpGlobalFallback()
        {
            var fa = UnityEditor.AssetDatabase.LoadAssetAtPath<TMPro.TMP_FontAsset>(SkiSafe.EditorTools.CjkFontSubsetter.OutPath);
            if (fa == null) Assert.Ignore("no font subset yet");
            var list = TMPro.TMP_Settings.fallbackFontAssets;
            Assert.IsNotNull(list, "TMP Settings has no fallback list");
            Assert.IsTrue(list.Contains(fa), "CJK subset is not in TMP Settings' fallback list (run Ski Safe > Rebuild CJK Font Subset)");
        }
    }
}
