using NUnit.Framework;
using UnityEngine;

namespace SkiSafe.Tests
{
    /// <summary>Posed hands stay inside what a wrist can do (bend off the forearm, roll about the hand's axis).</summary>
    public class HandLimitsTests
    {
        [Test]
        public void Bend_WithinReach_IsUnchanged()
        {
            var f = new Vector3(0, -0.3f, 1).normalized;
            Assert.AreEqual(f, HandLimits.Bend(Vector3.forward, f, false));
        }

        [Test]
        public void Bend_TooFar_TurnsTowardTheForearm()
        {
            var fore = Vector3.down;
            var r = HandLimits.Bend(fore, Vector3.up, false);
            Assert.AreEqual(HandLimits.MaxBend, Vector3.Angle(fore, r), 0.5f);
        }

        [Test]
        public void Bend_PlantedHand_IsLeftFlat()
        {
            var fore = new Vector3(0.1f, -1f, -0.45f).normalized;
            var fingers = new Vector3(0.8f, 0, 0.45f).normalized;
            Assert.AreEqual(fingers, HandLimits.Bend(fore, fingers, true));
        }

        [Test]
        public void Roll_IsClamped_AboutTheHandAxis()
        {
            var along = Vector3.up;
            var r = HandLimits.Roll(Vector3.forward, along, -Vector3.forward);   // asks for a 180° roll
            Assert.AreEqual(0f, Vector3.Dot(r, along), 1e-4f);
            Assert.AreEqual(HandLimits.MaxRoll, Vector3.Angle(Vector3.forward, r), 0.5f);
            var small = HandLimits.Roll(Vector3.forward, along, Quaternion.AngleAxis(30f, along) * Vector3.forward);
            Assert.AreEqual(30f, Vector3.Angle(Vector3.forward, small), 0.5f, "a small roll is kept");
        }
    }
}
