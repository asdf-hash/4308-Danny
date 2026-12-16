using NUnit.Framework;
using UnityEngine;

namespace SkiSafe.Tests
{
    /// <summary>The angle maths behind the joint-limit probe: signs and axes must read as the limits table says.</summary>
    public class JointMathTests
    {
        [Test]
        public void Wrap_StaysWithin180()
        {
            Assert.AreEqual(-170f, JointMath.Wrap(190f), 1e-3f);
            Assert.AreEqual(170f, JointMath.Wrap(-190f), 1e-3f);
            Assert.AreEqual(180f, JointMath.Wrap(180f), 1e-3f);
            Assert.AreEqual(10f, JointMath.Wrap(730f), 1e-3f);
        }

        [Test]
        public void Euler_PitchIsNodForward_YawIsTurnRight()
        {
            // a head that nods forward (looks down) = + pitch; a turn to the right = + yaw
            Vector3 down = JointMath.Euler(Quaternion.FromToRotation(Vector3.forward, Vector3.down));
            Assert.AreEqual(90f, down.x, 0.01f);
            Vector3 right = JointMath.Euler(Quaternion.FromToRotation(Vector3.forward, Vector3.right));
            Assert.AreEqual(90f, right.y, 0.01f);
            Vector3 lean = JointMath.Euler(Quaternion.AngleAxis(20f, Vector3.right));   // up tips toward +z
            Assert.AreEqual(20f, lean.x, 0.01f);
            Assert.Greater((Quaternion.AngleAxis(20f, Vector3.right) * Vector3.up).z, 0f);
        }

        [Test]
        public void SwingTwist_SeparatesBendFromRoll()
        {
            var axis = Vector3.up;
            JointMath.SwingTwist(Quaternion.AngleAxis(50f, Vector3.up), axis, out float swing, out float twist);
            Assert.AreEqual(0f, swing, 0.01f); Assert.AreEqual(50f, twist, 0.01f);
            JointMath.SwingTwist(Quaternion.AngleAxis(-70f, Vector3.up), axis, out swing, out twist);
            Assert.AreEqual(0f, swing, 0.01f); Assert.AreEqual(-70f, twist, 0.01f);
            JointMath.SwingTwist(Quaternion.AngleAxis(35f, Vector3.right), axis, out swing, out twist);
            Assert.AreEqual(35f, swing, 0.01f); Assert.AreEqual(0f, twist, 0.01f);
            // swing then twist: both read back
            JointMath.SwingTwist(Quaternion.AngleAxis(35f, Vector3.right) * Quaternion.AngleAxis(40f, Vector3.up), axis, out swing, out twist);
            Assert.AreEqual(35f, swing, 0.01f); Assert.AreEqual(40f, twist, 0.01f);
        }

        [Test]
        public void SignedFlex_BendTheBindWayIsPositive_TheOtherWayIsHyperExtension()
        {
            // knee: thigh down-forward, shin down-back, bends about +x ... the bind pose's own bend defines "forward"
            Vector3 thigh = new Vector3(0, -1, 0.5f), shin = new Vector3(0, -1, -0.5f);
            Vector3 bindAxis = Vector3.Cross(thigh, shin);
            Assert.AreEqual(Vector3.Angle(thigh, shin), JointMath.SignedFlex(thigh, shin, bindAxis), 0.01f);
            // the same thigh with the shin swung forward of it instead = bent the other way
            Vector3 back = new Vector3(0, -1, 1.5f);
            Assert.Less(JointMath.SignedFlex(thigh, back, bindAxis), 0f);
            // straight = flexion 0, never negative noise
            Assert.AreEqual(0f, JointMath.SignedFlex(thigh, thigh, bindAxis), 0.01f);
        }
    }
}
