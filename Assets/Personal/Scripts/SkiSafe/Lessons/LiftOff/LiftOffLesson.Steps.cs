using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;

namespace SkiSafe
{
    /// <summary>
    /// Lesson 4 play: intro while riding, then the steps of <see cref="LiftOffRules.Steps"/>. One-action steps keep a
    /// highlight on the one thing once its moment comes (both tiers): the bar glows past the sign, STAND pulses when
    /// the skis touch; early presses are still judged wrong. The choice step (where to go after the ramp) is in the
    /// world: tappable places (Little 2, Big 4; .Clear.cs).
    /// </summary>
    public partial class LiftOffLesson
    {
        /// <summary>World tap targets (tests call <see cref="HandleTap"/> with these).</summary>
        public const string TapBar = "bar", TapKid = "kid";

        LiftOffRun run;
        bool awaitingTap;
        float idle;
        bool hinted;
        readonly StrongHint strongHint = new StrongHint();   // 2 wrong answers on a step: hint really hard (all lessons)
        bool strongPending;                                   // earned, waiting for the step's moment (sign / skis touch)
        int runId;
        bool pastSign, skisTouched, pastTower;

        void StartPlay()
        {
            ui.HideAll();
            ShowPip(false);
            ClearStep();
            ResetKid();
            run = new LiftOffRun(Tier);
            runId++;
            camMode = CamMode.Follow;
            camWide = 0f;
            if (KidChair != null) followYaw = KidChair.eulerAngles.y;
            DebugInfo.Set("lift_off.step", "intro");
            DriveTo(sSignStop);   // ride up; the chair waits past the sign until the bar is up
            StartCoroutine(Intro());
        }

        IEnumerator Intro()
        {
            Say("lift_off.coach.intro");
            yield return WaitTalk(10f);
            BeginStep();
        }

        void BeginStep()
        {
            var s = run.Step;
            ClearStep();
            idle = 0;
            hinted = false;
            strongHint.Reset();
            strongPending = false;
            Log.State("lesson." + LessonId + ".step", run.Index == 0 ? "intro" : LiftOffRules.Id(LiftOffRules.Steps(Tier)[run.Index - 1]), LiftOffRules.Id(s));
            DebugInfo.Set("lift_off.step", LiftOffRules.Id(s) + " (" + (run.Index + 1) + "/" + run.Count + ")");
            bool now = s == LiftOffStep.Bar ? pastSign : s == LiftOffStep.Stand && skisTouched;   // its moment is already here: "now" is the whole line
            if (!now || Tier == AgeTier.Big) Say(LiftOffRules.PromptKey(s, Tier));
            AfterTalk(() =>
            {
                awaitingTap = true;
                if (s == LiftOffStep.Clear) SpawnClearSpots();
                else if (s == LiftOffStep.Bar && pastSign) OnSign();
                else if (s == LiftOffStep.Stand && skisTouched) OnSkisTouch();
            });
        }

        Transform KidChair => lift != null && chair < lift.chairs.Length ? lift.chairs[chair] : null;
        Transform KidBar => lift != null && chair < lift.bars.Length ? lift.bars[chair] : null;

        /// <summary>The chair has passed the "raise the bar" sign: the bar glows (the one thing to do); Little also gets "bar up now".</summary>
        void OnSign()
        {
            idle = 0;
            if (strongPending) { GiveStrongHint(LiftOffStep.Bar); return; }
            if (Tier != AgeTier.Little) { Glow.On(KidBar); return; }
            awaitingTap = false;   // "bar up now" is said first, then the bar lights up and takes the tap
            Say(LiftOffRules.BarNowKey);
            AfterTalk(() =>
            {
                Glow.On(KidBar);
                Coach?.Cue(KidBar);
                awaitingTap = true;
            });
        }

        /// <summary>
        /// The skis touch the deck: the kid pulses and glows with a ring under the skis (the one thing to do: tap the kid
        /// to stand, no button over the picture); Little also gets "stand up now" and the instructor points at the kid.
        /// </summary>
        void OnSkisTouch()
        {
            idle = 0;
            if (strongPending) { GiveStrongHint(LiftOffStep.Stand); return; }
            if (Tier != AgeTier.Little) { ShowStandTarget(); return; }
            awaitingTap = false;
            Say(LiftOffRules.StandNowKey);
            AfterTalk(() =>
            {
                ShowStandTarget();
                Coach?.Cue(kid);
                awaitingTap = true;
            });
        }

        FallTarget standRing;

