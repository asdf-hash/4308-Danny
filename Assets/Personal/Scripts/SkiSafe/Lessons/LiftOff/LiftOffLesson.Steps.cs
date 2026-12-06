using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;

namespace SkiSafe
{
    /// <summary>Lesson 4 play: intro while riding, then the steps of <see cref="LiftOffRules.Steps"/> (bar tap, STAND, where to go).</summary>
    public partial class LiftOffLesson
    {
        /// <summary>World tap targets (tests call <see cref="HandleTap"/> with these).</summary>
        public const string TapBar = "bar", TapClear = LiftOffRules.MoveClear, TapBottom = LiftOffRules.StopBottom;

        LiftOffRun run;
        bool awaitingTap;
        float idle;
        bool hinted;
        int runId;
        bool pastSign, skisTouched, pastTower;
        FallTarget clearTarget, bottomTarget;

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
            Log.State("lesson." + LessonId + ".step", run.Index == 0 ? "intro" : LiftOffRules.Id(LiftOffRules.Steps(Tier)[run.Index - 1]), LiftOffRules.Id(s));
            DebugInfo.Set("lift_off.step", LiftOffRules.Id(s) + " (" + (run.Index + 1) + "/" + run.Count + ")");
            if (LiftOffRules.UsesFreeze(s, Tier)) { AskClear(); return; }
            switch (s)
            {
                case LiftOffStep.Bar:
                    if (pastSign) OnSign();
                    else Say(LiftOffRules.PromptKey(s, Tier));
                    break;
                case LiftOffStep.Stand:
                    ui.ShowStand(true);
                    if (skisTouched) OnSkisTouch();
                    else Say(LiftOffRules.PromptKey(s, Tier));
                    break;
                case LiftOffStep.Clear:
                    SpawnClearTargets();
                    if (Coach != null) Coach.Cue(clearTarget.transform, LiftOffRules.PromptKey(s, Tier));
                    else Say(LiftOffRules.PromptKey(s, Tier));
                    break;
            }
            awaitingTap = true;
        }

        Transform KidChair => lift != null && chair < lift.chairs.Length ? lift.chairs[chair] : null;
        Transform KidBar => lift != null && chair < lift.bars.Length ? lift.bars[chair] : null;

        /// <summary>The chair has passed the "raise the bar" sign: Little gets "bar up now" with the bar pointed out.</summary>
        void OnSign()
        {
            idle = 0;
            if (Tier != AgeTier.Little) return;
            if (Coach != null) Coach.Cue(KidBar, LiftOffRules.BarNowKey);
            else Say(LiftOffRules.BarNowKey);
        }

        /// <summary>The skis touch the deck: Little gets "stand up now" (STAND pulsing, the instructor pointing at the unload sign).</summary>
        void OnSkisTouch()
        {
            idle = 0;
            if (Tier != AgeTier.Little) return;
            ui.SetPulse(true);
            if (Coach != null) Coach.Cue(unloadSign != null ? unloadSign : KidChair, LiftOffRules.StandNowKey);
            else Say(LiftOffRules.StandNowKey);
        }

        void AskClear()
        {
            var right = Option(LiftOffRules.Right(LiftOffStep.Clear));
            var decoys = new List<ChoiceOption>();
            foreach (var d in LiftOffRules.Decoys(LiftOffStep.Clear, Tier)) decoys.Add(Option(d));
            var round = new ChoiceRound(right, decoys, Tier);
            int id = runId;
            var highlight = KidChair != null ? new[] { KidChair } : new Transform[0];   // your chair is still coming down the ramp
            FreezeAndChoose.Show(round, LiftOffRules.QuestionClear, highlight, r =>
            {
                if (id != runId || !Flow.Is(LessonPhase.Play)) return;
                run.Record(r);
                StartCoroutine(Solved(LiftOffStep.Clear));
            });
        }

        static ChoiceOption Option(string id) =>
            new ChoiceOption(id, LiftOffIcons.For(id), LiftOffRules.OptionKey(id), LiftOffRules.WrongKey(id));

