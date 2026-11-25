namespace SkiSafe
{
    /// <summary>Result of <see cref="Stars.Award"/>.</summary>
    public struct StarAward
    {
        public string lesson;
        /// <summary>Stars earned this run (1–3).</summary>
        public int stars;
        /// <summary>Best ever for the lesson after this run.</summary>
        public int best;
        public bool newBest;
        /// <summary>Item id unlocked by this run, or null.</summary>
        public string unlocked;
    }
}
