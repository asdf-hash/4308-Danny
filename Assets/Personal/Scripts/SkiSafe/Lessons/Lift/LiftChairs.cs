using UnityEngine;

namespace SkiSafe
{
    /// <summary>
    /// Runs the chairlift: every chair (children made by LiftSceneBuilder, placeholder geometry) hangs level under
    /// the cable at an even spacing along <see cref="Path"/>, moved by <see cref="Phase"/> at <see cref="Speed"/>
    /// m/s (unscaled time; the lesson sets the speed: stopped, approaching, riding away). The bull wheel spins with
    /// the cable. Each chair has a "Safety Bar" pivot child rotated by <see cref="SetBar"/>.
    /// </summary>
    [DefaultExecutionOrder(ExecOrder.Lift)]
    public class LiftChairs : MonoBehaviour
    {
        public LiftPath Path = new LiftPath();
        public Transform[] chairs = new Transform[0];
        public Transform[] bars = new Transform[0];
        public Transform bullWheel;

        public float Phase;
        public float Speed;

        public int Count => chairs.Length;
        public float Spacing => chairs.Length > 0 ? Path.Length / chairs.Length : Path.Length;

        public float S(int chair) => Path.Wrap(Phase + chair * Spacing);

        /// <summary>Distance along the cable from a chair forward to sTarget (0..Length).</summary>
        public float DistanceTo(int chair, float sTarget) => Path.Wrap(sTarget - S(chair));

        /// <summary>The chair that will reach sTarget next, at least minGap metres away.</summary>
        public int NextChair(float sTarget, float minGap)
        {
            int best = 0;
            float bestD = float.MaxValue;
            for (int i = 0; i < chairs.Length; i++)
            {
                float d = DistanceTo(i, sTarget);
                if (d >= minGap && d < bestD) { bestD = d; best = i; }
            }
            return best;
        }

        /// <summary>Moves the whole loop so that a chair is exactly <paramref name="distance"/> before sTarget.</summary>
        public void PlaceChair(int chair, float sTarget, float distance)
        {
            Phase = Path.Wrap(sTarget - distance - chair * Spacing);
            Pose();
        }

        /// <summary>
        /// Speed that eases a chair to a stop exactly at its target: cruise until the braking distance, then
        /// v = sqrt(2·decel·d), with a slow creep for the last centimetres (pure, tested).
        /// </summary>
        public static float ApproachSpeed(float distance, float cruise, float decel, float creep = 0.06f)
        {
            if (distance <= 0.002f) return 0f;
            return Mathf.Max(Mathf.Min(cruise, Mathf.Sqrt(2f * decel * distance)), Mathf.Min(creep, distance * 20f));
        }

        public void SetBar(int chair, float down01)
        {
            if (chair < 0 || chair >= bars.Length || bars[chair] == null) return;
            bars[chair].localRotation = Quaternion.Euler(LiftChairGeo.BarAngle(down01), 0, 0);
        }

        public void SetAllBars(float down01)
        {
            for (int i = 0; i < bars.Length; i++) SetBar(i, down01);
        }

        void Update()
        {
            float dt = Mathf.Min(Time.unscaledDeltaTime, 0.05f);
            if (Speed != 0f) Phase = Path.Wrap(Phase + Speed * dt);
            Pose();
        }

        /// <summary>Places every chair from the current phase.</summary>
        public void Pose()
        {
            for (int i = 0; i < chairs.Length; i++)
            {
                if (chairs[i] == null) continue;
                float s = S(i);
                chairs[i].SetPositionAndRotation(Path.Point(s), Quaternion.Euler(0, Path.Yaw(s), 0));
            }
            if (bullWheel != null && Path.WheelRadius > 0.01f)
                bullWheel.localRotation = Quaternion.Euler(0, -Phase / Path.WheelRadius * Mathf.Rad2Deg, 0);
        }
    }
}
