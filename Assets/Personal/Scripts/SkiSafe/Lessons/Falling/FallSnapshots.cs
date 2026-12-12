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

        /// <summary>The tile set; the ski-on tiles hide skis on the copy (<see cref="SkiSet"/>) and lay a placeholder loose ski.</summary>
        public static PoseSnapshots Create(GameObject skierPrefab, float scale, System.Func<Color, Material> mat)
        {
            SkiSet skis = null;
            FallTarget loose = null;
            Transform kid = null;
            return PoseSnapshots.Create("Fall Snapshots", skierPrefab, scale, FallRules.TileIds, Shot,
                setup: s =>
                {
                    kid = s.Kid;
                    skis = SkiSet.Attach(s.Kid);
                    loose = FallTarget.Ski("Tile", mat);
                    loose.transform.SetParent(s.transform, true);
                    loose.gameObject.SetActive(false);
                },
                beforeShot: id =>
                {
                    var shot = FallShot.For(id);
                    skis?.Show(!shot.offL, !shot.offR);
                    if (loose == null) return;
                    loose.gameObject.SetActive(shot.loose);
                    if (!shot.loose) return;
                    shot.loosePlace.World(kid, out var p, out var r);
                    loose.transform.SetPositionAndRotation(p, r);
                });
        }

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
