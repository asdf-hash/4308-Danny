using System.Collections.Generic;
using NUnit.Framework;
using SkiSafe.EditorTools;
using UnityEngine;

namespace SkiSafe.Tests
{
    /// <summary>Lesson 3: steps per tier, the run (answers, freeze result, stars), sit / bar judging, the cable path, chair approach, chair geometry, string keys.</summary>
    public class LiftOnTests
    {
        [Test]
        public void Steps_PerTier()
        {
            CollectionAssert.AreEqual(new[] { LiftStep.Poles, LiftStep.Line, LiftStep.LookBack, LiftStep.Sit, LiftStep.Bar }, LiftRules.Steps(AgeTier.Little));
            CollectionAssert.AreEqual(new[] { LiftStep.Poles, LiftStep.Line, LiftStep.LookBack, LiftStep.Sit, LiftStep.Warn, LiftStep.Bar }, LiftRules.Steps(AgeTier.Big));
            Assert.AreEqual(5, (int)LiftStep.Line, "enum values never shift");
            Assert.AreEqual(0, (int)LiftStep.Poles);
            Assert.AreEqual(LiftRules.ToLine, LiftRules.Right(LiftStep.Line, AgeTier.Little));
            Assert.AreEqual(LiftRules.ToLine, LiftRules.Right(LiftStep.Line, AgeTier.Big));
            Assert.AreEqual("line", LiftRules.Id(LiftStep.Line));
            Assert.IsTrue(LiftRules.CueAtStart(LiftStep.Line, AgeTier.Little));
            Assert.AreEqual("lift_on.step.line.big", LiftRules.PromptKey(LiftStep.Line, AgeTier.Big));
            Assert.AreEqual("lift_on.good.line.little", LiftRules.GoodKey(LiftStep.Line, AgeTier.Little));
            Assert.AreEqual(LiftRules.GivePoles, LiftRules.Right(LiftStep.Poles, AgeTier.Little));
            Assert.AreEqual(LiftRules.OneHand, LiftRules.Right(LiftStep.Poles, AgeTier.Big));
            foreach (var tier in new[] { AgeTier.Little, AgeTier.Big })
                foreach (var s in LiftRules.Steps(tier))
                {
                    CollectionAssert.DoesNotContain(LiftRules.Decoys(s, tier), LiftRules.Right(s, tier));
                    Assert.AreEqual((s == LiftStep.Poles || s == LiftStep.Warn) && tier == AgeTier.Big, LiftRules.UsesFreeze(s, tier));
                    Assert.AreEqual(tier == AgeTier.Little && s != LiftStep.Sit, LiftRules.CueAtStart(s, tier));
                }
            Assert.AreEqual(3, LiftRules.Decoys(LiftStep.Poles, AgeTier.Big).Length, "Big poles: 4 options");
            CollectionAssert.AreEqual(new[] { LiftRules.LineEarly }, LiftRules.Decoys(LiftStep.Line, AgeTier.Big), "Big: tapping the red line too early");
            Assert.IsEmpty(LiftRules.Decoys(LiftStep.Line, AgeTier.Little), "Little: early taps are ignored, not wrong");
            CollectionAssert.Contains(LiftRules.WrongIds, LiftRules.LineEarly);
            Assert.IsEmpty(LiftRules.Decoys(LiftStep.Poles, AgeTier.Little));
        }

