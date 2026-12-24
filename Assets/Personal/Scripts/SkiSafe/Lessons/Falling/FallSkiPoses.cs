using UnityEngine;

namespace SkiSafe
{
    /// <summary>
    /// Poses for putting a ski back on (after the push-up, standing across the hill, uphill on the kid's left):
    /// the boot without a ski stands a little uphill and back, out of the ski's way; stepping in lifts that boot,
    /// sets the toe in over the binding, then the heel down (the click). First guesses, for the human to judge.
    /// </summary>
    public static class FallSkiPoses
    {
        /// <summary>Where a boot without its ski waits (character space, left foot; the right mirrors x).</summary>
        public static readonly Vector3 BootAside = new Vector3(-0.095f, 0f, -0.133f);

        static Vector3 Mirror(Vector3 v) => new Vector3(-v.x, v.y, v.z);

        /// <summary>Standing on the downhill (right) ski, the uphill boot free.</summary>
        public static SkierPose StandOneSki
        {
            get { var p = FallPoses.Stand; p.footL = BootAside; return p; }
        }

        /// <summary>Both skis off (Big): standing in boots, both out of the skis' way.</summary>
        public static SkierPose StandBoots
        {
            get { var p = FallPoses.Stand; p.footL = BootAside; p.footR = Mirror(BootAside); return p; }
        }

        /// <summary>
        /// Steps one boot into its ski: lift (leaning a little forward for balance), toe in over the front of the
        /// binding, heel down onto it. <paramref name="before"/> is the pose with that boot aside; the result ends
        /// with that foot back in place (offset 0).
        /// </summary>
        public static SkierPose.Key[] StepIn(bool rightFoot, SkierPose before)
        {
            SkierPose With(Vector3 left)
            {
                var p = before;
                if (rightFoot) p.footR = Mirror(left); else p.footL = left;
                p.spineTilt += new Vector3(6f, 0, 0);
                return p;
            }
            var lift = With(new Vector3(-0.10f, 0.14f, -0.12f));
            var toe = With(new Vector3(0f, 0.06f, 0.03f));
            var down = before;
            if (rightFoot) down.footR = Vector3.zero; else down.footL = Vector3.zero;
            return new[]
            {
                new SkierPose.Key(lift, 0.5f),
                new SkierPose.Key(toe, 0.4f),
                new SkierPose.Key(down, 0.35f),
            };
        }

        /// <summary>
        /// Knocks the snow off the free boot before stepping in: two taps of that boot on the snow where it waits
        /// (<paramref name="before"/> has the boot aside), ending as it was.
        /// </summary>
        public static SkierPose.Key[] KnockBoot(bool rightFoot, SkierPose before)
        {
            SkierPose Up()
            {
                var p = before;
                if (rightFoot) p.footR += new Vector3(0, 0.08f, 0.04f); else p.footL += new Vector3(0, 0.08f, 0.04f);
                p.spineTilt += new Vector3(4f, 0, 0);
                return p;
            }
            return new[]
            {
                new SkierPose.Key(Up(), 0.25f), new SkierPose.Key(before, 0.15f),
                new SkierPose.Key(Up(), 0.22f), new SkierPose.Key(before, 0.15f),
            };
        }

        /// <summary>Where a free boot waits (character space, around the ankle of that foot's ski spot).</summary>
        public static Vector3 BootSpot(bool rightFoot)
        {
            var aside = rightFoot ? Mirror(BootAside) : BootAside;
            return FallSkiPlace.OnFoot(rightFoot).offset + aside;
        }

        /// <summary>The standing pose after the push-up for a tier: one ski on (Little) or none (Big).</summary>
        public static SkierPose AfterPushUp(AgeTier tier) => FallRules.LosesRightSki(tier) ? StandBoots : StandOneSki;
    }
}
