using System.Collections.Generic;
using NUnit.Framework;
using SkiSafe.EditorTools;
using UnityEngine;

namespace SkiSafe.Tests
{
    /// <summary>Lesson 2: picture-choice rules per tier, the run state (choice results, stars), tile shots, slope maths, pose lerp, two-bone IK, string keys.</summary>
    public class FallingTests
    {
        [Test]
        public void Steps_PerTier_InStoryOrder()
        {
            CollectionAssert.AreEqual(new[] { FallStep.Sit, FallStep.Skis, FallStep.PushUp, FallStep.SkiTwo, FallStep.ClearBootTwo, FallStep.StepInTwo, FallStep.MoveAside },
                FallRules.StepsFor(AgeTier.Little), "Little: one ski off");
            CollectionAssert.AreEqual(new[] { FallStep.Sit, FallStep.PushUp, FallStep.SkiOne, FallStep.ClearBootOne, FallStep.StepInOne,
                                              FallStep.SkiTwo, FallStep.ClearBootTwo, FallStep.StepInTwo, FallStep.MoveAside },
                FallRules.StepsFor(AgeTier.Big), "Big: both skis off, feet swung across automatically");
            foreach (var t in new[] { AgeTier.Little, AgeTier.Big })
            {
                var list = new List<FallStep>(FallRules.StepsFor(t));
                foreach (var pair in new[] { (FallStep.ClearBootOne, FallStep.StepInOne), (FallStep.ClearBootTwo, FallStep.StepInTwo) })
                    if (list.Contains(pair.Item2)) Assert.AreEqual(list.IndexOf(pair.Item2) - 1, list.IndexOf(pair.Item1), "clear the boot right before stepping in");
            }
            foreach (var t in new[] { AgeTier.Little, AgeTier.Big })
            {
                int last = -1;
                foreach (var s in FallRules.StepsFor(t)) { Assert.Greater(FallRules.StepIndex(s), last, "story order"); last = FallRules.StepIndex(s); }
            }
            Assert.IsFalse(FallRules.LosesRightSki(AgeTier.Little));
            Assert.IsTrue(FallRules.LosesRightSki(AgeTier.Big));
            Assert.AreEqual(FallRules.Side, FallRules.Right(FallStep.Sit));
            Assert.AreEqual(FallRules.AcrossBelow, FallRules.Right(FallStep.Skis));
            Assert.AreEqual(FallRules.Hands, FallRules.Right(FallStep.PushUp));
            Assert.AreEqual(FallRules.FirstAcross, FallRules.Right(FallStep.SkiOne));
            Assert.AreEqual(FallRules.LooseAbove, FallRules.Right(FallStep.SkiTwo));
            Assert.AreEqual(FallRules.TrailSide, FallRules.Right(FallStep.MoveAside));
        }

