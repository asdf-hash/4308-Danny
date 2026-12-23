using System.Collections;
using UnityEngine;

namespace SkiSafe
{
    /// <summary>
    /// Lesson 2's "a ski came off" part: in the fall the uphill (left) ski pops off (Big: both), hidden on the kid
    /// (<see cref="SkiSet"/>) and replaced by a placeholder loose ski that slides down the hill a little. After the
    /// push-up the kid stands on the downhill ski (Big: in boots); a right tile answer moves the loose ski to its
    /// place (across the hill, under the downhill foot first / above you); the step-in step glows that ski, and the
    /// tap plays lift, toe in, heel down, the binding click, and the ski is back on the foot.
    /// </summary>
    public partial class FallingLesson
    {
        const float PopSeconds = 0.7f;
        const float PlaceSeconds = 0.9f;

        SkiSet skiSet;
        FallTarget looseL, looseR;

        FallTarget Loose(bool right) => right ? looseR : looseL;

        void ResetSkis()
        {
            skiSet?.Show(true, true);
            if (looseL != null) Destroy(looseL.gameObject);
            if (looseR != null) Destroy(looseR.gameObject);
            looseL = looseR = null;
        }

        /// <summary>End of the fall: the loose ski(s) come off the feet and slide a little way down the hill.</summary>
        IEnumerator PopSkisOff()
        {
            bool right = FallRules.LosesRightSki(Tier);
            looseL = MakeLoose(false);
            if (right) looseR = MakeLoose(true);
            skiSet?.Show(false, !right);
            Log.Info("lesson." + LessonId, "ski off: " + (right ? "both" : "left"));
            var moveL = StartCoroutine(MoveLoose(looseL, FallSkiPlace.AfterFall(false), PopSeconds, 0.18f));
            if (right) yield return MoveLoose(looseR, FallSkiPlace.AfterFall(true), PopSeconds, 0.18f);
            yield return moveL;
        }

        FallTarget MakeLoose(bool right)
        {
            var t = FallTarget.Ski(right ? "R" : "L", c => FlatMat(c, 0.3f));
            FallSkiPlace.OnFoot(right).World(kid, out var p, out var r);
            t.transform.SetPositionAndRotation(p, r);
            return t;
        }

        /// <summary>Moves a loose ski to a place around the kid (eased, a small hop on the way).</summary>
        IEnumerator MoveLoose(FallTarget ski, FallSkiPlace place, float seconds, float hop)
        {
            if (ski == null) yield break;
            Vector3 a = ski.transform.position;
            Quaternion ra = ski.transform.rotation;
            for (float t = 0; t < 1f; t += Time.unscaledDeltaTime / seconds)
            {
                place.World(kid, out var b, out var rb);   // the kid may move meanwhile (the swing)
                float e = Mathf.SmoothStep(0, 1, t);
                ski.transform.SetPositionAndRotation(Vector3.Lerp(a, b, e) + Vector3.up * Mathf.Sin(e * Mathf.PI) * hop, Quaternion.Slerp(ra, rb, e));
                yield return null;
            }
            place.World(kid, out var end, out var rend);
            ski.transform.SetPositionAndRotation(end, rend);
        }

        /// <summary>The right tile for a ski-on step: the loose ski goes to its foot's place.</summary>
        IEnumerator PlaceLoose(bool right)
        {
            Sfx(snowStepClip, 0.3f, 1.2f);
            yield return MoveLoose(Loose(right), FallSkiPlace.OnFoot(right), PlaceSeconds, 0.12f);
        }

        /// <summary>Step-in tap: lift the boot, toe in, heel down, click, the ski is back on the foot.</summary>
        IEnumerator StepIntoSki(bool right)
        {
            var before = right ? FallSkiPoses.StandBoots : FallSkiPoses.StandOneSki;
            yield return PlayPose(FallSkiPoses.StepIn(right, before));
            Sfx(skisClickClip, 0.5f, 1.15f);   // binding click (reuses the CC0 binding-strap clip)
            if (Loose(right) != null) { Glow.Off(Loose(right).transform); Destroy(Loose(right).gameObject); }
            if (right) looseR = null; else looseL = null;
            skiSet?.Show(!right || skiSet.LeftOn, right || skiSet.RightOn);
        }

        /// <summary>A step-in step's world target is the loose ski itself (glowing, the instructor points at it).</summary>
        FallTarget StepInTarget(string id)
        {
            bool right = id == FallRules.StepInFirst;
            var t = Loose(right);
            if (t != null) t.Id = id;
            return t;
        }

        /// <summary>Clear-the-boot tap: the free boot knocks twice on the snow (two little crunches).</summary>
        IEnumerator KnockBoot(bool right)
        {
            var before = right ? FallSkiPoses.StandBoots : FallSkiPoses.StandOneSki;
            bool done = false;
            pose?.Play(FallSkiPoses.KnockBoot(right, before), () => done = true);
            yield return new WaitForSecondsRealtime(0.25f);
            Sfx(snowStepClip, 0.3f, 1.3f);
            yield return new WaitForSecondsRealtime(0.37f);
            Sfx(snowStepClip, 0.3f, 1.4f);
            while (pose != null && !done) yield return null;
        }

        /// <summary>The clear-the-boot step's world target: a small glowing ring round the free boot.</summary>
        FallTarget BootRing(string id)
        {
            bool right = id == FallRules.ClearFirst;
            Vector3 p = SlopeGeo.On(kid.TransformPoint(FallSkiPoses.BootSpot(right)));
            return FallTarget.Disc(id, p, kid.rotation, 0.42f, c => FlatMat(c, 0.3f));
        }

        /// <summary>The push-up for this tier: ends standing on the downhill ski (Little) or in boots (Big).</summary>
        SkierPose.Key[] PushUpKeys()
        {
            var keys = (SkierPose.Key[])FallPoses.PushUp.Clone();
            keys[keys.Length - 1].pose = FallSkiPoses.AfterPushUp(Tier);
            return keys;
        }
    }
}
