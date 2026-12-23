using UnityEngine;

namespace SkiSafe
{
    /// <summary>
    /// Measurements of the chair (local space of a chair: origin at the cable grip, +Z = riding direction, +Y up),
    /// shared by the scene builders and the lessons (sitting, bar, contact). Measured from the user's
    /// "assembled chairlift" model (LiftModels: ×<see cref="ModelScale"/>, a quad chair; hanger lengthened so the seat is
    /// 2.75 m under the grip): sizes are the model's (native metres from the grip) × ModelScale. The builder warns
    /// (LIFT_MODELS) when the baked bar pivot / arm drift from these.
    /// </summary>
    public static class LiftChairGeo
    {
        /// <summary>Model scale: big enough that the instructor (1.45 × the kid) fits one seat between the armrests.</summary>
        public const float ModelScale = 1.5f;
        public const float Width = 1.88f * ModelScale;          // four seats (native, between armrests: 0.37 / 0.32 / 0.33 / 0.39)
        public const float SeatTopY = -2.75f;                   // seat surface below the grip (the hanger is stretched to keep it)
        public const float SeatDepth = 0.4f * ModelScale;
        public const float SeatFrontZ = 0.248f * ModelScale;    // front edge (touches the back of the legs)
        public const float BackZ = -0.24f * ModelScale;         // seat back at seat height (it leans back from there)
        /// <summary>Seat centres (chair x): the kid on the right inner seat, the instructor on the wide outer left one (a seat between them).</summary>
        public const float KidSeatX = 0.195f * ModelScale, CoachSeatX = -0.615f * ModelScale;
        /// <summary>Armrest-to-armrest x range of the kid's and the instructor's seats (clipping checks).</summary>
        public static readonly Vector2 KidSeatSpan = new Vector2(0.03f, 0.36f) * ModelScale, CoachSeatSpan = new Vector2(-0.80f, -0.43f) * ModelScale;
        /// <summary>
        /// Safety bar hinge (on top of the side frames, native y 0.75 / z −0.24, not the model's low "pivot") and arm
        /// (hinge → crossbar; the model's arm is stretched to it): long enough that the crossbar swings down in front
        /// of both riders' faces and closes over their laps instead of through their bodies.
        /// </summary>
        public const float BarPivotY = SeatTopY + 0.6f * ModelScale;
        public const float BarPivotZ = -0.28f * ModelScale;
        public const float BarArm = 0.99f;
        /// <summary>Bar side arms' x (just outside the side frames, native 0.78); safety_bar.fbx is modelled to this and BarArm.</summary>
        public const float BarHalfWidth = 0.81f * ModelScale;
        /// <summary>Safety bar pivot angle (about local X, + = arm tips down): up (open, behind the heads) and down (closed, over the laps).</summary>
        /// Up: crossbar in front of the hanger above the heads (seat +1.67, z 0.20); down: over the laps (seat +0.38, z 0.42).
        public const float BarUpDeg = -51f, BarDownDeg = 32f;

        /// <summary>Back of the kid's calves, behind the boots (character space z at scale 1).</summary>
        public const float KidLegBackZ = -0.12f;
        /// <summary>Kid's hips sit this high above the seat surface (character space, scale 1).</summary>
        public const float HipsAboveSeat = 0.09f;
        /// <summary>The kid's hip joint above the seat (its seat mesh is lower under the joint: at 0.09 it sank ~8 cm into the cushion).</summary>
        /// <summary>World z of the first tower (support beam) up the line; the builder puts it there.</summary>
        public const float FirstTowerZ = 12f;
        /// <summary>A riding chair with the bar still up stops with its grip this far before the first tower (its sheave train is 1.6 m long, centred on the tower).</summary>
        public const float TowerStopGap = 0.9f;
        public const float KidHipsAboveSeat = 0.13f;

        // ── the instructor (skier_2 at Instructor.AdultScale × the kid's scale) on the other seat ──

        /// <summary>Winter Runner skier rig, character space at scale 1 (skier_1 and skier_2 share it; from the FBX bind pose).</summary>
        public const float SkierHipsY = 0.637f, SkierAnkleY = 0.163f, SkierThigh = 0.357f, SkierShin = 0.297f;
        /// <summary>Knees this far past the seat's front edge (thighs along the seat, knees not inside the cushion).</summary>
        public const float KneePastEdge = 0.1f;
        /// <summary>Seat surface z under the hips of a rider at <paramref name="scale"/> (thigh along the seat, knee just past the edge).</summary>
        public static float HipsZ(float scale) => SeatFrontZ + KneePastEdge - SkierThigh * scale;
        /// <summary>The kid's (scale 1).</summary>
        public const float SeatHipsZ = SeatFrontZ + KneePastEdge - SkierThigh;
        /// <summary>The kid's seat point (chair space, seat surface under the hips) at kid scale 1.</summary>
        public static Vector3 KidSeatLocal => new Vector3(KidSeatX, SeatTopY, SeatHipsZ);

        /// <summary>Chair-local seat point of the instructor at <paramref name="instructorWorldScale"/>: the outer left seat.</summary>
        public static Vector3 InstructorSeatLocal(float instructorWorldScale) => new Vector3(CoachSeatX, SeatTopY, HipsZ(instructorWorldScale));

        /// <summary>
        /// Chair-local position of the instructor's root while riding, so the skis hang under the seat front like
        /// the kid's. With s = <paramref name="instructorWorldScale"/>: the hip joint sits HipsAboveSeat·s above the
        /// seat (InstructorPosture.Sit), the thigh runs level forward (SkierThigh·s) to the knee and the shin hangs
        /// straight down (SkierShin·s) to the ankle, which is SkierAnkleY·s above the root (skis). So
        ///   y = SeatTopY + HipsAboveSeat·s − (SkierShin + SkierAnkleY)·s
        ///   z = HipsZ(s) + SkierThigh·s = SeatFrontZ + KneePastEdge
        /// (s = 1.45: y ≈ −3.287, i.e. the skis 0.54 m below the seat; clamped to the kid's 0.45 so both rest on the deck).
        /// </summary>
        public static Vector3 InstructorRootLocal(float instructorWorldScale)
        {
            float s = instructorWorldScale;
            // never lower than the kid's skis (SkiDrop under the seat): at the top station the level cable puts the
            // kid's skis on the deck, and the instructor's hung 8.7 cm (+ the ski mesh's 3 cm) into it; knees bend a little more
            float y = Mathf.Max(SeatTopY + HipsAboveSeat * s - (SkierShin + SkierAnkleY) * s, SeatTopY - LiftTopGeo.SkiDrop);
            return new Vector3(CoachSeatX, y, HipsZ(s) + SkierThigh * s);
        }

        // ── standing side by side (both facing up the lift) ──

        /// <summary>Gap between the facing (inner) ski edges of kid and instructor standing side by side (asked for 0.5–0.7 m).</summary>
        public const float StandGap = 0.6f;

        /// <summary>
        /// Instructor's root x, relative to the up line, standing on the kid's left with <paramref name="gap"/> between
        /// the facing ski edges. Half spans = centre line to a ski's outer edge (world m; <see cref="SkiStance.Straighten"/>).
        /// </summary>
        public static float InstructorStandX(float kidHalfSpan, float coachHalfSpan, float gap = StandGap) => KidSeatX - kidHalfSpan - gap - coachHalfSpan;

        /// <summary>Same with the skis measured from the mesh offline (<see cref="SkiStance.DefaultHalfSpan"/>): −1.09 at kid scale 1.</summary>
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
