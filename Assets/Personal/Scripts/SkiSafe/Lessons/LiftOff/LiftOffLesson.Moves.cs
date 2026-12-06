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

        Coroutine coachOff;   // runs on the instructor, so a phase change (StopAllCoroutines here) doesn't freeze him mid-ramp

        void StopCoachOff()
        {
            if (coachOff != null && Coach != null) Coach.StopCoroutine(coachOff);
            coachOff = null;
        }

        Vector3 CoachClearSpot => instructorSpot != null ? instructorSpot.position : new Vector3(-1.6f, LiftTopGeo.YardY, -5.6f);

        /// <summary>Instructor parented to the kid's chair on the other seat (LiftChairGeo placement), sitting.</summary>
        void SeatCoach(float seconds)
        {
            var c = KidChair;
            if (Coach == null || c == null) return;
            StopCoachOff();
            var t = Coach.transform;
            float s = skierScale * Instructor.AdultScale;
            t.SetParent(c, false);
            t.localScale = Vector3.one * s;
            t.localPosition = LiftChairGeo.InstructorRootLocal(s);
            t.localRotation = Quaternion.identity;
            Coach.SetHome();
            Coach.Posture?.Sit(c.TransformPoint(LiftChairGeo.InstructorSeatLocal), seconds);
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
        /// The instructor gets off with the kid: stands, glides down his own lane of the ramp (parallel, the other seat's
        /// side), then turns left to his clear spot between the lines and faces the kid.
        /// </summary>
        IEnumerator CoachOff(float startSpeed)
        {
            if (Coach == null) yield break;
            var t = Coach.transform;
            float yaw = KidChair != null ? KidChair.eulerAngles.y : 180f;
            t.SetParent(null, true);
            Coach.Posture?.Stand(0.6f);
            float x = t.position.x, z = t.position.z, v = startSpeed, pitch = 0f, endZ = LiftTopGeo.GlideEndZ - 0.3f;
            while (true)
            {
                float dt = Mathf.Min(Time.unscaledDeltaTime, 0.05f);
                float d = z - endZ;
                if (d <= 0.002f) break;
                v = Mathf.Min(LiftChairs.ApproachSpeed(d, GlideSpeed, GlideDecel), v + GlideAccel * dt);
                z -= v * dt;
                pitch = Mathf.MoveTowards(pitch, LiftTopGeo.PitchAt(z), 40f * dt);
                t.SetPositionAndRotation(new Vector3(x, LiftTopGeo.GroundY(z), z), Quaternion.Euler(pitch, yaw, 0));
                Coach.SetHome();
                yield return null;
            }
            Vector3 p0 = new Vector3(x, LiftTopGeo.YardY, endZ), p2 = CoachClearSpot;
            Vector3 p1 = new Vector3(p0.x, LiftTopGeo.YardY, p2.z);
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
            Vector3 seatW = c.TransformPoint(new Vector3(LiftChairGeo.KidSeatX, LiftChairGeo.SeatTopY, LiftChairGeo.SeatFrontZ - LiftChairGeo.SeatDepth * 0.5f - 0.03f));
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
            return kid.InverseTransformPoint(c.TransformPoint(new Vector3(LiftChairGeo.KidSeatX, end.y, end.z)));
        }

        IEnumerator RaiseBar()
        {
            if (lift == null) yield break;
            if (seated && pose != null)
                pose.Play(new[]
                {
                    new SkierPose.Key(LiftOffPoses.PushBar(seatHips, seatTop, BarHandsPoint(0.75f)), 0.6f),
                    new SkierPose.Key(LiftOffPoses.BarUp(seatHips, seatTop), 0.8f),
                });
            for (float t = 0; t < 1f; t += Time.unscaledDeltaTime / BarSeconds)
            {
                lift.SetBar(chair, 1f - Mathf.SmoothStep(0, 1, t));
                yield return null;
            }
            lift.SetBar(chair, 0f);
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
            float x = p.x, z = p.z, v = lift != null ? lift.Speed : 0f, pitch = 0f, t = 0f;
            pose?.Play(new[]
            {
                new SkierPose.Key(LiftOffPoses.Rising(seatHips, seatTop), 0.5f),
                new SkierPose.Key(LiftOffPoses.Glide, 0.6f),
            });
            Sfx(swooshClip, 0.6f);
            GlideSound(true);
            bool liftOn = false;
            while (true)
            {
                float dt = Mathf.Min(Time.unscaledDeltaTime, 0.05f);
                t += dt;
                if (!liftOn && t > 0.5f) { Cruise(SlowSpeed); liftOn = true; }   // the empty chair moves on behind the kid
                float d = z - LiftTopGeo.GlideEndZ;
                if (d <= 0.002f) break;
                v = Mathf.Min(LiftChairs.ApproachSpeed(d, GlideSpeed, GlideDecel), v + GlideAccel * dt);
                z -= v * dt;
                pitch = Mathf.MoveTowards(pitch, LiftTopGeo.PitchAt(z), 40f * dt);
                kid.SetPositionAndRotation(new Vector3(x, LiftTopGeo.GroundY(z), z), Quaternion.Euler(pitch, yaw, 0));
                yield return null;
            }
            kid.SetPositionAndRotation(new Vector3(x, LiftTopGeo.YardY, LiftTopGeo.GlideEndZ), Quaternion.Euler(0, yaw, 0));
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
