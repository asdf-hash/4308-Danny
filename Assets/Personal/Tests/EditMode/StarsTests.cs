using System.IO;
using NUnit.Framework;

namespace SkiSafe.Tests
{
    public class StarsTests
    {
        [TestCase(0, 0, 3)]
        [TestCase(4, 4, 3)]
        [TestCase(3, 4, 2)]
        [TestCase(2, 4, 2)]
        [TestCase(1, 4, 2)]
        [TestCase(1, 10, 1)]
        [TestCase(9, 10, 3)]
        [TestCase(8, 10, 2)]
        [TestCase(0, 4, 1)]
        [TestCase(0, 1, 1)]
        [TestCase(-2, 3, 1)]
        [TestCase(9, 3, 3)]
        public void Compute_GivesOneToThree(int right, int questions, int want)
        {
            Assert.AreEqual(want, StarRules.Compute(right, questions));
        }

        [Test]
        public void Compute_NeverBelowMinOrAboveMax()
        {
            for (int q = 0; q < 12; q++)
                for (int r = 0; r <= q; r++)
                {
                    int s = StarRules.Compute(r, q);
                    Assert.That(s, Is.InRange(StarRules.Min, StarRules.Max), r + "/" + q);
                }
        }

        [Test]
        public void Tally_CountsFirstTryOnly()
        {
            var t = new StarTally();
            t.Record(true);
            t.Record(false, 2);
            t.Record(true);
            Assert.AreEqual(3, t.Questions);
            Assert.AreEqual(2, t.FirstTryRight);
            Assert.AreEqual(2, t.WrongPicks);
            Assert.AreEqual(2, t.Stars);
        }

        static ProfileData Kid() => ProfileData.Create(new ProfileAvatar(AvatarAnimal.Fox, 0), AgeTier.Little, Lang.En);

        [Test]
        public void Award_StoresBestAndUnlocksAtThree()
        {
            var p = Kid();
            var a = Stars.Award(null, p, "gearup", 2);
            Assert.IsTrue(a.newBest);
            Assert.IsNull(a.unlocked);
            Assert.AreEqual(2, p.GetStars("gearup"));

            a = Stars.Award(null, p, "gearup", 1);
            Assert.IsFalse(a.newBest);
            Assert.AreEqual(2, a.best);
            Assert.AreEqual(2, p.GetStars("gearup"));

            a = Stars.Award(null, p, "gearup", 3);
            Assert.AreEqual(StarRules.UnlockFor("gearup"), a.unlocked);
            Assert.IsTrue(p.IsUnlocked(StarRules.UnlockFor("gearup")));

            a = Stars.Award(null, p, "gearup", 3);
            Assert.IsNull(a.unlocked, "unlock reported only once");
        }

        [Test]
        public void Award_ClampsToMinimumOne()
        {
            var p = Kid();
            var a = Stars.Award(null, p, "lift", 0);
            Assert.AreEqual(1, a.stars);
            Assert.AreEqual(1, p.GetStars("lift"));
        }

        [Test]
        public void Award_NoProfile_DoesNotThrow()
        {
            var a = Stars.Award(null, null, "lift", 3);
            Assert.AreEqual(3, a.stars);
            Assert.IsNull(a.unlocked);
        }

        [Test]
        public void Award_SavesToStore()
        {
            string dir = Path.Combine(Path.GetTempPath(), "SkiSafeStars_" + System.Guid.NewGuid().ToString("N"));
            try
            {
                var s = new ProfileStore(dir);
                s.Load();
                var p = s.Create(new ProfileAvatar(AvatarAnimal.Owl, 2), AgeTier.Big);
                Stars.Award(s, p, "help", 3);
                var again = new ProfileStore(dir);
                again.Load();
                Assert.AreEqual(3, again.Active.GetStars("help"));
                Assert.IsTrue(again.Active.IsUnlocked(StarRules.UnlockFor("help")));
            }
            finally { if (Directory.Exists(dir)) Directory.Delete(dir, true); }
        }

        [Test]
        public void ResetProgress_ClearsStarsAndUnlocksOnly()
        {
            var p = Kid();
            p.textOn = true;
            Stars.Award(null, p, "gearup", 3);
            p.ResetProgress();
            Assert.AreEqual(0, p.TotalStars());
            Assert.IsEmpty(p.unlocks);
            Assert.IsTrue(p.textOn);
            Assert.AreEqual(AvatarAnimal.Fox, p.avatar.animal);
        }
    }
}
