using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;

namespace SkiSafe
{
    /// <summary>
    /// Lesson 2 play: glide and wobble, then the tier's steps (FallRules.StepsFor; skis back on: FallingLesson.SkisOn.cs). Tile steps (FallRules.UsesTiles: skis, Big's sit) are a
    /// picture choice (freeze-and-choose tiles of the kid in each pose, from <see cref="FallSnapshots"/>); the other
    /// steps have glowing targets on the snow (one cued target, or Big's side-vs-middle discs). The right answer
    /// plays the real pose on the kid in the world, then the next step. No timer.
    /// </summary>
    public partial class FallingLesson
    {
        const float GlideSeconds = 3.2f;
        const float SwingSeconds = 1.5f;
        const float AsideSeconds = 2.4f;

        FallRun run;
        readonly List<FallTarget> targets = new List<FallTarget>();
        bool awaitingTap;
        readonly StrongHint worldHint = new StrongHint();   // 2 wrong taps on a step: hint really hard
        int runId;

        void StartPlay()
        {
            ui.HideAll();
            ShowPip(false);
            ClearStep();
            Coach?.ClearCue();
            ResetKid();
            run = new FallRun(Tier);
            runId++;
            DebugInfo.Set("falling.step", "intro");
            StartCoroutine(Intro());
        }

        IEnumerator Intro()
        {
            Say("falling.coach.intro");
            if (Coach != null && Coach.Gestures != null) Coach.Gestures.Wave();
            StartGlideSound();   // swoosh + glide loop, through the wobble until the tip-over
            Vector3 a = kidPos, b = kidStopSpot != null ? kidStopSpot.position : new Vector3(-1f, 0, 3.5f);
            for (float t = 0; t < 1f; t += Time.unscaledDeltaTime / GlideSeconds)
            {
                float e = Mathf.SmoothStep(0f, 1f, t);   // pushes off gently, slows to a stop
                PlaceKid(Vector3.Lerp(a, b, e), SlopeGeo.DownhillYaw);
                yield return null;
            }
            PlaceKid(b, SlopeGeo.DownhillYaw);
            yield return WaitTalk(12f);
            Say("falling.coach.wobble");
            bool wobbled = false;
            pose?.Play(new[]
            {
                new SkierPose.Key(FallPoses.Wobble(1), 0.35f), new SkierPose.Key(FallPoses.Wobble(-1), 0.4f),
                new SkierPose.Key(FallPoses.Wobble(1), 0.4f), new SkierPose.Key(FallPoses.Wobble(0), 0.3f),
            }, () => wobbled = true);
            while (pose != null && !wobbled) yield return null;
            BeginStep();
        }

        void BeginStep()
        {
            var s = run.Step;
            ClearStep();
            Log.State("lesson." + LessonId + ".step", run.Index == 0 ? "intro" : FallRules.Id(run.Steps[run.Index - 1]), FallRules.Id(s));
            DebugInfo.Set("falling.step", FallRules.Id(s) + " (" + (run.Index + 1) + "/" + run.Steps.Length + ")" +
                                          (FallRules.UsesTiles(s, Tier) ? " tiles" : " world"));
            worldHint.Reset();
            if (FallRules.UsesTiles(s, Tier)) { AskTiles(s); return; }

            Say(FallRules.PromptKey(s, Tier));
            AfterTalk(() =>
            {
                Spawn(run.Right);
                foreach (var d in run.Decoys) Spawn(d);
                awaitingTap = true;
                var right = Find(run.Right);
                if (FallRules.CueAtStart(s, Tier) && Coach != null && right != null) Coach.Cue(right.transform);
            });
        }

        /// <summary>A real choice: picture tiles of the kid in each pose.</summary>
        void AskTiles(FallStep s)
        {
            var right = Option(FallRules.Right(s));
            var decoys = new List<ChoiceOption>();
            foreach (var d in FallRules.Decoys(s, Tier)) decoys.Add(Option(d));
            var round = new ChoiceRound(right, decoys, Tier);
            int id = runId;
            FreezeAndChoose.Show(round, FallRules.QuestionKey(s), null, r =>
            {
                if (id != runId || !Flow.Is(LessonPhase.Play)) return;
                run.Record(r);
                StartCoroutine(Solved(s));
            });
        }

        ChoiceOption Option(string id) =>
            new ChoiceOption(id, snapshots != null ? snapshots.Get(id) : null, FallRules.OptionKey(id), FallRules.WrongKey(id));

