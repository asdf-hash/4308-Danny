using System.Collections.Generic;
using NUnit.Framework;

namespace SkiSafe.Tests
{
    public class ChoiceRoundTests
    {
        static ChoiceOption O(string id) => new ChoiceOption(id);
        static readonly List<ChoiceOption> Distractors = new List<ChoiceOption> { O("hat"), O("cap"), O("hood"), O("scarf"), O("cap") };

        [TestCase(AgeTier.Little, 2)]
        [TestCase(AgeTier.Big, 4)]
        public void OptionCount_FollowsTier(AgeTier tier, int want)
        {
            var r = new ChoiceRound(O("helmet"), Distractors, tier, new System.Random(3));
            Assert.AreEqual(want, r.Options.Count);
            Assert.IsTrue(r.Options.Exists(o => o.id == "helmet"), "right answer always shown");
            var ids = new HashSet<string>();
            foreach (var o in r.Options) Assert.IsTrue(ids.Add(o.id), "no duplicate " + o.id);
        }

        [Test]
        public void FewDistractors_ShowsWhatExists()
        {
            var r = new ChoiceRound(O("helmet"), new List<ChoiceOption> { O("hat") }, 4);
            Assert.AreEqual(2, r.Options.Count);
        }

        [Test]
        public void RightAnswerPosition_IsShuffled()
        {
            var positions = new HashSet<int>();
            for (int seed = 0; seed < 40; seed++)
            {
                var r = new ChoiceRound(O("helmet"), Distractors, 4, new System.Random(seed));
                positions.Add(r.Options.FindIndex(o => o.id == "helmet"));
            }
            Assert.Greater(positions.Count, 2);
        }

        [Test]
        public void RightFirstTry()
        {
            var r = new ChoiceRound(O("helmet"), Distractors, 4, new System.Random(1));
            Assert.AreEqual(ChoiceResult.Right, r.Pick("helmet"));
            Assert.IsTrue(r.Done);
            Assert.IsTrue(r.RightFirstTry);
            Assert.AreEqual(ChoiceResult.Ignored, r.Pick("helmet"), "after done");
        }

        [Test]
        public void WrongThenRight_NotFirstTry_RepeatWrongIgnored()
        {
            var r = new ChoiceRound(O("helmet"), Distractors, 4, new System.Random(1));
            string wrong = r.Options.Find(o => o.id != "helmet").id;
            Assert.AreEqual(ChoiceResult.Wrong, r.Pick(wrong));
            Assert.AreEqual(ChoiceResult.Ignored, r.Pick(wrong), "same wrong twice counts once");
            Assert.AreEqual(ChoiceResult.Ignored, r.Pick("not-shown"));
            Assert.IsFalse(r.Done);
            Assert.AreEqual(ChoiceResult.Right, r.Pick("helmet"));
            Assert.IsFalse(r.RightFirstTry);
            Assert.AreEqual(1, r.WrongPicks);

            var tally = new StarTally();
            tally.Record(r);
            Assert.AreEqual(0, tally.FirstTryRight);
            Assert.AreEqual(1, tally.WrongPicks);
        }

        [Test]
        public void DistractorEqualToRight_IsDropped()
        {
            var r = new ChoiceRound(O("helmet"), new List<ChoiceOption> { O("helmet"), O("hat") }, 4);
            Assert.AreEqual(2, r.Options.Count);
        }
    }
}
