using System;

namespace SkiSafe
{
    /// <summary>The four steps of lesson 2 (Falling &amp; getting up), in order.</summary>
    public enum FallStep { Sit, Skis, PushUp, MoveAside }

    /// <summary>
    /// Lesson 2 data without Unity: steps, tap-target ids per tier, which step is a freeze-and-choose, string keys
    /// and stars. Target ids double as CSV keys: <c>falling.opt.&lt;id&gt;</c> (label) and
    /// <c>falling.wrong.&lt;id&gt;</c> (explanation of a wrong pick).
    /// Little: only the right target, cued at once, except the skis step (two ghost skis: below / above, asked
    /// first, cued after a wrong tap). Big: decoys on sit and move-aside, a freeze-and-choose for the skis, no cue
    /// until the kid waits a while.
    /// </summary>
    public static class FallRules
    {
        public const string Lesson = "falling";

        public static readonly FallStep[] Steps = { FallStep.Sit, FallStep.Skis, FallStep.PushUp, FallStep.MoveAside };

        public const string Side = "side", Forward = "forward";
        public const string AcrossBelow = "across_below", AcrossAbove = "across_above", Downhill = "downhill", Uphill = "uphill";
        public const string Hands = "hands";
        public const string TrailSide = "trail_side", TrailMiddle = "trail_middle";

        /// <summary>Every target / option id the lesson can show (for the string-table test).</summary>
        public static readonly string[] AllIds = { Side, Forward, AcrossBelow, AcrossAbove, Downhill, Uphill, Hands, TrailSide, TrailMiddle };

        /// <summary>Seconds without a tap before Big gets the instructor's cue.</summary>
        public const float BigHintSeconds = 8f;

        public static string Id(FallStep s)
        {
            switch (s)
            {
                case FallStep.Sit: return "sit";
                case FallStep.Skis: return "skis";
                case FallStep.PushUp: return "push";
                default: return "aside";
            }
        }

        public static string Right(FallStep s)
        {
            switch (s)
            {
                case FallStep.Sit: return Side;
                case FallStep.Skis: return AcrossBelow;
                case FallStep.PushUp: return Hands;
                default: return TrailSide;
            }
        }

        static readonly string[] None = new string[0];

        public static string[] Decoys(FallStep s, AgeTier tier)
        {
            bool big = tier == AgeTier.Big;
            switch (s)
            {
                case FallStep.Sit: return big ? new[] { Forward } : None;
                case FallStep.Skis: return big ? new[] { Downhill, AcrossAbove, Uphill } : new[] { AcrossAbove };
                case FallStep.MoveAside: return big ? new[] { TrailMiddle } : None;
                default: return None;
            }
        }

        /// <summary>Big answers the skis step in a freeze-and-choose panel instead of tapping ghost skis.</summary>
        public static bool UsesFreeze(FallStep s, AgeTier tier) => s == FallStep.Skis && tier == AgeTier.Big;

        /// <summary>Little: the instructor points at the right target as the step starts (the skis step asks first).</summary>
        public static bool CueAtStart(FallStep s, AgeTier tier) => tier == AgeTier.Little && s != FallStep.Skis;

        public static string PromptKey(FallStep s, AgeTier tier) => "falling.step." + Id(s) + (tier == AgeTier.Little ? ".little" : ".big");
        /// <summary>The fuller (Little) prompt, also said with Big's late hint.</summary>
        public static string HelpKey(FallStep s) => "falling.step." + Id(s) + ".little";
        public static string GoodKey(FallStep s) => "falling.good." + Id(s);
        public static string WrongKey(string id) => "falling.wrong." + id;
        public static string OptionKey(string id) => "falling.opt." + id;
        public const string QuestionSkis = "falling.ask.skis";

        public static int Stars(int firstTryRight) => StarRules.Compute(firstTryRight, Steps.Length);
        public static int StepIndex(FallStep s) => Array.IndexOf(Steps, s);
    }
}