        /// <summary>A tile pick in a tile step, or a tap on a world target (from <see cref="TickPlay"/>; tests call it directly).</summary>
        void HandleTap(string id)
        {
            if (run == null) return;
            if (FreezeAndChoose.Active != null) { FreezeAndChoose.Active.Pick(id); return; }
            if (!awaitingTap) return;
            var step = run.Step;
            var res = run.Tap(id);
            if (res == ChoiceResult.Ignored) return;
            PlayAnswer(res);
            Log.Info("lesson." + LessonId, "tap " + id + " -> " + res + " (step " + FallRules.Id(step) + ")");
            awaitingTap = false;
            if (res == ChoiceResult.Right)
            {
                Coach?.ClearCue();
                ClearStep();
                StartCoroutine(Solved(step));
                return;
            }
            var wrong = Find(id);
            if (wrong != null) { targets.Remove(wrong); Destroy(wrong.gameObject); }
            int rid = runId;
            void Retry()
            {
                if (rid != runId || !Flow.Is(LessonPhase.Play)) return;
                awaitingTap = true;
                var right = Find(run.Right);
                if (right == null) return;
                if (worldHint.RecordWrong()) StrongHint.Give(right.transform);   // 2nd wrong: point, glow, hint line
                else if (Coach != null) Coach.Cue(right.transform);
            }
            if (Coach != null) Coach.Explain(FallRules.WrongKey(id), Retry);
            else { Speech.SayKey(FallRules.WrongKey(id)); Retry(); }
        }

        /// <summary>A judged tile pick in this lesson's panel: Little gets the right tile glowing after a wrong one.</summary>
        void OnStepPicked(ChoiceResult r)
        {
            var f = FreezeAndChoose.Active;
            if (r == ChoiceResult.Wrong && f != null && FallRules.CueTileAfterWrong(Tier)) f.Cue(f.Round.Right.id);
        }

        IEnumerator Solved(FallStep s)
        {
            Say(FallRules.GoodKey(s));
            switch (s)
            {
                case FallStep.Sit:
                    StopGlideSound();
                    yield return PlayPose(FallPoses.TipAndSit);
                    Sfx(snowThumpClip, 0.5f);
                    yield return WaitTalk(6f);
                    yield return PopSkisOff();
                    if (FallRules.LosesRightSki(Tier))
                    {
                        // Big: both skis came off, so there's no skis step: feet across the hill, below you
                        Say("falling.coach.feet_below");
                        yield return SwingSkis();
                    }
                    else Say("falling.coach.ski_off");
                    break;
                case FallStep.Skis:
                    yield return SwingSkis();
                    Sfx(skisClickClip, 0.5f);
                    break;
                case FallStep.PushUp:
                    Sfx(snowCrunchClip, 0.4f);
                    yield return PlayPose(PushUpKeys());
                    break;
                case FallStep.SkiOne: yield return PlaceLoose(true); break;
                case FallStep.ClearBootOne: yield return KnockBoot(true); break;
                case FallStep.StepInOne: yield return StepIntoSki(true); break;
                case FallStep.SkiTwo: yield return PlaceLoose(false); break;
                case FallStep.ClearBootTwo: yield return KnockBoot(false); break;
                case FallStep.StepInTwo: yield return StepIntoSki(false); break;
                case FallStep.MoveAside: yield return MoveAside(); break;
            }
            yield return WaitTalk(8f);
            if (run.Advance()) BeginStep();
            else Flow.Go(LessonPhase.Finale);
        }

        IEnumerator PlayPose(SkierPose.Key[] keys)
        {
            if (pose == null) yield break;
            bool done = false;
            pose.Play(keys, () => done = true);
            while (!done) yield return null;
        }

        /// <summary>Seated: swing the skis around the hips until they lie across the hill, below (downhill of) the kid.</summary>
        IEnumerator SwingSkis()
        {
            Vector3 pivot = kidPos + SlopeGeo.Stand(kidYaw) * (FallPoses.SitPivot * skierScale);
            float from = kidYaw, to = SlopeGeo.AcrossYaw;
            for (float t = 0; t < 1f; t += Time.unscaledDeltaTime / SwingSeconds)
            {
                float yaw = Mathf.LerpAngle(from, to, Mathf.SmoothStep(0, 1, t));
                PlaceKid(pivot - SlopeGeo.Stand(yaw) * (FallPoses.SitPivot * skierScale), yaw);
                yield return null;
            }
            PlaceKid(pivot - SlopeGeo.Stand(to) * (FallPoses.SitPivot * skierScale), to);
        }

