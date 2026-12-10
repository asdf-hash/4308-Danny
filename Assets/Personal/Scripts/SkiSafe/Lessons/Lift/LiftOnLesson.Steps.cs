using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;

namespace SkiSafe
{
    /// <summary>Lesson 3 play: intro, then the steps of <see cref="LiftRules.Steps"/> (taps on poles / the red line / the waiting chair / bar, action buttons, the chair passing and approaching).</summary>
    public partial class LiftOnLesson
    {
        /// <summary>World tap targets (tests call <see cref="HandleTap"/> with these).</summary>
        public const string TapPoles = "poles", TapChair = "chair", TapBar = "bar";

        const float ApproachDistance = 6f;   // the kid's chair waits this far (cable m) before the legs
        const float Cruise = 1.1f, Decel = 0.5f, RideSpeed = 1.1f;
        const float BarSeconds = 1.3f;

        LiftRun run;
        bool awaitingTap;
        bool approaching, chairAtLegs, seated;
        float idle;
        bool hinted;
        int runId;
        Vector3 seatHips;
        float seatTop;

        void StartPlay()
        {
            ui.HideAll();
            ShowPip(false);
            ClearStep();
            ResetKid();
            run = new LiftRun(Tier);
            runId++;
            DebugInfo.Set("lift.step", "intro");
            StartCoroutine(Intro());
        }

        IEnumerator Intro()
        {
            Say("lift_on.coach.intro");
            if (Coach != null && Coach.Gestures != null) Coach.Gestures.Wave();
            yield return WaitTalk(12f);
            BeginStep();
        }

        void BeginStep()
        {
            var s = run.Step;
            ClearStep();
            idle = 0;
            hinted = false;
            Log.State("lesson." + LessonId + ".step", run.Index == 0 ? "intro" : LiftRules.Id(LiftRules.Steps(Tier)[run.Index - 1]), LiftRules.Id(s));
            DebugInfo.Set("lift.step", LiftRules.Id(s) + " (" + (run.Index + 1) + "/" + run.Count + ")");
            if (LiftRules.UsesFreeze(s, Tier)) { Ask(s); return; }
            bool cue = LiftRules.CueAtStart(s, Tier);
            switch (s)
            {
                case LiftStep.Line: BeginLineStep(); return;   // sets awaitingTap itself (Little: only once the chair in front has passed)
                case LiftStep.Poles:
                    // Little: the instructor holds out both hands for the poles; the poles glow (a cue would stop the reach)
                    if (Coach != null && Coach.Gestures != null) Coach.Gestures.ReachOut(true);
                    Highlight(poles.transform);
                    Say(LiftRules.PromptKey(s, Tier));
                    break;
                case LiftStep.LookBack:
                    // answered by tapping the kid's waiting chair in the world (it glows; Little: the instructor points at it)
                    Highlight(KidChair);
                    if (cue && Coach != null) Coach.Cue(KidChair, LiftRules.PromptKey(s, Tier));
                    else Say(LiftRules.PromptKey(s, Tier));
                    break;
                case LiftStep.Sit:   // sit = tap the chair (no button: it covered the subtitles); it glows, the timing is the kid's
                    Highlight(KidChair);
                    if (chairAtLegs && Tier == AgeTier.Little) OnChairAtLegs();   // already touching: straight to "sit now"
                    else Say(LiftRules.PromptKey(s, Tier));
                    break;
                case LiftStep.Bar:
                    Highlight(KidBar, BarGlow);
                    if (cue && Coach != null) Coach.Cue(KidBar, LiftRules.PromptKey(s, Tier));
                    else Say(LiftRules.PromptKey(s, Tier));
                    break;
            }
            awaitingTap = true;
        }

        Transform KidChair => lift != null && chair < lift.chairs.Length ? lift.chairs[chair] : null;
        /// <summary>Reach back for the chair with the free hand: Big holds both poles in the right hand, so the left reaches.</summary>
        SkierPose ReadyPose => Tier == AgeTier.Big ? LiftPoses.ReadyLeft : LiftPoses.Ready;

        Transform KidBar => lift != null && chair < lift.bars.Length ? lift.bars[chair] : null;

