using System.Collections.Generic;
using NUnit.Framework;
using UnityEngine;

namespace SkiSafe.Tests
{
    public class LineVariantsTests
    {
        LocTable table;

        [SetUp]
        public void SetUp()
        {
            table = ScriptableObject.CreateInstance<LocTable>();
            table.SetEntries(new List<LocEntry>
            {
                new LocEntry { key = "p", en = "Good!" },
                new LocEntry { key = "p.alt1", en = "Nice!" },
                new LocEntry { key = "p.alt2", en = "Great!" },
                new LocEntry { key = "solo", en = "Only one" },
            });
            Loc.UseTable(table);
            LineVariants.Reset();
            LineVariants.Rng = new System.Random(1);
        }

        [TearDown]
        public void TearDown()
        {
            Loc.UseTable(null);
            Object.DestroyImmediate(table);
            LineVariants.Rng = new System.Random();
            LineVariants.Reset();
        }

        [Test]
        public void KeyWithoutAlternates_IsUnchanged()
        {
            Assert.AreEqual("solo", LineVariants.Pick("solo"));
            Assert.AreEqual("solo", LineVariants.Pick("solo"));
        }

        [Test]
        public void Alternates_AllUsed_NeverTwiceInARow()
        {
            CollectionAssert.AreEqual(new[] { "p", "p.alt1", "p.alt2" }, LineVariants.All("p"));
            var seen = new HashSet<string>();
            string prev = null;
            for (int i = 0; i < 60; i++)
            {
                var k = LineVariants.Pick("p");
                Assert.AreNotEqual(prev, k, "same line twice in a row");
                seen.Add(k); prev = k;
            }
            Assert.AreEqual(3, seen.Count);
        }
    }
}