        [Test]
        public void Tiers_TilesForRealChoices_WorldForSingleActions()
        {
            // tiles: skis, Big's sit, where each ski goes; world: Little's sit, push up, step-ins (the ski itself), move aside
            foreach (var t in new[] { AgeTier.Little, AgeTier.Big })
            {
                Assert.IsTrue(FallRules.UsesTiles(FallStep.Skis, t));
                Assert.IsTrue(FallRules.UsesTiles(FallStep.SkiOne, t));
                Assert.IsTrue(FallRules.UsesTiles(FallStep.SkiTwo, t));
                foreach (var w in new[] { FallStep.PushUp, FallStep.ClearBootOne, FallStep.StepInOne, FallStep.ClearBootTwo, FallStep.StepInTwo, FallStep.MoveAside })
                    Assert.IsFalse(FallRules.UsesTiles(w, t), w + " " + t);
                foreach (var single in new[] { FallStep.PushUp, FallStep.ClearBootOne, FallStep.StepInOne, FallStep.ClearBootTwo, FallStep.StepInTwo })
                    Assert.IsTrue(FallRules.CueAtStart(single, t), "one thing to do: highlighted " + single);
            }
            Assert.IsTrue(FallRules.UsesTiles(FallStep.Sit, AgeTier.Big));
            Assert.IsFalse(FallRules.UsesTiles(FallStep.Sit, AgeTier.Little));
            foreach (var s in new[] { FallStep.Sit, FallStep.Skis, FallStep.SkiOne, FallStep.SkiTwo })
            {
                var all = FallRules.AllOptions(s);
                Assert.AreEqual(4, all.Length);
                Assert.AreEqual(FallRules.Right(s), all[0]);
                Assert.AreEqual(3, FallRules.Decoys(s, AgeTier.Big).Length);
                foreach (var id in all) CollectionAssert.Contains(FallRules.TileIds, id);
            }
            Assert.AreEqual(1, FallRules.Decoys(FallStep.SkiTwo, AgeTier.Little).Length, "Little: 2 tiles");
            Assert.IsEmpty(FallRules.Decoys(FallStep.Sit, AgeTier.Little));
            Assert.IsTrue(FallRules.CueAtStart(FallStep.Sit, AgeTier.Little));
            Assert.IsTrue(FallRules.CueAtStart(FallStep.MoveAside, AgeTier.Little));
            CollectionAssert.AreEqual(new[] { FallRules.TrailMiddle }, FallRules.Decoys(FallStep.MoveAside, AgeTier.Big));
            Assert.IsFalse(FallRules.CueAtStart(FallStep.MoveAside, AgeTier.Big));
            Assert.IsFalse(FallRules.CueAtStart(FallStep.Skis, AgeTier.Little), "tiles are never world-cued");
            Assert.IsTrue(FallRules.CueTileAfterWrong(AgeTier.Little));
            Assert.IsFalse(FallRules.CueTileAfterWrong(AgeTier.Big));
            foreach (var id in FallRules.AllIds) CollectionAssert.Contains(FallRules.AllOptions(FallRules.StepOf(id)), id);
        }

        static ChoiceRound Round(FallStep s, AgeTier tier)
        {
            var decoys = new List<ChoiceOption>();
            foreach (var d in FallRules.Decoys(s, tier)) decoys.Add(new ChoiceOption(d));
            return new ChoiceRound(new ChoiceOption(FallRules.Right(s)), decoys, tier, new System.Random(1));
        }

        /// <summary>Answers the current step right, by tile or tap.</summary>
        static void AnswerRight(FallRun r)
        {
            if (FallRules.UsesTiles(r.Step, r.Tier))
            {
                var round = Round(r.Step, r.Tier);
                round.Pick(FallRules.Right(r.Step));
                r.Record(round);
            }
            else Assert.AreEqual(ChoiceResult.Right, r.Tap(FallRules.Right(r.Step)));
        }

        [Test]
        public void Run_Clean_ThreeStars()
        {
            foreach (var tier in new[] { AgeTier.Little, AgeTier.Big })
            {
                var r = new FallRun(tier);
                foreach (var s in FallRules.StepsFor(tier))
                {
                    Assert.AreEqual(s, r.Step);
                    AnswerRight(r);
                    Assert.IsTrue(r.Solved);
                    Assert.AreEqual(ChoiceResult.Ignored, r.Tap(FallRules.Right(s)), "solved: waits for Advance");
                    r.Advance();
                }
                Assert.IsTrue(r.Done);
                Assert.AreEqual(FallRules.StepsFor(tier).Length, r.FirstTryRight);
                Assert.AreEqual(3, r.Stars, tier.ToString());
            }
        }

