using System;
using System.Collections.Generic;

namespace SkiSafe
{
    /// <summary>
    /// Gear Up rules without Unity objects (unit-tested): which items exist, which belong on the slopes, the
    /// Little-tier pairs (one good, one bad item for the same body part) and both scoring rules.
    /// Item ids match <c>SlopeSmart.GearItems</c> and the string table keys <c>gear.&lt;id&gt;.name/.why</c>.
    /// </summary>
    public static class GearUpRules
    {
        public const string Lesson = "gearup";

        public struct Item
        {
            public string id;
            public bool good;
            public bool safety;
            public Item(string id, bool good, bool safety) { this.id = id; this.good = good; this.safety = safety; }
        }

        public static readonly Item[] Items =
        {
            new Item("helmet", true, true), new Item("goggles", true, true), new Item("ski_gloves", true, true),
            new Item("snow_pants", true, false), new Item("ski_boots", true, true), new Item("jacket", true, false),
            new Item("hand_warmers", true, false), new Item("ski_socks", true, false), new Item("skis", true, true),
            new Item("poles", true, true), new Item("neck_warmer", true, false),
            new Item("scarf", false, false), new Item("knit_mittens", false, false), new Item("wool_hat", false, false),
            new Item("jeans", false, false), new Item("sunglasses", false, false),
        };

        /// <summary>Little tier: one pair per round, good item first. Key "gearup.pair.&lt;good&gt;" is the instructor's question.</summary>
        public static readonly (string good, string bad)[] Pairs =
        {
            ("helmet", "wool_hat"), ("goggles", "sunglasses"), ("ski_gloves", "knit_mittens"),
            ("snow_pants", "jeans"), ("neck_warmer", "scarf"),
        };

        public static int IndexOf(string id) => Array.FindIndex(Items, i => i.id == id);
        public static bool IsGood(string id) { int i = IndexOf(id); return i >= 0 && Items[i].good; }

        public static int GoodCount
        {
            get { int n = 0; foreach (var i in Items) if (i.good) n++; return n; }
        }

        /// <summary>Little kids are not handed these at all: a pair of skis and poles to carry is too much for them.</summary>
        public static readonly string[] LittleLeftOut = { "skis", "poles" };

        /// <summary>Good items that are not in any pair (Little tier: the skier already wears them), less the ones left out.</summary>
        public static List<string> Unpaired()
        {
            var list = new List<string>();
            foreach (var i in Items)
            {
                if (!i.good || Array.IndexOf(LittleLeftOut, i.id) >= 0) continue;
                bool paired = false;
                foreach (var p in Pairs) if (p.good == i.id) paired = true;
                if (!paired) list.Add(i.id);
            }
            return list;
        }

        /// <summary>Items on the racks at the start: Big = all, Little = the first pair (later pairs come one at a time).</summary>
        public static List<string> RackAtStart(AgeTier tier)
        {
            var list = new List<string>();
            if (tier == AgeTier.Little) { list.Add(Pairs[0].good); list.Add(Pairs[0].bad); }
            else foreach (var i in Items) list.Add(i.id);
            return list;
        }

        public static int RoundCount(AgeTier tier) => tier == AgeTier.Little ? Pairs.Length : 1;

        // ───────────── scoring ─────────────

        public const int PointsPerItem = 100, WrongPenalty = 50, MissingPenalty = 50;

        /// <summary>Big tier: points (100 per good item, −50 per wrong try, −50 per good item left out).</summary>
        public static int BigPoints(int goodWorn, int wrongTries, int goodTotal)
        {
            int missing = goodTotal - goodWorn;
            return Math.Max(0, goodWorn * PointsPerItem - wrongTries * WrongPenalty - missing * MissingPenalty);
        }

        public static int BigStars(int points, int goodTotal)
        {
            // lenient (same idea as StarRules): 3 = near perfect (90% of the points), 1 = everything went wrong
            // (no points left), anything in between = 2
            float frac = goodTotal <= 0 ? 1f : points / (float)(goodTotal * PointsPerItem);
            return frac >= StarRules.ThreeStarShare ? 3 : points > 0 ? 2 : 1;
        }

        /// <summary>Little tier: shared star rule over the pairs (right on the first try per pair).</summary>
        public static int LittleStars(int pairsRightFirstTry) => StarRules.Compute(pairsRightFirstTry, Pairs.Length);

        public static string NameKey(string id) => "gear." + id + ".name";
        public static string WhyKey(string id) => "gear." + id + ".why";
        public static string PairKey(string goodId) => "gearup.pair." + goodId;
    }
}