        [Test]
        public void Judge_SitWindow_AndBarAfterWarning()
        {
            foreach (var tier in new[] { AgeTier.Little, AgeTier.Big })
            {
                float w = LiftRules.SitWindow(tier);
                Assert.AreEqual(LiftRules.SitEarly, LiftRules.JudgeSit(5f, tier));
                Assert.AreEqual(LiftRules.SitEarly, LiftRules.JudgeSit(w + 0.01f, tier));
                Assert.AreEqual(LiftRules.Sit, LiftRules.JudgeSit(w, tier));
                Assert.AreEqual(LiftRules.Sit, LiftRules.JudgeSit(0f, tier));
                // the window opens before the operator would brake, with time to tap at cruise (1.1 m/s)
                Assert.Greater((w - LiftRules.SitBrakeAt) / 1.1f, 1f, tier + ": over a second to tap SIT before the lift would stop");
            }
            Assert.Greater(LiftRules.SitWindow(AgeTier.Little), LiftRules.SitWindow(AgeTier.Big), "Little gets the longer window");
            CollectionAssert.Contains(LiftRules.WrongIds, LiftRules.SitLate);
            var late = new LiftRun(AgeTier.Big);
            while (late.Step != LiftStep.Sit) { late.Answer(late.Right); late.Advance(); }
            Assert.AreEqual(ChoiceResult.Wrong, late.Answer(LiftRules.SitLate), "missing the moving chair counts as a wrong try");
            Assert.AreEqual(LiftRules.BarEarly, LiftRules.JudgeBar(LiftStep.Warn));
            Assert.AreEqual(LiftRules.Bar, LiftRules.JudgeBar(LiftStep.Bar));
        }

        [Test]
        public void Judge_Line_WaitsForTheChairInFront()
        {
            Assert.AreEqual(LiftRules.LineEarly, LiftRules.JudgeLine(false));
            Assert.AreEqual(LiftRules.ToLine, LiftRules.JudgeLine(true));
            Assert.IsFalse(LiftRules.ChairPassed(-4f), "still coming");
            Assert.IsFalse(LiftRules.ChairPassed(0f), "over the load point");
            Assert.IsFalse(LiftRules.ChairPassed(LiftRules.PassClear - 0.01f));
            Assert.IsTrue(LiftRules.ChairPassed(LiftRules.PassClear));
            Assert.AreEqual(LiftRules.ToLine, LiftRules.JudgeLine(LiftRules.ChairPassed(3f)));
            Assert.AreEqual("lift_on.wrong.line_early", LiftRules.WrongKey(LiftRules.LineEarly));
            Assert.AreEqual("lift_on.coach.wait_pass", LiftRules.WaitPassKey);
            // Little: a line tap the step doesn't offer (no decoy) is ignored
            var little = new LiftRun(AgeTier.Little);
            little.Answer(LiftRules.GivePoles); little.Advance();
            Assert.AreEqual(LiftStep.Line, little.Step);
            Assert.AreEqual(ChoiceResult.Ignored, little.Answer(LiftRules.LineEarly));
            Assert.AreEqual(0, little.WrongThisStep);
        }

        [Test]
        public void Run_Little_Clean_ThreeStars()
        {
            var r = new LiftRun(AgeTier.Little);
            foreach (var s in LiftRules.Steps(AgeTier.Little))
            {
                Assert.AreEqual(s, r.Step);
                Assert.AreEqual(ChoiceResult.Right, r.Answer(LiftRules.Right(s, AgeTier.Little)));
                Assert.AreEqual(ChoiceResult.Ignored, r.Answer(LiftRules.Right(s, AgeTier.Little)), "solved: waits for Advance");
                r.Advance();
            }
            Assert.IsTrue(r.Done);
            Assert.AreEqual(3, r.Stars);
            Assert.AreEqual(ChoiceResult.Ignored, r.Answer(LiftRules.Sit));
        }

