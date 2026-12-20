using System.Collections;
using UnityEngine;

namespace SkiSafe
{
    /// <summary>Lesson 4 motions: driving the lift to a stop point, the kid in the chair, raising the bar, standing up and gliding down the ramp, moving clear.</summary>
    public partial class LiftOffLesson
    {
        const float RideSpeed = 1.4f, Decel = 0.5f, Accel = 0.8f, SlowSpeed = 0.5f;
        const float GlideSpeed = 1.7f, GlideDecel = 0.9f, GlideAccel = 1.2f;
        const float ClearSeconds = 3.2f, BarSeconds = 1.3f, HumVolume = 0.45f;
        /// <summary>The first tower the kid's chair rolls over on the ride (the builder's first tower z).</summary>
        const float TowerZ = 17f;

        enum LiftDrive { Hold, ToTarget, Cruise }

        /// <summary>Seconds the glide pitch takes to follow the ground (a short spring: no lag, no snap at the ramp edges).</summary>
        const float PitchSmooth = 0.08f;

        /// <summary>Half a ski's length for a skier of this scale (skis_* are 2.13 m at scale 1, <see cref="SkiStance"/>).</summary>
        /// <summary>skier_1/2 ski mesh: 1.438 m in front of the boot, 0.679 m behind (scale 1; measured from the baked mesh).</summary>
        const float SkiFront = 1.438f, SkiBack = 0.679f;

        /// <summary>Root height and nose-down pitch for skis resting on the ground with the boot (root) at <paramref name="rootZ"/>
        /// riding −Z: the ski is not centred on the boot, so rest the real ski span, then lift the root by the boot's
        /// offset behind the ski centre.</summary>
        static void RestSkis(float rootZ, float scale, out float centreY, out float pitchDeg, out float bootOff)
        {
            float half = 0.5f * (SkiFront + SkiBack) * scale;
            bootOff = 0.5f * (SkiFront - SkiBack) * scale;
            LiftTopGeo.SkiRest(rootZ - bootOff, half, out centreY, out pitchDeg);
        }

        /// <summary>Root height for the ski centre at <paramref name="centreY"/> pitched <paramref name="pitchDeg"/> (the
        /// smoothed pitch actually applied: the raw hull pitch rocks over the ramp edge and made the root jump).</summary>
        static float BootY(float centreY, float bootOff, float pitchDeg) => centreY + bootOff * Mathf.Tan(pitchDeg * Mathf.Deg2Rad);

        LiftDrive drive;
        float driveTarget, cruise;
        float sStart, sSignStop, sUnload;
        bool seated;
        Vector3 seatHips;
        float seatTop;

        // ───────────── lift ─────────────

        void Hold() => drive = LiftDrive.Hold;
        void DriveTo(float s) { drive = LiftDrive.ToTarget; driveTarget = s; }
        void Cruise(float speed) { drive = LiftDrive.Cruise; cruise = speed; }

        /// <summary>Cable metres from the kid's chair forward to s (0 once there or just past).</summary>
        float DistTo(float s)
        {
            if (lift == null) return 0f;
            float d = lift.DistanceTo(chair, s);
            return d > lift.Path.Length - 2f ? 0f : d;
        }

        /// <summary>World z of the kid's chair grip.</summary>
        float ChairZ() => lift != null ? lift.Path.Point(lift.S(chair)).z : 0f;

        void TickLift(float dt)
        {
            if (lift == null) return;
            switch (drive)
            {
                case LiftDrive.Hold:
                    lift.Speed = Mathf.MoveTowards(lift.Speed, 0f, Accel * 2f * dt);
                    break;
                case LiftDrive.ToTarget:
                    float d = DistTo(driveTarget);
                    if (d <= 0.002f)
                    {
                        lift.Speed = 0f;
                        lift.PlaceChair(chair, driveTarget, 0f);
                        drive = LiftDrive.Hold;
                        break;
                    }
                    lift.Speed = Mathf.Min(LiftChairs.ApproachSpeed(d, RideSpeed, Decel), lift.Speed + Accel * dt);
                    break;
                case LiftDrive.Cruise:
                    lift.Speed = Mathf.MoveTowards(lift.Speed, cruise, Accel * dt);
                    break;
            }
        }

        // ───────────── kid in the chair ─────────────