        void SpawnClearTargets()
        {
            RemoveTargets();
            var rot = Quaternion.identity;
            clearTarget = FallTarget.Disc(TapClear, LiftTopGeo.ClearSpot, rot, 1.1f, c => FlatMat(c, 0.3f));
            // the decoy: just ahead of the ramp bottom, still under the chairs
            bottomTarget = FallTarget.Disc(TapBottom, LiftTopGeo.BottomSpot + new Vector3(0, 0, -1.4f), rot, 1.1f, c => FlatMat(c, 0.3f));
        }

        void RemoveTargets()
        {
            if (clearTarget != null) Destroy(clearTarget.gameObject);
            if (bottomTarget != null) Destroy(bottomTarget.gameObject);
            clearTarget = bottomTarget = null;
        }

        // ───────────── answers ─────────────

        /// <summary>A tap on a world target (<see cref="TapBar"/>, Little's <see cref="TapClear"/> / <see cref="TapBottom"/>), from <see cref="TickPlay"/> or tests.</summary>
        void HandleTap(string target)
        {
            if (!awaitingTap || run == null) return;
            if (target == TapBar && run.Step == LiftOffStep.Bar) Judge(LiftOffRules.JudgeBar(ChairZ() - LiftTopGeo.SignZ));
            else if ((target == TapClear || target == TapBottom) && run.Step == LiftOffStep.Clear && !LiftOffRules.UsesFreeze(run.Step, Tier)) Judge(target);
        }

        /// <summary>The STAND! button.</summary>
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
                ui.SetPulse(false);
                StartCoroutine(Solved(step));
                return;
            }
            int rid = runId;
            void Retry()
            {
                if (rid != runId || !Flow.Is(LessonPhase.Play)) return;
                awaitingTap = true;
                if (step == LiftOffStep.Bar && pastSign) OnSign();
                else if (step == LiftOffStep.Stand && skisTouched) OnSkisTouch();
                else if (step == LiftOffStep.Clear && clearTarget != null && Coach != null) Coach.Cue(clearTarget.transform);
            }
            if (Coach != null) Coach.Explain(LiftOffRules.WrongKey(id), Retry);
            else { Speech.SayKey(LiftOffRules.WrongKey(id)); Retry(); }
        }

        IEnumerator Solved(LiftOffStep s)
        {
            ui.ShowStand(false);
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
                    break;
                case LiftOffStep.Clear:
                    RemoveTargets();
                    Say(LiftOffRules.GoodKey(s, Tier));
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
            awaitingTap = false;
            Coach?.ClearCue();
            if (ui != null) ui.ShowStand(false);
            RemoveTargets();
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
                    Sfx(skisTouchClip, 0.6f);
                    Log.Info("lesson." + LessonId, "skis touch the deck");
                    if (awaitingTap && run.Step == LiftOffStep.Stand) OnSkisTouch();
                }
            }
            if (!awaitingTap) return;
            var step = run.Step;
            bool momentCame = step == LiftOffStep.Bar ? pastSign : step == LiftOffStep.Stand && skisTouched;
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
            else if (step == LiftOffStep.Clear && clearTarget != null)
            {
                float dc = clearTarget.ScreenDistance(Cam, at), db = bottomTarget != null ? bottomTarget.ScreenDistance(Cam, at) : float.MaxValue;
                if (Mathf.Min(dc, db) <= tolerance) HandleTap(dc <= db ? TapClear : TapBottom);
            }
        }

        void GiveHint(LiftOffStep step)
        {
            hinted = true;
            Log.Info("lesson." + LessonId, "hint after " + LiftOffRules.BigHintSeconds + " s");
            switch (step)
            {
                case LiftOffStep.Bar: if (Coach != null) Coach.Cue(KidBar, LiftOffRules.HelpKey(step)); break;
                case LiftOffStep.Stand: ui.SetPulse(true); if (Coach != null) Coach.Cue(unloadSign != null ? unloadSign : KidChair, LiftOffRules.StandNowKey); break;
            }
        }

        /// <summary>The lowered bar's crossbar in front of the kid.</summary>
        Vector3 BarTapPoint()
        {
            Vector3 end = LiftChairGeo.BarEnd(LiftChairGeo.BarDownDeg);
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