        [Test]
        public void Run_Big_FreezeAndEarlyAnswers()
        {
            var r = new LiftRun(AgeTier.Big);
            Assert.AreEqual(LiftStep.Poles, r.Step);
            var right = new ChoiceOption(LiftRules.OneHand);
            var decoys = new List<ChoiceOption>();
            foreach (var d in LiftRules.Decoys(LiftStep.Poles, AgeTier.Big)) decoys.Add(new ChoiceOption(d));
            var round = new ChoiceRound(right, decoys, AgeTier.Big, new System.Random(2));
            round.Pick(LiftRules.StrapsOn);
            round.Pick(LiftRules.OneHand);
            r.Record(round);
            Assert.IsTrue(r.Advance());
            Assert.AreEqual(LiftStep.Line, r.Step);
            Assert.AreEqual(ChoiceResult.Ignored, r.Answer(LiftRules.Look), "no look back on the line step");
            Assert.AreEqual(ChoiceResult.Wrong, r.Answer(LiftRules.JudgeLine(false)), "the chair in front hasn't passed");
            Assert.AreEqual(ChoiceResult.Right, r.Answer(LiftRules.JudgeLine(true)));
            Assert.IsTrue(r.Advance());
            Assert.AreEqual(ChoiceResult.Ignored, r.Answer(LiftRules.Sit), "no SIT on the look-back step");
            Assert.AreEqual(ChoiceResult.Right, r.Answer(LiftRules.Look)); r.Advance();
            Assert.AreEqual(ChoiceResult.Wrong, r.Answer(LiftRules.SitEarly));
            Assert.AreEqual(ChoiceResult.Wrong, r.Answer(LiftRules.SitEarly));
            Assert.AreEqual(ChoiceResult.Right, r.Answer(LiftRules.Sit)); r.Advance();
            Assert.AreEqual(ChoiceResult.Ignored, r.Answer(LiftRules.Bar), "the bar itself is not this step's answer");
            Assert.AreEqual(ChoiceResult.Wrong, r.Answer(LiftRules.BarEarly));
            Assert.AreEqual(ChoiceResult.Right, r.Answer(LiftRules.Warn)); r.Advance();
            Assert.AreEqual(ChoiceResult.Right, r.Answer(LiftRules.Bar));
            Assert.IsFalse(r.Advance());
            Assert.IsTrue(r.Done);
            Assert.AreEqual(2, r.FirstTryRight, "look back and bar");
            Assert.AreEqual(2, r.Stars, "2 of 6 first try = 2 stars (lenient)");
            CollectionAssert.AreEqual(new[] { LiftRules.StrapsOn, LiftRules.LineEarly, LiftRules.SitEarly, LiftRules.SitEarly, LiftRules.BarEarly }, r.WrongIds);
        }

        [Test]
        public void Stars_FollowStarRules()
        {
            Assert.AreEqual(3, LiftRules.Stars(5, AgeTier.Little));
            Assert.AreEqual(3, LiftRules.Stars(6, AgeTier.Big));
            Assert.AreEqual(2, LiftRules.Stars(4, AgeTier.Little));
            Assert.AreEqual(2, LiftRules.Stars(1, AgeTier.Big));
            Assert.AreEqual(1, LiftRules.Stars(0, AgeTier.Little));
        }

        [Test]
        public void Path_Loop_IsClosedAndContinuous()
        {
            var p = new LiftPath();
            Assert.Less(Vector3.Distance(p.Point(0), p.Point(p.Length)), 1e-3f, "loop closes");
            Assert.AreEqual(p.upX, p.Point(0).x, 1e-4f);
            Assert.AreEqual(p.wheelZ, p.Point(0).z, 1e-4f);
            // even sampling: neighbouring points never jump more than the step
            const float step = 0.25f;
            for (float s = 0; s < p.Length; s += step)
                Assert.LessOrEqual(Vector3.Distance(p.Point(s), p.Point(s + step)), step + 1e-3f, "jump at s=" + s);
            // loading area: up line, flat, riding +Z; down line comes back −Z
            Assert.AreEqual(p.cableY, p.Point(p.SAtUpZ(0f)).y, 1e-4f);
            Assert.Greater(p.Tangent(p.SAtUpZ(0f)).z, 0.99f);
            Assert.AreEqual(0f, p.Yaw(p.SAtUpZ(0f)), 0.5f);
            Assert.AreEqual(180f, Mathf.Abs(p.Yaw(p.Length - p.WheelRadius * Mathf.PI - 2f)), 0.5f);
            Assert.Greater(p.CableHeightAt(50f), p.cableY + 10f, "climbs");
            // the turn around the bull wheel goes behind it
            Assert.Less(p.Point(p.Length - p.WheelRadius * Mathf.PI * 0.5f).z, p.wheelZ - p.WheelRadius + 0.01f);
        }