        [Test]
        public void Run_TileStepsIgnoreTaps_WorldStepsJudgeThem()
        {
            var r = new FallRun(AgeTier.Big);
            Assert.AreEqual(ChoiceResult.Ignored, r.Tap(FallRules.Side), "Big sit is tiles: taps ignored");
            var sit = Round(FallStep.Sit, AgeTier.Big);
            Assert.AreEqual(4, sit.Options.Count);
            r.Record(sit);
            Assert.IsFalse(r.Solved, "unfinished round ignored");
            Assert.IsFalse(r.Advance(), "can't advance an unsolved step");
            sit.Pick(FallRules.Forward);
            sit.Pick(FallRules.Side);
            r.Record(sit);
            Assert.IsTrue(r.Advance());
            Assert.AreEqual(FallStep.PushUp, r.Step, "Big has no skis step");
            Assert.AreEqual(ChoiceResult.Ignored, r.Tap(FallRules.TrailMiddle), "not on the snow this step");
            Assert.AreEqual(ChoiceResult.Right, r.Tap(FallRules.Hands));
            r.Advance();
            AnswerRight(r); r.Advance();   // first ski (tiles)
            Assert.AreEqual(ChoiceResult.Right, r.Tap(FallRules.ClearFirst));
            r.Advance();
            Assert.AreEqual(ChoiceResult.Right, r.Tap(FallRules.StepInFirst));
            r.Advance();
            AnswerRight(r); r.Advance();   // second ski (tiles)
            Assert.AreEqual(ChoiceResult.Right, r.Tap(FallRules.ClearSecond));
            r.Advance();
            Assert.AreEqual(ChoiceResult.Right, r.Tap(FallRules.StepInSecond));
            r.Advance();
            Assert.AreEqual(ChoiceResult.Wrong, r.Tap(FallRules.TrailMiddle));
            Assert.AreEqual(ChoiceResult.Right, r.Tap(FallRules.TrailSide));
            r.Advance();
            Assert.IsTrue(r.Done);
            Assert.AreEqual(7, r.FirstTryRight);
            Assert.AreEqual(FallRules.Stars(7, AgeTier.Big), r.Stars);
            CollectionAssert.AreEqual(new[] { FallRules.Forward, FallRules.TrailMiddle }, r.WrongIds);
        }

        [Test]
        public void Shots_EveryTileHasOne_SkisVariantsDiffer()
        {
            foreach (var id in FallRules.TileIds) Assert.Greater(FallShot.For(id).distance, 0f, id);
            // across below: the skis (root) end up nearer the camera (downhill, -z) than across above
            Assert.Less(FallShot.For(FallRules.AcrossBelow).offset.z, FallShot.For(FallRules.AcrossAbove).offset.z);
            Assert.Greater(FallShot.For(FallRules.Crossed).pose.feetCross, 10f);
            // ski-on tiles: skis off the feet and a loose ski lying in the shot
            var first = FallShot.For(FallRules.FirstAcross);
            Assert.IsTrue(first.offL && first.offR && first.loose, "first ski: both off, one loose");
            var loose = FallShot.For(FallRules.LooseAbove);
            Assert.IsTrue(loose.offL && !loose.offR && loose.loose, "loose ski: left off, right on");
        }

        [Test]
        public void SkiPlaces_RightAnswersMatchTheFeet()
        {
            // the right answers put the loose ski where the step-in foot goes: under the downhill (right) foot first, then above
            Assert.AreEqual(FallSkiPlace.OnFoot(true).offset, FallSkiPlace.For(FallRules.FirstAcross).offset);
            Assert.AreEqual(FallSkiPlace.OnFoot(false).offset, FallSkiPlace.For(FallRules.LooseAbove).offset);
            Assert.Greater(FallSkiPlace.OnFoot(true).offset.x, 0f, "right = downhill when standing across");
            Assert.Less(FallSkiPlace.OnFoot(false).offset.x, 0f, "left = uphill (above you)");
            Assert.Greater(FallSkiPlace.For(FallRules.LooseBelow).offset.x, FallSkiPlace.OnFoot(true).offset.x, "below = further downhill");
            Assert.AreEqual(0f, FallSkiPlace.For(FallRules.FirstAcross).yaw, "across the hill, like the kid's skis");
            Assert.AreEqual(90f, Mathf.Abs(FallSkiPlace.For(FallRules.LooseDownhill).yaw));
            // the boot waits out of the way of its ski, and a step-in ends with that foot back in place
            Assert.Greater(FallSkiPoses.BootAside.magnitude, 0.15f);
            var keys = FallSkiPoses.StepIn(false, FallSkiPoses.StandOneSki);
            Assert.Greater(keys[0].pose.footL.y, 0.1f, "the boot lifts");
            Assert.AreEqual(Vector3.zero, keys[keys.Length - 1].pose.footL, "heel down = in place");
            Assert.AreEqual(Vector3.zero, keys[keys.Length - 1].pose.footR);
            Assert.AreEqual(FallSkiPoses.StandBoots.footR, FallSkiPoses.StepIn(false, FallSkiPoses.StandBoots)[0].pose.footR, "the other foot stays put");
            var knock = FallSkiPoses.KnockBoot(true, FallSkiPoses.StandBoots);
            Assert.Greater(knock[0].pose.footR.y, 0.05f, "the boot lifts to knock");
            Assert.AreEqual(FallSkiPoses.StandBoots.footR, knock[knock.Length - 1].pose.footR, "and ends where it waited");
            Assert.Greater(FallSkiPoses.BootSpot(true).x, FallSkiPlace.OnFoot(true).offset.x, "the free right boot waits off its ski spot");
        }

