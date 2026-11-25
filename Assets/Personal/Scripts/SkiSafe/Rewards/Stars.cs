namespace SkiSafe
{
    /// <summary>
    /// Gives a lesson's stars to a profile (the active one by default), keeps the best result, unlocks the
    /// lesson's customization item at 3 stars, and saves.
    /// </summary>
    public static class Stars
    {
        const string Area = "stars";

        public static StarAward Award(string lesson, int stars) =>
            Award(ProfileStore.Default, ProfileStore.Default.Active, lesson, stars);

        /// <summary>store may be null (no save, e.g. tests); profile may be null (nothing stored).</summary>
        public static StarAward Award(ProfileStore store, ProfileData profile, string lesson, int stars)
        {
            var a = new StarAward { lesson = lesson, stars = StarRules.Clamp(stars) };
            if (profile == null)
            {
                Log.Warn(Area, "no active profile, " + lesson + " stars not stored");
                a.best = a.stars;
                return a;
            }
            a.newBest = profile.RecordStars(lesson, a.stars);
            a.best = profile.GetStars(lesson);
            if (StarRules.Unlocks(a.stars))
            {
                string item = StarRules.UnlockFor(lesson);
                if (!profile.IsUnlocked(item)) { profile.Unlock(item); a.unlocked = item; }
            }
            Log.Info(Area, lesson + ": " + a.stars + " (best " + a.best + (a.newBest ? ", new best" : "") +
                           (a.unlocked != null ? ", unlocked " + a.unlocked : "") + ")");
            DebugInfo.Set("stars." + lesson, a.best.ToString());
            if (store != null && (a.newBest || a.unlocked != null)) store.Save();
            return a;
        }
    }
}
