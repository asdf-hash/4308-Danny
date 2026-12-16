using UnityEngine;

namespace SkiSafe.Tests
{
    /// <summary>Pure angle maths for <see cref="JointChecks"/> (unit-tested in JointMathTests).</summary>
    public static class JointMath
    {
        /// <summary>Wraps to (−180, 180].</summary>
        public static float Wrap(float deg)
        {
            deg %= 360f;
            if (deg > 180f) deg -= 360f;
            else if (deg <= -180f) deg += 360f;
            return deg;
        }

        /// <summary>Unity euler angles (pitch about x, yaw about y, roll about z; Y·X·Z order) wrapped to ±180.</summary>
        public static Vector3 Euler(Quaternion q)
        {
            Vector3 e = q.eulerAngles;
            return new Vector3(Wrap(e.x), Wrap(e.y), Wrap(e.z));
        }

        /// <summary>Swing (degrees the axis moves) and twist (signed degrees about the axis) of a rotation; q = swing · twist.</summary>
        public static void SwingTwist(Quaternion q, Vector3 axis, out float swing, out float twist)
        {
            axis.Normalize();
            swing = Vector3.Angle(axis, q * axis);
            twist = Wrap(2f * Mathf.Atan2(Vector3.Dot(new Vector3(q.x, q.y, q.z), axis), q.w) * Mathf.Rad2Deg);
        }

        /// <summary>
        /// Signed flexion of a hinge: the angle between the upper and lower bone, positive when the hinge axis (upper × lower)
        /// points the same way as <paramref name="bindAxis"/> (the bind pose's bend), negative when it bends the other way
        /// (hyper-extension). Under ~2° the side is unknown, so it reads as flexion.
        /// </summary>
        public static float SignedFlex(Vector3 upper, Vector3 lower, Vector3 bindAxis)
        {
            float flex = Vector3.Angle(upper, lower);
            if (flex < 2f || bindAxis.sqrMagnitude < 1e-8f) return flex;
            return Vector3.Dot(Vector3.Cross(upper, lower), bindAxis) < 0f ? -flex : flex;
        }
    }
}