        /// <summary>Big's choice steps: freeze-and-choose picture tiles (the poles, or what comes before the bar).</summary>
        void Ask(LiftStep s)
        {
            var right = Option(LiftRules.Right(s, Tier));
            var decoys = new List<ChoiceOption>();
            foreach (var d in LiftRules.Decoys(s, Tier)) decoys.Add(Option(d));
            var round = new ChoiceRound(right, decoys, Tier);
            int id = runId;
            Transform subject = s == LiftStep.Warn ? KidBar : poles.transform;
            FreezeAndChoose.Show(round, LiftRules.QuestionKey(s), subject != null ? new[] { subject } : new Transform[0], r =>
            {
                if (id != runId || !Flow.Is(LessonPhase.Play)) return;
                run.Record(r);
                StartCoroutine(Solved(s));
            });
        }

        /// <summary>Tile picture: the posed kid (pole holds / bar warning), null = text tile (no GPU yet).</summary>
        Sprite Snapshot(string id)
        {
            var shots = System.Array.IndexOf(LiftRules.PoleOptions, id) >= 0 ? poleShots : warnShots;
            return shots != null ? shots.Get(id) : null;
        }

        ChoiceOption Option(string id) =>
            new ChoiceOption(id, Snapshot(id),
                             LiftRules.OptionKey(id), LiftRules.WrongKey(id));   // both questions: snapshots of the kid

        // ───────────── answers ─────────────

        /// <summary>A tap on a world target (<see cref="TapLine"/> / <see cref="TapPoles"/> / <see cref="TapChair"/> / <see cref="TapBar"/>), from <see cref="TickPlay"/> or tests.</summary>
        void HandleTap(string target)
        {
            if (!awaitingTap || run == null) return;
            if (target == TapLine && run.Step == LiftStep.Line) Judge(LiftRules.JudgeLine(prevPassed));
            else if (target == TapPoles && run.Step == LiftStep.Poles) Judge(LiftRules.GivePoles);
            else if (target == TapChair && run.Step == LiftStep.LookBack) Judge(LiftRules.Look);
            else if (target == TapChair && run.Step == LiftStep.Sit) Judge(LiftRules.JudgeSit(ChairDistance()));
            else if (target == TapBar && (run.Step == LiftStep.Warn || run.Step == LiftStep.Bar)) Judge(LiftRules.JudgeBar(run.Step));
        }

        /// <summary>The action button (SIT!, BAR COMING DOWN!).</summary>
        void HandleAction(LiftUi.Action a)
        {
            if (!awaitingTap || run == null) return;
            switch (a)
            {
                case LiftUi.Action.Warn: Judge(LiftRules.Warn); break;
            }
        }

        float ChairDistance()
        {
            if (lift == null || chairAtLegs) return 0f;
            float d = lift.DistanceTo(chair, sContact);
            return d > lift.Path.Length - 1f ? 0f : d;   // just past the legs counts as touching
        }

        void Judge(string id)
        {
            var step = run.Step;
            var res = run.Answer(id);
            if (res == ChoiceResult.Ignored) return;
            PlayAnswer(res);
            Log.Info("lesson." + LessonId, "answer " + id + " -> " + res + " (step " + LiftRules.Id(step) + ")");
            awaitingTap = false;
            if (res == ChoiceResult.Right)
            {
                Coach?.ClearCue();
                ui.SetPulse(false);
                Highlight(null);
                StartCoroutine(Solved(step));
                return;
            }
            int rid = runId;
            void Retry()
            {
                if (rid != runId || !Flow.Is(LessonPhase.Play)) return;
                awaitingTap = true;
                if (step == LiftStep.Sit && chairAtLegs) OnChairAtLegs();
                else if (step == LiftStep.Warn) ui.SetPulse(true);
            }
            if (Coach != null) Coach.Explain(LiftRules.WrongKey(id), Retry);
            else { Speech.SayKey(LiftRules.WrongKey(id)); Retry(); }
        }

