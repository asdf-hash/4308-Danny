using UnityEngine;

namespace SkiSafe
{
    /// <summary>
    /// Sitting for the instructor (e.g. riding a chairlift beside the kid). <see cref="Sit"/> eases the hips
    /// (Bone.002) from the standing height onto a seat point plus <see cref="HipsAboveSeat"/> (× the model's scale, so
    /// the pelvis rests on the seat instead of sinking in); the leg IK keeps the ankles planted (they follow the root)
    /// and its knee hints swing forward and up; the spine stays straightened as when standing. The arm IK reads
    /// <see cref="SeatedBlend"/> and puts resting hands on the thighs (<see cref="SeatedHandGoal"/>); pointing and
    /// gestures still drive the arms. The seat point is stored in the root's parent space (parent the root to the
    /// chair BEFORE calling Sit), so it rides with the chair. All blends ease in unscaled time.
    /// </summary>
    public partial class InstructorPosture
    {
        /// <summary>Hip joint above the seat surface, character space at scale 1 (same as the kid: <see cref="LiftChairGeo.HipsAboveSeat"/>).</summary>
        public float HipsAboveSeat = LiftChairGeo.HipsAboveSeat;

        /// <summary>True from <see cref="Sit"/> until <see cref="Stand"/> (also while blending).</summary>
        public bool IsSeated { get; private set; }
        /// <summary>0 = standing, 1 = fully seated (eased).</summary>
        public float SeatedBlend => seat01;

        float seat01, seatFrom, seatTo, seatT = 1f, seatSeconds;
        Vector3 seatLocal;
        Transform seatSpace;

        /// <summary>Sit with the hips on <paramref name="seatWorld"/> (the seat surface under the hips), easing over <paramref name="seconds"/>.</summary>
        public void Sit(Vector3 seatWorld, float seconds = 0.6f)
        {
            seatSpace = body != null ? body.parent : null;
            seatLocal = seatSpace != null ? seatSpace.InverseTransformPoint(seatWorld) : seatWorld;
            if (!IsSeated) Log.State(Area, "stand", "sit");
            IsSeated = true;
            Blend(1f, seconds);
        }

        /// <summary>Blend back to standing (0 = at once, e.g. on reset).</summary>
        public void Stand(float seconds = 0.6f)
        {
            if (IsSeated) Log.State(Area, "sit", "stand");
            // freeze the seat point in the body's own space: the chair rides on (and the root may glide away) while the
            // hips blend up, and the hips must not be dragged after the chair
            if (body != null && seat01 > 0f) { seatLocal = body.InverseTransformPoint(SeatWorld); seatSpace = body; }
            IsSeated = false;
            Blend(0f, seconds);
        }

        void Blend(float to, float seconds)
        {
            seatFrom = seat01;
            seatTo = to;
            seatSeconds = Mathf.Max(0f, seconds);
            seatT = 0f;
            if (seatSeconds <= 0f) { seat01 = to; seatT = 1f; }
        }

        void TickSeat()
        {
            if (seatT >= 1f) return;
            seatT = Mathf.Clamp01(seatT + GameClock.DeltaTime / seatSeconds);
            seat01 = Mathf.Lerp(seatFrom, seatTo, Mathf.SmoothStep(0, 1, seatT));
        }

        Vector3 SeatWorld => seatSpace != null ? seatSpace.TransformPoint(seatLocal) : seatLocal;

        Vector3 SeatHipsWorld() => SeatWorld + body.up * (HipsAboveSeat * body.lossyScale.y);

        /// <summary>Knee hint: standing = in front, halfway down the leg; seated = forward and up (perpendicular to the hip→ankle line, never on it).</summary>
        Vector3 KneeHint(Leg lg, Vector3 ankle)
        {
            Vector3 hip = lg.root.position;
            float d = Mathf.Max(0.05f, Vector3.Distance(hip, ankle));
            Vector3 line = (ankle - hip) / d;
            Vector3 want = Vector3.Slerp(body.forward, (body.forward + body.up * 0.8f).normalized, seat01);
            // perpendicular to the leg line AND to the body's right: the knee stays in the leg's forward plane (over the
            // skis) even when the feet stand wider than the hips, never swinging out sideways
            Vector3 dir = Vector3.Cross(line, body.right);
            if (dir.sqrMagnitude < 0.01f) dir = Vector3.ProjectOnPlane(want, line);
            if (Vector3.Dot(dir, want) < 0f) dir = -dir;
            float reach = Mathf.Max(d, (lg.thigh + lg.shin) * body.lossyScale.y);
            return Vector3.Lerp(hip, ankle, 0.5f) + dir.normalized * reach * 0.5f;
        }

        /// <summary>Where the knee will be (analytic two-bone solve in the hint plane), for the hands-on-thighs rest.</summary>
        Vector3 Knee(Leg lg)
        {
            Vector3 hip = lg.root.position, ankle = body.TransformPoint(lg.ankle);
            float sc = body.lossyScale.y, l1 = lg.thigh * sc, l2 = lg.shin * sc;
            float d = Mathf.Clamp(Vector3.Distance(hip, ankle), 0.01f, l1 + l2 - 1e-4f);
            Vector3 line = (ankle - hip).normalized;
            Vector3 perp = Vector3.ProjectOnPlane(KneeHint(lg, ankle) - hip, line).normalized;
            float a = (l1 * l1 - l2 * l2 + d * d) / (2f * d);
            float h = Mathf.Sqrt(Mathf.Max(0f, l1 * l1 - a * a));
            return hip + line * a + perp * h;
        }

        /// <summary>
        /// Resting hand on the thigh (world): near the knee, on top and a little outside, in front of the belly. Elbow
        /// out and back; fingers along the thigh, back of the hand up. False when that leg is missing.
        /// </summary>
        public bool SeatedHandGoal(bool rightArm, Vector3 shoulder, float armLength, out Vector3 hand, out Vector3 elbow, out Vector3 along, out Vector3 face)
        {
            var lg = rightArm ? (legR ?? legL) : (legL ?? legR);
            hand = elbow = along = face = Vector3.zero;
            if (lg == null) return false;
            float sc = body.lossyScale.y;
            Vector3 hip = lg.root.position, knee = Knee(lg);
            Vector3 up = body.up, fwd = body.forward;
            Vector3 o = Vector3.ProjectOnPlane(shoulder - body.position, up);
            o = (o - Vector3.Project(o, fwd)).normalized;
            hand = Vector3.Lerp(hip, knee, 0.8f) + up * (0.15f * sc) + o * (0.09f * sc);
            // elbow out from the (twisted) chest, not the hips: turned toward a cue with the hand kept on the thigh, a
            // hips-frame elbow ended up in front of the belly
            Vector3 cf = Quaternion.AngleAxis(Twist, up) * fwd, co = Quaternion.AngleAxis(Twist, up) * o;
            elbow = shoulder + co * (0.55f * armLength) - up * (0.5f * armLength) - cf * (0.1f * armLength);
            along = (knee - hip).sqrMagnitude > 1e-6f ? (knee - hip).normalized : fwd;
            face = Vector3.ProjectOnPlane(up, along).normalized;
            return true;
        }
    }
}
