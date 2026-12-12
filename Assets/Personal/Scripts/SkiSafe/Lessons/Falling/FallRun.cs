using System.Collections.Generic;

namespace SkiSafe
{
    /// <summary>
    /// One play-through of lesson 2 (pure logic, unit-tested): the current step, answers from world taps
    /// (<see cref="Tap"/>) or picture tiles (<see cref="Record"/>), counting first-try steps for stars. A solved step does not move on by
    /// itself: the lesson plays the pose in the world, then calls <see cref="Advance"/>.
    /// </summary>
    public class FallRun
    {
        public readonly AgeTier Tier;
        public int Index { get; private set; }
        /// <summary>This tier's steps, in order (Little and Big lose different skis, so their lists differ).</summary>
        public readonly FallStep[] Steps;
        public FallStep Step => Steps[Index < Steps.Length ? Index : Steps.Length - 1];
        public bool Done { get; private set; }
        /// <summary>The right option was picked; waiting for the lesson's animation and <see cref="Advance"/>.</summary>
        public bool Solved { get; private set; }
        public int FirstTryRight { get; private set; }
        public int WrongThisStep { get; private set; }
        public readonly List<string> WrongIds = new List<string>();

        public FallRun(AgeTier tier) { Tier = tier; Steps = FallRules.StepsFor(tier); }

        public string Right => FallRules.Right(Step);
        public string[] Decoys => FallRules.Decoys(Step, Tier);

        /// <summary>World steps: whether a target with this id is on the snow now (tile steps answer via Record).</summary>
        public bool Shows(string id)
        {
            if (FallRules.UsesTiles(Step, Tier)) return false;
            if (id == Right) return true;
            foreach (var d in Decoys) if (d == id) return true;
            return false;
        }

        /// <summary>World steps: judges a tap on a target. Ignored when solved, done, or not shown.</summary>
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
            if (Index >= Steps.Length) { Done = true; return false; }
            return true;
        }

        public int Stars => FallRules.Stars(FirstTryRight, Tier);
    }
}