        IEnumerator Solved(LiftStep s)
        {
            ui.ShowAction(LiftUi.Action.None);
            switch (s)
            {
                case LiftStep.Line:
                    Say(LiftRules.GoodKey(s, Tier));
                    yield return GlideToLine();
                    break;
                case LiftStep.Poles:
                    Glow.Off(poles.transform);
                    if (Tier == AgeTier.Little && coachHand != null) { poles.MoveTo(coachHand, coachHand, Coach.transform, 0.7f); Coach.leftHandBusy = true; }
                    else if (kidHandR != null) poles.MoveTo(kidHandR, kidHandR, kid, 0.5f);   // both poles in the right hand (on the camera side; the left reaches for the chair)
                    Say(LiftRules.GoodKey(s, Tier));
                    yield return new WaitForSecondsRealtime(0.8f);
                    if (Coach != null && Coach.Gestures != null) Coach.Gestures.ReachOut(false);
                    break;
                case LiftStep.LookBack:
                    Say(LiftRules.GoodKey(s, Tier));
                    camMode = CamMode.LookBack;
                    pose?.Play(new[] { new SkierPose.Key(LiftPoses.LookBack, 0.7f) });
                    Sfx(sheaveClip, 0.6f);   // the chair rattles round the bull wheel
                    StartCoroutine(Approach());
                    yield return new WaitForSecondsRealtime(1.2f);
                    break;
                case LiftStep.Sit:
                    while (!chairAtLegs) yield return null;   // a tap inside the window: the chair finishes touching first
                    Say(LiftRules.GoodKey(s, Tier));
                    yield return SitDown();
                    break;
                case LiftStep.Warn:
                    Say(LiftRules.GoodKey(s, Tier));
                    break;
                case LiftStep.Bar:
                    Say(LiftRules.GoodKey(s, Tier));   // Little: the instructor's "bar coming down, everyone!"
                    yield return LowerBar();
                    break;
            }
            yield return WaitTalk(8f);
            if (run.Advance()) BeginStep();
            else Flow.Go(LessonPhase.Finale);
        }

        /// <summary>Runs the lift until the kid's chair touches the back of the legs, easing to a stop there (no timer: it waits).</summary>
        IEnumerator Approach()
        {
            if (lift == null) { chairAtLegs = true; yield break; }
            approaching = true;
            chairAtLegs = false;
            while (approaching)
            {
                float d = ChairDistance();
                lift.Speed = LiftChairs.ApproachSpeed(d, Cruise, Decel);
                if (d < 2.2f && camMode == CamMode.LookBack)
                {
                    camMode = CamMode.Main;   // turn back to the front and reach for the chair
                    pose?.Play(new[] { new SkierPose.Key(ReadyPose, 0.8f) });
                }
                if (lift.Speed <= 0f) break;
                yield return null;
            }
            lift.Speed = 0f;
            lift.PlaceChair(chair, sContact, 0f);
            approaching = false;
            chairAtLegs = true;
            Sfx(chairBumpClip, 0.45f);
            Log.Info("lesson." + LessonId, "chair at the legs");
            if (awaitingTap && run != null && run.Step == LiftStep.Sit) OnChairAtLegs();
        }

        /// <summary>The chair touches the legs and waits: Little gets the instructor's "sit now" (the chair glows, he points at the seat).</summary>
        void OnChairAtLegs()
        {
            idle = 0;
            if (Tier != AgeTier.Little) return;
            if (Coach != null) Coach.Cue(KidChair, LiftRules.SitNowKey);
        }

        IEnumerator SitDown()
        {
            var c = KidChair;
            if (c == null || pose == null) yield break;
            StartCoroutine(SeatCoach(0.7f));   // the instructor sits on the other seat at the same time
            kid.SetParent(c, true);   // from now on the kid rides with the chair
            Vector3 seatW = c.TransformPoint(LiftChairGeo.KidSeatLocal);
            Vector3 seat = kid.InverseTransformPoint(seatW);
            seatTop = seat.y;
            seatHips = LiftPoses.HipsOnSeat(seat, pose.HipsBind);
            bool done = false;
            pose.Play(new[] { new SkierPose.Key(LiftPoses.Seated(seatHips, seatTop), 0.7f) }, () => done = true);
            while (!done) yield return null;
            seated = true;
            Sfx(chairBumpClip, 0.8f);
        }

        Vector3 BarHandsPoint()
        {
            var c = KidChair;
            Vector3 end = LiftChairGeo.BarEnd(LiftChairGeo.BarDownDeg);
            return kid.InverseTransformPoint(c.TransformPoint(new Vector3(LiftChairGeo.KidSeatX, end.y, end.z)));
        }

