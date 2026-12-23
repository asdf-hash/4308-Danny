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
        const float LateDecel = 1f;    // the operator's stop when the kid misses the sit (braking distance 0.6 m at cruise < SitBrakeAt)
        const float BarSeconds = 1.3f;

        LiftRun run;
        bool awaitingTap;
        bool approaching, chairAtLegs, seated;
        bool sitGo, sitWindow, operatorStop;   // a right SIT tap / the window is open / missed: the chair was braked to a stop
        float idle;
        bool hinted;
        readonly StrongHint worldHint = new StrongHint();   // 2 wrong world taps on a step: hint really hard (tiles: FreezeAndChoose does it)
        bool strongPending;   // given once the right thing can be tapped (the chair in front has passed / the sit window is open)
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
            worldHint.Reset();
            strongPending = false;
            slowTold = false;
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
                    if (chairAtLegs && Tier == AgeTier.Little) OnChairAtLegs();   // already stopped at the legs: straight to "sit now"
                    else if (sitWindow && Tier == AgeTier.Little) OnSitWindow();
                    else StartCoroutine(SitPrompt());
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
            else if (target == TapChair && run.Step == LiftStep.Sit) Judge(LiftRules.JudgeSit(ChairDistance(), Tier));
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
                if (step == LiftStep.Bar) barDown = true;   // the lift may carry on (eases back up to cruise)
                Coach?.ClearCue();
                ui.SetPulse(false);
                Highlight(null);
                StartCoroutine(Solved(step));
                return;
            }
            int rid = runId;
            bool strong = worldHint.RecordWrong();
            void Retry()
            {
                if (rid != runId || !Flow.Is(LessonPhase.Play)) return;
                awaitingTap = true;
                if (step == LiftStep.Sit && chairAtLegs) OnChairAtLegs();
                else if (step == LiftStep.Warn) ui.SetPulse(true);
                if (strong) GiveStrongHint(step);
            }
            if (step == LiftStep.Sit)
            {
                // the chair keeps coming: taps count again at once (a right one cuts the explanation short); the strong
                // hint waits for the end of the explanation so the lines don't cut each other
                void Hint() { if (strong && rid == runId && run.Step == LiftStep.Sit && !run.Solved) GiveStrongHint(step); }
                if (Coach != null) Coach.Explain(LiftRules.WrongKey(id), Hint); else { Speech.SayKey(LiftRules.WrongKey(id)); Hint(); }
                strong = false;
                Retry();
            }
            else if (Coach != null) Coach.Explain(LiftRules.WrongKey(id), Retry);
            else { Speech.SayKey(LiftRules.WrongKey(id)); Retry(); }
        }

        /// <summary>
        /// 2nd wrong world tap on a step (shared <see cref="StrongHint"/> rule, both tiers): the instructor points at
        /// the right thing, it glows, the hint line. Only once it is right to tap it: the red line after the chair in
        /// front has passed, the chair once the sit window is open; until then it waits (<see cref="strongPending"/>).
        /// </summary>
        void GiveStrongHint(LiftStep step)
        {
            if (!awaitingTap && step != LiftStep.Sit) return;
            switch (step)
            {
                case LiftStep.Line:
                    if (!prevPassed) { strongPending = true; return; }
                    StrongHint.Give(loadLine);
                    break;
                case LiftStep.Sit:
                    if (!sitWindow && !chairAtLegs) { strongPending = true; return; }
                    StrongHint.Give(KidChair);
                    break;
                case LiftStep.Bar:
                case LiftStep.Warn:   // a bar tap during Big's warning: the warning tile is the answer (the panel hints its tile)
                    if (step == LiftStep.Bar) StrongHint.Give(KidBar);
                    break;
                default: StrongHint.Give(KidChair); break;
            }
            strongPending = false;
        }

        /// <summary>A strong hint waiting for its moment (chair passed / sit window open).</summary>
        void GivePendingStrongHint()
        {
            if (!strongPending || run == null || run.Solved) return;
            GiveStrongHint(run.Step);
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
                    run.Advance();   // the chair is coming: no waiting for the line to end
                    BeginStep();
                    yield break;
                case LiftStep.Sit:
                    sitGo = true;
                    Say(LiftRules.GoodKey(s, Tier));
                    yield return BoardChair();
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

        Vector3 BarHandsPoint(float down01 = 1f)
        {
            var c = KidChair;
            Vector3 end = LiftChairGeo.BarEnd(LiftChairGeo.BarAngle(down01));
            return kid.InverseTransformPoint(c.TransformPoint(new Vector3(LiftChairGeo.KidSeatX, end.y, end.z)));
        }

        /// <summary>How far down the bar is (0..1) where the hands take it: about level, in front of the shoulders.</summary>
        const float GrabDown = 0.55f;

        IEnumerator LowerBar()
        {
            if (lift == null) yield break;
            // the kid's hands go to the bar: Big's poles (both in the kid's right hand) point out and back over the empty
            // seat beside him, clear of the bar, his mitts and his legs (hanging / forward they ran through all three).
            // Little's are already in the instructor's hand.
            if (Tier == AgeTier.Big && poles != null) poles.TipDir = LiftPoles.BarTip;
            var from = pose != null ? pose.Current : default;
            for (float t = 0; t < 1f; t += Time.unscaledDeltaTime / BarSeconds)
            {
                float down = Mathf.SmoothStep(0, 1, t);
                lift.SetBar(chair, down);
                // the hands meet the bar on its way down and ride it (they reached for where it would END before,
                // arriving early and waiting while the bar came down onto them). They never reach up for it above
                // about shoulder height (GrabDown): high up the arms folded overhead and twisted (joint probe).
                if (seated && pose != null)
                    pose.Set(SkierPose.Lerp(from, LiftPoses.HoldBar(seatHips, seatTop, BarHandsPoint(Mathf.Max(down, GrabDown))), Mathf.SmoothStep(0, 1, Mathf.InverseLerp(0.3f, 0.75f, t))));
                if (t > 0.6f) coachOnBar = true;   // his near hand joins the kid's on the bar (and stays there riding away)
                yield return null;
            }
            lift.SetBar(chair, 1f);
            if (seated && pose != null) pose.Set(LiftPoses.HoldBar(seatHips, seatTop, BarHandsPoint()));
            Sfx(barClunkClip, 0.5f);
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
