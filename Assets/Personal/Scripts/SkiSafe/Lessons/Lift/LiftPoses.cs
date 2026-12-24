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
                p.hipsTilt = new Vector3(2f, 10f, 0);
                p.spineTilt = new Vector3(4f, 28f, 0);
                p.head = new Vector3(3f, 38f, 0);
                // right hand drifts back with the twist (on its own side, never across)
                p.handR = new Vector3(0.32f, 0.72f, 0.0f);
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
                p.spineTilt = new Vector3(4f, 12f, 0);
                p.head = new Vector3(3f, 22f, 0);
                // reach back by the right hip, about 75% of the arm's length from the shoulder (elbow stays soft)
                p.handR = new Vector3(0.36f, 0.74f, -0.14f);
                return p;
            }
        }

        /// <summary><see cref="Ready"/> mirrored: the left hand reaches back (the right holds both poles).</summary>
        public static SkierPose ReadyLeft
        {
            get
            {
                var p = Ready;
                // the pole hand held in front, clear of the armrest as the hips go down
                p.handR = new Vector3(0.22f, 0.72f, 0.13f); p.handRWeight = 1f;
                p.handL = new Vector3(-0.36f, 0.74f, -0.14f); p.handLWeight = 1f;
                p.spineTilt = new Vector3(4f, -12f, 0);
                p.head = new Vector3(3f, -22f, 0);
                return p;
            }
        }

        /// <summary>
        /// Seated on the chair: hips at <paramref name="hipsOffset"/> (from bind), upright, thighs along the seat, the short
        /// legs kicked out over its front edge with the skis hanging off the boots. The arms are short and the
        /// jacket is wide: the hands lie on the outside of the thighs in front of the belly, never on its middle.
        /// </summary>
        public static SkierPose Seated(Vector3 hipsOffset, float seatTopY)
        {
            float hipsY = seatTopY + LiftChairGeo.KidHipsAboveSeat;
            var leg = new Vector3(0, hipsY + SeatedAnkle.y - AnkleBind.y, hipsOffset.z + SeatedAnkle.z - AnkleBind.z);
            Vector3 hand = new Vector3(SeatedHand.x, hipsY + SeatedHand.y, hipsOffset.z + SeatedHand.z);
            return new SkierPose
            {
                hips = hipsOffset,
                hipsTilt = new Vector3(-10f, 0, 0),
                spineTilt = new Vector3(-8f, 0, 0),
                handL = new Vector3(-hand.x, hand.y, hand.z), handLWeight = 1f,
                handR = hand, handRWeight = 1f,
                footL = leg, footR = leg, toesUp = 10f,
                kneeUp = 0.6f,
            };
        }

        /// <summary>The kids' ankle at rest (character space), and where it hangs while seated, from the hips.</summary>
        static readonly Vector3 AnkleBind = new Vector3(0, 0.16f, -0.032f), SeatedAnkle = new Vector3(0, -0.21f, 0.36f);
        /// <summary>Right wrist while seated with nothing to hold, from the hips.</summary>
        static readonly Vector3 SeatedHand = new Vector3(0.26f, 0.21f, 0.20f);

        /// <summary>Seated, both hands on the lowered bar's crossbar (character-space point <paramref name="bar"/>), each on its own side.</summary>
        public static SkierPose HoldBar(Vector3 hipsOffset, float seatTopY, Vector3 bar)
        {
            var p = Seated(hipsOffset, seatTopY);
            // the hand bone is the wrist: the mitt reaches forward from it, so the wrist sits a little behind and above the bar
            Vector3 wrist = new Vector3(0, GripUp, -GripBack);
            // on its way past the face the bar is held wider, so the forearms go by beside the helmet
            float up = Mathf.InverseLerp(0.3f, 0.6f, bar.y - seatTopY - LiftChairGeo.KidHipsAboveSeat);
            float wide = Mathf.Lerp(GripWide, GripWideHigh, up);
            p.hipsTilt.x -= 4f;   // sat back a little, room for the mitts between belly and bar
            p.handL = bar + new Vector3(-wide, 0, 0) + wrist;
            p.handR = bar + new Vector3(wide, 0, 0) + wrist;
            p.grip = 1f;
            return p;
        }

        /// <summary>Half the distance between the hands on the bar: as wide as the jacket, so the forearms pass beside it.</summary>
        const float GripWide = 0.25f, GripWideHigh = 0.36f;

        /// <summary>Where the wrist sits relative to the crossbar's centre: up and back (m, character space), so the mitt wraps the bar.</summary>
        public const float GripUp = 0.05f, GripBack = 0.05f;

        /// <summary>Hips offset (from bind, character space) that puts the hips on a seat point given in character space.</summary>
        public static Vector3 HipsOnSeat(Vector3 seatPoint, Vector3 hipsBind) =>
            new Vector3(0, seatPoint.y + LiftChairGeo.KidHipsAboveSeat - hipsBind.y, seatPoint.z - hipsBind.z);
    }
}
