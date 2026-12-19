using System.Collections;
using UnityEngine;

namespace SkiSafe
{
    /// <summary>
    /// Lesson 3, the chair coming and the sit (<see cref="LiftRules"/>): after LOOK BACK the lift runs at cruise and
    /// keeps running. A right SIT tap inside the window: as the chair reaches the legs the riders are taken up to its
    /// speed (eased over <see cref="BoardSeconds"/>, the seat meets the legs at matched speed), parented and sat down
    /// while it moves. No tap by <see cref="LiftRules.SitBrakeAt"/>: the operator brakes the chair to a stop at the
    /// legs, it waits, and starts again gently after the sit. Seated, <see cref="Ride"/> holds the riding speed and
    /// pauses only while a freeze-and-choose panel is up (eased over <see cref="PauseSeconds"/>, same speed after).
    /// </summary>
    public partial class LiftOnLesson
    {
        const float BoardSeconds = 0.5f;    // riders eased from standing to the chair's speed
        const float PauseSeconds = 0.25f;   // the lift stops / carries on around a choice panel
        const float RideAccel = 0.6f;       // m/s², restart after an operator stop / after the bar goes down
        /// <summary>Deceleration (m/s²) of the slowdown toward the first tower when the bar is still up: braking starts 5 m before it at cruise.</summary>
        const float BarSlowDecel = 0.12f;

        bool barDown, slowTold;   // the kid has lowered the bar (the lift may go on) / the instructor has said the lift is slowing

        /// <summary>The lift runs at cruise toward the legs; brakes to a stop there only if the kid has not tapped SIT in time.</summary>
        IEnumerator Approach()
        {
            if (lift == null) { chairAtLegs = true; yield break; }
            approaching = true;
            chairAtLegs = false;
            sitGo = sitWindow = operatorStop = false;
            bool askedWhenBraking = false;
            while (approaching)
            {
                float d = ChairGap();
                if (!sitWindow && d <= LiftRules.SitWindow(Tier))
                {
                    sitWindow = true;
                    if (awaitingTap && run != null && run.Step == LiftStep.Sit) OnSitWindow();
                }
                if (!operatorStop && !sitGo && d <= LiftRules.SitBrakeAt)
                {
                    operatorStop = true;
                    askedWhenBraking = awaitingTap && run != null && run.Step == LiftStep.Sit;
                    Log.Info("lesson." + LessonId, "no SIT tap " + LiftRules.SitBrakeAt + " m before the legs: the operator stops the chair");
                }
                lift.Speed = operatorStop ? LiftChairs.ApproachSpeed(d, Cruise, LateDecel) : Cruise;
                if (d < 2.2f && camMode == CamMode.LookBack)
                {
                    camMode = CamMode.Main;   // turn back to the front and reach for the chair
                    pose?.Play(new[] { new SkierPose.Key(ReadyPose, 0.8f) });
                }
                if (operatorStop ? lift.Speed <= 0f : d <= 0f) break;
                yield return null;
            }
            approaching = false;
            chairAtLegs = true;
            if (!operatorStop) { Log.Info("lesson." + LessonId, "chair reached the legs moving"); yield break; }   // BoardChair carries on
            lift.Speed = 0f;
            lift.PlaceChair(chair, sContact, 0f);
            Sfx(chairBumpClip, 0.45f);
            Log.Info("lesson." + LessonId, "chair stopped at the legs");
            if (!awaitingTap || run == null || run.Step != LiftStep.Sit) yield break;
            if (Tier == AgeTier.Big && askedWhenBraking) Judge(LiftRules.SitLate);   // explained; taps count again at once
            else OnChairAtLegs();
        }

        /// <summary>Cable metres from the kid's chair to the legs (0 once there or just past).</summary>
        float ChairGap()
        {
            float d = lift.DistanceTo(chair, sContact);
            return d > lift.Path.Length * 0.5f ? 0f : d;
        }

        /// <summary>Little: the moving chair is close, the window is open: the instructor points at it, "here comes the chair, sit".</summary>
        void OnSitWindow()
        {
            idle = 0;
            if (strongPending) { GivePendingStrongHint(); return; }
            if (Tier == AgeTier.Little && Coach != null) Coach.Cue(KidChair, LiftRules.SitComingKey);
        }

        /// <summary>The chair was stopped at the legs and waits: Little gets the instructor's "sit now" (the chair glows, he points at the seat).</summary>
        void OnChairAtLegs()
        {
            idle = 0;
            if (strongPending) { GivePendingStrongHint(); return; }
            if (Tier != AgeTier.Little) return;
            if (Coach != null) Coach.Cue(KidChair, LiftRules.SitNowKey);
        }

        /// <summary>Big's sit prompt once the look-back line has been said (the chair is already coming).</summary>
        IEnumerator SitPrompt()
        {
            yield return WaitTalk(4f);
            if (awaitingTap && run != null && run.Step == LiftStep.Sit && !sitGo) Say(LiftRules.PromptKey(LiftStep.Sit, Tier));
        }

