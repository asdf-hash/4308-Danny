using System;

namespace SkiSafe
{
    /// <summary>The steps of lesson 3 (Getting on the lift). Warn is Big only; the run order is <see cref="LiftRules.Steps"/> (Poles, Line, ...).</summary>
    public enum LiftStep { Poles, LookBack, Sit, Warn, Bar, Line }   // Line appended later: values never shift, only the step lists order them

    /// <summary>
    /// Lesson 3 data without Unity: steps per tier, answer ids, which step is a freeze-and-choose, sit timing, string
    /// keys and stars. Ids double as CSV keys: <c>lift_on.opt.&lt;id&gt;</c> (label) and <c>lift_on.wrong.&lt;id&gt;</c>.
    /// Both start on the blue wait line beside the lane (out of the chairs' path) and hand over / hold the poles there;
    /// then the chair in front passes the load point empty and only after that the kid taps the red load line (slides
    /// in and turns, back to the next chair). Little: the instructor points at the passing chair, the red line glows
    /// once it has passed (earlier taps are ignored). Big: tapping before it has passed = <see cref="LineEarly"/>.
    /// Little: give the poles to the instructor (tap the glowing poles), LOOK BACK, SIT when the chair touches the
    /// legs, tap the glowing bar (the instructor warns and lowers it).
    /// Big: both poles in one hand (freeze-and-choose), LOOK BACK, SIT at the right moment, tap the "bar coming
    /// down" warning (freeze-and-choose), then the bar.
    /// Sit: the chair keeps moving. A tap inside <see cref="SitWindow"/> = the riders sit as it reaches them, without
    /// a stop. Missed (no tap before the chair is <see cref="SitBrakeAt"/> m away): the lift operator stops the chair
    /// at the legs and it waits; Little just gets "sit now", Big also gets <see cref="SitLate"/> (not first try).
    /// The lift pauses only while a choice panel is up and carries on at the same speed after it.
    /// </summary>
    public static class LiftRules
    {
        public const string Lesson = "lift_on";

        static readonly LiftStep[] LittleSteps = { LiftStep.Poles, LiftStep.Line, LiftStep.LookBack, LiftStep.Sit, LiftStep.Bar };
        static readonly LiftStep[] BigSteps = { LiftStep.Poles, LiftStep.Line, LiftStep.LookBack, LiftStep.Sit, LiftStep.Warn, LiftStep.Bar };

        public static LiftStep[] Steps(AgeTier tier) => tier == AgeTier.Little ? LittleSteps : BigSteps;

        public const string ToLine = "to_line", LineEarly = "line_early";
        public const string GivePoles = "give_poles", OneHand = "one_hand", StrapsOn = "straps_on", DragPoles = "drag_poles", PolesUp = "poles_up";
        public const string Look = "look_back", Sit = "sit", SitEarly = "sit_early", SitLate = "sit_late", Warn = "warn", Bar = "bar", BarEarly = "bar_early";
        public const string LeanReach = "lean_reach", StandReach = "stand_reach";

        /// <summary>Wrong answers the lesson can get (each has a <c>lift_on.wrong.&lt;id&gt;</c> line).</summary>
        public static readonly string[] WrongIds = { StrapsOn, DragPoles, PolesUp, SitEarly, SitLate, BarEarly, LineEarly, LeanReach, StandReach };
        /// <summary>Options of the Big poles question (each has a <c>lift_on.opt.&lt;id&gt;</c> label).</summary>
        public static readonly string[] PoleOptions = { OneHand, StrapsOn, DragPoles, PolesUp };
        /// <summary>Options of the Big "bar coming down" question.</summary>
        public static readonly string[] WarnOptions = { Warn, BarEarly, LeanReach, StandReach };

        /// <summary>Seconds without an answer before Big gets the instructor's cue.</summary>
        public const float BigHintSeconds = 8f;
        /// <summary>A SIT tap counts when the moving chair is at most this far (m, along the cable) from the legs (Little: longer, about 2.7 s at cruise; Big about 1.8 s).</summary>
        public const float SitWindowLittle = 3f, SitWindowBig = 2f;
        public static float SitWindow(AgeTier tier) => tier == AgeTier.Little ? SitWindowLittle : SitWindowBig;
        /// <summary>No SIT tap yet when the chair is this close: the operator brakes it to a stop at the legs (braking distance at cruise + a margin).</summary>
        public const float SitBrakeAt = 0.7f;
        /// <summary>The chair in front has passed the load point once its grip is this far (m, along the cable) beyond it (the whole chair clear of the kid's spot).</summary>
        public const float PassClear = 1f;

