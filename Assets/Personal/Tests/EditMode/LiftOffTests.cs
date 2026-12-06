using System.Collections.Generic;
using NUnit.Framework;
using SkiSafe.EditorTools;
using UnityEngine;

namespace SkiSafe.Tests
{
    /// <summary>Lesson 4: steps, the run (answers, freeze result, stars), bar / stand judging, the top-station layout, poses, sounds, string keys.</summary>
    public class LiftOffTests
    {
        [Test]
        public void Steps_AndOptions()
        {
            foreach (var tier in new[] { AgeTier.Little, AgeTier.Big })
            {
                CollectionAssert.AreEqual(new[] { LiftOffStep.Bar, LiftOffStep.Stand, LiftOffStep.Clear }, LiftOffRules.Steps(tier));
                foreach (var s in LiftOffRules.Steps(tier))
                {
                    CollectionAssert.DoesNotContain(LiftOffRules.Decoys(s, tier), LiftOffRules.Right(s));
                }
            }
            Assert.AreEqual(3, LiftOffRules.Decoys(LiftOffStep.Clear, AgeTier.Big).Length, "Big: 4 options");
            CollectionAssert.AreEqual(new[] { LiftOffRules.StopBottom }, LiftOffRules.Decoys(LiftOffStep.Clear, AgeTier.Little));
            Assert.AreEqual(LiftOffRules.MoveClear, LiftOffRules.ClearOptions[0]);
            Assert.AreEqual(AgeTierRules.ChoiceCount(AgeTier.Big), LiftOffRules.ClearOptions.Length);
        }

        [Test]
        public void ClearPlaces_AreDistinctPlaces()
        {
            // "where now?" is tapped in the world: each option is its own place, well apart (no look-alike decoys)
            var ids = LiftOffRules.ClearOptions;
            for (int i = 0; i < ids.Length; i++)
                for (int j = i + 1; j < ids.Length; j++)
                    Assert.Greater(UnityEngine.Vector3.Distance(LiftOffLesson.ClearOptionSpot(ids[i]), LiftOffLesson.ClearOptionSpot(ids[j])), 1.5f, ids[i] + " vs " + ids[j]);
            var ramp = LiftOffLesson.ClearOptionSpot(LiftOffRules.WaitRamp);
            Assert.That(ramp.z, Is.InRange(LiftTopGeo.RampBottomZ, LiftTopGeo.RampTopZ), "wait-on-the-ramp spot is on the ramp");
            Assert.AreEqual(LiftTopGeo.GroundY(ramp.z), ramp.y, 1e-4f);
            Assert.AreEqual(LiftTopGeo.ClearSpot, LiftOffLesson.ClearOptionSpot(LiftOffRules.MoveClear));
        }

        [Test]
        public void Judge_BarAfterSign_StandOnTouch()
        {
            Assert.AreEqual(LiftOffRules.BarEarly, LiftOffRules.JudgeBar(5f), "well before the sign");
            Assert.AreEqual(LiftOffRules.BarEarly, LiftOffRules.JudgeBar(LiftOffRules.BarWindow + 0.01f));
            Assert.AreEqual(LiftOffRules.BarUp, LiftOffRules.JudgeBar(LiftOffRules.BarWindow));
            Assert.AreEqual(LiftOffRules.BarUp, LiftOffRules.JudgeBar(-1.5f), "past the sign (the chair waits there)");
            Assert.AreEqual(LiftOffRules.StandEarly, LiftOffRules.JudgeStand(2f), "skis still in the air");
            Assert.AreEqual(LiftOffRules.Stand, LiftOffRules.JudgeStand(0f));
            Assert.AreEqual(LiftOffRules.Stand, LiftOffRules.JudgeStand(LiftTopGeo.UnloadZ - LiftTopGeo.TouchZ), "at the unload point");
        }

        [Test]
        public void Run_Little_Clean_ThreeStars()
        {
            var r = new LiftOffRun(AgeTier.Little);
            foreach (var s in LiftOffRules.Steps(AgeTier.Little))
            {
                Assert.AreEqual(s, r.Step);
                Assert.AreEqual(ChoiceResult.Right, r.Answer(LiftOffRules.Right(s)));
                Assert.AreEqual(ChoiceResult.Ignored, r.Answer(LiftOffRules.Right(s)), "solved: waits for Advance");
                r.Advance();
            }
            Assert.IsTrue(r.Done);
            Assert.AreEqual(3, r.Stars);
            Assert.AreEqual(ChoiceResult.Ignored, r.Answer(LiftOffRules.Stand));
        }

