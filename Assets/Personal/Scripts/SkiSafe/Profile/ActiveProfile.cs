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

        /// <summary>The kid shown in lessons: 1 = girl, 2 = boy.</summary>
        public static int Character => CharacterOf(Get);

        /// <summary>A profile that never chose keeps one fixed by its avatar.</summary>
        public static int CharacterOf(ProfileData p)
        {
            if (p == null) return 2;
            if (p.character == 1 || p.character == 2) return p.character;
            return ((int)p.avatar.animal * 7 + p.avatar.color) % 2 == 0 ? 1 : 2;
        }

        /// <summary>Music on/off for the active player (no player yet: nothing to save it on, stays on).</summary>
        public static void SetMusic(bool on)
        {
            var p = Get;
            if (p == null || p.musicOff == !on) return;
            p.musicOff = !on;
            Log.Info("settings", "music " + (on ? "on" : "off") + " for " + p.id);
            ProfileStore.Default.Save();
        }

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