        [Test]
        public void Stars_FollowStarRules_PerTierStepCount()
        {
            Assert.AreEqual(3, FallRules.Stars(7, AgeTier.Little));
            Assert.AreEqual(3, FallRules.Stars(9, AgeTier.Big));
            Assert.AreEqual(2, FallRules.Stars(6, AgeTier.Little));
            Assert.AreEqual(2, FallRules.Stars(2, AgeTier.Big));   // lenient: ≥ 15% first try = 2 stars
            Assert.AreEqual(1, FallRules.Stars(0, AgeTier.Little));
        }

        [Test]
        public void Slope_StandAndSurface_MatchNormal()
        {
            Assert.AreEqual(0f, SlopeGeo.Height(0), 1e-5f);
            Assert.Greater(SlopeGeo.Height(10), 0f, "uphill is +Z");
            Assert.Less(Vector3.Angle(SlopeGeo.Stand(123f) * Vector3.up, SlopeGeo.Normal), 0.01f);
            Assert.Less(Vector3.Angle(SlopeGeo.SurfaceRotation * Vector3.back, SlopeGeo.Normal), 0.01f, "quad faces up the normal");
            Assert.AreEqual(0f, Vector3.Dot(SlopeGeo.Downhill, SlopeGeo.Normal), 1e-5f);
            // across: the skier's left is uphill
            Vector3 left = SlopeGeo.Stand(SlopeGeo.AcrossYaw) * Vector3.left;
            Assert.Greater(left.z, 0.9f);
        }

        [Test]
        public void SitPivot_IsOnTheLeft_SoSkisEndBelow()
        {
            Assert.Less(FallPoses.SitPivot.x, 0f, "hips go to the skier's left");
            // after swinging around the hips to face across, the skis (root) are downhill of the hips
            Vector3 pivot = SlopeGeo.Stand(SlopeGeo.DownhillYaw) * FallPoses.SitPivot;
            Vector3 root = pivot - SlopeGeo.Stand(SlopeGeo.AcrossYaw) * FallPoses.SitPivot;
            Assert.Less(root.z, pivot.z);
        }

        [Test]
        public void Poses_NeverLeanForwardWhenFalling()
        {
            foreach (var p in new[] { FallPoses.Tip, FallPoses.Sit })
            {
                Assert.LessOrEqual(p.hipsTilt.x, 0f, "fall leans back, never forward");
                Assert.Greater(p.hipsTilt.z, 0f, "fall leans to the left side");
                Assert.LessOrEqual(p.hips.z, 0f);
            }
            var mid = SkierPose.Lerp(FallPoses.Ski, FallPoses.Sit, 0.5f);
            Assert.AreEqual(FallPoses.Sit.handL, mid.handL, "a hand starts reaching from its target, not from zero");
            Assert.AreEqual(0.5f, mid.handLWeight, 1e-5f);
        }

        [Test]
        public void Sounds_AllLoadAsClips()
        {
            var missing = new List<string>();
            foreach (var path in FallSounds.All)
                if (UnityEditor.AssetDatabase.LoadAssetAtPath<AudioClip>(path) == null) missing.Add(path);
            Assert.IsEmpty(missing, "not imported / missing: " + string.Join(", ", missing));
        }

