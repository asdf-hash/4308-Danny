using System;
using System.Collections.Generic;

namespace SkiSafe
{
    /// <summary>
    /// The logic of one freeze-and-choose question (no Unity UI, so it can be tested): picks the shown options
    /// (the right one plus distractors, 2 or 4 from the age tier), shuffles them, and judges picks.
    /// A wrong pick is greyed out and the kid tries again until right.
    /// </summary>
    public class ChoiceRound
    {
        public readonly ChoiceOption Right;
        public readonly List<ChoiceOption> Options = new List<ChoiceOption>();
        readonly HashSet<string> wrongPicked = new HashSet<string>();

        public int WrongPicks => wrongPicked.Count;
        public bool Done { get; private set; }
        public bool RightFirstTry => Done && wrongPicked.Count == 0;

        public ChoiceRound(ChoiceOption right, IList<ChoiceOption> distractors, int count, Random rng = null)
        {
            if (right == null) throw new ArgumentNullException(nameof(right));
            Right = right;
            rng = rng ?? new Random();
            var pool = new List<ChoiceOption>();
            if (distractors != null)
                foreach (var d in distractors)
                    if (d != null && d.id != right.id && !pool.Exists(p => p.id == d.id)) pool.Add(d);
            Shuffle(pool, rng);
            int want = Math.Max(2, count);
            Options.Add(right);
            for (int i = 0; i < pool.Count && Options.Count < want; i++) Options.Add(pool[i]);
            Shuffle(Options, rng);
        }

        public ChoiceRound(ChoiceOption right, IList<ChoiceOption> distractors, AgeTier tier, Random rng = null)
            : this(right, distractors, AgeTierRules.ChoiceCount(tier), rng) { }

        public bool IsRight(string id) => id == Right.id;
        public bool WasPicked(string id) => wrongPicked.Contains(id);

        /// <summary>Judges a pick. Unknown ids, repeat wrong picks and picks after the round is done change nothing.</summary>
        public ChoiceResult Pick(string id)
        {
            if (Done) return ChoiceResult.Ignored;
            if (!Options.Exists(o => o.id == id)) return ChoiceResult.Ignored;
            if (IsRight(id)) { Done = true; return ChoiceResult.Right; }
            return wrongPicked.Add(id) ? ChoiceResult.Wrong : ChoiceResult.Ignored;
        }

        static void Shuffle<T>(IList<T> list, Random rng)
        {
            for (int i = list.Count - 1; i > 0; i--)
            {
                int j = rng.Next(i + 1);
                (list[i], list[j]) = (list[j], list[i]);
            }
        }
    }
}
