using NUnit.Framework;

namespace SkiSafe.Tests
{
    public class ParentGateTests
    {
        [Test]
        public void Problems_AreTwoDigitTimesTwoDigit()
        {
            var rng = new System.Random(7);
            for (int i = 0; i < 500; i++)
            {
                var p = GateProblem.Next(rng);
                Assert.That(p.a, Is.InRange(10, 99));
                Assert.That(p.b, Is.InRange(10, 99));
                Assert.AreNotEqual(p.a, p.b, "no squares");
                Assert.AreEqual(p.a * p.b, p.Answer);
                Assert.GreaterOrEqual(p.Answer, 100, "answer has 3+ digits");
            }
        }

        [Test]
        public void Check_AcceptsOnlyTheProduct()
        {
            var p = new GateProblem { a = 13, b = 17 };
            Assert.IsTrue(p.Check(221));
            Assert.IsTrue(p.Check("221"));
            Assert.IsFalse(p.Check(220));
            Assert.IsFalse(p.Check(""));
            Assert.IsFalse(p.Check("abc"));
            Assert.IsFalse(p.Check(null));
            Assert.IsFalse(p.Check("30"), "sum is wrong");
        }

        [Test]
        public void Problems_Vary()
        {
            var rng = new System.Random(1);
            var seen = new System.Collections.Generic.HashSet<int>();
            for (int i = 0; i < 50; i++) seen.Add(GateProblem.Next(rng).Answer);
            Assert.Greater(seen.Count, 10);
        }
    }
}
