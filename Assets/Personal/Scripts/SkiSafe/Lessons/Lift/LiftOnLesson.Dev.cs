using TMPro;
using UnityEngine;

namespace SkiSafe
{
    /// <summary>
    /// Dev pose stepper (editor and development builds only): &lt; / &gt; at the top right walk the kid through every
    /// pose of getting on the lift, both ways: stand, look back, ready (reaching back), seated (bar up), holding
    /// the lowered bar. The instructor sits beside the kid for the seated poses (right hand on the bar for the last). The chair is moved to the legs for the seated poses. The first press stops the lesson's
    /// own steps for that run; START / TRY AGAIN starts a normal run again.
    /// </summary>
    public partial class LiftOnLesson
    {
        static readonly string[] DevNames = { "stand", "look back", "ready", "seated", "hold bar" };

        int devIndex = -1;
        TMP_Text devLabel;

        void BuildDevPanel()
        {
            if (!Application.isEditor && !Debug.isDebugBuild) return;
            var canvas = UiKit.Canvas("Lift Dev", 45);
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
                approaching = false;
                ClearStep();
                if (FreezeAndChoose.Active != null) FreezeAndChoose.Active.Close(false);
                if (Coach != null && Coach.Gestures != null) Coach.Gestures.ReachOut(false);
                ui.HideAll();
                ShowPip(false);
                ResetKid(true);   // the chair poses need the kid on the load line
                devIndex = d > 0 ? -1 : 1;
            }
            devIndex = Mathf.Clamp(devIndex + d, 0, DevNames.Length - 1);
            devLabel.text = (devIndex + 1) + "/" + DevNames.Length + " " + DevNames[devIndex];
            camMode = CamMode.Main;
            bool sit = devIndex >= 3;
            if (!sit && seated)
            {
                kid.SetParent(null, true);
                seated = false;
            }
            if (!sit && Coach != null && Coach.Posture != null && Coach.Posture.IsSeated) ResetCoach(true);
            coachOnBar = devIndex == 4;
            lift.Speed = 0f;
            lift.PlaceChair(chair, sContact, devIndex == 2 ? 0.8f : sit ? 0f : ApproachDistance);
            chairAtLegs = sit;
            lift.SetBar(chair, devIndex == 4 ? 1f : 0f);
            SkierPose p;
            switch (devIndex)
            {
                case 0: p = LiftPoses.Stand; break;
                case 1: p = LiftPoses.LookBack; camMode = CamMode.LookBack; break;
                case 2: p = LiftPoses.Ready; break;
                default:
                    if (!seated)
                    {
                        // same maths as SitDown, without the wait
                        var c = KidChair;
                        kid.SetParent(c, true);
                        Vector3 seat = kid.InverseTransformPoint(c.TransformPoint(new Vector3(LiftChairGeo.KidSeatX, LiftChairGeo.SeatTopY,
                                                                                              LiftChairGeo.SeatFrontZ - LiftChairGeo.SeatDepth * 0.5f - 0.03f)));
                        seatTop = seat.y;
                        seatHips = LiftPoses.HipsOnSeat(seat, pose.HipsBind);
                        seated = true;
                    }
                    if (Coach != null && Coach.Posture != null && !Coach.Posture.IsSeated) StartCoroutine(SeatCoach(0.9f));
                    p = devIndex == 3 ? LiftPoses.Seated(seatHips, seatTop) : LiftPoses.HoldBar(seatHips, seatTop, BarHandsPoint());
                    break;
            }
            pose.Play(new[] { new SkierPose.Key(p, 0.9f) });
            Log.Info("lift.dev", "pose " + DevNames[devIndex] + ": " + p + " (hips bind " + pose.HipsBind.ToString("F2") + ")");
        }
    }
}
