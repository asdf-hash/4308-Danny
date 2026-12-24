using System.Text;

namespace SkiSafe
{
    /// <summary>
    /// The optional player name (typed by a grown-up). Only characters the Latin UI font has, so it never shows
    /// missing boxes and never carries TMP rich-text tags.
    /// </summary>
    public static class ProfileName
    {
        public const int MaxLength = 12;

        public static bool Allowed(char c) =>
            (c >= 'a' && c <= 'z') || (c >= 'A' && c <= 'Z') || (c >= '0' && c <= '9') ||
            (c >= 'À' && c <= 'ÿ' && c != '×' && c != '÷') || c == 'Œ' || c == 'œ' || c == 'Ÿ' ||
            c == ' ' || c == '-' || c == '\'' || c == '’' || c == '.';

        /// <summary>Allowed characters only, trimmed, at most <see cref="MaxLength"/>. Never null.</summary>
        public static string Clean(string raw)
        {
            if (string.IsNullOrEmpty(raw)) return "";
            var s = new StringBuilder();
            foreach (var c in raw) if (Allowed(c)) s.Append(c);
            var t = s.ToString().Trim();
            return t.Length > MaxLength ? t.Substring(0, MaxLength).TrimEnd() : t;
        }
    }
}
