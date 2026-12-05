using System.Collections.Generic;
using NUnit.Framework;
using SkiSafe.EditorTools;
using UnityEngine;

namespace SkiSafe.Tests
{
    /// <summary>Lesson 2: step rules per tier, the run state (taps, freeze result, stars), slope maths, pose lerp, two-bone IK, string keys.</summary>
    public class FallingTests
    {
        [Test]
        public void Steps_InOrder_WithRightTargets()
        {
            CollectionAssert.AreEqual(new[] { FallStep.Sit, FallStep.Skis, FallStep.PushUp, FallStep.MoveAside }, FallRules.Steps);
            Assert.AreEqual(FallRules.Side, FallRules.Right(FallStep.Sit));
            Assert.AreEqual(FallRules.AcrossBelow, FallRules.Right(FallStep.Skis));
            Assert.AreEqual(FallRules.Hands, FallRules.Right(FallStep.PushUp));
            Assert.AreEqual(FallRules.TrailSide, FallRules.Right(FallStep.MoveAside));
        }

        [Test]
        public void Tiers_LittleGuided_BigFreezeAndDecoys()
        {
            foreach (var s in FallRules.Steps)
            {
                Assert.AreEqual(s == FallStep.Skis, FallRules.UsesFreeze(s, AgeTier.Big));
                Assert.IsFalse(FallRules.UsesFreeze(s, AgeTier.Little));
                Assert.IsFalse(FallRules.CueAtStart(s, AgeTier.Big));
                Assert.AreEqual(s != FallStep.Skis, FallRules.CueAtStart(s, AgeTier.Little));
                CollectionAssert.DoesNotContain(FallRules.Decoys(s, AgeTier.Little), FallRules.Right(s));
                CollectionAssert.DoesNotContain(FallRules.Decoys(s, AgeTier.Big), FallRules.Right(s));
            }
            CollectionAssert.AreEqual(new[] { FallRules.AcrossAbove }, FallRules.Decoys(FallStep.Skis, AgeTier.Little));
            Assert.AreEqual(3, FallRules.Decoys(FallStep.Skis, AgeTier.Big).Length, "Big skis: 4 options");
            Assert.IsEmpty(FallRules.Decoys(FallStep.Sit, AgeTier.Little));
            CollectionAssert.Contains(FallRules.Decoys(FallStep.Sit, AgeTier.Big), FallRules.Forward);
        }

        [Test]
        public void Run_Clean_ThreeStars()
        {
            var r = new FallRun(AgeTier.Little);
            foreach (var s in FallRules.Steps)
            {
                Assert.AreEqual(s, r.Step);
                Assert.AreEqual(ChoiceResult.Right, r.Tap(FallRules.Right(s)));
                Assert.AreEqual(ChoiceResult.Ignored, r.Tap(FallRules.Right(s)), "solved: waits for Advance");
                r.Advance();
            }
            Assert.IsTrue(r.Done);
            Assert.AreEqual(3, r.Stars);
            Assert.AreEqual(ChoiceResult.Ignored, r.Tap(FallRules.Side));
        }

        [Test]
        public void Run_WrongTaps_CountOncePerStep()
        {
            var r = new FallRun(AgeTier.Big);
            Assert.AreEqual(ChoiceResult.Wrong, r.Tap(FallRules.Forward));
            Assert.AreEqual(ChoiceResult.Ignored, r.Tap(FallRules.TrailMiddle), "not shown on this step");
            Assert.AreEqual(ChoiceResult.Ignored, r.Tap("nonsense"));
            Assert.AreEqual(ChoiceResult.Right, r.Tap(FallRules.Side));
            Assert.IsTrue(r.Advance());
            Assert.AreEqual(0, r.WrongThisStep);
            Assert.AreEqual(FallStep.Skis, r.Step);
            Assert.IsFalse(r.Advance(), "can't advance an unsolved step");
            Assert.AreEqual(1, r.Index);
            CollectionAssert.AreEqual(new[] { FallRules.Forward }, r.WrongIds);
        }

        [Test]
        public void Run_FreezeRound_RecordedAsStep()
        {
            var r = new FallRun(AgeTier.Big);
            r.Tap(FallRules.Side); r.Advance();
            var right = new ChoiceOption(FallRules.AcrossBelow);
            var decoys = new List<ChoiceOption>();
            foreach (var d in FallRules.Decoys(FallStep.Skis, AgeTier.Big)) decoys.Add(new ChoiceOption(d));
            var round = new ChoiceRound(right, decoys, AgeTier.Big, new System.Random(1));
            Assert.AreEqual(4, round.Options.Count);
            r.Record(round);
            Assert.IsFalse(r.Solved, "unfinished round ignored");
            round.Pick(FallRules.Downhill);
            round.Pick(FallRules.AcrossBelow);
            r.Record(round);
            Assert.IsTrue(r.Solved);
            Assert.IsTrue(r.Advance());
            r.Tap(FallRules.Hands); r.Advance();
            r.Tap(FallRules.TrailSide); r.Advance();
            Assert.IsTrue(r.Done);
            Assert.AreEqual(3, r.FirstTryRight);
            Assert.AreEqual(2, r.Stars, "3 of 4 first try = 2 stars");
            CollectionAssert.AreEqual(new[] { FallRules.Downhill }, r.WrongIds);
        }

        [Test]
        public void Stars_FollowStarRules()
        {
            Assert.AreEqual(3, FallRules.Stars(4));
            Assert.AreEqual(2, FallRules.Stars(2));
            Assert.AreEqual(2, FallRules.Stars(1));   // lenient: only nothing right is 1 star
            Assert.AreEqual(1, FallRules.Stars(0));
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
                "falling.coach.intro", "falling.coach.wobble", "falling.coach.finale", "falling.remember.all_good",
                FallRules.QuestionSkis, "falling.result.1", "falling.result.2", "falling.result.3", "ui.start", "ui.try_again", "ui.map", "ui.remember",
            };
            foreach (var s in FallRules.Steps)
            {
                keys.Add(FallRules.PromptKey(s, AgeTier.Little));
                keys.Add(FallRules.PromptKey(s, AgeTier.Big));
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