        [Test]
        public void PoseTimeline_OneMotion_PassesThroughKeys()
        {
            var poses = new List<SkierPose> { FallPoses.Ski, FallPoses.Tip, FallPoses.Sit };
            var ends = new List<float> { 0.4f, 1f };
            Assert.AreEqual(FallPoses.Ski.hips, SkierPoseRig.Sample(poses, ends, 0f).hips);
            Assert.AreEqual(FallPoses.Tip.hips, SkierPoseRig.Sample(poses, ends, 0.4f).hips);
            Assert.AreEqual(FallPoses.Sit.hips, SkierPoseRig.Sample(poses, ends, 1f).hips);
            // continuous across the key: no jump just before / after it
            var a = SkierPoseRig.Sample(poses, ends, 0.399f).hips;
            var b = SkierPoseRig.Sample(poses, ends, 0.401f).hips;
            Assert.Less(Vector3.Distance(a, b), 0.01f);
        }

        [Test]
        public void TwoBoneIK_ReachesTarget_AndBendsTowardHint()
        {
            var a = new GameObject("a").transform;
            var b = new GameObject("b").transform; b.SetParent(a, false); b.localPosition = Vector3.up * 0.5f;
            var c = new GameObject("c").transform; c.SetParent(b, false); c.localPosition = Vector3.up * 0.5f;
            b.localRotation = Quaternion.Euler(10, 0, 0);   // slight bend, like a bind pose
            try
            {
                var target = new Vector3(0, 0.4f, 0.4f);
                var hint = new Vector3(0, 0.6f, 0f);
                TwoBoneIK.Solve(a, b, c, target, hint);
                Assert.Less(Vector3.Distance(c.position, target), 0.001f);
                Vector3 line = target.normalized;
                Vector3 off = b.position - line * Vector3.Dot(b.position, line);
                Assert.Greater(Vector3.Dot(off, hint - line * Vector3.Dot(hint, line)), 0f, "mid joint on the hint side");

                TwoBoneIK.Solve(a, b, c, new Vector3(0, 3f, 0), hint);   // out of reach: straight toward it
                Assert.AreEqual(1f, c.position.y, 0.01f);
            }
            finally { Object.DestroyImmediate(a.gameObject); }
        }

        [Test]
        public void KeysExistWithEnglish()
        {
            var r = LocCsv.Parse(System.IO.File.ReadAllText(LocTableBuilder.CsvPath));
            var keys = new List<string>
            {
                "falling.title", "falling.tip.1", "falling.tip.2", "falling.tip.3", "falling.hint", "falling.hint.little",
                "falling.coach.intro", "falling.coach.wobble", "falling.coach.ski_off", "falling.coach.feet_below", "falling.coach.finale", "falling.remember.all_good",
                "falling.result.1", "falling.result.2", "falling.result.3", "ui.start", "ui.try_again", "ui.map", "ui.remember",
            };
            foreach (var s in FallRules.Steps)
            {
                if (FallRules.UsesTiles(s, AgeTier.Big)) keys.Add(FallRules.QuestionKey(s));
                if (!FallRules.UsesTiles(s, AgeTier.Little) || !FallRules.UsesTiles(s, AgeTier.Big))
                {
                    keys.Add(FallRules.PromptKey(s, AgeTier.Little));
                    keys.Add(FallRules.PromptKey(s, AgeTier.Big));
                }
                keys.Add(FallRules.GoodKey(s));
            }
            foreach (var id in FallRules.AllIds) { keys.Add(FallRules.WrongKey(id)); keys.Add(FallRules.OptionKey(id)); }
            var missing = new List<string>();
            foreach (var k in keys)
            {
                var e = r.entries.Find(x => x.key == k);
                if (e == null || string.IsNullOrWhiteSpace(e.en)) missing.Add(k);
            }
            Assert.IsEmpty(missing, string.Join(", ", missing));
            Assert.IsTrue(LessonCatalog.Spots[1].Playable, "falling spot opens");
            CollectionAssert.Contains(SceneFlow.BuildOrder, SceneFlow.Falling);
        }
    }
}