        [Test]
        public void Approach_EasesToAStop()
        {
            Assert.AreEqual(0f, LiftChairs.ApproachSpeed(0f, 1.1f, 0.5f));
            Assert.AreEqual(1.1f, LiftChairs.ApproachSpeed(6f, 1.1f, 0.5f), 1e-4f);
            float d = 6f, t = 0f;
            while (d > 0f && t < 30f)
            {
                float v = LiftChairs.ApproachSpeed(d, 1.1f, 0.5f);
                if (v <= 0f) break;
                d -= v / 60f;
                t += 1f / 60f;
            }
            Assert.Less(t, 12f, "arrives in time");
            Assert.GreaterOrEqual(d, -0.01f, "never overshoots the legs");
            Assert.LessOrEqual(d, 0.01f);
        }

        [Test]
        public void ChairGeo_BarClosesInFront_AndContactBehindLegs()
        {
            Vector3 open = LiftChairGeo.BarEnd(LiftChairGeo.BarUpDeg), closed = LiftChairGeo.BarEnd(LiftChairGeo.BarDownDeg);
            Assert.Greater(open.y, closed.y + 0.4f, "open bar is up high");
            Assert.Greater(open.y, LiftChairGeo.SeatTopY + 0.7f, "open crossbar above a seated kid's head");
            Assert.Greater(open.z, 0.1f, "open crossbar in front of the hanger (it swings down in front of the riders)");
            Assert.Greater(open.y, LiftChairGeo.SeatTopY + 1.5f, "open crossbar above the instructor's head");
            Assert.Greater(closed.z, LiftChairGeo.SeatFrontZ, "closed crossbar out over the knees, not through the bodies");
            Assert.Greater(closed.z, LiftChairGeo.SeatFrontZ - LiftChairGeo.SeatDepth, "closed bar is in front of the rider");
            Assert.Greater(closed.y, LiftChairGeo.SeatTopY + 0.2f, "closed bar above the lap");
            float grip = LiftChairGeo.ContactGripZ(0f);
            Assert.AreEqual(LiftChairGeo.KidLegBackZ, grip + LiftChairGeo.SeatFrontZ, 1e-5f, "seat front edge at the back of the legs");
            Vector3 hips = LiftPoses.HipsOnSeat(new Vector3(0, 0.45f, -0.4f), new Vector3(0, 0.7f, 0.02f));
            Assert.Less(hips.y, 0f); Assert.Less(hips.z, 0f);
        }

        [Test]
        public void ChairGeo_InstructorSeat_IsTheOtherSeat()
        {
            Vector3 seat = LiftChairGeo.InstructorSeatLocal(Instructor.AdultScale);
            Assert.AreEqual(LiftChairGeo.CoachSeatX, seat.x, 1e-5f, "outer left seat");
            Assert.Less(seat.x, LiftChairGeo.KidSeatX, "left of the kid");
            Assert.AreEqual(LiftChairGeo.SeatTopY, seat.y, 1e-5f, "on the seat surface");
            Assert.Greater(seat.z, LiftChairGeo.BackZ, "in front of the seat back");
            Assert.Less(seat.z, LiftChairGeo.SeatFrontZ, "behind the seat's front edge");
            Assert.Less(Mathf.Abs(seat.x) + 0.2f, LiftChairGeo.Width * 0.5f + 0.01f, "inside the chair");
        }