        IEnumerator MoveAside()
        {
            Vector3 a = kidPos;
            float x = trailSideSpot != null ? trailSideSpot.position.x : SlopeGeo.TrailHalfWidth - 0.8f;
            Vector3 b = new Vector3(x, 0, a.z);
            pose?.Play(new[] { new SkierPose.Key(FallPoses.Stand, 0.4f) });
            int steps = 0;
            for (float t = 0; t < 1f; t += Time.unscaledDeltaTime / AsideSeconds)
            {
                if (steps < 3 && t >= 0.12f + steps * 0.3f) { StepSound(); steps++; }   // 3 snow steps along the move
                PlaceKid(Vector3.Lerp(a, b, Mathf.SmoothStep(0, 1, t)), kidYaw);
                yield return null;
            }
            PlaceKid(b, kidYaw);
        }

        IEnumerator WaitTalk(float max)
        {
            for (float t = 0; t < max && Coach != null && Coach.IsTalking; t += Time.unscaledDeltaTime) yield return null;
        }

        // ───────────── world targets ─────────────

        Vector3 KidPoint(float x, float z, float yaw) => SlopeGeo.On(kidPos + SlopeGeo.Stand(yaw) * (new Vector3(x, 0, z) * skierScale));

        void Spawn(string id)
        {
            var sit = SlopeGeo.Stand(kidYaw);
            FallTarget t;
            switch (id)
            {
                case FallRules.Side: t = FallTarget.Disc(id, KidPoint(-0.45f, -0.55f, kidYaw), sit, 0.8f, c => FlatMat(c, 0.3f)); break;
                // hands: behind the seated kid (screen-left once the skis point across), where the body can't hide it
                case FallRules.Hands: t = FallTarget.Disc(id, KidPoint(-0.25f, -0.95f, kidYaw), sit, 0.65f, c => FlatMat(c, 0.3f)); break;
                case FallRules.TrailSide:
                    float x = trailSideSpot != null ? trailSideSpot.position.x : SlopeGeo.TrailHalfWidth - 0.8f;
                    t = FallTarget.Disc(id, SlopeGeo.On(x, kidPos.z), sit, 1.1f, c => FlatMat(c, 0.3f)); break;
                case FallRules.TrailMiddle: t = FallTarget.Disc(id, SlopeGeo.On(0.6f, kidPos.z - 2.2f), sit, 1.1f, c => FlatMat(c, 0.3f)); break;
                case FallRules.ClearFirst: case FallRules.ClearSecond: t = BootRing(id); break;
                // step in: the loose ski itself is the target (glows, the instructor points at it)
                case FallRules.StepInFirst: case FallRules.StepInSecond:
                    t = StepInTarget(id);
                    if (t == null) { Log.Warn("lesson." + LessonId, "no loose ski for " + id); return; }
                    break;
                default: Log.Warn("lesson." + LessonId, "no world target for " + id); return;
            }
            targets.Add(t);
        }

        FallTarget Find(string id) => targets.Find(t => t != null && t.Id == id);

        void ClearStep()
        {
            CancelOffer();
            awaitingTap = false;
            foreach (var t in targets)
                if (t != null) { Glow.Off(t.transform); if (!t.Keep) Destroy(t.gameObject); }   // loose skis stay
            targets.Clear();
            if (FreezeAndChoose.Active != null) FreezeAndChoose.Active.Close(false);
        }

        // ───────────── input ─────────────

        void TickPlay(float dt)
        {
            if (!awaitingTap) return;
            var p = Pointer.current;
            if (p == null || !p.press.wasPressedThisFrame) return;
            if (EventSystem.current != null && EventSystem.current.IsPointerOverGameObject()) return;
            Vector2 at = p.position.ReadValue();
            float tolerance = 0.07f * Mathf.Min(Screen.width, Screen.height);
            FallTarget best = null;
            float bestD = tolerance;
            foreach (var t in targets)
            {
                if (t == null) continue;
                float d = t.ScreenDistance(Cam, at);
                if (d <= bestD) { bestD = d; best = t; }
            }
            if (best != null) HandleTap(best.Id);
        }
    }
}
