using UnityEngine;

namespace SkiSafe
{
    /// <summary>
    /// Lesson 2's picture tiles (<see cref="PoseSnapshots"/>): the kid posed per <see cref="FallShot"/> on an empty part
    /// of the practice slope (far right, beyond the trees, out of the lesson camera's view), seen from below and a
    /// little to the right, like the lesson camera.
    /// </summary>
    public static class FallSnapshots
    {
        /// <summary>Base point of the shots on the slope: empty snow, beyond the trees on the right.</summary>
        public static readonly Vector2 Base = new Vector2(32f, 10f);

        public static PoseSnapshots Create(GameObject skierPrefab, float scale) =>
            PoseSnapshots.Create("Fall Snapshots", skierPrefab, scale, FallRules.TileIds, Shot);

        public static PoseSnapshots.Shot Shot(string id)
        {
            var s = FallShot.For(id);
            return new PoseSnapshots.Shot
            {
                pose = s.pose,
                position = SlopeGeo.On(Base.x + s.offset.x, Base.y + s.offset.z),
                rotation = SlopeGeo.Stand(s.yaw),
                viewDir = new Vector3(0.9f, 1.15f, -3.3f),
            };
        }
    }
}
