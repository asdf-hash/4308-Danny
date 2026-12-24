using System.Collections;
using UnityEngine;

namespace SkiSafe
{
    /// <summary>
    /// Lesson 3, the line step (after the poles, both tiers): kid and instructor wait side by side on the blue wait
    /// line beside the lane (<see cref="kidStartSpot"/> / <see cref="instructorSpot"/>, facing the lane, out of the
    /// chairs' path). The lift starts and the chair in front of the kid's passes the load point empty, then eases to
    /// a stop with the kid's chair <see cref="ApproachDistance"/> before the legs and waits (no timer). Little: the
    /// instructor points at the passing chair; once it has passed, the red load line glows (earlier taps ignored).
    /// Big: the red line is tappable at once; a tap before the chair has passed is <see cref="LiftRules.LineEarly"/>.
    /// A right tap slides both onto the red line, turning to face up the lift (back to the next chair).
    /// </summary>
    public partial class LiftOnLesson
    {
        /// <summary>World tap target of the line step (tests call <see cref="HandleTap"/> with it).</summary>
        public const string TapLine = "line";

        const float LineGlideSeconds = 2.2f;   // ~3 m for the kid, ~6 m for the instructor, with a quarter turn
        const float LineTapRadius = 0.8f;   // generous: a thin strip on the snow
        /// <summary>At the start the chair in front waits this far (cable m) before the load point.</summary>
        const float PassStartDistance = 5f;

        bool prevPassed;   // the chair in front has passed the load point (this run)
        bool passing;      // the pass coroutine drives the lift

        /// <summary>The chair in front of the kid's (further along the cable).</summary>
        int PrevChair => lift != null && lift.Count > 0 ? (chair + 1) % lift.Count : 0;
        Transform PrevChairT => lift != null && PrevChair < lift.chairs.Length ? lift.chairs[PrevChair] : null;

        /// <summary>Lift stopped with the chair in front <see cref="PassStartDistance"/> before the load point (the kid's chair a spacing further back).</summary>
        void PlaceChairsForWait()
        {
            prevPassed = false;
            passing = false;
            if (lift == null) return;
            lift.Speed = 0f;
            lift.PlaceChair(PrevChair, sContact, PassStartDistance);
        }

        /// <summary>Metres the chair in front's grip is beyond the load point (negative = still coming).</summary>
        float PrevChairPast()
        {
            if (lift == null) return float.MaxValue;
            float d = lift.DistanceTo(PrevChair, sContact);
            return d > lift.Path.Length * 0.5f ? lift.Path.Length - d : -d;
        }

        void BeginLineStep()
        {
            if (Tier == AgeTier.Little)
            {
                StartCoroutine(PassChair());
                // taps wait until the chair has gone by (awaitingTap stays false); the instructor points at it
                if (Coach != null && PrevChairT != null) Coach.Cue(PrevChairT, LiftRules.WaitPassKey);
                else Say(LiftRules.WaitPassKey);
                if (prevPassed) OnPrevChairPassed();
                return;
            }
            Say(LiftRules.PromptKey(LiftStep.Line, Tier));
            AfterTalk(() =>
            {
                StartCoroutine(PassChair());     // the chair in front sets off once he has finished talking
                Highlight(loadLine, LineGlow);   // Big: glows before the chair has passed; tapping then is still line_early
                awaitingTap = true;              // Big decides when: tapping too early is a wrong answer
            });
        }

        /// <summary>Runs the lift at cruise until the chair in front has passed, then eases the kid's chair to a stop <see cref="ApproachDistance"/> before the legs (it waits there).</summary>
        IEnumerator PassChair()
        {
            if (lift == null) { OnPrevChairPassed(); yield break; }
            passing = true;
            Sfx(sheaveClip, 0.5f);
            while (passing && !approaching)
            {
                if (!prevPassed && LiftRules.ChairPassed(PrevChairPast())) OnPrevChairPassed();
                float d = lift.DistanceTo(chair, sContact) - ApproachDistance;
                lift.Speed = d > lift.Path.Length * 0.5f ? 0f : LiftChairs.ApproachSpeed(d, Cruise, Decel);
                if (lift.Speed <= 0f) break;
                yield return null;
            }
            if (!approaching)
            {
                lift.Speed = 0f;
                lift.PlaceChair(chair, sContact, ApproachDistance);
                Log.Info("lesson." + LessonId, "kid's chair waiting " + ApproachDistance + " m before the legs");
            }
            passing = false;
            if (!prevPassed) OnPrevChairPassed();
        }

