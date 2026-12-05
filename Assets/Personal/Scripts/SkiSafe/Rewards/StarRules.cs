namespace SkiSafe
{
    /// <summary>
    /// Star rules (plan: 1–3 per lesson, minimum 1, shown with no numbers; 3 stars unlocks a customization item).
    /// Stars reward safe first-try choices, not speed.
    /// </summary>
    public static class StarRules
    {
        public const int Min = 1;
        public const int Max = 3;
        /// <summary>
        /// Lenient on purpose: 3 stars only for near perfection (this share of first-try right answers, so with
        /// fewer than 10 questions every one), 1 star only when almost nothing was right; everything else is 2.
        /// </summary>
        public const float ThreeStarShare = 0.9f;
        /// <summary>Share of first-try right answers that already earns 2 stars.</summary>
        public const float TwoStarShare = 0.15f;

        /// <summary>Stars for a finished lesson. A lesson with no questions gives full stars.</summary>
        public static int Compute(int firstTryRight, int questions)
        {
            if (questions <= 0) return Max;
            if (firstTryRight < 0) firstTryRight = 0;
            if (firstTryRight >= questions) return Max;
            float share = (float)firstTryRight / questions;
            if (share >= ThreeStarShare) return Max;
            return share >= TwoStarShare ? 2 : Min;
        }

        public static int Clamp(int stars) => stars < Min ? Min : stars > Max ? Max : stars;

        /// <summary>The customization item a lesson unlocks at 3 stars (the locker in milestone 7 maps ids to items).</summary>
        public static string UnlockFor(string lesson) => "reward." + lesson;

        public static bool Unlocks(int stars) => stars >= Max;
    }
}
