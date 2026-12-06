using TMPro;
using UnityEngine;

namespace SkiSafe
{
    /// <summary>
    /// Dev pose stepper (editor and development builds only): &lt; / &gt; at the top right walk the kid through every
    /// pose of getting off the lift, both ways: holding the bar, pushing it up, bar up, rising, gliding down the
    /// ramp, turning away, standing clear. Seated poses put the chair at the unload point. The first press stops the
    /// lesson's own steps for that run; START / TRY AGAIN starts a normal run again.
    /// </summary>
    public partial class LiftOffLesson
    {
        static readonly string[] DevNames = { "hold bar", "push bar", "bar up", "rising", "glide", "turn", "clear" };

        int devIndex = -1;
        TMP_Text devLabel;

        void BuildDevPanel()
        {
            if (!Application.isEditor && !Debug.isDebugBuild) return;
            var canvas = UiKit.Canvas("Lift Off Dev", 45);
            var safe = UiKit.SafeRoot(canvas.transform);
            var back = UiKit.Box(safe, "Dev Back", new Vector2(1, 1), new Vector2(-420, -60), new Vector2(100, 90));
            UiKit.Button(back, UiKit.Grey, "<", 56, () => DevStep(-1));
            var label = UiKit.Box(safe, "Dev Pose", new Vector2(1, 1), new Vector2(-235, -60), new Vector2(250, 90));
            UiKit.Image(label, new Color(0, 0, 0, 0.45f));
            devLabel = UiKit.Text(label, "dev poses", 28, Color.white);
            var next = UiKit.Box(safe, "Dev Next", new Vector2(1, 1), new Vector2(-55, -60), new Vector2(100, 90));
            UiKit.Button(next, UiKit.Grey, ">", 56, () => DevStep(1));
        }

        void DevStep(int d)
        {
            if (pose == null || lift == null) return;
            if (devIndex < 0)
            {
                StopAllCoroutines();
                ClearStep();
                if (FreezeAndChoose.Active != null) FreezeAndChoose.Active.Close(false);
                ui.HideAll();
                ShowPip(false);
                ResetKid();
                devIndex = d > 0 ? -1 : 1;
            }
            devIndex = Mathf.Clamp(devIndex + d, 0, DevNames.Length - 1);
            devLabel.text = (devIndex + 1) + "/" + DevNames.Length + " " + DevNames[devIndex];
            camMode = CamMode.Main;
            drive = LiftDrive.Hold;
            lift.Speed = 0f;
            lift.PlaceChair(chair, sUnload, 0f);
            bool sit = devIndex <= 3;
            lift.SetBar(chair, devIndex == 0 ? 1f : devIndex == 1 ? 0.75f : 0f);
            if (sit) { SeatKid(); SeatCoach(0f); }   // back in the chair at the unload point (also recomputes the seat)
            else
            {
                kid.SetParent(null, true);
                seated = false;
                float yaw = KidChair.eulerAngles.y;
                if (devIndex == 4) kid.SetPositionAndRotation(new Vector3(LiftTopGeo.KidX, LiftTopGeo.GroundY(-1f), -1f), Quaternion.Euler(LiftTopGeo.RampPitchDeg, yaw, 0));
                else if (devIndex == 5) kid.SetPositionAndRotation(LiftTopGeo.BottomSpot, Quaternion.Euler(0, yaw + 45f, 0));
                else kid.SetPositionAndRotation(LiftTopGeo.ClearSpot, Quaternion.Euler(0, 215f, 0));
                PlaceCoachClear();
            }
            SkierPose p;
            switch (devIndex)
            {
                case 0: p = LiftOffPoses.HoldBar(seatHips, seatTop, BarHandsPoint(1f)); break;
                case 1: p = LiftOffPoses.PushBar(seatHips, seatTop, BarHandsPoint(0.75f)); break;
                case 2: p = LiftOffPoses.BarUp(seatHips, seatTop); break;
                case 3: p = LiftOffPoses.Rising(seatHips, seatTop); break;
                case 4: p = LiftOffPoses.Glide; break;
                case 5: p = LiftOffPoses.TurnRight; break;
                default: p = LiftOffPoses.Clear; break;
            }
            pose.Play(new[] { new SkierPose.Key(p, 0.9f) });
            Log.Info("lift_off.dev", "pose " + DevNames[devIndex] + ": " + p + " (hips bind " + pose.HipsBind.ToString("F2") + ")");
        }
    }
}
