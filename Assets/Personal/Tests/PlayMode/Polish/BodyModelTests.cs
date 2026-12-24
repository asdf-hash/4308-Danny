using System.Linq;
using NUnit.Framework;
using UnityEngine;

namespace SkiSafe.Tests
{
    /// <summary>The clipping shapes fit the characters the game uses: a new model with other bones or sizes must not slip out of them.</summary>
    public class BodyModelTests
    {
        static readonly string[] Parts =
        {
            "torso", "head", "thigh.L", "thigh.R", "shin.L", "shin.R", "boot.L", "boot.R",
            "upperarm.L", "upperarm.R", "forearm.L", "forearm.R", "mitt.L", "mitt.R",
        };

        [TestCase(KidModels.Boy)]
        [TestCase(KidModels.Girl)]
        [TestCase(KidModels.Coach)]
        public void Capsules_CoverTheWholeCharacter(string path)
        {
            var prefab = Resources.Load<GameObject>(path);
            Assert.IsNotNull(prefab, path);
            var go = Object.Instantiate(prefab);
            try
            {
                var b = new BodyModel("test", go.transform);
                Debug.Log("[SkiSafe] polish: " + path + " " + string.Join(" ", b.capsules.Select(c => c.name + "=" + c.r.ToString("F3"))));
                CollectionAssert.AreEquivalent(Parts, b.capsules.Select(c => c.name));
                var missed = b.uncovered.Where(u => !u.Key.StartsWith("ponytail")).Select(u => u.Key + " (" + u.Value + ")").ToList();
                Assert.IsEmpty(missed, "bones with skin but no clipping shape");
                foreach (var c in b.capsules) Assert.That(c.r, Is.InRange(0.02f, 0.3f), c.name + " radius");
                Assert.AreEqual(6, b.skiPoints.Count, "ski points");
            }
            finally { Object.DestroyImmediate(go); }
        }
    }
}
