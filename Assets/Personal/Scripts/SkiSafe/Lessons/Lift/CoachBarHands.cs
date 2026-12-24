using UnityEngine;

namespace SkiSafe
{
    /// <summary>
    /// The instructor's hands on the safety bar while he rides (both lift lessons): one each side of his jacket, over
    /// the crossbar, following it as it swings. Left resting on his lap, the closing bar went through his forearms.
    /// A hand that is pointing or waving is left alone.
    /// </summary>
    public static class CoachBarHands
    {
        /// <summary>His hands' distance from the middle (character space): the inner one as wide as the jacket, the outer one straight ahead of the shoulder, its elbow out over the bar's side arm, which passes right beside him.</summary>
        const float Wide = 0.25f, WideOuter = 0.15f;
        /// <summary>Wrist above and behind the crossbar (chair metres), so the mitt lies over it.</summary>
        const float Up = 0.1f, UpOuter = 0.18f, Back = 0.05f;
        /// <summary>How far down the bar is when his hands meet it: in front of his chest (above that he waits for it with raised hands).</summary>
        const float GrabDown = 0.6f;

        const float LeanBack = 13f;

        /// <summary>Every frame while riding: holds on (<paramref name="hold"/>) or lets go. <paramref name="seatX"/> = his seat, chair space.</summary>
        public static void Tick(Instructor coach, Transform bar, float seatX, bool hold)
        {
            if (coach == null || coach.Arms == null || bar == null) return;
            var arms = coach.Arms;
            float down = Down(bar);
            // he leans back a little while the crossbar passes his face
            if (coach.Posture != null)
                coach.Posture.Straighten = coach.Posture.IsSeated ? LeanBack * Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.02f, 0.2f, down)) * Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.85f, 0.6f, down)) : 0f;
            bool gesture = coach.Gestures != null && coach.Gestures.Current != InstructorGestures.Kind.None;
            if (gesture) return;
            // keep up with the bar while it swings (the usual easing trails it by a hand's width)
            arms.FollowSpeed = hold && down > 0.02f && down < 0.98f ? 20f : 9f;
            bool on = hold && coach.Posture != null && coach.Posture.IsSeated;
            var body = coach.transform;
            float over = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(GrabDown, 0.8f, down));   // level bar: the hands are behind it; then they lie over it
            Vector3 end = LiftChairGeo.BarEnd(LiftChairGeo.BarAngle(Mathf.Max(down, GrabDown)));
            Vector3 crossbar = bar.parent.TransformPoint(new Vector3(seatX, end.y, end.z));
            for (int i = 0; i < 2; i++)
            {
                bool right = i == 0;
                if (!on) { arms.Relax(right); continue; }
                if (arms.Pointing(right)) continue;
                float side = right ? 1f : -1f, L = arms.ArmLength(right);
                bool outer = side * seatX > 0f;
                Vector3 hand = crossbar + body.right * (side * (outer ? WideOuter : Wide) * body.lossyScale.y) + body.up * ((outer ? UpOuter : Up) * over) - body.forward * Mathf.Lerp(0.14f, Back, over);
                hand -= body.up * Mathf.Max(0f, Vector3.Dot(hand - arms.Shoulder(right), body.up) + 0.03f);   // never above the shoulders
                Vector3 elbow = arms.Shoulder(right) + body.right * (side * (outer ? 0.6f : 0.5f) * L) - body.up * ((outer ? Mathf.Lerp(0.5f, 0f, over) : 0.5f) * L) - body.forward * ((outer ? -0.1f : 0.1f) * L);
                arms.Drive(right, hand, elbow, (body.forward - body.up * 0.35f).normalized, body.up);
            }
        }

        /// <summary>How far down a bar is now (0 up, 1 closed).</summary>
        public static float Down(Transform bar) =>
            bar == null ? 0f : Mathf.InverseLerp(LiftChairGeo.BarUpDeg, LiftChairGeo.BarDownDeg, Mathf.DeltaAngle(0f, bar.localEulerAngles.x));
    }
}
