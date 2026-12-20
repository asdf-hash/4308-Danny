using UnityEngine;

namespace SkiSafe
{
    /// <summary>
    /// Arm gestures for the instructor, driven through <see cref="InstructorArmIK"/> (hand target + elbow hint per
    /// frame, in the character's own frame so they follow its turn and scale):
    /// <see cref="Wave"/> (right hand up, waving), <see cref="ReachOut"/> (both hands forward at chest height, e.g.
    /// "give me your poles"). Pointing (<see cref="Instructor.Cue"/>) takes its arm back from a gesture.
    /// </summary>
    [DefaultExecutionOrder(ExecOrder.Gestures)]
    public class InstructorGestures : MonoBehaviour
    {
        const string Area = "instructor.gesture";

        public enum Kind { None, Wave, ReachOut }

        InstructorArmIK arms;
        Kind kind;
        float until;
        float started;

        public Kind Current => kind;

        public static InstructorGestures Attach(GameObject go, InstructorArmIK arms)
        {
            if (arms == null) return null;
            var g = go.GetComponent<InstructorGestures>() ?? go.AddComponent<InstructorGestures>();
            g.arms = arms;
            return g;
        }

        /// <summary>Wave hello with the right hand for a few seconds (unscaled time).</summary>
        public void Wave(float seconds = 2.4f) => Begin(Kind.Wave, seconds);

        /// <summary>Hold both hands out in front (on = true) until called again with false.</summary>
        public void ReachOut(bool on)
        {
            if (on) Begin(Kind.ReachOut, float.PositiveInfinity);
            else if (kind == Kind.ReachOut) Stop();
        }

        public void Stop()
        {
            if (kind == Kind.None) return;
            Log.State(Area, kind.ToString(), "None");
            kind = Kind.None;
            arms.Relax(true);
            arms.Relax(false);
        }

        void Begin(Kind k, float seconds)
        {
            if (arms == null) return;
            if (kind != k) Log.State(Area, kind.ToString(), k.ToString());
            if (kind != Kind.None && kind != k) { arms.Relax(true); arms.Relax(false); }
            kind = k;
            started = Time.unscaledTime;
            until = Time.unscaledTime + seconds;
            DebugInfo.Set(Area, k.ToString());
        }

        void Update()
        {
            if (kind == Kind.None || arms == null) return;
            float t = Time.unscaledTime;
            if (t > until) { Stop(); DebugInfo.Set(Area, "None"); return; }

            Vector3 fwd = transform.forward; fwd.y = 0; fwd.Normalize();
            Vector3 up = Vector3.up;
            switch (kind)
            {
                case Kind.Wave:
                {
                    const bool rightArm = true;
                    Vector3 sh = arms.Shoulder(rightArm);
                    float L = arms.ArmLength(rightArm);
                    Vector3 o = Out(sh, fwd);
                    float ramp = Mathf.Clamp01((t - started) / 0.35f);
                    // the model has a big head and short arms: hand well out to the side, about ear height,
                    // swaying side to side; elbow out and below the shoulder
                    // swaying side to side; elbow out, below and a little behind the shoulder (well off the
                    // shoulder→hand line, so the elbow can't flip). Fingers up and tilting with the sway, the side
                    // of the hand that faced forward at rest still faces forward (toward the kid), not backwards.
                    float sway = Mathf.Sin((t - started) * 7f) * ramp;
                    // hand a little forward with the elbow under it (not behind): hand beside the ear with the elbow
                    // behind needed 105° of outward upper-arm roll (joint probe limit 100°)
                    Vector3 hand = sh + o * ((0.5f + 0.07f * sway) * L) + up * (0.5f * L) + fwd * (0.42f * L);
                    Vector3 elbow = sh + o * (0.35f * L) - up * (0.6f * L) + fwd * (0.15f * L);
                    Vector3 along = (up + o * (0.35f * sway)).normalized;
                    arms.Drive(rightArm, hand, elbow, along, fwd);
                    break;
                }
                case Kind.ReachOut:
                {
                    foreach (bool rightArm in new[] { true, false })
                    {
                        Vector3 sh = arms.Shoulder(rightArm);
                        float L = arms.ArmLength(rightArm);
                        Vector3 o = Out(sh, fwd);
                        Vector3 hand = sh + fwd * (0.78f * L) - up * (0.3f * L) - o * (0.06f * L);
                        Vector3 elbow = sh + fwd * (0.2f * L) - up * (0.75f * L) + o * (0.05f * L);
                        // fingers forward; the side that faced forward at rest turns up (the natural roll of
                        // lifting a hanging arm forward)
                        arms.Drive(rightArm, hand, elbow, fwd, up);
                    }
                    break;
                }
            }
        }

        /// <summary>Horizontal direction from the body's centre line out to this shoulder.</summary>
        Vector3 Out(Vector3 shoulder, Vector3 fwd)
        {
            Vector3 o = shoulder - transform.position;
            o -= Vector3.Project(o, Vector3.up);
            o -= Vector3.Project(o, fwd);
            return o.sqrMagnitude > 1e-6f ? o.normalized : Vector3.Cross(Vector3.up, fwd);
        }
    }
}
