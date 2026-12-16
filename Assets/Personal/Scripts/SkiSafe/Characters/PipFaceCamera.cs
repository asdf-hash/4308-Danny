using UnityEngine;

namespace SkiSafe
{
    /// <summary>
    /// Pip's body and beak always face the camera (user: "turn him to face the camera"): every frame, after the camera
    /// has moved, his yaw points at the Main Camera's position on the horizontal plane (position, not the camera's
    /// forward: at the edge of a wide lens the two differ by 25°+ and he looked turned away). Whatever places him
    /// (Map, Boot, lesson spots, PipOnCard) only chooses where he stands. Head glances in PipIdle stay small.
    /// </summary>
    [DefaultExecutionOrder(ExecOrder.Camera + 60)]
    public class PipFaceCamera : MonoBehaviour
    {
        /// <summary>Camera to face instead of Main Camera (Pip's overlay stage).</summary>
        public Camera target;
        /// <summary>Wanted tilt of his body axis ON SCREEN in degrees from straight up (+ = clockwise): the Map's tilted pop-up. The roll about his forward axis is solved each frame so perspective (he is off the screen centre) doesn't change the angle.</summary>
        public float roll;
        Camera cam;

        /// <summary>Yaw that makes <paramref name="from"/>'s +Z point at <paramref name="cam"/> (horizontal plane).</summary>
        public static Quaternion Facing(Vector3 from, Camera cam, Quaternion fallback)
        {
            if (cam == null) return fallback;
            Vector3 d = cam.transform.position - from;
            d.y = 0;
            if (d.sqrMagnitude < 0.0001f) { d = -cam.transform.forward; d.y = 0; }
            return d.sqrMagnitude < 0.0001f ? fallback : Quaternion.LookRotation(d);
        }

        /// <summary>
        /// Roll (about his forward axis, from the upright <paramref name="facing"/>) that makes the line feet → <paramref name="height"/>
        /// above them appear <paramref name="wantDeg"/>° clockwise from vertical on <paramref name="cam"/>'s screen. A few fixed-point steps:
        /// the screen angle of a tilted body differs from the roll when he is off the screen centre (perspective + yaw toward the camera).
        /// </summary>
        public static float RollForScreenTilt(Vector3 feet, Quaternion facing, float height, Camera cam, float wantDeg)
        {
            float r = wantDeg;
            var s0 = cam.WorldToScreenPoint(feet);
            for (int i = 0; i < 4; i++)
            {
                var s1 = cam.WorldToScreenPoint(feet + facing * Quaternion.Euler(0, 0, r) * Vector3.up * height);
                float ang = Mathf.Atan2(s1.x - s0.x, s1.y - s0.y) * Mathf.Rad2Deg;
                r += wantDeg - ang;
            }
            return r;
        }

        void LateUpdate()
        {
            if (target != null) cam = target;
            else if (cam == null || !cam.isActiveAndEnabled) cam = Camera.main;
            if (cam == null) return;
            var facing = Facing(transform.position, cam, transform.rotation);
            transform.rotation = Mathf.Approximately(roll, 0f) ? facing : facing * Quaternion.Euler(0, 0, RollForScreenTilt(transform.position, facing, 0.8f * PipBuilder.ModelHeight * transform.lossyScale.y, cam, roll));
        }
    }
}
