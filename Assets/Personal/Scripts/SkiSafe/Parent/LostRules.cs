namespace SkiSafe
{
    /// <summary>
    /// Lost-child rule variants (a parent setting so a resort can swap in its own later). Stored as an id in
    /// <see cref="ProfileData.lostRule"/>; the Help! lesson speaks "lost.rule.&lt;id&gt;". Only append ids.
    /// </summary>
    public static class LostRules
    {
        public const string Default = "default";
        /// <summary>Default = plan rule (trail: stop at the side and wait; base/lift: tell the lift operator).
        /// meeting_spot = go to the family's meeting spot (needs instructor review before release).</summary>
        public static readonly string[] Ids = { Default, "meeting_spot" };

        public static string Key(string id) => "lost.rule." + (IsKnown(id) ? id : Default);

        public static bool IsKnown(string id) => System.Array.IndexOf(Ids, id) >= 0;

        public static string Next(string id)
        {
            int i = System.Array.IndexOf(Ids, id);
            return Ids[(i + 1) % Ids.Length];
        }
    }
}