        [Test]
        public void ChairGeo_InstructorRoot_SkisHangUnderTheSeatFront()
        {
            float s = Instructor.AdultScale;
            Vector3 root = LiftChairGeo.InstructorRootLocal(s);
            Assert.AreEqual(LiftChairGeo.CoachSeatX, root.x, 1e-5f, "under the instructor's seat");
            float drop = LiftChairGeo.SeatTopY - root.y;
            Assert.That(drop, Is.InRange(0.25f, 0.75f), "skis hang below the seat, an adult's lower legs down");
            Assert.Greater(root.z, LiftChairGeo.SeatFrontZ, "feet under / in front of the seat's front edge");
            Assert.Less(root.z, LiftChairGeo.SeatFrontZ + 0.5f, "not stretched out in front");
            // the maths: hips HipsAboveSeat·s over the seat, level thigh, hanging shin, ankle above the root (−3.2865),
            // clamped to the kid's ski height so both riders' skis meet the top station deck together
            Assert.AreEqual(LiftChairGeo.SeatTopY - LiftTopGeo.SkiDrop, root.y, 0.002f);
            Assert.AreEqual(LiftTopGeo.KidRootLocal.y, root.y, 1e-4f, "skis level with the kid's");
            Assert.AreEqual(LiftChairGeo.SeatFrontZ + LiftChairGeo.KneePastEdge, root.z, 0.002f);
            // a bigger rider never hangs lower (the deck) and reaches further forward
            Vector3 big = LiftChairGeo.InstructorRootLocal(s * 1.2f);
            Assert.AreEqual(root.y, big.y, 1e-4f); Assert.AreEqual(big.z, root.z, 1e-4f, "knees just past the edge at any size");
        }

        [Test]
        public void ChairGeo_StandSideBySide_GapBetweenSkis()
        {
            float x = LiftChairGeo.InstructorStandX(1f);
            float kidHalf = SkiStance.DefaultHalfSpan, coachHalf = SkiStance.DefaultHalfSpan * Instructor.AdultScale;
            float gap = (LiftChairGeo.KidSeatX - kidHalf) - (x + coachHalf);
            Assert.That(gap, Is.InRange(0.5f, 0.7f), "facing ski edges 0.5–0.7 m apart");
            Assert.AreEqual(LiftChairGeo.StandGap, gap, 1e-4f);
            Assert.That(x, Is.InRange(LiftChairGeo.CoachSeatX - 0.3f, LiftChairGeo.CoachSeatX + 0.3f), "stands about under his seat");
            Assert.AreEqual(-1.093f + LiftChairGeo.KidSeatX - 0.24f, x, 0.005f);
        }

        [Test]
        public void Poses_HandsStayOnTheirOwnSide()
        {
            var bar = new Vector3(0, 0.8f, 0);
            foreach (var p in new[] { LiftPoses.Stand, LiftPoses.LookBack, LiftPoses.Ready, LiftPoses.Seated(Vector3.down * 0.2f, 0.45f), LiftPoses.HoldBar(Vector3.down * 0.2f, 0.45f, bar) })
            {
                Assert.Less(p.handL.x, 0f, "left hand on the left");
                Assert.Greater(p.handR.x, 0f, "right hand on the right");
            }
            Assert.Greater(LiftPoses.LookBack.head.y, 0f, "looks back over the right shoulder");
            var mid = SkierPose.Lerp(LiftPoses.Stand, LiftPoses.LookBack, 0.5f);
            Assert.AreEqual(LiftPoses.LookBack.head.y * 0.5f, mid.head.y, 1e-4f);
        }

        [Test]
        public void Sounds_AllLoadAsClips()
        {
            var missing = new List<string>();
            foreach (var path in LiftSounds.All)
                if (UnityEditor.AssetDatabase.LoadAssetAtPath<AudioClip>(path) == null) missing.Add(path);
            Assert.IsEmpty(missing, string.Join(", ", missing));
        }

