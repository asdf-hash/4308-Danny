using System.Collections;
using UnityEngine;

namespace SkiSafe
{
    /// <summary>
    /// Lesson 3, the instructor beside the kid: standing side by side (on the wait line facing the lane, then on the
    /// red line both facing up the lift; skis parallel,
    /// <see cref="LiftChairGeo.StandGap"/> between the facing ski edges, measured from the skis at runtime), then
    /// sitting on the chair's other seat (x = −KidSeatX) when the kid sits and riding away with them; Little: the
    /// near (right) hand rests on the lowered bar beside the kid's hands.
    /// </summary>
    public partial class LiftOnLesson
    {
        float kidHalfSpan;   // kid's centre line to the outer ski edge (world m), from SkiStance
        bool coachOnBar;

        /// <summary>Instructor's root x relative to the up line, standing side by side on the kid's left.</summary>
        float CoachStandX()
        {
            float kidHalf = kidHalfSpan > 0f ? kidHalfSpan : SkiStance.DefaultHalfSpan * skierScale;
            float coachHalf = Coach != null && Coach.SkiHalfSpan > 0f ? Coach.SkiHalfSpan : SkiStance.DefaultHalfSpan * skierScale * Instructor.AdultScale;
            return LiftChairGeo.InstructorStandX(kidHalf, coachHalf);
        }

        /// <summary>
        /// Instructor standing out of any chair: on the blue wait line at its spot beside the kid's start, facing the
        /// lane like the kid (<see cref="instructorSpot"/>), or (dev stepper) level with the kid on the red line,
        /// facing up the lift (<see cref="CoachLinePos"/>).
        /// </summary>
        void ResetCoach(bool atLoadLine = false)
        {
            coachOnBar = false;
            if (Coach == null || instructorSpot == null) return;
            Coach.leftHandBusy = false;
            var t = Coach.transform;
            t.SetParent(null, true);
            t.localScale = Vector3.one * skierScale * Instructor.AdultScale;
            if (Coach.Posture != null) Coach.Posture.Stand(0f);
            if (Coach.Arms != null) Coach.Arms.Relax(true);
            if (atLoadLine && kidSpot != null) t.SetPositionAndRotation(CoachLinePos(), kidSpot.rotation);
            else t.SetPositionAndRotation(instructorSpot.position, instructorSpot.rotation);
            Coach.SetHome();
        }

        /// <summary>
        /// The instructor sits on the other seat of the kid's chair: parented to the chair (skis stay on the snow
        /// at the load line, like the kid's), the root slides in to x = −KidSeatX (and forward to the riding root's z,
        /// <see cref="LiftChairGeo.InstructorRootLocal"/>) while <see cref="InstructorPosture.Sit"/> lowers the hips.
        /// </summary>
        IEnumerator SeatCoach(float seconds)
        {
            var c = KidChair;
            if (Coach == null || c == null) yield break;
            var t = Coach.transform;
            t.SetParent(c, true);
            Vector3 seatW = c.TransformPoint(LiftChairGeo.InstructorSeatLocal(t.lossyScale.y));
            if (Coach.Posture != null) Coach.Posture.Sit(seatW, seconds);
            Vector3 from = t.localPosition;
            Quaternion fromRot = t.localRotation;
            Vector3 ride = LiftChairGeo.InstructorRootLocal(t.lossyScale.y);
            Vector3 to = new Vector3(LiftChairGeo.CoachSeatX, from.y, ride.z);
            Log.Info("lesson." + LessonId, "instructor sits: root " + from.ToString("F2") + " -> " + to.ToString("F2") + " (chair space), seat " +
                                           LiftChairGeo.InstructorSeatLocal(t.lossyScale.y).ToString("F2") + ", riding root would be " + ride.ToString("F2"));
            for (float k = 0; k < 1f && seconds > 0f; k += Time.unscaledDeltaTime / seconds)
            {
                float e = Mathf.SmoothStep(0, 1, k);
                t.localPosition = Vector3.Lerp(from, to, e);
                t.localRotation = Quaternion.Slerp(fromRot, Quaternion.identity, e);
                yield return null;
            }
            t.localPosition = to;
            t.localRotation = Quaternion.identity;
        }

        /// <summary>Little, bar down: the instructor's right hand (the one next to the kid) holds the crossbar beside the kid's hands.</summary>
        void TickCoachBar()
        {
            if (!coachOnBar || Coach == null || Coach.Arms == null || KidBar == null) return;
            if (Coach.Posture == null || !Coach.Posture.IsSeated) { Coach.Arms.Relax(true); return; }   // no stale bar goal
            if (Coach.CueTarget != null || (Coach.Gestures != null && Coach.Gestures.Current != InstructorGestures.Kind.None)) return;
            var arms = Coach.Arms;
            var body = Coach.transform;
            Vector3 hand = KidBar.TransformPoint(new Vector3(LiftChairGeo.CoachSeatX + 0.3f * body.lossyScale.y, 0.1f, LiftChairGeo.BarArm));   // in front of his right side, the wrist high enough that the forearm lies on the pad, not in it
            Vector3 sh = arms.Shoulder(true);
            float L = arms.ArmLength(true);
            Vector3 elbow = sh + body.right * (0.3f * L) - Vector3.up * (0.55f * L);
            arms.Drive(true, hand, elbow, body.forward, Vector3.up);
        }
    }
}
