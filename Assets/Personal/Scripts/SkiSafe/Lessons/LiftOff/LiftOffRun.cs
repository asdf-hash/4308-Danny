using System.Collections.Generic;

namespace SkiSafe
{
    /// <summary>
    /// One play-through of lesson 4 (pure logic, unit-tested): current step, judging answers, first-try steps for
    /// stars. A right answer does not move on by itself: the lesson plays its motion, then calls <see cref="Advance"/>.
    /// Answers the step doesn't offer, while solved, or after the end are ignored.
    /// </summary>
    public class LiftOffRun
    {
        public readonly AgeTier Tier;
        readonly LiftOffStep[] steps;
        public int Index { get; private set; }
        public int Count => steps.Length;
        public LiftOffStep Step => steps[Index < steps.Length ? Index : steps.Length - 1];
        public bool Done { get; private set; }
        public bool Solved { get; private set; }
        public int FirstTryRight { get; private set; }
        public int WrongThisStep { get; private set; }
        public readonly List<string> WrongIds = new List<string>();

        public LiftOffRun(AgeTier tier) { Tier = tier; steps = LiftOffRules.Steps(tier); }

        public string Right => LiftOffRules.Right(Step);
        public string[] Decoys => LiftOffRules.Decoys(Step, Tier);

        public bool Shows(string id)
        {
            if (id == Right) return true;
            foreach (var d in Decoys) if (d == id) return true;
            return false;
        }

        public ChoiceResult Answer(string id)
        {
            if (Done || Solved || !Shows(id)) return ChoiceResult.Ignored;
            if (id == Right)
            {
                Solved = true;
                if (WrongThisStep == 0) FirstTryRight++;
                return ChoiceResult.Right;
            }
            WrongThisStep++;
            WrongIds.Add(id);
            return ChoiceResult.Wrong;
        }

        /// <summary>Takes a finished freeze-and-choose round as this step's answer.</summary>
        public void Record(ChoiceRound round)
        {
            if (Done || Solved || round == null || !round.Done) return;
            foreach (var o in round.Options)
                if (round.WasPicked(o.id)) { WrongThisStep++; WrongIds.Add(o.id); }
            Solved = true;
            if (WrongThisStep == 0) FirstTryRight++;
        }

        /// <summary>Next step after a solved one; false when that was the last (run done).</summary>
        public bool Advance()
        {
            if (Done || !Solved) return false;
            Solved = false;
            WrongThisStep = 0;
            Index++;
            if (Index >= steps.Length) { Done = true; return false; }
            return true;
        }

        public int Stars => LiftOffRules.Stars(FirstTryRight, Tier);
    }
}