        public static string Id(LiftStep s)
        {
            switch (s)
            {
                case LiftStep.Line: return "line";
                case LiftStep.Poles: return "poles";
                case LiftStep.LookBack: return "look";
                case LiftStep.Sit: return "sit";
                case LiftStep.Warn: return "warn";
                default: return "bar";
            }
        }

        public static string Right(LiftStep s, AgeTier tier)
        {
            switch (s)
            {
                case LiftStep.Line: return ToLine;
                case LiftStep.Poles: return tier == AgeTier.Little ? GivePoles : OneHand;
                case LiftStep.LookBack: return Look;
                case LiftStep.Sit: return Sit;
                case LiftStep.Warn: return Warn;
                default: return Bar;
            }
        }

        static readonly string[] None = new string[0];

        public static string[] Decoys(LiftStep s, AgeTier tier)
        {
            bool big = tier == AgeTier.Big;
            switch (s)
            {
                case LiftStep.Poles: return big ? new[] { StrapsOn, DragPoles, PolesUp } : None;
                case LiftStep.Line: return big ? new[] { LineEarly } : None;   // Little: taps wait until the chair has passed
                case LiftStep.Sit: return new[] { SitEarly, SitLate };   // late = the lift had to stop (Big only; Little is never judged late)
                case LiftStep.Warn: return big ? new[] { BarEarly, LeanReach, StandReach } : None;
                default: return None;
            }
        }

        /// <summary>Big answers the choice steps (how to hold the poles, what to do before the bar) in a freeze-and-choose panel.</summary>
        public static bool UsesFreeze(LiftStep s, AgeTier tier) => (s == LiftStep.Poles || s == LiftStep.Warn) && tier == AgeTier.Big;

        /// <summary>Little: the instructor shows the answer as the step starts (Sit: when the chair touches the legs).</summary>
        public static bool CueAtStart(LiftStep s, AgeTier tier) => tier == AgeTier.Little && s != LiftStep.Sit;

        /// <summary>A SIT tap with the chair this far from the legs: <see cref="Sit"/> or <see cref="SitEarly"/>.</summary>
        public static string JudgeSit(float distanceToLegs, AgeTier tier) => distanceToLegs <= SitWindow(tier) ? Sit : SitEarly;

        /// <summary>Has the chair in front passed the load point? <paramref name="metresPast"/> = its grip beyond the load point (negative = still coming).</summary>
        public static bool ChairPassed(float metresPast) => metresPast >= PassClear;

        /// <summary>A tap on the red load line: right once the chair in front has passed, else <see cref="LineEarly"/>.</summary>
        public static string JudgeLine(bool previousChairPassed) => previousChairPassed ? ToLine : LineEarly;

        /// <summary>A tap on the bar: during Big's warn step it comes too early.</summary>
        public static string JudgeBar(LiftStep current) => current == LiftStep.Warn ? BarEarly : Bar;

        static string TierSuffix(AgeTier tier) => tier == AgeTier.Little ? ".little" : ".big";
        public static string PromptKey(LiftStep s, AgeTier tier) => "lift_on.step." + Id(s) + TierSuffix(tier);
        /// <summary>The fuller prompt said with Big's late hint (warn has no Little line).</summary>
        public static string HelpKey(LiftStep s) => "lift_on.step." + Id(s) + (s == LiftStep.Warn ? ".big" : ".little");
        public static string GoodKey(LiftStep s, AgeTier tier) => "lift_on.good." + Id(s) + TierSuffix(tier);
        public static string WrongKey(string id) => "lift_on.wrong." + id;
        public static string OptionKey(string id) => "lift_on.opt." + id;
        public const string QuestionPoles = "lift_on.ask.poles", QuestionWarn = "lift_on.ask.warn";
        public static string QuestionKey(LiftStep s) => s == LiftStep.Warn ? QuestionWarn : QuestionPoles;
        public const string SitNowKey = "lift_on.coach.sit_now";
        /// <summary>Little: the chair is coming and the sit window is open.</summary>
        public const string SitComingKey = "lift_on.coach.sit_coming";
        /// <summary>The bar is still up and the lift is slowing to a stop at the first tower.</summary>
        public const string BarSlowKey = "lift_on.coach.bar_slow";
        /// <summary>Little: the instructor points at the chair in front going by.</summary>
        public const string WaitPassKey = "lift_on.coach.wait_pass";

        public static int Stars(int firstTryRight, AgeTier tier) => StarRules.Compute(firstTryRight, Steps(tier).Length);
        public static int StepIndex(LiftStep s, AgeTier tier) => Array.IndexOf(Steps(tier), s);
    }
}