        /// <summary>The kid glows and a ring marks the skis on the deck.</summary>
        void ShowStandTarget()
        {
            Glow.On(kid);
            if (standRing == null && kid != null) standRing = FallTarget.Disc("stand_ring", RingPos(), Quaternion.identity, 1.7f, c => FlatMat(c, 0.3f));
        }

        void HideStandTarget()
        {
            Glow.Off(kid);
            if (standRing != null) { Destroy(standRing.gameObject); standRing = null; }
        }

        Vector3 RingPos() => new Vector3(kid.position.x, LiftTopGeo.GroundY(kid.position.z) + 0.04f, kid.position.z);

        /// <summary>The kid's torso: the tap target for standing up.</summary>
        Vector3 KidTapPoint() => kid.position + Vector3.up * 0.9f * kid.lossyScale.y;

        // ───────────── answers ─────────────

        /// <summary>A tap on a world target (<see cref="TapBar"/>, <see cref="TapKid"/>, or a "where now?" spot by option id), from <see cref="TickPlay"/> or tests.</summary>
        void HandleTap(string target)
        {
            if (!awaitingTap || run == null) return;
            if (target == TapKid && run.Step == LiftOffStep.Stand) HandleStand();
            else if (target == TapBar && run.Step == LiftOffStep.Bar) Judge(LiftOffRules.JudgeBar(ChairZ() - LiftTopGeo.SignZ));
            else if (run.Step == LiftOffStep.Clear && clearSpots.ContainsKey(target)) Judge(target);
        }

        /// <summary>Standing up (a tap on the kid, <see cref="TapKid"/>).</summary>
        void HandleStand()
        {
            if (!awaitingTap || run == null || run.Step != LiftOffStep.Stand) return;
            Judge(LiftOffRules.JudgeStand(ChairZ() - LiftTopGeo.TouchZ));
        }

        void Judge(string id)
        {
            var step = run.Step;
            var res = run.Answer(id);
            if (res == ChoiceResult.Ignored) return;
            PlayAnswer(res);
            Log.Info("lesson." + LessonId, "answer " + id + " -> " + res + " (step " + LiftOffRules.Id(step) + ")");
            awaitingTap = false;
            if (res == ChoiceResult.Right)
            {
                Coach?.ClearCue();
                Glow.Off(KidBar);
                HideStandTarget();
                StartCoroutine(Solved(step));
                return;
            }
            if (step == LiftOffStep.Clear) RemoveClearSpot(id);   // that place is out; pick from the rest
            if (strongHint.RecordWrong()) strongPending = true;   // 2nd wrong: hint really hard (once its moment comes)
            int rid = runId;
            void Retry()
            {
                if (rid != runId || !Flow.Is(LessonPhase.Play)) return;
                awaitingTap = true;
                if (strongPending && step == LiftOffStep.Clear) GiveStrongHint(step);
                else if (step == LiftOffStep.Bar && pastSign) OnSign();
                else if (step == LiftOffStep.Stand && skisTouched) OnSkisTouch();
                else if (step == LiftOffStep.Clear && Tier == AgeTier.Little && Coach != null) Coach.Cue(ClearSpotTarget);
            }
            if (Coach != null) Coach.Explain(LiftOffRules.WrongKey(id), Retry);
            else { Speech.SayKey(LiftOffRules.WrongKey(id)); Retry(); }
        }

        IEnumerator Solved(LiftOffStep s)
        {
            switch (s)
            {
                case LiftOffStep.Bar:
                    Say(LiftOffRules.GoodKey(s, Tier));
                    yield return RaiseBar();
                    DriveTo(sUnload);   // on to the unload point; the chair waits there
                    break;
                case LiftOffStep.Stand:
                    Say(LiftOffRules.GoodKey(s, Tier));
                    yield return StandAndGlide();
                    // the instructor is still on his way to his spot: "where now?" starts right away, he keeps walking
                    // (only the kid's own move to the clear spot waits for him, below)
                    break;
                case LiftOffStep.Clear:
                    RemoveClearSpots();
                    Say(LiftOffRules.GoodKey(s, Tier));
                    // the kid's turn to the clear spot must never cross his way: only this move waits for him (normally he arrived long ago)
                    for (float w = 0; !coachSettled && w < 10f; w += Time.unscaledDeltaTime) yield return null;
                    yield return MoveClear();
                    break;
            }
            yield return WaitTalk(8f);
            if (run.Advance()) BeginStep();
            else Flow.Go(LessonPhase.Finale);
        }

        IEnumerator WaitTalk(float max)
        {
            for (float t = 0; t < max && Coach != null && Coach.IsTalking; t += Time.unscaledDeltaTime) yield return null;
        }

