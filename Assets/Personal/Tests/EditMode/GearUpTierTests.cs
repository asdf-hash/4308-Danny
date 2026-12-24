using System.Collections.Generic;
using NUnit.Framework;

namespace SkiSafe.Tests
{
    /// <summary>Gear Up tiers: Little = pairs (one good, one bad), Big = full rack with every red herring; scoring.</summary>
    public class GearUpTierTests
    {
        [Test]
        public void Little_Pairs_AreOneGoodOneBad_AndUnique()
        {
            var seen = new HashSet<string>();
            foreach (var (good, bad) in GearUpRules.Pairs)
            {
                Assert.IsTrue(GearUpRules.IsGood(good), good);
                Assert.IsFalse(GearUpRules.IsGood(bad), bad);
                Assert.GreaterOrEqual(GearUpRules.IndexOf(bad), 0, bad);
                Assert.IsTrue(seen.Add(good) && seen.Add(bad), "item in two pairs");
            }
            Assert.AreEqual(AgeTierRules.ChoiceCount(AgeTier.Little), 2, "a pair is the Little choice count");
        }

        [Test]
        public void Little_EveryRedHerringHasAPair()
        {
            foreach (var i in GearUpRules.Items)
            {
                if (i.good) continue;
                Assert.IsTrue(System.Array.Exists(GearUpRules.Pairs, p => p.bad == i.id), i.id + " has no pair");
            }
        }

        [Test]
        public void Little_RackStartsWithFirstPair_UnpairedGoodsArePreWorn()
        {
            var rack = GearUpRules.RackAtStart(AgeTier.Little);
            CollectionAssert.AreEquivalent(new[] { GearUpRules.Pairs[0].good, GearUpRules.Pairs[0].bad }, rack);
            var unpaired = GearUpRules.Unpaired();
            Assert.AreEqual(GearUpRules.GoodCount - GearUpRules.Pairs.Length - GearUpRules.LittleLeftOut.Length, unpaired.Count);
            CollectionAssert.DoesNotContain(unpaired, "skis");
            CollectionAssert.DoesNotContain(unpaired, "poles");
            foreach (var id in unpaired) Assert.IsTrue(GearUpRules.IsGood(id));
            Assert.AreEqual(GearUpRules.Pairs.Length, GearUpRules.RoundCount(AgeTier.Little));
        }

        [Test]
        public void Big_FullRack_AllRedHerrings()
        {
            var rack = GearUpRules.RackAtStart(AgeTier.Big);
            Assert.AreEqual(GearUpRules.Items.Length, rack.Count);
            int bad = 0;
            foreach (var id in rack) if (!GearUpRules.IsGood(id)) bad++;
            Assert.AreEqual(5, bad);
            Assert.AreEqual(1, GearUpRules.RoundCount(AgeTier.Big));
        }

        [Test]
        public void Big_Scoring_MatchesOriginal_MinOneStar()
        {
            int n = GearUpRules.GoodCount;
            Assert.AreEqual(3, GearUpRules.BigStars(GearUpRules.BigPoints(n, 0, n), n));
            Assert.AreEqual(3, GearUpRules.BigStars(GearUpRules.BigPoints(n, 2, n), n));   // 1000/1100 = 0.91
            Assert.AreEqual(2, GearUpRules.BigStars(GearUpRules.BigPoints(n, 3, n), n));   // 950/1100 = 0.86
            Assert.AreEqual(1, GearUpRules.BigStars(GearUpRules.BigPoints(0, 5, n), n));
            Assert.AreEqual(2, GearUpRules.BigStars(GearUpRules.BigPoints(n / 2, 1, n), n));   // half done, one slip: 2
            Assert.AreEqual(0, GearUpRules.BigPoints(0, 5, n));
        }

        [Test]
        public void Little_Scoring_UsesSharedStarRule()
        {
            int pairs = GearUpRules.Pairs.Length;
            Assert.AreEqual(3, GearUpRules.LittleStars(pairs));
            Assert.AreEqual(StarRules.Compute(3, pairs), GearUpRules.LittleStars(3));
            Assert.AreEqual(1, GearUpRules.LittleStars(0));
        }
    }
}
