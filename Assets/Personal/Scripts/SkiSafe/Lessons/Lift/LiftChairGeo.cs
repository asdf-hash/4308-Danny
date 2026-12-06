using UnityEngine;

namespace SkiSafe
{
    /// <summary>
    /// Measurements of the placeholder chair (local space of a chair: origin at the cable grip, +Z = riding
    /// direction, +Y up), shared by the scene builder (geometry) and the lesson (sitting, bar, contact). A real
    /// chair model must match these or these get updated: seat top, seat front edge, kid seat, bar pivot and arm.
    /// </summary>
    public static class LiftChairGeo
    {
        public const float Width = 1.3f;            // two seats
        public const float SeatTopY = -2.75f;       // seat surface below the grip
        public const float SeatDepth = 0.5f;
        public const float SeatFrontZ = 0.25f;      // front edge (touches the back of the legs)
        public const float BackZ = -0.28f;          // seat back panel
        public const float BackHeight = 0.55f;
        public const float HangerZ = -0.42f;
        public const float KidSeatX = 0.32f;        // the kid sits on the right seat
        public const float BarPivotY = SeatTopY + 0.85f;
        public const float BarPivotZ = -0.25f;
        public const float BarArm = 0.8f;
        /// <summary>Safety bar pivot angle (about local X, + = arm tips down): up (open) and down (closed).</summary>
        public const float BarUpDeg = -100f, BarDownDeg = 38f;

        /// <summary>Back of the kid's calves, behind the boots (character space z at scale 1).</summary>
        public const float KidLegBackZ = -0.12f;
        /// <summary>Kid's hips sit this high above the seat surface (character space, scale 1).</summary>
        public const float HipsAboveSeat = 0.09f;

        // ── the instructor (skier_2 at Instructor.AdultScale × the kid's scale) on the other seat ──

        /// <summary>Winter Runner skier rig, character space at scale 1 (skier_1 and skier_2 share it; from the FBX bind pose).</summary>
        public const float SkierHipsY = 0.637f, SkierAnkleY = 0.163f, SkierThigh = 0.357f, SkierShin = 0.297f;
        /// <summary>Seat surface point under the hips (chair space), middle of the seat a little behind centre; the kid uses the same z.</summary>
        public const float SeatHipsZ = SeatFrontZ - SeatDepth * 0.5f - 0.03f;

        /// <summary>Chair-local seat point of the instructor: the other (left) seat, x = −KidSeatX, on the seat surface.</summary>
        public static Vector3 InstructorSeatLocal => new Vector3(-KidSeatX, SeatTopY, SeatHipsZ);

        /// <summary>
        /// Chair-local position of the instructor's root while riding, so the skis hang under the seat front like
        /// the kid's. With s = <paramref name="instructorWorldScale"/>: the hip joint sits HipsAboveSeat·s above the
        /// seat (InstructorPosture.Sit), the thigh runs level forward (SkierThigh·s) to the knee and the shin hangs
        /// straight down (SkierShin·s) to the ankle, which is SkierAnkleY·s above the root (skis). So
        ///   y = SeatTopY + HipsAboveSeat·s − (SkierShin + SkierAnkleY)·s
        ///   z = SeatHipsZ + SkierThigh·s
        /// (s = 1.45: y ≈ −3.287, z ≈ 0.488, i.e. the skis 0.54 m below the seat, a little lower than the kid's 0.45).
        /// </summary>
        public static Vector3 InstructorRootLocal(float instructorWorldScale)
        {
            float s = instructorWorldScale;
            return new Vector3(-KidSeatX, SeatTopY + HipsAboveSeat * s - (SkierShin + SkierAnkleY) * s, SeatHipsZ + SkierThigh * s);
        }

        // ── standing side by side (both facing up the lift) ──

        /// <summary>Gap between the facing (inner) ski edges of kid and instructor standing side by side (asked for 0.5–0.7 m).</summary>
        public const float StandGap = 0.6f;

        /// <summary>
        /// Instructor's root x, relative to the up line, standing on the kid's left with <paramref name="gap"/> between
        /// the facing ski edges. Half spans = centre line to a ski's outer edge (world m; <see cref="SkiStance.Straighten"/>).
        /// </summary>
        public static float InstructorStandX(float kidHalfSpan, float coachHalfSpan, float gap = StandGap) => KidSeatX - kidHalfSpan - gap - coachHalfSpan;

        /// <summary>Same with the skis measured from the mesh offline (<see cref="SkiStance.DefaultHalfSpan"/>): −1.01 at kid scale 1.</summary>
        public static float InstructorStandX(float kidScale = 1f) =>
            InstructorStandX(SkiStance.DefaultHalfSpan * kidScale, SkiStance.DefaultHalfSpan * kidScale * Instructor.AdultScale);

        public static float BarAngle(float down01) => Mathf.Lerp(BarUpDeg, BarDownDeg, Mathf.Clamp01(down01));

        /// <summary>Crossbar centre in chair space for a bar angle.</summary>
        public static Vector3 BarEnd(float angleDeg) =>
            new Vector3(0, BarPivotY, BarPivotZ) + Quaternion.Euler(angleDeg, 0, 0) * Vector3.forward * BarArm;

        /// <summary>Grip z (along the up line) at which the seat's front edge touches the legs of a kid standing at kidZ.</summary>
        public static float ContactGripZ(float kidZ, float kidScale = 1f) => kidZ + KidLegBackZ * kidScale - SeatFrontZ;
    }
}