        void ClearStep()
        {
            CancelOffer();
            awaitingTap = false;
            Coach?.ClearCue();
            if (kid != null) HideStandTarget();
            Glow.Off(KidBar);
            RemoveClearSpots();
        }

        // ───────────── per frame ─────────────

        void TickPlay(float dt)
        {
            if (run == null) return;
            if (seated && lift != null)
            {
                float z = ChairZ();
                if (!pastTower && z <= TowerZ) { pastTower = true; Sfx(towerClatterClip, 0.7f); }
                if (!pastSign && z <= LiftTopGeo.SignZ)
                {
                    pastSign = true;
                    Log.Info("lesson." + LessonId, "passed the raise-the-bar sign");
                    if (awaitingTap && run.Step == LiftOffStep.Bar) OnSign();
                }
                if (!skisTouched && z <= LiftTopGeo.TouchZ)
                {
                    skisTouched = true;
                    Sfx(skisTouchClip, 0.35f);
                    Log.Info("lesson." + LessonId, "skis touch the deck");
                    if (awaitingTap && run.Step == LiftOffStep.Stand) OnSkisTouch();
                }
            }
            if (standRing != null && kid != null) standRing.transform.position = RingPos();
            if (!awaitingTap) return;
            var step = run.Step;
            bool momentCame = step == LiftOffStep.Bar ? pastSign : step == LiftOffStep.Stand ? skisTouched : true;
            if (Tier == AgeTier.Big && !hinted && momentCame)
            {
                idle += dt;
                if (idle > LiftOffRules.BigHintSeconds && !(Coach != null && Coach.IsTalking)) GiveHint(step);
            }
            var p = Pointer.current;
            if (p == null || !p.press.wasPressedThisFrame) return;
            if (EventSystem.current != null && EventSystem.current.IsPointerOverGameObject()) return;
            Vector2 at = p.position.ReadValue();
            float tolerance = 0.07f * Mathf.Min(Screen.width, Screen.height);
            if (step == LiftOffStep.Bar && KidBar != null && ScreenDistance(BarTapPoint(), 0.35f, at) <= tolerance) HandleTap(TapBar);
            else if (step == LiftOffStep.Stand && kid != null && ScreenDistance(KidTapPoint(), 0.8f * kid.lossyScale.y, at) <= tolerance) HandleTap(TapKid);
            else if (step == LiftOffStep.Clear) { var id = ClearSpotAt(at, tolerance); if (id != null) HandleTap(id); }
        }

        /// <summary>
        /// The strong hint (2nd wrong answer, both tiers; replaces Big's timed hint): the bar glows and the instructor
        /// points at it / the kid pulses and the instructor points at the kid / the instructor points at the clear spot, with the shared hint line. Bar and Stand
        /// wait for their moment (past the sign, skis on the deck) so the hint never points at an early press.
        /// </summary>
        void GiveStrongHint(LiftOffStep step)
        {
            strongPending = false;
            hinted = true;
            Log.Info("lesson." + LessonId, "strong hint after " + StrongHint.AfterWrong + " wrong (" + LiftOffRules.Id(step) + ")");
            switch (step)
            {
                case LiftOffStep.Bar: Glow.On(KidBar); StrongHint.Give(KidBar); break;
                case LiftOffStep.Stand: ShowStandTarget(); StrongHint.Give(kid); break;
                case LiftOffStep.Clear: StrongHint.Give(ClearSpotTarget); break;
            }
        }

        void GiveHint(LiftOffStep step)
        {
            hinted = true;
            Log.Info("lesson." + LessonId, "hint after " + LiftOffRules.BigHintSeconds + " s");
            switch (step)
            {
                case LiftOffStep.Bar: if (Coach != null) Coach.Cue(KidBar, LiftOffRules.BarNowKey); break;   // past the sign: lift it now
                case LiftOffStep.Stand: if (Coach != null) Coach.Cue(kid, LiftOffRules.StandNowKey); else Say(LiftOffRules.StandNowKey); break;
                case LiftOffStep.Clear: if (Coach != null) Coach.Cue(ClearSpotTarget, LiftOffRules.OptionKey(LiftOffRules.MoveClear)); break;
            }
        }

        /// <summary>The lowered bar's crossbar in front of the kid.</summary>
        Vector3 BarTapPoint()
        {
            Vector3 end = LiftChairGeo.BarEnd(LiftChairGeo.BarDownDeg);
            return KidChair.TransformPoint(new Vector3(LiftTopGeo.KidSeatX * 0.5f, end.y, end.z));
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
