using System;

namespace SkiSafe
{
    /// <summary>The steps of lesson 4 (Getting off the lift). The glide down the ramp happens by itself after Stand.</summary>
    public enum LiftOffStep { Bar, Stand, Clear }

    /// <summary>
    /// Lesson 4 data without Unity: steps, answer ids, timing judges, which step is a freeze-and-choose, string keys,
    /// stars. Ids double as CSV keys: <c>lift_off.opt.&lt;id&gt;</c> (label) and <c>lift_off.wrong.&lt;id&gt;</c>.
    /// Little: raise the bar when the instructor says (at the sign), STAND when the skis touch (the chair waits at the
    /// unload point, the instructor says "now"), glide, then tap the glowing spot at the side (not the spot in the
    /// chairs' way). Big: raise the bar once past the "raise the bar" sign (earlier = wrong), STAND when the skis
    /// touch, glide, then a freeze-and-choose: move clear of the ramp. No timer: the chair waits.
    /// </summary>
    public static class LiftOffRules
    {
        public const string Lesson = "lift_off";

        static readonly LiftOffStep[] AllSteps = { LiftOffStep.Bar, LiftOffStep.Stand, LiftOffStep.Clear };
        public static LiftOffStep[] Steps(AgeTier tier) => AllSteps;

        public const string BarUp = "bar_up", BarEarly = "bar_early", Stand = "stand", StandEarly = "stand_early";
        public const string MoveClear = "move_clear", StopBottom = "stop_bottom", WaitRamp = "wait_ramp", FollowChair = "follow_chair";

        /// <summary>Wrong answers the lesson can get (each has a <c>lift_off.wrong.&lt;id&gt;</c> line).</summary>
        public static readonly string[] WrongIds = { BarEarly, StandEarly, StopBottom, WaitRamp, FollowChair };
        /// <summary>Options of the Big "where now?" question (each has a <c>lift_off.opt.&lt;id&gt;</c> label).</summary>
        public static readonly string[] ClearOptions = { MoveClear, StopBottom, WaitRamp, FollowChair };

        public const float BigHintSeconds = 8f;
        /// <summary>A bar tap counts when the chair is at most this far (m) before the sign (or past it).</summary>
        public const float BarWindow = 0.5f;
        /// <summary>A STAND tap counts when the skis are at most this far (m) from touching the deck (or touching).</summary>
        public const float StandWindow = 0.3f;

        public static string Id(LiftOffStep s) => s == LiftOffStep.Bar ? "bar" : s == LiftOffStep.Stand ? "stand" : "clear";

        public static string Right(LiftOffStep s) => s == LiftOffStep.Bar ? BarUp : s == LiftOffStep.Stand ? Stand : MoveClear;

        public static string[] Decoys(LiftOffStep s, AgeTier tier)
        {
            switch (s)
            {
                case LiftOffStep.Bar: return new[] { BarEarly };
                case LiftOffStep.Stand: return new[] { StandEarly };
                default: return tier == AgeTier.Big ? new[] { StopBottom, WaitRamp, FollowChair } : new[] { StopBottom };
            }
        }

        public static bool UsesFreeze(LiftOffStep s, AgeTier tier) => s == LiftOffStep.Clear && tier == AgeTier.Big;

        /// <summary>Little: the instructor points at the answer as the step starts (Bar / Stand: when the moment comes).</summary>
        public static bool CueAtStart(LiftOffStep s, AgeTier tier) => tier == AgeTier.Little && s == LiftOffStep.Clear;

        /// <summary>A bar tap with the chair this far (m) before the sign (≤ 0 = past it).</summary>
        public static string JudgeBar(float metresBeforeSign) => metresBeforeSign <= BarWindow ? BarUp : BarEarly;

        /// <summary>A STAND tap with the skis this far (m) from touching the deck (≤ 0 = touching).</summary>
        public static string JudgeStand(float metresBeforeTouch) => metresBeforeTouch <= StandWindow ? Stand : StandEarly;

        static string TierSuffix(AgeTier tier) => tier == AgeTier.Little ? ".little" : ".big";
        public static string PromptKey(LiftOffStep s, AgeTier tier) => "lift_off.step." + Id(s) + TierSuffix(tier);
        /// <summary>The fuller prompt said with Big's late hint.</summary>
        public static string HelpKey(LiftOffStep s) => "lift_off.step." + Id(s) + ".little";
        public static string GoodKey(LiftOffStep s, AgeTier tier) => "lift_off.good." + Id(s) + TierSuffix(tier);
        public static string WrongKey(string id) => "lift_off.wrong." + id;
        public static string OptionKey(string id) => "lift_off.opt." + id;
        public const string QuestionClear = "lift_off.ask.clear";
        public const string BarNowKey = "lift_off.coach.bar_now";
        public const string StandNowKey = "lift_off.coach.stand_now";

        public static int Stars(int firstTryRight, AgeTier tier) => StarRules.Compute(firstTryRight, Steps(tier).Length);
        public static int StepIndex(LiftOffStep s, AgeTier tier) => Array.IndexOf(Steps(tier), s);
    }
}