        /// <summary>Kid seated in the first chair on the climb, bar down, hands on the bar; lift stopped.</summary>
        void ResetKid()
        {
            GlideSound(false);
            camMode = CamMode.Main;
            pastSign = skisTouched = pastTower = false;
            if (lift == null) { pose?.Set(LiftOffPoses.Glide); return; }
            var p = lift.Path;
            sStart = LiftTopGeo.SAtArrivingZ(p, LiftTopGeo.StartZ);
            sSignStop = LiftTopGeo.SAtArrivingZ(p, LiftTopGeo.SignStopZ);
            sUnload = LiftTopGeo.SAtArrivingZ(p, LiftTopGeo.UnloadZ);
            drive = LiftDrive.Hold;
            lift.Speed = 0f;
            chair = 0;
            lift.PlaceChair(chair, sStart, 0f);
            lift.SetAllBars(0f);
            lift.SetBar(chair, 1f);
            SeatKid();
            SeatCoach(0f);
            pose?.Set(LiftOffPoses.HoldBar(seatHips, seatTop, BarHandsPoint(1f)));
        }

        // ───────────── the instructor on the other seat ─────────────

        bool coachSettled = true;   // false while he is still moving off to his spot (the Clear step waits for him: no crossing paths)
        bool coachExiting;   // the walk out behind the cameras is running (it carries on through the Results, never snapped)
        Coroutine coachOff;   // runs on the instructor, so a phase change (StopAllCoroutines here) doesn't freeze him mid-ramp

        void StopCoachOff()
        {
            if (coachOff != null && Coach != null) Coach.StopCoroutine(coachOff);
            coachOff = null;
            coachSettled = true;
            coachExiting = false;
        }

        Vector3 CoachClearSpot => instructorSpot != null ? instructorSpot.position : LiftTopGeo.CoachSpot;

        /// <summary>Instructor parented to the kid's chair on the outer right seat (LiftChairGeo placement, mirrored: LiftTopGeo.MirrorSeat), sitting.</summary>
        void SeatCoach(float seconds)
        {
            var c = KidChair;
            if (Coach == null || c == null) return;
            StopCoachOff();
            var t = Coach.transform;
            float s = skierScale * Instructor.AdultScale;
            t.SetParent(c, false);
            t.localScale = Vector3.one * s;
            t.localPosition = LiftTopGeo.MirrorSeat(LiftChairGeo.InstructorRootLocal(s));
            t.localRotation = Quaternion.identity;
            Coach.SetHome();
            Coach.Posture?.Sit(c.TransformPoint(LiftTopGeo.MirrorSeat(LiftChairGeo.InstructorSeatLocal(s))), seconds);
        }

        /// <summary>Instructor standing at his clear spot (dev stepper, results).</summary>
        void PlaceCoachClear()
        {
            if (Coach == null) return;
            StopCoachOff();
            var t = Coach.transform;
            t.SetParent(null, true);
            t.SetPositionAndRotation(CoachClearSpot, instructorSpot != null ? instructorSpot.rotation : Quaternion.Euler(0, 200f, 0));
            Coach.Posture?.Stand(0f);
            Coach.SetHome();
        }

