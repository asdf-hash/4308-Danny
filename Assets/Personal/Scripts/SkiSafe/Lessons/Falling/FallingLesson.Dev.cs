using System.Collections;
using TMPro;
using UnityEngine;

namespace SkiSafe
{
    /// <summary>
    /// Dev pose stepper (editor and development builds only): &lt; / &gt; buttons at the top right walk the kid backwards
    /// and forwards through every pose of the fall and get-up, easing between them, so a pose can be judged and
    /// replayed in both directions. The first press stops the lesson's own steps (targets, cues) for that run;
    /// START / TRY AGAIN starts a normal run again.
    /// </summary>
    public partial class FallingLesson
    {
        const float DevSeconds = 0.9f;

        enum DevSpot { Stop, Across, Aside }

        struct DevKey
        {
            public string name; public SkierPose pose; public DevSpot spot;
            public DevKey(string n, SkierPose p, DevSpot s) { name = n; pose = p; spot = s; }
        }

        static readonly DevKey[] DevKeys =
        {
            new DevKey("stand", FallPoses.Ski, DevSpot.Stop),
            new DevKey("wobble", FallPoses.Wobble(1), DevSpot.Stop),
            new DevKey("tip", FallPoses.Tip, DevSpot.Stop),
            new DevKey("sit", FallPoses.Sit, DevSpot.Stop),
            new DevKey("sit, skis across", FallPoses.Sit, DevSpot.Across),
            new DevKey("hands down", FallPoses.PushHands, DevSpot.Across),
            new DevKey("pushing up", FallPoses.PushMid, DevSpot.Across),
            new DevKey("standing across", FallPoses.Stand, DevSpot.Across),
            new DevKey("at the side", FallPoses.Stand, DevSpot.Aside),
        };

        int devIndex = -1;
        TMP_Text devLabel;

        void BuildDevPanel()
        {
            if (!Application.isEditor && !Debug.isDebugBuild) return;
            var canvas = UiKit.Canvas("Falling Dev", 45);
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
            if (pose == null) return;
            if (devIndex < 0)
            {
                // take over: stop the lesson's steps so nothing moves the kid but the stepper
                StopAllCoroutines();
                StopGlideSound();
                ClearStep();
                Coach?.ClearCue();
                if (FreezeAndChoose.Active != null) FreezeAndChoose.Active.Close(false);
                ui.HideAll();
                ShowPip(false);
                devIndex = d > 0 ? -1 : 1;
            }
            devIndex = Mathf.Clamp(devIndex + d, 0, DevKeys.Length - 1);
            var k = DevKeys[devIndex];
            devLabel.text = (devIndex + 1) + "/" + DevKeys.Length + " " + k.name;
            Log.Info("falling.dev", "pose " + k.name + ": " + k.pose);
            StartCoroutine(DevMove(k));
        }

        IEnumerator DevMove(DevKey k)
        {
            Vector3 stop = SlopeGeo.On(kidStopSpot != null ? kidStopSpot.position : new Vector3(-1f, 0, 3.5f));
            Vector3 pivot = stop + SlopeGeo.Stand(SlopeGeo.DownhillYaw) * (FallPoses.SitPivot * skierScale);
            Vector3 across = pivot - SlopeGeo.Stand(SlopeGeo.AcrossYaw) * (FallPoses.SitPivot * skierScale);
            float sideX = trailSideSpot != null ? trailSideSpot.position.x : SlopeGeo.TrailHalfWidth - 0.8f;
            Vector3 to = k.spot == DevSpot.Stop ? stop : k.spot == DevSpot.Across ? across : new Vector3(sideX, 0, across.z);
            float toYaw = k.spot == DevSpot.Stop ? SlopeGeo.DownhillYaw : SlopeGeo.AcrossYaw;

            pose.Play(new[] { new SkierPose.Key(k.pose, DevSeconds) });
            Vector3 from = kidPos;
            float fromYaw = kidYaw;
            bool swing = Mathf.Abs(Mathf.DeltaAngle(fromYaw, toYaw)) > 1f && k.spot != DevSpot.Aside;
            for (float t = 0; t < 1f; t += Time.unscaledDeltaTime / DevSeconds)
            {
                float e = Mathf.SmoothStep(0, 1, t);
                float yaw = Mathf.LerpAngle(fromYaw, toYaw, e);
                // turning while seated swings the skis around the hips, like the real step
                Vector3 p = swing ? pivot - SlopeGeo.Stand(yaw) * (FallPoses.SitPivot * skierScale) : Vector3.Lerp(from, to, e);
                PlaceKid(p, yaw);
                yield return null;
            }
            PlaceKid(to, toYaw);
        }
    }
}
