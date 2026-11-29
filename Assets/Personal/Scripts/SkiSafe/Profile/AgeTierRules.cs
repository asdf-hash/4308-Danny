namespace SkiSafe
{
    /// <summary>What the age tier changes (plan: 2 or 4 choices, text default, character scale, prompt count).</summary>
    public static class AgeTierRules
    {
        public static int ChoiceCount(AgeTier t) => t == AgeTier.Little ? 2 : 4;
        public static bool DefaultTextOn(AgeTier t) => t == AgeTier.Big;
        public static float CharacterScale(AgeTier t) => t == AgeTier.Little ? 0.85f : 1f;
        /// <summary>Instructor help prompts are on for both tiers; Big gets fewer.</summary>
        public static bool ExtraHelpPrompts(AgeTier t) => t == AgeTier.Little;
        /// <summary>Time scale while a freeze-and-choose moment is up (Little gets a nearly full stop).</summary>
        public static float FreezeTimeScale(AgeTier t) => t == AgeTier.Little ? 0.02f : 0.1f;

        /// <summary>Read aloud default: Little can't read yet, so tapped things are read out too.</summary>
        public static ReadAloudMode DefaultReadAloud(AgeTier t) => t == AgeTier.Little ? ReadAloudMode.Everything : ReadAloudMode.Instructor;

        /// <summary>The profile's read-aloud mode with TierDefault resolved.</summary>
        public static ReadAloudMode ReadAloud(ProfileData p)
        {
            if (p == null) return ReadAloudMode.Instructor;
            return p.readAloud == ReadAloudMode.TierDefault ? DefaultReadAloud(p.tier) : p.readAloud;
        }

        /// <summary>Settings change of tier: also resets text on/off to the new tier's default.</summary>
        public static void Apply(ProfileData p, AgeTier t)
        {
            if (p == null) return;
            p.tier = t;
            p.textOn = DefaultTextOn(t);
            p.readAloud = ReadAloudMode.TierDefault;
        }
    }
}
