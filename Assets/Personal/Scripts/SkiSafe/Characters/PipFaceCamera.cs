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

        void LateUpdate()
        {
            if (target != null) cam = target;
            else if (cam == null || !cam.isActiveAndEnabled) cam = Camera.main;
            if (cam == null) return;
            transform.rotation = Facing(transform.position, cam, transform.rotation);
        }
    }
}
