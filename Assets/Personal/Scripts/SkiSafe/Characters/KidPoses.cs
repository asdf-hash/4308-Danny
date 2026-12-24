using UnityEngine;

namespace SkiSafe
{
    /// <summary>The kid's celebrating and greeting poses on skis (character space, see <see cref="SkierPose"/>).</summary>
    public static class KidPoses
    {
        /// <summary>Both arms up in a V, knees straight.</summary>
        public static SkierPose CheerUp
        {
            get
            {
                var p = FallPoses.Stand;
                p.hips += new Vector3(0, 0.02f, 0);
                p.head = new Vector3(3f, 0, 0);
                p.handL = new Vector3(-0.54f, 1.12f, 0.10f);
                p.handR = new Vector3(0.54f, 1.12f, 0.10f);
                return p;
            }
        }

        /// <summary>The dip before the next hop of a cheer.</summary>
        public static SkierPose CheerDown
        {
            get
            {
                var p = FallPoses.Stand;
                p.hips += new Vector3(0, -0.08f, 0);
                p.handL = new Vector3(-0.46f, 0.88f, 0.17f);
                p.handR = new Vector3(0.46f, 0.88f, 0.17f);
                return p;
            }
        }

        /// <summary>Right hand up, out to the side.</summary>
        public static SkierPose WaveOut
        {
            get
            {
                var p = FallPoses.Stand;
                p.head = new Vector3(9f, 8f, -4f);
                p.handR = new Vector3(0.54f, 1.06f, 0.08f);
                return p;
            }
        }

        public static SkierPose WaveIn
        {
            get
            {
                var p = WaveOut;
                p.handR = new Vector3(0.44f, 1.24f, 0.08f);
                return p;
            }
        }

        public static SkierPose.Key[] Cheer(SkierPose end) => new[]
        {
            new SkierPose.Key(CheerDown, 0.25f), new SkierPose.Key(CheerUp, 0.3f),
            new SkierPose.Key(CheerDown, 0.3f), new SkierPose.Key(CheerUp, 0.3f),
            new SkierPose.Key(CheerDown, 0.3f), new SkierPose.Key(CheerUp, 0.3f), new SkierPose.Key(end, 0.6f),
        };
    }
}