        void OnPrevChairPassed()
        {
            bool first = !prevPassed;
            prevPassed = true;
            if (first) Log.Info("lesson." + LessonId, "chair in front passed the load point");
            idle = 0;   // Big's hint counts from here
            if (run == null || run.Step != LiftStep.Line || run.Solved || !Flow.Is(LessonPhase.Play)) return;
            GivePendingStrongHint();
            if (Tier == AgeTier.Little && !awaitingTap)
            {
                Coach?.ClearCue();
                Say(LiftRules.PromptKey(LiftStep.Line, Tier));
                AfterTalk(() =>
                {
                    Highlight(loadLine, LineGlow);
                    if (Coach != null && loadLine != null) Coach.Cue(loadLine);
                    awaitingTap = true;
                });
            }
        }

        /// <summary>The load line strip is 1.6 m wide: its centre and both ends count.</summary>
        bool LineTapped(Vector2 at, float tolerance)
        {
            if (loadLine == null) return false;
            Vector3 c = loadLine.position, half = loadLine.right * (loadLine.lossyScale.x * 0.5f);
            foreach (var p in new[] { c, c - half, c + half, c - half * 0.5f, c + half * 0.5f })
                if (ScreenDistance(p, LineTapRadius, at) <= tolerance) return true;
            return false;
        }

        /// <summary>Instructor's place on the red line: level with the kid, side by side on the kid's left, facing up the lift.</summary>
        Vector3 CoachLinePos()
        {
            Vector3 p = kidSpot.position;
            p.x = kidSpot.position.x - LiftChairGeo.KidSeatX + CoachStandX();
            // the adult's boots reach further back than the kid's: stand where the chair's arrival leaves them clear of the seat
            if (Coach != null)
                p.z += Mathf.Max(0f, LiftChairGeo.InstructorRootLocal(Coach.transform.lossyScale.y).z
                                     - (LiftChairGeo.SeatFrontZ - LiftChairGeo.KidLegBackZ * skierScale));
            return p;
        }

        /// <summary>
        /// Kid and instructor slide in from the blue line and turn a quarter to the right onto the red line, ending
        /// facing up the lift (eased, unscaled). Each follows a quadratic Bezier whose control point is where its start
        /// heading (toward the lane) meets its end heading (up the lift), and faces along the curve, so the skis
        /// (rigid under each root) stay parallel and turn with the body.
        /// </summary>
        IEnumerator GlideToLine()
        {
            if (kidSpot == null) yield break;
            Sfx(swooshClip, 0.3f);
            camMode = CamMode.Main;
            Vector3 k0 = kid.position, k2 = kidSpot.position;
            Vector3 k1 = HeadingCorner(k0, kid.forward, k2, kidSpot.forward);
            Vector3 c0 = Coach != null ? Coach.transform.position : Vector3.zero, c2 = Coach != null ? CoachLinePos() : Vector3.zero;
            Vector3 c1 = Coach != null ? HeadingCorner(c0, Coach.transform.forward, c2, kidSpot.forward) : Vector3.zero;
            for (float t = 0; t < 1f; t += GameClock.DeltaTime / LineGlideSeconds)
            {
                float e = Mathf.SmoothStep(0, 1, t);
                Place(kid, k0, k1, k2, e);
                if (Coach != null)
                {
                    Place(Coach.transform, c0, c1, c2, e);
                    Coach.SetHome();   // the root faces along the path (no easing back to the wait-line facing)
                }
                yield return null;
            }
            kid.SetPositionAndRotation(k2, kidSpot.rotation);
            if (Coach != null)
            {
                Coach.transform.SetPositionAndRotation(c2, kidSpot.rotation);
                Coach.SetHome();
            }
        }

        /// <summary>Where the line from <paramref name="from"/> along its heading meets the line into <paramref name="to"/> along the end heading (flat); the midpoint when they are parallel.</summary>
        static Vector3 HeadingCorner(Vector3 from, Vector3 fromDir, Vector3 to, Vector3 toDir)
        {
            Vector2 p = new Vector2(from.x, from.z), d = new Vector2(fromDir.x, fromDir.z).normalized;
            Vector2 q = new Vector2(to.x, to.z), f = new Vector2(toDir.x, toDir.z).normalized;
            float den = d.x * f.y - d.y * f.x;
            if (Mathf.Abs(den) < 1e-3f) return Vector3.Lerp(from, to, 0.5f);
            Vector2 w = q - p;
            float s = (w.x * f.y - w.y * f.x) / den;
            if (s < 0f) return Vector3.Lerp(from, to, 0.5f);   // behind the start: no sensible corner
            Vector2 c = p + d * s;
            return new Vector3(c.x, Mathf.Lerp(from.y, to.y, 0.5f), c.y);
        }

        static void Place(Transform t, Vector3 a, Vector3 b, Vector3 c, float e)
        {
            float u = 1f - e;
            Vector3 pos = u * u * a + 2f * u * e * b + e * e * c;
            Vector3 tan = 2f * u * (b - a) + 2f * e * (c - b);
            tan.y = 0;
            t.position = pos;
            if (tan.sqrMagnitude > 1e-6f) t.rotation = Quaternion.LookRotation(tan.normalized, Vector3.up);
        }
    }
}
