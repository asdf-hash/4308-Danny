using UnityEngine;

namespace SkiSafe
{
    /// <summary>
    /// Poses for the WRONG answers of lesson 2's picture choices (only shown in tile snapshots, never played on the
    /// kid in the world). Numbers are first guesses for the human to judge at tile size.
    /// </summary>
    public static class FallDecoyPoses
    {
        /// <summary>Tipping forward onto the hands, face toward the ski tips.</summary>
        public static readonly SkierPose FallForward = new SkierPose
        {
            hips = new Vector3(0f, -0.22f, 0.10f),
            hipsTilt = new Vector3(20f, 0, 0),
            spineTilt = new Vector3(20f, 0, 0),
            handL = new Vector3(-0.32f, 0.06f, 0.66f), handLWeight = 1f,
            handR = new Vector3(0.32f, 0.06f, 0.66f), handRWeight = 1f,
            kneeUp = 0.2f,
        };

        /// <summary>Sitting straight back on the ski tails (not to the side).</summary>
        public static readonly SkierPose SitBack = new SkierPose
        {
            hips = new Vector3(0f, -0.45f, -0.42f),
            hipsTilt = new Vector3(-12f, 0, 0),
            spineTilt = new Vector3(-8f, 0, 0),
            handL = new Vector3(-0.28f, 0.42f, 0.15f), handLWeight = 1f,
            handR = new Vector3(0.28f, 0.42f, 0.15f), handRWeight = 1f,
            kneeUp = 0.85f,
        };
    }
}
