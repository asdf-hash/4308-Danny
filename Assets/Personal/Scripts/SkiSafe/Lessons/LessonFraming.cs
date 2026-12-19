using UnityEngine;

namespace SkiSafe
{
    /// <summary>
    /// End-shot framing: keeps the kid (the player skier) on screen. The results card covers the lower part of the
    /// screen, so the kid has to sit in the upper part (<see cref="SafeRect"/>). Pure maths on a camera pose, so the
    /// shots can be computed without moving the camera.
    /// </summary>
    public static class LessonFraming
    {
        /// <summary>Viewport area the kid must fit in at the results (card below, corner buttons at the sides).</summary>
        public static readonly Rect SafeRect = Rect.MinMaxRect(0.1f, 0.3f, 0.9f, 0.95f);

        /// <summary>Looser area used by tests (the camera is a spring, the kid may still be settling).</summary>
        public static readonly Rect LooseRect = Rect.MinMaxRect(0.04f, 0.2f, 0.96f, 0.99f);

        public const float HeightPerScale = 1.5f;   // kid head top above its root, per unit of scale (ski kid ~1.2 m + margin)

        static bool Inside(Vector3 camPos, Quaternion camRot, float vfov, float aspect, Vector3 p, Rect r)
        {
            Vector3 v = Quaternion.Inverse(camRot) * (p - camPos);
            if (v.z < 0.1f) return false;
            float t = Mathf.Tan(vfov * 0.5f * Mathf.Deg2Rad);
            float x = v.x / (v.z * t * aspect) * 0.5f + 0.5f, y = v.y / (v.z * t) * 0.5f + 0.5f;
            return r.Contains(new Vector2(x, y));
        }

        /// <summary>Is the kid (feet, middle, head top) inside <paramref name="r"/> for a camera at this pose?</summary>
        public static bool KidVisible(Vector3 camPos, Quaternion camRot, float vfov, float aspect, Transform kid, Rect r)
        {
            float h = HeightPerScale * kid.lossyScale.y;
            Vector3 f = kid.position;
            return Inside(camPos, camRot, vfov, aspect, f, r) && Inside(camPos, camRot, vfov, aspect, f + Vector3.up * h * 0.5f, r) &&
                   Inside(camPos, camRot, vfov, aspect, f + Vector3.up * h, r);
        }

        /// <summary>Live check against a real camera (tests, probes).</summary>
        public static bool KidInFrame(Camera cam, Transform kid, Rect r) => KidVisible(cam.transform.position, cam.transform.rotation, cam.fieldOfView, cam.aspect, kid, r);

        /// <summary>
        /// Camera on the kid: from the horizontal direction <paramref name="away"/> (kid → camera), starting
        /// <paramref name="startDist"/> m out and pulling back until the whole kid is in the safe area (up to
        /// <paramref name="maxDist"/>). Aimed a little below the kid so she sits in the upper part, above the card.
        /// </summary>
        public static void FrameKid(Transform kid, Vector3 away, float startDist, float maxDist, float vfov, float aspect, out Vector3 pos, out Quaternion rot)
        {
            away.y = 0;
            away = away.sqrMagnitude < 1e-4f ? -kid.forward : away.normalized;
            float s = kid.lossyScale.y, h = HeightPerScale * s;
            float tanHalf = Mathf.Tan(vfov * 0.5f * Mathf.Deg2Rad);
            pos = kid.position; rot = Quaternion.identity;
            for (float d = startDist; ; d *= 1.08f)
            {
                d = Mathf.Min(d, maxDist);
                Vector3 aim = kid.position + Vector3.up * h * 0.5f - Vector3.up * d * tanHalf * 0.3f;
                pos = kid.position + away * d + Vector3.up * (h * 0.8f + d * 0.12f);
                rot = Quaternion.LookRotation(aim - pos);
                if (KidVisible(pos, rot, vfov, aspect, kid, SafeRect) || d >= maxDist) return;
            }
        }
    }
}
