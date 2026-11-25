using System.Collections.Generic;
using System.Globalization;
using System.Text;

namespace SkiSafe
{
    /// <summary>
    /// Works out which characters the Chinese font subset needs: every character of the zh-Hans column,
    /// fixed Chinese text outside the table (<see cref="FixedChinese"/>), digits and common CJK punctuation.
    /// The editor writes the result to <c>Assets/Personal/Localization/cjk_charset.txt</c> and bakes the font from it.
    /// </summary>
    public static class LocCharset
    {
        /// <summary>Chinese text shown outside the string table (the language switch label). Add any new fixed text here.</summary>
        public const string FixedChinese = "中文";

        public const string Always = "0123456789，。！？：；、（）“”‘’…—·";

        public static string Build(IEnumerable<LocEntry> entries)
        {
            var set = new SortedSet<int>();
            if (entries != null)
                foreach (var e in entries) if (e != null) AddAll(set, e.zh);
            AddAll(set, FixedChinese);
            AddAll(set, Always);
            var sb = new StringBuilder();
            foreach (var cp in set) sb.Append(char.ConvertFromUtf32(cp));
            return sb.ToString();
        }

        /// <summary>Code points in <paramref name="s"/> that are not whitespace or control characters.</summary>
        public static IEnumerable<int> CodePoints(string s)
        {
            if (string.IsNullOrEmpty(s)) yield break;
            for (int i = 0; i < s.Length; i++)
            {
                int cp;
                if (char.IsHighSurrogate(s[i]) && i + 1 < s.Length && char.IsLowSurrogate(s[i + 1])) { cp = char.ConvertToUtf32(s[i], s[i + 1]); i++; }
                else if (char.IsSurrogate(s[i])) continue;
                else cp = s[i];
                if (cp < 0x10000)
                {
                    var cat = char.GetUnicodeCategory((char)cp);
                    if (char.IsWhiteSpace((char)cp) || cat == UnicodeCategory.Control || cat == UnicodeCategory.Format) continue;
                }
                yield return cp;
            }
        }

        /// <summary>True for CJK ideographs, CJK symbols/punctuation and full-width forms.</summary>
        public static bool IsCjk(int cp)
        {
            return (cp >= 0x3000 && cp <= 0x303F) || (cp >= 0x3400 && cp <= 0x4DBF) || (cp >= 0x4E00 && cp <= 0x9FFF)
                || (cp >= 0xF900 && cp <= 0xFAFF) || (cp >= 0xFF00 && cp <= 0xFFEF) || (cp >= 0x20000 && cp <= 0x3134F);
        }

        static void AddAll(SortedSet<int> set, string s)
        {
            foreach (var cp in CodePoints(s)) set.Add(cp);
        }
    }
}