        IEnumerator LowerBar()
        {
            if (lift == null) yield break;
            if (seated && pose != null) pose.Play(new[] { new SkierPose.Key(LiftPoses.HoldBar(seatHips, seatTop, BarHandsPoint()), BarSeconds * 1.1f) });
            for (float t = 0; t < 1f; t += Time.unscaledDeltaTime / BarSeconds)
            {
                lift.SetBar(chair, Mathf.SmoothStep(0, 1, t));
                if (t > 0.6f) coachOnBar = true;   // his near hand joins the kid's on the bar (and stays there riding away)
                yield return null;
            }
            lift.SetBar(chair, 1f);
            Sfx(barClunkClip);
        }

        IEnumerator WaitTalk(float max)
        {
            for (float t = 0; t < max && Coach != null && Coach.IsTalking; t += Time.unscaledDeltaTime) yield return null;
        }

        void ClearStep()
        {
            awaitingTap = false;
            Coach?.ClearCue();
            Highlight(null);
            if (ui != null) ui.ShowAction(LiftUi.Action.None);
            if (poles != null) Glow.Off(poles.transform);
        }

        // ───────────── input ─────────────

        void TickPlay(float dt)
        {
            KeepHighlight();
            if (!awaitingTap || run == null) return;
            var step = run.Step;
            if (Tier == AgeTier.Big && !hinted && (step != LiftStep.Sit || chairAtLegs) && (step != LiftStep.Line || prevPassed) && !LiftRules.UsesFreeze(step, Tier))
            {
                idle += dt;
                if (idle > LiftRules.BigHintSeconds && !(Coach != null && Coach.IsTalking)) GiveHint(step);
            }
            var p = Pointer.current;
            if (p == null || !p.press.wasPressedThisFrame) return;
            if (EventSystem.current != null && EventSystem.current.IsPointerOverGameObject()) return;
            Vector2 at = p.position.ReadValue();
            float tolerance = 0.07f * Mathf.Min(Screen.width, Screen.height);
            if (step == LiftStep.Line && LineTapped(at, tolerance)) HandleTap(TapLine);
            else if (step == LiftStep.Poles && ScreenDistance(poles.Centre.position, 0.3f, at) <= tolerance) HandleTap(TapPoles);
            else if ((step == LiftStep.LookBack || step == LiftStep.Sit) && KidChair != null && ScreenDistance(ChairTapPoint(), 0.8f, at) <= tolerance) HandleTap(TapChair);
            else if ((step == LiftStep.Warn || step == LiftStep.Bar) && KidBar != null && ScreenDistance(BarTapPoint(), 0.35f, at) <= tolerance) HandleTap(TapBar);
        }

        void GiveHint(LiftStep step)
        {
            hinted = true;
            Log.Info("lesson." + LessonId, "hint after " + LiftRules.BigHintSeconds + " s");
            switch (step)
            {
                case LiftStep.Line: if (Coach != null && loadLine != null) Coach.Cue(loadLine, LiftRules.HelpKey(step)); break;
                case LiftStep.LookBack: if (Coach != null) Coach.Cue(KidChair, LiftRules.HelpKey(step)); break;
                case LiftStep.Sit: if (Coach != null) Coach.Cue(KidChair, LiftRules.SitNowKey); break;
                case LiftStep.Warn: ui.SetPulse(true); Say(LiftRules.HelpKey(step)); break;
                case LiftStep.Bar: if (Coach != null) Coach.Cue(KidBar, LiftRules.HelpKey(step)); break;
            }
        }

        /// <summary>The middle of the kid's waiting chair, just above the seat.</summary>
        Vector3 ChairTapPoint() => KidChair.TransformPoint(new Vector3(0, LiftChairGeo.SeatTopY + 0.3f, 0));

        /// <summary>The raised bar's crossbar above the kid's side of the seat.</summary>
        Vector3 BarTapPoint()
        {
            Vector3 end = LiftChairGeo.BarEnd(LiftChairGeo.BarUpDeg);
            return KidChair.TransformPoint(new Vector3(LiftChairGeo.KidSeatX * 0.5f, end.y, end.z));
        }

        /// <summary>Pixels from a screen point to a world sphere's edge (≤ 0 = on it).</summary>
        float ScreenDistance(Vector3 world, float radius, Vector2 screen)
        {
            Vector3 c = Cam.WorldToScreenPoint(world);
            if (c.z <= 0) return float.MaxValue;
            Vector3 edge = Cam.WorldToScreenPoint(world + Cam.transform.right * radius);
            return Vector2.Distance(screen, c) - Vector2.Distance(c, edge);
        }
    }
}
