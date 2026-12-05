using UnityEngine;

namespace SkiSafe
{
    /// <summary>
    /// The scripted poses of the fall and get-up (no ragdoll): a gentle tip to the LEFT side onto the bottom
    /// (never forward), sitting behind the skis and a little to the left with the left hand on the snow, then both hands on the uphill
    /// (left) side to push up over the skis. The lesson turns the skier so the left side is uphill before the push.
    /// Numbers are first guesses for the human to judge from screenshots.
    /// </summary>
    public static class FallPoses
    {
        public static readonly SkierPose Ski = default;

        public static SkierPose Wobble(float side) => new SkierPose
        {
            hips = new Vector3(0, -0.03f, 0),
            hipsTilt = new Vector3(0, 0, 7f * side),
            spineTilt = new Vector3(-3f, 0, -4f * side),
        };

        /// <summary>Halfway down: leaning left, left hand reaching for the snow.</summary>
        public static readonly SkierPose Tip = new SkierPose
        {
            hips = new Vector3(-0.10f, -0.22f, -0.18f),
            hipsTilt = new Vector3(-6f, 0, 10f),
            spineTilt = new Vector3(-4f, 0, 0),
            handL = new Vector3(-0.45f, 0.25f, -0.25f), handLWeight = 0.6f,
            handR = new Vector3(0.32f, 0.40f, -0.05f), handRWeight = 0.6f,   // out of the knees' way
            kneeUp = 0.4f,
        };

        /// <summary>
        /// Sitting on the snow behind the skis and a little to the left (uphill), knees up, torso upright, left hand
        /// down. The seat is mostly BEHIND the boots so the shins come down in line with the skis: a seat far to
        /// the side made the shins lie flat sideways into forward-pointing boots (looked like broken ankles).
        /// </summary>
        public static readonly SkierPose Sit = new SkierPose
        {
            hips = new Vector3(-0.20f, -0.47f, -0.40f),
            hipsTilt = new Vector3(-15f, 0, 6f),
            spineTilt = new Vector3(-12f, 0, -2f),
            handL = new Vector3(-0.45f, 0.08f, -0.45f), handLWeight = 1f,
            // right hand rests on the snow by the right hip: the bind pole grip reached forward through the knees,
            // and reaching back from there for the push swung the arm through the body
            handR = new Vector3(0.22f, 0.08f, -0.50f), handRWeight = 1f,
            kneeUp = 0.85f,
        };

        /// <summary>
        /// Both hands planted on the snow behind the hips, each on its own side (left = uphill, a bit further out),
        /// leaning up over them. Hands never cross the body: a right hand reaching over to the left clipped through
        /// the torso.
        /// </summary>
        public static readonly SkierPose PushHands = new SkierPose
        {
            hips = Sit.hips,
            hipsTilt = new Vector3(-5f, 0, 8f),
            spineTilt = new Vector3(8f, 0, 6f),
            handL = new Vector3(-0.48f, 0.06f, -0.55f), handLWeight = 1f,
            handR = new Vector3(0.12f, 0.06f, -0.62f), handRWeight = 1f,
            kneeUp = 0.85f,
        };

        /// <summary>Halfway up: hips lifting over the skis, hands still pushing.</summary>
        public static readonly SkierPose PushMid = new SkierPose
        {
            hips = new Vector3(-0.10f, -0.26f, -0.15f),
            hipsTilt = new Vector3(10f, 0, 10f),
            spineTilt = new Vector3(10f, 0, 8f),
            handL = PushHands.handL, handLWeight = 1f,
            handR = PushHands.handR, handRWeight = 1f,
            kneeUp = 0.4f,
        };

        /// <summary>
        /// Standing up, resting: taller and more upright than the model's bind pose (a hunched ski crouch, head down),
        /// hips raised a little (legs still soft), pelvis and spine tilted back.
        /// </summary>
        public static readonly SkierPose Stand = new SkierPose
        {
            hips = new Vector3(0, 0.07f, -0.03f),
            hipsTilt = new Vector3(-8f, 0, 0),
            spineTilt = new Vector3(-14f, 0, 0),
            // relaxed arms hanging at the sides (the bind arms grip poles the kid doesn't have here)
            // relaxed bent arms: hands in front of the hips, elbows back (SkierPoseRig aims hanging elbows backward).
            // The shoulder sits at about (±0.13, 1.07, 0.06) here; these targets are ~85% of the arm's reach away, so
            // the elbow visibly bends (a target out of reach gives a straight arm and the elbow aim does nothing)
            handL = new Vector3(-0.22f, 0.64f, 0.24f), handLWeight = 1f,
            handR = new Vector3(0.22f, 0.64f, 0.24f), handRWeight = 1f,
        };

        public static readonly SkierPose.Key[] TipAndSit =
        {
            new SkierPose.Key(Tip, 0.55f),
            new SkierPose.Key(Sit, 0.9f),
        };

        public static readonly SkierPose.Key[] PushUp =
        {
            new SkierPose.Key(PushHands, 0.7f),
            new SkierPose.Key(PushMid, 0.9f),
            new SkierPose.Key(Stand, 0.8f),
        };

        /// <summary>Where the hips sit while seated (character space, xz): the pivot the skis swing around.</summary>
        public static Vector3 SitPivot => new Vector3(Sit.hips.x, 0, Sit.hips.z);
    }
}
