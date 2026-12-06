using System;

namespace SkiSafe
{
    /// <summary>The four steps of lesson 2 (Falling &amp; getting up), in order.</summary>
    public enum FallStep { Sit, Skis, PushUp, MoveAside }

    /// <summary>
    /// Lesson 2 data without Unity. Each step is answered one of two ways:
    /// <list type="bullet">
    /// <item><b>Picture tiles</b> (<see cref="UsesTiles"/>): a real choice where in-world decoys would confuse. Tiles
    /// show the kid in each candidate pose (FallSnapshots), right answer first in <see cref="AllOptions"/>; Little
    /// sees 2 tiles, Big 4. Skis (both tiers) and Sit (Big: fall forward / sit back are poses, not places).</item>
    /// <item><b>World highlight</b>: one clear target on the snow, glowing and pointed at when it's the only thing to
    /// do (<see cref="CueAtStart"/>): Sit (Little), Push up, Move aside. Big's move-aside adds the trail-middle disc,
    /// a choice that makes sense in the world (side of the trail vs the middle).</item>
    /// </list>
    /// Ids double as CSV keys: <c>falling.opt.&lt;id&gt;</c> (tile label) and <c>falling.wrong.&lt;id&gt;</c>.
    /// Stars count first-try right steps (lenient StarRules).
    /// </summary>
    public static class FallRules
    {
        public const string Lesson = "falling";

        public static readonly FallStep[] Steps = { FallStep.Sit, FallStep.Skis, FallStep.PushUp, FallStep.MoveAside };

        public const string Side = "side", Forward = "forward", StayStanding = "stay_standing", SitBack = "sit_back";
        public const string AcrossBelow = "across_below", Downhill = "downhill", AcrossAbove = "across_above", Crossed = "crossed";
        public const string Hands = "hands";
        public const string TrailSide = "trail_side", TrailMiddle = "trail_middle";

        static readonly string[][] Options =
        {
            new[] { Side, Forward, StayStanding, SitBack },
            new[] { AcrossBelow, Downhill, AcrossAbove, Crossed },
            new[] { Hands },
            new[] { TrailSide, TrailMiddle },
        };

        /// <summary>Every option / target id (for the string-table test).</summary>
        public static readonly string[] AllIds = { Side, Forward, StayStanding, SitBack, AcrossBelow, Downhill, AcrossAbove, Crossed, Hands, TrailSide, TrailMiddle };

        /// <summary>Ids that can appear as picture tiles (rendered once at load, whatever the tier).</summary>
        public static readonly string[] TileIds = { Side, Forward, StayStanding, SitBack, AcrossBelow, Downhill, AcrossAbove, Crossed };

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

        /// <summary>A step's options, right answer first.</summary>
        public static string[] AllOptions(FallStep s) => Options[StepIndex(s)];

        public static string Right(FallStep s) => Options[StepIndex(s)][0];

        /// <summary>Picture tiles instead of world targets: skis always, sit for Big.</summary>
        public static bool UsesTiles(FallStep s, AgeTier tier) => s == FallStep.Skis || (s == FallStep.Sit && tier == AgeTier.Big);

        /// <summary>Wrong options shown for the step: tiles = Little 1 / Big 3; world = only Big's trail-middle disc.</summary>
        public static string[] Decoys(FallStep s, AgeTier tier)
        {
            if (!UsesTiles(s, tier))
                return s == FallStep.MoveAside && tier == AgeTier.Big ? new[] { TrailMiddle } : new string[0];
            var all = Options[StepIndex(s)];
            int n = Math.Min(AgeTierRules.ChoiceCount(tier), all.Length) - 1;
            var d = new string[Math.Max(0, n)];
            Array.Copy(all, 1, d, 0, d.Length);
            return d;
        }

        /// <summary>World steps with a single target: glow and point at it as the step starts.</summary>
        public static bool CueAtStart(FallStep s, AgeTier tier) => !UsesTiles(s, tier) && Decoys(s, tier).Length == 0;

        /// <summary>Little: the right tile glows after a wrong tile pick (world steps always cue the right target).</summary>
        public static bool CueTileAfterWrong(AgeTier tier) => tier == AgeTier.Little;

        /// <summary>The step an option belongs to.</summary>
        public static FallStep StepOf(string id)
        {
            for (int i = 0; i < Options.Length; i++) if (Array.IndexOf(Options[i], id) >= 0) return Steps[i];
            throw new ArgumentException("unknown falling option " + id);
        }

        /// <summary>Tile steps: the instructor's question.</summary>
        public static string QuestionKey(FallStep s) => "falling.ask." + Id(s);
        /// <summary>World steps: the instructor's prompt.</summary>
        public static string PromptKey(FallStep s, AgeTier tier) => "falling.step." + Id(s) + (tier == AgeTier.Little ? ".little" : ".big");
        public static string GoodKey(FallStep s) => "falling.good." + Id(s);
        public static string WrongKey(string id) => "falling.wrong." + id;
        public static string OptionKey(string id) => "falling.opt." + id;

        public static int Stars(int firstTryRight) => StarRules.Compute(firstTryRight, Steps.Length);
        public static int StepIndex(FallStep s) => Array.IndexOf(Steps, s);
    }
}
