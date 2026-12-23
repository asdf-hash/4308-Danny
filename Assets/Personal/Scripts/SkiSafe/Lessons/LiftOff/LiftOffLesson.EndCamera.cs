using UnityEngine;

namespace SkiSafe
{
    /// <summary>
    /// Lesson 4 end camera: during the Finale, while the instructor walks off, the camera glides from behind the kid to the
    /// Results shot in front of her (no cut, no waiting for him). The two shots
    /// are on opposite sides of the kid, so a straight line would fly through her: the camera swings round her on the
    /// clear side, between her and the pines, looking at her all the way.
    /// </summary>
    public partial class LiftOffLesson
    {
        const float EndArcSeconds = 3.4f;
        /// <summary>How far to her side the camera passes (m; the pines' branches start 2 m out) and how much it rises there.</summary>
        const float EndArcSide = 1.6f, EndArcRise = 0.4f;

        float endArc = 1f;            // 0 → 1 along the swing, 1 = done
        bool endArcStart;             // take the start pose from the camera on the next tick
        Vector3 endFromPos; Quaternion endFromRot; float endFromFov;

        const float EndDistance = 5.2f, EndHeight = 1.05f, EndPitchUp = 1f;
        /// <summary>Half the results card's width as a share of the screen height (the card is centred).</summary>
        const float CardHalfWidth = 0.37f;

        /// <summary>
        /// Results shot (user: "look a bit more up, at least show the chairs"): level, from in front of the kid, turned
        /// toward the lift so the chairs ride through the picture and she stands in the gap left of the card.
        /// </summary>
        void EndShot(float vfov, out Vector3 pos, out Quaternion rot)
        {
            Vector3 toKid = new Vector3(0.1f, 0f, 1f).normalized;
            pos = kid.position - toKid * EndDistance + Vector3.up * EndHeight;
            float kidX = Mathf.Max(0.12f, (0.5f - CardHalfWidth / Cam.aspect) * 0.5f);   // middle of the gap, 0..1 across the screen
            float tanH = Mathf.Tan(vfov * 0.5f * Mathf.Deg2Rad) * Cam.aspect;
            float turn = Mathf.Atan((1f - 2f * kidX) * tanH) * Mathf.Rad2Deg;
            rot = Quaternion.Euler(-EndPitchUp, Quaternion.LookRotation(toKid).eulerAngles.y + turn, 0);
        }

        void StartEndArc() { endArc = 0f; endArcStart = true; }

        /// <summary>Bends the results shot (pos, rot, fov) into the swing while it lasts.</summary>
        void EndArc(ref Vector3 pos, ref Quaternion rot, ref float fov, float dt)
        {
            if (endArc >= 1f || kid == null) return;
            if (endArcStart)
            {
                endArcStart = false;
                endFromPos = Cam.transform.position; endFromRot = Cam.transform.rotation; endFromFov = Cam.fieldOfView;
            }
            endArc = Mathf.MoveTowards(endArc, 1f, dt / EndArcSeconds);
            float u = Mathf.SmoothStep(0, 1, endArc), side = Mathf.Sin(u * Mathf.PI);
            Vector3 chest = kid.position + Vector3.up * 0.8f, a = endFromPos, b = pos;
            // half an ellipse: along the hill on a cosine, bulging out to the clear side (−X)
            float bulge = Mathf.Max(0f, (a.x + b.x) * 0.5f - (kid.position.x - EndArcSide));
            var p = new Vector3(Mathf.Lerp(a.x, b.x, u) - bulge * side, Mathf.Lerp(a.y, b.y, u) + EndArcRise * side,
                                Mathf.Lerp(a.z, b.z, (1f - Mathf.Cos(u * Mathf.PI)) * 0.5f));
            // aim points of both shots at the kid's distance, drawn onto her in between
            Vector3 aimA = a + endFromRot * Vector3.forward * Vector3.Distance(a, chest);
            Vector3 aimB = b + rot * Vector3.forward * Vector3.Distance(b, chest);
            Vector3 aim = Vector3.Lerp(Vector3.Lerp(aimA, aimB, u), chest, side);
            pos = p;
            rot = Quaternion.LookRotation(aim - p);
            fov = Mathf.Lerp(endFromFov, fov, u);
        }
    }
}
