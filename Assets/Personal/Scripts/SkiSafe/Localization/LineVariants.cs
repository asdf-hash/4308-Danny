using System.Collections.Generic;

namespace SkiSafe
{
    /// <summary>
    /// Random alternates for a spoken line (user: praise should vary). A key may have alternates in the string table
    /// named <c>&lt;key&gt;.alt1</c>, <c>&lt;key&gt;.alt2</c>, ... (each its own voice clip); <see cref="Pick"/> returns the
    /// key or one of its alternates at random, never the same one twice in a row for that key. Keys without
    /// alternates come back unchanged.
    /// </summary>
    public static class LineVariants
    {
        public const string Suffix = ".alt";
        public const int MaxAlternates = 9;

        /// <summary>Random source (tests replace it).</summary>
        public static System.Random Rng = new System.Random();

        static readonly Dictionary<string, string> last = new Dictionary<string, string>();

        /// <summary>The key itself plus every alternate present in the table, in order.</summary>
        public static List<string> All(string key)
        {
            var list = new List<string> { key };
            for (int i = 1; i <= MaxAlternates; i++)
            {
                var alt = key + Suffix + i;
                if (!Loc.Has(alt)) break;
                list.Add(alt);
            }
            return list;
        }

        public static string Pick(string key)
        {
            if (string.IsNullOrEmpty(key) || !Loc.Has(key + Suffix + "1")) return key;
            var options = All(key);
            if (last.TryGetValue(key, out var prev) && options.Count > 1) options.Remove(prev);
            var pick = options[Rng.Next(options.Count)];
            last[key] = pick;
            return pick;
        }

        /// <summary>Forgets the last picks (tests).</summary>
        public static void Reset() => last.Clear();
    }
}
