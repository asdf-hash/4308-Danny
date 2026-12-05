using System.Collections.Generic;

namespace SkiSafe
{
    /// <summary>
    /// One play-through of lesson 2 (pure logic, unit-tested): the current step, judging taps, counting
    /// first-try steps for stars. A right tap does not move on by itself: the lesson plays the pose sequence and
    /// then calls <see cref="Advance"/>. Taps while waiting, on targets the step doesn't show, or after the end
    /// are ignored.
    /// </summary>
    public class FallRun
    {
        public readonly AgeTier Tier;
        public int Index { get; private set; }
        public FallStep Step => FallRules.Steps[Index < FallRules.Steps.Length ? Index : FallRules.Steps.Length - 1];
        public bool Done { get; private set; }
        /// <summary>The right target was picked; waiting for the lesson's animation and <see cref="Advance"/>.</summary>
        public bool Solved { get; private set; }
        public int FirstTryRight { get; private set; }
        public int WrongThisStep { get; private set; }
        public readonly List<string> WrongIds = new List<string>();

        public FallRun(AgeTier tier) { Tier = tier; }

        public string Right => FallRules.Right(Step);
        public string[] Decoys => FallRules.Decoys(Step, Tier);

        public bool Shows(string id)
        {
            if (id == Right) return true;
            foreach (var d in Decoys) if (d == id) return true;
            return false;
        }

        public ChoiceResult Tap(string id)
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

        /// <summary>Takes the result of a freeze-and-choose round as this step's answer.</summary>
        public void Record(ChoiceRound round)
        {
            if (Done || Solved || round == null || !round.Done) return;
            foreach (var o in round.Options)
                if (round.WasPicked(o.id)) { WrongThisStep++; WrongIds.Add(o.id); }
            Solved = true;
            if (WrongThisStep == 0) FirstTryRight++;
        }

        /// <summary>Moves to the next step after a solved one. Returns false when that was the last step (run done).</summary>
        public bool Advance()
        {
            if (Done || !Solved) return false;
            Solved = false;
            WrongThisStep = 0;
            Index++;
            if (Index >= FallRules.Steps.Length) { Done = true; return false; }
            return true;
        }

        public int Stars => FallRules.Stars(FirstTryRight);
    }
}