        /// <summary>
        /// The instructor gets off with the kid: stands, glides down his own lane of the ramp (parallel, on the kid's
        /// right, a seat apart), stops beside the kid, steps round and hooks back uphill and right to his spot on the
        /// clear side past the kid's clear spot (LiftTopGeo.CoachSpot), uphill of its disc, and faces the kid.
        /// </summary>
        IEnumerator CoachOff(float startSpeed)
        {
            if (Coach == null) yield break;
            coachSettled = false;
            var t = Coach.transform;
            float yaw = KidChair != null ? KidChair.eulerAngles.y : 180f;
            t.SetParent(null, true);
            Coach.Posture?.Stand(0.6f);
            float x = t.position.x, z = t.position.z, v = startSpeed, pitch = 0f, pitchVel = 0f, endZ = LiftTopGeo.CoachGlideEndZ;
            float sc = t.lossyScale.y, y0 = t.position.y, lift01 = 0f;
            bool firstFrame = true;
            while (true)
            {
                // the chair already carried the rider this frame (LiftChairs runs first): don't advance twice
                float dt = firstFrame ? 0f : Mathf.Min(Time.unscaledDeltaTime, 0.05f);
                firstFrame = false;
                float d = z - endZ;
                if (d <= 0.002f) break;
                v = Mathf.Min(LiftChairs.ApproachSpeed(d, GlideSpeed, GlideDecel), v + GlideAccel * dt);
                z -= v * dt;
                RestSkis(z, sc, out float cy, out float gp, out float boot);
                pitch = Mathf.SmoothDamp(pitch, gp, ref pitchVel, PitchSmooth, Mathf.Infinity, dt);
                float gy = BootY(cy, boot, pitch);
                // the seated root sat a little off the deck: ease onto the ground instead of popping up in one frame
                lift01 = Mathf.MoveTowards(lift01, 1f, dt / 0.35f);
                t.SetPositionAndRotation(new Vector3(x, Mathf.Lerp(y0, gy, Mathf.SmoothStep(0, 1, lift01)), z), Quaternion.Euler(pitch, yaw, 0));
                Coach.SetHome();
                yield return null;
            }
            for (float k = 0; Mathf.Abs(pitch) > 0.05f && k < 1f; k += Time.unscaledDeltaTime)
            {
                pitch = Mathf.SmoothDamp(pitch, 0f, ref pitchVel, PitchSmooth, Mathf.Infinity, Time.unscaledDeltaTime);
                t.rotation = Quaternion.Euler(pitch, yaw, 0);
                Coach.SetHome();
                yield return null;
            }
            Vector3 p0 = new Vector3(x, LiftTopGeo.YardY, endZ), p2 = CoachClearSpot;
            // away from the kid, out to the clear side and on (never towards the kid's way to the clear spot), then ease onto the spot
            Vector3 p1 = new Vector3(p0.x, LiftTopGeo.YardY, p2.z);   // on down the lane first, then across at his spot's depth: ≥ 1 m below the clear disc
            // side-step round to face the way out before moving off (no snap turn)
            Quaternion fromRot = t.rotation, acrossRot = Quaternion.LookRotation(p1 - p0);
            for (float k = 0; k < 1f; k += Time.unscaledDeltaTime / 1.1f)
            {
                t.rotation = Quaternion.Slerp(fromRot, acrossRot, Mathf.SmoothStep(0, 1, k));
                Coach.SetHome();
                yield return null;
            }
            t.rotation = acrossRot;
            for (float k = 0; k < 1f; k += Time.unscaledDeltaTime / 2.4f)
            {
                float u = Mathf.SmoothStep(0, 1, k);
                Vector3 tan = 2 * (1 - u) * (p1 - p0) + 2 * u * (p2 - p1);
                tan.y = 0;
                t.position = (1 - u) * (1 - u) * p0 + 2 * (1 - u) * u * p1 + u * u * p2;
                if (tan.sqrMagnitude > 1e-6f) t.rotation = Quaternion.LookRotation(tan);
                Coach.SetHome();
                yield return null;
            }
            t.position = p2;
            Quaternion from = t.rotation, to = instructorSpot != null ? instructorSpot.rotation : from;
            for (float k = 0; k < 1f; k += Time.unscaledDeltaTime / 0.7f)
            {
                t.rotation = Quaternion.Slerp(from, to, Mathf.SmoothStep(0, 1, k));
                Coach.SetHome();
                yield return null;
            }
            t.rotation = to;
            Coach.SetHome();
            coachSettled = true;
        }

        /// <summary>The Finale is over: he walks away behind the cameras so he is never in the end shots.</summary>
        void CoachExit()
        {
            if (Coach == null) return;
            StopCoachOff();
            coachSettled = false;
            coachExiting = true;
            coachOff = Coach.StartCoroutine(CoachExitRoutine());
        }

        IEnumerator CoachExitRoutine()
        {
            var t = Coach.transform;
            Coach.Gestures?.Stop();
            Vector3 p0 = t.position, p2 = LiftTopGeo.CoachOutSpot;
            Vector3 p1 = new Vector3(Mathf.Lerp(p0.x, p2.x, 0.8f), LiftTopGeo.YardY, Mathf.Lerp(p0.z, p2.z, 0.2f));   // out to the side first, then back
            Quaternion fromRot = t.rotation, firstRot = Quaternion.LookRotation(p1 - p0);
            for (float k = 0; k < 1f; k += Time.unscaledDeltaTime / 0.7f)
            {
                t.rotation = Quaternion.Slerp(fromRot, firstRot, Mathf.SmoothStep(0, 1, k));
                Coach.SetHome();
                yield return null;
            }
            for (float k = 0; k < 1f; k += Time.unscaledDeltaTime / 3.2f)
            {
                float u = Mathf.SmoothStep(0, 1, k);
                Vector3 tan = 2 * (1 - u) * (p1 - p0) + 2 * u * (p2 - p1); tan.y = 0;
                t.position = (1 - u) * (1 - u) * p0 + 2 * (1 - u) * u * p1 + u * u * p2;
                if (tan.sqrMagnitude > 1e-6f) t.rotation = Quaternion.LookRotation(tan);
                Coach.SetHome();
                yield return null;
            }
            // turn to face the kid (no snap at the end)
            Vector3 look = LiftTopGeo.ClearSpot - LiftTopGeo.CoachOutSpot; look.y = 0;
            Quaternion from = t.rotation, to = Quaternion.LookRotation(look);
            for (float k = 0; k < 1f; k += Time.unscaledDeltaTime / 0.8f)
            {
                t.rotation = Quaternion.Slerp(from, to, Mathf.SmoothStep(0, 1, k));
                Coach.SetHome();
                yield return null;
            }
            FinishCoachExit();
        }

