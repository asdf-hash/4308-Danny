using UnityEngine;

namespace SkiSafe
{
    /// <summary>
    /// Keeps a solved limb bone from rolling about its own length further than skin can follow (the sleeve wrings).
    /// Same swing-twist split as the play-mode joint probe. Pure.
    /// </summary>
    public static class TwistLimit
    {
        /// <summary><paramref name="now"/> with its roll about <paramref name="axis"/>, measured from <paramref name="reference"/> (where <paramref name="axis"/> is the bone's length, world), held within ± <paramref name="max"/>.</summary>
        public static Quaternion Clamp(Quaternion now, Quaternion reference, Vector3 axis, float max)
        {
            axis.Normalize();
            var q = now * Quaternion.Inverse(reference);
            float twist = Mathf.DeltaAngle(0f, 2f * Mathf.Atan2(Vector3.Dot(new Vector3(q.x, q.y, q.z), axis), q.w) * Mathf.Rad2Deg);
            if (Mathf.Abs(twist) <= max) return now;
            var swing = q * Quaternion.Inverse(Quaternion.AngleAxis(twist, axis));
            return swing * Quaternion.AngleAxis(Mathf.Clamp(twist, -max, max), axis) * reference;
        }
    }
}
