using UnityEngine;

namespace SkiSafe
{
    /// <summary>
    /// Kid poses for getting off the lift (character space, see <see cref="SkierPose"/>): seated holding the lowered
    /// bar (lesson 3's <see cref="LiftPoses.HoldBar"/>), pushing the bar up, seated with the bar up
    /// (<see cref="LiftPoses.Seated"/>), rising off the seat, gliding down the ramp, turning away to the side and
    /// standing clear. Seated poses depend on where the seat is (hips offset from the hips' bind position). Hands
    /// never cross the body. Numbers are first guesses for the human to judge from screenshots.
    /// </summary>
    public static class LiftOffPoses
    {
        public static SkierPose HoldBar(Vector3 seatHips, float seatTop, Vector3 bar) => LiftPoses.HoldBar(seatHips, seatTop, bar);

        /// <summary>Pushing the bar up: hands on the crossbar part-way up (<paramref name="bar"/>), leaning back a little.</summary>
        public static SkierPose PushBar(Vector3 seatHips, float seatTop, Vector3 bar)
        {
            var p = LiftPoses.HoldBar(seatHips, seatTop, bar);
            p.spineTilt = new Vector3(-8f, 0, 0);
            p.head = new Vector3(-10f, 0, 0);   // eyes up to the bar
            return p;
        }

        public static SkierPose BarUp(Vector3 seatHips, float seatTop) => LiftPoses.Seated(seatHips, seatTop);

        /// <summary>Halfway up off the seat: hips forward over the feet, chest leaning forward, hands pushing on the thighs.</summary>
        public static SkierPose Rising(Vector3 seatHips, float seatTop)
        {
            var g = Glide;
            Vector3 hips = Vector3.Lerp(seatHips, g.hips, 0.55f);
            hips.z = Mathf.Max(hips.z, seatHips.z + 0.12f);
            float thigh = Mathf.Lerp(seatTop + 0.16f, 0.55f, 0.5f);
            return new SkierPose
            {
                hips = hips,
                hipsTilt = new Vector3(10f, 0, 0),
                spineTilt = new Vector3(16f, 0, 0),
                // hands push off the knees, in front of the shoulders (a target behind them flipped the arm's
                // push-out and swung the hands round the side and back, then forward again for the glide)
                handL = new Vector3(-0.31f, thigh + 0.06f, 0.26f), handLWeight = 1f,
                handR = new Vector3(0.31f, thigh + 0.06f, 0.26f), handRWeight = 1f,
                kneeUp = 0.1f,
            };
        }

        /// <summary>Gliding down the ramp: knees soft, skis flat, hands forward and a little out for balance.</summary>
        public static readonly SkierPose Glide = new SkierPose
        {
            hips = new Vector3(0, -0.03f, -0.09f),
            hipsTilt = new Vector3(2f, 0, 0),
            spineTilt = new Vector3(4f, 0, 0),
            head = new Vector3(3f, 0, 0),
            handL = new Vector3(-0.37f, 0.72f, 0.20f), handLWeight = 1f,
            handR = new Vector3(0.37f, 0.72f, 0.20f), handRWeight = 1f,
        };

        /// <summary>Turning right, away from the ramp: leaning into the turn, looking where they go.</summary>
        public static readonly SkierPose TurnRight = new SkierPose
        {
            hips = new Vector3(0, -0.04f, -0.09f),
            hipsTilt = new Vector3(2f, 4f, -6f),
            spineTilt = new Vector3(3f, 6f, -3f),
            head = new Vector3(3f, 18f, 0),
            handL = new Vector3(-0.35f, 0.76f, 0.22f), handLWeight = 1f,
            handR = new Vector3(0.39f, 0.70f, 0.12f), handRWeight = 1f,
        };

        /// <summary>Standing clear at the side, resting (Falling's relaxed stand).</summary>
        public static SkierPose Clear => FallPoses.Stand;
    }
}