        void FinishCoachExit()
        {
            if (Coach == null) return;
            var t = Coach.transform;
            Vector3 look = LiftTopGeo.ClearSpot - LiftTopGeo.CoachOutSpot; look.y = 0;
            t.SetPositionAndRotation(LiftTopGeo.CoachOutSpot, Quaternion.LookRotation(look));
            Coach.SetHome();
            coachSettled = true;
            coachExiting = false;
        }

        void SeatKid()
        {
            var c = KidChair;
            if (c == null) return;
            kid.SetParent(c, false);
            kid.localPosition = LiftTopGeo.KidRootLocal;
            kid.localRotation = Quaternion.identity;
            kid.localScale = Vector3.one * skierScale;
            seated = true;
            if (pose == null) return;
            Vector3 seatW = c.TransformPoint(LiftTopGeo.KidSeatLocal);
            Vector3 seat = kid.InverseTransformPoint(seatW);
            seatTop = seat.y;
            seatHips = LiftPoses.HipsOnSeat(seat, pose.HipsBind);
        }

        /// <summary>The crossbar in character space, with the bar <paramref name="down01"/> of the way down (1 = closed).</summary>
        Vector3 BarHandsPoint(float down01)
        {
            var c = KidChair;
            if (c == null) return new Vector3(0, 1f, 0.4f);
            Vector3 end = LiftChairGeo.BarEnd(LiftChairGeo.BarAngle(down01));
            return kid.InverseTransformPoint(c.TransformPoint(new Vector3(LiftTopGeo.KidSeatX, end.y, end.z)));
        }

        /// <summary>How far down the bar still is (0..1) when the hands let go of it: about level, in front of the shoulders.</summary>
        const float ReleaseDown = 0.55f;

        IEnumerator RaiseBar()
        {
            if (lift == null) yield break;
            // the hands stay on the bar while pushing it up to about shoulder height (ReleaseDown), then let go and
            // settle to the rest pose while the bar swings on up by itself. Following it to the top put the hands
            // ~0.75 m above the shoulders: arms folded overhead, upper arms twisted 158°, wrists 175° (joint probe).
            var from = pose != null ? pose.Current : default;
            for (float t = 0; t < 1f; t += Time.unscaledDeltaTime / BarSeconds)
            {
                float down = 1f - Mathf.SmoothStep(0, 1, t);
                lift.SetBar(chair, down);
                if (seated && pose != null)
                {
                    var push = SkierPose.Lerp(from, LiftOffPoses.PushBar(seatHips, seatTop, BarHandsPoint(Mathf.Max(down, ReleaseDown))), Mathf.SmoothStep(0, 1, Mathf.Clamp01(t / 0.25f)));
                    pose.Set(SkierPose.Lerp(push, LiftOffPoses.BarUp(seatHips, seatTop), Mathf.SmoothStep(0, 1, Mathf.InverseLerp(0.4f, 0.85f, t))));
                }
                yield return null;
            }
            lift.SetBar(chair, 0f);
            if (seated && pose != null) pose.Set(LiftOffPoses.BarUp(seatHips, seatTop));
            Sfx(barClunkClip);
        }

        // ───────────── stand, glide, move clear ─────────────

