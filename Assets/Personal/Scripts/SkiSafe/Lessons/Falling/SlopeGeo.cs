using UnityEngine;

namespace SkiSafe
{
    /// <summary>
    /// Geometry of the lesson 2 practice slope, shared by the scene builder and the lesson: a plane through the
    /// origin rising toward +Z by <see cref="Degrees"/>; the trail runs down it (toward −Z, the camera side) between
    /// x = ±<see cref="TrailHalfWidth"/>, trees beyond.
    /// </summary>
    public static class SlopeGeo
    {
        public const float Degrees = 10f;
        public const float TrailHalfWidth = 5f;

        static float Rad => Degrees * Mathf.Deg2Rad;
        public static float Height(float z) => z * Mathf.Tan(Rad);
        public static Vector3 On(float x, float z) => new Vector3(x, Height(z), z);
        public static Vector3 On(Vector3 p) => On(p.x, p.z);
        public static Vector3 Normal => new Vector3(0, Mathf.Cos(Rad), -Mathf.Sin(Rad));
        /// <summary>Down the fall line (toward the camera).</summary>
        public static Vector3 Downhill => new Vector3(0, -Mathf.Sin(Rad), -Mathf.Cos(Rad));
        /// <summary>Quad rotation for the snow surface (a Unity quad faces −Z; 90° about X lays it flat).</summary>
        public static Quaternion SurfaceRotation => Quaternion.Euler(90f - Degrees, 0, 0);
        /// <summary>A skier standing on the slope (perpendicular to it, like a real ski stance), facing a world yaw.</summary>
        public static Quaternion Stand(float yaw) => Quaternion.FromToRotation(Vector3.up, Normal) * Quaternion.Euler(0, yaw, 0);
        /// <summary>Yaw facing down the fall line (toward the camera).</summary>
        public const float DownhillYaw = 180f;
        /// <summary>Yaw facing across the slope toward +X, so the uphill side is on the skier's left.</summary>
        public const float AcrossYaw = 90f;
    }
}
