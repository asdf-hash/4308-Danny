namespace SkiSafe
{
    public static class LangInfo
    {
        public static readonly Lang[] All = { Lang.En, Lang.Fr, Lang.ZhHans };

        /// <summary>Code used in the CSV header and the save file.</summary>
        public static string Code(Lang l)
        {
            switch (l)
            {
                case Lang.Fr: return "fr";
                case Lang.ZhHans: return "zh-Hans";
                default: return "en";
            }
        }

        /// <summary>Accepts "fr", "fr-CA", "zh", "zh-Hans", "zh-CN"...; anything unknown is English.</summary>
        public static Lang FromCode(string code)
        {
            if (string.IsNullOrEmpty(code)) return Lang.En;
            code = code.Trim().ToLowerInvariant();
            if (code.StartsWith("fr")) return Lang.Fr;
            if (code.StartsWith("zh")) return Lang.ZhHans;
            return Lang.En;
        }

        /// <summary>
        /// Name shown on the language switch, always in its own script and never translated (no flags).
        /// These are fixed text outside the string table; their CJK characters are added to the font subset
        /// by <see cref="LocCharset.FixedChinese"/>.
        /// </summary>
        public static string NativeName(Lang l)
        {
            switch (l)
            {
                case Lang.Fr: return "Français";
                case Lang.ZhHans: return "中文";
                default: return "English";
            }
        }

        /// <summary>BCP-47 voice tags in order of preference; a bare tag ("fr") matches any region.</summary>
        public static string[] VoicePrefs(Lang l)
        {
            switch (l)
            {
                case Lang.Fr: return new[] { "fr-CA", "fr" };
                case Lang.ZhHans: return new[] { "zh-CN", "zh", "cmn" };
                default: return new[] { "en-CA", "en-US", "en-GB", "en" };
            }
        }
    }
}