        [Test]
        public void Run_Big_EarlyAnswersAndFreeze()
        {
            var r = new LiftOffRun(AgeTier.Big);
            Assert.AreEqual(ChoiceResult.Ignored, r.Answer(LiftOffRules.Stand), "no STAND on the bar step");
            Assert.AreEqual(ChoiceResult.Wrong, r.Answer(LiftOffRules.BarEarly));
            Assert.AreEqual(ChoiceResult.Right, r.Answer(LiftOffRules.BarUp));
            Assert.IsTrue(r.Advance());
            Assert.AreEqual(ChoiceResult.Right, r.Answer(LiftOffRules.Stand));
            Assert.IsTrue(r.Advance());
            var right = new ChoiceOption(LiftOffRules.MoveClear);
            var decoys = new List<ChoiceOption>();
            foreach (var d in LiftOffRules.Decoys(LiftOffStep.Clear, AgeTier.Big)) decoys.Add(new ChoiceOption(d));
            var round = new ChoiceRound(right, decoys, AgeTier.Big, new System.Random(3));
            Assert.AreEqual(4, round.Options.Count);
            round.Pick(LiftOffRules.StopBottom);
            round.Pick(LiftOffRules.MoveClear);
            r.Record(round);
            Assert.IsFalse(r.Advance());
            Assert.IsTrue(r.Done);
            Assert.AreEqual(1, r.FirstTryRight);
            Assert.AreEqual(2, r.Stars, "1 of 3 first try = 2 stars (lenient)");
            CollectionAssert.AreEqual(new[] { LiftOffRules.BarEarly, LiftOffRules.StopBottom }, r.WrongIds);
        }

        [Test]
        public void Stars_FollowStarRules()
        {
            Assert.AreEqual(3, LiftOffRules.Stars(3, AgeTier.Little));
            Assert.AreEqual(2, LiftOffRules.Stars(2, AgeTier.Big));
            Assert.AreEqual(2, LiftOffRules.Stars(1, AgeTier.Big));
            Assert.AreEqual(1, LiftOffRules.Stars(0, AgeTier.Little));
        }

        [Test]
        public void TopStation_ArrivingLine_ClimbsToTheDeck()
        {
            var p = LiftTopGeo.Path();
            Assert.Less(Vector3.Distance(p.Point(0), p.Point(p.Length)), 1e-3f, "loop closes");
            foreach (float z in new[] { 30f, LiftTopGeo.StartZ, LiftTopGeo.SignZ, LiftTopGeo.SignStopZ, LiftTopGeo.TouchZ, LiftTopGeo.UnloadZ, 0f, -5f })
            {
                Vector3 pt = p.Point(LiftTopGeo.SAtArrivingZ(p, z));
                Assert.AreEqual(z, pt.z, 1e-3f, "s round trip at z " + z);
                Assert.AreEqual(LiftTopGeo.DownX, pt.x, 1e-3f, "on the arriving line");
                Assert.AreEqual(180f, Mathf.Abs(p.Yaw(LiftTopGeo.SAtArrivingZ(p, z))), 0.5f, "riding −Z");
            }
            // order along the ride: start, sign, stop, touch, unload
            float S(float z) => LiftTopGeo.SAtArrivingZ(p, z);
            Assert.Less(S(LiftTopGeo.StartZ), S(LiftTopGeo.SignZ));
            Assert.Less(S(LiftTopGeo.SignZ), S(LiftTopGeo.SignStopZ));
            Assert.Less(S(LiftTopGeo.SignStopZ), S(LiftTopGeo.TouchZ));
            Assert.Less(S(LiftTopGeo.TouchZ), S(LiftTopGeo.UnloadZ));
            Assert.Less(p.Point(S(20f)).y, LiftTopGeo.CableY - 2f, "chairs arrive climbing");
            Assert.AreEqual(LiftTopGeo.CableY, p.Point(S(LiftTopGeo.UnloadZ)).y, 1e-4f, "level over the deck");
        }

