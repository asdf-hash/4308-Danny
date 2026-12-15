using UnityEngine;

namespace SkiSafe
{
    /// <summary>
    /// Kid poses for getting on the lift (character space, see <see cref="SkierPose"/>): standing at the load line,
    /// looking back over the right shoulder, ready with the right hand reaching back for the chair, sitting on the
    /// chair (hands on the thighs) and holding the lowered bar. The seated poses depend on where the seat is, so
    /// they are built at the moment of sitting from the hips' bind position. Hands never cross the body.
    /// Numbers are first guesses for the human to judge from screenshots.
    /// </summary>
    public static class LiftPoses
    {
        /// <summary>Standing at the load line (Falling's relaxed stand: arms soft, hands in front of the hips).</summary>
        public static SkierPose Stand => FallPoses.Stand;

        /// <summary>Twisted to the right to look back down the line at the coming chair (hips a little, spine more, head most).</summary>
        public static SkierPose LookBack
        {
            get
            {
                var p = FallPoses.Stand;
                p.hipsTilt = new Vector3(-8f, 10f, 0);
                p.spineTilt = new Vector3(-12f, 28f, 0);
                p.head = new Vector3(0, 38f, 0);
                // right hand drifts back with the twist (on its own side, never across)
                p.handR = new Vector3(0.24f, 0.68f, 0.02f);
                return p;
            }
        }

        /// <summary>Facing forward again, knees soft, right hand reaching back to feel the chair.</summary>
        public static SkierPose Ready
        {
            get
            {
                var p = FallPoses.Stand;
                p.hips = new Vector3(0, 0.02f, -0.04f);
                p.spineTilt = new Vector3(-10f, 12f, 0);
                p.head = new Vector3(0, 22f, 0);
                // reach back by the right hip, about 75% of the arm's length from the shoulder (elbow stays soft)
                p.handR = new Vector3(0.26f, 0.72f, -0.14f);
                return p;
            }
        }

        /// <summary><see cref="Ready"/> mirrored: the left hand reaches back (the right holds both poles).</summary>
        public static SkierPose ReadyLeft
        {
            get
            {
                var p = Ready;
                p.handR = Vector3.zero; p.handRWeight = 0f;
                p.handL = new Vector3(-0.26f, 0.72f, -0.14f); p.handLWeight = 1f;
                p.spineTilt = new Vector3(-10f, -12f, 0);
                p.head = new Vector3(0, -22f, 0);
                return p;
            }
        }

        /// <summary>Seated on the chair: hips at <paramref name="hipsOffset"/> (from bind), leaning back on the seat back, hands on the thighs.</summary>
        public static SkierPose Seated(Vector3 hipsOffset, float seatTopY)
        {
            float thigh = seatTopY + 0.16f;
            return new SkierPose
            {
                hips = hipsOffset,
                hipsTilt = new Vector3(-12f, 0, 0),
                spineTilt = new Vector3(-6f, 0, 0),
                handL = new Vector3(-0.15f, thigh, -0.14f), handLWeight = 1f,
                handR = new Vector3(0.15f, thigh, -0.14f), handRWeight = 1f,
                kneeUp = 0.15f,
            };
        }

        /// <summary>Seated, both hands on the lowered bar's crossbar (character-space point <paramref name="bar"/>), each on its own side.</summary>
        public static SkierPose HoldBar(Vector3 hipsOffset, float seatTopY, Vector3 bar)
        {
            var p = Seated(hipsOffset, seatTopY);
            // the hand bone is the wrist: the mitt reaches forward from it, so the wrist sits a little behind and above the bar
            Vector3 wrist = new Vector3(0, GripUp, -GripBack);
            p.handL = bar + new Vector3(-0.17f, 0, 0) + wrist;
            p.handR = bar + new Vector3(0.17f, 0, 0) + wrist;
            p.spineTilt = new Vector3(-2f, 0, 0);
            p.grip = 1f;
            return p;
        }

        /// <summary>Where the wrist sits relative to the crossbar's centre: up and back (m, character space), so the mitt wraps the bar.</summary>
        public const float GripUp = 0.04f, GripBack = 0.07f;

        /// <summary>Hips offset (from bind, character space) that puts the hips on a seat point given in character space.</summary>
        public static Vector3 HipsOnSeat(Vector3 seatPoint, Vector3 hipsBind) =>
            new Vector3(0, seatPoint.y + LiftChairGeo.KidHipsAboveSeat - hipsBind.y, seatPoint.z - hipsBind.z);
    }
}
