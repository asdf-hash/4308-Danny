namespace SkiSafe
{
    /// <summary>Shortcuts to the active profile's settings, with safe defaults when no profile exists yet.</summary>
    public static class ActiveProfile
    {
        public static ProfileData Get => ProfileStore.Default.Active;
        public static AgeTier Tier => Get != null ? Get.tier : AgeTier.Big;
        public static bool TextOn => Get == null || Get.textOn;
        public static bool MusicOn => Get == null || !Get.musicOff;
        public static ReadAloudMode ReadAloud => AgeTierRules.ReadAloud(Get);
        public static string LostRule => Get != null ? Get.lostRule : LostRules.Default;

        /// <summary>Sets the profile's language and switches <see cref="Loc.Current"/>.</summary>
        public static void SetLanguage(Lang lang)
        {
            var p = Get;
            if (p != null && p.Lang != lang)
            {
                p.language = LangInfo.Code(lang);
                ProfileStore.Default.Save();
            }
            Loc.Current = lang;
        }
    }
}
