using System;

namespace SkiSafe
{
    /// <summary>
    /// The steps of lesson 2 (Falling &amp; getting up), in story order. Not every tier has every step
    /// (<see cref="FallRules.StepsFor"/>): Little loses one ski in the fall, Big loses both.
    /// </summary>
    public enum FallStep { Sit, Skis, PushUp, SkiOne, ClearBootOne, StepInOne, SkiTwo, ClearBootTwo, StepInTwo, MoveAside }

    /// <summary>
    /// Lesson 2 data without Unity. Story: tip over to the side and sit; skis across the hill below you; push up;
    /// a ski came off, so put it back on (the ski still on across the hill, stand on that downhill leg, the loose ski
    /// ABOVE you, across the hill too, knock the snow off the boot, step in: toe in, heel down); move to the side.
    /// <list type="bullet">
    /// <item>Little (one ski off, the uphill/left one): Sit, Skis, PushUp, SkiTwo (where does the loose ski go?),
    /// ClearBootTwo, StepInTwo, MoveAside.</item>
    /// <item>Big (both off; the feet swing across the hill automatically after the fall): Sit, PushUp, SkiOne (which
    /// way does the first ski go, under the downhill foot?), ClearBootOne, StepInOne, SkiTwo (where does the second
    /// go?), ClearBootTwo, StepInTwo, MoveAside.</item>
    /// </list>
    /// Each step is answered one of two ways (highlight rule): <b>picture tiles</b> (<see cref="UsesTiles"/>; real
    /// choices that in-world decoys would make confusing: Skis, Big's Sit, SkiOne, SkiTwo; Little 2 tiles, Big 4)
    /// or a <b>world highlight</b> (one glowing target, <see cref="CueAtStart"/>: Little's Sit, PushUp, the step-ins on
    /// the loose ski itself, the clear-the-boot ring round the free boot, MoveAside; Big's MoveAside adds the trail-middle disc). Ids = CSV
    /// <c>falling.opt.&lt;id&gt;</c> / <c>falling.wrong.&lt;id&gt;</c>. Stars = first-try steps of the tier's list.
    /// </summary>
    public static class FallRules
    {
        public const string Lesson = "falling";

        /// <summary>Every step in story order (the union of both tiers).</summary>
        public static readonly FallStep[] Steps =
        {
            FallStep.Sit, FallStep.Skis, FallStep.PushUp, FallStep.SkiOne, FallStep.ClearBootOne, FallStep.StepInOne,
            FallStep.SkiTwo, FallStep.ClearBootTwo, FallStep.StepInTwo, FallStep.MoveAside,
        };

        static readonly FallStep[] LittleSteps =
            { FallStep.Sit, FallStep.Skis, FallStep.PushUp, FallStep.SkiTwo, FallStep.ClearBootTwo, FallStep.StepInTwo, FallStep.MoveAside };
        static readonly FallStep[] BigSteps =
        {
            FallStep.Sit, FallStep.PushUp, FallStep.SkiOne, FallStep.ClearBootOne, FallStep.StepInOne,
            FallStep.SkiTwo, FallStep.ClearBootTwo, FallStep.StepInTwo, FallStep.MoveAside,
        };

        public static FallStep[] StepsFor(AgeTier tier) => tier == AgeTier.Little ? LittleSteps : BigSteps;

        /// <summary>Skis that come off in the fall: Little the uphill (left) one, Big both.</summary>
        public static bool LosesRightSki(AgeTier tier) => tier == AgeTier.Big;

        public const string Side = "side", Forward = "forward", StayStanding = "stay_standing", SitBack = "sit_back";
        public const string AcrossBelow = "across_below", Downhill = "downhill", AcrossAbove = "across_above", Crossed = "crossed";
        public const string Hands = "hands";
        // first ski (Big): under the downhill foot, across the hill
        public const string FirstAcross = "first_across", FirstDownhill = "first_downhill", FirstUphill = "first_uphill", FirstAbove = "first_above";
        public const string ClearFirst = "clear_boot_one", StepInFirst = "step_in_one";
        // the loose / second ski: above you, across the hill
        public const string LooseAbove = "loose_above", LooseBelow = "loose_below", LooseDownhill = "loose_downhill", LooseCrossed = "loose_crossed";
        public const string ClearSecond = "clear_boot_two", StepInSecond = "step_in_two";
        public const string TrailSide = "trail_side", TrailMiddle = "trail_middle";

        static readonly string[][] Options =
        {
            new[] { Side, Forward, StayStanding, SitBack },
            new[] { AcrossBelow, Downhill, AcrossAbove, Crossed },
            new[] { Hands },
            new[] { FirstAcross, FirstDownhill, FirstUphill, FirstAbove },
            new[] { ClearFirst },
            new[] { StepInFirst },
            new[] { LooseAbove, LooseBelow, LooseDownhill, LooseCrossed },
            new[] { ClearSecond },
            new[] { StepInSecond },
            new[] { TrailSide, TrailMiddle },
        };

        /// <summary>Every option / target id (for the string-table test).</summary>
        public static readonly string[] AllIds =
        {
            Side, Forward, StayStanding, SitBack, AcrossBelow, Downhill, AcrossAbove, Crossed, Hands,
            FirstAcross, FirstDownhill, FirstUphill, FirstAbove, ClearFirst, StepInFirst,
            LooseAbove, LooseBelow, LooseDownhill, LooseCrossed, ClearSecond, StepInSecond, TrailSide, TrailMiddle,
        };

        /// <summary>Ids that can appear as picture tiles (rendered once at load, whatever the tier).</summary>
        public static readonly string[] TileIds =
        {
            Side, Forward, StayStanding, SitBack, AcrossBelow, Downhill, AcrossAbove, Crossed,
            FirstAcross, FirstDownhill, FirstUphill, FirstAbove, LooseAbove, LooseBelow, LooseDownhill, LooseCrossed,
        };

        public static string Id(FallStep s)
        {
            switch (s)
            {
                case FallStep.Sit: return "sit";
                case FallStep.Skis: return "skis";
                case FallStep.PushUp: return "push";
                case FallStep.SkiOne: return "ski_one";
                case FallStep.ClearBootOne: return "clear_boot_one";
                case FallStep.StepInOne: return "step_in_one";
                case FallStep.SkiTwo: return "ski_two";
                case FallStep.ClearBootTwo: return "clear_boot_two";
                case FallStep.StepInTwo: return "step_in_two";
                default: return "aside";
            }
        }

        /// <summary>A step's options, right answer first.</summary>
        public static string[] AllOptions(FallStep s) => Options[StepIndex(s)];

        public static string Right(FallStep s) => Options[StepIndex(s)][0];

        /// <summary>Picture tiles: skis, Big's sit, and where each ski goes when putting skis back on.</summary>
        public static bool UsesTiles(FallStep s, AgeTier tier) =>
            s == FallStep.Skis || s == FallStep.SkiOne || s == FallStep.SkiTwo || (s == FallStep.Sit && tier == AgeTier.Big);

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

        /// <summary>Little: the right tile glows after a wrong tile pick (with 2 tiles that is the only one left).</summary>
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

        public static int Stars(int firstTryRight, AgeTier tier) => StarRules.Compute(firstTryRight, StepsFor(tier).Length);
        public static int StepIndex(FallStep s) => Array.IndexOf(Steps, s);
    }
}