        [Test]
        public void KeysExistWithEnglish()
        {
            var r = LocCsv.Parse(System.IO.File.ReadAllText(LocTableBuilder.CsvPath));
            var keys = new List<string>
            {
                "lift_on.title", "lift_on.tip.1.little", "lift_on.tip.1.big", "lift_on.tip.2", "lift_on.tip.3", "lift_on.hint", "lift_on.hint.little",
                "lift_on.coach.intro", "lift_on.coach.finale", LiftRules.SitNowKey, LiftRules.WaitPassKey, "lift_on.remember.all_good", LiftRules.QuestionPoles,
                "lift_on.result.1", "lift_on.result.2", "lift_on.result.3", "lift_on.sign.load", "lift_on.sign.wait",
                "lift_on.btn.warn", "lesson.lift_on.name",
            };
            foreach (var tier in new[] { AgeTier.Little, AgeTier.Big })
                foreach (var s in LiftRules.Steps(tier))
                {
                    keys.Add(LiftRules.PromptKey(s, tier));
                    keys.Add(LiftRules.GoodKey(s, tier));
                    keys.Add(LiftRules.HelpKey(s));
                }
            foreach (var id in LiftRules.WrongIds) keys.Add(LiftRules.WrongKey(id));
            foreach (var id in LiftRules.PoleOptions) keys.Add(LiftRules.OptionKey(id));
            foreach (var id in LiftRules.WarnOptions) keys.Add(LiftRules.OptionKey(id));
            keys.Add(LiftRules.QuestionWarn);
            var missing = new List<string>();
            foreach (var k in keys)
            {
                var e = r.entries.Find(x => x.key == k);
                if (e == null || string.IsNullOrWhiteSpace(e.en)) missing.Add(k);
            }
            Assert.IsEmpty(missing, string.Join(", ", missing));
            CollectionAssert.Contains(SceneFlow.BuildOrder, SceneFlow.Lift);
        }

        [Test]
        public void WarnBubble_TailPointsFromTheBubbleToTheHead()
        {
            Vector3 right = Vector3.right, up = Vector3.up;
            // head left of the bubble in the picture: the tail goes left (and the dots lie on the way to the head)
            var d = LiftWarnBubble.TailDirection(new Vector3(0.5f, 0.2f, 0), Vector3.zero, right, up);
            Assert.Less(d.x, -0.9f);
            Assert.Less(d.y, 0f);
            // head right of and below the bubble: right and down
            d = LiftWarnBubble.TailDirection(new Vector3(-0.5f, 0.2f, 0), Vector3.zero, right, up);
            Assert.Greater(d.x, 0.9f);
            Assert.AreEqual(1f, d.magnitude, 1e-4f);
            // the oval's edge along the axes
            Assert.AreEqual(LiftWarnBubble.Half.x, LiftWarnBubble.EdgeDistance(Vector2.right), 1e-4f);
            Assert.AreEqual(LiftWarnBubble.Half.y, LiftWarnBubble.EdgeDistance(Vector2.up), 1e-4f);
        }

        [Test]
        public void FirstTower_StopPoint_OnTheClimb()
        {
            var path = new LiftPath();
            Assert.AreEqual(5f, path.SAtZ(-4f), 1e-3f, "flat loading area: s = z - wheelZ");
            foreach (float z in new[] { 4f, 8f, LiftChairGeo.FirstTowerZ, 30f })
                Assert.AreEqual(z, path.Point(path.SAtZ(z)).z, 1e-3f, "SAtZ is the inverse of Point.z on the up line, z " + z);
            float stop = LiftChairGeo.FirstTowerZ - LiftChairGeo.TowerStopGap;
            Assert.Greater(stop, path.flatEndZ, "the stop point is on the climb, short of the tower");
            // the slowdown from cruise (1.1 m/s) at the gentle deceleration starts well before the stop and never overshoots
            const float cruise = 1.1f, decel = 0.12f;
            Assert.AreEqual(cruise, LiftChairs.ApproachSpeed(10f, cruise, decel), 1e-4f, "far away: cruise");
            Assert.Less(LiftChairs.ApproachSpeed(2f, cruise, decel), cruise, "slowing 2 m out");
            Assert.AreEqual(0f, LiftChairs.ApproachSpeed(0f, cruise, decel));
            float brake = cruise * cruise / (2f * decel);
            Assert.Greater(brake, 4f, "a long, gradual slowdown (m)");
            Assert.Less(brake, 7f);
        }
    }
}
