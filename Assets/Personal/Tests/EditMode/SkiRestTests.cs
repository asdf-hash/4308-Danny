using NUnit.Framework;
using UnityEngine;

namespace SkiSafe.Tests
{
    /// <summary>A straight ski resting on the top station's deck / ramp / yard (<see cref="LiftTopGeo.SkiRest"/>).</summary>
    public class SkiRestTests
    {
        const float Half = 0.6f;

        [Test]
        public void Flat_RestsOnTheSurface()
        {
            LiftTopGeo.SkiRest(LiftTopGeo.RampTopZ + 2f, Half, out float y, out float p);
            Assert.AreEqual(LiftTopGeo.DeckY, y, 1e-4f);
            Assert.AreEqual(0f, p, 1e-3f);
            LiftTopGeo.SkiRest(LiftTopGeo.RampBottomZ - 2f, Half, out y, out p);
            Assert.AreEqual(LiftTopGeo.YardY, y, 1e-4f);
        }

        [Test]
        public void MidRamp_FollowsTheRamp()
        {
            float z = (LiftTopGeo.RampTopZ + LiftTopGeo.RampBottomZ) * 0.5f;
            LiftTopGeo.SkiRest(z, Half, out float y, out float p);
            Assert.AreEqual(LiftTopGeo.GroundY(z), y, 1e-3f);
            Assert.AreEqual(LiftTopGeo.RampPitchDeg, p, 0.1f);
        }

        [Test]
        public void NeverSinks_AndHeightIsContinuous()
        {
            float lastY = LiftTopGeo.DeckY;
            for (float z = LiftTopGeo.RampTopZ + 2f; z > LiftTopGeo.RampBottomZ - 2f; z -= 0.01f)
            {
                LiftTopGeo.SkiRest(z, Half, out float y, out float p);
                Assert.GreaterOrEqual(y + 1e-4f, LiftTopGeo.GroundY(z), "centre in the ground at z " + z);
                // tip and tail on or above the ground
                float s = Mathf.Tan(p * Mathf.Deg2Rad);
                foreach (float dz in new[] { -Half, Half })
                    Assert.GreaterOrEqual(y + s * dz + 1e-4f, LiftTopGeo.GroundY(z + dz), "ski end in the ground at z " + z);
                // the pitch flips as the centre passes the ramp's top edge (the lesson springs it); the height never jumps
                Assert.Less(Mathf.Abs(y - lastY), 0.01f, "height jumped at z " + z);
                lastY = y;
            }
        }
    }
}