        /// <summary>Stands up off the seat and glides straight down the ramp, easing to a stop just past its bottom (in the chairs' way).</summary>
        IEnumerator StandAndGlide()
        {
            var c = KidChair;
            float yaw = c != null ? c.eulerAngles.y : 180f;
            kid.SetParent(null, true);
            seated = false;
            if (Coach != null) coachOff = Coach.StartCoroutine(CoachOff(lift != null ? lift.Speed : 0f));
            Vector3 p = kid.position;
            float x = p.x, z = p.z, v = lift != null ? lift.Speed : 0f, pitch = 0f, pitchVel = 0f, t = 0f;
            float sc = kid.lossyScale.y, y0 = p.y, lift01 = 0f;
            pose?.Play(new[]
            {
                new SkierPose.Key(LiftOffPoses.Rising(seatHips, seatTop), 0.5f),
                new SkierPose.Key(LiftOffPoses.Glide, 0.6f),
            });
            Sfx(swooshClip, 0.6f);
            GlideSound(true);
            bool liftOn = false;
            bool firstFrame = true;
            while (true)
            {
                // the chair already carried the rider this frame (LiftChairs runs first): don't advance twice
                float dt = firstFrame ? 0f : Mathf.Min(Time.unscaledDeltaTime, 0.05f);
                firstFrame = false;
                t += dt;
                if (!liftOn && t > 0.5f) { Cruise(SlowSpeed); liftOn = true; }   // the empty chair moves on behind the kid
                float d = z - LiftTopGeo.GlideEndZ;
                if (d <= 0.002f) break;
                v = Mathf.Min(LiftChairs.ApproachSpeed(d, GlideSpeed, GlideDecel), v + GlideAccel * dt);
                z -= v * dt;
                RestSkis(z, sc, out float cy, out float gp, out float boot);
                pitch = Mathf.SmoothDamp(pitch, gp, ref pitchVel, PitchSmooth, Mathf.Infinity, dt);
                float gy = BootY(cy, boot, pitch);
                lift01 = Mathf.MoveTowards(lift01, 1f, dt / 0.35f);   // from where the seat left the skis onto the ground
                kid.SetPositionAndRotation(new Vector3(x, Mathf.Lerp(y0, gy, Mathf.SmoothStep(0, 1, lift01)), z), Quaternion.Euler(pitch, yaw, 0));
                yield return null;
            }
            kid.SetPositionAndRotation(new Vector3(x, LiftTopGeo.YardY, LiftTopGeo.GlideEndZ), Quaternion.Euler(pitch, yaw, 0));
            for (float k = 0; Mathf.Abs(pitch) > 0.05f && k < 1f; k += Time.unscaledDeltaTime)
            {
                pitch = Mathf.SmoothDamp(pitch, 0f, ref pitchVel, PitchSmooth, Mathf.Infinity, Time.unscaledDeltaTime);
                kid.rotation = Quaternion.Euler(pitch, yaw, 0);
                yield return null;
            }
            kid.rotation = Quaternion.Euler(0, yaw, 0);
            GlideSound(false);
            Hold();   // the operator stops the lift: someone is standing at the bottom of the ramp
            Log.Info("lesson." + LessonId, "at the bottom of the ramp");
        }

        /// <summary>Turns right and skis to the clear spot at the side of the ramp, then turns to face the camera.</summary>
        IEnumerator MoveClear()
        {
            Vector3 p0 = kid.position, p2 = LiftTopGeo.ClearSpot;
            Vector3 p1 = new Vector3(p0.x, LiftTopGeo.YardY, p2.z - 0.2f);
            pose?.Play(new[] { new SkierPose.Key(LiftOffPoses.TurnRight, 0.6f) });
            GlideSound(true, 0.35f);
            int steps = 0;
            for (float t = 0; t < 1f; t += Time.unscaledDeltaTime / ClearSeconds)
            {
                float u = Mathf.SmoothStep(0, 1, t);
                Vector3 pos = (1 - u) * (1 - u) * p0 + 2 * (1 - u) * u * p1 + u * u * p2;
                Vector3 tan = 2 * (1 - u) * (p1 - p0) + 2 * u * (p2 - p1);
                tan.y = 0;
                var rot = tan.sqrMagnitude > 1e-6f ? Quaternion.LookRotation(tan) : kid.rotation;
                kid.SetPositionAndRotation(pos, rot);
                if (t > 0.7f && steps == 0) { steps = 1; pose?.Play(new[] { new SkierPose.Key(LiftOffPoses.Clear, 0.8f) }); }
                yield return null;
            }
            GlideSound(false);
            kid.position = p2;
            // small side steps round to face the camera behind (and the ramp, watching the next chair)
            Vector3 look = Cam != null ? Cam.transform.position - p2 : cameraSpot != null ? cameraSpot.position - p2 : Vector3.back;
            look.y = 0;
            Quaternion from = kid.rotation, to = Quaternion.LookRotation(look.sqrMagnitude > 1e-4f ? look : Vector3.back);
            for (float t = 0; t < 1f; t += Time.unscaledDeltaTime / 0.9f)
            {
                kid.rotation = Quaternion.Slerp(from, to, Mathf.SmoothStep(0, 1, t));
                if (t > steps / 3f) { Sfx(stepClip, 0.5f); steps++; }
                yield return null;
            }
            kid.rotation = to;
        }
    }
}
