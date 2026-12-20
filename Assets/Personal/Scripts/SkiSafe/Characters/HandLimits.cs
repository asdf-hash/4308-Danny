using UnityEngine;

namespace SkiSafe
{
    /// <summary>
    /// Keeps posed hands inside what a wrist can do (the play-mode joint probe measures the same: wrist bend off the
    /// forearm's line ≤ 85°, roll ≤ ±90°). Used by the kid's pose rig and the instructor's arm IK. Pure.
    /// </summary>
    public static class HandLimits
    {
        /// <summary>Most the hand bends away from the forearm's line.</summary>
        public const float MaxBend = 75f;
        /// <summary>Most the hand rolls about its own axis away from the forearm's natural roll.</summary>
        public const float MaxRoll = 60f;   // the probe measures roll from a slightly different reference (~20° apart in the wave)

        /// <summary>
        /// Fingers (hand direction) bent at most <see cref="MaxBend"/> off the forearm direction <paramref name="fore"/>,
        /// turned toward the forearm. A hand planted flat on the snow is left alone: turning it toward the forearm would
        /// push the fingers into the snow, and turning it level about the forearm is a wrist roll instead (tried: 164°).
        /// </summary>
        public static Vector3 Bend(Vector3 fore, Vector3 fingers, bool planted)
        {
            if (planted || fore.sqrMagnitude < 1e-8f || Vector3.Angle(fore, fingers) <= MaxBend) return fingers;
            return Vector3.RotateTowards(fore.normalized, fingers, MaxBend * Mathf.Deg2Rad, 0f).normalized;
        }

        /// <summary>
        /// The wanted "face" direction of a hand pointing along <paramref name="along"/>, rolled back toward
        /// <paramref name="natural"/> (the hand's bind face carried by the forearm) so the wrist never rolls more than
        /// <see cref="MaxRoll"/> (the instructor's wave asked for 118–179°).
        /// </summary>
        public static Vector3 Roll(Vector3 natural, Vector3 along, Vector3 face)
        {
            natural = Vector3.ProjectOnPlane(natural, along);
            Vector3 wanted = Vector3.ProjectOnPlane(face, along);
            if (natural.sqrMagnitude < 1e-6f || wanted.sqrMagnitude < 1e-6f) return face;
            float roll = Vector3.SignedAngle(natural, wanted, along);
            return Quaternion.AngleAxis(Mathf.Clamp(roll, -MaxRoll, MaxRoll), along) * natural.normalized;
        }
    }
}
