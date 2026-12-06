using UnityEngine;

namespace SkiSafe
{
    /// <summary>
    /// What each picture tile of lesson 2 shows (pure data, tested): the kid's pose, which way the skis face, where
    /// the kid stands relative to the shot's base point (on the slope; x across, z up the hill) and how far back the
    /// camera is. Only tile steps have shots (FallRules.TileIds: sit and skis). The camera always
    /// looks up the hill from below and a little to the right, like the lesson camera, so "below you" = nearer.
    /// </summary>
    public struct FallShot
    {
        public SkierPose pose;
        public float yaw;
        public Vector3 offset;
        public float distance;

        public FallShot(SkierPose pose, float yaw, Vector3 offset, float distance = 1f)
        {
            this.pose = pose; this.yaw = yaw; this.offset = offset; this.distance = distance;
        }

        /// <summary>The shot for an option id (FallRules ids).</summary>
        public static FallShot For(string id)
        {
            float down = SlopeGeo.DownhillYaw, across = SlopeGeo.AcrossYaw, acrossOther = SlopeGeo.AcrossYaw + 180f;
            // seated skis turned around the hips (like the real swing): the root moves, the seat stays
            Vector3 seat = Flat(SlopeGeo.Stand(down) * FallPoses.SitPivot);
            Vector3 Swung(float yaw) => seat - Flat(SlopeGeo.Stand(yaw) * FallPoses.SitPivot);
            switch (id)
            {
                case FallRules.Side: return new FallShot(FallPoses.Sit, down, Vector3.zero);
                case FallRules.Forward: return new FallShot(FallDecoyPoses.FallForward, down, Vector3.zero);
                case FallRules.StayStanding: return new FallShot(FallPoses.Stand, down, Vector3.zero);
                case FallRules.SitBack: return new FallShot(FallDecoyPoses.SitBack, down, Vector3.zero);

                case FallRules.AcrossBelow: return new FallShot(FallPoses.Sit, across, Swung(across));
                case FallRules.Downhill: return new FallShot(FallPoses.Sit, down, Vector3.zero);
                case FallRules.AcrossAbove: return new FallShot(FallPoses.Sit, acrossOther, Swung(acrossOther));
                case FallRules.Crossed:
                    var crossed = FallPoses.Sit; crossed.feetCross = 22f;
                    return new FallShot(crossed, down, Vector3.zero);

            }
            Log.Warn("falling.shots", "no shot for " + id);
            return new FallShot(FallPoses.Stand, down, Vector3.zero);
        }

        static Vector3 Flat(Vector3 v) => new Vector3(v.x, 0, v.z);
    }
}