        [Test]
        public void TopStation_SkisOnTheDeck_ChairsClearTheHill()
        {
            // a level chair over the deck puts the seated kid's skis on the deck surface
            float skis = LiftTopGeo.CableY + LiftTopGeo.KidRootLocal.y;
            Assert.AreEqual(LiftTopGeo.DeckY, skis, 1e-4f);
            Assert.AreEqual(LiftChairGeo.KidSeatX, LiftTopGeo.KidRootLocal.x, 1e-5f);
            var p = LiftTopGeo.Path();
            for (float z = LiftTopGeo.FlatEndZ + 0.5f; z < 140f; z += 2f)
                Assert.Greater(p.CableHeightAt(z) + LiftTopGeo.KidRootLocal.y, LiftTopGeo.HillY(z) + 0.5f, "dangling skis clear the hill at z " + z);
            // ramp surface: deck, smooth slope, yard; pitch only on the slope
            Assert.AreEqual(LiftTopGeo.DeckY, LiftTopGeo.GroundY(LiftTopGeo.UnloadZ));
            Assert.AreEqual(LiftTopGeo.YardY, LiftTopGeo.GroundY(LiftTopGeo.GlideEndZ));
            for (float z = LiftTopGeo.FlatEndZ; z > LiftTopGeo.GlideEndZ; z -= 0.1f)
                Assert.LessOrEqual(Mathf.Abs(LiftTopGeo.GroundY(z) - LiftTopGeo.GroundY(z - 0.1f)), 0.1f * Mathf.Tan(LiftTopGeo.RampPitchDeg * Mathf.Deg2Rad) + 1e-4f);
            Assert.Greater(LiftTopGeo.PitchAt(0f), 5f);
            Assert.AreEqual(0f, LiftTopGeo.PitchAt(LiftTopGeo.UnloadZ));
            // clear spot: off the ramp, on the kid's side (away from the bull wheel), out from under the arriving line
            Assert.Less(LiftTopGeo.ClearSpot.x, LiftTopGeo.DownX - LiftTopGeo.RampWidth * 0.5f);
            Assert.Less(LiftTopGeo.BottomSpot.z, LiftTopGeo.RampBottomZ, "the glide ends just off the ramp, under the line");
        }

        [Test]
        public void Poses_HandsStayOnTheirOwnSide()
        {
            Vector3 hips = new Vector3(0, -0.2f, -0.3f), bar = new Vector3(0, 0.9f, 0.4f);
            foreach (var p in new[]
                     {
                         LiftOffPoses.HoldBar(hips, 0.45f, bar), LiftOffPoses.PushBar(hips, 0.45f, bar), LiftOffPoses.BarUp(hips, 0.45f),
                         LiftOffPoses.Rising(hips, 0.45f), LiftOffPoses.Glide, LiftOffPoses.TurnRight, LiftOffPoses.Clear,
                     })
            {
                Assert.Less(p.handL.x, 0f, "left hand on the left");
                Assert.Greater(p.handR.x, 0f, "right hand on the right");
            }
            var rising = LiftOffPoses.Rising(hips, 0.45f);
            Assert.Greater(rising.hips.z, hips.z, "hips come forward off the seat");
            Assert.Greater(rising.hips.y, hips.y, "and up");
            Assert.Greater(rising.spineTilt.x, 0f, "chest leans forward to stand");
            Assert.Less(LiftOffPoses.TurnRight.hipsTilt.z, 0f, "leans right into the turn");
        }

        [Test]
        public void Sounds_AllLoadAsClips()
        {
            var missing = new List<string>();
            foreach (var path in LiftOffSounds.All)
                if (UnityEditor.AssetDatabase.LoadAssetAtPath<AudioClip>(path) == null) missing.Add(path);
            Assert.IsEmpty(missing, string.Join(", ", missing));
        }

        [Test]
        public void KeysExistWithEnglish()
        {
            var r = LocCsv.Parse(System.IO.File.ReadAllText(LocTableBuilder.CsvPath));
            var keys = new List<string>
            {
                "lift_off.title", "lift_off.tip.1.little", "lift_off.tip.1.big", "lift_off.tip.2", "lift_off.tip.3", "lift_off.hint", "lift_off.hint.little",
                "lift_off.coach.intro", "lift_off.coach.finale", LiftOffRules.BarNowKey, LiftOffRules.StandNowKey, "lift_off.remember.all_good",
                LiftOffRules.QuestionClear, "lift_off.result.1", "lift_off.result.2", "lift_off.result.3", "lift_off.sign.raise_bar", "lift_off.sign.unload",
                "lift_off.btn.stand", "lesson.lift_off.name",
            };
            foreach (var tier in new[] { AgeTier.Little, AgeTier.Big })
                foreach (var s in LiftOffRules.Steps(tier))
                {
                    keys.Add(LiftOffRules.PromptKey(s, tier));
                    keys.Add(LiftOffRules.GoodKey(s, tier));
                    keys.Add(LiftOffRules.HelpKey(s));
                }
            foreach (var id in LiftOffRules.WrongIds) keys.Add(LiftOffRules.WrongKey(id));
            foreach (var id in LiftOffRules.ClearOptions) keys.Add(LiftOffRules.OptionKey(id));
            var missing = new List<string>();
            foreach (var k in keys)
            {
                var e = r.entries.Find(x => x.key == k);
                if (e == null || string.IsNullOrWhiteSpace(e.en)) missing.Add(k);
            }
            Assert.IsEmpty(missing, string.Join(", ", missing));
            CollectionAssert.Contains(SceneFlow.BuildOrder, SceneFlow.LiftOff);
        }
    }
}