        /// <summary>
        /// After a right SIT tap: moving chair = wait until it is <see cref="BoardSeconds"/>·v/2 from the legs, then
        /// carry both riders along with it, from 0 to its speed (smoothstep), which closes exactly that gap; then
        /// they ride with it and sit. Stopped chair = sit, then the lift starts gently.
        /// </summary>
        IEnumerator BoardChair()
        {
            var c = KidChair;
            if (c == null || lift == null) { yield return SitDown(); yield break; }
            if (!operatorStop)
            {
                while (!chairAtLegs && ChairGap() > lift.Speed * BoardSeconds * 0.5f) yield return null;
                Vector3 last = c.position;
                for (float k = 0; k < 1f; )
                {
                    yield return null;
                    k = Mathf.Min(1f, k + Time.unscaledDeltaTime / BoardSeconds);
                    Vector3 step = c.position - last;
                    last = c.position;
                    step.y = 0f;   // skis stay on the flat load area
                    step *= Mathf.SmoothStep(0f, 1f, k);
                    kid.position += step;
                    if (Coach != null) Coach.transform.position += step;
                }
                StartCoroutine(Ride(lift.Speed));
            }
            // the operator is braking (tapped after SitBrakeAt): wait for the chair to stop at the legs. Sitting down
            // onto a chair still sliding in sat the kid in front of the seat with her legs stretched back to it.
            while (operatorStop && !chairAtLegs) yield return null;
            yield return SitDown();
            if (operatorStop) StartCoroutine(Ride(0f));
        }

        /// <summary>
        /// Seated: the lift runs at <see cref="RideSpeed"/> (from <paramref name="speed"/>), pausing only while a choice
        /// panel is up. With the bar still up it never rides past the first tower: from the chair's distance to the stop
        /// point the speed is capped (v = sqrt(2·a·d), a gentle <see cref="BarSlowDecel"/>), so the slowdown starts early
        /// and smoothly and ends exactly there; the bar step waits there (no timer, no fail). Lowering the bar lifts the
        /// cap and the lift eases back up to cruise from wherever it is.
        /// </summary>
        IEnumerator Ride(float speed)
        {
            float run01 = 1f;
            float sStop = lift.Path.SAtZ(LiftChairGeo.FirstTowerZ - LiftChairGeo.TowerStopGap);
            bool stopped = false;
            while (lift != null)
            {
                float dt = Time.unscaledDeltaTime;
                float target = RideSpeed;
                if (!barDown && seated)
                {
                    float d = lift.DistanceTo(chair, sStop);
                    if (d > lift.Path.Length * 0.5f) d = 0f;   // already past: stop now
                    target = Mathf.Min(RideSpeed, LiftChairs.ApproachSpeed(d, RideSpeed, BarSlowDecel, 0.03f));
                    if (d <= 0.02f)
                    {
                        target = 0f;   // the last centimetres: eased to a stop, then placed exactly on the stop point
                        if (speed <= 0.001f)
                        {
                            speed = 0f;
                            lift.PlaceChair(chair, sStop, 0f);
                            if (!stopped) { stopped = true; OnStoppedAtTower(); }
                        }
                    }
                    else stopped = false;
                    if (target < RideSpeed - 0.02f && !slowTold) TellSlowing();
                }
                else stopped = false;
                speed = Mathf.MoveTowards(speed, target, RideAccel * dt);
                run01 = Mathf.MoveTowards(run01, Paused ? 0f : 1f, dt / PauseSeconds);
                lift.Speed = speed * Mathf.SmoothStep(0f, 1f, run01);
                yield return null;
            }
        }

        /// <summary>The lift starts slowing because the bar is still up: the instructor says so (once the bar step is the one waiting).</summary>
        void TellSlowing()
        {
            if (run == null || run.Step != LiftStep.Bar || !awaitingTap) return;
            slowTold = true;
            Log.Info("lesson." + LessonId, "bar still up: the lift slows toward the first tower");
            if (Tier == AgeTier.Little && Coach != null) Coach.Cue(KidBar, LiftRules.BarSlowKey);
            else Say(LiftRules.BarSlowKey);
        }

        /// <summary>The chair stands at the first tower with the bar up: the bar glows (it keeps its highlight) and Little's coach points at it again.</summary>
        void OnStoppedAtTower()
        {
            Log.Info("lesson." + LessonId, "stopped at the first tower, waiting for the bar");
            idle = 0;
            if (run == null || run.Step != LiftStep.Bar || !awaitingTap) return;
            if (Tier == AgeTier.Little && Coach != null && !Coach.IsTalking) Coach.Cue(KidBar, LiftRules.BarSlowKey);
        }

        /// <summary>A choice panel is up and not yet answered (the right pick restarts the lift at once, while the panel shows it for 0.9 s).</summary>
        static bool Paused => FreezeAndChoose.Active != null && !FreezeAndChoose.Active.Round.Done;

        IEnumerator SitDown()
        {
            var c = KidChair;
            if (c == null || pose == null) yield break;
            camMode = CamMode.Chair;
            StartCoroutine(SeatCoach(0.7f));   // the instructor sits on the other seat at the same time
            kid.SetParent(c, true);   // from now on the kid rides with the chair
            Vector3 seatW = c.TransformPoint(LiftChairGeo.KidSeatLocal);
            Vector3 seat = kid.InverseTransformPoint(seatW);
            seatTop = seat.y;
            seatHips = LiftPoses.HipsOnSeat(seat, pose.HipsBind);
            bool done = false;
            if (poles != null) poles.TipDir = LiftPoles.SeatedTip;   // eases with the sit
            pose.Play(new[] { new SkierPose.Key(LiftPoses.Seated(seatHips, seatTop), 0.7f) }, () => done = true);
            while (!done) yield return null;
            seated = true;
            Sfx(chairBumpClip, 0.8f);
        }
    }
}
