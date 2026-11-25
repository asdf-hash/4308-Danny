using System;

namespace SkiSafe
{
    /// <summary>
    /// Parent gate question: two-digit × two-digit multiplication (plan: hard enough to stop a 10-year-old).
    /// Operands 12–19 keep it doable for a parent in their head (products 144–361, never a square).
    /// </summary>
    public struct GateProblem
    {
        public const int MinOperand = 12;
        public const int MaxOperand = 19;

        public int a, b;
        public int Answer => a * b;

        public static GateProblem Next(Random rng)
        {
            rng = rng ?? new Random();
            int a = rng.Next(MinOperand, MaxOperand + 1);
            int b;
            do b = rng.Next(MinOperand, MaxOperand + 1); while (b == a);
            return new GateProblem { a = a, b = b };
        }

        public bool Check(int answer) => answer == Answer;

        /// <summary>Checks typed digits (keypad input). Empty or non-numeric is wrong.</summary>
        public bool Check(string digits) => int.TryParse(digits, out int v) && Check(v);

        public override string ToString() => a + " × " + b;
    }
}
