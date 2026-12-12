using UnityEngine;

namespace SkiSafe
{
    /// <summary>
    /// Where a loose ski lies, in the kid's own space (x right, z forward; the binding point on the snow, and the ski's
    /// yaw relative to the kid). The kid stands across the hill facing +X, so its right (+x) is downhill and its left
    /// is uphill. Shared by the world (after a right answer the loose ski moves to its place) and the picture tiles.
    /// </summary>
    public struct FallSkiPlace
    {
        public Vector3 offset;
        public float yaw;
        public FallSkiPlace(Vector3 offset, float yaw) { this.offset = offset; this.yaw = yaw; }

        /// <summary>Where a ski sits on a foot (binding under the boot): left / right.</summary>
        public static FallSkiPlace OnFoot(bool right) => new FallSkiPlace(new Vector3(right ? 0.223f : -0.223f, 0, 0), 0f);

        /// <summary>Where the ski ends up after it comes off in the fall (kid facing down the hill, still seated): in
        /// front and to the side, down the hill (a released ski slides), clear of the legs swinging across.</summary>
        public static FallSkiPlace AfterFall(bool right) => right
            ? new FallSkiPlace(new Vector3(-0.6f, 0, 1.25f), 25f)
            : new FallSkiPlace(new Vector3(0.3f, 0, 1.65f), -30f);

        /// <summary>The loose ski's place for a ski-on tile option (and, for the right answer, in the world).</summary>
        public static FallSkiPlace For(string id)
        {
            switch (id)
            {
                // first ski (Big): under the downhill (right) foot, across the hill
                case FallRules.FirstAcross: return OnFoot(true);
                case FallRules.FirstDownhill: return new FallSkiPlace(new Vector3(0.3f, 0, 0.9f), 90f);
                case FallRules.FirstUphill: return new FallSkiPlace(new Vector3(0.3f, 0, 0.9f), -90f);
                case FallRules.FirstAbove: return OnFoot(false);
                // the loose / second ski: above you (the uphill foot), across the hill
                case FallRules.LooseAbove: return OnFoot(false);
                case FallRules.LooseBelow: return new FallSkiPlace(new Vector3(0.62f, 0, 0), 0f);
                case FallRules.LooseDownhill: return new FallSkiPlace(new Vector3(-0.3f, 0, 0.9f), 90f);
                case FallRules.LooseCrossed: return new FallSkiPlace(new Vector3(0.05f, 0, 0.15f), 20f);
            }
            return OnFoot(false);
        }

        /// <summary>World pose of the binding point for a kid root (lies on the slope).</summary>
        public void World(Transform kid, out Vector3 pos, out Quaternion rot)
        {
            pos = SlopeGeo.On(kid.TransformPoint(offset));
            rot = kid.rotation * Quaternion.Euler(0, yaw, 0);
        }
    }
}
