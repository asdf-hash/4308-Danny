namespace SkiSafe
{
    /// <summary>Counts questions and first-try right answers during one lesson run.</summary>
    public class StarTally
    {
        public int Questions { get; private set; }
        public int FirstTryRight { get; private set; }
        public int WrongPicks { get; private set; }

        /// <summary>Records one finished question.</summary>
        public void Record(bool rightFirstTry, int wrongPicks = 0)
        {
            Questions++;
            if (rightFirstTry) FirstTryRight++;
            WrongPicks += wrongPicks < 0 ? 0 : wrongPicks;
        }

        public void Record(ChoiceRound round) => Record(round.RightFirstTry, round.WrongPicks);

        public int Stars => StarRules.Compute(FirstTryRight, Questions);

        public void Reset() { Questions = 0; FirstTryRight = 0; WrongPicks = 0; }

        public override string ToString() => FirstTryRight + "/" + Questions + " first try -> " + Stars + " stars";
    }
}
