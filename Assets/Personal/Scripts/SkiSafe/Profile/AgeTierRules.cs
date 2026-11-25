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
    }
}
